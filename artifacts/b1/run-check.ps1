param(
    [Parameter(Mandatory = $true)][string]$Provider,
    [Parameter(Mandatory = $true)][string]$Conn,
    [Parameter(Mandatory = $true)][string]$Label,
    [Parameter(Mandatory = $true)][int]$Seconds
)

$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $dir ("{0}.stdout.log" -f $Label)
$err = Join-Path $dir ("{0}.stderr.log" -f $Label)
$shot = Join-Path $dir ("shots\{0}.png" -f $Label)
New-Item -ItemType Directory -Force -Path (Split-Path $shot) | Out-Null

$env:DS_PROVIDER = $Provider
$env:DS_CONN = $Conn
$env:DS_UI_B1 = '1'
$env:DS_UI_SKIP_RECOVERY = '1'
$env:DS_UI_SHOT = $shot

$exe = 'C:\ds-wt-b1\src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$p = Start-Process -FilePath $exe -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -WindowStyle Hidden
Start-Sleep -Seconds $Seconds
if (-not $p.HasExited)
{
    $p.Kill($true)
}

Start-Sleep -Seconds 1
Write-Output ("PID={0} exited={1}" -f $p.Id, $p.HasExited)
