<#
.SYNOPSIS
    Real-window capture for the button min-width 72 fix and leftover color bands.

.DESCRIPTION
    Builds the solution in Debug, then launches the desktop app twice with the
    DS_UI_MINWIDTH=1 self-check gate:
      1. dark  theme: text button normal / pressed / disabled samples;
      2. light theme: SwitcherOverlay shadow sample.
    Each run waits for its geometry file written by the evidence self-check,
    then captures the evidence window straight from the OS screen
    (CopyFromScreen). Pixel measurement runs tools/measure_button_minwidth.py
    against the two screenshots afterwards.

    Offscreen RenderTargetBitmap does not paint the button body, so the capture
    must happen on a real native window; this script does not use
    RenderTargetBitmap.

    Only one build/smoke may run at a time: the script refuses if another
    DataSurf process is alive. bin/obj under src/probe/tests is cleaned before
    the build to keep C: free.

.PARAMETER Configuration
    Build configuration, default Debug.

.PARAMETER OutDir
    Evidence output directory; default artifacts/button-28-minwidth.

.PARAMETER TimeoutSeconds
    Seconds to wait for the geometry file before giving up, default 60.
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
    $OutDir = Join-Path $repoRoot "artifacts\button-28-minwidth"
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

Write-Host "[button-minwidth] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[button-minwidth] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\$Configuration\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[button-minwidth] EXE NOT FOUND: $exe"
    exit 4
}

function Stop-EvidenceProcess {
    param($process)
    if ($process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $process.WaitForExit(3000) | Out-Null
    }
}

function Capture-EvidenceRun {
    param(
        [string]$Theme,
        [string]$GeometryName,
        [string]$ShotName
    )

    $stdoutLog = Join-Path $OutDir "desktop-$Theme-stdout.log"
    $stderrLog = Join-Path $OutDir "desktop-$Theme-stderr.log"
    foreach ($log in @($stdoutLog, $stderrLog)) {
        if (Test-Path $log) { Remove-Item $log -Force }
    }

    # DS_UI_SHOT is the self-check entry gate: the callback attaches only when it is non-null.
    $env:DS_UI_SHOT = Join-Path $OutDir "host-placeholder.png"
    $env:DS_UI_MINWIDTH = "1"
    $env:DS_UI_HOLD = "1"
    $env:DS_UI_MINWIDTH_THEME = $Theme
    $env:DS_UI_MINWIDTH_OUT = $OutDir

    $geometry = Join-Path $OutDir $GeometryName
    if (Test-Path $geometry) { Remove-Item $geometry -Force }

    Write-Host "[button-minwidth] start $exe theme=$Theme out=$OutDir"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru

    $ready = $false
    for ($i = 0; $i -lt $TimeoutSeconds; $i++) {
        Start-Sleep -Seconds 1
        if (Test-Path $geometry) { $ready = $true; break }
        if ($proc.HasExited) { break }
    }

    if (-not $ready) {
        Stop-EvidenceProcess $proc
        Write-Host "[button-minwidth] $GeometryName not ready within ${TimeoutSeconds}s"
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
        $shot = Join-Path $OutDir $ShotName
        $bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose()
        $bmp.Dispose()
        Write-Host "[button-minwidth] captured $shot ${w}x${h} at ${x},${y}"
    }
    catch {
        Stop-EvidenceProcess $proc
        Write-Host "[button-minwidth] capture failed: $($_.Exception.Message)"
        exit 7
    }

    Stop-EvidenceProcess $proc
}

Capture-EvidenceRun -Theme "dark" -GeometryName "geometry.txt" -ShotName "evidence-window.png"
Capture-EvidenceRun -Theme "light" -GeometryName "geometry-light.txt" -ShotName "evidence-window-light.png"

$measure = Join-Path $repoRoot "tools\measure_button_minwidth.py"
python $measure --outdir $OutDir
if ($LASTEXITCODE -ne 0) {
    Write-Host "[button-minwidth] measure script failed exit=$LASTEXITCODE"
    exit 6
}

exit 0
