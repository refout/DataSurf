<#
.SYNOPSIS
    Release 发布产物门禁：确认 publish 输出目录不含自检程序集，且核心桌面程序集确实发布出来。

.DESCRIPTION
    1. 对入口工程执行 dotnet publish（PublishAot=false，避免走 NativeAOT 链）；
    2. 断言输出目录里不存在文件名含 SelfChecks 的产物（自检 dll/依赖清单）；
    3. 断言 DataSurf.Desktop.dll 存在，避免“什么都没发布”造成假绿。
    任一条不满足即以非零码退出，并打印命中文件名清单。

.PARAMETER Configuration
    发布配置，默认 Release。

.PARAMETER Project
    入口工程路径，默认 src/DataSurf/DataSurf.csproj。

.PARAMETER Output
    发布输出目录；默认 Windows 下 C:\Temp\dsbuild-arch-release，其他平台用临时目录 ds-publish-check。

.EXAMPLE
    pwsh ./tools/check-release-no-selfchecks.ps1
    pwsh ./tools/check-release-no-selfchecks.ps1 -Configuration Release -Project src/DataSurf/DataSurf.csproj -Output C:\Temp\dsbuild
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Project = "src/DataSurf/DataSurf.csproj",
    [string]$Output = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($Output)) {
    $Output = if ($IsWindows) { "C:\Temp\dsbuild-arch-release" } else { Join-Path ([System.IO.Path]::GetTempPath()) "ds-publish-check" }
}

if (Test-Path $Output) {
    Remove-Item -Recurse -Force $Output
}
New-Item -ItemType Directory -Force -Path $Output | Out-Null

function Fail([string]$message) {
    Write-Host "[release-check] $message"
    exit 1
}

Write-Host "[release-check] dotnet publish $Project ($Configuration) -> $Output"
dotnet publish $Project -c $Configuration -p:PublishAot=false -o $Output --nologo
if ($LASTEXITCODE -ne 0) {
    Fail "PUBLISH FAILED exit=$LASTEXITCODE"
}

$selfCheckHits = @(Get-ChildItem -Path $Output -Filter "*SelfChecks*" -Recurse -File)
Write-Host ("SelfChecks count = {0}" -f $selfCheckHits.Count)
if ($selfCheckHits.Count -gt 0) {
    Fail ("发布产物混入自检程序集：`n - {0}" -f ($selfCheckHits.FullName -join "`n - "))
}

$desktopDll = Join-Path $Output "DataSurf.Desktop.dll"
if (-not (Test-Path $desktopDll)) {
    Fail "未找到 DataSurf.Desktop.dll：发布可能未产出核心桌面程序集。"
}
Write-Host "DataSurf.Desktop.dll 存在"

Write-Host "[release-check] ALL GREEN"
exit 0
