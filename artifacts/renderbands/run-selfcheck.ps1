# RenderBand 取证采集：DS_UI_RENDERBAND=1 门控跑 RenderBandSelfCheck，自渲染主窗 PNG 并留存控制台。
# 只读取证：不改动产品行为；进程超时后强杀。产物落在本脚本同级目录。
$ErrorActionPreference = 'Continue'

$art = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = 'C:\ds-wt-rb-20261209\src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$shot = Join-Path $art 'main-window.png'
$out  = Join-Path $art 'desktop-stdout.log'
$err  = Join-Path $art 'desktop-stderr.log'

foreach ($f in @($shot, $out, $err)) { if (Test-Path $f) { Remove-Item $f -Force } }

$env:DS_UI_RENDERBAND = '1'
$env:DS_UI_SHOT = $shot
$env:DS_UI_DSRC2 = '1'
$env:DS_THEME = 'light'

$proc = Start-Process -FilePath $exe -WorkingDirectory 'C:\ds-wt-rb-20261209' `
    -RedirectStandardOutput $out -RedirectStandardError $err `
    -PassThru -WindowStyle Hidden

Start-Sleep -Seconds 18

if (-not $proc.HasExited)
{
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
}

Write-Host "exit=$($proc.ExitCode)"
Get-Content $out | Where-Object { $_ -match '^RB-' }
