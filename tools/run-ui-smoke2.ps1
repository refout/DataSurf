<#
.SYNOPSIS
    DataSurf SMOKE2 全链路回归：清产物 → 构建 → 起桌面进程跑 DS_UI_SMOKE2 → 解析断言输出。

.DESCRIPTION
    - 构建前清理 src/probe/tests 下的 bin/obj；
    - Start-Process 重定向 stdout/stderr 到文件（禁止管道读子进程输出）；
    - 桌面进程不自退：超时后显式 Kill；
    - 解析 SMOKE2 行，打印 SMOKE2 total=N pass=M fail=K；fail>0 以非零码退出。
    - -AllProviders 时按 postgres / mysql / sqlserver / sqlite 各跑一遍，每库独立子目录。

.PARAMETER Provider
    探针数据源：postgres（默认）、mysql、sqlserver、sqlite。

.PARAMETER ConnectionString
    探针连接串；缺省走内置探针（SQLite 用临时文件库）。

.PARAMETER Configuration
    构建配置，默认 Debug。

.PARAMETER OutDir
    截图与 smoke2-result.txt 产物目录；缺省 artifacts/ui-smoke2/<yyyyMMdd-HHmm>。

.PARAMETER TimeoutSeconds
    覆盖默认超时（秒）。

.PARAMETER AllProviders
    四库各跑一遍；忽略 -Provider/-ConnectionString，使用内置默认探针口径。
#>
[CmdletBinding()]
param(
    [string]$Provider = "postgres",
    [string]$ConnectionString = "",
    [string]$Configuration = "Debug",
    [string]$OutDir = "",
    [int]$TimeoutSeconds = 0,
    [switch]$AllProviders
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "DataSurf.slnx"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $stamp = Get-Date -Format "yyyyMMdd-HHmm"
    $OutDir = Join-Path $repoRoot (Join-Path "artifacts" (Join-Path "ui-smoke2" $stamp))
}

# 1. 清 bin/obj（门禁要求 build 前清理）。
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
Write-Host "[ui-smoke2] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ui-smoke2] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src/DataSurf/bin/$Configuration/net11.0/DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[ui-smoke2] EXE NOT FOUND: $exe"
    exit 4
}

function Get-DefaultConnection([string]$provider) {
    switch ($provider) {
        "mysql" {
            return "Server=10.0.0.10;Port=33306;Database=datasurf_probe;User ID=root;Password=88888888;SslMode=None;AllowPublicKeyRetrieval=true;Connection Timeout=15"
        }
        "sqlserver" {
            return "Server=10.0.0.10,31433;Database=datasurf_probe;User ID=sa;Password=DataSurf2026x;Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15"
        }
        "sqlite" {
            $tmp = Join-Path $env:TEMP ("ds-smoke2-" + [Guid]::NewGuid().ToString("N").Substring(0, 8) + ".db")
            return "Data Source=$tmp"
        }
        default {
            return "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
        }
    }
}

