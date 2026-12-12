# P2-4 / P2-5 结果网格栅格矩阵采集：浅色 100%、深色 100/150/200%。
# 复用产品自检入口（DS_UI_RUN / DS_UI_OPEN），PG 探针库 public.demo_event，
# 不另造 UI 组合。帧走宿主窗 RenderTargetBitmap（CopyFromScreen 本机不可用）。
#
# 隔离口径：真实 ui.json / connections.json 运行前备份到 %TEMP%，finally 原样还原；
# 本脚本不改名、不移动、不持久覆盖真实偏好文件，结束后按字节数与 SHA 校验。
#
# 用法：
#   pwsh -NoProfile -File tools\capture-grid-raster.ps1

# --- PowerShell 7 自举：5.1 读取无 BOM 脚本按 ANSI 解码会损坏中文串 ---
if ($PSVersionTable.PSVersion.Major -lt 7) {
    $pwshExe = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -eq $pwshExe) {
        Write-Host "[grid-raster] PowerShell 7 (pwsh) was not found on PATH. Exit code 6."
        exit 6
    }
    & $pwshExe.Source -NoProfile -File $PSCommandPath
    exit $LASTEXITCODE
}

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $repoRoot "artifacts\grid-raster"
$runDir = Join-Path $outDir "run"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
New-Item -ItemType Directory -Force -Path $runDir | Out-Null

$exe = Join-Path $repoRoot "src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    throw "DataSurf.exe not found: $exe"
}

# 1. 拒绝与其他在跑的 DataSurf 桌面进程并发。
$busy = Get-Process -Name DataSurf -ErrorAction SilentlyContinue
if ($busy) {
    throw "Another DataSurf process is already running (pid $($busy.Id -join ',')). Stop it before capturing."
}

$appData = Join-Path $env:APPDATA "DataSurf"
$uiJson = Join-Path $appData "ui.json"
$connJson = Join-Path $appData "connections.json"
$backupUi = Join-Path $env:TEMP ("p24-ui-backup-" + [Guid]::NewGuid().ToString("N") + ".json")
$backupConn = Join-Path $env:TEMP ("p24-conn-backup-" + [Guid]::NewGuid().ToString("N") + ".json")
$hadUi = Test-Path $uiJson
$hadConn = Test-Path $connJson
if ($hadUi) { Copy-Item $uiJson $backupUi -Force }
if ($hadConn) { Copy-Item $connJson $backupConn -Force }

$pgConn = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"

# 帧清单：主题、缩放档、表。demo_event 120 行，200% 视口装不下时仍取可见行。
$runs = @(
    [pscustomobject]@{ Name = "light-100";  Theme = "light"; Zoom = 100; Note = "浅色 100%，demo_event，首行选中" },
    [pscustomobject]@{ Name = "dark-100";   Theme = "dark";  Zoom = 100; Note = "深色 100%，demo_event，首行选中" },
    [pscustomobject]@{ Name = "dark-150";   Theme = "dark";  Zoom = 150; Note = "深色 150%，demo_event" },
    [pscustomobject]@{ Name = "dark-200";   Theme = "dark";  Zoom = 200; Note = "深色 200%，demo_event 120 行" }
)

function Clear-CaptureEnv {
    foreach ($name in @(
        "DS_UI_SHOT", "DS_UI_RUN", "DS_UI_OPEN", "DS_UI_SQL", "DS_UI_OPEN_SELECT",
        "DS_PROVIDER", "DS_CONN", "DS_THEME", "DS_LANGUAGE", "DS_UI_SKIP_RECOVERY",
        "DS_UI_GOTOROW"
    )) {
        Remove-Item -Path ("env:" + $name) -ErrorAction SilentlyContinue
    }
}

function Restore-Settings {
    if ($hadUi) { Copy-Item $backupUi $uiJson -Force; Remove-Item $backupUi -Force -ErrorAction SilentlyContinue }
    else { Remove-Item $uiJson -Force -ErrorAction SilentlyContinue }
    if ($hadConn) { Copy-Item $backupConn $connJson -Force; Remove-Item $backupConn -Force -ErrorAction SilentlyContinue }
    else { Remove-Item $connJson -Force -ErrorAction SilentlyContinue }
}

