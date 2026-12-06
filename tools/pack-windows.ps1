<#
.SYNOPSIS
    DataSurf Windows 打包：Release win-x64 单文件自包含产物 + zip，输出文件清单与体积。

.DESCRIPTION
    - 默认出「单文件自包含」（PublishSingleFile=true, self-contained, 非 AOT）；
    - 加 -Aot 额外尝试 NativeAOT 发布；本机缺 MSVC C++ 工具链（link.exe/cl.exe）时
      记录限制并跳过 AOT 产物，不阻断单文件包；
    - 产物落在 artifacts/perf/publish/，清单写入 publish-manifest.txt。

.PARAMETER Configuration
    发布配置，默认 Release。

.PARAMETER Runtime
    目标 RID，默认 win-x64。

.PARAMETER Aot
    是否额外尝试 NativeAOT 发布。
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$Aot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot "src/DataSurf/DataSurf.csproj"
$publishRoot = Join-Path $repoRoot "artifacts/perf/publish"
New-Item -ItemType Directory -Force -Path $publishRoot | Out-Null

$manifest = Join-Path $publishRoot "publish-manifest.txt"
$manifestLines = New-Object System.Collections.Generic.List[string]

function Add-Manifest([string]$line) {
    $manifestLines.Add($line)
    Write-Host "[pack] $line"
}

function Write-FileManifest([string]$label, [string]$dir) {
    if (-not (Test-Path $dir)) { return }
    Add-Manifest ""
    Add-Manifest "== $label =="
    $files = Get-ChildItem $dir -Recurse -File
    $totalBytes = 0L
    foreach ($file in $files) {
        $bytes = $file.Length
        $totalBytes += $bytes
        $rel = $file.FullName.Substring($dir.Length).TrimStart('\', '/')
        Add-Manifest ("  {0,12:N0} B  {1,8:N2} MB  {2}" -f $bytes, ($bytes / 1MB), $rel)
    }
    Add-Manifest ("  TOTAL {0:N0} B  {1:N2} MB  ({2} files)" -f $totalBytes, ($totalBytes / 1MB), $files.Count)
}

# 1. 单文件自包含（非 AOT）。
$singleDir = Join-Path $publishRoot "single-file"
if (Test-Path $singleDir) { Remove-Item $singleDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $singleDir | Out-Null

Add-Manifest "publish single-file: $Configuration $Runtime self-contained"
dotnet publish $project -c $Configuration -r $Runtime `
    -p:PublishSingleFile=true --self-contained true `
    -p:PublishAot=false -p:IncludeSqlServerInAot=false `
    -o $singleDir --nologo -v q
if ($LASTEXITCODE -ne 0) {
    Add-Manifest "SINGLE-FILE PUBLISH FAILED exit=$LASTEXITCODE"
    $manifestLines | Set-Content -LiteralPath $manifest -Encoding UTF8
    exit 3
}

$zipPath = Join-Path $publishRoot "DataSurf-$Runtime-singlefile.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $singleDir "*") -DestinationPath $zipPath
$zipBytes = (Get-Item $zipPath).Length
Write-FileManifest "single-file 目录" $singleDir
Add-Manifest ("  ZIP {0:N0} B  {1:N2} MB  {2}" -f $zipBytes, ($zipBytes / 1MB), (Split-Path $zipPath -Leaf))

# 2. 可选 NativeAOT：先探测 C++ 工具链。
if ($Aot) {
    $link = Get-Command link.exe -ErrorAction SilentlyContinue
    $cl = Get-Command cl.exe -ErrorAction SilentlyContinue
    if (-not $link -or -not $cl) {
        Add-Manifest ""
        Add-Manifest "== NativeAOT =="
        Add-Manifest "  SKIPPED: 未找到 MSVC C++ 工具链（link.exe/cl.exe），本机不具备 NativeAOT 链接条件；仅出单文件版。"
    }
    else {
        $aotDir = Join-Path $publishRoot "native-aot"
        if (Test-Path $aotDir) { Remove-Item $aotDir -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $aotDir | Out-Null
        Add-Manifest "publish native-aot: $Configuration $Runtime"
        dotnet publish $project -c $Configuration -r $Runtime `
            -p:PublishAot=true --self-contained true `
            -p:IncludeSqlServerInAot=false `
            -o $aotDir --nologo -v q
        if ($LASTEXITCODE -ne 0) {
            Add-Manifest "  NATIVE-AOT PUBLISH FAILED exit=$LASTEXITCODE（单文件包不受影响）"
        }
        else {
            Write-FileManifest "native-aot 目录" $aotDir
        }
    }
}

$manifestLines | Set-Content -LiteralPath $manifest -Encoding UTF8
Write-Host "[pack] manifest: $manifest"
exit 0
