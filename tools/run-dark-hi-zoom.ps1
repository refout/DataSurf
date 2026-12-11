# P2-5 dark high-zoom evidence capture: settings pages and main shell frames.
# Reuses the product self-check entry points; no UI composition is invented here.
#
# Capture caliber (see artifacts/zoom-dark-hi/capture.txt):
#   - Settings pages: DS_UI_SETTINGS1 chain, RenderTargetBitmap scale-up at
#     DS_UI_SETTINGS1_SCALE=1.5/2.0; controls lay out at 100% logic size.
#   - Main shell: DS_UI_SMOKE2 sqlite chain; persisted ui.json carries the
#     target zoomPercent, theme dark and windowMaterial (solid|system); the real
#     ui.json / connections.json are backed up before the loop and restored in
#     the finally block.
#
# Capture source: offscreen RenderTargetBitmap (CopyFromScreen is unavailable
# on this machine), capture=offscreen-rtb.
#
# Usage:
#   pwsh -NoProfile -File tools\run-dark-hi-zoom.ps1

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $repoRoot 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$outDir = Join-Path $repoRoot 'artifacts\zoom-dark-hi'
$appData = Join-Path $env:APPDATA 'DataSurf'
$uiJson = Join-Path $appData 'ui.json'
$connJson = Join-Path $appData 'connections.json'
$backupUi = Join-Path $env:TEMP ('p25-ui-backup-' + [Guid]::NewGuid().ToString('N') + '.json')
$backupConn = Join-Path $env:TEMP ('p25-conn-backup-' + [Guid]::NewGuid().ToString('N') + '.json')

if (-not (Test-Path $exe)) { throw "DataSurf.exe not found: $exe" }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$uiBefore = $null
if (Test-Path $uiJson) {
    Copy-Item $uiJson $backupUi -Force
    $uiBefore = [System.IO.File]::ReadAllBytes($uiJson)
}
$connExists = Test-Path $connJson
if ($connExists) { Copy-Item $connJson $backupConn -Force }

function Clear-CaptureEnv
{
    foreach ($name in @(
        'DS_UI_SHOT','DS_UI_SMOKE2','DS_UI_SMOKE2_OUT','DS_PROVIDER','DS_CONN',
        'DS_UI_SKIP_RECOVERY','DS_LANGUAGE','DS_THEME','DS_UI_SETTINGS1',
        'DS_UI_SETTINGS1_SHOT','DS_UI_SETTINGS1_THEME','DS_UI_SETTINGS1_SCALE',
        'DS_UI_SETTINGS1_PAGE','DS_UI_SETTINGS1_CONFLICT','DS_UI_SETTINGS1_CONFIRM'))
    {
        Remove-Item -Path ("env:" + $name) -ErrorAction SilentlyContinue
    }
}

