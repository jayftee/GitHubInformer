<#
.SYNOPSIS
    Registers, updates or removes the GitHub Informer Collector Windows Service.

.DESCRIPTION
    Run elevated on the server, from the Collector's folder (app\Collector), where this script ships next to
    GitHubInformer.Collector.exe.

    Install (the default) is idempotent: it creates the service when it is missing, or updates an existing one, and
    applies the decided settings:
      - start mode Automatic (Delayed Start);
      - recovery: restart after 1 minute on the first and second failure, failure counter reset daily, and the
        failure flag on, so a fatal exit (for example invalid settings) also counts as a failure;
      - the Event Log source "GitHub Informer Collector" in the Application log, registered when missing.
    Then it starts the service and waits until it is Running (unless -NoStart).

    The account is either a regular domain service account (-Credential) or a group Managed Service Account
    (-GmsaAccount, name ending in '$', no password). The password is set through WMI, never on a command line.
    The account also needs the "Log on as a service" right.

    -Uninstall stops and deletes the service; -RemoveEventLogSource also removes the Event Log source.
    -WhatIf shows every change without making it.

.PARAMETER Credential
    The domain service account the Collector runs as, e.g. (Get-Credential 'DOMAIN\svc-githubinformer').

.PARAMETER GmsaAccount
    A group Managed Service Account the Collector runs as, e.g. 'DOMAIN\gmsa-githubinformer$'.

.PARAMETER ExePath
    The Collector executable. Defaults to GitHubInformer.Collector.exe next to this script.

.PARAMETER NoStart
    Register or update the service without starting it.

.PARAMETER Uninstall
    Stop and delete the service.

.PARAMETER RemoveEventLogSource
    With -Uninstall, also remove the Event Log source.

.EXAMPLE
    .\install-collector-service.ps1 -Credential (Get-Credential 'DOMAIN\svc-githubinformer')

.EXAMPLE
    .\install-collector-service.ps1 -GmsaAccount 'DOMAIN\gmsa-githubinformer$'

.EXAMPLE
    .\install-collector-service.ps1 -GmsaAccount 'DOMAIN\gmsa-githubinformer$' -WhatIf

.EXAMPLE
    .\install-collector-service.ps1 -Uninstall
