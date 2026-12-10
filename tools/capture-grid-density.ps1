<#
.SYNOPSIS
    Grid type-glyph and density-tier evidence capture (B11 follow-up).

.DESCRIPTION
    Builds the solution in Debug, then launches the desktop app once per evidence
    frame against the PG probe database. Two sample tables carry typed columns
    (type glyphs render in the column header), and the row-height setting is
    pre-seeded to 24 / 28 / 32 / 36 before each density run. Frames land in
    artifacts/grid-density/; artifacts/grid-baseline/ and artifacts/ui-smoke2/
    are not touched.

    Capture marker: DS_UI_SHOT saves a host-window RenderTargetBitmap frame. A
    real CopyFromScreen screen copy is probed up to two times; if the session
    screen DC still reports an invalid handle, the marker stays
    capture=offscreen-rtb and no screen pixel value is filled in from declared
    constants. The grid body is attached to the main window, so the RTB frame
    still paints it (unlike detached popup bodies).

    Only one build/smoke may run at a time: the script refuses if another
    DataSurf process is alive. bin/obj under src/probe/tests is cleaned before
    the build to keep C: free. This script does not touch src/ or tests/.

.PARAMETER ConnectionString
    Override the default PG probe connection string.

.PARAMETER TimeoutSeconds
    Per-run exit wait timeout, default 120.

.PARAMETER OutDir
    Evidence output directory; default artifacts/grid-density.
#>
[CmdletBinding()]
param(
    [string]$ConnectionString = "",
    [int]$TimeoutSeconds = 120,
    [string]$OutDir = ""
)

# --- PowerShell 7 自举：5.1 读取无 BOM 脚本按 ANSI 解码会损坏中文串 ---
if ($PSVersionTable.PSVersion.Major -lt 7) {
    $pwshExe = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -eq $pwshExe) {
        Write-Host "[grid-density] PowerShell 7 (pwsh) was not found on PATH. Exit code 6."
        exit 6
    }
    $bootstrapArgs = @()
    foreach ($paramName in $PSBoundParameters.Keys) {
        $paramValue = $PSBoundParameters[$paramName]
        if ($paramValue -is [System.Management.Automation.SwitchParameter]) {
            if ($paramValue.IsPresent) { $bootstrapArgs += "-$paramName" }
        }
        else {
            $bootstrapArgs += "-$paramName"
            $bootstrapArgs += $paramValue
        }
    }
    & $pwshExe.Source -NoProfile -File $PSCommandPath @bootstrapArgs
    exit $LASTEXITCODE
}

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "DataSurf.slnx"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "artifacts\grid-density"
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$runDir = Join-Path $OutDir "run"
New-Item -ItemType Directory -Force -Path $runDir | Out-Null

# 1. 拒绝与其他在跑的 DataSurf 进程并发。
$busy = Get-Process -Name DataSurf -ErrorAction SilentlyContinue
if ($busy) {
    throw "Another DataSurf process is already running (pid $($busy.Id -join ',')). Stop it before capturing."
}

# 2. 清 bin/obj（磁盘门禁）。
foreach ($root in @("src", "probe", "tests")) {
    $rootPath = Join-Path $repoRoot $root
    if (Test-Path $rootPath) {
        Get-ChildItem $rootPath -Recurse -Directory -Include bin,obj -ErrorAction SilentlyContinue |
            Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# 3. 构建。
Write-Host "[grid-density] dotnet build $solution (Debug)"
dotnet build $solution -c Debug --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[grid-density] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[grid-density] EXE NOT FOUND: $exe"
    exit 4
}

function Test-TcpReachable([string]$hostName, [int]$port) {
    if ([string]::IsNullOrWhiteSpace($hostName) -or $port -le 0) { return $false }
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $async = $client.BeginConnect($hostName, $port, $null, $null)
        if (-not $async.AsyncWaitHandle.WaitOne(3000, $false)) { return $false }
        $client.EndConnect($async)
        return $true
    }
    catch { return $false }
    finally { $client.Close() }
}

