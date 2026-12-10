# capture-zoom34.ps1
# Evidence batch #34: render the real main window at each supported IDE zoom
# tier and save a genuine RenderTargetBitmap PNG. No UI composition is done
# here; the screenshots come from the product self-check entry point
# (DS_UI_SHOT), the same chain used by tools/run-ui-smoke2.ps1.
#
# Usage:
#   pwsh -NoProfile -File artifacts\zoom-34\capture-zoom34.ps1 -Tiers 100,125,150,200
#
# Isolation: the machine ui.json is backed up before the loop and restored in
# the finally block; connections.json is left untouched. The sqlite probe
# database is a per-tier temp file.

[CmdletBinding()]
param(
    [string]$TiersCsv = '100,125,150,200'
)

$ErrorActionPreference = 'Stop'
$Tiers = $TiersCsv.Split(',') | ForEach-Object { [int]$_.Trim() }

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $repoRoot 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$outDir = Join-Path $repoRoot 'artifacts\zoom-34'
$appData = Join-Path $env:APPDATA 'DataSurf'
$uiJson = Join-Path $appData 'ui.json'
$backupJson = Join-Path $env:TEMP ('ds34-ui-backup-' + [Guid]::NewGuid().ToString('N') + '.json')

if (-not (Test-Path $exe)) { throw "DataSurf.exe not found: $exe" }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$backupExists = Test-Path $uiJson
if ($backupExists) { Copy-Item $uiJson $backupJson -Force }

try {
    foreach ($tier in $Tiers) {
        $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
        $tempDir = Join-Path $env:TEMP ('ds34-' + $tier + '-' + $stamp)
        New-Item -ItemType Directory -Force -Path $tempDir | Out-Null

        # Re-seed ui.json for this tier from the backup so smoke2 persisted
        # values from the previous run cannot leak into the next render.
        $settings = if ($backupExists) {
            Get-Content $backupJson -Raw | ConvertFrom-Json
        } else {
            [pscustomobject]@{}
        }
        $settings.zoomPercent = $tier
        $settings | ConvertTo-Json -Depth 20 | Set-Content $uiJson -Encoding UTF8

        $sqliteDb = Join-Path $tempDir 'probe.db'
        $shot = Join-Path $outDir ('zoom-' + $tier + '.png')
        $stdout = Join-Path $tempDir 'desktop-stdout.log'
        $stderr = Join-Path $tempDir 'desktop-stderr.log'

        $env:DS_UI_SHOT = $shot
        $env:DS_UI_SMOKE2 = '1'
        $env:DS_UI_SMOKE2_OUT = $tempDir
        $env:DS_PROVIDER = 'sqlite'
        $env:DS_CONN = 'Data Source=' + $sqliteDb
        $env:DS_UI_SKIP_RECOVERY = '1'
        $env:DS_LANGUAGE = 'zh-CN'
        $env:DS_THEME = 'dark'

        Write-Host "[zoom34] launching tier=$tier shot=$shot"
        $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
            -RedirectStandardOutput $stdout -RedirectStandardError $stderr `
            -PassThru -WindowStyle Hidden

        $timedOut = $false
        if (-not $proc.WaitForExit(150000)) {
            $timedOut = $true
            Write-Host "[zoom34] tier=$tier TIMEOUT, killing pid=$($proc.Id)"
            try { Stop-Process -Id $proc.Id -Force -ErrorAction Stop }
            catch { Write-Host "[zoom34] kill failed: $($_.Exception.Message)" }
        }
        if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null }

        $shotOk = Test-Path $shot
        $shotBytes = if ($shotOk) { (Get-Item $shot).Length } else { 0 }
        Write-Host "[zoom34] tier=$tier exited=$($proc.HasExited) timedOut=$timedOut shot=$shotOk bytes=$shotBytes"

        # Persist per-tier stdout/stderr for the audit trail.
        Copy-Item $stdout (Join-Path $outDir ('zoom-' + $tier + '.stdout.log')) -Force -ErrorAction SilentlyContinue
        Copy-Item $stderr (Join-Path $outDir ('zoom-' + $tier + '.stderr.log')) -Force -ErrorAction SilentlyContinue

        Remove-Item Env:DS_UI_SHOT -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_SMOKE2 -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_SMOKE2_OUT -ErrorAction SilentlyContinue
        Remove-Item Env:DS_PROVIDER -ErrorAction SilentlyContinue
        Remove-Item Env:DS_CONN -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_SKIP_RECOVERY -ErrorAction SilentlyContinue
        Remove-Item Env:DS_LANGUAGE -ErrorAction SilentlyContinue
        Remove-Item Env:DS_THEME -ErrorAction SilentlyContinue
    }
}
finally {
    if ($backupExists) {
        Copy-Item $backupJson $uiJson -Force
        Remove-Item $backupJson -Force -ErrorAction SilentlyContinue
    } else {
        Remove-Item $uiJson -Force -ErrorAction SilentlyContinue
    }
}

Write-Host '[zoom34] CAPTURE_DONE'
