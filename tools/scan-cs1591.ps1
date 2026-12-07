<#
.SYNOPSIS
    统计构建日志中的 CS1591（缺 XML 注释）并按工程卡上限，防止注释缺口回升。

.DESCRIPTION
    默认先构建解决方案再解析日志；也可用 -BuildLog 传入已有构建日志，避免重复构建。
    CS1591 在构建日志里按“编译期 + 文档文件生成期”各出现一次，计数以日志行为准，
    与 docs/cs1591-plan.md 的基线口径一致。

    判定：每个工程的 CS1591 行数不得超过 -Baseline 中登记的上限；任一工程超标即记违规。
    基线随每期收口下调：第 1 期后 Abstractions=0；第 2 期上半轮后 Core=498；后续期次收口后同步更新。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER BuildLog
    已有构建日志路径；省略则现场构建 Debug 解决方案。

.PARAMETER Baseline
    工程名到 CS1591 行数上限的映射。省略使用脚本内默认基线。

.PARAMETER Json
    输出机读 JSON（汇总 + 分工程计数 + 违规清单），供 CI 与报告复用。

.EXAMPLE
    pwsh tools/scan-cs1591.ps1
    pwsh tools/scan-cs1591.ps1 -BuildLog after-build.log -Json
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [string]$BuildLog,
    [hashtable]$Baseline,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'

# 分期收口后的基线（日志行口径）。后续期次把对应工程上限下调到 0 后再转阻断。
$defaultBaseline = @{
    'DataSurf.Abstractions' = 0
    'DataSurf.Core'         = 498
}
if (-not $Baseline) { $Baseline = $defaultBaseline }

$logPath = $BuildLog
if (-not $logPath) {
    $logPath = Join-Path $RepoPath ('cs1591-scan-{0}.log' -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
    & dotnet build (Join-Path $RepoPath 'DataSurf.slnx') -c Debug --nologo -v q -m:1 -nodeReuse:false *> $logPath
}

$projectCounts = @{}
$warningLines = Select-String -Path $logPath -Pattern 'CS1591'
foreach ($line in $warningLines) {
    $projectName = $null
    if ($line.Line -match '\[([^\[\]]+\.csproj)\]') {
        $projectName = [IO.Path]::GetFileNameWithoutExtension($matches[1])
    }
    elseif ($line.Line -match '[\\/]src[\\/]([^\\/]+)[\\/]') {
        $projectName = $matches[1]
    }
    if (-not $projectName) { continue }

    if (-not $projectCounts.ContainsKey($projectName)) { $projectCounts[$projectName] = 0 }
    $projectCounts[$projectName]++
}

$violations = New-Object System.Collections.Generic.List[object]
$perProject = New-Object System.Collections.Generic.List[object]
foreach ($entry in $Baseline.GetEnumerator()) {
    $count = 0
    if ($projectCounts.ContainsKey($entry.Key)) { $count = [int]$projectCounts[$entry.Key] }
    if ($count -gt $entry.Value) {
        $violations.Add([pscustomobject]@{
            Project = $entry.Key; Count = $count; Baseline = $entry.Value
        })
    }
}

foreach ($name in ($projectCounts.Keys | Sort-Object)) {
    $perProject.Add([pscustomobject]@{ Project = $name; Count = [int]$projectCounts[$name] })
}

$total = ($perProject | Measure-Object -Property Count -Sum).Sum
if (-not $total) { $total = 0 }

$result = [pscustomobject]@{
    RepoPath   = $RepoPath
    Total      = [int]$total
    PerProject = $perProject
    Violations = $violations
    HitCount   = $violations.Count
}

if ($Json) {
    $result | ConvertTo-Json -Depth 6
}
else {
    foreach ($p in $result.PerProject) {
        Write-Output ("{0,-32} {1}" -f $p.Project, $p.Count)
    }
    Write-Output ("=== CS1591 合计 {0} 条，违规 {1} 个工程 ===" -f $total, $violations.Count)
    foreach ($v in $violations) {
        Write-Output ("违规：{0} 当前 {1} 条，上限 {2} 条" -f $v.Project, $v.Count, $v.Baseline)
    }
}

if ($violations.Count -gt 0) { exit 1 }
