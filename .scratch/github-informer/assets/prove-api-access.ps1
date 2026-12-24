# Prove API access to one Watched Repo, using a non-interactive credential (e.g. a fine-grained PAT).
# Runs on Windows PowerShell 5.1 and PowerShell 7. The token is read from a hidden prompt,
# kept only in memory, and never printed or written to disk.
param(
    [string]$Repo = 'OrgRootName/repo35',
    [string]$ApiBase = 'https://api.github.com'
)

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$secure = Read-Host -Prompt 'Paste the token (input hidden)' -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
    $token = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}

$headers = @{
    Authorization          = "Bearer $token"
    Accept                 = 'application/vnd.github+json'
    'X-GitHub-Api-Version' = '2022-11-28'
    'User-Agent'           = 'GitHubInformer-access-check'
}

$endpoints = [ordered]@{
    'Dependabot'      = 'dependabot/alerts?state=open&per_page=100&classification=general,malware'
    'Code Quality'    = 'code-scanning/alerts?state=open&per_page=100'
    'Secret scanning' = 'secret-scanning/alerts?state=open&per_page=100&hide_secret=true'
    'Open PRs'        = 'pulls?state=open&per_page=100'
}

# Error responses are HttpWebResponse on Windows PowerShell 5.1 but HttpResponseMessage on PowerShell 7,
# whose headers have no string indexer.
function Get-ErrorHeader($Response, [string]$Name) {
    if ($Response -is [System.Net.WebResponse]) {
        return $Response.Headers[$Name]
    }
    $values = $null
    if ($Response.Headers.TryGetValues($Name, [ref]$values)) {
        return ($values -join ',')
    }
    return $null
}

$results = foreach ($name in $endpoints.Keys) {
    $uri = "$ApiBase/repos/$Repo/$($endpoints[$name])"
    $row = [ordered]@{ Endpoint = $name; Status = $null; Items = $null; RateLimit = $null; SsoHeader = $null; AcceptedPermissions = $null; Error = $null }
    try {
        $response = Invoke-WebRequest -Uri $uri -Headers $headers -UseBasicParsing -ErrorAction Stop
        $row.Status = [int]$response.StatusCode
        $row.Items = (ConvertFrom-Json -InputObject $response.Content).Count
        $row.RateLimit = $response.Headers['X-RateLimit-Limit'] -join ','
    }
    catch {
        $resp = $_.Exception.Response
        if ($resp) {
            $row.Status = [int]$resp.StatusCode
            $row.SsoHeader = Get-ErrorHeader $resp 'X-GitHub-SSO'
            $row.AcceptedPermissions = Get-ErrorHeader $resp 'X-Accepted-GitHub-Permissions'
        }
        $row.Error = ($_.ErrorDetails.Message, $_.Exception.Message | Where-Object { $_ } | Select-Object -First 1) -replace '\s+', ' '
        if ($row.Error -and $row.Error.Length -gt 160) { $row.Error = $row.Error.Substring(0, 160) }
    }
    [pscustomobject]$row
}

$token = $null
$headers = $null

"Repo: $Repo   Machine: $env:COMPUTERNAME   Time: $(Get-Date -Format s)"
$results | Format-Table -AutoSize | Out-String -Width 220
