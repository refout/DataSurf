<#
.SYNOPSIS
    DataSurf UI 冒烟可重复套件：清产物 → 构建 → 起桌面进程跑 DS_UI_SMOKE → 解析断言输出。

.DESCRIPTION
    - 构建前清理 src/probe/tests 下的 bin/obj；
    - Start-Process 重定向 stdout/stderr 到文件（禁止管道读子进程输出）；
    - 桌面进程不自退：超时后显式 Kill；
    - 解析 SMOKE 行，打印 SMOKE total=N pass=M fail=K；fail>0 以非零码退出。

.PARAMETER Provider
    探针数据源：postgres（默认，超时 60s）；其它 provider 超时 90s。

.PARAMETER ConnectionString
    探针连接串；缺省走内置 PG 探针。

.PARAMETER Configuration
    构建配置，默认 Debug。

.PARAMETER OutDir
    截图与 smoke-result.txt 产物目录；缺省 artifacts/ui-smoke/<yyyyMMdd-HHmm>。

.PARAMETER TimeoutSeconds
    覆盖默认超时（秒）。

.PARAMETER Suite
    冒烟套件：smoke（默认，DS_UI_SMOKE=1，原 10 步）；smoke2（DS_UI_SMOKE2=1，全链路回归）。
#>
[CmdletBinding()]
param(
    [string]$Provider = "postgres",
    [string]$ConnectionString = "",
    [string]$Configuration = "Debug",
    [string]$OutDir = "",
    [int]$TimeoutSeconds = 0,
    [ValidateSet("smoke", "smoke2")]
    [string]$Suite = "smoke"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "DataSurf.slnx"

if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    $ConnectionString = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
}

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $stamp = Get-Date -Format "yyyyMMdd-HHmm"
    $OutDir = Join-Path $repoRoot (Join-Path "artifacts" (Join-Path "ui-smoke" $stamp))
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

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
Write-Host "[ui-smoke] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ui-smoke] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src/DataSurf/bin/$Configuration/net11.0/DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[ui-smoke] EXE NOT FOUND: $exe"
    exit 4
}

# 3. 超时口径：PG 60s，其它 90s；可用 -TimeoutSeconds 覆盖。
if ($TimeoutSeconds -le 0) {
    $TimeoutSeconds = if ($Provider -eq "postgres") { 60 } else { 90 }
}

$stdoutLog = Join-Path $OutDir "desktop-stdout.log"
$stderrLog = Join-Path $OutDir "desktop-stderr.log"
foreach ($log in @($stdoutLog, $stderrLog)) {
    if (Test-Path $log) {
        Remove-Item $log -Force
    }
}

# 4. 起桌面进程，输出重定向到文件；不通过管道读子进程。
$env:DS_UI_SHOT = Join-Path $OutDir "final-shell.png"
$env:DS_PROVIDER = $Provider
$env:DS_CONN = $ConnectionString
if ($Suite -eq "smoke2") {
    $env:DS_UI_SMOKE2 = "1"
    $env:DS_UI_SMOKE2_OUT = $OutDir
}
else {
    $env:DS_UI_SMOKE = "1"
    $env:DS_UI_SMOKE_OUT = $OutDir
}

Write-Host "[ui-smoke] start $exe timeout=${TimeoutSeconds}s out=$OutDir"
$proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
    -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
    -PassThru -WindowStyle Hidden

$timedOut = $false
if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    $timedOut = $true
    Write-Host "[ui-smoke] TIMEOUT, killing process tree pid=$($proc.Id)"
    try {
        Stop-Process -Id $proc.Id -Force -ErrorAction Stop
    }
    catch {
        Write-Host "[ui-smoke] kill failed: $($_.Exception.Message)"
    }
}

if (-not $proc.HasExited) {
    $proc.WaitForExit(3000) | Out-Null
}

# 5. 解析输出。
$stepPattern = if ($Suite -eq "smoke2") { '^SMOKE2 step=' } else { '^SMOKE step=' }
$totalPattern = if ($Suite -eq "smoke2") { '^SMOKE2 total=' } else { '^SMOKE total=' }
$stepLines = @()
$totalLine = $null
if (Test-Path $stdoutLog) {
    $stepLines = Select-String -Path $stdoutLog -Pattern $stepPattern | ForEach-Object { $_.Line }
    $totalMatch = Select-String -Path $stdoutLog -Pattern $totalPattern | Select-Object -Last 1
    if ($totalMatch) {
        $totalLine = $totalMatch.Line
    }
}

Write-Host ""
Write-Host "[ui-smoke] steps:"
foreach ($line in $stepLines) {
    Write-Host "  $line"
}
if ($totalLine) {
    Write-Host "[ui-smoke] $totalLine"
}
else {
    Write-Host "[ui-smoke] SMOKE total line missing (runner did not complete)"
}

# 6. 退出码：0 全过；1 有失败；2 未跑完整。
if (-not $totalLine) {
    exit 2
}

$fail = 0
if ($totalLine -match 'fail=(\d+)') {
    $fail = [int]$Matches[1]
}
if ($fail -gt 0) {
    exit 1
}

if ($timedOut) {
    Write-Host "[ui-smoke] completed after timeout kill"
}
exit 0
