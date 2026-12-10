# Tree row three-state screenshot pixel sampler / band-height measure (issue #26).
# Usage: powershell -NoProfile -File measure-tree-states.ps1 -OutDir <artifact dir>
# Samples background column x=240 to avoid glyph pixels; measures the run height
# of the target color around the sampled row.
param(
    [string]$OutDir = (Split-Path -Parent $MyInvocation.MyCommand.Path)
)

Add-Type -AssemblyName System.Drawing

function Get-Hex([System.Drawing.Color]$c) {
    return "#{0:X2}{1:X2}{2:X2}" -f $c.R, $c.G, $c.B
}

$targets = @(
    @{ Name = "focused-selected"; Png = "tree-state-focused-selected.png"; RowY = 12; Expect = "#214283" },
    @{ Name = "unfocused-selected"; Png = "tree-state-unfocused-selected.png"; RowY = 12; Expect = "#26303D" },
    @{ Name = "hover"; Png = "tree-state-hover.png"; RowY = 60; Expect = "#232528" }
)

$sampleX = 240
$lines = @("tree-states #26 pixel measurements (dark, 100% zoom)", "")

foreach ($t in $targets) {
    $path = Join-Path $OutDir $t.Png
    $bmp = [System.Drawing.Bitmap]::FromFile($path)
    $px = $bmp.GetPixel($sampleX, $t.RowY)
    $hex = Get-Hex $px

    $top = $t.RowY
    while ($top -gt 0 -and (Get-Hex $bmp.GetPixel($sampleX, $top - 1)) -eq $hex) { $top-- }
    $bottom = $t.RowY
    while ($bottom -lt $bmp.Height - 1 -and (Get-Hex $bmp.GetPixel($sampleX, $bottom + 1)) -eq $hex) { $bottom++ }
    $bandH = $bottom - $top + 1

    $lines += "state=$($t.Name)"
    $lines += "  png=$($t.Png) sample=($sampleX,$($t.RowY)) rgb=$($px.R),$($px.G),$($px.B) hex=$hex expected=$($t.Expect)"
    $lines += "  bandHeight=${bandH}px"
    $lines += ""
    $bmp.Dispose()
}

$out = Join-Path $OutDir "measurements.txt"
$lines | Set-Content -Path $out -Encoding UTF8
$lines | ForEach-Object { Write-Host $_ }
Write-Host "measurements=$out"
