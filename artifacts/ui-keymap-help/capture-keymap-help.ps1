# KEYMAP-HELP 伪本地化矩阵采集：帮助窗 浅/深 × 100/150/200%，另拍状态栏反馈与展开菜单各明暗一套。
# 用法：在仓库根目录执行 `pwsh -File artifacts\ui-keymap-help\capture-keymap-help.ps1`
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$dir = Join-Path $repo 'artifacts\ui-keymap-help'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

function Invoke-Capture([string]$theme, [string]$scaleLabel, [string]$slug, [switch]$status, [switch]$menu, [switch]$pseudo)
{
    $scale = [double]$scaleLabel / 100.0
    $suffix = if ($pseudo) { '-pseudo' } else { '' }
    $helpShot = Join-Path $dir ("{0}-{1}-{2}{3}.png" -f $slug, $theme, $scaleLabel, $suffix)
    $statusShot = if ($status) { Join-Path $dir ("{0}-status-{1}-{2}{3}.png" -f $slug, $theme, $scaleLabel, $suffix) } else { '' }
    $menuShot = if ($menu) { Join-Path $dir ("{0}-menu-{1}-{2}{3}.png" -f $slug, $theme, $scaleLabel, $suffix) } else { '' }
    $out = Join-Path $env:TEMP ("ds-kh-" + [Guid]::NewGuid().ToString('N') + '.txt')

    $env:DS_UI_SHOT = Join-Path $dir 'smoke-main.png'
    $env:DS_UI_KEYMAPHELP = '1'
    $env:DS_UI_KEYMAPHELP_THEME = $theme
    $env:DS_UI_KEYMAPHELP_SCALE = "$scale"
    $env:DS_UI_KEYMAPHELP_SHOT = $helpShot
    $env:DS_UI_KEYMAPHELP_STATUS_SHOT = $statusShot
    $env:DS_UI_KEYMAPHELP_MENU_SHOT = $menuShot
    if ($pseudo) { $env:DS_LANGUAGE = 'qps-ploc' } else { Remove-Item Env:DS_LANGUAGE -ErrorAction SilentlyContinue }

    $p = Start-Process -FilePath $exe -RedirectStandardOutput $out -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 16
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    $log = Get-Content $out -ErrorAction SilentlyContinue
    $log | Select-String 'KEYMAPHELP|SHOT=' | ForEach-Object { Write-Host $_.Line }
    Remove-Item $out -ErrorAction SilentlyContinue
}

# 帮助窗矩阵：浅/深 × 100/150/200
foreach ($theme in @('light', 'dark'))
{
    foreach ($scaleLabel in @('100', '150', '200'))
    {
        Invoke-Capture $theme $scaleLabel 'keymap-help'
    }
}

# 状态栏反馈：明暗 100%
Invoke-Capture 'light' '100' 'keymap-help' -status
Invoke-Capture 'dark' '100' 'keymap-help' -status

# 展开主菜单：明暗 100%
Invoke-Capture 'light' '100' 'keymap-help' -menu
Invoke-Capture 'dark' '100' 'keymap-help' -menu

# 伪本地化（qps-ploc）矩阵：帮助窗 浅/深 × 100/150/200，另拍状态栏与菜单 100%
foreach ($theme in @('light', 'dark'))
{
    foreach ($scaleLabel in @('100', '150', '200'))
    {
        Invoke-Capture $theme $scaleLabel 'keymap-help' -pseudo
    }
}
Invoke-Capture 'light' '100' 'keymap-help' -status -pseudo
Invoke-Capture 'dark' '100' 'keymap-help' -status -pseudo
Invoke-Capture 'light' '100' 'keymap-help' -menu -pseudo
Invoke-Capture 'dark' '100' 'keymap-help' -menu -pseudo

Write-Host 'CAPTURE_DONE'
