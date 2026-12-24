<#
.SYNOPSIS
    Quality gate: line coverage per backend project and CRAP score per method.

.DESCRIPTION
    Runs every test project separately with its own Cobertura coverage file, merges the files (a line
    counts as covered when any test project hits it), checks line coverage per backend project, then
    computes CRAP per method: complexity from Crap4DotNet, coverage recomputed from the merged line data
    over each method's lines (Crap4DotNet mis-attributes coverage of async methods and records).
    Exit code 0 when the gate passes, 1 when it fails. See TOOLSET.md.

.PARAMETER Project
    Only check and report these backend projects (short names, e.g. Core, Cli). All test projects
    still run, because a project's coverage counts hits from every test project.

.PARAMETER SkipTests
    Reuse the coverage files of the previous run in the output folder instead of building and testing.

.EXAMPLE
    .\quality.ps1
.EXAMPLE
    .\quality.ps1 -Project Core, Cli
#>
[CmdletBinding()]
param(
    [string[]] $Project,
    [switch] $SkipTests
)

# ---- Settings ---------------------------------------------------------------------------------
$MinLineCoverage = 80          # percent of lines covered, per backend project
$MaxCrap = 15                  # highest CRAP score any backend method may have
$BackendProjects = @('Core', 'Data', 'GitHub', 'Components', 'Exports', 'Cli', 'Collector')
$ExcludedProjects = @('Web')   # dashboard testing deferred; reported, never checked
$ProjectPrefix = 'GitHubInformer.'
$Solution = 'GitHubInformer.slnx'
$OutputFolder = 'artifacts\quality'   # git-ignored (artifacts/)
# -----------------------------------------------------------------------------------------------

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$repoRoot = $PSScriptRoot
$outDir = Join-Path $repoRoot $OutputFolder
$coverageDir = Join-Path $outDir 'coverage'
# Windows PowerShell 5.1 writes a #TYPE line unless told not to; PowerShell 7 marks the switch obsolete.
$csvOptions = @{}
if ($PSVersionTable.PSVersion.Major -lt 6) { $csvOptions.NoTypeInformation = $true }

function Invoke-Logged([string] $logFile, [string[]] $arguments) {
    # Windows PowerShell 5.1 turns redirected native stderr into errors; keep them non-terminating.
    $ErrorActionPreference = 'Continue'
    & dotnet @arguments *> $logFile
    return $LASTEXITCODE
}

