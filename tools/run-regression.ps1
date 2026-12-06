<#
.SYNOPSIS
    DataSurf 合并前回归闸门：build → test → format → smoke2 串行，任一失败非零退出。

.DESCRIPTION
    供后续批次在合并前跑全量回归：
      1. dotnet build（失败退出 3）
      2. dotnet test（失败退出 1；测试数量不应减少）
      3. dotnet format --verify-no-changes（不干净退出 1）
      4. run-ui-smoke2.ps1（默认 PG 探针；失败退出 1）
    任一步非零即中止后续步骤并以对应非零码退出。

.PARAMETER Configuration
    构建/测试配置，默认 Debug。

.PARAMETER SkipSmoke
    跳过第 4 步 UI 冒烟（无显示器或纯后端批次使用）。

.PARAMETER SmokeTimeoutSeconds
    SMOKE2 桌面进程超时（秒），默认 120。
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Debug",
    [switch]$SkipSmoke,
    [int]$SmokeTimeoutSeconds = 120
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "DataSurf.slnx"
$smokeScript = Join-Path $PSScriptRoot "run-ui-smoke2.ps1"

function Fail([string]$message, [int]$code) {
    Write-Host "[regression] $message"
    exit $code
}

# 1. 构建。
Write-Host "[regression] 1/4 dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Fail "BUILD FAILED exit=$LASTEXITCODE" 3
}

# 2. 测试。
Write-Host "[regression] 2/4 dotnet test $solution ($Configuration)"
dotnet test $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Fail "TEST FAILED exit=$LASTEXITCODE" 1
}

# 3. 格式校验。
Write-Host "[regression] 3/4 dotnet format --verify-no-changes"
dotnet format $solution --verify-no-changes --nologo
if ($LASTEXITCODE -ne 0) {
    Fail "FORMAT DIRTY exit=$LASTEXITCODE" 1
}

# 4. UI 全链路回归。
if ($SkipSmoke) {
    Write-Host "[regression] 4/4 smoke2 skipped (-SkipSmoke)"
}
else {
    Write-Host "[regression] 4/4 run-ui-smoke2.ps1"
    & $smokeScript -Configuration $Configuration -TimeoutSeconds $SmokeTimeoutSeconds
    if ($LASTEXITCODE -ne 0) {
        Fail "SMOKE2 FAILED exit=$LASTEXITCODE" 1
    }
}

Write-Host "[regression] ALL GREEN"
exit 0
