# P4-1 设置页截图采集：浅/深 × 100%/150%/200%，七页切换、Reset 二次确认、Keymap 冲突提示。
# 用法：在仓库根目录执行 `pwsh -File artifacts\ui-settings\capture-settings1.ps1`
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$dir = Join-Path $repo 'artifacts\ui-settings'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

$pages = @(
    @{ Key = 'Appearance'; Slug = 'appearance' },
    @{ Key = 'Editor'; Slug = 'editor' },
    @{ Key = 'Data Sources'; Slug = 'data-sources' },
    @{ Key = 'SQL Execution'; Slug = 'sql-execution' },
    @{ Key = 'Grid & Export'; Slug = 'grid-export' },
    @{ Key = 'Keymap'; Slug = 'keymap' },
    @{ Key = 'Diagnostics'; Slug = 'diagnostics' }
)

function Invoke-Capture([string]$page, [string]$slug, [string]$theme, [string]$scaleLabel, [string]$suffix, [switch]$conflict, [switch]$confirm)
{
    $scale = [double]$scaleLabel / 100.0
    $shot = Join-Path $dir ("{0}-{1}-{2}{3}.png" -f $slug, $theme, $scaleLabel, $suffix)
    $out = Join-Path $env:TEMP ("ds1-shot-" + [Guid]::NewGuid().ToString('N') + '.txt')
    $env:DS_UI_SHOT = Join-Path $env:TEMP 'ds1-main.png'
    $env:DS_UI_SETTINGS1 = '1'
    $env:DS_UI_SETTINGS1_SHOT = $shot
    $env:DS_UI_SETTINGS1_THEME = $theme
    $env:DS_UI_SETTINGS1_SCALE = "$scale"
    $env:DS_UI_SETTINGS1_PAGE = $page
    $env:DS_UI_SETTINGS1_CONFLICT = if ($conflict) { '1' } else { '0' }
    $env:DS_UI_SETTINGS1_CONFIRM = if ($confirm) { '1' } else { '0' }
    $p = Start-Process -FilePath $exe -RedirectStandardOutput $out -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 16
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    $log = Get-Content $out -ErrorAction SilentlyContinue
    $log | Select-String 'SHOT=|SETTINGS1 total|SHOT_FAIL' | ForEach-Object { Write-Host $_.Line }
    Remove-Item $out -ErrorAction SilentlyContinue
}

# 七页深色 100%
foreach ($page in $pages)
{
    Invoke-Capture $page.Key $page.Slug 'dark' '100' ''
}

# 锚点页 Appearance / Keymap 全主题全缩放矩阵
foreach ($anchor in @($pages[0], $pages[5]))
{
    foreach ($theme in @('dark', 'light'))
    {
        foreach ($scaleLabel in @('100', '150', '200'))
        {
            if ($theme -eq 'dark' -and $scaleLabel -eq '100') { continue }
            Invoke-Capture $anchor.Key $anchor.Slug $theme $scaleLabel ''
        }
    }
}

# 其余页面浅色 100%
foreach ($page in @($pages[1], $pages[2], $pages[3], $pages[4], $pages[6]))
{
    Invoke-Capture $page.Key $page.Slug 'light' '100' ''
}

# Reset 二次确认弹窗
Invoke-Capture 'Appearance' 'reset-confirm' 'dark' '100' '' -confirm

# Keymap 冲突提示
Invoke-Capture 'Keymap' 'keymap' 'dark' '100' '-conflict' -conflict

Write-Host 'CAPTURE_DONE'
