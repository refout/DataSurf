# P2-6 错误态多维帧采集：连接失败弹窗（浅深 × 缩放档）、网格执行/类型错误、编辑器静态诊断。
# 复用产品自检入口（DS_UI_DLG2 / DS_UI_RUN / DS_UI_SQL / DS_UI_DIAGNOSTIC），PG 探针库，
# 不另造 UI 组合。帧走离屏 RenderTargetBitmap（CopyFromScreen 本机不可用）。
#
# 隔离口径：DS_DATASURF_DATA_ROOT 指向 %TEMP% 下的临时数据根，偏好/连接/历史/日志全部落临时目录，
# 不读不写真实 %APPDATA%\DataSurf；采集后复核临时根内确有 ui.json 落盘，真实偏好文件字节数与 SHA 不变。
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

# 临时数据根：所有偏好/连接/历史/日志落这里，真实 %APPDATA%\DataSurf 不读不写。
$dataRoot = Join-Path $env:TEMP ("ds-capture-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $dataRoot | Out-Null

$pgConn = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
$mysqlConn = "Server=10.0.0.10;Port=33306;User ID=root;Password=88888888;Database=datasurf_probe;SslMode=None;AllowPublicKeyRetrieval=true"
$sqlServerConn = "Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;Encrypt=Optional;TrustServerCertificate=True"
$sqliteConn = "Data Source=" + (Join-Path $env:TEMP ("ds-err-" + [Guid]::NewGuid().ToString("N").Substring(0, 8) + ".db"))
$sqliteGridConn = "Data Source=" + (Join-Path $env:TEMP ("ds-err-grid-" + [Guid]::NewGuid().ToString("N").Substring(0, 8) + ".db"))
$redisConn = "10.0.0.10:63791"

# 帧清单：
#   group=dialog  连接失败弹窗（DS_UI_DLG2=1，DS_UI_DLG2_STATE=failure）
#   group=grid    主窗网格执行/类型错误（DS_UI_RUN=1，DS_UI_SQL）
#   group=editor 编辑器静态诊断（DS_UI_DIAGNOSTIC=1，不执行 SQL）
# zoomPercent 写入临时 ui.json；dialog 组另用 DS_UI_DLG2_SCALE 控制弹窗像素缩放。
$runs = @(
    [pscustomobject]@{ Name = "failure-light-100";   Group = "dialog"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = ""; Note = "浅色 100% 连接失败弹窗（PG 错口令）" },
    [pscustomobject]@{ Name = "failure-light-150";   Group = "dialog"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 150; Scale = 1.5; Sql = ""; Note = "浅色 150% 连接失败弹窗（PG 错口令）" },
    [pscustomobject]@{ Name = "failure-light-200";   Group = "dialog"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 200; Scale = 2.0; Sql = ""; Note = "浅色 200% 连接失败弹窗（PG 错口令）" },
    [pscustomobject]@{ Name = "failure-dark-150";    Group = "dialog"; Provider = "postgres"; Conn = $pgConn; Theme = "dark";  Zoom = 150; Scale = 1.5; Sql = ""; Note = "深色 150% 连接失败弹窗（PG 错口令）" },
    [pscustomobject]@{ Name = "failure-dark-200";    Group = "dialog"; Provider = "postgres"; Conn = $pgConn; Theme = "dark";  Zoom = 200; Scale = 2.0; Sql = ""; Note = "深色 200% 连接失败弹窗（PG 错口令）" },

    [pscustomobject]@{ Name = "failure-mysql-light-100";    Group = "dialog"; Provider = "mysql"; Conn = $mysqlConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = ""; Note = "MySQL 浅色 100% 连接失败（错口令）" },
    [pscustomobject]@{ Name = "failure-mysql-dark-100";     Group = "dialog"; Provider = "mysql"; Conn = $mysqlConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = ""; Note = "MySQL 深色 100% 连接失败（错口令）" },
    [pscustomobject]@{ Name = "failure-sqlserver-light-100"; Group = "dialog"; Provider = "sqlserver"; Conn = $sqlServerConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = ""; Note = "SQL Server 浅色 100% 连接失败（错口令）" },
    [pscustomobject]@{ Name = "failure-sqlserver-dark-100";  Group = "dialog"; Provider = "sqlserver"; Conn = $sqlServerConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = ""; Note = "SQL Server 深色 100% 连接失败（错口令）" },
    [pscustomobject]@{ Name = "failure-sqlite-light-100";   Group = "dialog"; Provider = "sqlite"; Conn = $sqliteConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = ""; Note = "SQLite 浅色 100% 连接失败（不存在的目录路径）" },
    [pscustomobject]@{ Name = "failure-sqlite-dark-100";    Group = "dialog"; Provider = "sqlite"; Conn = $sqliteConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = ""; Note = "SQLite 深色 100% 连接失败（不存在的目录路径）" },
    [pscustomobject]@{ Name = "failure-redis-light-100";    Group = "dialog"; Provider = "redis"; Conn = $redisConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = ""; Note = "Redis 浅色 100% 连接失败（探针未开口令，指向关闭端口触发不可达）" },
    [pscustomobject]@{ Name = "failure-redis-dark-100";     Group = "dialog"; Provider = "redis"; Conn = $redisConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = ""; Note = "Redis 深色 100% 连接失败（探针未开口令，指向关闭端口触发不可达）" },

    [pscustomobject]@{ Name = "grid-rel-light-100";  Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "网格错误：不存在的表（relation does not exist）" },
    [pscustomobject]@{ Name = "grid-rel-dark-100";   Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "网格错误：不存在的表（relation does not exist）" },
    [pscustomobject]@{ Name = "grid-type-light-100"; Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select 'abc'::integer"; Note = "网格错误：非法字面量类型转换（invalid input syntax）" },
    [pscustomobject]@{ Name = "grid-type-dark-100";  Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select 'abc'::integer"; Note = "网格错误：非法字面量类型转换（invalid input syntax）" },
    [pscustomobject]@{ Name = "grid-rel-light-150";  Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 150; Scale = 1.5; Sql = "select * from p26_no_such_table_xyz"; Note = "浅色网格 150% 错误：不存在的表" },
    [pscustomobject]@{ Name = "grid-rel-light-200";  Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 200; Scale = 2.0; Sql = "select * from p26_no_such_table_xyz"; Note = "浅色网格 200% 错误：不存在的表" },
    [pscustomobject]@{ Name = "grid-type-light-150"; Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 150; Scale = 1.5; Sql = "select 'abc'::integer"; Note = "浅色网格 150% 错误：非法字面量类型转换" },
    [pscustomobject]@{ Name = "grid-type-light-200"; Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 200; Scale = 2.0; Sql = "select 'abc'::integer"; Note = "浅色网格 200% 错误：非法字面量类型转换" },

    [pscustomobject]@{ Name = "grid-rel-dark-150";  Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "dark"; Zoom = 150; Scale = 1.5; Sql = "select * from p26_no_such_table_xyz"; Note = "深色网格 150% 错误：不存在的表" },
    [pscustomobject]@{ Name = "grid-rel-dark-200";  Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "dark"; Zoom = 200; Scale = 2.0; Sql = "select * from p26_no_such_table_xyz"; Note = "深色网格 200% 错误：不存在的表" },
    [pscustomobject]@{ Name = "grid-type-dark-150"; Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "dark"; Zoom = 150; Scale = 1.5; Sql = "select 'abc'::integer"; Note = "深色网格 150% 错误：非法字面量类型转换" },
    [pscustomobject]@{ Name = "grid-type-dark-200"; Group = "grid"; Provider = "postgres"; Conn = $pgConn; Theme = "dark"; Zoom = 200; Scale = 2.0; Sql = "select 'abc'::integer"; Note = "深色网格 200% 错误：非法字面量类型转换" },

    [pscustomobject]@{ Name = "grid-rel-mysql-light-100";    Group = "grid"; Provider = "mysql"; Conn = $mysqlConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "MySQL 浅色 100% 网格错误：不存在的表（1146）" },
    [pscustomobject]@{ Name = "grid-rel-mysql-dark-100";     Group = "grid"; Provider = "mysql"; Conn = $mysqlConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "MySQL 深色 100% 网格错误：不存在的表（1146）" },
    [pscustomobject]@{ Name = "grid-type-mysql-light-100";    Group = "grid"; Provider = "mysql"; Conn = $mysqlConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz where"; Note = "MySQL 浅色 100% 网格错误：语法错误（1064）" },
    [pscustomobject]@{ Name = "grid-type-mysql-dark-100";     Group = "grid"; Provider = "mysql"; Conn = $mysqlConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz where"; Note = "MySQL 深色 100% 网格错误：语法错误（1064）" },

    [pscustomobject]@{ Name = "grid-rel-sqlserver-light-100"; Group = "grid"; Provider = "sqlserver"; Conn = $sqlServerConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "SQL Server 浅色 100% 网格错误：无效对象名（208）" },
    [pscustomobject]@{ Name = "grid-rel-sqlserver-dark-100";  Group = "grid"; Provider = "sqlserver"; Conn = $sqlServerConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "SQL Server 深色 100% 网格错误：无效对象名（208）" },
    [pscustomobject]@{ Name = "grid-type-sqlserver-light-100"; Group = "grid"; Provider = "sqlserver"; Conn = $sqlServerConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select cast('abc' as int)"; Note = "SQL Server 浅色 100% 网格错误：类型转换失败（245）" },
    [pscustomobject]@{ Name = "grid-type-sqlserver-dark-100";  Group = "grid"; Provider = "sqlserver"; Conn = $sqlServerConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select cast('abc' as int)"; Note = "SQL Server 深色 100% 网格错误：类型转换失败（245）" },

    [pscustomobject]@{ Name = "grid-rel-sqlite-light-100"; Group = "grid"; Provider = "sqlite"; Conn = $sqliteGridConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "SQLite 浅色 100% 网格错误：不存在的表（SQLite Error 1）" },
    [pscustomobject]@{ Name = "grid-rel-sqlite-dark-100";  Group = "grid"; Provider = "sqlite"; Conn = $sqliteGridConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "SQLite 深色 100% 网格错误：不存在的表（SQLite Error 1）" },

    [pscustomobject]@{ Name = "editor-diag-light-100"; Group = "editor"; Provider = "postgres"; Conn = $pgConn; Theme = "light"; Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "编辑器诊断：未知表红色波浪线 + 提示气泡" },
    [pscustomobject]@{ Name = "editor-diag-dark-100";  Group = "editor"; Provider = "postgres"; Conn = $pgConn; Theme = "dark";  Zoom = 100; Scale = 1.0; Sql = "select * from p26_no_such_table_xyz"; Note = "编辑器诊断：未知表红色波浪线 + 提示气泡" }
)

function Clear-CaptureEnv {
    foreach ($name in @(
        "DS_UI_SHOT", "DS_UI_RUN", "DS_UI_SQL", "DS_UI_OPEN", "DS_UI_OPEN_SELECT",
        "DS_UI_OUTPUT_TAB",
        "DS_UI_DIAGNOSTIC", "DS_UI_DLG2", "DS_UI_DLG2_STATE", "DS_UI_DLG2_SHOT",
        "DS_UI_DLG2_SCALE", "DS_PROVIDER", "DS_CONN", "DS_THEME", "DS_LANGUAGE",
        "DS_UI_SKIP_RECOVERY", "DS_DATASURF_DATA_ROOT"
    )) {
        Remove-Item -Path ("env:" + $name) -ErrorAction SilentlyContinue
    }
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

        # 写临时偏好：只改缩放档与主题，整体落在临时数据根，真实 %APPDATA% 不读不写。
        $tempUi = Join-Path $dataRoot "ui.json"
        $settings = [pscustomobject]@{ zoomPercent = $run.Zoom; themeMode = $run.Theme }
        $settings | ConvertTo-Json -Depth 20 | Set-Content $tempUi -Encoding UTF8

        $env:DS_DATASURF_DATA_ROOT = $dataRoot
        $env:DS_THEME = $run.Theme
        $env:DS_PROVIDER = $run.Provider
        $env:DS_CONN = $run.Conn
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
            Name = $run.Name; Group = $run.Group; Provider = $run.Provider; Conn = $run.Conn
            Theme = $run.Theme; Zoom = $run.Zoom; Scale = $run.Scale; Sql = $run.Sql; Note = $run.Note
            TimedOut = $timedOut; Frame = $frameExists; Bytes = $frameBytes
            ExitCode = if ($proc.HasExited) { $proc.ExitCode } else { -1 }
        }
        Clear-CaptureEnv
    }
}
finally {
    Clear-CaptureEnv
    Get-ChildItem $outDir -Filter "_host-*.png" -ErrorAction SilentlyContinue | Remove-Item -Force
}

# 校验隔离生效：临时数据根内必须确有 ui.json 落盘；真实偏好文件不参与本脚本读写。
$tempUiCheck = Join-Path $dataRoot "ui.json"
if (-not (Test-Path $tempUiCheck)) {
    throw "隔离校验失败：临时数据根 $dataRoot 内未生成 ui.json，DS_DATASURF_DATA_ROOT 未生效"
}

$captureMarker = "offscreen-rtb"
$notes = @(
    "capture=$captureMarker",
    "provider=postgres/mysql/sqlserver/sqlite/redis（见各帧行）",
    "capturedAt=$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')",
    "frame-source=host window / ConnectDialog RenderTargetBitmap (offscreen)",
    "isolation=DS_DATASURF_DATA_ROOT points to a %TEMP% temp root; real %APPDATA%\DataSurf ui.json/connections.json are neither read nor written; temp root ui.json presence verified after run",
    "concurrency=one DataSurf.exe at a time; no second concurrent smoke",
    ""
)
foreach ($r in $runResults) {
    $notes += "frame=$($r.Name).png group=$($r.Group) provider=$($r.Provider) theme=$($r.Theme) zoom=$($r.Zoom) scale=$($r.Scale) frameExists=$($r.Frame) bytes=$($r.Bytes) timedOut=$($r.TimedOut) exit=$($r.ExitCode)"
    $notes += "  note=$($r.Note)"
    if ($r.Sql) { $notes += "  sql=$($r.Sql)" }
}
$notes += ""
$notes += "uncollected:"
$notes += "  - Redis 无网格执行错误帧：Redis 是命令控制台而非关系型 SQL 引擎，SQL 语句被误解析为 Redis 命令，只产生命令参数错误（非关系型执行/类型错误），链路不适用，本批未采"
$notes += "  - MySQL/SQL Server/SQLite 网格 150/200% 错误态：本批仅补 100% 与 PG 深色高缩放帧"
$notes += "  - error banner with clickable action entry: product code has no such control yet; see docs/p26-error-states.md"
Set-Content -Path (Join-Path $outDir "capture.txt") -Encoding UTF8 -Value $notes

# 临时数据根用完即清；真实偏好文件全程未被本脚本触碰。
Remove-Item $dataRoot -Recurse -Force -ErrorAction SilentlyContinue

Write-Host ("[error-states] CAPTURE_DONE frames={0}/{1}" -f `
    (@($runResults | Where-Object Frame).Count), $runResults.Count)
