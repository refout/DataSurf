<#
.SYNOPSIS
  PARITY 交互态取证：按自检钩子跑单个场景，落 PNG 与 .detail.txt 侧车文件。

.DESCRIPTION
  通过 DS_UI_PARITY_CASE 环境变量把场景交给应用自身自检链走真实产品路径：
  准备数据 → 触发产品交互/装配 → 回读可判定数值 → 渲主窗位图 → Shutdown(0)。
  证据目录：artifacts/parity-interaction/<case>/<provider>/<case>-<theme>.png
  与同名 .detail.txt。

  在线场景（需要探针库）：grid-geometry、grid-select、grid-empty、tree-probe。
  离线场景（不连库）：menu-open、toolbar-icons、editor-multiline、status-right。

.PARAMETER Provider
  postgres | sqlite

.PARAMETER Case
  grid-geometry | grid-select | grid-empty | tree-probe |
  menu-open | toolbar-icons | editor-multiline | status-right

.PARAMETER Theme
  light | dark

.PARAMETER OutRoot
  证据根目录，默认 artifacts/parity-interaction

.PARAMETER Exe
  入口可执行文件路径

.PARAMETER Build
  启动前先编入口工程

.PARAMETER WaitSeconds
  等待自检链出图与明细的秒数

.EXAMPLE
  pwsh ./tools/capture-parity.ps1 -Provider postgres -Case grid-geometry
  pwsh ./tools/capture-parity.ps1 -Provider sqlite -Case editor-multiline
#>
[CmdletBinding()]
param(
  [ValidateSet('postgres', 'sqlite')]
  [string]$Provider = 'postgres',

  [ValidateSet(
    'grid-geometry', 'grid-select', 'grid-empty', 'tree-probe',
    'menu-open', 'toolbar-icons', 'editor-multiline', 'status-right'
  )]
  [string]$Case = 'grid-geometry',

  [ValidateSet('light', 'dark')]
  [string]$Theme = 'light',

  [string]$OutRoot = 'artifacts/parity-interaction',
  [string]$Exe = 'src/DataSurf/bin/Debug/net11.0/DataSurf.exe',
  [switch]$Build,
  [int]$WaitSeconds = 25
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
if (-not [System.IO.Path]::IsPathRooted($Exe)) { $Exe = Join-Path $repoRoot $Exe }

$onlineCases = @('grid-geometry', 'grid-select', 'grid-empty', 'tree-probe')
$isOnline = $onlineCases -contains $Case

if ($Build) {
  $entryCsproj = Join-Path $repoRoot 'src/DataSurf/DataSurf.csproj'
  dotnet build $entryCsproj -v q -m:1 -nodeReuse:false
}

# 同一时刻只允许一条 GUI 线独占窗口；先清残留。
Get-Process DataSurf -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

$caseDir = Join-Path $OutRoot (Join-Path $Case $Provider)
New-Item -ItemType Directory -Force -Path (Join-Path $repoRoot $caseDir) | Out-Null
$detail = Join-Path $repoRoot (Join-Path $caseDir "$Case-$Theme.detail.txt")
$shot = Join-Path $repoRoot (Join-Path $caseDir "$Case-$Theme.png")
# 清掉上一轮残留，避免脚本把旧明细当成本次证据。
Remove-Item $detail, $shot -ErrorAction SilentlyContinue

$env:DS_UI_PARITY_CASE = $Case
$env:DS_PROVIDER = $Provider
$env:DS_THEME = $Theme
$env:DS_UI_PARITY_DIR = (Join-Path $repoRoot $OutRoot)
# SelfCheckCallback 由 DS_UI_SHOT 非空触发；占位图由自检链自己落盘，这里不依赖它。
$env:DS_UI_SHOT = Join-Path $repoRoot 'artifacts/parity-interaction/tools/_tmp/placeholder.png'

if ($Provider -eq 'postgres') {
  $env:DS_CONN = 'Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe'
}
else {
  $env:DS_CONN = ''
}

if (-not (Test-Path $Exe)) { throw "找不到入口可执行文件：$Exe（先加 -Build 或确认 Debug 已构建）" }

$proc = Start-Process -FilePath $Exe -PassThru -NoNewWindow
$deadline = (Get-Date).AddSeconds($WaitSeconds)
while (-not (Test-Path $detail) -and -not $proc.HasExited -and (Get-Date) -lt $deadline) {
  Start-Sleep -Milliseconds 500
}

if (-not (Test-Path $detail)) {
  if (-not $proc.HasExited) { $proc | Stop-Process -Force }
  throw "等待 ${WaitSeconds}s 未出明细文件：$detail"
}

if (-not $proc.HasExited) { $proc.WaitForExit(5000) | Out-Null }
if (-not $proc.HasExited) { $proc | Stop-Process -Force }

# 收尾：确认 GUI 进程清零。
Get-Process DataSurf -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

Write-Host "证据：$detail"
if (Test-Path $shot) { Write-Host "截图：$shot" }
Get-Content $detail | ForEach-Object { Write-Host "  $_" }
