<#
.SYNOPSIS
  DEP-1 post-deploy probe: assert the deployed API answers GET /health with 200.

.DESCRIPTION
  Hits <BaseUrl>/health and exits 0 only if the status code is 200 and the body
  is {"status":"ok"}. The exit code is the gate (T35 / DEP-1 AC1). Retries a few
  times to tolerate Render free-tier cold starts.

.EXAMPLE
  pwsh scripts/probe-render.ps1 -BaseUrl https://quizmaker-api.onrender.com
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BaseUrl,
    [int]$Retries = 6,
    [int]$DelaySeconds = 10
)

$ErrorActionPreference = 'Stop'
$url = "$($BaseUrl.TrimEnd('/'))/health"

for ($attempt = 1; $attempt -le $Retries; $attempt++) {
    try {
        Write-Host "[probe-render] GET $url (attempt $attempt/$Retries)..."
        $resp = Invoke-WebRequest -UseBasicParsing -Uri $url -TimeoutSec 30
        if ($resp.StatusCode -eq 200 -and $resp.Content -match '"status"\s*:\s*"ok"') {
            Write-Host "[probe-render] PASS: 200 OK from $url" -ForegroundColor Green
            exit 0
        }
        Write-Host "[probe-render] Unexpected: HTTP $($resp.StatusCode) body=$($resp.Content)"
    }
    catch {
        Write-Host "[probe-render] attempt $attempt failed: $($_.Exception.Message)"
    }
    if ($attempt -lt $Retries) { Start-Sleep -Seconds $DelaySeconds }
}

Write-Host "[probe-render] FAIL: $url did not return a healthy 200 after $Retries attempts." -ForegroundColor Red
exit 1
