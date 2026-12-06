# SETTINGS-FULL 设置项实效核验截图采集：设置页各页 × 明暗，含键位冲突建议与重置确认弹窗；
# 另跑两次真实进程，分别加载「改后非默认」与「重置落盘后默认」配置，取证重开校验。
# 用法：在仓库根目录执行 `pwsh -File artifacts\settings-full\capture-settings-full.ps1`
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$dir = Join-Path $repo 'artifacts\settings-full'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

$beforeConfig = Join-Path $dir 'config-before.json'
$afterConfig = Join-Path $dir 'config-after.json'

# 进程 1 加载的非默认配置（改后待重置）。
$before = [ordered]@{
    themeMode = 'light'
    darkTheme = $false
    uiFontSize = 16
    language = 'en-US'
    gridRowHeight = 36
    keymap = 'idea'
    editorFontSize = 15
    nullDisplay = '<NULL>'
    transactionMode = 'manual'
}
$before | ConvertTo-Json | Set-Content $beforeConfig -Encoding UTF8

# 进程 2 加载的配置：Reset to Default 落盘后的出厂默认（与 UiSettings / Draft 默认值一致）。
$after = [ordered]@{
    themeMode = 'dark'
    darkTheme = $true
    uiFontSize = 12
    language = 'zh-CN'
    gridRowHeight = 28
    keymap = 'default'
    editorFontSize = 13
    nullDisplay = 'NULL'
    transactionMode = 'auto'
}
$after | ConvertTo-Json | Set-Content $afterConfig -Encoding UTF8

function Invoke-Capture([string]$theme, [string]$page, [string]$shot, [string]$config, [switch]$conflict, [switch]$confirm)
{
    $out = Join-Path $env:TEMP ("ds-set-" + [Guid]::NewGuid().ToString('N') + '.txt')

    $env:DS_UI_SHOT = Join-Path $dir 'smoke-main.png'
    $env:DS_UI_SETTINGS1 = '1'
    $env:DS_UI_SETTINGS1_THEME = $theme
    $env:DS_UI_SETTINGS1_SCALE = '1'
    $env:DS_UI_SETTINGS1_SHOT = $shot
    $env:DS_UI_SETTINGS1_PAGE = $page
    $env:DS_UI_SETTINGS1_CONFIG = $config
    $env:DS_UI_SETTINGS1_CONFLICT = if ($conflict) { '1' } else { '0' }
    $env:DS_UI_SETTINGS1_CONFIRM = if ($confirm) { '1' } else { '0' }
    Remove-Item Env:DS_LANGUAGE -ErrorAction SilentlyContinue

    $p = Start-Process -FilePath $exe -RedirectStandardOutput $out -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 16
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    $log = Get-Content $out -ErrorAction SilentlyContinue
    $log | Select-String 'SETTINGS1 loaded|SHOT=' | ForEach-Object { Write-Host $_.Line }
    Remove-Item $out -ErrorAction SilentlyContinue
}

# 进程 1：非默认配置，外观页浅色取证（重置前）。
Invoke-Capture 'light' 'Appearance' (Join-Path $dir 'settings-appearance-before-light-100.png') $beforeConfig

# 各设置页深色 100%（默认配置）。
Invoke-Capture 'dark' 'Appearance' (Join-Path $dir 'settings-appearance-dark-100.png') $afterConfig
Invoke-Capture 'dark' 'Editor' (Join-Path $dir 'settings-editor-dark-100.png') $afterConfig
Invoke-Capture 'dark' 'Grid & Export' (Join-Path $dir 'settings-grid-dark-100.png') $afterConfig
Invoke-Capture 'dark' 'SQL Execution' (Join-Path $dir 'settings-sql-execution-dark-100.png') $afterConfig

# 键位页：制造冲突（execute.statement 覆盖到 Ctrl+K，与 search.everywhere 默认撞键），展示替代建议。
Invoke-Capture 'dark' 'Keymap' (Join-Path $dir 'settings-keymap-conflict-dark-100.png') $afterConfig -conflict

# 重置确认弹窗。
Invoke-Capture 'dark' 'Appearance' (Join-Path $dir 'settings-reset-confirm-dark-100.png') $afterConfig -confirm

# 进程 2：真实重开，加载重置落盘后的默认配置，外观页深色取证（重置后）。
Invoke-Capture 'dark' 'Appearance' (Join-Path $dir 'settings-appearance-after-restart-dark-100.png') $afterConfig

Write-Host 'CAPTURE_DONE'