$resolvedConn = $ConnectionString
if ([string]::IsNullOrWhiteSpace($resolvedConn)) {
    $resolvedConn = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
}
if (-not (Test-TcpReachable "10.0.0.10" 54321)) {
    Write-Host "[grid-density] SKIP: PG 10.0.0.10:54321 unreachable"
    Set-Content -Path (Join-Path $OutDir "capture-skip.txt") -Encoding UTF8 -Value @(
        "capture=skipped",
        "reason=PG endpoint unreachable at capture time",
        "conn=$resolvedConn"
    )
    exit 5
}

# 4. 隔离：备份本机 ui.json 与 connections.json，结束后原样恢复。
$storeDir = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::ApplicationData)) "DataSurf"
$uiPath = Join-Path $storeDir "ui.json"
$connPath = Join-Path $storeDir "connections.json"
$uiBak = Join-Path $runDir "ui.bak.json"
$connBak = Join-Path $runDir "connections.bak.json"
$hadUi = Test-Path $uiPath
$hadConn = Test-Path $connPath
if ($hadUi) { Copy-Item $uiPath $uiBak -Force }
if ($hadConn) { Copy-Item $connPath $connBak -Force }
Set-Content -Path $connPath -Value '{"connections":[]}' -Encoding UTF8

function Set-GridRowHeight([int]$height) {
    if (-not (Test-Path $uiPath)) {
        throw "ui.json missing after backup: $uiPath"
    }
    $json = Get-Content $uiPath -Raw | ConvertFrom-Json
    $json.gridRowHeight = $height
    $json | ConvertTo-Json -Depth 40 | Set-Content -Path $uiPath -Encoding UTF8
}

# 5. 屏幕 DC 探针：CopyFromScreen 是否可用；失败不伪造屏幕帧。
function Test-ScreenDc {
    try {
        Add-Type -AssemblyName System.Drawing
        $bmp = New-Object System.Drawing.Bitmap(320, 200)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen(0, 0, 0, 0, $bmp.Size)
        $g.Dispose()
        $bmp.Dispose()
        return $true
    }
    catch {
        return $false
    }
}

$screenDc = Test-ScreenDc
$dcAttempts = 1
if (-not $screenDc) {
    Start-Sleep -Seconds 5
    $screenDc = Test-ScreenDc
    $dcAttempts = 2
}

# 6. 取证帧清单：类型样本表 + 四档密度。
$runs = @(
    [pscustomobject]@{
        Name = "types-event"; Open = "public/demo_event"; RowHeight = 28; Sql = ""
        Note = "表 public.demo_event：id bigint# / customer_id bigint# / kind text A / payload jsonb {} / at timestamptz ◷"
    },
    [pscustomobject]@{
        Name = "types-event-sql"; Open = ""; RowHeight = 28
        Sql = "select id, kind, at, payload from demo_event order by id"
        Note = "查询帧（demo_event 投影列）：id bigint# / kind text A / at timestamptz ◷ / payload jsonb {}"
    },
    [pscustomobject]@{
        Name = "types-users"; Open = "public/users"; RowHeight = 28; Sql = ""
        Note = "表 public.users：id bigint# / name text A / email text A / status text A / is_active boolean ◑ / created_at timestamptz ◷"
    },
    [pscustomobject]@{
        Name = "types-users-sql"; Open = ""; RowHeight = 28
        Sql = "select id, name, is_active, created_at from users order by id"
        Note = "查询帧（users 投影列）：id bigint# / name text A / is_active boolean ◑ / created_at timestamptz ◷"
    },
    [pscustomobject]@{
        Name = "density-24"; Open = "public/demo_order"; RowHeight = 24; Sql = ""
        Note = "密度档 24；列 id# / customer_id# / amount numeric# / status A / created_at ◷"
    },
    [pscustomobject]@{
        Name = "density-28"; Open = "public/demo_order"; RowHeight = 28; Sql = ""
        Note = "密度档 28（默认档）；同上列"
    },
    [pscustomobject]@{
        Name = "density-32"; Open = "public/demo_order"; RowHeight = 32; Sql = ""
        Note = "密度档 32；同上列"
    },
    [pscustomobject]@{
        Name = "density-36"; Open = "public/demo_order"; RowHeight = 36; Sql = ""
        Note = "密度档 36；同上列"
    }
)

