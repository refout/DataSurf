# RenderBand 逐像素量测：自渲染 PNG 竖带/横带/右缘字形边缘/OOB 复核/参考裁剪剖面对比。
# 纯只读分析，不修改应用行为。输出控制台文本 + analysis.json。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$art = Split-Path -Parent $MyInvocation.MyCommand.Path
$shot = Join-Path $art 'main-window.png'
$log  = Join-Path $art 'desktop-stdout.log'

# ---------- 读入位图 ----------
$img = [System.Drawing.Bitmap]::FromFile($shot)
$W = $img.Width
$H = $img.Height
$rect = New-Object System.Drawing.Rectangle(0, 0, $W, $H)
$data = $img.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$bytes = New-Object byte[] ($data.Stride * $H)
[System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
$img.UnlockBits($data)

function Get-Pixel([int]$x, [int]$y)
{
    $i = $y * $data.Stride + $x * 4
    return [pscustomobject]@{ B = $bytes[$i]; G = $bytes[$i + 1]; R = $bytes[$i + 2]; A = $bytes[$i + 3] }
}

function Lum($r, $g, $b) { return 0.299 * $r + 0.587 * $g + 0.114 * $b }

# ---------- 1. 全图基础统计 ----------
$colDarkFrac = New-Object double[] $W
$rowDarkFrac = New-Object double[] $H
$totalDark = 0
$sumR = 0.0; $sumG = 0.0; $sumB = 0.0
$colorCount = @{}

for ($y = 0; $y -lt $H; $y++)
{
    for ($x = 0; $x -lt $W; $x++)
    {
        $p = Get-Pixel $x $y
        $l = Lum $p.R $p.G $p.B
        if ($l -lt 60)
        {
            $colDarkFrac[$x]++
            $rowDarkFrac[$y]++
            $totalDark++
        }
        $sumR += $p.R; $sumG += $p.G; $sumB += $p.B
        $key = '{0:X2}{1:X2}{2:X2}' -f $p.R, $p.G, $p.B
        if ($colorCount.ContainsKey($key)) { $colorCount[$key]++ } else { $colorCount[$key] = 1 }
    }
}
for ($x = 0; $x -lt $W; $x++) { $colDarkFrac[$x] /= $H }
for ($y = 0; $y -lt $H; $y++) { $rowDarkFrac[$y] /= $W }

$avgR = [int]($sumR / ($W * $H)); $avgG = [int]($sumG / ($W * $H)); $avgB = [int]($sumB / ($W * $H))
$avgHex = '#{0:X2}{1:X2}{2:X2}' -f $avgR, $avgG, $avgB

Write-Host "=== 1. 位图基础 ==="
Write-Host ("bitmap={0}x{1}  avgRGB=({2},{3},{4}) avgHex={5}  darkPixels={6} ({7:P1})" -f $W, $H, $avgR, $avgG, $avgB, $avgHex, $totalDark, ($totalDark / ($W * $H)))

# ---------- 2. 竖带扫描：≥95% 行同为深色(L<60)的连续列区间 ----------
Write-Host "`n=== 2. 竖带扫描（深色阈值 L<60，列深色占比≥0.95）==="
$colBand = New-Object System.Collections.ArrayList
$inBand = $false; $start = 0
for ($x = 0; $x -lt $W; $x++)
{
    $hit = $colDarkFrac[$x] -ge 0.95
    if ($hit -and -not $inBand) { $inBand = $true; $start = $x }
    elseif (-not $hit -and $inBand)
    {
        $inBand = $false
        $colBand.Add(@($start, $x - 1))
    }
}
if ($inBand) { $colBand.Add(@($start, $W - 1)) }

if ($colBand.Count -eq 0) { Write-Host "无满足 ≥95% 行深色的连续竖列区间。" }
foreach ($b in $colBand)
{
    $bs = $b[0]; $be = $b[1]
    $darkColors = @{}
    for ($y = 0; $y -lt $H; $y++)
    {
        for ($x = $bs; $x -le $be; $x++)
        {
            $p = Get-Pixel $x $y
            if ((Lum $p.R $p.G $p.B) -lt 60)
            {
                $k = '{0:X2}{1:X2}{2:X2}' -f $p.R, $p.G, $p.B
                if ($darkColors.ContainsKey($k)) { $darkColors[$k]++ } else { $darkColors[$k] = 1 }
            }
        }
    }
    $top = $darkColors.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1
    $hex = if ($top) { '#' + $top.Key } else { '-' }
    $peak = 0.0
    for ($x = $bs; $x -le $be; $x++) { if ($colDarkFrac[$x] -gt $peak) { $peak = $colDarkFrac[$x] } }
    Write-Host ("竖带 x=[{0}..{1}] 宽={2}px 主深色={3} 深色占比峰值={4:P1}" -f $bs, $be, ($be-$bs+1), $hex, $peak)
}

# ---------- 2b. 横带扫描：底部区域 ≥95% 列同为深色的连续行区间 ----------
Write-Host "`n=== 2b. 横带扫描（底部 y≥800，行深色占比≥0.95）==="
$rowBand = New-Object System.Collections.ArrayList
$inBand = $false; $start = 0
$bottomY0 = [Math]::Max(0, $H - 100)
for ($y = $bottomY0; $y -lt $H; $y++)
{
    $hit = $rowDarkFrac[$y] -ge 0.95
    if ($hit -and -not $inBand) { $inBand = $true; $start = $y }
    elseif (-not $hit -and $inBand)
    {
        $inBand = $false
        $rowBand.Add(@($start, $y - 1))
    }
}
if ($inBand) { $rowBand.Add(@($start, $H - 1)) }

if ($rowBand.Count -eq 0) { Write-Host "底部区域无满足 ≥95% 列深色的连续横行区间。" }
foreach ($b in $rowBand)
{
    $bs = $b[0]; $be = $b[1]
    $darkColors = @{}
    for ($y = $bs; $y -le $be; $y++)
    {
        for ($x = 0; $x -lt $W; $x++)
        {
            $p = Get-Pixel $x $y
            if ((Lum $p.R $p.G $p.B) -lt 60)
            {
                $k = '{0:X2}{1:X2}{2:X2}' -f $p.R, $p.G, $p.B
                if ($darkColors.ContainsKey($k)) { $darkColors[$k]++ } else { $darkColors[$k] = 1 }
            }
        }
    }
    $top = $darkColors.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1
    $hex = if ($top) { '#' + $top.Key } else { '-' }
    $peak = 0.0
    for ($y = $bs; $y -le $be; $y++) { if ($rowDarkFrac[$y] -gt $peak) { $peak = $rowDarkFrac[$y] } }
    Write-Host ("横带 y=[{0}..{1}] 高={2}px 主深色={3} 深色占比峰值={4:P1}" -f $bs, $be, ($be-$bs+1), $hex, $peak)
}

# ---------- 3. 编辑器右缘最后 40 列：独特色数 / 平均亮度 / 竖向边缘交替 ----------
Write-Host "`n=== 3. 编辑器右缘最后 40 列（x=$($W-40)..$($W-1)）字形边缘代理指标 ==="
$edge0 = $W - 40
for ($x = $edge0; $x -lt $W; $x++)
{
    $uniq = @{}
    $lumSum = 0.0; $darkCnt = 0; $alt = 0; $prevDark = $false
    for ($y = 0; $y -lt $H; $y++)
    {
        $p = Get-Pixel $x $y
        $l = Lum $p.R $p.G $p.B
        $uniq['{0:X2}{1:X2}{2:X2}' -f $p.R, $p.G, $p.B] = 1
        $lumSum += $l
        $isDark = $l -lt 60
        if ($y -gt 0 -and $isDark -ne $prevDark) { $alt++ }
        $prevDark = $isDark
        if ($isDark) { $darkCnt++ }
    }
    $meanL = $lumSum / $H
    Write-Host ("col x={0,4} unique={1,3} meanLum={2,6:F1} darkRows={3,4} edgeAlt={4,3}" -f $x, $uniq.Count, $meanL, $darkCnt, $alt)
}

# ---------- 4. RB-OOB 复核 ----------
Write-Host "`n=== 4. RB-OOB 清单复核（client=1440x900）==="
$clientW = 1440.0; $clientH = 900.0
$oobLines = Select-String -Path $log -Pattern '^RB-OOB type=' | ForEach-Object { $_.Line }
Write-Host ("OOB 条数: {0}" -f $oobLines.Count)
foreach ($line in $oobLines)
{
    $at = [regex]::Match($line, 'at=([-\d.]+),([-\d.]+)')
    $sz = [regex]::Match($line, 'size=([-\d.]+),([-\d.]+)')
    $rt = [regex]::Match($line, 'right=([-\d.]+)')
    $bt = [regex]::Match($line, 'bottom=([-\d.]+)')
    $ax = [double]$at.Groups[1].Value; $ay = [double]$at.Groups[2].Value
    $sw = [double]$sz.Groups[1].Value; $sh = [double]$sz.Groups[2].Value
    $right = [double]$rt.Groups[1].Value; $bottom = [double]$bt.Groups[1].Value
    $overR = $right - $clientW; $overB = $bottom - $clientH
    $realOob = ($overR -gt 0.5) -or ($overB -gt 0.5)
    $typeName = [regex]::Match($line,'type=(\S+)').Groups[1].Value
    Write-Host ("  {0} at=({1},{2}) size=({3},{4}) right={5} bottom={6} overRight={7:F1} overBottom={8:F1} realOOB={9}" -f `
        $typeName, $ax, $ay, $sw, $sh, $right, $bottom, $overR, $overB, $realOob)
}

# ---------- 5. 参考裁剪剖面对比 ----------
Write-Host "`n=== 5. stash 参考裁剪 vs 自渲染对应区域剖面 ==="
$refDir = Join-Path $art 'ref'

function Crop-Stats($x0, $y0, $cw, $ch)
{
    $dark = 0; $lum = 0.0; $n = $cw * $ch
    for ($y = $y0; $y -lt ($y0 + $ch); $y++)
    {
        for ($x = $x0; $x -lt ($x0 + $cw); $x++)
        {
            $p = Get-Pixel $x $y
            $l = Lum $p.R $p.G $p.B
            $lum += $l
            if ($l -lt 60) { $dark++ }
        }
    }
    return @{ dark = $dark; meanLum = ($lum / $n); darkFrac = ($dark / $n) }
}

$refs = @('orig-right-strip.png', 'orig-bottom-strip.png', 'orig-corner.png')
foreach ($rf in $refs)
{
    $rp = Join-Path $refDir $rf
    if (Test-Path $rp)
    {
        $ri = [System.Drawing.Bitmap]::FromFile($rp)
        $rd = $ri.LockBits((New-Object System.Drawing.Rectangle(0,0,$ri.Width,$ri.Height)), [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $rb = New-Object byte[] ($rd.Stride * $ri.Height)
        [System.Runtime.InteropServices.Marshal]::Copy($rd.Scan0, $rb, 0, $rb.Length)
        $ri.UnlockBits($rd)
        $refDark = 0; $refLum = 0.0; $refN = $ri.Width * $ri.Height
        for ($yy=0;$yy -lt $ri.Height;$yy++){ for($xx=0;$xx -lt $ri.Width;$xx++){ $i=$yy*$rd.Stride+$xx*4; $l=Lum $rb[$i+2] $rb[$i+1] $rb[$i]; $refLum+=$l; if($l -lt 60){$refDark++} } }
        Write-Host ("ref {0}: {1}x{2} meanLum={3:F1} darkFrac={4:P1}" -f $rf,$ri.Width,$ri.Height,($refLum/$refN),($refDark/$refN))
        $ri.Dispose()
    }
}

$rRight  = Crop-Stats ($W-60) 0 60 $H
$rBottom = Crop-Stats 0 ($H-32) $W 32
$rCorner = Crop-Stats ($W-210) ($H-68) 210 68
Write-Host ("self right 60px: meanLum={0:F1} darkFrac={1:P1}" -f $rRight.meanLum,$rRight.darkFrac)
Write-Host ("self bottom 32px: meanLum={0:F1} darkFrac={1:P1}" -f $rBottom.meanLum,$rBottom.darkFrac)
Write-Host ("self corner 210x68: meanLum={0:F1} darkFrac={1:P1}" -f $rCorner.meanLum,$rCorner.darkFrac)

$img.Dispose()
