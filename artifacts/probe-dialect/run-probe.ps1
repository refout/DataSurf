param(
    [Parameter(Mandatory = $true)][string]$Provider,
    [Parameter(Mandatory = $true)][string]$Connection,
    [Parameter(Mandatory = $true)][int]$SleepSeconds,
    [Parameter(Mandatory = $true)][string]$Tag
)

$wt = 'C:\Users\xizxi\AppData\Local\Temp\ds-wt-dialect'
$dir = 'C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\probe-dialect'
$exe = Join-Path $wt 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'

$env:DS_UI_DIALECT = '1'
$env:DS_UI_SKIP_RECOVERY = '1'
$env:DS_PROVIDER = $Provider
$env:DS_CONN = $Connection
$env:DS_UI_SHOT = Join-Path $dir ("{0}.png" -f $Tag)

$out = Join-Path $dir ("{0}.out.txt" -f $Tag)
$err = Join-Path $dir ("{0}.err.txt" -f $Tag)
Remove-Item $out, $err -ErrorAction SilentlyContinue

$p = Start-Process -FilePath $exe -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -WindowStyle Hidden
Start-Sleep -Seconds $SleepSeconds
if (-not $p.HasExited) { $p.Kill() }
Start-Sleep -Seconds 1

Write-Host "=== $Tag ($Provider) exit=$($p.ExitCode) ==="
Write-Host '--- STDOUT ---'
Get-Content $out -ErrorAction SilentlyContinue
Write-Host '--- STDERR tail ---'
Get-Content $err -Tail 15 -ErrorAction SilentlyContinue
