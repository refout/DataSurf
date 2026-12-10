<#
.SYNOPSIS
    扫描源码注释里的禁止项：裸 TODO、无度量模糊词、被注释掉的死代码、缺单位的数字（仅提示）。

.DESCRIPTION
    只读扫描，不改任何文件；默认退出码恒为 0（报告类门禁，不阻断构建）。
    命中输出格式：文件:行: [类别] 命中词: 原文

    判据说明：
    - 裸 TODO：`TODO` 后未跟 `(负责人)`，即不符合 `TODO(name): 条件 + issue` 口径。
    - 模糊词：大量 / 较快 / 适当 / 若干 / 一定程度 等无度量表述。
    - 死代码：连续 `//` 注释行里出现 `;`、`{`、`}`、`=`、`return` 等代码特征；
      注释本来就是说明文字，命中后需人工复核，不自动判错。
    - 缺单位数字：仅提示可见性。适用范围仅限视觉常量、超时、阈值、上限；
      普通算术常量不要求带单位。颜色 / 行高 / 浮层宽度必须写来源。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（汇总 + 命中数组），供 CI 与报告复用。

.EXAMPLE
    pwsh tools/scan-comment-banned.ps1
    pwsh tools/scan-comment-banned.ps1 -Json
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'

$fuzzyTerms = @('大量', '较快', '适当', '若干', '一定程度')
$todoPattern = [regex]'TODO(?!\s*\()'
$deadCodePattern = [regex]';\s*$|\{|\}|=\s*|^\s*(return|if|for|foreach|while|var|private|public|protected|internal)\b'
$numberPattern = [regex]'\d+(?:\.\d+)?'
$unitAfterPattern = [regex]'^\s*(ms|s|秒|分钟|px|pt|%|行|条|个|字节|KB|MB|GB|次|台|列)'
$skipNumberContext = [regex]'^(v\d|§|#|issue|GH-)'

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
        $body = $line.Substring($commentIdx + 2).Trim()

        foreach ($m in $todoPattern.Matches($line)) {
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $lineNo; Category = '裸 TODO'; Term = 'TODO'; Text = $line.Trim()
            })
        }

        foreach ($term in $fuzzyTerms) {
            if ($body.Contains($term)) {
                $hits.Add([pscustomobject]@{
                    File = $rel; Line = $lineNo; Category = '模糊词'; Term = $term; Text = $line.Trim()
                })
            }
        }

        if ($deadCodePattern.IsMatch($body)) {
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $lineNo; Category = '疑似注释掉的死代码'; Term = '代码特征'; Text = $line.Trim()
            })
        }

        foreach ($num in $numberPattern.Matches($body)) {
            $rest = $body.Substring($num.Index + $num.Length)
            if ($unitAfterPattern.IsMatch($rest)) { continue }
            if ($skipNumberContext.IsMatch($body.TrimStart())) { continue }
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $lineNo; Category = '数字缺单位(提示)'; Term = $num.Value; Text = $line.Trim()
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
