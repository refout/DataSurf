param(
    [Parameter(Mandatory = $true)][string]$Provider,
    [Parameter(Mandatory = $true)][string]$Conn,
    [Parameter(Mandatory = $true)][int]$WaitSeconds,
    [Parameter(Mandatory = $true)][string]$Tag
)

$root = "C:\ds-wt-b5b"
$exe = Join-Path $root "src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
$outDir = Join-Path $root "artifacts\b5b"
$stdout = Join-Path $outDir ("$Tag.stdout.log")
$stderr = Join-Path $outDir ("$Tag.stderr.log")
$shot = Join-Path $outDir ("$Tag-shot.png")

$env:DS_UI_TREE5B = "1"
$env:DS_UI_SHOT = $shot
$env:DS_PROVIDER = $Provider
$env:DS_CONN = $Conn
$env:DS_FT_KEYWORD = "ds_b5"
$env:DS_UI_SKIP_RECOVERY = "1"

Remove-Item $stdout, $stderr -ErrorAction SilentlyContinue

$proc = Start-Process -FilePath $exe -ArgumentList "desktop" -PassThru `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr -NoNewWindow

Start-Sleep -Seconds $WaitSeconds

if (-not $proc.HasExited)
{
    $proc | Stop-Process -Force
}

Write-Output "===== $Tag stdout ====="
Get-Content $stdout -ErrorAction SilentlyContinue
Write-Output "===== $Tag stderr (tail) ====="
Get-Content $stderr -ErrorAction SilentlyContinue | Select-Object -Last 15