#>
[CmdletBinding(SupportsShouldProcess = $true, DefaultParameterSetName = 'Credential')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Credential')]
    [System.Management.Automation.PSCredential]
    $Credential,

    [Parameter(Mandatory = $true, ParameterSetName = 'Gmsa')]
    [ValidatePattern('^[^\\]+\\[^\\]+\$$')]
    [string]
    $GmsaAccount,

    [Parameter(ParameterSetName = 'Credential')]
    [Parameter(ParameterSetName = 'Gmsa')]
    [string]
    $ExePath = (Join-Path $PSScriptRoot 'GitHubInformer.Collector.exe'),

    [Parameter(ParameterSetName = 'Credential')]
    [Parameter(ParameterSetName = 'Gmsa')]
    [switch]
    $NoStart,

    [Parameter(Mandatory = $true, ParameterSetName = 'Uninstall')]
    [switch]
    $Uninstall,

    [Parameter(ParameterSetName = 'Uninstall')]
    [switch]
    $RemoveEventLogSource
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Load CimCmdlets up front with -WhatIf off: on Windows PowerShell 5.1 its auto-load inherits -WhatIf and prints a
# "What if: Set Alias" line per alias, burying the real preview.
$whatIf = $WhatIfPreference
$WhatIfPreference = $false
Import-Module CimCmdlets
$WhatIfPreference = $whatIf

$serviceName = 'GitHub Informer Collector'
$eventLogSource = 'GitHub Informer Collector'
$description = 'Harvests the Watched Repos from GitHub for GitHub Informer.'

function Test-Administrator {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    return ([System.Security.Principal.WindowsPrincipal]$identity).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Invoke-ServiceControl {
    param([string[]]$Arguments)

    $output = & sc.exe @Arguments 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) {
        throw "sc.exe $($Arguments -join ' ') failed (exit code $LASTEXITCODE): $($output.Trim())"
    }
}

function Get-CollectorService {
    return Get-CimInstance -ClassName Win32_Service -Filter "Name='$serviceName'" -ErrorAction SilentlyContinue
}

function Stop-CollectorService {
    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($service -and $service.Status -ne 'Stopped' -and $PSCmdlet.ShouldProcess($serviceName, 'Stop service')) {
        Stop-Service -Name $serviceName -Force
        $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
    }
}

function Test-EventLogSource {
    try {
        return [System.Diagnostics.EventLog]::SourceExists($eventLogSource)
    }
    catch [System.Security.SecurityException] {
        # Searching every log needs elevation; only reachable here under -WhatIf without elevation.
        return $false
    }
}

if (-not $WhatIfPreference -and -not (Test-Administrator)) {
    throw 'Run this script in an elevated PowerShell (Run as administrator), or add -WhatIf to preview the changes.'
}

if ($Uninstall) {
    if (Get-CollectorService) {
        Stop-CollectorService
        if ($PSCmdlet.ShouldProcess($serviceName, 'Delete service')) {
            Invoke-ServiceControl @('delete', $serviceName)
        }
    }
    else {
        Write-Host "Service '$serviceName' is not installed."
    }

    if ($RemoveEventLogSource -and (Test-EventLogSource) -and $PSCmdlet.ShouldProcess($eventLogSource, 'Remove Event Log source')) {
        [System.Diagnostics.EventLog]::DeleteEventSource($eventLogSource)
    }

    Write-Host 'Uninstall complete.'
    return
}

$ExePath = [System.IO.Path]::GetFullPath($ExePath)
if (-not (Test-Path -LiteralPath $ExePath -PathType Leaf)) {
    throw "Collector executable not found: $ExePath"
}

if ($PSCmdlet.ParameterSetName -eq 'Gmsa') {
    $account = $GmsaAccount
    $password = ''
}
else {
    $account = $Credential.UserName
    $password = $Credential.GetNetworkCredential().Password
}

if (-not (Test-EventLogSource) -and $PSCmdlet.ShouldProcess("$eventLogSource (Application log)", 'Register Event Log source')) {
    [System.Diagnostics.EventLog]::CreateEventSource($eventLogSource, 'Application')
}

$binaryPath = '"' + $ExePath + '"'
$existing = Get-CollectorService
if ($existing) {
    Stop-CollectorService
    if ($PSCmdlet.ShouldProcess($serviceName, "Update binary path to $binaryPath")) {
        Invoke-ServiceControl @('config', $serviceName, 'binPath=', $binaryPath)
    }
}
elseif ($PSCmdlet.ShouldProcess($serviceName, "Create service for $binaryPath")) {
    New-Service -Name $serviceName -DisplayName $serviceName -BinaryPathName $binaryPath -StartupType Automatic -Description $description | Out-Null
}

if ($PSCmdlet.ShouldProcess($serviceName, "Run as $account")) {
    # Win32_Service.Change keeps the password off every command line.
    $service = Get-CollectorService
    $result = Invoke-CimMethod -InputObject $service -MethodName Change -Arguments @{ StartName = $account; StartPassword = $password }
    if ($result.ReturnValue -ne 0) {
        throw "Setting the service account to $account failed (Win32_Service.Change returned $($result.ReturnValue))."
    }
}

if ($PSCmdlet.ShouldProcess($serviceName, 'Set start mode Automatic (Delayed Start), description and recovery options')) {
    Invoke-ServiceControl @('config', $serviceName, 'start=', 'delayed-auto')
    Invoke-ServiceControl @('description', $serviceName, $description)
    Invoke-ServiceControl @('failure', $serviceName, 'reset=', '86400', 'actions=', 'restart/60000/restart/60000//')
    Invoke-ServiceControl @('failureflag', $serviceName, '1')
}

if ($NoStart) {
    Write-Host "Service '$serviceName' is registered for $ExePath (not started: -NoStart)."
    return
}

if ($PSCmdlet.ShouldProcess($serviceName, 'Start service')) {
    try {
        Start-Service -Name $serviceName
    }
    catch {
        throw ("Starting '$serviceName' failed: $($_.Exception.Message) " +
            "If this is a logon failure (error 1069), check the password and grant $account the 'Log on as a service' " +
            'right (Local Security Policy > User Rights Assignment, or the domain GPO), then run this script again.')
    }

    (Get-Service -Name $serviceName).WaitForStatus('Running', [TimeSpan]::FromSeconds(30))
    Write-Host "Service '$serviceName' is Running as $account ($ExePath)."
}
