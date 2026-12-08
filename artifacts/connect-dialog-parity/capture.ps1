# PR 对比图采集：数据源对话框（996×639，常规页浅色）+ 主窗（1440×900）。
# 用法：在仓库根目录执行 `pwsh -File artifacts\connect-dialog-parity\capture.ps1`
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$dir = $PSScriptRoot

$dialogShot = Join-Path $dir 'dialog-general-996x639.png'
$mainShot = Join-Path $dir 'main-window-1440x900.png'

function Clear-CaptureEnv
{
    foreach ($name in @('DS_UI_SHOT','DS_UI_DLG2','DS_UI_DLG2_SHOT','DS_UI_DLG2_PAGE','DS_UI_DLG2_SCALE','DS_UI_DLG2_STATE','DS_UI_DSRC2','DS_THEME','DS_SCHEMAS','DS_PROVIDER','DS_CONN'))
    {
        Remove-Item -Path ("env:" + $name) -ErrorAction SilentlyContinue
    }
}

function Invoke-Capture([string]$label)
{
    $out = Join-Path $env:TEMP ("parity-shot-" + [Guid]::NewGuid().ToString('N') + '.txt')
    $p = Start-Process -FilePath $exe -RedirectStandardOutput $out -RedirectStandardError (Join-Path $env:TEMP 'parity-shot-err.txt') -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 15
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    $log = Get-Content $out -ErrorAction SilentlyContinue
    $log | Select-String 'SHOT=|DLG2 total|DSRC2|SHOT_FAIL|UI_SHOT=' | ForEach-Object { Write-Host $_.Line }
    Remove-Item $out -ErrorAction SilentlyContinue
}

# 1. 对话框常规页（浅色，100%）。
Clear-CaptureEnv
$env:DS_UI_SHOT = 'none'
$env:DS_UI_DLG2 = '1'
$env:DS_THEME = 'light'
$env:DS_UI_DLG2_SHOT = $dialogShot
$env:DS_UI_DLG2_PAGE = '0'
$env:DS_UI_DLG2_SCALE = '1'
$env:DS_PROVIDER = 'postgres'
$env:DS_SCHEMAS = 'public,app,audit,logs'
Invoke-Capture 'dialog'

# 2. 主窗 1440×900（DSRC2 自检链内置演示数据源）。
Clear-CaptureEnv
$env:DS_UI_SHOT = $mainShot
$env:DS_UI_DSRC2 = '1'
$env:DS_THEME = 'light'
Invoke-Capture 'main'

Write-Host 'CAPTURE_DONE'
