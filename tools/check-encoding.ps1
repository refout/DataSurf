<#
.SYNOPSIS
    仓库编码 / BOM / 非 UTF-8 校验门禁。

.DESCRIPTION
    只对受管文本文件做机械判定，不判断业务内容：
      - NON_UTF8          文本无法按 UTF-8 严格解码；
      - BOM_UNEXPECTED    非 ps1 文本首行带 UTF-8 BOM（EF BB BF）；
      - PS1_MISSING_BOM   ps1 含非 ASCII 却无 BOM（Windows PowerShell 5.1 会 ParserError）；
      - PS1_BOM_UNEXPECTED  ps1 纯 ASCII 却带 BOM（纯 ASCII 不需要 BOM）。

    排除范围：artifacts/、logs/ 证据与运行产物；二进制扩展名（png/ico/zip/...）
    不参与编码校验，其二进制判定见 .gitattributes。

    退出码：存在违规返回 1，否则 0。CI 阻断位据此判定。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（Summary + Hits 数组），供 CI 复用。

.PARAMETER Fix
    就地修复：去掉文本文件多余 BOM；给含非 ASCII 的 ps1 补 BOM；纯 ASCII ps1 去 BOM。
    不带此开关时只读扫描，不写盘。修复后会复扫，退出码按复扫结果判定。

.PARAMETER ReportPath
    把违规清单（路径 / 类型 / 说明 / 修复命令）写到指定文件。

.EXAMPLE
    pwsh tools/check-encoding.ps1
    pwsh tools/check-encoding.ps1 -Json
    pwsh tools/check-encoding.ps1 -Fix
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json,
    [switch]$Fix,
    [string]$ReportPath
)

$ErrorActionPreference = 'Stop'

# 排除前缀（证据产物 / 运行日志，历史 BOM 不纳入门禁追改）。
$excludedPrefixes = @('artifacts/', 'logs/')

# 二进制扩展名：不做编码校验（.gitattributes 标 binary）。
$binaryExtensions = @(
    '.png', '.ico', '.icns', '.jpg', '.jpeg', '.gif', '.zip', '.xlsx',
    '.db', '.dll', '.exe', '.pdf', '.woff', '.woff2', '.ttf', '.otf'
)

# 纳入编码校验的文本扩展名。
$textExtensions = @(
    '.cs', '.ps1', '.md', '.json', '.yml', '.yaml', '.xml', '.props',
    '.targets', '.csproj', '.slnx', '.resx', '.axaml', '.xaml', '.sql',
    '.txt', '.csv', '.config'
)

$utf8Strict = New-Object System.Text.UTF8Encoding($false, $true)
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Test-Bom([byte[]]$bytes) {
    return $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
}

function Test-NonAscii([byte[]]$bytes) {
    foreach ($b in $bytes) { if ($b -gt 127) { return $true } }
    return $false
}

$detailMap = @{
    'NON_UTF8'           = '文件不是合法 UTF-8 编码；请另存为 UTF-8。'
    'BOM_UNEXPECTED'     = '文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。'
    'PS1_MISSING_BOM'    = '含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。'
    'PS1_BOM_UNEXPECTED' = '纯 ASCII 的 ps1 不需要 BOM，请去除前导 EF BB BF。'
}

$fixHintMap = @{
    'NON_UTF8'           = '在编辑器中以 UTF-8 无 BOM 另存；NON_UTF8 需人工确认源编码后再转，脚本不自动转换。'
    'BOM_UNEXPECTED'     = '运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。'
    'PS1_MISSING_BOM'    = '运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。'
    'PS1_BOM_UNEXPECTED' = '运行 pwsh tools/check-encoding.ps1 -Fix 去除纯 ASCII ps1 的 BOM。'
}

