# capture-zoom125.ps1
# P2-2 evidence batch: 125% zoom-tier frames for the main shell, settings pages
# and the connect dialog. Reuses the product self-check entry points used by
# tools/run-ui-smoke2.ps1; no UI composition is invented here.
#
# Capture caliber (see capture.txt):
#   - Main shell: real zoomPercent=125 persisted in ui.json; the shell tree/grid
#     layout re-renders at the 1.25 factor. The fallback shell frame written by
#     SelfCheckRunner is the main-window target itself.
#   - Settings pages / connect dialog: the existing self-check hook renders with
#     RenderTargetBitmap at DS_UI_*_SCALE=1.25 (resolution scale-up); the controls
#     lay out at 100% logic size. DS_UI_SHOT points at a throwaway fallback frame
#     in the temp dir so the fallback shell render cannot overwrite the settings /
#     dialog frame written to DS_UI_SETTINGS1_SHOT / DS_UI_DLG2_SHOT.
#
# Capture source: offscreen RenderTargetBitmap (CopyFromScreen is unavailable on
# this machine), capture=offscreen-rtb.
#
# Usage:
#   pwsh -NoProfile -File artifacts\zoom-125\capture-zoom125.ps1

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $repoRoot 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$outDir = Join-Path $repoRoot 'artifacts\zoom-125'
$appData = Join-Path $env:APPDATA 'DataSurf'
$uiJson = Join-Path $appData 'ui.json'
$connJson = Join-Path $appData 'connections.json'
$backupUi = Join-Path $env:TEMP ('ds125-ui-backup-' + [Guid]::NewGuid().ToString('N') + '.json')
$backupConn = Join-Path $env:TEMP ('ds125-conn-backup-' + [Guid]::NewGuid().ToString('N') + '.json')

if (-not (Test-Path $exe)) { throw "DataSurf.exe not found: $exe" }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function Clear-CaptureEnv
{
    foreach ($name in @(
        'DS_UI_SHOT','DS_UI_SMOKE2','DS_UI_SMOKE2_OUT','DS_PROVIDER','DS_CONN',
        'DS_UI_SKIP_RECOVERY','DS_LANGUAGE','DS_THEME','DS_UI_SETTINGS1',
        'DS_UI_SETTINGS1_SHOT','DS_UI_SETTINGS1_THEME','DS_UI_SETTINGS1_SCALE',
        'DS_UI_SETTINGS1_PAGE','DS_UI_SETTINGS1_CONFLICT','DS_UI_SETTINGS1_CONFIRM',
        'DS_UI_DLG2','DS_UI_DLG2_SHOT','DS_UI_DLG2_PAGE','DS_UI_DLG2_SCALE',
        'DS_UI_DLG2_STATE','DS_SCHEMAS'))
    {
        Remove-Item -Path ("env:" + $name) -ErrorAction SilentlyContinue
    }
}

