<#
.SYNOPSIS
  PARITY-DIFF 主窗分区取证脚本（桌面空闲后调用；本文件本身不开窗）。

.DESCRIPTION
  按「区域 → 打开哪个面板/菜单 → 剪辑哪块 → 输出文件名」的固定链路跑一次取证：
  1. （可选）先编入口工程；
  2. 以 DS_UI_SHOT / DS_THEME 环境变量启动 DataSurf 主窗，由现有 CaptureAsync 自检链渲一张全窗位图；
  3. 离线按区域裁切框（按 Scale/100 换算），落盘规范文件名。

  交互态（菜单展开、图标五态、树选中、页签关闭热区、网格三态）现有自检钩子不能自动触发，
  用 -ManualPause 开窗后人工触发；按需截图钩子待补，见 pixel-diff.md「待补第 9 类」。

.PARAMETER Region
  menu | icons | tree | tabs | editor | grid | status | frame | zoom

.PARAMETER Theme
  light | dark

.PARAMETER Scale
  100 | 150 | 200

.PARAMETER OutRoot
  交付根目录，默认 artifacts/parity-diff

.PARAMETER Exe
  入口可执行文件路径

.PARAMETER Build
  启动前先 dotnet build 入口工程

.PARAMETER ManualPause
  开窗后暂停，等人工触发交互态（菜单/悬停/选中），回车后继续

.PARAMETER WaitSeconds
  等待自检链出图的秒数

.EXAMPLE
  pwsh ./tools/capture-regions.ps1 -Region editor -Theme light -Scale 100
  pwsh ./tools/capture-regions.ps1 -Region zoom -Theme dark -Scale 200
#>
[CmdletBinding()]
param(
  [ValidateSet('menu', 'icons', 'tree', 'tabs', 'editor', 'grid', 'status', 'frame', 'zoom')]
  [string]$Region,

  [ValidateSet('light', 'dark')]
  [string]$Theme = 'light',

  [ValidateSet(100, 150, 200)]
  [int]$Scale = 100,

  [string]$OutRoot = 'artifacts/parity-diff',
  [string]$Exe = 'src/DataSurf/bin/Debug/net11.0/DataSurf.exe',
  [switch]$Build,
  [switch]$ManualPause,
  [int]$WaitSeconds = 20
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path $Exe)) { $Exe = (Join-Path $repoRoot $Exe) }

# 100%（1440×900）基准裁切框：left, upper, right, lower
# 与 tools/analyze_ours.py 实测带高一致；150/200 由脚本按 Scale/100 换算。
$Regions = @(
  # key,        N,  标签,              100% 裁切框,                                                                          人工/自动动作
  @{ key = 'icons'; n = 1; label = '主工具栏';   box = @(0, 0, 1440, 34);    action = '自动：随主窗普通态出图；悬停/按下/选中/禁用需 -ManualPause 分别触发。' },
  @{ key = 'tree';  n = 2; label = '导航标题行'; box = @(0, 35, 300, 96);   action = '自动：随主窗出图；多级缩进与选中态需展开/点选后补拍。' },
  @{ key = 'tree';  n = 3; label = '导航树';     box = @(0, 97, 300, 550);  action = '自动：随主窗出图；点选一行后补拍选中态底色与左侧高亮条。' },
  @{ key = 'tabs';  n = 4; label = '编辑器页签'; box = @(300, 35, 1440, 61); action = '自动：随主窗出图；多开页签后补拍活动态/关闭钮/溢出下拉。' },
  @{ key = 'editor'; n = 5; label = '编辑器正文'; box = @(300, 63, 1440, 550); action = '自动：空编辑器出图；写入示例 SQL 后补拍行号栏/当前行/折叠槽/缩进参考线/光标。' },
  @{ key = 'grid';  n = 6; label = '结果网格';   box = @(300, 551, 1440, 875); action = '自动：空态出图；在线探针查询后补拍表头/行高/选中/悬停/失焦三态。' },
  @{ key = 'status'; n = 7; label = '状态栏';    box = @(0, 876, 1440, 899); action = '自动：随主窗出图；复核右对齐指标位置与分段。' },
  @{ key = 'frame'; n = 8; label = '整体框架';   box = @(0, 0, 1440, 900);   action = '自动：全窗；复核标题栏高/圆角/分割条/阴影边框。' },
  @{ key = 'zoom';  n = 8; label = '缩放全窗';   box = @(0, 0, 1440, 900);   action = '按 Scale 出全窗；核对间距/字号/边框随缩放线性无错位。' }
)

# menu 复用 r1 顶部条裁切框，下拉浮层为顶层窗，主窗位图不含，需另截。
$MenuBox = @(0, 0, 1440, 34)

$shotDir = Join-Path $OutRoot "shots-$Theme"
$tmpDir = Join-Path $OutRoot 'tools/_tmp'
New-Item -ItemType Directory -Force -Path $shotDir, $tmpDir | Out-Null

if ($Build) {
  $entryCsproj = Join-Path $repoRoot 'src/DataSurf/DataSurf.csproj'
  dotnet build $entryCsproj --nologo -v q -m:1
}

$fullShot = Join-Path $tmpDir "full-$Region-$Theme-$Scale.png"
$env:DS_UI_SHOT = $fullShot
$env:DS_THEME = $Theme
$env:DS_UI_SHOT_SCALE = ($Scale / 100.0).ToString([System.Globalization.CultureInfo]::InvariantCulture)
$env:DS_UI_HOLD = if ($ManualPause) { '1' } else { '0' }

if ($ManualPause) {
  Write-Host '[手动触发] 开窗后请按区域动作触发交互态，完成后回车继续：' -ForegroundColor Yellow
  Write-Host ($Regions | Where-Object key -eq $Region | ForEach-Object action)
}

$proc = Start-Process -FilePath $Exe -PassThru -NoNewWindow
$deadline = (Get-Date).AddSeconds($WaitSeconds)
while (-not (Test-Path $fullShot) -and (Get-Date) -lt $deadline) {
  Start-Sleep -Milliseconds 500
  if ($ManualPause) { Read-Host '触发完交互态后回车继续' | Out-Null; break }
}

if (-not (Test-Path $fullShot)) {
  throw "等待 ${WaitSeconds}s 未出全窗位图：$fullShot"
}

$scaleFactor = $Scale / 100.0
$targets = if ($Region -eq 'menu') {
  @(@{ n = 1; label = '菜单入口条'; box = $MenuBox })
} else {
  $Regions | Where-Object { $_.key -eq $Region }
}

foreach ($t in $targets) {
  $l = [int]($t.box[0] * $scaleFactor)
  $u = [int]($t.box[1] * $scaleFactor)
  $r = [int]($t.box[2] * $scaleFactor)
  $d = [int]($t.box[3] * $scaleFactor)
  $name = "r$($t.n)-$Region-$Theme-$Scale.png"
  $out = Join-Path $shotDir $name
  python (Join-Path $PSScriptRoot 'crop_one.py') $fullShot $out $l $u $r $d
  Write-Host "已落盘：$out"
}

if (-not $ManualPause -and -not $proc.HasExited) { $proc.WaitForExit($WaitSeconds * 1000) | Out-Null }
Write-Host '判据见 artifacts/parity-diff/pixel-diff.md「合格阈值」小节，拍到后按阈值判 PASS/FAIL。'
