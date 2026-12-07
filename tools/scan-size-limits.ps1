<#
.SYNOPSIS
    扫描文件 / 类型 / 方法 / 参数规模，输出超限清单与 Top 20 行数分布。

.DESCRIPTION
    只读扫描，不改任何文件；默认退出码恒为 0（报告类门禁，不阻断构建）。

    硬门槛口径（详见 docs/code-layout.md §4、§6）：
    - 单文件：新文件硬限 600 行（>600 标「新文件超限」）；存量宽限 1000 行（>1000 标「存量超限必拆」），两类在报告里分开列。
    - 单类型 > 1500 行。
    - 单方法 > 60 行；`Build*` 前缀方法放宽到 100 行。
    - 参数 > 5 个要求聚成参数对象（`Choice`/`Check` 这类构造助手豁免由评审判断，脚本只计数）。
    - 分部数 > 8 只是审计信号，本脚本不设门槛。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（汇总 + 命中数组 + Top 20 分布），供 CI 与报告复用。

.EXAMPLE
    pwsh tools/scan-size-limits.ps1
    pwsh tools/scan-size-limits.ps1 -Json
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'

$fileLimitNew = 600
$fileLimitLegacy = 1000
$typeLimit = 1500
$methodLimit = 60
$methodLimitBuild = 100
$parameterLimit = 5

$typePattern = [regex]'^\s*(?:public|internal|private|protected)\s+(?:static\s+|sealed\s+|abstract\s+|partial\s+|readonly\s+)*(?:class|struct|interface|record|enum)\s+(\w+)'
$methodPattern = [regex]'^\s*(?:\[.*\]\s*)?(?:public|private|protected|internal|static|virtual|override|async|sealed|abstract|extern|new|unsafe|partial\s+)*[\w<>,\[\]\.?\s]+\s+(\w+)\s*\(([^)]*)\)'

$hits = New-Object System.Collections.Generic.List[object]
$fileStats = New-Object System.Collections.Generic.List[object]

$csFiles = Get-ChildItem -Path $RepoPath -Recurse -File -Filter *.cs |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }

foreach ($file in $csFiles) {
    $rel = $file.FullName.Substring($RepoPath.Length).TrimStart('\', '/') -replace '\\', '/'
    $lines = [System.IO.File]::ReadAllLines($file.FullName)
    $lineCount = $lines.Count
    $fileStats.Add([pscustomobject]@{ File = $rel; Lines = $lineCount })

    if ($lineCount -gt $fileLimitLegacy) {
        $hits.Add([pscustomobject]@{
            File = $rel; Line = 1; Category = '文件存量超限必拆'; Term = "${lineCount} 行"; Text = "超过存量宽限 ${fileLimitLegacy} 行"
        })
    }
    elseif ($lineCount -gt $fileLimitNew) {
        $hits.Add([pscustomobject]@{
            File = $rel; Line = 1; Category = '文件新文件超限'; Term = "${lineCount} 行"; Text = "超过新文件硬限 ${fileLimitNew} 行"
        })
    }

    # 类型跨度：从本类型声明行到下一个顶层类型声明行。
    $typeStarts = @()
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($typePattern.IsMatch($lines[$i])) { $typeStarts += $i }
    }
    for ($t = 0; $t -lt $typeStarts.Count; $t++) {
        $start = $typeStarts[$t]
        $end = if ($t + 1 -lt $typeStarts.Count) { $typeStarts[$t + 1] - 1 } else { $lines.Count - 1 }
        $typeLen = $end - $start + 1
        if ($typeLen -gt $typeLimit) {
            $typeName = $typePattern.Match($lines[$start]).Groups[1].Value
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $start + 1; Category = '类型过长'; Term = "${typeLen} 行"; Text = "类型 $typeName 超过 ${typeLimit} 行"
            })
        }
    }

    # 方法：签名行后做花括号配对，算方法体行数与参数个数。
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $methodMatch = $methodPattern.Match($lines[$i])
        if (-not $methodMatch.Success) { continue }

        $name = $methodMatch.Groups[1].Value
        $rawParams = $methodMatch.Groups[2].Value
        $paramCount = 0
        if (-not [string]::IsNullOrWhiteSpace($rawParams)) {
            $paramCount = ($rawParams -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }).Count
        }
        if ($paramCount -gt $parameterLimit) {
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $i + 1; Category = '参数过多'; Term = "${paramCount} 个参数"; Text = "$name 参数超过 ${parameterLimit} 个"
            })
        }

        $braceOpen = -1
        for ($j = $i; $j -lt [Math]::Min($i + 5, $lines.Count); $j++) {
            $idx = $lines[$j].IndexOf('{')
            if ($idx -ge 0) { $braceOpen = $idx; break }
            if ($lines[$j].TrimEnd().EndsWith(';')) { break }
        }
        if ($braceOpen -lt 0) { continue }

        $text = [System.IO.File]::ReadAllText($file.FullName)
        $charPos = 0
        for ($k = 0; $k -lt $i; $k++) { $charPos += $lines[$k].Length + 1 }
        $openChar = $charPos + $braceOpen

        $depth = 0
        $closeChar = -1
        for ($c = $openChar; $c -lt $text.Length; $c++) {
            if ($text[$c] -eq '{') { $depth++ }
            elseif ($text[$c] -eq '}') {
                $depth--
                if ($depth -eq 0) { $closeChar = $c; break }
            }
        }
        if ($closeChar -lt 0) { continue }

        $startLine = $i + 1
        $endLine = ($text.Substring(0, $closeChar) -split "`n").Count
        $methodLen = $endLine - $startLine + 1
        $limit = if ($name.StartsWith('Build')) { $methodLimitBuild } else { $methodLimit }
        if ($methodLen -gt $limit) {
            $hits.Add([pscustomobject]@{
                File = $rel; Line = $startLine; Category = '方法过长'; Term = "${methodLen} 行"; Text = "$name 超过 ${limit} 行"
            })
        }
    }
}

$topFiles = $fileStats | Sort-Object Lines -Descending | Select-Object -First 20

if ($Json) {
    [pscustomobject]@{
        RepoPath = $RepoPath
        ScannedFiles = $csFiles.Count
        HitCount = $hits.Count
        Counts = [pscustomobject]@{
            FileOver600 = @($hits | Where-Object Category -eq '文件新文件超限').Count
            FileOver1000 = @($hits | Where-Object Category -eq '文件存量超限必拆').Count
            TypeOver1500 = @($hits | Where-Object Category -eq '类型过长').Count
            MethodOverLimit = @($hits | Where-Object Category -eq '方法过长').Count
            ParameterOverLimit = @($hits | Where-Object Category -eq '参数过多').Count
        }
        Hits = $hits
        TopFiles = $topFiles
    } | ConvertTo-Json -Depth 6
}
else {
    foreach ($hit in $hits) {
        Write-Output ("{0}:{1}: [{2}] {3}: {4}" -f $hit.File, $hit.Line, $hit.Category, $hit.Term, $hit.Text)
    }
    Write-Output ''
    Write-Output '=== Top 20 文件行数分布 ==='
    $topFiles | ForEach-Object { Write-Output ("{0,6}  {1}" -f $_.Lines, $_.File) }
    Write-Output ("=== 命中 {0} 条，扫描 {1} 个 .cs 文件 ===" -f $hits.Count, $csFiles.Count)
}
