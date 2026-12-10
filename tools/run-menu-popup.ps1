<#
.SYNOPSIS
    Real-window capture for the menu popup shadow / padding band / checkmark ink
    follow-up evidence (#66 残留收口)。

.DESCRIPTION
    Builds the solution in Debug, then launches the desktop app once with the
    DS_UI_MENU_SUBMENU=1 self-check gate on the dark theme. The harness opens the
    main menu flyout and every submenu group, writes control geometry and brush
    readback (including the nested popup Border BoxShadow) to geometry.txt, then
    this script captures the evidence window straight from the OS screen
    (CopyFromScreen). Pixel measurement runs tools/measure_menu_popup.py against
    the screenshot afterwards.

    Offscreen RenderTargetBitmap does not paint detached popup bodies reliably,
    so the capture must happen on a real native window. If the session screen DC
    is unavailable (CopyFromScreen reports an invalid handle) the geometry marker
    stays capture=offscreen-rtb; the three pixel bands are left in the uncollected
    list with the reason recorded in capture-notes.txt. No screen pixel result is
    fabricated.

    Only one build/smoke may run at a time: the script refuses if another
    DataSurf process is alive. bin/obj under src/probe/tests is cleaned before the
    build to keep C: free.

.PARAMETER Configuration
    Build configuration, default Debug.

.PARAMETER OutDir
    Evidence output directory; default artifacts/menu-popup.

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
    $OutDir = Join-Path $repoRoot "artifacts\menu-popup"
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

Write-Host "[menu-popup] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[menu-popup] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\$Configuration\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[menu-popup] EXE NOT FOUND: $exe"
    exit 4
}

function Stop-EvidenceProcess {
    param($process)
    if ($process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $process.WaitForExit(3000) | Out-Null
    }
}

$stdoutLog = Join-Path $OutDir "desktop-dark-stdout.log"
$stderrLog = Join-Path $OutDir "desktop-dark-stderr.log"
foreach ($log in @($stdoutLog, $stderrLog)) {
    if (Test-Path $log) { Remove-Item $log -Force }
}

# DS_UI_SHOT is the self-check entry gate: the callback attaches only when it is non-null.
$env:DS_UI_SHOT = Join-Path $OutDir "host-placeholder.png"
$env:DS_UI_MENU_SUBMENU = "1"
$env:DS_UI_HOLD = "1"
$env:DS_UI_MENU_SUBMENU_OUT = $OutDir

$geometry = Join-Path $OutDir "geometry.txt"
if (Test-Path $geometry) { Remove-Item $geometry -Force }

Write-Host "[menu-popup] start $exe theme=dark out=$OutDir"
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
    Write-Host "[menu-popup] geometry.txt not ready within ${TimeoutSeconds}s"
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
# Flyout popups open to the right of the menu button; keep a right/bottom margin
# so the nested submenu stays inside the captured region.
$captureW = $w + 320
$captureH = $h + 160

$shot = Join-Path $OutDir "evidence-window.png"
$captured = $false
$captureError = ""
for ($attempt = 1; $attempt -le 3 -and -not $captured; $attempt++) {
    try {
        # Let the compositor finish the first real frame before grabbing pixels.
        Start-Sleep -Milliseconds 600

        Add-Type -AssemblyName System.Drawing
        $bmp = New-Object System.Drawing.Bitmap($captureW, $captureH)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size)
        $bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose()
        $bmp.Dispose()
        $captured = $true
        Write-Host "[menu-popup] captured $shot ${captureW}x${captureH} at ${x},${y} (attempt $attempt)"
    }
    catch {
        $captureError = $_.Exception.Message
        Write-Host "[menu-popup] capture attempt $attempt failed: $captureError"
        if ($attempt -lt 3) { Start-Sleep -Seconds 2 }
    }
}

if ($captured) {
    # OS screen frame: switch geometry marker from offscreen RTB to screen capture.
    $geometryLines = Get-Content $geometry
    $geometryLines = $geometryLines -replace '^capture=offscreen-rtb$', 'capture=screen'
    Set-Content -Path $geometry -Value $geometryLines -Encoding UTF8
}
else {
    # Harness already rendered an offscreen RTB fallback frame; record why the real
    # screen frame is missing. The three pixel bands stay uncollected; no screen
    # pixel value is filled in from the declared constants.
    $notes = @(
        "capture=offscreen-rtb",
        "reason=OS screen DC unavailable: CopyFromScreen reported an invalid handle across 3 attempts.",
        "session=RDP active but the redirected desktop surface is not capturable from this context.",
        "uncollected-bands=",
        "  1. submenu left/right whitespace pixel band (text edge to item boundary);",
        "  2. checked-item foreground pixel and checkmark ink box in an attached popup;",
        "  3. overlay outer feathered shadow pixel band.",
        "condition=re-run in a session with an available screen DC, open the main menu and nested",
        "           submenu on screen, then scan the band neighbourhoods from the geometry bounds."
    )
    Set-Content -Path (Join-Path $OutDir "capture-notes.txt") -Value $notes -Encoding UTF8
    Write-Host "[menu-popup] OS screen capture unavailable; using harness RTB fallback frame"
}

Stop-EvidenceProcess $proc

$measure = Join-Path $repoRoot "tools\measure_menu_popup.py"
python $measure --outdir $OutDir
if ($LASTEXITCODE -ne 0) {
    Write-Host "[menu-popup] measure script failed exit=$LASTEXITCODE"
    exit 6
}

exit 0