function Invoke-Desktop([string]$tag, [string]$shotPath, [string]$fallbackPath, [int]$timeoutSec)
{
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $tempDir = Join-Path $env:TEMP ('p25-' + $tag + '-' + $stamp)
    New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
    $stdout = Join-Path $tempDir 'desktop-stdout.log'
    $stderr = Join-Path $tempDir 'desktop-stderr.log'

    $env:DS_UI_SHOT = $fallbackPath

    Write-Host "[dark-hi] launching $tag"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr `
        -PassThru -WindowStyle Hidden

    # Wait for the process to self-exit after the self-check chain finishes. Do
    # not break out early: the fallback shell frame is rendered last, so an
    # early kill can leave a zero-byte target frame.
    $timedOut = -not $proc.WaitForExit($timeoutSec * 1000)
    if ($timedOut)
    {
        try { Stop-Process -Id $proc.Id -Force -ErrorAction Stop }
        catch { Write-Host "[dark-hi] kill failed: $($_.Exception.Message)" }
    }
    if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null }

    $shotOk = Test-Path $shotPath
    $shotBytes = 0
    if ($shotOk) { $shotBytes = (Get-Item $shotPath).Length }
    Write-Host ("[dark-hi] {0} exited={1} timedOut={2} shot={3} bytes={4}" -f $tag, $proc.HasExited, $timedOut, $shotOk, $shotBytes)

    Get-Content $stdout -ErrorAction SilentlyContinue |
        Select-String 'SHOT=|SMOKE2 total|SETTINGS1 total|SHOT_FAIL|material=' |
        ForEach-Object { Write-Host $_.Line }
}

try {
    # 1. Settings pages, RTB scale-up 1.5 / 2.0, dark theme.
    $pages = @(
        @{ Key = 'Editor'; Slug = 'editor' },
        @{ Key = 'Data Sources'; Slug = 'data-sources' },
        @{ Key = 'SQL Execution'; Slug = 'sql-execution' },
        @{ Key = 'Grid & Export'; Slug = 'grid-export' },
        @{ Key = 'Diagnostics'; Slug = 'diagnostics' }
    )
    foreach ($page in $pages) {
        foreach ($scale in @('1.5', '2.0')) {
            Clear-CaptureEnv
            $scaleLabel = if ($scale -eq '1.5') { '150' } else { '200' }
            $shot = Join-Path $outDir ('settings-' + $page.Slug + '-dark-' + $scaleLabel + '.png')
            $fallback = Join-Path $env:TEMP ('p25-fallback-' + $page.Slug + '-' + $scale + '.png')
            $env:DS_UI_SETTINGS1 = '1'
            $env:DS_UI_SETTINGS1_SHOT = $shot
            $env:DS_UI_SETTINGS1_THEME = 'dark'
            $env:DS_UI_SETTINGS1_SCALE = $scale
            $env:DS_UI_SETTINGS1_PAGE = $page.Key
            $env:DS_UI_SETTINGS1_CONFLICT = '0'
            $env:DS_UI_SETTINGS1_CONFIRM = '0'
            $env:DS_UI_SKIP_RECOVERY = '1'
            Invoke-Desktop ('settings-' + $page.Slug + '-' + $scaleLabel) $shot $fallback 150
        }
    }

    # 2. Main shell, sqlite smoke2 chain. solid = explicit dark; system = follow
    #    system material (resolves to solid on unsupported sessions).
    $mainRuns = @(
        @{ Tier = 100; Material = 'solid'; Slug = 'solid-100' },
        @{ Tier = 150; Material = 'solid'; Slug = 'solid-150' },
        @{ Tier = 200; Material = 'solid'; Slug = 'solid-200' },
        @{ Tier = 100; Material = 'system'; Slug = 'system-100' }
    )
    foreach ($run in $mainRuns) {
        Clear-CaptureEnv
        $settings = if ($null -ne $uiBefore) {
            Get-Content $backupUi -Raw | ConvertFrom-Json
        } else {
            [pscustomobject]@{}
        }
        $settings.zoomPercent = $run.Tier
        $settings.themeMode = 'dark'
        $settings.windowMaterial = $run.Material
        $settings | ConvertTo-Json -Depth 20 | Set-Content $uiJson -Encoding UTF8

        $sqliteDb = Join-Path $env:TEMP ('p25-probe-' + [Guid]::NewGuid().ToString('N').Substring(0, 8) + '.db')
        $shot = Join-Path $outDir ('main-dark-' + $run.Slug + '.png')
        $env:DS_UI_SMOKE2 = '1'
        $env:DS_UI_SMOKE2_OUT = $env:TEMP
        $env:DS_PROVIDER = 'sqlite'
        $env:DS_CONN = 'Data Source=' + $sqliteDb
        $env:DS_UI_SKIP_RECOVERY = '1'
        $env:DS_LANGUAGE = 'zh-CN'
        $env:DS_THEME = 'dark'
        Invoke-Desktop ('main-' + $run.Slug) $shot $shot 150
    }
}
finally {
    if ($null -ne $uiBefore) {
        Copy-Item $backupUi $uiJson -Force
        Remove-Item $backupUi -Force -ErrorAction SilentlyContinue
    } else {
        Remove-Item $uiJson -Force -ErrorAction SilentlyContinue
    }
    if ($connExists) {
        Copy-Item $backupConn $connJson -Force
        Remove-Item $backupConn -Force -ErrorAction SilentlyContinue
    } else {
        Remove-Item $connJson -Force -ErrorAction SilentlyContinue
    }
    Clear-CaptureEnv
}

Write-Host '[dark-hi] CAPTURE_DONE'
