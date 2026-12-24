<#
.SYNOPSIS
    Publishes the Web, Collector and Cli hosts into artifacts\{Web,Collector,Cli} and packages them as one deployable zip.

.DESCRIPTION
    Runs dotnet publish (Release, framework-dependent, win-x64) for the three hosts into the git-ignored artifacts
    folder, after emptying it. It never touches a server: deploying is done by hand, following the runbooks in
    docs\operations.md.

    By default it then writes artifacts\GitHubInformer-<version>-<short commit>.zip, whose top level is Web\,
    Collector\ and Cli\ so it extracts straight into the install root's app\ folder, plus a matching .sha256 file.
    <version> is the Web project's MSBuild Version; <short commit> is the current git commit, suffixed "-dirty" when
    the working tree has uncommitted changes.

    The output never contains the Collector's appsettings.Secrets.json, a server's appsettings.Production.json or a
    database, so deploying it over app\ cannot overwrite them. The script fails, before zipping, if one ever appears.

.PARAMETER NoZip
    Publish the three folders only; skip the zip and its .sha256 file.

.EXAMPLE
    .\publish.ps1

.EXAMPLE
    .\publish.ps1 -NoZip
#>
[CmdletBinding()]
param(
    [switch]$NoZip
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$artifacts = Join-Path $PSScriptRoot 'artifacts'
$projects = [ordered]@{
    Web       = 'src\GitHubInformer.Web\GitHubInformer.Web.csproj'
    Collector = 'src\GitHubInformer.Collector\GitHubInformer.Collector.csproj'
    Cli       = 'src\GitHubInformer.Cli\GitHubInformer.Cli.csproj'
}

if (Test-Path $artifacts) {
    Remove-Item $artifacts -Recurse -Force
}

foreach ($name in $projects.Keys) {
    $output = Join-Path $artifacts $name
    Write-Host "Publishing $name to $output"
    dotnet publish (Join-Path $PSScriptRoot $projects[$name]) `
        --configuration Release `
        --runtime win-x64 `
        --self-contained false `
        --output $output `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $name (exit code $LASTEXITCODE)."
    }
}

$forbidden = @(Get-ChildItem $artifacts -Recurse -File -Include 'appsettings.Secrets.json', 'appsettings.Production.json', 'appsettings.*.local.json', 'secrets.json', '*.db')
if ($forbidden.Count -gt 0) {
    throw "Server-owned files must never be published: $($forbidden.FullName -join ', ')"
}

if ($NoZip) {
    Write-Host "Published Web, Collector and Cli to $artifacts (no zip). Deploy by hand: see docs\operations.md."
    return
}

$version = (& dotnet msbuild (Join-Path $PSScriptRoot $projects['Web']) -getProperty:Version -nologo | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($version)) {
    throw "Could not read the Web project's Version (exit code $LASTEXITCODE)."
}

$commit = (& git -C $PSScriptRoot rev-parse --short HEAD | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($commit)) {
    throw "Could not read the current git commit (exit code $LASTEXITCODE)."
}
$changes = (& git -C $PSScriptRoot status --porcelain | Out-String).Trim()
if ($changes) {
    $commit = "$commit-dirty"
}

$zipName = "GitHubInformer-$version-$commit.zip"
$zipPath = Join-Path $artifacts $zipName

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($name in $projects.Keys) {
        $folder = (Resolve-Path (Join-Path $artifacts $name)).Path
        foreach ($file in Get-ChildItem $folder -Recurse -File) {
            # Zip entries use '/' so the archive extracts the same way with any tool.
            $entry = $name + '/' + $file.FullName.Substring($folder.Length + 1).Replace('\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, $file.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal)
        }
    }
}
finally {
    $zip.Dispose()
}

$hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash
$hashPath = "$zipPath.sha256"
# Same layout as sha256sum: "<hash>  <file name>".
[System.IO.File]::WriteAllText($hashPath, "$hash  $zipName`n", (New-Object System.Text.UTF8Encoding($false)))

Write-Host "Published Web, Collector and Cli to $artifacts."
Write-Host "Package: $zipPath"
Write-Host "SHA-256: $hash"
Write-Host "Deploy by hand: see docs\operations.md."
