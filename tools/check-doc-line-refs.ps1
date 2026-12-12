<#
.SYNOPSIS
    docs/**/*.md 中「文件:行号」引用全量核对守卫。

.DESCRIPTION
    抽取现行文档内 file:line / file:line-line 形态引用，逐条解析目标文件并判定：

      Present      文件存在且起始行号在文件行数范围内（机器校验；语义对齐以人工台账为准）
      OutOfRange   文件存在但起始行号超出文件行数（代码已移动 / 行号漂移）
      MissingFile 目标文件在现行仓库定位不到（改名 / 删除 / 路径写错）
      Ambiguous   裸文件名命中多个现行文件，无法唯一解析
      Uncommitted 目标位于未入库产物 artifacts/，属历史快照引用，不参与漂移判定
      Archived     引用位于 docs/archive/ 历史快照，按既有口径不改，不参与漂移判定

    接入 CI 阻断口径（-Strict）：非 Archived 的漂移项（OutOfRange / MissingFile /
    Ambiguous）分两类——登记在基线内的历史存量计入 Baseline 计数（可见、不阻断）；
    不在基线内的新漂移判 NewDrift，返回 1。基线只允许随存量清理收紧，不允许为
    掩盖新漂移而扩充；-UpdateBaseline 才会重写基线文件。

    退出码：
      0  无非基线新漂移（非 Strict 模式下无论结果都返回 0）
      1  Strict 模式下存在基线外新漂移，或实际漂移数超过基线条目数

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（Summary + Hits 数组），供 CI 复用。

.PARAMETER ReportPath
    把明细清单写到指定 markdown 文件。

.PARAMETER Strict
    基线外新漂移非零时返回 1；默认关闭，仅报告。

.PARAMETER Baseline
    基线 JSON 路径，默认 tools/doc-line-refs-baseline.json。

.PARAMETER UpdateBaseline
    把当前全部漂移项重写进基线文件后退出 0；CI 不得带此开关。

.EXAMPLE
    pwsh tools/check-doc-line-refs.ps1
    pwsh tools/check-doc-line-refs.ps1 -Strict
    pwsh tools/check-doc-line-refs.ps1 -Json
    pwsh tools/check-doc-line-refs.ps1 -ReportPath docs/p34-line-refs-report.md
    pwsh tools/check-doc-line-refs.ps1 -UpdateBaseline
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json,
    [string]$ReportPath,
    [switch]$Strict,
    [string]$Baseline,
    [switch]$UpdateBaseline
)

$ErrorActionPreference = 'Stop'

# 缩写前缀 -> 工程目录（相对 RepoPath/src），与 docs/p34-path-audit.md 口径一致。
$prefixMap = [ordered]@{
    'Core'         = 'DataSurf.Core'
    'Abstractions' = 'DataSurf.Abstractions'
    'Providers'    = 'Providers'
    'SelfChecks'   = 'DataSurf.Desktop.SelfChecks'
    'Grid'         = 'DataSurf.Grid'
    'Schema'       = 'DataSurf.Desktop/Schema'
    'Shell'        = 'DataSurf.Desktop/Shell'
    'Connections'  = 'DataSurf.Desktop/Connections'
    'Workspace'    = 'DataSurf.Workspace'
    'Editors'      = 'DataSurf.Desktop/Editors'
    'Agent'        = 'DataSurf.Agent'
    'Editor'       = 'DataSurf.Editor'
    'Sql.Structure'= 'DataSurf.Sql.Structure'
}

$srcRoot = Join-Path $RepoPath 'src'
$testRoot = Join-Path $RepoPath 'tests'
$docsRoot = Join-Path $RepoPath 'docs'

