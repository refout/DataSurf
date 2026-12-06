# P3 网格缺陷：四库真实 NULL 排序自检。
# 每个 provider 起一次桌面自检进程，重定向 stdout/stderr，按约定时长等待后 Kill 再读结果。
$ErrorActionPreference = "Continue"
$exe = "C:\ds-wt-gridfix\src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
$art = "C:\ds-wt-gridfix\artifacts\gridfix"
$ui = "C:\ds-wt-gridfix\artifacts\ui-gridfix"
$boot = Join-Path $ui "_boot.png"
New-Item -ItemType Directory -Force $art, $ui | Out-Null

$sqliteDb = Join-Path $env:TEMP "ds-gridfix-probe.db"
Remove-Item $sqliteDb -ErrorAction SilentlyContinue

$probes = @(
    @{ Name = "postgres"; Provider = "postgres"; Conn = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"; Sleep = 60 },
    @{ Name = "mysql"; Provider = "mysql"; Conn = "Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe"; Sleep = 90 },
    @{ Name = "mssql"; Provider = "sqlserver"; Conn = "Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional"; Sleep = 90 },
    @{ Name = "sqlite"; Provider = "sqlite"; Conn = "Data Source=$sqliteDb"; Sleep = 15 }
)

foreach ($p in $probes)
{
    $env:DS_PROVIDER = $p.Provider
    $env:DS_CONN = $p.Conn
    $env:DS_UI_SHOT = $boot
    $env:DS_UI_GRIDFIX = "1"
    Remove-Item Env:DS_UI_GRIDFIX_GRID_SHOT -ErrorAction SilentlyContinue
    Remove-Item Env:DS_UI_GRIDFIX_FILTER_SHOT -ErrorAction SilentlyContinue

    $out = Join-Path $art ("sort-" + $p.Name + ".out")
    $err = Join-Path $art ("sort-" + $p.Name + ".err")
    $proc = Start-Process -FilePath $exe -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
    Start-Sleep -Seconds $p.Sleep
    if (!$proc.HasExited) { $proc.Kill() }
    Start-Sleep -Seconds 2

    Write-Host "===== $($p.Name) ====="
    Get-Content $out | Select-String "GRIDFIX"
}
