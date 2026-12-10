param(
    [string]$RepoPath = "C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat"
)

$doc = Join-Path $RepoPath 'docs\datagrip-coverage.md'
$lines = [System.Collections.Generic.List[string]]::new()
$lines.AddRange([System.IO.File]::ReadAllLines($doc))

# 台账里的 action id 全集
$appIdx = -1
for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match '^## 附录 A') { $appIdx = $i; break } }
$ledgerIds = [System.Collections.Generic.HashSet[string]]::new()
for ($i = $appIdx; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -match '^\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|\s*$') {
        $id = $Matches[1].Trim()
        if ($id -ne 'action id' -and $id -ne '---') { [void]$ledgerIds.Add($id) }
    }
}

$reports = @(
    @{ Path = 'C:\ds-wt-b1\artifacts\b1\b1-report.md'; Batch = 'B1' },
    @{ Path = 'C:\ds-wt-b2\artifacts\b2\b2-report.md'; Batch = 'B2' },
    @{ Path = 'C:\ds-wt-b3\artifacts\b3\b3-report.md'; Batch = 'B3' },
    @{ Path = 'C:\ds-wt-b4\artifacts\b4\b4-report.md'; Batch = 'B4' },
    @{ Path = 'C:\ds-wt-b5\artifacts\b5\b5-report.md'; Batch = 'B5a' },
    @{ Path = 'C:\ds-wt-b6\artifacts\b6\b6-report.md'; Batch = 'B6' },
    @{ Path = 'C:\ds-wt-b8\artifacts\b8\b8-report.md'; Batch = 'B8' }
)

$evidence = @{}
foreach ($r in $reports) {
    if (-not (Test-Path -LiteralPath $r.Path)) { Write-Host "SKIP $($r.Path)"; continue }
    foreach ($line in [System.IO.File]::ReadAllLines($r.Path)) {
        if (-not $line.StartsWith('|')) { continue }
        $cells = $line.Trim('|').Split('|') | ForEach-Object { $_.Trim() }
        $id = $null
        foreach ($c in $cells) {
            $clean = $c.Trim('`')
            if ($ledgerIds.Contains($clean)) { $id = $clean; break }
        }
        if (-not $id) { continue }
        $statusIdx = -1
        for ($k = 0; $k -lt $cells.Count; $k++) { if ($cells[$k] -match '^(已实现|部分|不做)') { $statusIdx = $k; break } }
        $status = if ($statusIdx -ge 0) { $cells[$statusIdx] } else { '未标注' }
        $ev = @()
        for ($k = 0; $k -lt $cells.Count; $k++) {
            if ($k -eq $statusIdx) { continue }
            if ($cells[$k] -eq $id -or $cells[$k].Trim('`') -eq $id) { continue }
            if ($cells[$k] -match '\d') { $ev += $cells[$k] }
        }
        $evText = ($ev -join '；')
        if ($evText.Length -gt 420) { $evText = $evText.Substring(0, 417) + '…' }
        $desc = if ($status -match '^不做') { "不做：$($status -replace '^不做[:：]?\s*','')" } else { "已实现（$($r.Batch)）" }
        $evidence[$id] = "| $id | $desc | $evText | — |"
    }
}

Write-Host "evidence rows: $($evidence.Count)"

# 定位第 3 节表格
$s3 = -1; $s4 = -1
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -match '^## 3\. ') { $s3 = $i }
    if ($s3 -ge 0 -and $lines[$i] -match '^## 4\. ') { $s4 = $i; break }
}
if ($s3 -lt 0 -or $s4 -lt 0) { throw '第 3 节边界未找到' }

$lastTableRow = -1
for ($i = $s3; $i -lt $s4; $i++) { if ($lines[$i].StartsWith('|')) { $lastTableRow = $i } }

$replaced = 0
$appended = [System.Collections.Generic.List[string]]::new()
foreach ($id in $evidence.Keys) {
    $found = $false
    for ($i = $s3; $i -lt $s4; $i++) {
        if ($lines[$i] -match ('^\|\s*' + [regex]::Escape($id) + '\s*\|')) { $lines[$i] = $evidence[$id]; $replaced++; $found = $true; break }
    }
    if (-not $found) { $appended.Add($evidence[$id]) }
}

$insertAt = $lastTableRow + 1
$lines.InsertRange($insertAt, $appended)

[System.IO.File]::WriteAllLines($doc, $lines, (New-Object System.Text.UTF8Encoding($false)))
"replaced=$replaced appended=$($appended.Count) insertAt=$insertAt"
