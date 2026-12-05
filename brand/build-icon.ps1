# DataSurf 图标生成器（引擎模式 / 类别模式）
# 用法:
#   pwsh -File build-icon.ps1 -Config engines.json -Out datasurf-icon-gridbg.svg [-Preview out.png] [-Transparent]
param(
  [string]$Config  = "$PSScriptRoot\engines.json",
  [string]$Out     = "$PSScriptRoot\datasurf-icon-gridbg.svg",
  [string]$Preview = "",
  [switch]$Transparent
)
$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
function N([double]$v) { return [string]::Format($inv, '{0:0.###}', $v) }

$cfg = Get-Content -LiteralPath $Config -Raw -Encoding UTF8 | ConvertFrom-Json
$mode = if ($cfg.mode) { [string]$cfg.mode } else { 'engine' }
$engines = @($cfg.engines)
if ($engines.Count -eq 0) { throw 'engines 为空' }

$NCOL = 5; $NROW = 6
$X0 = 8.0; $Y0 = 12.0; $DX = 61.5; $DY = 50.0; $CW = 56.0; $CH = 44.0; $RAD = 8.0
$ROW_BASE = @(0.62, 0.30, 0.26, 0.31, 0.27, 0.25)

# ---------- 决定"上色单元"：engine 模式=单个引擎，category 模式=类别 ----------
$groups = @()
if ($mode -eq 'mono') {
  $groups += [pscustomobject]@{ id = 'mono'; color = [string]$cfg.monoColor; weight = 1; members = $engines }
} elseif ($mode -eq 'category') {
  $cats = @($cfg.categories)
  if ($cats.Count -eq 0) { throw 'category 模式需要 categories' }
  foreach ($c in $cats) {
    $members = @($engines | Where-Object { $_.category -eq $c.id })
    if ($members.Count -eq 0) { continue }
    $groups += [pscustomobject]@{ id = $c.id; color = $c.color; weight = [double]$c.weight; members = $members }
  }
} else {
  foreach ($e in $engines) {
    $groups += [pscustomobject]@{ id = $e.id; color = $e.color; weight = [double]$e.weight; members = @($e) }
  }
}
if ($groups.Count -eq 0) { throw '没有可上色的单元' }

# ---------- 列配额：最大余数法，每组至少 1 列，总和 = 5 ----------
function Get-Quota($items, [int]$total) {
  $sum = 0.0; foreach ($i in $items) { $sum += [double]$i.weight }
  if ($sum -le 0) { $sum = [double]$items.Count }
  $q = @(); $rem = @()
  foreach ($i in $items) {
    $exact = [double]$i.weight / $sum * $total
    $q += [Math]::Max(1, [int][Math]::Floor($exact))
    $rem += ($exact - [Math]::Floor($exact))
  }
  while ((($q | Measure-Object -Sum).Sum) -gt $total) {
    $i = 0; for ($k = 1; $k -lt $q.Count; $k++) { if ($q[$k] -gt $q[$i]) { $i = $k } }
    $q[$i] -= 1
  }
  while ((($q | Measure-Object -Sum).Sum) -lt $total) {
    $i = 0; for ($k = 1; $k -lt $rem.Count; $k++) { if ($rem[$k] -gt $rem[$i]) { $i = $k } }
    $q[$i] += 1; $rem[$i] = -1
  }
  return $q
}
$quota = Get-Quota $groups $NCOL

