# P3 网格缺陷：网格与筛选浮层截图，浅/深两套 × 100/125/150/200 四档。
$ErrorActionPreference = "Continue"
$exe = "C:\ds-wt-gridfix\src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
$art = "C:\ds-wt-gridfix\artifacts\gridfix"
$ui = "C:\ds-wt-gridfix\artifacts\ui-gridfix"
New-Item -ItemType Directory -Force $art, $ui | Out-Null

$sqliteDb = Join-Path $env:TEMP "ds-gridfix-probe.db"
Remove-Item $sqliteDb -ErrorAction SilentlyContinue
Get-ChildItem $ui -Filter "grid-*.png" -ErrorAction SilentlyContinue | Remove-Item
Get-ChildItem $ui -Filter "filter-*.png" -ErrorAction SilentlyContinue | Where-Object { $_.Name -notlike "*-annotated.png" } | Remove-Item

$conn = "Data Source=$sqliteDb"
$scales = "100,125,150,200"

foreach ($dark in @("1", "0"))
{
    $theme = if ($dark -eq "1") { "dark" } else { "light" }
    $env:DS_PROVIDER = "sqlite"
    $env:DS_CONN = $conn
    $env:DS_UI_SHOT = Join-Path $ui "_boot-$theme.png"
    $env:DS_UI_GRIDFIX = "1"
    $env:DS_UI_GRIDFIX_DARK = $dark
    $env:DS_UI_GRIDFIX_SCALES = $scales

    $out = Join-Path $art ("shot-" + $theme + ".out")
    $err = Join-Path $art ("shot-" + $theme + ".err")
    $proc = Start-Process -FilePath $exe -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
    Start-Sleep -Seconds 25
    if (!$proc.HasExited) { $proc.Kill() }
    Start-Sleep -Seconds 2

    Write-Host "===== $theme ====="
    Get-Content $out | Select-String "GRIDFIX|SHOT"
}

Get-ChildItem $ui -Filter "*.png" | Sort-Object Name | ForEach-Object { "{0}  {1}x{2}" -f $_.Name, $_.Length, $_.LastWriteTime }
