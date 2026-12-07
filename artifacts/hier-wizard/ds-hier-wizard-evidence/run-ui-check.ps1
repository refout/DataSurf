param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [Parameter(Mandatory = $true)][string]$Provider,
    [string]$Conn = '',
    [int]$SleepSec = 60,
    [switch]$ListOnly
)

$ErrorActionPreference = 'Stop'
$ev = 'C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\ds-hier-wizard-evidence'
$exe = 'C:\Users\xizxi\AppData\Local\Temp\ds-wt-hier\src\DataSurf\bin\Debug\net11.0\DataSurf.exe'

$env:DS_PROVIDER = $Provider
$env:DS_CONN = $Conn
$env:DS_UI_SKIP_RECOVERY = '1'
$env:DS_UI_SHOT = Join-Path $ev "$Tag-main.png"
$env:DS_UI_HIER = '1'
$env:DS_UI_HIER_SHOT = Join-Path $ev "$Tag-hier.png"
$env:DS_UI_DSWIZ = '1'
$env:DS_UI_DSWIZ_SHOT = Join-Path $ev "$Tag-wizard.png"
if ($ListOnly)
{
    $env:DS_UI_DSWIZ_LIST = '1'
}
else
{
    Remove-Item Env:DS_UI_DSWIZ_LIST -ErrorAction SilentlyContinue
}

$out = Join-Path $ev "$Tag-out.txt"
$err = Join-Path $ev "$Tag-err.txt"
$p = Start-Process -FilePath $exe -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -WindowStyle Hidden
Start-Sleep -Seconds $SleepSec
if (-not $p.HasExited)
{
    $p.Kill()
    $p.WaitForExit(5000)
}

"EXIT=$($p.ExitCode)"
