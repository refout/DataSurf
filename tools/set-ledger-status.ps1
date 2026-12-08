param(
    [Parameter(Mandatory = $true)][string]$RepoPath,
    [Parameter(Mandatory = $true)][string]$IdsFile,
    [Parameter(Mandatory = $true)][ValidateSet('已实现', '部分', '未实现', '不做（边界）')][string]$Status
)

$doc = Join-Path $RepoPath 'docs\datagrip-coverage.md'
$lines = [System.Collections.Generic.List[string]]::new()
$lines.AddRange([System.IO.File]::ReadAllLines($doc))

$ids = Get-Content -LiteralPath $IdsFile | Where-Object { $_ -and $_.Trim() } | ForEach-Object { $_.Trim() }
$set = [System.Collections.Generic.HashSet[string]]::new([string[]]$ids)

$changed = 0
$missing = [System.Collections.Generic.List[string]]::new()
$found = [System.Collections.Generic.HashSet[string]]::new()

for ($i = 0; $i -lt $lines.Count; $i++) {
    $line = $lines[$i]
    if ($line -match '^\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|\s*$') {
        $id = $Matches[1].Trim()
        if ($set.Contains($id)) {
            $newLine = '| {0} | {1} | {2} |' -f $id, $Matches[2].Trim(), $Status
            if ($lines[$i] -ne $newLine) { $lines[$i] = $newLine; $changed++ }
            [void]$found.Add($id)
        }
    }
}

foreach ($id in $ids) { if (-not $found.Contains($id)) { $missing.Add($id) } }

[System.IO.File]::WriteAllLines($doc, $lines, (New-Object System.Text.UTF8Encoding($false)))
"status=$Status changed=$changed found=$($found.Count) requested=$($ids.Count)"
if ($missing.Count -gt 0) { "MISSING: " + ($missing -join ', ') }