# ---------- 列 -> 单元格（同组内多个引擎按列优先顺序分带） ----------
$colCells = @{}
if ($mode -eq 'cell') {
  # 格子模式：一格 = 一个引擎，30 格按权重连续分配（列优先）
  $sum = 0.0; foreach ($e in $engines) { $sum += [double]$e.weight }
  if ($sum -le 0) { $sum = [double]$engines.Count }
  $tot = $NCOL * $NROW
  $slotsArr = @()
  foreach ($e in $engines) { $slotsArr += [Math]::Max(1, [int][Math]::Round([double]$e.weight / $sum * $tot)) }
  while ((($slotsArr | Measure-Object -Sum).Sum) -gt $tot) {
    $i = 0; for ($k = 1; $k -lt $slotsArr.Count; $k++) { if ($slotsArr[$k] -gt $slotsArr[$i]) { $i = $k } }
    $slotsArr[$i] -= 1
  }
  while ((($slotsArr | Measure-Object -Sum).Sum) -lt $tot) { $slotsArr[0] += 1 }
  $k2 = 0
  for ($ei = 0; $ei -lt $engines.Count; $ei++) {
    for ($n = 0; $n -lt [int]$slotsArr[$ei]; $n++) {
      if ($k2 -ge $tot) { break }
      $c = [int][Math]::Floor($k2 / $NROW); $r = $k2 % $NROW
      $colCells["$c,$r"] = @{ color = [string]$engines[$ei].color; bias = ((($ei % 5) - 2) * 0.04) }
      $k2++
    }
  }
} else {
  $colIdx = 0
  for ($gi = 0; $gi -lt $groups.Count; $gi++) {
    $g = $groups[$gi]
    $q = [int]$quota[$gi]
    $members = @($g.members)
    $slots = $q * $NROW
    $m = $members.Count
    for ($s = 0; $s -lt $slots; $s++) {
      $c = [int][Math]::Floor($s / $NROW); $r = $s % $NROW
      $ei = [int][Math]::Floor($s * $m / $slots)
      if ($ei -ge $m) { $ei = $m - 1 }
      $colCells["$($colIdx + $c),$r"] = @{ color = $g.color; bias = ((($ei % 5) - 2) * 0.05) }
    }
    $colIdx += $q
  }
}