function Invoke-Desktop([string]$tag, [string]$shotPath, [string]$fallbackPath, [int]$timeoutSec)
{
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $tempDir = Join-Path $env:TEMP ('ds125-' + $tag + '-' + $stamp)
    New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
    $stdout = Join-Path $tempDir 'desktop-stdout.log'
    $stderr = Join-Path $tempDir 'desktop-stderr.log'

    # SMOKE2 intermediate frames stay in the temp dir; only the final target frame
    # is written to $outDir.
    $env:DS_UI_SMOKE2_OUT = $tempDir
    $env:DS_UI_SHOT = $fallbackPath

    Write-Host "[zoom125] launching $tag"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr `
        -PassThru -WindowStyle Hidden

    # Wait for the process to self-exit after the self-check chain finishes; the
    # fallback shell frame is rendered last in SelfCheckRunner, so do not break out
    # early on a file appearing. A pre-existing zero-byte placeholder is overwritten
    # by the final save.
    $timedOut = -not $proc.WaitForExit($timeoutSec * 1000)
    if ($timedOut)
    {
        try { Stop-Process -Id $proc.Id -Force -ErrorAction Stop }
        catch { Write-Host "[zoom125] kill failed: $($_.Exception.Message)" }
    }
    if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null }

    $shotOk = Test-Path $shotPath
    $shotBytes = 0
    if ($shotOk) { $shotBytes = (Get-Item $shotPath).Length }
    Write-Host ("[zoom125] {0} exited={1} timedOut={2} shot={3} bytes={4}" -f $tag, $proc.HasExited, $timedOut, $shotOk, $shotBytes)

    Get-Content $stdout -ErrorAction SilentlyContinue |
        Select-String 'SHOT=|SMOKE2 total|SETTINGS1 total|DLG2 total|SHOT_FAIL' |
        ForEach-Object { Write-Host $_.Line }

    Copy-Item $stdout (Join-Path $outDir ($tag + '.stdout.log')) -Force -ErrorAction SilentlyContinue
    Copy-Item $stderr (Join-Path $outDir ($tag + '.stderr.log')) -Force -ErrorAction SilentlyContinue
}

$hadUi = Test-Path $uiJson
$hadConn = Test-Path $connJson
if ($hadUi) { Copy-Item $uiJson $backupUi -Force }
if ($hadConn) { Copy-Item $connJson $backupConn -Force }

try {
    # Clean stale target frames from a previous run.
    Get-ChildItem $outDir -Filter '*.png' | Remove-Item -Force -ErrorAction SilentlyContinue

    # 1. Main shell, real zoomPercent=125 (sqlite smoke2 chain). The fallback shell
    #    frame is the main-window target itself.
    Clear-CaptureEnv
    $settings = if ($hadUi) { Get-Content $backupUi -Raw | ConvertFrom-Json } else { [pscustomobject]@{} }
    $settings.zoomPercent = 125
    $settings | ConvertTo-Json -Depth 20 | Set-Content $uiJson -Encoding UTF8

    $sqliteDb = Join-Path $env:TEMP ('ds125-probe-' + [Guid]::NewGuid().ToString('N').Substring(0, 8) + '.db')
    $mainShot = Join-Path $outDir 'main-window-125.png'
    $env:DS_UI_SMOKE2 = '1'
    $env:DS_PROVIDER = 'sqlite'
    $env:DS_CONN = 'Data Source=' + $sqliteDb
    $env:DS_UI_SKIP_RECOVERY = '1'
    $env:DS_LANGUAGE = 'zh-CN'
    $env:DS_THEME = 'dark'
    Invoke-Desktop 'main-window-125' $mainShot $mainShot 150

    # 2. Settings pages, RTB scale=1.25. Anchor pages Appearance / Keymap match the
    #    existing 150/200 matrix; the remaining pages are captured when they run.
    $settingsPages = @(
        @{ Key = 'Appearance'; Slug = 'appearance' },
        @{ Key = 'Keymap'; Slug = 'keymap' },
        @{ Key = 'Editor'; Slug = 'editor' },
        @{ Key = 'Data Sources'; Slug = 'data-sources' },
        @{ Key = 'SQL Execution'; Slug = 'sql-execution' },
        @{ Key = 'Grid & Export'; Slug = 'grid-export' },
        @{ Key = 'Diagnostics'; Slug = 'diagnostics' }
    )
    foreach ($page in $settingsPages) {
        Clear-CaptureEnv
        $pageShot = Join-Path $outDir ('settings-' + $page.Slug + '-125.png')
        $fallback = Join-Path $env:TEMP ('ds125-fallback-' + $page.Slug + '.png')
        $env:DS_UI_SETTINGS1 = '1'
        $env:DS_UI_SETTINGS1_SHOT = $pageShot
        $env:DS_UI_SETTINGS1_THEME = 'dark'
        $env:DS_UI_SETTINGS1_SCALE = '1.25'
        $env:DS_UI_SETTINGS1_PAGE = $page.Key
        $env:DS_UI_SETTINGS1_CONFLICT = '0'
        $env:DS_UI_SETTINGS1_CONFIRM = '0'
        $env:DS_UI_SKIP_RECOVERY = '1'
        Invoke-Desktop ('settings-' + $page.Slug + '-125') $pageShot $fallback 150
    }

    # 3. Connect dialog, RTB scale=1.25. Page 0 = General; page 1 = Options (a
    #    non-first screen). Offline: no DS_CONN probe, Test Connection not run.
    $dialogPages = @(
        @{ Page = 0; Slug = 'general' },
        @{ Page = 1; Slug = 'options' }
    )
    foreach ($dlg in $dialogPages) {
        Clear-CaptureEnv
        $dlgShot = Join-Path $outDir ('dialog-' + $dlg.Slug + '-125.png')
        $fallback = Join-Path $env:TEMP ('ds125-fallback-' + $dlg.Slug + '.png')
        $env:DS_UI_DLG2 = '1'
        $env:DS_UI_DLG2_SHOT = $dlgShot
        $env:DS_UI_DLG2_PAGE = [string]$dlg.Page
        $env:DS_UI_DLG2_SCALE = '1.25'
        $env:DS_PROVIDER = 'postgres'
        $env:DS_SCHEMAS = 'public,app,audit,logs'
        $env:DS_UI_SKIP_RECOVERY = '1'
        Invoke-Desktop ('dialog-' + $dlg.Slug + '-125') $dlgShot $fallback 150
    }
}
finally {
    if ($hadUi) { Copy-Item $backupUi $uiJson -Force; Remove-Item $backupUi -Force -ErrorAction SilentlyContinue }
    else { Remove-Item $uiJson -Force -ErrorAction SilentlyContinue }
    if ($hadConn) { Copy-Item $backupConn $connJson -Force; Remove-Item $backupConn -Force -ErrorAction SilentlyContinue }
    Clear-CaptureEnv
}

Write-Host '[zoom125] CAPTURE_DONE'
