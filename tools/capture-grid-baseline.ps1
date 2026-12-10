# capture-grid-baseline.ps1
# 网格 100% 同框基线帧采集（债台账 B11）：复用 tools/run-ui-smoke2.ps1 的
# open-table 流程，对 PG 探针库（不可达时回退本地 SQLite 临时库）开窗跑
# DS_UI_SMOKE2 链，把 open-table 后带表数据的帧与最终窗帧落到
# artifacts/grid-baseline/，不覆盖 artifacts/ui-smoke2/ 既有产物。
#
# 用法：
#   pwsh -NoProfile -File tools\capture-grid-baseline.ps1
#   pwsh -NoProfile -File tools\capture-grid-baseline.ps1 -Provider sqlite
#
# 隔离：本机 connections.json 运行前备份、退出后原样恢复；SQLite 库为临时文件。
# 本脚本不触碰 src/、tests/，只构建并启动桌面进程取证。

[CmdletBinding()]
param(
    [string]$Provider = "postgres",
    [string]$ConnectionString = "",
    [int]$TimeoutSeconds = 120
)

# --- PowerShell 7 自举：5.1 读取无 BOM 脚本按 ANSI 解码会损坏中文串 ---
if ($PSVersionTable.PSVersion.Major -lt 7) {
    $pwshExe = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -eq $pwshExe) {
        Write-Host "[grid-baseline] PowerShell 7 (pwsh) was not found on PATH. Exit code 6."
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
$outDir = Join-Path $repoRoot "artifacts\grid-baseline"
$runDir = Join-Path $outDir "run"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
New-Item -ItemType Directory -Force -Path $runDir | Out-Null

# 1. 清 src/probe/tests 下 bin/obj（门禁要求构建前清理）。
$cleanRoots = @(
    (Join-Path $repoRoot "src"),
    (Join-Path $repoRoot "probe"),
    (Join-Path $repoRoot "tests")
)
foreach ($root in $cleanRoots) {
    if (Test-Path $root) {
        Get-ChildItem $root -Recurse -Directory -Include bin,obj -ErrorAction SilentlyContinue |
            Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# 2. 构建。
Write-Host "[grid-baseline] dotnet build $solution (Debug)"
dotnet build $solution -c Debug --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[grid-baseline] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[grid-baseline] EXE NOT FOUND: $exe"
    exit 4
}

function Get-SqliteConnection {
    $tmp = Join-Path $env:TEMP ("ds-grid-baseline-" + [Guid]::NewGuid().ToString("N").Substring(0, 8) + ".db")
    return "Data Source=$tmp"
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

# 3. 解析连接串：显式参数 > 内置 PG 探针；PG 不可达回退 SQLite 临时库。
$resolvedConn = $ConnectionString
$resolvedProvider = $Provider
if ([string]::IsNullOrWhiteSpace($resolvedConn)) {
    if ($Provider.Equals("sqlite", [System.StringComparison]::OrdinalIgnoreCase)) {
        $resolvedProvider = "sqlite"
        $resolvedConn = Get-SqliteConnection
    }
    else {
        $pgConn = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
        if (Test-TcpReachable "10.0.0.10" 54321) {
            $resolvedProvider = "postgres"
            $resolvedConn = $pgConn
        }
        else {
            $resolvedProvider = "sqlite"
            $resolvedConn = Get-SqliteConnection
            Write-Host "[grid-baseline] PG 10.0.0.10:54321 不可达，回退 SQLite 临时库"
        }
    }
}

# 4. 备份并清空本机保存连接，避免旧会话顶替当前探针会话。
$storeDir = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::ApplicationData)) "DataSurf"
$connPath = Join-Path $storeDir "connections.json"
$connBak = Join-Path $runDir "connections.bak.json"
$hadBackup = Test-Path $connPath
if ($hadBackup) { Copy-Item $connPath $connBak -Force }
Set-Content -Path $connPath -Value '{"connections":[]}' -Encoding UTF8

$stdoutLog = Join-Path $runDir "desktop-stdout.log"
$stderrLog = Join-Path $runDir "desktop-stderr.log"

$env:DS_UI_SHOT = Join-Path $outDir "final-shell.png"
$env:DS_UI_SMOKE2 = "1"
$env:DS_UI_SMOKE2_OUT = $runDir
$env:DS_PROVIDER = $resolvedProvider
$env:DS_CONN = $resolvedConn
$env:DS_LANGUAGE = "zh-CN"
$env:DS_THEME = "dark"
$env:DS_UI_SKIP_RECOVERY = "1"

Write-Host "[grid-baseline] start exe provider=$resolvedProvider timeout=${TimeoutSeconds}s"
$proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
    -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
    -PassThru -WindowStyle Hidden

$timedOut = $false
if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    $timedOut = $true
    Write-Host "[grid-baseline] TIMEOUT, killing process tree pid=$($proc.Id)"
    try { Stop-Process -Id $proc.Id -Force -ErrorAction Stop }
    catch { Write-Host "[grid-baseline] kill failed: $($_.Exception.Message)" }
}
if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null }

# 5. 还原本机真实保存的数据源。
if ($hadBackup) { Copy-Item $connBak $connPath -Force }
else { Remove-Item $connPath -Force -ErrorAction SilentlyContinue }

# 6. 归拢 open-table 帧到产物目录（run/ 内保留完整 smoke2 日志与步骤帧）。
foreach ($name in @("open-table-after.png", "open-table-edge.png")) {
    $src = Join-Path $runDir $name
    if (Test-Path $src) {
        Copy-Item $src (Join-Path $outDir $name) -Force
    }
}

$captureLines = @(
    "provider=$resolvedProvider",
    "conn=$resolvedConn",
    "timeout=$TimeoutSeconds",
    "timedOut=$timedOut",
    "processExited=$($proc.HasExited)",
    "capturedAt=$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
)
Set-Content -Path (Join-Path $outDir "capture.txt") -Encoding UTF8 -Value $captureLines

Write-Host "[grid-baseline] CAPTURE_DONE provider=$resolvedProvider timedOut=$timedOut"
