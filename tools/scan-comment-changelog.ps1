<#
.SYNOPSIS
    扫描注释里的流水账：变更史措辞、日期/工单号、步骤日记、情绪感慨。

.DESCRIPTION
    只读扫描，不改任何文件；默认退出码恒为 0（报告类门禁，不阻断构建）。
    命中输出格式：文件:行: [类别] 命中词: 原文

    命中口径（详见 docs/comment-conventions.md §6）：
    - 变更史：改成 / 改为 / 换成 / 原来是 / 之前 / 后来 / 本次 / 新增了 / 已修复 / 第一版 / v\d+
    - 日期：`2026-12-06`、`2026年12月6日` 这类写法
    - 情绪感慨：踩坑 / tricky / 终于
    步骤日记（先…然后…接着…最后）由评审对照 §6.1 人工判断，脚本不做正则硬判。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（汇总 + 命中数组），供 CI 与报告复用。

.EXAMPLE
    pwsh tools/scan-comment-changelog.ps1
    pwsh tools/scan-comment-changelog.ps1 -Json
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'

$datePatterns = @(
    [regex]'\d{4}-\d{1,2}-\d{1,2}',
    [regex]'\d{4}年\d{1,2}月\d{1,2}日?'
)
$changelogTerms = @('改成', '改为', '换成', '原来是', '之前', '后来', '本次', '新增了', '已修复', '第一版')
$versionPattern = [regex]'\bv\d+\b'
$emotionTerms = @('踩坑', 'tricky', '终于')

$hits = New-Object System.Collections.Generic.List[object]

$csFiles = Get-ChildItem -Path $RepoPath -Recurse -File -Filter *.cs |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }

foreach ($file in $csFiles) {
    $rel = $file.FullName.Substring($RepoPath.Length).TrimStart('\', '/') -replace '\\', '/'
    $lineNo = 0
    foreach ($line in [System.IO.File]::ReadAllLines($file.FullName)) {
        $lineNo++
        $commentIdx = $line.IndexOf('//')
        if ($commentIdx -lt 0) { continue }
        $body = $line.Substring($commentIdx + 2)

        foreach ($pattern in $datePatterns) {
            foreach ($m in $pattern.Matches($body)) {
                $hits.Add([pscustomobject]@{
                    File = $rel; Line = $lineNo; Category = '日期/时间线'; Term = $m.Value; Text = $line.Trim()
                })
            }
        }

        foreach ($term in $changelogTerms) {
            if ($body.Contains($term)) {
                $hits.Add([pscustomobject]@{
                    File = $rel; Line = $lineNo; Category = '变更史措辞'; Term = $term; Text = $line.Trim()
                })
            }
        }

        foreach ($m in $versionPattern.Matches($body)) {
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $lineNo; Category = '版本变更史'; Term = $m.Value; Text = $line.Trim()
            })
        }

        foreach ($term in $emotionTerms) {
            if ($body.ToLowerInvariant().Contains($term.ToLowerInvariant())) {
                $hits.Add([pscustomobject]@{
                    File = $rel; Line = $lineNo; Category = '情绪感慨'; Term = $term; Text = $line.Trim()
                })
            }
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
