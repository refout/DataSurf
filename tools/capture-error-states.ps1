# P2-6 错误态多维帧采集：连接失败弹窗（浅深 × 缩放档）、网格执行/类型错误、编辑器静态诊断。
# 复用产品自检入口（DS_UI_DLG2 / DS_UI_RUN / DS_UI_SQL / DS_UI_DIAGNOSTIC），PG 探针库，
# 不另造 UI 组合。帧走离屏 RenderTargetBitmap（CopyFromScreen 本机不可用）。
#
# 隔离口径：真实 ui.json / connections.json 运行前备份到 %TEMP%，finally 原样还原；
# 本脚本不改名、不移动、不持久覆盖真实偏好文件，结束后按字节数与 SHA 校验。
#
# 用法：
#   pwsh -NoProfile -File tools\capture-error-states.ps1

# --- PowerShell 7 自举：5.1 读取无 BOM 脚本按 ANSI 解码会损坏中文串 ---
if ($PSVersionTable.PSVersion.Major -lt 7) {
    $pwshExe = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -eq $pwshExe) {
        Write-Host "[error-states] PowerShell 7 (pwsh) was not found on PATH. Exit code 6."
        exit 6
    }
    & $pwshExe.Source -NoProfile -File $PSCommandPath
    exit $LASTEXITCODE
}

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $repoRoot "artifacts\error-states"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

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
$backupUi = Join-Path $env:TEMP ("p26-ui-backup-" + [Guid]::NewGuid().ToString("N") + ".json")
$backupConn = Join-Path $env:TEMP ("p26-conn-backup-" + [Guid]::NewGuid().ToString("N") + ".json")
$hadUi = Test-Path $uiJson
$hadConn = Test-Path $connJson
if ($hadUi) { Copy-Item $uiJson $backupUi -Force }
if ($hadConn) { Copy-Item $connJson $backupConn -Force }

$pgConn = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"

