<#
.SYNOPSIS
    清理远端历史分支的删除脚本（默认 dry run，不真正删除）。

.DESCRIPTION
    本脚本依据本地清单 artifacts/branch-cleanup/branches.tsv 中已分桶的结果，
    对桶 1（已落地 main 且 PR merged）与桶 2（已落地 main 且无 PR）的远端分支执行删除。

    安全约束（务必阅读）：
      - 默认行为是 DryRun：不加任何开关运行时，只打印将删除的分支与分桶计数，
        绝不调用任何 DELETE 接口，不改动任何 PR 状态。
      - 远端分支删除不可逆：删除后若未在本地或其他分支留存，提交历史无法恢复。
      - 真正执行删除必须由用户明确授权：显式传入 -Execute，并通过 -ConfirmBucket
        指定允许删除的桶（1 / 2 / 1,2），脚本在删除前还会要求控制台交互确认。
      - 保护分支（桶 0，如 main）永不参与删除；桶 3（未落地且 PR 关闭）、桶 4
        （其余保守保留）一律不在删除范围。

    删除通道：gh api -X DELETE /repos/<Repo>/git/refs/heads/<branch>。
    执行日志写入 artifacts/branch-cleanup/prune-<timestamp>.log；单个分支失败不中断，
    最后汇总成功与失败清单。

.PARAMETER Execute
    真正执行删除。缺省时为 DryRun（只展示，不删除）。

.PARAMETER ConfirmBucket
    允许删除的桶，取值 1、2 或 1,2。仅在 -Execute 时必填；DryRun 下可用于限定展示范围。

.PARAMETER Exclude
    逗号分隔的正则表达式，命中分支名的候选将被排除（不删除）。例如 'wt/.*,docs/.*'。

.PARAMETER Inventory
    分支清单 TSV 路径，默认 artifacts/branch-cleanup/branches.tsv。

.PARAMETER Repo
    远端仓库，默认 refout/DataSurf。

.PARAMETER LogDir
    执行日志目录，默认 artifacts/branch-cleanup。

.EXAMPLE
    pwsh tools/prune-remote-branches.ps1
    # DryRun：打印桶 1+2 候选清单与计数，不删除。

.EXAMPLE
    pwsh tools/prune-remote-branches.ps1 -Execute -ConfirmBucket 1,2
    # 经授权后删除桶 1+2 的候选分支（删除前仍需交互确认）。
