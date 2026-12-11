<#
.SYNOPSIS
    仓库编码 / BOM / 非 UTF-8 校验门禁。

.DESCRIPTION
    只对受管文本文件做机械判定，不判断业务内容：
      - NON_UTF8          文本无法按 UTF-8 严格解码；
      - BOM_UNEXPECTED    非 ps1 文本首行带 UTF-8 BOM（EF BB BF）；
      - PS1_MISSING_BOM   ps1 含非 ASCII 却无 BOM（Windows PowerShell 5.1 会 ParserError）；
      - PS1_BOM_UNEXPECTED  ps1 纯 ASCII 却带 BOM（纯 ASCII 不需要 BOM）；
      - CRCRLF            残缺行尾 0D 0D 0A（一枚多余 CR 拼在 CRLF 前）；
      - TRAILING_BLANK_LINES  文件尾 ≥2 个连续行尾序列（多余空行）；
      - EOL_INDEX_NONE    工程文件在索引中行尾判定为 none；
      - EOL_ATTR_BINARY   工程文件 git 属性含 -text（被判为二进制，易整文件翻转）。

    排除范围：artifacts/、logs/ 证据与运行产物；二进制扩展名（png/ico/zip/...）
    不参与编码校验，其二进制判定见 .gitattributes。

    git 行尾判定仅对 *.csproj / *.props / *.targets / *.slnx 执行；当前目录不是
    git 仓库或 git 不可用时，该类检查跳过并打印原因，不静默通过。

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

# 纳入 git 二进制 / 索引行尾判定的工程文件扩展名。
$eolCheckedExtensions = @('.csproj', '.props', '.targets', '.slnx')

$utf8Strict = New-Object System.Text.UTF8Encoding($false, $true)
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Test-Bom([byte[]]$bytes) {
    return $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
}

function Test-NonAscii([byte[]]$bytes) {
    foreach ($b in $bytes) { if ($b -gt 127) { return $true } }
    return $false
}

# 扫描残缺行尾 0D 0D 0A，返回每个序列的首字节偏移。
function Find-CrcrlfOffsets([byte[]]$bytes) {
    $offsets = [System.Collections.Generic.List[int]]::new()
    for ($i = 0; $i -le $bytes.Length - 3; $i++) {
        if ($bytes[$i] -eq 0x0D -and $bytes[$i + 1] -eq 0x0D -and $bytes[$i + 2] -eq 0x0A) {
            $offsets.Add($i)
        }
    }
    return $offsets
}

# 统计文件尾部连续行尾序列个数（CRLF 计 1，裸 LF / 裸 CR 各计 1）。
function Get-TrailingNewlineCount([byte[]]$bytes) {
    $i = $bytes.Length - 1
    $count = 0
    while ($i -ge 0) {
        if ($bytes[$i] -eq 0x0A) {
            if ($i -ge 1 -and $bytes[$i - 1] -eq 0x0D) { $count++; $i -= 2 } else { $count++; $i -= 1 }
        } elseif ($bytes[$i] -eq 0x0D) {
            $count++; $i -= 1
        } else {
            break
        }
    }
    return $count
}

# 解析 git ls-files --eol 单行的 i/ w/ attr/ 三个字段；取不到返回 $null。
function Get-GitEolMarkers([string]$Root, [string]$Rel) {
    $line = (& git -C $Root ls-files --eol -- $Rel) | Select-Object -First 1
    if (-not $line) { return $null }
    $parts = @($line -split '\s+' | Where-Object { $_ })
    if ($parts.Count -lt 3) { return $null }
    $attr = ($parts[2..($parts.Count - 2)] -join ' ')
    return [pscustomobject]@{ Index = $parts[0]; Worktree = $parts[1]; Attr = $attr }
}

$detailMap = @{
    'NON_UTF8'             = '文件不是合法 UTF-8 编码；请另存为 UTF-8。'
    'BOM_UNEXPECTED'       = '文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。'
    'PS1_MISSING_BOM'      = '含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。'
    'PS1_BOM_UNEXPECTED'   = '纯 ASCII 的 ps1 不需要 BOM，请去除前导 EF BB BF。'
    'CRCRLF'               = '残缺行尾 0D 0D 0A：一枚多余 CR 拼在 CRLF 前，需归一化为单一 CRLF 或 LF。'
    'TRAILING_BLANK_LINES' = '文件尾存在 ≥2 个连续行尾序列（多余空行），只应保留单个结尾换行。'
    'EOL_INDEX_NONE'       = '工程文件在索引中行尾判定为 none；需重新 add 并按 .gitattributes 归一化。'
    'EOL_ATTR_BINARY'      = '工程文件 git 属性含 -text（被判为二进制），易导致整文件行尾翻转。'
}