# 源码文件索引：basename -> 相对路径列表。
$nameIndex = @{}
$codeFiles = Get-ChildItem $srcRoot, $testRoot -Recurse -File -Include *.cs, *.xaml -ErrorAction SilentlyContinue
foreach ($cf in $codeFiles) {
    $bn = $cf.Name
    $rel = ($cf.FullName.Substring($RepoPath.Length).TrimStart('\', '/')) -replace '\\', '/'
    if (-not $nameIndex.ContainsKey($bn)) {
        $nameIndex[$bn] = New-Object System.Collections.Generic.List[string]
    }
    $nameIndex[$bn].Add($rel)
}

# 文档文件索引（含 archive）：basename -> 相对路径列表。
$mdIndex = @{}
$mdFiles = Get-ChildItem $docsRoot -Recurse -File -Filter *.md -ErrorAction SilentlyContinue
foreach ($mf in $mdFiles) {
    $bn = $mf.Name
    $rel = ($mf.FullName.Substring($RepoPath.Length).TrimStart('\', '/')) -replace '\\', '/'
    if (-not $mdIndex.ContainsKey($bn)) {
        $mdIndex[$bn] = New-Object System.Collections.Generic.List[string]
    }
    $mdIndex[$bn].Add($rel)
}

# 未入库产物（artifacts/）索引：这些路径不进版本库，引用属历史快照，单列 Uncommitted。
$artRoot = Join-Path $RepoPath 'artifacts'
$artMdIndex = @{}
$artFiles = Get-ChildItem $artRoot -Recurse -File -Filter *.md -ErrorAction SilentlyContinue
foreach ($af in $artFiles) {
    $bn = $af.Name
    $rel = ($af.FullName.Substring($RepoPath.Length).TrimStart('\', '/')) -replace '\\', '/'
    if (-not $artMdIndex.ContainsKey($bn)) {
        $artMdIndex[$bn] = New-Object System.Collections.Generic.List[string]
    }
    $artMdIndex[$bn].Add($rel)
}

$refRx = [regex]'(?<file>[A-Za-z0-9_./\\\-]+\.(?:cs|md|xaml|json|ps1|sql)):(?<start>\d+)(?:-(?<end>\d+))?'

function Resolve-Target([string]$file) {
    $norm = $file -replace '\\', '/'

    # 文档互引：先按完整路径定位，再按 basename 在 docs/ 与未入库产物 artifacts/ 检索。
    if ($norm -match '\.md$') {
        $bn = Split-Path $norm -Leaf
        if (Test-Path (Join-Path $RepoPath $norm)) {
            $status = if ($norm -like 'artifacts/*') { 'Uncommitted' } else { 'Present' }
            return @{ Status = $status; RelPath = $norm }
        }
        if ($mdIndex.ContainsKey($bn)) {
            $cand = $mdIndex[$bn]
            if ($cand.Count -eq 1) { return @{ Status = 'Present'; RelPath = $cand[0] } }
            return @{ Status = 'Ambiguous'; RelPath = ($cand -join '; ') }
        }
        if ($artMdIndex.ContainsKey($bn)) {
            $cand = $artMdIndex[$bn]
            return @{ Status = 'Uncommitted'; RelPath = ($cand -join '; ') }
        }
        return @{ Status = 'MissingFile'; RelPath = $norm }
    }

    # 完整路径优先：显式 src/tests 路径或前缀映射补全后，先按唯一完整路径定位；
    # 命中即唯一返回，不再叠加 basename 同名索引，避免同分片多文件被误判 Ambiguous。
    $explicit = $null
    if ($norm -like 'src/*' -or $norm -like 'tests/*') {
        $explicit = $norm
    }
    else {
        $seg = $norm.Split('/')[0]
        if ($prefixMap.Contains($seg)) {
            $tail = $norm.Substring($seg.Length).TrimStart('/')
            $explicit = "src/$($prefixMap[$seg])/$tail"
        }
    }
    if ($explicit -and (Test-Path (Join-Path $RepoPath $explicit))) {
        return @{ Status = 'Present'; RelPath = $explicit }
    }

    # 完整路径定位不到，才退 basename 索引（短名简写场景）。
    $bn = Split-Path $norm -Leaf
    if ($nameIndex.ContainsKey($bn)) {
        $cand = @($nameIndex[$bn] | Where-Object { Test-Path (Join-Path $RepoPath $_) } | Select-Object -Unique)
        if ($cand.Count -eq 1) { return @{ Status = 'Present'; RelPath = $cand[0] } }
        if ($cand.Count -gt 1) { return @{ Status = 'Ambiguous'; RelPath = ($cand -join '; ') } }
    }
    return @{ Status = 'MissingFile'; RelPath = $norm }
}

$hits = New-Object System.Collections.Generic.List[object]

foreach ($md in $mdFiles) {
    $relDoc = ($md.FullName.Substring($RepoPath.Length).TrimStart('\', '/')) -replace '\\', '/'
    $isArchive = $relDoc -like 'docs/archive/*'
    $lines = Get-Content -LiteralPath $md.FullName -Encoding UTF8
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $lineNo = $i + 1
        foreach ($m in $refRx.Matches($lines[$i])) {
            $file = $m.Groups['file'].Value
            $start = [int]$m.Groups['start'].Value
            $endGroup = $m.Groups['end']
            $end = if ($endGroup.Success) { [int]$endGroup.Value } else { $start }

            $resolved = Resolve-Target $file
            $status = $resolved.Status
            $relPath = $resolved.RelPath
            $snippet = ''
            $lineCount = 0

            if ($status -eq 'Present' -or $status -eq 'Uncommitted') {
                $abs = Join-Path $RepoPath $relPath
                $targetLines = Get-Content -LiteralPath $abs -Encoding UTF8
                $lineCount = $targetLines.Count
                if ($start -gt $lineCount) {
                    if ($status -eq 'Present') { $status = 'OutOfRange' }
                }
                else {
                    $snippet = ($targetLines[$start - 1] -replace '\s+', ' ').Trim()
                    if ($snippet.Length -gt 60) { $snippet = $snippet.Substring(0, 60) }
                }
            }

            if ($isArchive) { $status = 'Archived' }

            $hits.Add([pscustomobject]@{
                Doc        = $relDoc
                DocLine    = $lineNo
                Reference  = $m.Value
                Target     = $relPath
                Start      = $start
                End        = $end
                Status     = $status
                LineCount  = $lineCount
                Snippet    = $snippet
            })
        }
    }
}

# 漂移状态集合：机器判定为漂移、需纳入基线 / 阻断判定。
$driftStatus = @('OutOfRange', 'MissingFile', 'Ambiguous')

# 基线路径与条目 key 集合（Doc|DocLine|Reference）。
if (-not $Baseline) {
    $Baseline = Join-Path $PSScriptRoot 'doc-line-refs-baseline.json'
}
$baselineKeys = @{}
if (-not $UpdateBaseline -and (Test-Path -LiteralPath $Baseline)) {
    $baselineDoc = Get-Content -LiteralPath $Baseline -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($baselineDoc.entries) {
        foreach ($e in $baselineDoc.entries) {
            $baselineKeys[('{0}|{1}|{2}' -f $e.doc, $e.docLine, $e.reference)] = $true
        }
    }
}
$baselineCount = $baselineKeys.Count

# 标注每条命中是否属于基线内存量。
foreach ($h in $hits) {
    $isDrift = $driftStatus -contains $h.Status
    $key = ('{0}|{1}|{2}' -f $h.Doc, $h.DocLine, $h.Reference)
    $h | Add-Member -NotePropertyName InBaseline -NotePropertyValue ($isDrift -and $baselineKeys.ContainsKey($key))
}

$driftHits    = @($hits | Where-Object { $driftStatus -contains $_.Status })
$baselineHits = @($driftHits | Where-Object { $_.InBaseline })
$newDriftHits = @($driftHits | Where-Object { -not $_.InBaseline })

$summary = [ordered]@{
    Total       = $hits.Count
    Present     = @($hits | Where-Object { $_.Status -eq 'Present' }).Count
    OutOfRange  = @($hits | Where-Object { $_.Status -eq 'OutOfRange' }).Count
    MissingFile = @($hits | Where-Object { $_.Status -eq 'MissingFile' }).Count
    Ambiguous   = @($hits | Where-Object { $_.Status -eq 'Ambiguous' }).Count
    Uncommitted = @($hits | Where-Object { $_.Status -eq 'Uncommitted' }).Count
    Archived    = @($hits | Where-Object { $_.Status -eq 'Archived' }).Count
    Baseline    = $baselineHits.Count
    NewDrift    = $newDriftHits.Count
}

$driftCount = $driftHits.Count

# -UpdateBaseline：把当前全部漂移重写进基线文件后退出 0；CI 不得带此开关。
if ($UpdateBaseline) {
    $entries = $driftHits | ForEach-Object {
        [pscustomobject]@{ doc = $_.Doc; docLine = $_.DocLine; reference = $_.Reference; status = $_.Status }
    }
    $entryJson = @($entries | ForEach-Object { ConvertTo-Json -InputObject $_ -Depth 6 -Compress })
    $note = '行号引用历史存量基线；仅登记已知漂移。基线内条目可见但不阻断，不在基线内的新漂移判失败。清理存量后重跑 -UpdateBaseline 收紧；不要为掩盖新漂移扩充基线。'
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine('{')
    [void]$sb.AppendLine('  "schemaVersion": 1,')
    [void]$sb.AppendLine('  "generatedBy": "tools/check-doc-line-refs.ps1 -UpdateBaseline",')
    [void]$sb.AppendLine(('  "note": "{0}",' -f ($note -replace '"', '\"')))
    [void]$sb.AppendLine('  "entries": [')
    [void]$sb.AppendLine(($entryJson -join ",`r`n"))
    [void]$sb.AppendLine('  ]')
    [void]$sb.AppendLine('}')
    [System.IO.File]::WriteAllText($Baseline, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))
    Write-Output ("基线已更新：{0} 条漂移写入 {1}" -f $entries.Count, $Baseline)
    exit 0
}

if ($Json) {
    [pscustomobject]@{ Summary = $summary; Hits = $hits } | ConvertTo-Json -Depth 6
}
else {
    Write-Output ('docs 行号引用核对：总计 {0}' -f $summary.Total)
    Write-Output ('  Present      {0}' -f $summary.Present)
    Write-Output ('  OutOfRange   {0}' -f $summary.OutOfRange)
    Write-Output ('  MissingFile  {0}' -f $summary.MissingFile)
    Write-Output ('  Ambiguous    {0}' -f $summary.Ambiguous)
    Write-Output ('  Uncommitted  {0}' -f $summary.Uncommitted)
    Write-Output ('  Archived     {0}' -f $summary.Archived)
    Write-Output ('  基线内存量   {0}' -f $summary.Baseline)
    Write-Output ('  基线外新漂移 {0}' -f $summary.NewDrift)
    if ($newDriftHits.Count -gt 0) {
        Write-Output ''
        Write-Output '基线外新漂移（阻断）：'
        $newDriftHits | ForEach-Object { Write-Output ('  [{0}] {1}:{2} -> {3}' -f $_.Status, $_.Doc, $_.DocLine, $_.Reference) }
    }
    if ($driftCount -lt $baselineCount) {
        Write-Output ''
        Write-Output ("提示：当前漂移 {0} 条少于基线 {1} 条，存量有清理进展；确认后可重跑 -UpdateBaseline 收紧基线。" -f $driftCount, $baselineCount)
    }
}

if ($ReportPath) {
    $report = New-Object System.Text.StringBuilder
    [void]$report.AppendLine('# docs 行号引用核对明细（脚本生成）')
    [void]$report.AppendLine('')
    [void]$report.AppendLine('- 判定口径与退出码见 `tools/check-doc-line-refs.ps1` 头注释。')
    [void]$report.AppendLine('- Present 仅表示文件存在且行号在范围内；语义对齐以人工台账为准。')
    [void]$report.AppendLine('')
    [void]$report.AppendLine('| 判定 | 计数 |')
    [void]$report.AppendLine('| --- | ---: |')
    foreach ($k in 'Present', 'OutOfRange', 'MissingFile', 'Ambiguous', 'Uncommitted', 'Archived') {
        [void]$report.AppendLine(('| {0} | {1} |' -f $k, $summary[$k]))
    }
    [void]$report.AppendLine('')
    [void]$report.AppendLine('| 文档 | 文档行 | 引用 | 解析目标 | 判定 | 目标行摘要 |')
    [void]$report.AppendLine('| --- | ---: | --- | --- | --- | --- |')
    foreach ($h in $hits) {
        [void]$report.AppendLine(('| {0} | {1} | `{2}` | {3} | {4} | {5} |' -f $h.Doc, $h.DocLine, $h.Reference, $h.Target, $h.Status, $h.Snippet))
    }
    $absReport = Join-Path $RepoPath $ReportPath
    [System.IO.File]::WriteAllText($absReport, $report.ToString(), (New-Object System.Text.UTF8Encoding($false)))
}

# 阻断条件：存在基线外新漂移，或实际漂移数超过基线条目数（后者意味着有未登记漂移）。
$block = $newDriftHits.Count -gt 0 -or $driftCount -gt $baselineCount
if ($Strict -and $block) { exit 1 }
exit 0
