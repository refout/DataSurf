<#
.SYNOPSIS
    DataSurf MEM-SAFE 内存冒烟：清产物 → 构建 → 起桌面进程跑 DS_UI_MEMORY → 解析断言输出。

.DESCRIPTION
    - 构建前清理 src/probe/tests 下的 bin/obj；
    - Start-Process 重定向 stdout/stderr 到文件（禁止管道读子进程输出）；
    - 桌面进程不自退：超时后显式 Kill；
    - 解析 MEMORY 行，打印 MEMORY total=n growth=MB monotonic=0/1；monotonic=1 或 released=0 以非零码退出。

.PARAMETER ConnectionString
    探针连接串；缺省走内置 PG 探针。

.PARAMETER Configuration
    构建配置，默认 Debug。

.PARAMETER OutDir
    产物目录；缺省 artifacts/ui-memory/<yyyyMMdd-HHmm>。

.PARAMETER Rounds
    循环轮次，默认 20。

.PARAMETER TimeoutSeconds
    覆盖默认超时（秒），默认 180。
#>
[CmdletBinding()]
param(
    [string]$ConnectionString = "",
    [string]$Configuration = "Debug",
    [string]$OutDir = "",
    [int]$Rounds = 20,
    [int]$TimeoutSeconds = 180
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
    $OutDir = Join-Path $repoRoot (Join-Path "artifacts" (Join-Path "ui-memory" $stamp))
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
Write-Host "[ui-memory] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ui-memory] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src/DataSurf/bin/$Configuration/net11.0/DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[ui-memory] EXE NOT FOUND: $exe"
    exit 4
}

$stdoutLog = Join-Path $OutDir "desktop-stdout.log"
$stderrLog = Join-Path $OutDir "desktop-stderr.log"
foreach ($log in @($stdoutLog, $stderrLog)) {
    if (Test-Path $log) {
        Remove-Item $log -Force
    }
}

# 3. 起桌面进程，输出重定向到文件；不通过管道读子进程。
# DS_UI_SHOT 是自检链路的触发入口（无此变量时开窗后不跑任何自检）。
$env:DS_UI_SHOT = Join-Path $OutDir "final-shell.png"
$env:DS_UI_MEMORY = "1"
$env:DS_UI_MEMORY_OUT = $OutDir
$env:DS_SMOKE_PG = $ConnectionString
$env:DS_MEM_ROUNDS = "$Rounds"

Write-Host "[ui-memory] start $exe rounds=$Rounds timeout=${TimeoutSeconds}s out=$OutDir"
$proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
    -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
    -PassThru -WindowStyle Hidden

$timedOut = $false
if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    $timedOut = $true
    Write-Host "[ui-memory] TIMEOUT, killing process tree pid=$($proc.Id)"
    try {
        Stop-Process -Id $proc.Id -Force -ErrorAction Stop
    }
    catch {
        Write-Host "[ui-memory] kill failed: $($_.Exception.Message)"
    }
}

if (-not $proc.HasExited) {
    $proc.WaitForExit(3000) | Out-Null
}

# 4. 解析输出。
$roundLines = @()
$totalLine = $null
$releasedLine = $null
if (Test-Path $stdoutLog) {
    $roundLines = Select-String -Path $stdoutLog -Pattern '^MEMORY round=' | ForEach-Object { $_.Line }
    $totalMatch = Select-String -Path $stdoutLog -Pattern '^MEMORY total=' | Select-Object -Last 1
    if ($totalMatch) {
        $totalLine = $totalMatch.Line
    }

    $releasedMatch = Select-String -Path $stdoutLog -Pattern '^MEMORY released=' | Select-Object -Last 1
    if ($releasedMatch) {
        $releasedLine = $releasedMatch.Line
    }
}

Write-Host ""
Write-Host "[ui-memory] rounds:"
foreach ($line in $roundLines) {
    Write-Host "  $line"
}
if ($releasedLine) {
    Write-Host "[ui-memory] $releasedLine"
}
if ($totalLine) {
    Write-Host "[ui-memory] $totalLine"
}
else {
    Write-Host "[ui-memory] MEMORY total line missing (runner did not complete)"
}

# 5. 退出码：0 全过；1 有失败；2 未跑完整。
if (-not $totalLine) {
    exit 2
}

$fail = 0
if ($totalLine -match 'monotonic=1') {
    $fail = 1
}
if ($releasedLine -and $releasedLine -match 'released=0') {
    $fail = 1
}
if ($fail -gt 0) {
    exit 1
}

if ($timedOut) {
    Write-Host "[ui-memory] completed after timeout kill"
}
exit 0