# ---------- 出 SVG ----------
$cells = ''
if ($cfg.grid -ne $false) {
for ($c = 0; $c -lt $NCOL; $c++) {
  for ($r = 0; $r -lt $NROW; $r++) {
    $cell = $colCells["$c,$r"]; if (-not $cell) { continue }
    $jit = @(0.03, -0.04, 0.05, -0.02, 0.01, -0.05, 0.04, 0.00, -0.03, 0.02)[($c * 7 + $r * 3) % 10]
    $fill = $cell.color
    if ($r -eq 0 -and $cfg.headerColor) { $fill = [string]$cfg.headerColor }
    $op = [double]$ROW_BASE[$r] + $jit + [double]$cell.bias
    if ($r -eq 0) { $op = 0.62 + [double]$cell.bias }
    $op = [Math]::Max(0.15, [Math]::Min(0.68, $op))
    $x = $X0 + $c * $DX; $y = $Y0 + $r * $DY
    $cells += "<rect x=`"$(N $x)`" y=`"$(N $y)`" width=`"$(N $CW)`" height=`"$(N $CH)`" rx=`"$(N $RAD)`" fill=`"$fill`" fill-opacity=`"$(N $op)`"/>"
  }
}
}
$poolRect = if ($cfg.vignette -eq $false) { '' } else { '<rect width="320" height="320" fill="url(#pool)"/>' }

$outlineGroup = if ($cfg.outlineColor) { '<g transform="translate(66,62) scale(0.5)"><g fill="none" stroke="' + [string]$cfg.outlineColor + '" stroke-width="38" stroke-linecap="round" stroke-linejoin="round" transform="translate(10.6,0) skewX(-8)"><path d="M54 260 V60 H94 A100 100 0 0 1 94 260 Z"/><path d="M318 92 C318 60 274 48 244 68 C214 88 234 120 266 140 C298 160 312 196 324 220 C300 246 258 240 250 206"/></g></g>' } else { '' }
$railC = if ($cfg.rail) { @($cfg.rail) } else { @('#5FD0FF','#3F84FF','#8B6BFF') }
$waveW = if ($cfg.waveWidth) { [string]$cfg.waveWidth } else { '8' }
$haloW = if ($cfg.waveWidth) { [string]([double]$cfg.waveWidth + 5) } else { '13' }
$inkW = if ($cfg.inkWidth) { [string]$cfg.inkWidth } else { '30' }
$shadowAttr = if ($cfg.shadow -eq $false) { '' } else { ' filter="url(#sh)"' }
$bgFill = if ($cfg.bgColor) { [string]$cfg.bgColor } else { 'url(#bg)' }
$ink = if ($cfg.inkColor) { [string]$cfg.inkColor } else { '#FFFFFF' }
$rim = if ($cfg.bgColor -eq 'none') { '' } elseif ($cfg.inkColor) { '<rect x="1.5" y="1.5" width="317" height="317" rx="70.5" fill="none" stroke="#000000" stroke-opacity="0.10" stroke-width="3"/>' } else { '<rect x="1.5" y="1.5" width="317" height="317" rx="70.5" fill="none" stroke="#FFFFFF" stroke-opacity="0.12" stroke-width="3"/>' }
$haloPath = if ($cfg.halo -eq $false) { '' } else { '<path d="M64 236 C92 236 106 217 138 217 C170 217 182 244 214 244 C240 244 252 230 256 226" fill="none" stroke="#05090D" stroke-opacity="0.3" stroke-width="' + $haloW + '" stroke-linecap="round"/>' }
$svg = @"
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 320 320" width="512" height="512" role="img" aria-label="DataSurf"><defs><linearGradient id="bg" x1="160" y1="0" x2="160" y2="320" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="#3A5F7D"/><stop offset="0.55" stop-color="#22405A"/><stop offset="1" stop-color="#101F2C"/></linearGradient><linearGradient id="rail" x1="64" y1="0" x2="256" y2="0" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="$($railC[0])"/><stop offset="0.55" stop-color="$($railC[1])"/><stop offset="1" stop-color="$($railC[2])"/></linearGradient><radialGradient id="pool" cx="160" cy="150" r="130" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="#05090D" stop-opacity="0.74"/><stop offset="0.62" stop-color="#05090D" stop-opacity="0.40"/><stop offset="1" stop-color="#05090D" stop-opacity="0"/></radialGradient><clipPath id="tileClip"><rect width="320" height="320" rx="72"/></clipPath><filter id="sh" x="-40%" y="-40%" width="180%" height="180%"><feDropShadow dx="0" dy="6" stdDeviation="8" flood-color="#000000" flood-opacity="0.7"/></filter></defs><g clip-path="url(#tileClip)"><rect width="320" height="320" fill="$bgFill"/><g>$cells</g>$poolRect</g>$rim$outlineGroup<g$shadowAttr><g transform="translate(66,62) scale(0.5)"><g fill="none" stroke="$ink" stroke-width="$inkW" stroke-linecap="round" stroke-linejoin="round" transform="translate(10.6,0) skewX(-8)"><path d="M54 260 V60 H94 A100 100 0 0 1 94 260 Z"/><path d="M318 92 C318 60 274 48 244 68 C214 88 234 120 266 140 C298 160 312 196 324 220 C300 246 258 240 250 206"/></g></g></g>$haloPath<path d="M64 236 C92 236 106 217 138 217 C170 217 182 244 214 244 C240 244 252 230 256 226" fill="none" stroke="url(#rail)" stroke-width="$waveW" stroke-linecap="round"/></svg>
"@
# 清理未使用的 defs，保持文件干净
if ($cfg.bgColor) { $svg = $svg -replace '<linearGradient id="bg".*?</linearGradient>', '' }
if ($cfg.vignette -eq $false) { $svg = $svg -replace '<radialGradient id="pool".*?</radialGradient>', '' }
Set-Content -LiteralPath $Out -Value $svg.Trim() -Encoding UTF8 -NoNewline
Write-Output "wrote $Out  mode=$mode  groups=$($groups.Count)  engines=$($engines.Count)"

if ($Preview) {
  $tmp = Join-Path $env:TEMP ("dsicon_" + [guid]::NewGuid().ToString('N').Substring(0, 6))
  New-Item -ItemType Directory -Path $tmp | Out-Null
  Copy-Item -LiteralPath $Out -Destination (Join-Path $tmp 'i.svg')
  $bgc = if ($Transparent) { '#00000000' } else { '#101317' }
  $html = "<html><body style='margin:0;background:$bgc'><img src='i.svg' style='width:512px;height:512px;display:block'><div style='display:flex;gap:12px;margin-top:12px'><img src='i.svg' style='width:64px;height:64px'><img src='i.svg' style='width:32px;height:32px'><img src='i.svg' style='width:20px;height:20px'></div></body></html>"
  Set-Content -LiteralPath (Join-Path $tmp 'p.html') -Value $html -Encoding UTF8
  $edge = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
  if (-not (Test-Path $edge)) { $edge = 'C:\Program Files\Microsoft\Edge\Application\msedge.exe' }
  Start-Process -FilePath $edge -ArgumentList @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--window-size=512,610', '--force-device-scale-factor=2', "--user-data-dir=$tmp\ud", "--screenshot=$Preview", ("file:///" + ($tmp -replace '\\', '/') + "/p.html")) -Wait -NoNewWindow
  Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
  Write-Output "preview $Preview"
}
