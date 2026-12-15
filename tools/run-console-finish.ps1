<#
.SYNOPSIS
    Regenerate the CONSOLE-FINISH console evidence frames and plan-parse log
    (backlog P2-8, ledger #41 closing batch).

.DESCRIPTION
    Builds the solution in Debug, then launches the desktop app once with the
    DS_UI_CONSOLEFIN=1 self-check gate. The harness connects to the four probe
    databases, parses explain plans, seeds the star-expand table and renders
    every scenario frame through an offscreen RenderTargetBitmap. The runner
    waits for the CONSOLEFIN summary line in the redirected stdout, then writes
    plan-parse.log (CONSOLEFIN / PLANDB / STAR / SHOT lines) and capture.txt.

    The session screen DC is unavailable (CopyFromScreen reports an invalid
    handle), so every frame is an offscreen RTB fallback; no real-screen pixel
    value is fabricated. Frames the harness does not produce are left out and
    listed as uncollected in capture.txt.

    Only one build/smoke may run at a time: the script refuses if another
    DataSurf process is alive. bin/obj under src/probe/tests is cleaned before
    the build to keep C: free.

.PARAMETER Configuration
    Build configuration, default Debug.

.PARAMETER OutDir
    Evidence output directory; default artifacts/ui-console-finish.

.PARAMETER TimeoutSeconds
    Seconds to wait for the CONSOLEFIN summary line, default 180.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Debug",
    [string]$OutDir = "",
    [int]$TimeoutSeconds = 180
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "DataSurf.slnx"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "artifacts\ui-console-finish"
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# Refuse to run concurrently with another live DataSurf process.
$busy = Get-Process -Name DataSurf -ErrorAction SilentlyContinue
if ($busy) {
    throw "Another DataSurf process is already running (pid $($busy.Id -join ',')). Stop it before capturing."
}

# Clean bin/obj before the build (disk space gate).
foreach ($root in @("src", "probe", "tests")) {
    $rootPath = Join-Path $repoRoot $root
    if (Test-Path $rootPath) {
        Get-ChildItem $rootPath -Recurse -Directory -Include bin,obj -ErrorAction SilentlyContinue |
            Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "[console-finish] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[console-finish] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\$Configuration\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[console-finish] EXE NOT FOUND: $exe"
    exit 4
}

function Stop-EvidenceProcess {
    param($process)
    if ($process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $process.WaitForExit(3000) | Out-Null
    }
}

$stdoutLog = Join-Path $OutDir "desktop-stdout.log"
$stderrLog = Join-Path $OutDir "desktop-stderr.log"
foreach ($log in @($stdoutLog, $stderrLog)) {
    if (Test-Path $log) { Remove-Item $log -Force }
}

# Persisted connections are backed up and emptied for the run, mirroring the
# smoke2 isolation rule, then restored afterwards; the local real datasources
# are not modified.
$storeDir = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::ApplicationData)) "DataSurf"
$connPath = Join-Path $storeDir "connections.json"
$connBak = Join-Path $OutDir "connections.bak.json"
$hadBackup = Test-Path $connPath
if ($hadBackup) {
    Copy-Item $connPath $connBak -Force
}
Set-Content -Path $connPath -Value '{"connections":[]}' -Encoding UTF8

try {
    # DS_UI_SHOT is the self-check entry gate: the callback attaches only when it is non-null.
    $env:DS_UI_SHOT = Join-Path $OutDir "host-placeholder.png"
    $env:DS_UI_CONSOLEFIN = "1"
    $env:DS_UI_HOLD = "1"
    $env:DS_UI_CONSOLEFIN_SHOT = $OutDir
    $env:DS_PROVIDER = "postgres"
    $env:DS_CONN = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"

    Write-Host "[console-finish] start $exe out=$OutDir"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
        -PassThru -WindowStyle Hidden

    $summaryLine = $null
    for ($i = 0; $i -lt $TimeoutSeconds; $i++) {
        Start-Sleep -Seconds 1
        if (Test-Path $stdoutLog) {
            $match = Select-String -Path $stdoutLog -Pattern '^CONSOLEFIN ' | Select-Object -Last 1
            if ($match) { $summaryLine = $match.Line; break }
        }
        if ($proc.HasExited) { break }
    }

    Start-Sleep -Seconds 2
    Stop-EvidenceProcess $proc
}
finally {
    if ($hadBackup) {
        Copy-Item $connBak $connPath -Force
    }
    else {
        Remove-Item $connPath -Force -ErrorAction SilentlyContinue
    }
}

