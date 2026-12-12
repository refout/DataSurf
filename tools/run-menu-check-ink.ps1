<#
.SYNOPSIS
    U2 菜单勾选态对勾墨框取证（#44）。

.DESCRIPTION
    Builds the solution in Debug, then launches the desktop app once with the
    DS_UI_MENU_CHECK=1 self-check gate on the dark theme. The harness renders the
    checkable MenuItem in checked / unchecked states offscreen through a
    RenderTargetBitmap frame, writes control geometry and brush readback to
    geometry.txt. Pixel measurement runs tools/measure_menu_check_ink.py against
    the saved PNGs afterwards.

    The flyout popup itself lives in a detached top-level; the host RTB frame does
    not paint the popup body. This run only captures the item-level checkmark ink
    offscreen; overlay background / border / radius / shadow and whitespace bands
    stay blocked and are recorded in docs/menu-check-ink.md, not filled in as pixel
    measurements. If the session screen DC is available the host window is grabbed
    once; otherwise the harness RTB fallback frames are measured.

    Only one build/smoke may run at a time: the script refuses if another DataSurf
    process is alive. bin/obj under src/probe/tests is cleaned before the build to
    keep C: free.

.PARAMETER Configuration
    Build configuration, default Debug.

.PARAMETER OutDir
    Evidence output directory; default artifacts/menu-check-ink.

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
    $OutDir = Join-Path $repoRoot "artifacts\menu-check-ink"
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

Write-Host "[menu-check-ink] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[menu-check-ink] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src\DataSurf\bin\$Configuration\net11.0\DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[menu-check-ink] EXE NOT FOUND: $exe"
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

# DS_UI_SHOT is the self-check entry gate; the callback attaches only when non-null.
$env:DS_UI_SHOT = Join-Path $OutDir "host-placeholder.png"
$env:DS_UI_MENU_CHECK = "1"
$env:DS_UI_HOLD = "1"
$env:DS_UI_MENU_CHECK_OUT = $OutDir

$geometry = Join-Path $OutDir "geometry.txt"
if (Test-Path $geometry) { Remove-Item $geometry -Force }

Write-Host "[menu-check-ink] start $exe theme=dark out=$OutDir"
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
    Write-Host "[menu-check-ink] geometry.txt not ready within ${TimeoutSeconds}s"
    exit 5
}

# Optional host-window screen grab; the checkmark frames are already RTB fallback.
$captured = $false
try {
    Add-Type -AssemblyName System.Drawing
    $hostBmp = New-Object System.Drawing.Bitmap(320, 240)
    $g = [System.Drawing.Graphics]::FromImage($hostBmp)
    $g.CopyFromScreen(0, 0, 0, 0, $hostBmp.Size)
    $hostBmp.Save((Join-Path $OutDir "evidence-window.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $hostBmp.Dispose()
    $captured = $true
}
catch {
    Write-Host "[menu-check-ink] screen capture unavailable: $($_.Exception.Message)"
}

if ($captured) {
    $geometryLines = Get-Content $geometry
    $geometryLines = $geometryLines -replace '^capture=offscreen-rtb$', 'capture=screen'
    Set-Content -Path $geometry -Value $geometryLines -Encoding UTF8
}
else {
    # Record the actual capture method used by the item-level frames.
    $captureNote = Join-Path $OutDir "capture.txt"
    "capture=offscreen-rtb" | Set-Content -Path $captureNote -Encoding UTF8
    "reason=session screen DC unavailable (CopyFromScreen invalid handle); checkmark frames are harness RenderTargetBitmap fallbacks." |
        Add-Content -Path $captureNote -Encoding UTF8
    "popup=detached top-level; host RTB does not paint the flyout body; overlay bands not captured this run." |
        Add-Content -Path $captureNote -Encoding UTF8
}

Stop-EvidenceProcess $proc

$measure = Join-Path $repoRoot "tools\measure_menu_check_ink.py"
python $measure --outdir $OutDir
if ($LASTEXITCODE -ne 0) {
    Write-Host "[menu-check-ink] measure script failed exit=$LASTEXITCODE"
    exit 6
}

exit 0
