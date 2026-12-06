param(
    [Parameter(Mandatory = $true)][string]$Provider,
    [Parameter(Mandatory = $true)][string]$Conn,
    [Parameter(Mandatory = $true)][int]$WaitSeconds,
    [Parameter(Mandatory = $true)][string]$Tag,
    [string]$ExtraFlags = ""
)

$extraFlagList = $ExtraFlags -split ',', ([StringSplitOptions]::RemoveEmptyEntries -bor [StringSplitOptions]::TrimEntries)

$root = "C:\ds-wt-struct-tools"
$exe = Join-Path $root "src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
$outDir = Join-Path $root "artifacts\struct"
$stdout = Join-Path $outDir ("$Tag.stdout.log")
$stderr = Join-Path $outDir ("$Tag.stderr.log")

$env:DS_PROVIDER = $Provider
$env:DS_CONN = $Conn
$env:DS_UI_SKIP_RECOVERY = "1"
$env:DS_UI_STRUCT = "1"
$env:DS_UI_SHOT = Join-Path $outDir ("$Tag-shot.png")
foreach ($flag in $extraFlagList)
{
    if ([string]::IsNullOrWhiteSpace($flag)) { continue }
    if ($flag.Contains('='))
    {
        $parts = $flag.Split('=', 2)
        [Environment]::SetEnvironmentVariable($parts[0], $parts[1])
    }
    else
    {
        [Environment]::SetEnvironmentVariable($flag, "1")
    }
}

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