function Get-RelativeSourcePath([string] $path) {
    # Coverage files and the CRAP report both use absolute paths; key them from the src folder on.
    $normalized = $path.Replace('/', '\')
    $index = $normalized.IndexOf('\src\', [StringComparison]::OrdinalIgnoreCase)
    if ($index -ge 0) { return $normalized.Substring($index + 1).ToLowerInvariant() }
    return $normalized.ToLowerInvariant()
}

function Get-ProjectName([string] $relativePath) {
    $match = [regex]::Match($relativePath, '^src\\' + [regex]::Escape($ProjectPrefix.ToLowerInvariant()) + '([^\\]+)\\')
    if ($match.Success) { return $match.Groups[1].Value }
    return $null
}

function Get-CanonicalProjectName([string] $name) {
    foreach ($known in ($BackendProjects + $ExcludedProjects)) {
        if ($known -ieq $name) { return $known }
    }
    return $name
}

if ($Project) {
    # "-File quality.ps1 -Project Core,Cli" arrives as one string; accept both forms.
    $Project = @($Project | ForEach-Object { $_.Split(',') } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    foreach ($name in $Project) {
        if ($BackendProjects -notcontains $name) {
            throw "Unknown backend project '$name'. Known: $($BackendProjects -join ', ')."
        }
    }
    $checkedProjects = @($BackendProjects | Where-Object { $Project -contains $_ })
}
else {
    $checkedProjects = $BackendProjects
}

Push-Location $repoRoot
try {
    $failures = New-Object System.Collections.Generic.List[string]

    # ---- 1. Coverage: one run per test project, each with its own file ----
    if (-not $SkipTests) {
        if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
        New-Item -ItemType Directory -Path $coverageDir -Force | Out-Null

        Write-Host "Building $Solution..."
        $exitCode = Invoke-Logged (Join-Path $outDir 'build.log') @('build', $Solution, '--nologo', '-v', 'quiet')
        if ($exitCode -ne 0) { throw "Build failed; see $OutputFolder\build.log." }

        $testProjects = @(Get-ChildItem (Join-Path $repoRoot 'tests') -Recurse -Filter '*.Tests.csproj')
        foreach ($testProject in $testProjects) {
            $name = $testProject.BaseName
            Write-Host "Testing $name with coverage..."
            $exitCode = Invoke-Logged (Join-Path $outDir "$name.test.log") @('test', '--project', $testProject.FullName, '--no-build',
                '--coverage', '--coverage-output-format', 'cobertura', '--coverage-output', "$name.cobertura.xml",
                '--results-directory', $coverageDir)
            if ($exitCode -ne 0) { $failures.Add("Tests failed in $name (see $OutputFolder\$name.test.log).") }
        }
    }

    $coverageFiles = @(Get-ChildItem $coverageDir -Filter '*.cobertura.xml' -ErrorAction SilentlyContinue)
    if ($coverageFiles.Count -eq 0) { throw "No coverage files in $OutputFolder\coverage; run without -SkipTests." }

    # ---- 2. Merge: key = file|line, covered if any test project hits it ----
    $merged = @{}
    foreach ($file in $coverageFiles) {
        [xml] $xml = [System.IO.File]::ReadAllText($file.FullName)
        foreach ($class in $xml.SelectNodes('//class')) {
            $relative = Get-RelativeSourcePath $class.filename
            foreach ($line in $class.SelectNodes('lines/line')) {
                $key = $relative + '|' + $line.number
                $hit = [int64] $line.hits -gt 0
                if ($merged.ContainsKey($key)) { $merged[$key] = $merged[$key] -or $hit }
                else { $merged[$key] = $hit }
            }
        }
    }

    $mergedRows = foreach ($key in $merged.Keys) {
        $parts = $key.Split('|')
        [pscustomobject]@{
            Project = Get-CanonicalProjectName (Get-ProjectName $parts[0])
            File    = $parts[0]
            Line    = [int] $parts[1]
            Covered = $merged[$key]
        }
    }
    $mergedRows = @($mergedRows | Sort-Object File, Line)
    $mergedRows | Export-Csv (Join-Path $outDir 'merged-coverage.csv') @csvOptions

    # ---- 3. Line coverage per project ----
    $coverageTable = foreach ($name in ($BackendProjects + $ExcludedProjects)) {
        $lines = @($mergedRows | Where-Object { $_.Project -eq $name })
        $covered = @($lines | Where-Object { $_.Covered }).Count
        $percent = 0.0
        if ($lines.Count -gt 0) { $percent = [math]::Round(100.0 * $covered / $lines.Count, 1) }

        if ($ExcludedProjects -contains $name) { $status = 'excluded' }
        elseif ($checkedProjects -notcontains $name) { $status = 'skipped' }
        elseif ($lines.Count -eq 0) { $status = 'FAIL (no coverage: no test project reaches it)' }
        elseif ($percent -lt $MinLineCoverage) { $status = 'FAIL' }
        else { $status = 'ok' }

        if ($lines.Count -eq 0 -and $status -like 'FAIL*') { $failures.Add("$name has no coverage at all (no test project reaches it).") }
        elseif ($status -like 'FAIL*') { $failures.Add("$name line coverage $percent% < $MinLineCoverage%.") }
        [pscustomobject]@{ Project = $name; 'Line %' = $percent; Covered = $covered; Lines = $lines.Count; Status = $status }
    }

    # ---- 4. CRAP: complexity from Crap4DotNet, coverage recomputed from the merged lines ----
    $exitCode = Invoke-Logged (Join-Path $outDir 'tool-restore.log') @('tool', 'restore')
    if ($exitCode -ne 0) { throw "dotnet tool restore failed; see $OutputFolder\tool-restore.log." }
    $crapReport = Join-Path $outDir 'crap-report.json'
    # The tool exits 1 when its own threshold is exceeded; the gate judges the recomputed scores below.
    $crapArguments = @('dotnet-crap', 'analyze', $Solution, '--coverage') + @($coverageFiles | ForEach-Object { $_.FullName }) + @('--output', $crapReport)
    Invoke-Logged (Join-Path $outDir 'crap.log') $crapArguments | Out-Null
    if (-not (Test-Path $crapReport)) { throw "Crap4DotNet produced no report; see $OutputFolder\crap.log." }

    $methods = @((ConvertFrom-Json ([System.IO.File]::ReadAllText($crapReport))).methods | ForEach-Object {
        $relative = Get-RelativeSourcePath $_.filePath
        [pscustomobject]@{
            Project    = Get-CanonicalProjectName (Get-ProjectName $relative)
            Method     = "$($_.className).$($_.methodName)"
            Signature  = $_.signature
            File       = $relative
            Line       = [int] $_.lineNumber
            Complexity = [int] $_.complexity
            ToolCov    = [double] $_.coverage
            ToolCrap   = [double] $_.crap
        }
    })

    # Merged lines grouped per file for span lookups.
    $linesByFile = @{}
    foreach ($row in $mergedRows) {
        if (-not $linesByFile.ContainsKey($row.File)) { $linesByFile[$row.File] = New-Object System.Collections.Generic.List[object] }
        $linesByFile[$row.File].Add($row)
    }

    $recomputed = foreach ($group in ($methods | Group-Object File)) {
        $sorted = @($group.Group | Sort-Object Line)
        for ($i = 0; $i -lt $sorted.Count; $i++) {
            $method = $sorted[$i]
            # A method owns its lines up to the next method in the same file.
            $end = [int]::MaxValue
            if ($i + 1 -lt $sorted.Count) { $end = $sorted[$i + 1].Line - 1 }

            $span = @()
            if ($linesByFile.ContainsKey($method.File)) {
                $span = @($linesByFile[$method.File] | Where-Object { $_.Line -ge $method.Line -and $_.Line -le $end })
            }
            if ($span.Count -gt 0) {
                $coverage = @($span | Where-Object { $_.Covered }).Count / $span.Count
                $source = 'merged'
            }
            else {
                $coverage = $method.ToolCov
                $source = 'tool'
            }
            $cc = $method.Complexity
            $crap = [math]::Pow($cc, 2) * [math]::Pow(1 - $coverage, 3) + $cc

            [pscustomobject]@{
                Project    = $method.Project
                Method     = $method.Method
                Signature  = $method.Signature
                File       = $method.File
                Line       = $method.Line
                Complexity = $cc
                Coverage   = [math]::Round($coverage, 3)
                Crap       = [math]::Round($crap, 1)
                ToolCrap   = [math]::Round($method.ToolCrap, 1)
                Source     = $source
            }
        }
    }
    $recomputed = @($recomputed | Sort-Object @{ Expression = 'Crap'; Descending = $true }, Project, Method)
    $recomputed | Export-Csv (Join-Path $outDir 'crap-recomputed.csv') @csvOptions

    $offenders = @($recomputed | Where-Object { $checkedProjects -contains $_.Project -and $_.Crap -gt $MaxCrap })
    foreach ($offender in $offenders) { $failures.Add("$($offender.Project) $($offender.Method) CRAP $($offender.Crap) > $MaxCrap.") }
    $excludedOffenders = @($recomputed | Where-Object { $ExcludedProjects -contains $_.Project -and $_.Crap -gt $MaxCrap })

    # ---- 5. Report ----
    Write-Host ''
    Write-Host "Line coverage per project (minimum $MinLineCoverage%; excluded: $($ExcludedProjects -join ', '))"
    $coverageTable | Format-Table -AutoSize | Out-String -Width 200 | Write-Host

    Write-Host "Methods with CRAP > $MaxCrap in checked backend projects: $($offenders.Count)"
    if ($offenders.Count -gt 0) {
        $offenders | Format-Table Project, Method, Complexity, Coverage, Crap, ToolCrap, Source -AutoSize | Out-String -Width 200 | Write-Host
    }
    if ($excludedOffenders.Count -gt 0) {
        Write-Host "Not checked (excluded projects): $(@($excludedOffenders | ForEach-Object { "$($_.Project) $($_.Method) $($_.Crap)" }) -join '; ')"
    }
    Write-Host "Outputs: $OutputFolder (coverage\*.cobertura.xml, merged-coverage.csv, crap-report.json, crap-recomputed.csv, logs)"
    Write-Host ''

    if ($failures.Count -gt 0) {
        Write-Host "Quality gate FAILED ($($failures.Count) problem(s)):" -ForegroundColor Red
        foreach ($failure in $failures) { Write-Host "  - $failure" -ForegroundColor Red }
        exit 1
    }

    Write-Host 'Quality gate passed.' -ForegroundColor Green
    exit 0
}
finally {
    Pop-Location
}
