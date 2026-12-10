<#
.SYNOPSIS
    Real-window capture for the light-theme visual evidence batch.

.DESCRIPTION
    Builds the solution in Debug, then launches the desktop app once with the
    DS_UI_LIGHT_BATCH=1 self-check gate on the light theme: button normal /
    hover / pressed / disabled, overlay body / border / radius / shadow, and
    tree focused-selected / unfocused-selected / hover samples. The run waits
    for the geometry file written by the evidence self-check, then captures
    the evidence window straight from the OS screen (CopyFromScreen). Pixel
    measurement runs tools/measure_light_batch.py against the screenshot
    afterwards.

    Offscreen RenderTargetBitmap does not paint the button body, so the
    capture prefers a real native window; this script keeps the harness RTB
    fallback frame only when the session screen DC is unavailable.

    Only one build/smoke may run at a time: the script refuses if another
    DataSurf process is alive. bin/obj under src/probe/tests is cleaned before
    the build to keep C: free.

.PARAMETER Configuration
    Build configuration, default Debug.

.PARAMETER OutDir
    Evidence output directory; default artifacts/light-theme-batch.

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
    $OutDir = Join-Path $repoRoot "artifacts\light-theme-batch"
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

Write-Host "[light-batch] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[light-batch] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\$Configuration\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[light-batch] EXE NOT FOUND: $exe"
    exit 4
}

function Stop-EvidenceProcess {
    param($process)
    if ($process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $process.WaitForExit(3000) | Out-Null
    }
}

$stdoutLog = Join-Path $OutDir "desktop-light-stdout.log"
$stderrLog = Join-Path $OutDir "desktop-light-stderr.log"
foreach ($log in @($stdoutLog, $stderrLog)) {
    if (Test-Path $log) { Remove-Item $log -Force }
}

# DS_UI_SHOT is the self-check entry gate: the callback attaches only when it is non-null.
$env:DS_UI_SHOT = Join-Path $OutDir "host-placeholder.png"
$env:DS_UI_LIGHT_BATCH = "1"
$env:DS_UI_HOLD = "1"
$env:DS_UI_LIGHT_BATCH_OUT = $OutDir

$geometry = Join-Path $OutDir "geometry.txt"
if (Test-Path $geometry) { Remove-Item $geometry -Force }

Write-Host "[light-batch] start $exe theme=light out=$OutDir"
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
    Write-Host "[light-batch] geometry.txt not ready within ${TimeoutSeconds}s"
    exit 5
}

$rect = @{}
foreach ($line in Get-Content $geometry) {
    $kv = $line -split "=", 2
    if ($kv.Length -eq 2) { $rect[$kv[0].Trim()] = $kv[1].Trim() }
}

$x = [int][math]::Round([double]$rect["host.x"])
$y = [int][math]::Round([double]$rect["host.y"])
$w = [int][math]::Round([double]$rect["host.width"])
$h = [int][math]::Round([double]$rect["host.height"])

$shot = Join-Path $OutDir "evidence-window.png"
$captured = $false
for ($attempt = 1; $attempt -le 3 -and -not $captured; $attempt++) {
    try {
        # Let the compositor finish the first real frame before grabbing pixels.
        Start-Sleep -Milliseconds 600

        Add-Type -AssemblyName System.Drawing
        $bmp = New-Object System.Drawing.Bitmap($w, $h)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size)
        $bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose()
        $bmp.Dispose()
        $captured = $true
        Write-Host "[light-batch] captured $shot ${w}x${h} at ${x},${y} (attempt $attempt)"
    }
    catch {
        Write-Host "[light-batch] capture attempt $attempt failed: $($_.Exception.Message)"
        if ($attempt -lt 3) { Start-Sleep -Seconds 2 }
    }
}

if ($captured) {
    # OS screen frame: switch geometry marker from offscreen RTB to screen capture.
    $geometryLines = Get-Content $geometry
    $geometryLines = $geometryLines -replace '^capture=offscreen-rtb$', 'capture=screen'
    Set-Content -Path $geometry -Value $geometryLines -Encoding UTF8
}
elseif (Test-Path $shot) {
    # Harness already rendered an offscreen RTB fallback frame; measure that instead.
    Write-Host "[light-batch] OS screen capture unavailable; using harness RTB fallback frame"
}
else {
    Stop-EvidenceProcess $proc
    Write-Host "[light-batch] capture failed after 3 attempts and no RTB fallback frame"
    exit 7
}

Stop-EvidenceProcess $proc

$measure = Join-Path $repoRoot "tools\measure_light_batch.py"
python $measure --outdir $OutDir
if ($LASTEXITCODE -ne 0) {
    Write-Host "[light-batch] measure script failed exit=$LASTEXITCODE"
    exit 6
}

exit 0
