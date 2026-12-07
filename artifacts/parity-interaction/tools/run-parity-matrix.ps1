<#
.SYNOPSIS
  PARITY 交互态矩阵：PG + SQLite 各跑一遍 8 个自检场景（light），逐场景落证据。

.DESCRIPTION
  在线场景走探针库；离线场景不连库。每个场景独立起一条 GUI 线，跑完进程清零再起下一条，
  避免两条 GUI 线独占窗口冲突。明细与截图落 artifacts/parity-interaction/<case>/<provider>/。

.PARAMETER Providers
  要跑的提供方，默认 postgres, sqlite

.PARAMETER Theme
  light | dark

.PARAMETER Build
  启动前先编入口工程

.EXAMPLE
  pwsh ./tools/run-parity-matrix.ps1
  pwsh ./tools/run-parity-matrix.ps1 -Providers sqlite
#>
[CmdletBinding()]
param(
  [string[]]$Providers = @('postgres', 'sqlite'),
  [ValidateSet('light', 'dark')]
  [string]$Theme = 'light',
  [switch]$Build,
  [int]$WaitSeconds = 25
)

$ErrorActionPreference = 'Stop'
$scriptDir = $PSScriptRoot
$cases = @(
  'grid-geometry', 'grid-select', 'grid-empty', 'tree-probe',
  'menu-open', 'toolbar-icons', 'editor-multiline', 'status-right'
)

foreach ($provider in $Providers) {
  foreach ($case in $cases) {
    Write-Host "=== $provider / $case / $Theme ===" -ForegroundColor Cyan
    & (Join-Path $scriptDir 'capture-parity.ps1') -Provider $provider -Case $case -Theme $Theme -Build:$Build -WaitSeconds $WaitSeconds
    $Build = $false
    Start-Sleep -Milliseconds 500
  }
}

Write-Host '矩阵完成。判定基线见 artifacts/parity-diff/pixel-diff.md「合格阈值」。'
