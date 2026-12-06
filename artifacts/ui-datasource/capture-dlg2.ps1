# P4-2 数据源管理弹窗截图采集：五分页 × 浅/深 × 100%/150%/200%，另加 Test Connection 成功/失败回显。
# 用法：在仓库根目录执行 `pwsh -File artifacts\ui-datasource\capture-dlg2.ps1`
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$dir = Join-Path $repo 'artifacts\ui-datasource'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

$pages = @(
    @{ Index = '0'; Slug = 'general' },
    @{ Index = '1'; Slug = 'options' },
    @{ Index = '2'; Slug = 'security' },
    @{ Index = '3'; Slug = 'schemas' },
    @{ Index = '4'; Slug = 'advanced' }
)

$probeConn = 'Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe'

function Invoke-Capture([string]$page, [string]$slug, [string]$theme, [string]$scaleLabel, [string]$state, [string]$suffix)
{
    $scale = [double]$scaleLabel / 100.0
    $shot = Join-Path $dir ("{0}-{1}-{2}{3}.png" -f $slug, $theme, $scaleLabel, $suffix)
    $out = Join-Path $env:TEMP ("dlg2-shot-" + [Guid]::NewGuid().ToString('N') + '.txt')
    $env:DS_UI_SHOT = 'none'
    $env:DS_UI_DLG2 = '1'
    $env:DS_THEME = $theme
    $env:DS_UI_DLG2_SHOT = $shot
    $env:DS_UI_DLG2_PAGE = $page
    $env:DS_UI_DLG2_SCALE = "$scale"
    $env:DS_UI_DLG2_STATE = $state
    $env:DS_PROVIDER = 'postgres'
    $env:DS_CONN = $probeConn
    $env:DS_SCHEMAS = 'public,app,audit,logs'
    $p = Start-Process -FilePath $exe -RedirectStandardOutput $out -RedirectStandardError (Join-Path $env:TEMP 'dlg2-shot-err.txt') -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 15
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    $log = Get-Content $out -ErrorAction SilentlyContinue
    $log | Select-String 'SHOT=|DLG2 total|SHOT_FAIL' | ForEach-Object { Write-Host $_.Line }
    Remove-Item $out -ErrorAction SilentlyContinue
}

# 五分页 × 浅/深 × 100/150/200
foreach ($page in $pages)
{
    foreach ($theme in @('dark', 'light'))
    {
        foreach ($scaleLabel in @('100', '150', '200'))
        {
            Invoke-Capture $page.Index $page.Slug $theme $scaleLabel '' ''
        }
    }
}

# SSH/SSL 展开态（信任库行可见）
Invoke-Capture '2' 'security-expanded' 'dark' '100' 'transport' ''

# Test Connection 成功 / 失败回显（General 页，深色 100%）
Invoke-Capture '0' 'test-success' 'dark' '100' 'success' ''
Invoke-Capture '0' 'test-failure' 'dark' '100' 'failure' ''

Write-Host 'CAPTURE_DONE'
