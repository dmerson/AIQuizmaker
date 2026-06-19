<#
.SYNOPSIS
  Run the full app locally for a real click-through: API + Angular dev server.

.DESCRIPTION
  Starts the .NET API on http://localhost:5223 (Development; real Google
  verifier) in the background, waits for /health, then runs `ng serve` in the
  foreground on http://localhost:4200 with the dev proxy (web/proxy.conf.json)
  forwarding /api/* to the API. Open http://localhost:4200 and sign in with
  Google. Ctrl+C stops ng serve; the API is then stopped too.

  Prerequisites:
    - API user-secrets set (Neon, Jwt:Key, Google:ClientId, Anthropic:ApiKey).
    - The Google OAuth client must list http://localhost:4200 under
      "Authorized JavaScript origins" (Google Cloud console), or the sign-in
      prompt will not display.
    - web/ dependencies installed (npm ci).
#>
[CmdletBinding()]
param(
    [int]$ApiPort = 5223,
    [int]$WebPort = 4200
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$apiProj  = Join-Path $repoRoot 'api'
$webDir   = Join-Path $repoRoot 'web'
$apiBase  = "http://localhost:$ApiPort"
$apiProc  = $null
$outLog   = Join-Path $env:TEMP 'quizmaker-dev-api.out.log'
$errLog   = Join-Path $env:TEMP 'quizmaker-dev-api.err.log'

function Info($m) { Write-Host "[dev] $m" -ForegroundColor Cyan }

try {
    Info "Starting API on $apiBase (Development)..."
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = $apiBase
    $apiProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList @('run', '--project', $apiProj, '--no-launch-profile') `
        -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput $outLog -RedirectStandardError $errLog

    Info "Waiting for /health..."
    $healthy = $false
    $deadline = (Get-Date).AddSeconds(120)
    while ((Get-Date) -lt $deadline) {
        if ($apiProc.HasExited) { throw "API exited early (code $($apiProc.ExitCode)). See $errLog" }
        Start-Sleep -Milliseconds 800
        try {
            if ((Invoke-RestMethod -Uri "$apiBase/health" -TimeoutSec 3).status -eq 'ok') { $healthy = $true; break }
        } catch { }
    }
    if (-not $healthy) { throw "API did not become healthy. See $errLog" }
    Info "API healthy."

    Info "Starting Angular dev server on http://localhost:$WebPort (proxying /api -> $apiBase)..."
    Info "Open http://localhost:$WebPort and sign in with Google. Press Ctrl+C to stop."
    Push-Location $webDir
    try {
        & npx ng serve --port $WebPort
    } finally {
        Pop-Location
    }
}
catch {
    Write-Host "[dev] ERROR: $($_.Exception.Message)" -ForegroundColor Red
    if (Test-Path $errLog) { Write-Host "----- API stderr (tail) -----" -ForegroundColor DarkGray; Get-Content $errLog -Tail 20 | Write-Host -ForegroundColor DarkGray }
}
finally {
    if ($apiProc -and -not $apiProc.HasExited) {
        Info "Stopping API (pid $($apiProc.Id))..."
        try { Stop-Process -Id $apiProc.Id -Force -ErrorAction SilentlyContinue } catch { }
    }
    Remove-Item Env:\ASPNETCORE_URLS -ErrorAction SilentlyContinue
}