#>
param(
    [switch]$Execute,
    [string]$ConfirmBucket,
    [string]$Exclude,
    [string]$Inventory,
    [string]$Repo = 'refout/DataSurf',
    [string]$LogDir = 'artifacts/branch-cleanup'
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

if (-not $Inventory) {
    $Inventory = Join-Path $repoRoot 'artifacts/branch-cleanup/branches.tsv'
}
if (-not (Test-Path -LiteralPath $Inventory)) {
    Write-Error "清单不存在：$Inventory"
    exit 1
}

# 解析允许删除的桶；只接受 1、2。
$allowedBuckets = @()
if ($ConfirmBucket) {
    $allowedBuckets = $ConfirmBucket -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
    foreach ($b in $allowedBuckets) {
        if ($b -notin @('1', '2')) {
            Write-Error "ConfirmBucket 仅允许 1、2 或 1,2，收到非法值：$ConfirmBucket"
            exit 1
        }
    }
} else {
    $allowedBuckets = @('1', '2')
}

# 解析排除正则。
$excludePatterns = @()
if ($Exclude) {
    $excludePatterns = $Exclude -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
}

$rows = Import-Csv -LiteralPath $Inventory -Delimiter "`t"
if (-not $rows) {
    Write-Error "清单为空：$Inventory"
    exit 1
}

function Test-Excluded([string]$branch) {
    foreach ($pattern in $excludePatterns) {
        if ($branch -match $pattern) { return $true }
    }
    return $false
}

# 构造删除候选：仅桶 1/2，排除保护分支与正则命中项。
$candidates = @()
$skippedProtected = 0
$skippedExcluded = 0
foreach ($row in $rows) {
    $bucket = [int]$row.Bucket
    $isProtected = ($row.Protected -eq 'True') -or ($bucket -eq 0)
    if ($isProtected) { $skippedProtected++; continue }
    if ($bucket -notin $allowedBuckets) { continue }
    if (Test-Excluded $row.Branch) { $skippedExcluded++; continue }
    $candidates += $row
}

$byBucket = $candidates | Group-Object Bucket | Sort-Object Name
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$logPath = Join-Path $repoRoot $LogDir
New-Item -ItemType Directory -Force -Path $logPath | Out-Null

$modeLabel = if ($Execute) { 'Execute' } else { 'DryRun' }
Write-Host "===== 远端分支清理（$modeLabel） ====="
Write-Host "仓库：$Repo"
Write-Host "清单：$Inventory"
Write-Host "允许删除的桶：$($allowedBuckets -join ', ')"
Write-Host "候选分支数：$($candidates.Count)"
foreach ($g in $byBucket) {
    Write-Host ("  桶 {0}: {1} 个" -f $g.Name, $g.Count)
}
Write-Host "保护分支跳过：$skippedProtected；排除规则命中跳过：$skippedExcluded"
Write-Host ""

foreach ($c in $candidates) {
    Write-Host ("  [{0}] {1}  (PR #{2}, 落地={3})" -f $c.Bucket, $c.Branch, $c.PrNumber, $c.Landed)
}

# DryRun：只落盘展示结果，不调用 DELETE。
if (-not $Execute) {
    $dryRunPath = Join-Path $logPath ("dryrun-" + $stamp + ".txt")
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add("模式：DryRun（未删除任何分支）")
    $lines.Add("仓库：$Repo")
    $lines.Add("清单：$Inventory")
    $lines.Add("允许删除的桶：$($allowedBuckets -join ', ')")
    $lines.Add("候选分支数：$($candidates.Count)")
    foreach ($g in $byBucket) { $lines.Add("  桶 $($g.Name): $($g.Count) 个") }
    $lines.Add("保护分支跳过：$skippedProtected；排除规则命中跳过：$skippedExcluded")
    $lines.Add("")
    foreach ($c in $candidates) {
        $lines.Add("[$($c.Bucket)] $($c.Branch)  PR #$($c.PrNumber)  $($c.LastCommit)  $($c.Author)")
    }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllLines($dryRunPath, $lines, $utf8NoBom)
    Write-Host ""
    Write-Host "DryRun 输出已写入：$dryRunPath"
    Write-Host "提示：本批未删除任何远端分支。如需真正执行，须经用户明确授权后使用 -Execute -ConfirmBucket <桶>。"
    exit 0
}

# ---- 以下为真正执行删除（需用户授权 + 交互确认） ----
Write-Host ""
Write-Host "警告：即将删除 $($candidates.Count) 个远端分支，操作不可恢复。"
$confirm = Read-Host "确认删除请输入 YES（其他任意输入将中止）"
if ($confirm -ne 'YES') {
    Write-Host "未确认，已中止，未删除任何分支。"
    exit 0
}

$pruneLog = Join-Path $logPath ("prune-" + $stamp + ".log")
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$logLines = New-Object System.Collections.Generic.List[string]
$logLines.Add("仓库：$Repo")
$logLines.Add("允许删除的桶：$($allowedBuckets -join ', ')")
$logLines.Add("候选数：$($candidates.Count)")
$logLines.Add("开始时间：$(Get-Date -Format 'o')")

$success = New-Object System.Collections.Generic.List[string]
$failed = New-Object System.Collections.Generic.List[object]

foreach ($c in $candidates) {
    $branch = $c.Branch
    $refPath = "/repos/$Repo/git/refs/heads/$branch"
    try {
        gh api -X DELETE $refPath | Out-Null
        if ($LASTEXITCODE -eq 0) {
            $success.Add($branch)
            $logLines.Add("[OK] $branch")
            Write-Host "[OK] $branch"
        } else {
            $failed.Add([pscustomobject]@{ Branch = $branch; Reason = "gh exit $LASTEXITCODE" })
            $logLines.Add("[FAIL] $branch (gh exit $LASTEXITCODE)")
            Write-Host "[FAIL] $branch"
        }
    } catch {
        $failed.Add([pscustomobject]@{ Branch = $branch; Reason = $_.Exception.Message })
        $logLines.Add("[FAIL] $branch ($($_.Exception.Message))")
        Write-Host "[FAIL] $branch"
    }
}

$logLines.Add("结束时间：$(Get-Date -Format 'o')")
$logLines.Add("成功：$($success.Count)；失败：$($failed.Count)")
if ($failed.Count -gt 0) {
    $logLines.Add("失败清单：")
    foreach ($f in $failed) { $logLines.Add("  - $($f.Branch)：$($f.Reason)") }
}
[System.IO.File]::WriteAllLines($pruneLog, $logLines, $utf8NoBom)

Write-Host ""
Write-Host "===== 删除汇总 ====="
Write-Host "成功：$($success.Count)"
Write-Host "失败：$($failed.Count)"
if ($failed.Count -gt 0) {
    foreach ($f in $failed) { Write-Host "  失败：$($f.Branch) - $($f.Reason)" }
    Write-Host "日志：$pruneLog"
    exit 1
}

Write-Host "日志：$pruneLog"
exit 0
