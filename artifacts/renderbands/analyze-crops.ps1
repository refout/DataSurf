# 补充量测：列/行深色占比峰值定位；裁剪自渲染右缘/底部/角部区域 PNG，与 stash 参考图同口径对比。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$art = Split-Path -Parent $MyInvocation.MyCommand.Path
$shot = Join-Path $art 'main-window.png'
$cropDir = Join-Path $art 'crops'
New-Item -ItemType Directory -Force -Path $cropDir | Out-Null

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

# 列/行深色占比
$colDark = New-Object double[] $W
$rowDark = New-Object double[] $H
for ($y=0;$y -lt $H;$y++){ for($x=0;$x -lt $W;$x++){ $p=Get-Pixel $x $y; if((Lum $p.R $p.G $p.B) -lt 60){ $colDark[$x]++; $rowDark[$y]++ } } }
for ($x=0;$x -lt $W;$x++){ $colDark[$x]/=$H }
for ($y=0;$y -lt $H;$y++){ $rowDark[$y]/=$W }

$maxCol = ($colDark | Measure-Object -Maximum).Maximum
$maxColX = [Array]::IndexOf($colDark, $maxCol)
$maxRow = ($rowDark | Measure-Object -Maximum).Maximum
$maxRowY = [Array]::IndexOf($rowDark, $maxRow)
Write-Host ("列深色占比峰值: {0:P1} @ x={1}" -f $maxCol, $maxColX)
Write-Host ("行深色占比峰值: {0:P1} @ y={1}" -f $maxRow, $maxRowY)

# 找深色占比 >10% 的列（弱带参考）
$weakCols = @()
for($x=0;$x -lt $W;$x++){ if($colDark[$x] -gt 0.10){ $weakCols += $x } }
if($weakCols.Count -gt 0){ Write-Host ("深色占比>10% 的列: {0}..{1} (共{2})" -f $weakCols[0],$weakCols[-1],$weakCols.Count) } else { Write-Host "无深色占比>10% 的列。" }
$weakRows = @()
for($y=0;$y -lt $H;$y++){ if($rowDark[$y] -gt 0.10){ $weakRows += $y } }
if($weakRows.Count -gt 0){ Write-Host ("深色占比>10% 的行: {0}..{1} (共{2})" -f $weakRows[0],$weakRows[-1],$weakRows.Count) } else { Write-Host "无深色占比>10% 的行。" }

# 裁剪自渲染对应区域
function Save-Crop($x0,$y0,$cw,$ch,$name)
{
    $bmp = New-Object System.Drawing.Bitmap($cw,$ch)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.DrawImage($img, (New-Object System.Drawing.Rectangle(0,0,$cw,$ch)), (New-Object System.Drawing.Rectangle($x0,$y0,$cw,$ch)), [System.Drawing.GraphicsUnit]::Pixel)
    $bmp.Save((Join-Path $cropDir $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}
Save-Crop ($W-60) 0 60 $H 'self-right-strip.png'
Save-Crop 0 ($H-32) $W 32 'self-bottom-strip.png'
Save-Crop ($W-210) ($H-68) 210 68 'self-corner.png'

# 参考图统计
$refDir = Join-Path $art 'ref'
foreach($rf in 'orig-right-strip.png','orig-bottom-strip.png','orig-corner.png'){
    $rp = Join-Path $refDir $rf
    if(Test-Path $rp){
        $ri=[System.Drawing.Bitmap]::FromFile($rp)
        $rd=$ri.LockBits((New-Object System.Drawing.Rectangle(0,0,$ri.Width,$ri.Height)),[System.Drawing.Imaging.ImageLockMode]::ReadOnly,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $rb=New-Object byte[] ($rd.Stride*$ri.Height)
        [System.Runtime.InteropServices.Marshal]::Copy($rd.Scan0,$rb,0,$rb.Length)
        $ri.UnlockBits($rd)
        $d=0;$l=0.0;$n=$ri.Width*$ri.Height
        for($yy=0;$yy -lt $ri.Height;$yy++){ for($xx=0;$xx -lt $ri.Width;$xx++){ $i=$yy*$rd.Stride+$xx*4; $v=Lum $rb[$i+2] $rb[$i+1] $rb[$i]; $l+=$v; if($v -lt 60){$d++} } }
        Write-Host ("REF {0}: {1}x{2} meanLum={3:F1} darkFrac={4:P1}" -f $rf,$ri.Width,$ri.Height,($l/$n),($d/$n))
        $ri.Dispose()
    }
}
$img.Dispose()
