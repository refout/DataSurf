<#
.SYNOPSIS
    扫描空 `catch` 块：catch 体为空，或只有注释、没有任何处理逻辑。

.DESCRIPTION
    只读扫描，不改任何文件；默认退出码恒为 0（报告类门禁，不阻断构建）。
    命中输出格式：文件:行: [类别] 命中词: 原文

    判定：去掉行注释、块注释与空白后，catch 体内没有可执行语句即命中。
    吞异常必须有日志 / 重抛 / 用户提示；静默空 catch 会掩盖失败。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（汇总 + 命中数组），供 CI 与报告复用。

.EXAMPLE
    pwsh tools/scan-empty-catch.ps1
    pwsh tools/scan-empty-catch.ps1 -Json
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'

$catchPattern = [regex]'catch\s*(?:\([^)]*\))?'
$hits = New-Object System.Collections.Generic.List[object]

$csFiles = Get-ChildItem -Path $RepoPath -Recurse -File -Filter *.cs |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }

foreach ($file in $csFiles) {
    $rel = $file.FullName.Substring($RepoPath.Length).TrimStart('\', '/') -replace '\\', '/'
    $text = [System.IO.File]::ReadAllText($file.FullName)

    foreach ($match in $catchPattern.Matches($text)) {
        $braceOpen = $text.IndexOf('{', $match.Index + $match.Length)
        if ($braceOpen -lt 0) { continue }

        $depth = 0
        $braceClose = -1
        for ($i = $braceOpen; $i -lt $text.Length; $i++) {
            if ($text[$i] -eq '{') { $depth++ }
            elseif ($text[$i] -eq '}') {
                $depth--
                if ($depth -eq 0) { $braceClose = $i; break }
            }
        }
        if ($braceClose -lt 0) { continue }

        $body = $text.Substring($braceOpen + 1, $braceClose - $braceOpen - 1)
        $body = [regex]::Replace($body, '//.*', '')
        $body = [regex]::Replace($body, '/\*.*?\*/', '')
        if (-not [string]::IsNullOrWhiteSpace($body)) { continue }

        $lineNo = ($text.Substring(0, $match.Index) -split "`n").Count
        $lineText = ($text.Substring($match.Index, [Math]::Min(60, $text.Length - $match.Index)) -split "`n")[0]
        $hits.Add([pscustomobject]@{
            File = $rel; Line = $lineNo; Category = '空 catch'; Term = 'catch {}'; Text = $lineText.Trim()
        })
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