function Restore-Settings {
    if ($hadUi) { Copy-Item $uiBak $uiPath -Force } else { Remove-Item $uiPath -Force -ErrorAction SilentlyContinue }
    if ($hadConn) { Copy-Item $connBak $connPath -Force } else { Remove-Item $connPath -Force -ErrorAction SilentlyContinue }
}

$runResults = @()
try {
foreach ($run in $runs) {
    $frame = Join-Path $OutDir ($run.Name + ".png")
    $stdoutLog = Join-Path $runDir ($run.Name + "-stdout.log")
    $stderrLog = Join-Path $runDir ($run.Name + "-stderr.log")
    foreach ($log in @($stdoutLog, $stderrLog)) {
        if (Test-Path $log) { Remove-Item $log -Force }
    }

    Set-GridRowHeight $run.RowHeight

    $env:DS_UI_SHOT = $frame
    if (-not [string]::IsNullOrWhiteSpace($run.Open)) {
        $env:DS_UI_OPEN = $run.Open
        Remove-Item Env:DS_UI_SQL -ErrorAction SilentlyContinue
    }
    else {
        $env:DS_UI_SQL = $run.Sql
        Remove-Item Env:DS_UI_OPEN -ErrorAction SilentlyContinue
    }
    $env:DS_UI_RUN = "1"
    $env:DS_PROVIDER = "postgres"
    $env:DS_CONN = $resolvedConn
    $env:DS_LANGUAGE = "zh-CN"
    $env:DS_THEME = "dark"
    $env:DS_UI_SKIP_RECOVERY = "1"

    $target = if (-not [string]::IsNullOrWhiteSpace($run.Open)) { $run.Open } else { "sql=" + $run.Sql }
    Write-Host "[grid-density] start $($run.Name) $target rowHeight=$($run.RowHeight)"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
        -PassThru -WindowStyle Hidden

    $timedOut = $false
    if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
        $timedOut = $true
        Write-Host "[grid-density] TIMEOUT $($run.Name), killing pid=$($proc.Id)"
        try { Stop-Process -Id $proc.Id -Force -ErrorAction Stop }
        catch { Write-Host "[grid-density] kill failed: $($_.Exception.Message)" }
    }
    if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null }

    $frameExists = Test-Path $frame
    $runResults += [pscustomobject]@{
        Name = $run.Name
        Open = $run.Open
        Sql = $run.Sql
        RowHeight = $run.RowHeight
        Note = $run.Note
        TimedOut = $timedOut
        Frame = $frameExists
        ExitCode = if ($proc.HasExited) { $proc.ExitCode } else { -1 }
    }

    Remove-Item Env:DS_UI_OPEN -ErrorAction SilentlyContinue
    Remove-Item Env:DS_UI_SQL -ErrorAction SilentlyContinue
    Remove-Item Env:DS_UI_RUN -ErrorAction SilentlyContinue
}
}
finally {
    # 7. 还原本机真实 ui.json / connections.json（即使中途报错也还原）。
    Restore-Settings
}

# 8. 落采集笔记。
$captureMarker = if ($screenDc) { "screen" } else { "offscreen-rtb" }
$notes = @(
    "capture=$captureMarker",
    "dc-attempts=$dcAttempts",
    "conn=$resolvedConn",
    "capturedAt=$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')",
    "frame-source=DS_UI_SHOT host-window RenderTargetBitmap (grid body attached to main window)",
    ""
)
foreach ($r in $runResults) {
    $target = if (-not [string]::IsNullOrWhiteSpace($r.Open)) { "open=$($r.Open)" } else { "sql=$($r.Sql)" }
    $notes += "frame=$($r.Name).png $target declaredRowHeight=$($r.RowHeight) frameExists=$($r.Frame) timedOut=$($r.TimedOut) exit=$($r.ExitCode)"
    $notes += "  note=$($r.Note)"
}
if (-not $screenDc) {
    $notes += ""
    $notes += "reason=session screen DC unavailable: CopyFromScreen reported an invalid handle across $dcAttempts attempts."
    $notes += "method=frames are host-window RTB renders; detached-popout caveat does not apply to the attached grid body."
}
Set-Content -Path (Join-Path $OutDir "capture.txt") -Encoding UTF8 -Value $notes

Write-Host "[grid-density] CAPTURE_DONE marker=$captureMarker frames=$(@($runResults | Where-Object Frame).Count)/$($runResults.Count)"
