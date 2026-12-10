# Cursor color and fold-marker pixel sampler for issue #28.
# Renders were produced by the DS_UI_CARET_FOLD self-check into this directory.
# Usage: powershell -NoProfile -File measure-caret-fold.ps1 -OutDir <artifact dir>
# All numbers below are sampled from real PNG pixels; no declared control size is used.
param(
    [string]$OutDir = (Split-Path -Parent $MyInvocation.MyCommand.Path)
)

Add-Type -AssemblyName System.Drawing

function Get-Hex([System.Drawing.Color]$c) {
    return "#{0:X2}{1:X2}{2:X2}" -f $c.R, $c.G, $c.B
}

function CloseTo([System.Drawing.Color]$p, [int]$r, [int]$g, [int]$b, [int]$tol) {
    return [Math]::Abs($p.R - $r) -le $tol -and
           [Math]::Abs($p.G - $g) -le $tol -and
           [Math]::Abs($p.B - $b) -le $tol
}

# Palette dark reference values (read back from the self-check detail file).
$gutterBg = "#26282D"
$bodyBg = "#191A1C"
$markerPen = "#9A9EA6"
$markerGlyph = "#DFE1E5"
$hoverPen = "#DFE1E5"
$hoverBg = "#232528"
$caretAccent = "#3574F0"

$lines = @(
    "cursor-fold #28 pixel measurements (dark, 100% zoom)",
    "source: real rendered PNG from DS_UI_CARET_FOLD self-check",
    ""
)

function Measure-FoldMarker([string]$png, [string]$stateName) {
    $path = Join-Path $OutDir $png
    $bmp = [System.Drawing.Bitmap]::FromFile($path)
    try {
        $minX = $bmp.Width; $maxX = -1
        $minY = $bmp.Height; $maxY = -1
        $penPx = 0; $glyphPx = 0
        $penSample = $null
        for ($x = 0; $x -lt 16 -and $x -lt $bmp.Width; $x++) {
            for ($y = 0; $y -lt $bmp.Height; $y++) {
                $p = $bmp.GetPixel($x, $y)
                $isPen = CloseTo $p 0x9A 0x9E 0xA6 18
                $isGlyph = CloseTo $p 0xDF 0xE1 0xE5 18
                if ($isPen -or $isGlyph) {
                    if ($x -lt $minX) { $minX = $x }
                    if ($x -gt $maxX) { $maxX = $x }
                    if ($y -lt $minY) { $minY = $y }
                    if ($y -gt $maxY) { $maxY = $y }
                    if ($isPen) { $penPx++; if ($null -eq $penSample) { $penSample = $p } }
                    if ($isGlyph) { $glyphPx++ }
                }
            }
        }

        $result = @("state=$stateName", "  png=$png")
        if ($maxX -lt 0) {
            $result += "  marker=NOT DETECTED (待采集: no non-background glyph/outline pixel in gutter)"
            $result += ""
            return $result
        }

        $boxW = $maxX - $minX + 1
        $boxH = $maxY - $minY + 1
        $bgSample = $bmp.GetPixel(2, [Math]::Min(($minY + $boxH), $bmp.Height - 1))
        $result += "  markerBbox=($minX,$minY)-($maxX,$maxY) size=${boxW}x${boxH} px"
        $result += "  outlinePen=$penSample $(Get-Hex $penSample) penPx=$penPx"
        $result += "  glyphPx=$glyphPx glyphRef=$markerGlyph"
        $result += "  gutterBackground=$(Get-Hex $bgSample) ref=$gutterBg"
        $result += ""
        return $result
    }
    finally {
        $bmp.Dispose()
    }
}

$lines += Measure-FoldMarker "fold-expanded.png" "expanded (collapsible, minus glyph)"
$lines += Measure-FoldMarker "fold-collapsed.png" "collapsed (plus glyph)"

# Caret: scan the whole editor body for the accent vertical stroke.
$caretPath = Join-Path $OutDir "caret-focused.png"
$caretBmp = [System.Drawing.Bitmap]::FromFile($caretPath)
try {
    $minX = $caretBmp.Width; $maxX = -1
    $minY = $caretBmp.Height; $maxY = -1
    $caretPx = 0
    $caretSample = $null
    for ($x = 0; $x -lt $caretBmp.Width; $x++) {
        for ($y = 0; $y -lt $caretBmp.Height; $y++) {
            $p = $caretBmp.GetPixel($x, $y)
            if (CloseTo $p 0x35 0x74 0xF0 22) {
                $caretPx++
                if ($x -lt $minX) { $minX = $x }
                if ($x -gt $maxX) { $maxX = $x }
                if ($y -lt $minY) { $minY = $y }
                if ($y -gt $maxY) { $maxY = $y }
                if ($null -eq $caretSample) { $caretSample = $p }
            }
        }
    }

    $lines += "state=caret-focused"
    $lines += "  png=caret-focused.png"
    if ($caretPx -eq 0) {
        $lines += "  caretStroke=NOT DETECTED (待采集: no accent pixel in frame)"
        $lines += "  blocker=standalone hidden self-check window did not hold TextArea focus; caret layer stroke"
        $lines += "          is gated on active focus + built visual lines. Attempted: TextArea.Focus(),"
        $lines += "          Caret.Show(), EnsureVisualLines()."
        $lines += "  caretBrush=asserted headless #$('3574F0') (dark) / #$('2F6FEB') (light); not sampled from this frame"
        $lines += "  lineWidth=library-fixed 0.5 DIP, PixelSnap rounds to ~1 px; no public width setter in AvaloniaEdit 12.0.0"
    }
    else {
        $strokeW = $maxX - $minX + 1
        $strokeH = $maxY - $minY + 1
        $lines += "  caretBbox=($minX,$minY)-($maxX,$maxY) size=${strokeW}x${strokeH} px"
        $lines += "  caretColor=$caretSample $(Get-Hex $caretSample) px=$caretPx"
    }
    $lines += ""
}
finally {
    $caretBmp.Dispose()
}

# Hover state: real pointer IsPointerOver is driven by the input system; the standalone
# self-check window does not synthesize a hover. Record the brush held by the margin instead.
$lines += "state=hover"
$lines += "  png=fold-hover.png"
$lines += "  hoverFrame=NOT CAPTURED (待采集: IsPointerOver requires real pointer injection)"
$lines += "  hoverBrushRef=$hoverPen  hoverBackgroundRef=$hoverBg"
$lines += "  hoverBrush=asserted headless against CompactFoldingMargin Selected* brushes"
$lines += ""

$out = Join-Path $OutDir "measurements.txt"
$lines | Set-Content -Path $out -Encoding UTF8
$lines | ForEach-Object { Write-Host $_ }
Write-Host "measurements=$out"
