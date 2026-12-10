<#
.SYNOPSIS
    扫描桌面工程里硬编码的中文字面量（未走 Ui.T / resx 资源）。

.DESCRIPTION
    只读扫描，不改任何文件；默认退出码恒为 0（报告类门禁，不阻断构建）。
    命中输出格式：文件:行: 命中词: 原文

    扫描范围：`src/DataSurf.Desktop/**/*.cs`。
    白名单：
    - `Ui.T(...)` 调用的参数（先把 `Ui.T("...")` 片段剔除再扫）；
    - `Localization` 目录下的文件；
    - 测试 / 自检文件（文件名含 Test 或 SelfCheck）。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（汇总 + 命中数组），供 CI 与报告复用。

.EXAMPLE
    pwsh tools/scan-ui-hardcoded-zh.ps1
    pwsh tools/scan-ui-hardcoded-zh.ps1 -Json
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'

$desktopDir = Join-Path $RepoPath 'src/DataSurf.Desktop'
$literalPattern = [regex]'"[^"]*[一-鿿][^"]*"'
$uiCallPattern = [regex]'Ui\.T\(\s*"[^"]*"'

$hits = New-Object System.Collections.Generic.List[object]

if (-not (Test-Path $desktopDir)) {
    if ($Json) {
        [pscustomobject]@{ RepoPath = $RepoPath; ScannedFiles = 0; HitCount = 0; Hits = @() } | ConvertTo-Json
    }
    return
}

$csFiles = Get-ChildItem $desktopDir -Recurse -File -Filter *.cs |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }

foreach ($file in $csFiles) {
    $rel = $file.FullName.Substring($RepoPath.Length).TrimStart('\', '/') -replace '\\', '/'
    if ($file.FullName -match '\\Localization\\') { continue }
    if ($file.Name -match '(Test|SelfCheck)') { continue }

    $lineNo = 0
    foreach ($line in [System.IO.File]::ReadAllLines($file.FullName)) {
        $lineNo++
        $trimmed = $line.TrimStart()
        if ($trimmed.StartsWith('//') -or $trimmed.StartsWith('///')) { continue }

        # 剔除 Ui.T("...") 调用参数，避免把已走资源的文案误报为硬编码。
        $lineClean = $uiCallPattern.Replace($line, '')

        foreach ($m in $literalPattern.Matches($lineClean)) {
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $lineNo; Category = '硬编码中文字面量'; Term = $m.Value; Text = $line.Trim()
            })
        }
    }
}

if ($Json) {
    [pscustomobject]@{
        RepoPath = $RepoPath
        ScannedFiles = $csFiles.Count
        HitCount = $hits.Count
        Hits = $hits
    } | ConvertTo-Json -Depth 6
}
else {
    foreach ($hit in $hits) {
        Write-Output ("{0}:{1}: [{2}] {3}: {4}" -f $hit.File, $hit.Line, $hit.Category, $hit.Term, $hit.Text)
    }
    Write-Output ("=== 命中 {0} 条，扫描 {1} 个 .cs 文件 ===" -f $hits.Count, $csFiles.Count)
}
