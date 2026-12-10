<#
.SYNOPSIS
    Real-window capture for button / icon-button / overlay-shadow pixel-band evidence.

.DESCRIPTION
    Builds the solution in Debug, launches the desktop app with DS_UI_BUTTON_BAND=1 and
    DS_UI_HOLD=1, waits for geometry.txt written by the evidence self-check, then captures
    the evidence window straight from the OS screen (CopyFromScreen). Pixel measurement
    runs tools/measure_evidence_bands.py against that screenshot afterwards.

    Offscreen RenderTargetBitmap does not paint the button body and clips the outer shadow
    to control bounds, so the capture must happen on a real native window; this script does
    not use RenderTargetBitmap.

    Only one build/smoke may run at a time: the script refuses if another DataSurf process
    is alive. bin/obj under src/probe/tests is cleaned before the build to keep C: free.

.PARAMETER Configuration
    Build configuration, default Debug.

.PARAMETER OutDir
    Evidence output directory; default artifacts/evidence-buttons.

.PARAMETER TimeoutSeconds
    Seconds to wait for geometry.txt before giving up, default 60.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Debug",
    [string]$OutDir = "",
    [int]$TimeoutSeconds = 60
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "DataSurf.slnx"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "artifacts\evidence-buttons"
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# Refuse to run concurrently with another live DataSurf process.
$busy = Get-Process -Name DataSurf -ErrorAction SilentlyContinue
if ($busy) {
    throw "Another DataSurf process is already running (pid $($busy.Id -join ',')). Stop it before capturing."
}

# Clean bin/obj before the build (disk space gate).
foreach ($root in @("src", "probe", "tests")) {
    $rootPath = Join-Path $repoRoot $root
    if (Test-Path $rootPath) {
        Get-ChildItem $rootPath -Recurse -Directory -Include bin,obj -ErrorAction SilentlyContinue |
            Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "[evidence-bands] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[evidence-bands] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\$Configuration\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[evidence-bands] EXE NOT FOUND: $exe"
    exit 4
}

$stdoutLog = Join-Path $OutDir "desktop-stdout.log"
$stderrLog = Join-Path $OutDir "desktop-stderr.log"
foreach ($log in @($stdoutLog, $stderrLog)) {
    if (Test-Path $log) { Remove-Item $log -Force }
}

# DS_UI_SHOT is the self-check entry gate: the callback attaches only when it is non-null.
$env:DS_UI_SHOT = Join-Path $OutDir "host-placeholder.png"
$env:DS_UI_BUTTON_BAND = "1"
$env:DS_UI_HOLD = "1"
$env:DS_UI_BUTTON_BAND_OUT = $OutDir

$geometry = Join-Path $OutDir "geometry.txt"
if (Test-Path $geometry) { Remove-Item $geometry -Force }

Write-Host "[evidence-bands] start $exe out=$OutDir"
$proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
    -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru

$ready = $false
for ($i = 0; $i -lt $TimeoutSeconds; $i++) {
    Start-Sleep -Seconds 1
    if (Test-Path $geometry) { $ready = $true; break }
    if ($proc.HasExited) { break }
}

function Stop-EvidenceProcess {
    param($process)
    if ($process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $process.WaitForExit(3000) | Out-Null
    }
}

if (-not $ready) {
    Stop-EvidenceProcess $proc
    Write-Host "[evidence-bands] geometry.txt not ready within ${TimeoutSeconds}s"
    exit 5
}

try {
    # Let the compositor finish the first real frame before grabbing pixels.
    Start-Sleep -Milliseconds 600

    $rect = @{}
    foreach ($line in Get-Content $geometry) {
        $kv = $line -split "=", 2
        if ($kv.Length -eq 2) { $rect[$kv[0].Trim()] = $kv[1].Trim() }
    }

    $x = [int][math]::Round([double]$rect["host.x"])
    $y = [int][math]::Round([double]$rect["host.y"])
    $w = [int][math]::Round([double]$rect["host.width"])
    $h = [int][math]::Round([double]$rect["host.height"])

    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size)
    $shot = Join-Path $OutDir "evidence-window.png"
    $bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
    Write-Host "[evidence-bands] captured $shot ${w}x${h} at ${x},${y}"
}
catch {
    Stop-EvidenceProcess $proc
    Write-Host "[evidence-bands] capture failed: $($_.Exception.Message)"
    exit 7
}

Stop-EvidenceProcess $proc

$measure = Join-Path $repoRoot "tools\measure_evidence_bands.py"
python $measure --outdir $OutDir
if ($LASTEXITCODE -ne 0) {
    Write-Host "[evidence-bands] measure script failed exit=$LASTEXITCODE"
    exit 6
}

exit 0
