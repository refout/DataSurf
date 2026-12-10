# P1-2 lock statusIcon recheck: crop status band / lock zoom and dump pixel measurements.
# Read-only analysis: does not change product code. Run from the worktree root.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$art = Split-Path -Parent $MyInvocation.MyCommand.Path
$darkSrc = Join-Path $art 'smoke2\final-shell.png'
$lightSrc = Join-Path $art 'renderband-window.png'

function Load-Bitmap([string]$path) {
    return [System.Drawing.Bitmap]::FromFile($path)
}

function Lock-Bytes([System.Drawing.Bitmap]$img) {
    $rect = New-Object System.Drawing.Rectangle(0, 0, $img.Width, $img.Height)
    $d = $img.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $bytes = New-Object byte[] ($d.Stride * $img.Height)
    [Runtime.InteropServices.Marshal]::Copy($d.Scan0, $bytes, 0, $bytes.Length)
    $img.UnlockBits($d)
    return [pscustomobject]@{ Data = $d; Bytes = $bytes }
}

function Lum([byte[]]$bytes, [int]$stride, [int]$x, [int]$y) {
    $i = $y * $stride + $x * 4
    $r = $bytes[$i + 2]; $g = $bytes[$i + 1]; $b = $bytes[$i]
    return 0.299 * $r + 0.587 * $g + 0.114 * $b
}

function Sample([byte[]]$bytes, [int]$stride, [int]$x, [int]$y) {
    $i = $y * $stride + $x * 4
    return '#{0:X2}{1:X2}{2:X2}' -f $bytes[$i + 2], $bytes[$i + 1], $bytes[$i]
}

function Crop-Zoom([System.Drawing.Bitmap]$src, [int]$x, [int]$y, [int]$w, [int]$h, [int]$scale, [string]$outPath) {
    $dst = [System.Drawing.Bitmap]::new($w * $scale, $h * $scale)
    $g = [System.Drawing.Graphics]::FromImage($dst)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    $srcRect = [System.Drawing.Rectangle]::new($x, $y, $w, $h)
    $dstRect = [System.Drawing.Rectangle]::new(0, 0, $w * $scale, $h * $scale)
    $g.DrawImage($src, $dstRect, $srcRect, [System.Drawing.GraphicsUnit]::Pixel)
    $g.Dispose()
    $dst.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $dst.Dispose()
}

function Analyze([string]$label, [string]$src, [bool]$darkTheme, [string]$bandOut, [string]$zoomOut) {
    $img = Load-Bitmap $src
    $lock = Lock-Bytes $img
    $bytes = $lock.Bytes
    $stride = $lock.Data.Stride
    $W = $img.Width; $H = $img.Height

    # Status bar band: row 875 is the 1px top border, rows 876..899 are the 24px content.
    $borderRow = 875
    $contentTop = 876
    $contentBottom = 899
    $borderColor = Sample $bytes $stride 100 $borderRow
    $contentColor = Sample $bytes $stride 100 $contentTop

    # Lock glyph ink in the right 50px column strip, content rows only.
    $inkMinX = 999; $inkMaxX = 0; $inkMinY = 999; $inkMaxY = -1; $inkCount = 0
    $threshold = if ($darkTheme) { 150.0 } else { 130.0 }
    for ($y = $contentTop; $y -le $contentBottom; $y++) {
        for ($x = 950; $x -lt 1000; $x++) {
            $l = Lum $bytes $stride $x $y
            $isInk = if ($darkTheme) { $l -gt $threshold } else { $l -lt $threshold }
            if ($isInk) {
                $inkCount++
                if ($x -lt $inkMinX) { $inkMinX = $x }
                if ($x -gt $inkMaxX) { $inkMaxX = $x }
                if ($y -lt $inkMinY) { $inkMinY = $y }
                if ($y -gt $inkMaxY) { $inkMaxY = $y }
            }
        }
    }

    # Crop band (border + content, full width) and lock zoom (right strip, 4x nearest).
    Crop-Zoom $img 0 874 $W 26 1 $bandOut
    Crop-Zoom $img 936 872 64 28 4 $zoomOut

    Write-Host "== $label =="
    Write-Host ("bitmap={0}x{1}", $W, $H)
    Write-Host ("border row y={0} color={1}", $borderRow, $borderColor)
    Write-Host ("content rows y={0}..{1} color={2}", $contentTop, $contentBottom, $contentColor)
    Write-Host ("glyph ink bbox x={0}..{1} y={2}..{3} count={4}", $inkMinX, $inkMaxX, $inkMinY, $inkMaxY, $inkCount)
    Write-Host ("band crop: {0}", $bandOut)
    Write-Host ("zoom crop: {0}", $zoomOut)

    $img.Dispose()
}

Analyze 'dark' $darkSrc $true (Join-Path $art 'status-band-dark.png') (Join-Path $art 'lock-zoom-dark.png')
Analyze 'light' $lightSrc $false (Join-Path $art 'status-band-light.png') (Join-Path $art 'lock-zoom-light.png')
