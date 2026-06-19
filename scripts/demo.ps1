<#
.SYNOPSIS
  T28 first-shippable-slice end-to-end demo.

.DESCRIPTION
  Starts the real QuizMaker API binary locally (with Google sign-in STUBBED via
  Auth:StubGoogleVerifier so no browser/OAuth is needed), then drives the full
  user journey through the deployed HTTP endpoints:

    sign in -> paste a passage -> AI generates concepts + questions ->
    fetch the due reviews -> review one multiple-choice card with grade "good"

  and asserts the server-rendered next_review_at shifted forward by one day
  (interval_days == 1 for a first "good"). The SPA is built (deployable artifact)
  unless -SkipWeb is given. The script's EXIT CODE is the gate: 0 = pass.

  Requires user-secrets to be configured for the api project (Neon connection,
  Jwt:Key, Anthropic:ApiKey). Google:ClientId is NOT needed (stub is used).

.NOTES
  This hits the real Neon dev DB and makes a real Anthropic API call.
#>
[CmdletBinding()]
param(
    [int]$ApiPort = 5223,
    [switch]$SkipWeb
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$apiProj  = Join-Path $repoRoot 'api'
$webDir   = Join-Path $repoRoot 'web'
$base     = "http://localhost:$ApiPort"
$apiProc  = $null
$outLog   = Join-Path $env:TEMP "quizmaker-demo-api.out.log"
$errLog   = Join-Path $env:TEMP "quizmaker-demo-api.err.log"

function Info($m)  { Write-Host "[demo] $m" -ForegroundColor Cyan }
function Pass($m)  { Write-Host "[demo] PASS: $m" -ForegroundColor Green }
function Fail($m)  { Write-Host "[demo] FAIL: $m" -ForegroundColor Red }

try {
    # ── 0. Build the SPA (deployable artifact) ───────────────────────────────
    if (-not $SkipWeb) {
        if (Test-Path (Join-Path $webDir 'node_modules')) {
            Info "Building the Angular SPA (ng build)..."
            Push-Location $webDir
            try { & npm run build 2>&1 | Out-Null; if ($LASTEXITCODE -ne 0) { throw "SPA build failed (exit $LASTEXITCODE)." } }
            finally { Pop-Location }
            Pass "SPA build succeeded."
        } else {
            Info "web/node_modules missing - skipping SPA build (run 'npm ci' in web/ to include it). Use -SkipWeb to silence."
        }
    }

    # ── 1. Start the API with Google sign-in stubbed ─────────────────────────
    Info "Starting API on $base (Google sign-in stubbed)..."
    $env:ASPNETCORE_ENVIRONMENT  = 'Development'
    $env:ASPNETCORE_URLS         = $base
    $env:Auth__StubGoogleVerifier = 'true'
    $env:Auth__StubGoogleSub      = 'demo-sub-e2e'
    $env:Auth__StubGoogleEmail    = 'demo-e2e@example.com'
    $env:Auth__StubGoogleName     = 'Demo E2E User'

    $apiProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList @('run', '--project', $apiProj, '--no-launch-profile') `
        -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput $outLog -RedirectStandardError $errLog

    # ── 2. Wait for health ───────────────────────────────────────────────────
    Info "Waiting for /health..."
    $healthy  = $false
    $deadline = (Get-Date).AddSeconds(120)
    while ((Get-Date) -lt $deadline) {
        if ($apiProc.HasExited) { throw "API process exited early (code $($apiProc.ExitCode)). See $errLog" }
        Start-Sleep -Milliseconds 800
        try {
            $h = Invoke-RestMethod -Uri "$base/health" -TimeoutSec 3
            if ($h.status -eq 'ok') { $healthy = $true; break }
        } catch { }
    }
    if (-not $healthy) { throw "API did not become healthy within timeout. See $errLog" }
    Pass "API is healthy."

    # ── 3. Sign in (stubbed Google) ──────────────────────────────────────────
    Info "Signing in via stubbed Google..."
    $signin = Invoke-RestMethod -Method Post -Uri "$base/auth/google/callback" `
        -ContentType 'application/json' -Body (@{ idToken = 'stub-token' } | ConvertTo-Json)
    $token = $signin.accessToken
    if ([string]::IsNullOrWhiteSpace($token)) { throw "No accessToken returned from sign-in." }
    $headers = @{ Authorization = "Bearer $token" }
    Pass "Signed in; got access token."

    # ── 4. Paste a passage -> generate ───────────────────────────────────────
    Info "Pasting a passage and generating questions (real Anthropic call)..."
    $passage = @'
Photosynthesis is the process by which green plants and some other organisms
convert light energy into chemical energy. Chlorophyll, the green pigment in
chloroplasts, absorbs sunlight. In the light-dependent reactions, water is split
and oxygen is released, producing ATP and NADPH. In the Calvin cycle, carbon
dioxide is fixed into glucose using that ATP and NADPH. The overall process
sustains nearly all life by producing the oxygen we breathe and the energy in food.
'@
    $created = Invoke-RestMethod -Method Post -Uri "$base/sources" -Headers $headers `
        -ContentType 'application/json' -Body (@{ text = $passage } | ConvertTo-Json)
    $qCount = @($created.questions).Count
    if ($qCount -lt 1) { throw "Generation produced no questions." }
    Pass "Generated source #$($created.id) with $(@($created.concepts).Count) concepts and $qCount questions."

    # ── 5. Fetch due reviews; pick an MC card ────────────────────────────────
    Info "Fetching /reviews/due..."
    # NOTE: assign the response to a variable FIRST, then wrap with @(...).
    # Invoke-RestMethod emits a JSON array as a single pipeline object, so
    # @(Invoke-RestMethod ...) double-wraps it; @($var) unrolls correctly.
    $dueResp = Invoke-RestMethod -Method Get -Uri "$base/reviews/due" -Headers $headers
    $due = @($dueResp)
    if ($due.Count -lt 1) { throw "No due questions returned." }

    $card = $null
    foreach ($q in $due) { if ($q.kind -eq 'multiple_choice') { $card = $q; break } }
    if ($null -ne $card) {
        Info "Reviewing multiple-choice card #$([int]$card.id)."
    } else {
        $card = $due[0]
        Info "No multiple_choice card in this generation; reviewing a '$($card.kind)' card instead (SM-2 gate is kind-agnostic)."
    }
    $questionId = [int]$card.id

    # ── 6. Review the card with "good"; assert next_review_at +1 day ─────────
    Info "Submitting grade 'good' for question #$questionId..."
    $ans = Invoke-RestMethod -Method Post -Uri "$base/reviews/answer" -Headers $headers `
        -ContentType 'application/json' -Body (@{ question_id = $questionId; grade = 'good' } | ConvertTo-Json)

    $interval = [int]$ans.intervalDays
    $last     = [datetime]$ans.lastReviewedAt
    $next     = [datetime]$ans.nextReviewAt
    $shift    = ($next - $last).TotalDays

    Info "Server returned: intervalDays=$interval, lastReviewedAt=$($last.ToString('o')), nextReviewAt=$($next.ToString('o'))"

    if ($interval -ne 1) { throw "Expected intervalDays == 1 for a first 'good', got $interval." }
    if ([math]::Abs($shift - 1.0) -gt 0.01) { throw "Expected next_review_at to shift +1 day, got $([math]::Round($shift,4)) days." }

    Pass "next_review_at shifted forward by exactly one day (interval_days == 1)."
    Write-Host ""
    Pass "END-TO-END DEMO SUCCEEDED."
    exit 0
}
catch {
    Write-Host ""
    Fail $_.Exception.Message
    if (Test-Path $errLog) { Write-Host "----- API stderr (tail) -----" -ForegroundColor DarkGray; Get-Content $errLog -Tail 25 | Write-Host -ForegroundColor DarkGray }
    exit 1
}
finally {
    if ($apiProc -and -not $apiProc.HasExited) {
        Info "Stopping API (pid $($apiProc.Id))..."
        try { Stop-Process -Id $apiProc.Id -Force -ErrorAction SilentlyContinue } catch { }
    }
    Remove-Item Env:\Auth__StubGoogleVerifier, Env:\Auth__StubGoogleSub, Env:\Auth__StubGoogleEmail, Env:\Auth__StubGoogleName -ErrorAction SilentlyContinue
}