$fixHintMap = @{
    'NON_UTF8'             = '在编辑器中以 UTF-8 无 BOM 另存；NON_UTF8 需人工确认源编码后再转，脚本不自动转换。'
    'BOM_UNEXPECTED'       = '运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。'
    'PS1_MISSING_BOM'      = '运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。'
    'PS1_BOM_UNEXPECTED'   = '运行 pwsh tools/check-encoding.ps1 -Fix 去除纯 ASCII ps1 的 BOM。'
    'CRCRLF'               = '按 .gitattributes 把残缺行尾归一化为单一 CRLF 或 LF，清除多余 CR；提交前复跑本脚本。'
    'TRAILING_BLANK_LINES' = '删除文件尾多余空行，只保留单个结尾换行。'
    'EOL_INDEX_NONE'       = '重新 git add 该文件并按 .gitattributes 归一化索引行尾；必要时 git add --renormalize <path>。'
    'EOL_ATTR_BINARY'      = '核对 .gitattributes 与文件行尾，避免该文件被 -text 判为二进制导致整文件翻转。'
}

function Get-Hits {
    param([string]$Root)

    $found = [System.Collections.Generic.List[object]]::new()
    $tracked = & git -C $Root ls-files

    # git 是否可用 / 是否在仓库内；不可用时跳过 git 行尾判定（不静默通过）。
    $script:GitAvailable = $false
    try {
        $null = & git -C $Root rev-parse --is-inside-work-tree 2>$null
        if ($LASTEXITCODE -eq 0) { $script:GitAvailable = $true }
    } catch {
        $script:GitAvailable = $false
    }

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

        # 3. CRCRLF 残缺行尾（0D 0D 0A），逐条报字节偏移。
        $crcrlfOffsets = Find-CrcrlfOffsets $bytes
        foreach ($off in $crcrlfOffsets) {
            $found.Add([pscustomobject]@{
                File    = $rel
                Type    = 'CRCRLF'
                Detail  = ("残缺行尾 0D 0D 0A，字节偏移 {0}" -f $off)
                FixHint = $fixHintMap['CRCRLF']
            })
        }

        # 4. 文件尾多余空行（≥2 个连续行尾序列）。
        $trailingCount = Get-TrailingNewlineCount $bytes
        if ($trailingCount -ge 2) {
            $found.Add([pscustomobject]@{
                File    = $rel
                Type    = 'TRAILING_BLANK_LINES'
                Detail  = ("文件尾 {0} 个连续行尾序列；只应保留单个结尾换行" -f $trailingCount)
                FixHint = $fixHintMap['TRAILING_BLANK_LINES']
            })
        }

        # 5. git 二进制 / 索引行尾判定（仅工程文件扩展名；git 不可用则跳过）。
        if ($script:GitAvailable -and $eolCheckedExtensions -contains $ext) {
            $markers = Get-GitEolMarkers $Root $rel
            if ($markers) {
                $markerText = "index=$($markers.Index) worktree=$($markers.Worktree) attr=$($markers.Attr)"
                if ($markers.Index -eq 'i/none') {
                    $found.Add([pscustomobject]@{
                        File    = $rel
                        Type    = 'EOL_INDEX_NONE'
                        Detail  = "索引行尾判定为 none；$markerText"
                        FixHint = $fixHintMap['EOL_INDEX_NONE']
                    })
                }
                if ($markers.Attr -match '-text') {
                    $found.Add([pscustomobject]@{
                        File    = $rel
                        Type    = 'EOL_ATTR_BINARY'
                        Detail  = "git 属性含 -text（被判二进制）；$markerText"
                        FixHint = $fixHintMap['EOL_ATTR_BINARY']
                    })
                }
            }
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
$skipNote = if ($script:GitAvailable) { $null } else {
    '跳过 git 行尾判定：当前目录不是 git 仓库或 git 不可用（CRCRLF / 文件尾空行检查仍已执行）。'
}

$summary = [pscustomobject]@{
    TotalHits           = $hits.Count
    ByType              = $byType
    GitEolCheckAvailable = $script:GitAvailable
}

if ($ReportPath) {
    $reportLines = [System.Collections.Generic.List[string]]::new()
    $reportLines.Add("# 编码校验违规清单（check-encoding.ps1）")
    $reportLines.Add("")
    $reportLines.Add("总计 $($hits.Count) 条。")
    $reportLines.Add("")
    if ($skipNote) { $reportLines.Add("> $skipNote") }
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
    if ($skipNote) { Write-Host $skipNote }
    Write-Host "编码校验：$($hits.Count) 条违规"
    foreach ($hit in $hits) {
        Write-Host ("  [{0}] {1} - {2}" -f $hit.Type, $hit.File, $hit.Detail)
    }
    if ($ReportPath) { Write-Host "清单已写入：$ReportPath" }
}

if ($hits.Count -gt 0) { exit 1 } else { exit 0 }
