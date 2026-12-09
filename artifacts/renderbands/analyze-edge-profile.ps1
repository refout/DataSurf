# 补充：右缘 60 列 / 底部 40 行逐列逐行深色占比与代表色；边角采样像素。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$art = Split-Path -Parent $MyInvocation.MyCommand.Path
$shot = Join-Path $art 'main-window.png'
$img = [System.Drawing.Bitmap]::FromFile($shot)
$W = $img.Width; $H = $img.Height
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
function Lum($r,$g,$b){ 0.299*$r + 0.587*$g + 0.114*$b }

# 右缘 60 列逐列深色占比
Write-Host '=== 右缘 60 列深色占比（x=1380..1439）==='
for ($x = 1380; $x -lt $W; $x++)
{
    $dark = 0
    for ($y = 0; $y -lt $H; $y++) { $p = Get-Pixel $x $y; if ((Lum $p.R $p.G $p.B) -lt 60) { $dark++ } }
    $frac = $dark / $H
    if ($frac -gt 0.01) { Write-Host ("x={0,4} darkFrac={1:P1}" -f $x, $frac) }
}

# 底部 40 行逐行深色占比
Write-Host "`n=== 底部 40 行深色占比（y=860..899）==="
for ($y = 860; $y -lt $H; $y++)
{
    $dark = 0
    for ($x = 0; $x -lt $W; $x++) { $p = Get-Pixel $x $y; if ((Lum $p.R $p.G $p.B) -lt 60) { $dark++ } }
    $frac = $dark / $W
    if ($frac -gt 0.01) { Write-Host ("y={0,4} darkFrac={1:P1}" -f $y, $frac) }
}

# 边角采样
Write-Host "`n=== 边角采样像素 (R,G,A) ==="
$x0 = 0; $y0 = 0; $x1 = $W - 1; $y1 = $H - 1; $xc = [int]($W/2); $yc = [int]($H/2)
$pts = @(@($x0,$y0),@($x1,$y0),@($x0,$y1),@($x1,$y1),@($xc,$yc))
foreach ($pt in $pts) { $p = Get-Pixel $pt[0] $pt[1]; Write-Host ("({0},{1}) = #{2:X2}{3:X2}{4:X2} A={5}" -f $pt[0],$pt[1],$p.R,$p.G,$p.B,$p.A) }

$img.Dispose()