function Get-Hits {
    param([string]$Root)

    $found = [System.Collections.Generic.List[object]]::new()
    $tracked = & git -C $Root ls-files

    foreach ($rel in $tracked) {
        $rel = $rel -replace '\\', '/'
        $excluded = $false
        foreach ($prefix in $excludedPrefixes) {
            if ($rel.StartsWith($prefix)) { $excluded = $true; break }
        }
        if ($excluded) { continue }

        $ext = [System.IO.Path]::GetExtension($rel).ToLowerInvariant()
        if ($binaryExtensions -contains $ext) { continue }
        if ($textExtensions -notcontains $ext) { continue }

        $full = Join-Path $Root ($rel -replace '/', '\')
        if (-not (Test-Path -LiteralPath $full)) { continue }

        $bytes = [System.IO.File]::ReadAllBytes($full)
        $hasBom = Test-Bom $bytes
        $nonAscii = Test-NonAscii $bytes
        $issues = [System.Collections.Generic.List[string]]::new()

        # 1. 非 UTF-8 严格解码（先去 BOM 再解码，避免 BOM 字节干扰判定）。
        $decodeBytes = $bytes
        if ($hasBom) { $decodeBytes = $bytes[3..($bytes.Length - 1)] }
        try {
            [void]$utf8Strict.GetString($decodeBytes)
        } catch {
            $issues.Add('NON_UTF8')
        }

        # 2. BOM 规则按扩展名分流。
        if ($ext -eq '.ps1') {
            if ($nonAscii -and -not $hasBom) { $issues.Add('PS1_MISSING_BOM') }
            if (-not $nonAscii -and $hasBom) { $issues.Add('PS1_BOM_UNEXPECTED') }
        } else {
            if ($hasBom) { $issues.Add('BOM_UNEXPECTED') }
        }

        foreach ($issue in $issues) {
            $found.Add([pscustomobject]@{
                File    = $rel
                Type    = $issue
                Detail  = $detailMap[$issue]
                FixHint = $fixHintMap[$issue]
            })
        }
    }

    return $found
}

function Invoke-Fix {
    param([object[]]$Hits, [string]$Root)

    foreach ($hit in $Hits) {
        $full = Join-Path $Root ($hit.File -replace '/', '\')
        $bytes = [System.IO.File]::ReadAllBytes($full)
        $hasBom = Test-Bom $bytes
        $nonAscii = Test-NonAscii $bytes

        switch ($hit.Type) {
            'BOM_UNEXPECTED' {
                if ($hasBom) {
                    [System.IO.File]::WriteAllBytes($full, $bytes[3..($bytes.Length - 1)])
                }
            }
            'PS1_BOM_UNEXPECTED' {
                if ($hasBom) {
                    [System.IO.File]::WriteAllBytes($full, $bytes[3..($bytes.Length - 1)])
                }
            }
            'PS1_MISSING_BOM' {
                if (-not $hasBom -and $nonAscii) {
                    $newBytes = [System.Collections.Generic.List[byte]]::new()
                    $newBytes.AddRange([byte[]](0xEF, 0xBB, 0xBF))
                    $newBytes.AddRange($bytes)
                    [System.IO.File]::WriteAllBytes($full, $newBytes.ToArray())
                }
            }
            'NON_UTF8' {
                # 非 UTF-8 无法机械判定源编码，不自动转换，留给人工确认。
            }
        }
    }
}

$repoFull = (Resolve-Path $RepoPath).Path
$hits = Get-Hits -Root $repoFull

if ($Fix -and $hits.Count -gt 0) {
    Invoke-Fix -Hits $hits -Root $repoFull
    # 复扫：退出码与输出按修复后的最终状态判定。
    $hits = Get-Hits -Root $repoFull
}

$byType = @($hits | Group-Object Type | ForEach-Object {
    [pscustomobject]@{ Type = $_.Name; Count = $_.Count }
})
$summary = [pscustomobject]@{
    TotalHits = $hits.Count
    ByType    = $byType
}

if ($ReportPath) {
    $reportLines = [System.Collections.Generic.List[string]]::new()
    $reportLines.Add("# 编码校验违规清单（check-encoding.ps1）")
    $reportLines.Add("")
    $reportLines.Add("总计 $($hits.Count) 条。")
    $reportLines.Add("")
    $reportLines.Add("| 文件 | 类型 | 说明 | 修复命令 |")
    $reportLines.Add("| --- | --- | --- | --- |")
    foreach ($hit in $hits) {
        $reportLines.Add("| $($hit.File) | $($hit.Type) | $($hit.Detail) | $($hit.FixHint) |")
    }
    [System.IO.File]::WriteAllLines($ReportPath, $reportLines, $utf8NoBom)
}

if ($Json) {
    $payload = [pscustomobject]@{ Summary = $summary; Hits = @($hits) }
    $payload | ConvertTo-Json -Depth 6
} else {
    Write-Host "编码校验：$($hits.Count) 条违规"
    foreach ($hit in $hits) {
        Write-Host ("  [{0}] {1} - {2}" -f $hit.Type, $hit.File, $hit.Detail)
    }
    if ($ReportPath) { Write-Host "清单已写入：$ReportPath" }
}

if ($hits.Count -gt 0) { exit 1 } else { exit 0 }