function Invoke-Smoke2Run([string]$runProvider, [string]$runConnection, [string]$runOutDir, [int]$runTimeout) {
    New-Item -ItemType Directory -Force -Path $runOutDir | Out-Null

    $stdoutLog = Join-Path $runOutDir "desktop-stdout.log"
    $stderrLog = Join-Path $runOutDir "desktop-stderr.log"
    foreach ($log in @($stdoutLog, $stderrLog)) {
        if (Test-Path $log) {
            Remove-Item $log -Force
        }
    }

    # 环境隔离：冒烟只认 DS_PROVIDER/DS_CONN 这条临时连接。本机残留的已保存数据源若进结构树，
    # 展开旧连接会把当前活动会话顶替成别的 provider，后续限定名查询在错会话上报 3F000。
    # 运行前备份并清空保存连接，进程退出后原样恢复，不改动本机真实数据源。
    $storeDir = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::ApplicationData)) "DataSurf"
    $connPath = Join-Path $storeDir "connections.json"
    $connBak = Join-Path $runOutDir "connections.bak.json"
    $hadBackup = Test-Path $connPath
    if ($hadBackup) {
        Copy-Item $connPath $connBak -Force
    }

    Set-Content -Path $connPath -Value '{"connections":[]}' -Encoding UTF8

    $env:DS_UI_SHOT = Join-Path $runOutDir "final-shell.png"
    $env:DS_UI_SMOKE2 = "1"
    $env:DS_UI_SMOKE2_OUT = $runOutDir
    $env:DS_PROVIDER = $runProvider
    $env:DS_CONN = $runConnection

    Write-Host "[ui-smoke2] start $exe provider=$runProvider timeout=${runTimeout}s out=$runOutDir"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
        -PassThru -WindowStyle Hidden

    $timedOut = $false
    if (-not $proc.WaitForExit($runTimeout * 1000)) {
        $timedOut = $true
        Write-Host "[ui-smoke2] TIMEOUT, killing process tree pid=$($proc.Id)"
        try {
            Stop-Process -Id $proc.Id -Force -ErrorAction Stop
        }
        catch {
            Write-Host "[ui-smoke2] kill failed: $($_.Exception.Message)"
        }
    }

    if (-not $proc.HasExited) {
        $proc.WaitForExit(3000) | Out-Null
    }

    # 还原本机真实保存的数据源。
    if ($hadBackup) {
        Copy-Item $connBak $connPath -Force
    }
    else {
        Remove-Item $connPath -Force -ErrorAction SilentlyContinue
    }

    $stepLines = @()
    $totalLine = $null
    if (Test-Path $stdoutLog) {
        $stepLines = Select-String -Path $stdoutLog -Pattern '^SMOKE2 step=' | ForEach-Object { $_.Line }
        $totalMatch = Select-String -Path $stdoutLog -Pattern '^SMOKE2 total=' | Select-Object -Last 1
        if ($totalMatch) {
            $totalLine = $totalMatch.Line
        }
    }

    Write-Host ""
    Write-Host "[ui-smoke2:$runProvider] steps:"
    foreach ($line in $stepLines) {
        Write-Host "  $line"
    }
    if ($totalLine) {
        Write-Host "[ui-smoke2:$runProvider] $totalLine"
    }
    else {
        Write-Host "[ui-smoke2:$runProvider] SMOKE2 total line missing (runner did not complete)"
    }

    if (-not $totalLine) {
        return 2
    }

    $fail = 0
    if ($totalLine -match 'fail=(\d+)') {
        $fail = [int]$Matches[1]
    }
    if ($fail -gt 0) {
        return 1
    }

    if ($timedOut) {
        Write-Host "[ui-smoke2:$runProvider] completed after timeout kill"
    }
    return 0
}

if ($AllProviders) {
    $providers = @("postgres", "mysql", "sqlserver", "sqlite")
    $worst = 0
    foreach ($p in $providers) {
        $pConn = Get-DefaultConnection $p
        $pOut = Join-Path $OutDir $p
        $pTimeout = if ($p -eq "postgres") { 90 } else { 150 }
        if ($TimeoutSeconds -gt 0) {
            $pTimeout = $TimeoutSeconds
        }

        $code = Invoke-Smoke2Run $p $pConn $pOut $pTimeout
        if ($code -gt $worst) {
            $worst = $code
        }
    }

    exit $worst
}

$resolvedConn = $ConnectionString
if ([string]::IsNullOrWhiteSpace($resolvedConn)) {
    $resolvedConn = Get-DefaultConnection $Provider
}

$runTimeout = $TimeoutSeconds
if ($runTimeout -le 0) {
    $runTimeout = if ($Provider -eq "postgres") { 90 } else { 150 }
}

$code = Invoke-Smoke2Run $Provider $resolvedConn $OutDir $runTimeout
exit $code