# Collect the evidence lines into plan-parse.log.
$evidencePattern = '^(CONSOLEFIN|PLANDB|STAR|SHOT) '
$evidenceLines = @()
if (Test-Path $stdoutLog) {
    $evidenceLines = Select-String -Path $stdoutLog -Pattern $evidencePattern | ForEach-Object { $_.Line }
}
$stamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss zzz"
$planLog = Join-Path $OutDir "plan-parse.log"
$planLogLines = @(
    "# CONSOLE-FINISH plan-parse evidence",
    "captured-at=$stamp",
    "capture=offscreen-rtb",
    "scale=1.0",
    "theme=light",
    ""
)
$planLogLines += $evidenceLines
Set-Content -Path $planLog -Value $planLogLines -Encoding UTF8

# Produced frames for the capture record.
$planFrames = @(Get-ChildItem -Path $OutDir -Filter "plan-*-light-100.png" -ErrorAction SilentlyContinue)
$finalShell = @(Get-ChildItem -Path $OutDir -Filter "final-shell.png" -ErrorAction SilentlyContinue)
$selfcheckDir = Join-Path $OutDir "selfcheck"
$selfcheckFrames = @()
if (Test-Path $selfcheckDir) {
    $selfcheckFrames = @(Get-ChildItem -Path $selfcheckDir -Filter "*.png" -ErrorAction SilentlyContinue)
}

$captureLines = @(
    "capture=offscreen-rtb",
    "captured-at=$stamp",
    "gate=DS_UI_CONSOLEFIN=1",
    "shot-dir=DS_UI_CONSOLEFIN_SHOT",
    "scale=1.0",
    "theme=light",
    "screen-dc=unavailable: CopyFromScreen reported an invalid handle; RDP redirected desktop surface is not capturable.",
    "plan-frames=$($planFrames.Count)",
    "final-shell=$($finalShell.Count)",
    "selfcheck-frames=$($selfcheckFrames.Count)",
    "",
    "# produced plan frames"
)
foreach ($frame in $planFrames) { $captureLines += $frame.Name }
$captureLines += ""
$captureLines += "# produced main shell frame"
foreach ($frame in $finalShell) { $captureLines += $frame.Name }
$captureLines += ""
$captureLines += "# produced selfcheck frames"
foreach ($frame in $selfcheckFrames) { $captureLines += $frame.Name }

$captureLines += ""
$captureLines += "# uncollected: frames the harness did not render in this run"
$captureLines += "- 活库计划树帧（PG/MySQL/MSSQL）：远端探针 10.0.0.10 三端口 TCP 拒绝连接，当前门控不可产出；待网络恢复后按本脚本同口径复采。"
$captureLines += "- 活库结果网格数据帧：无会话数据，当前门控不可产出。"
$captureLines += "- 旧台账未枚举差额帧：无对应自检场景 / 门控脚本，无旧帧可比对，登记「无对应场景」，不补帧、不套算、不拿别的帧充数。"

Set-Content -Path (Join-Path $OutDir "capture.txt") -Value $captureLines -Encoding UTF8

if (-not $summaryLine) {
    Write-Host "[console-finish] CONSOLEFIN summary line missing within ${TimeoutSeconds}s"
    exit 5
}

Write-Host "[console-finish] $summaryLine"
Write-Host "[console-finish] plan frames=$($planFrames.Count) final-shell=$($finalShell.Count) selfcheck frames=$($selfcheckFrames.Count)"
exit 0