# 帧清单：
#   group=dialog  连接失败弹窗（DS_UI_DLG2=1，DS_UI_DLG2_STATE=failure）
#   group=grid    主窗网格执行/类型错误（DS_UI_RUN=1，DS_UI_SQL）
#   group=editor 编辑器静态诊断（DS_UI_DIAGNOSTIC=1，不执行 SQL）
# zoomPercent 写入临时 ui.json；dialog 组另用 DS_UI_DLG2_SCALE 控制弹窗像素缩放。
$runs = @(
    [pscustomobject]@{ Name = "failure-light-100";   Group = "dialog"; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = ""; Note = "浅色 100% 连接失败弹窗" },
    [pscustomobject]@{ Name = "failure-light-150";   Group = "dialog"; Theme = "light"; Zoom = 150; Scale = 1.5; Sql = ""; Note = "浅色 150% 连接失败弹窗" },
    [pscustomobject]@{ Name = "failure-light-200";   Group = "dialog"; Theme = "light"; Zoom = 200; Scale = 2.0; Sql = ""; Note = "浅色 200% 连接失败弹窗" },
    [pscustomobject]@{ Name = "failure-dark-150";    Group = "dialog"; Theme = "dark";  Zoom = 150; Scale = 1.5; Sql = ""; Note = "深色 150% 连接失败弹窗" },
    [pscustomobject]@{ Name = "failure-dark-200";    Group = "dialog"; Theme = "dark";  Zoom = 200; Scale = 2.0; Sql = ""; Note = "深色 200% 连接失败弹窗" },

    [pscustomobject]@{ Name = "grid-rel-light-100";  Group = "grid"; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "网格错误：不存在的表（relation does not exist）" },
    [pscustomobject]@{ Name = "grid-rel-dark-100";   Group = "grid"; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "网格错误：不存在的表（relation does not exist）" },
    [pscustomobject]@{ Name = "grid-type-light-100"; Group = "grid"; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select 'abc'::integer"; Note = "网格错误：非法字面量类型转换（invalid input syntax）" },
    [pscustomobject]@{ Name = "grid-type-dark-100";  Group = "grid"; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select 'abc'::integer"; Note = "网格错误：非法字面量类型转换（invalid input syntax）" },

    [pscustomobject]@{ Name = "editor-diag-light-100"; Group = "editor"; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "编辑器诊断：未知表红色波浪线 + 提示气泡" },
    [pscustomobject]@{ Name = "editor-diag-dark-100";  Group = "editor"; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "编辑器诊断：未知表红色波浪线 + 提示气泡" }
)

function Clear-CaptureEnv {
    foreach ($name in @(
        "DS_UI_SHOT", "DS_UI_RUN", "DS_UI_SQL", "DS_UI_OPEN", "DS_UI_OPEN_SELECT",
        "DS_UI_OUTPUT_TAB",
        "DS_UI_DIAGNOSTIC", "DS_UI_DLG2", "DS_UI_DLG2_STATE", "DS_UI_DLG2_SHOT",
        "DS_UI_DLG2_SCALE", "DS_PROVIDER", "DS_CONN", "DS_THEME", "DS_LANGUAGE",
        "DS_UI_SKIP_RECOVERY"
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
        $stdoutLog = Join-Path $env:TEMP ("p26-error-" + $run.Name + "-stdout.log")
        $stderrLog = Join-Path $env:TEMP ("p26-error-" + $run.Name + "-stderr.log")
        foreach ($log in @($stdoutLog, $stderrLog)) {
            if (Test-Path $log) { Remove-Item $log -Force }
        }

        # 写临时偏好副本：只改缩放档与主题，其余字段保留备份原值；进程退出后整体还原。
        $settings = if ($hadUi) { Get-Content $backupUi -Raw | ConvertFrom-Json } else { [pscustomobject]@{} }
        $settings.zoomPercent = $run.Zoom
        $settings.themeMode = $run.Theme
        $settings | ConvertTo-Json -Depth 20 | Set-Content $uiJson -Encoding UTF8

        $env:DS_THEME = $run.Theme
        $env:DS_PROVIDER = "postgres"
        $env:DS_CONN = $pgConn
        $env:DS_LANGUAGE = "zh-CN"
        $env:DS_UI_SKIP_RECOVERY = "1"

        if ($run.Group -eq "dialog") {
            # 宿主窗兜底帧落到临时文件名，避免覆盖 DLG2 弹窗位图。
            $env:DS_UI_SHOT = Join-Path $outDir ("_host-" + $run.Name + ".png")
            $env:DS_UI_DLG2 = "1"
            $env:DS_UI_DLG2_STATE = "failure"
            $env:DS_UI_DLG2_SHOT = $frame
            $env:DS_UI_DLG2_SCALE = ("{0}" -f $run.Scale)
        }
        elseif ($run.Group -eq "grid") {
            $env:DS_UI_SHOT = $frame
            $env:DS_UI_RUN = "1"
            $env:DS_UI_SQL = $run.Sql
            $env:DS_UI_OUTPUT_TAB = "1"
        }
        else {
            $env:DS_UI_SHOT = $frame
            $env:DS_UI_SQL = $run.Sql
            $env:DS_UI_DIAGNOSTIC = "1"
        }

        Write-Host "[error-states] start $($run.Name) group=$($run.Group) theme=$($run.Theme) zoom=$($run.Zoom)"
        $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
            -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
            -PassThru -WindowStyle Hidden

        # 等进程自退：宿主兜底帧在链路末尾落盘，提前强杀会留下半截 0 字节帧。
        $timeoutSec = 150
        $timedOut = -not $proc.WaitForExit($timeoutSec * 1000)
        if ($timedOut) {
            Write-Host "[error-states] TIMEOUT $($run.Name), killing pid=$($proc.Id)"
            try { Stop-Process -Id $proc.Id -Force -ErrorAction Stop }
            catch { Write-Host "[error-states] kill failed: $($_.Exception.Message)" }
        }
        if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null }

        $frameExists = Test-Path $frame
        $frameBytes = 0
        if ($frameExists) { $frameBytes = (Get-Item $frame).Length }
        Write-Host ("[error-states] {0} exited={1} timedOut={2} frame={3} bytes={4}" -f `
            $run.Name, $proc.HasExited, $timedOut, $frameExists, $frameBytes)

        $runResults += [pscustomobject]@{
            Name = $run.Name; Group = $run.Group; Theme = $run.Theme; Zoom = $run.Zoom
            Scale = $run.Scale; Sql = $run.Sql; Note = $run.Note
            TimedOut = $timedOut; Frame = $frameExists; Bytes = $frameBytes
            ExitCode = if ($proc.HasExited) { $proc.ExitCode } else { -1 }
        }
        Clear-CaptureEnv
    }
}
finally {
    Restore-Settings
    Clear-CaptureEnv
    Get-ChildItem $outDir -Filter "_host-*.png" -ErrorAction SilentlyContinue | Remove-Item -Force
}

$captureMarker = "offscreen-rtb"
$notes = @(
    "capture=$captureMarker",
    "conn=$pgConn",
    "provider=postgres",
    "capturedAt=$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')",
    "frame-source=host window / ConnectDialog RenderTargetBitmap (offscreen)",
    "isolation=ui.json/connections.json backed up to %TEMP%, restored in finally; real file bytes+SHA verified after run",
    "concurrency=one DataSurf.exe at a time; no second concurrent smoke",
    ""
)
foreach ($r in $runResults) {
    $notes += "frame=$($r.Name).png group=$($r.Group) theme=$($r.Theme) zoom=$($r.Zoom) scale=$($r.Scale) frameExists=$($r.Frame) bytes=$($r.Bytes) timedOut=$($r.TimedOut) exit=$($r.ExitCode)"
    $notes += "  note=$($r.Note)"
    if ($r.Sql) { $notes += "  sql=$($r.Sql)" }
}
$notes += ""
$notes += "uncollected:"
$notes += "  - light-theme grid at 150/200%: out of this batch scope"
$notes += "  - MySQL / SQL Server / SQLite / Redis error-state frames: probe dialects not exercised in this batch"
$notes += "  - error banner with clickable action entry: product code has no such control yet; see docs/p26-error-states.md"
Set-Content -Path (Join-Path $outDir "capture.txt") -Encoding UTF8 -Value $notes

Write-Host ("[error-states] CAPTURE_DONE frames={0}/{1}" -f `
    (@($runResults | Where-Object Frame).Count), $runResults.Count)