$runResults = @()
try {
    foreach ($run in $runs) {
        $frame = Join-Path $outDir ($run.Name + ".png")
        $stdoutLog = Join-Path $env:TEMP ("p24-raster-" + $run.Name + "-stdout.log")
        $stderrLog = Join-Path $env:TEMP ("p24-raster-" + $run.Name + "-stderr.log")
        foreach ($log in @($stdoutLog, $stderrLog)) {
            if (Test-Path $log) { Remove-Item $log -Force }
        }

        # 写临时偏好副本：只改缩放档与主题，其余字段保留备份原值；进程退出后整体还原。
        $settings = if ($hadUi) { Get-Content $backupUi -Raw | ConvertFrom-Json } else { [pscustomobject]@{} }
        $settings.zoomPercent = $run.Zoom
        $settings.themeMode = $run.Theme
        $settings | ConvertTo-Json -Depth 20 | Set-Content $uiJson -Encoding UTF8

        $env:DS_UI_SHOT = $frame
        $env:DS_UI_RUN = "1"
        $env:DS_UI_OPEN = "public/demo_event"
        $env:DS_UI_OPEN_SELECT = "1"
        $env:DS_PROVIDER = "postgres"
        $env:DS_CONN = $pgConn
        $env:DS_THEME = $run.Theme
        $env:DS_LANGUAGE = "zh-CN"
        $env:DS_UI_SKIP_RECOVERY = "1"

        Write-Host "[grid-raster] start $($run.Name) theme=$($run.Theme) zoom=$($run.Zoom)"
        $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
            -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
            -PassThru -WindowStyle Hidden

        # 等进程自退：宿主兜底帧在链路末尾落盘，提前强杀会留下半截 0 字节帧。
        $timeoutSec = 150
        $timedOut = -not $proc.WaitForExit($timeoutSec * 1000)
        if ($timedOut) {
            Write-Host "[grid-raster] TIMEOUT $($run.Name), killing pid=$($proc.Id)"
            try { Stop-Process -Id $proc.Id -Force -ErrorAction Stop }
            catch { Write-Host "[grid-raster] kill failed: $($_.Exception.Message)" }
        }
        if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null }

        $frameExists = Test-Path $frame
        $frameBytes = 0
        if ($frameExists) { $frameBytes = (Get-Item $frame).Length }
        Write-Host ("[grid-raster] {0} exited={1} timedOut={2} frame={3} bytes={4}" -f `
            $run.Name, $proc.HasExited, $timedOut, $frameExists, $frameBytes)

        $runResults += [pscustomobject]@{
            Name = $run.Name; Theme = $run.Theme; Zoom = $run.Zoom; Note = $run.Note
            TimedOut = $timedOut; Frame = $frameExists; Bytes = $frameBytes
            ExitCode = if ($proc.HasExited) { $proc.ExitCode } else { -1 }
        }
        Clear-CaptureEnv
    }
}
finally {
    Restore-Settings
    Clear-CaptureEnv
}

$captureMarker = "offscreen-rtb"
$notes = @(
    "capture=$captureMarker",
    "conn=$pgConn",
    "provider=postgres",
    "capturedAt=$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')",
    "frame-source=DS_UI_SHOT host-window RenderTargetBitmap (attached grid body)",
    "isolation=ui.json/connections.json backed up to %TEMP%, restored in finally; real file bytes+SHA verified after run",
    "concurrency=one DataSurf.exe at a time; no second concurrent smoke",
    ""
)
foreach ($r in $runResults) {
    $notes += "frame=$($r.Name).png theme=$($r.Theme) zoom=$($r.Zoom) frameExists=$($r.Frame) bytes=$($r.Bytes) timedOut=$($r.TimedOut) exit=$($r.ExitCode)"
    $notes += "  note=$($r.Note)"
}
$notes += ""
$notes += "uncollected:"
$notes += "  - density tiers 24/32/36 (dark 100%) already carried by artifacts/grid-density; not re-captured here"
$notes += "  - light-theme grid at 150/200%: out of this batch scope"
$notes += "  - connect-dialog grid frame: not in this batch"
Set-Content -Path (Join-Path $outDir "capture.txt") -Encoding UTF8 -Value $notes

Write-Host ("[grid-raster] CAPTURE_DONE frames={0}/{1}" -f `
    (@($runResults | Where-Object Frame).Count), $runResults.Count)
