﻿<#
.SYNOPSIS
    【已停用，2026-12-11】本脚本不再生成 docs/replication-backlog.md，禁止执行。

.DESCRIPTION
    停用原因（对账依据见 docs/remaining-work.md P3-1、docs/backlog-reconcile.md P3-1）：
      1. 依赖的缺口计划文件已归档到 docs/archive/datagrip-gap-plan.md，本脚本仍按旧根目录名
         docs/datagrip-gap-plan.md 读取，启动即找不到源文件；
      2. 现行覆盖台账明细为四列格式（| id | 部分：描述 | 证据 | — |），脚本三列状态正则匹配不到
         任何行，且现行台账部分 / 未实现均为 0；
      3. 脚本行为是整份覆写台账 §1–§6 的旧版「待派」骨架（旧批次、旧队列条数），一旦执行会冲掉
         现行手工维护章节。
    台账现状：docs/replication-backlog.md 全文手工维护，不设脚本生成段；条目增减直接改正文。
    本文件仅作历史追溯保留。后续如需重建生成器，须按现行台账结构重新设计，不得直接恢复本脚本。
#>
param(
    [string]$RepoPath = ".",
    [string]$OutFile = "docs/replication-backlog.md"
)

$ErrorActionPreference = 'Stop'
$coverage = Join-Path $RepoPath 'docs/datagrip-coverage.md'
$plan = Join-Path $RepoPath 'docs/datagrip-gap-plan.md'
if (-not (Test-Path $coverage)) { throw "missing $coverage" }

# id -> batch from gap plan (2nd section rows: | n | id | module | state | batch | owner | evidence |)
$batchOf = @{}
if (Test-Path $plan) {
    foreach ($line in Get-Content -LiteralPath $plan -Encoding UTF8) {
        if ($line -match '^\|\s*(\d+)\s*\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|') {
            $id = $Matches[2].Trim()
            $b = ($Matches[5].Trim() -split ' ')[0]
            if ($id -and $b -match '^B\d+') { $batchOf[$id] = $b }
        }
    }
}

# appendix A rows: | action | module | status |
$rows = New-Object System.Collections.Generic.List[object]
foreach ($line in Get-Content -LiteralPath $coverage -Encoding UTF8) {
    if ($line -match '^\|\s*([^|]+?)\s*\|\s*([^|]+?)\s*\|\s*(部分|未实现)\s*\|\s*$') {
        $id = $Matches[1].Trim()
        if ($id -eq '模块' -or $id -eq '---') { continue }
        $module = $Matches[2].Trim()
        $status = $Matches[3]
        $b = if ($batchOf.ContainsKey($id)) { $batchOf[$id] } else { '待归批' }
        $rows.Add([pscustomobject]@{ Id = $id; Module = $module; Status = $status; Batch = $b })
    }
}

$partial = @($rows | Where-Object { $_.Status -eq '部分' })
$missing = @($rows | Where-Object { $_.Status -eq '未实现' })

$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# DataSurf 复刻总清单')
[void]$sb.AppendLine()
[void]$sb.AppendLine('最后生成：' + (Get-Date -Format 'yyyy-MM-dd HH:mm') + '（由 `tools/gen-replication-backlog.ps1` 从台账附录 A 生成，勿手改行数据）')
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 1. 口径')
[void]$sb.AppendLine()
[void]$sb.AppendLine('- 每条最终只能是 **已实现（带证据）** 或 **不做（带理由 + 证据）**，不允许「部分 / 未实现 / 待定」长期挂账。')
[void]$sb.AppendLine('- 证据四样：单测/集成结果、真实库（PG / MySQL / SQL Server / SQLite，Redis 按需）输出、界面点击路径、截图（前/后/异常；弹窗另加浅色/深色、100%/150%/200%）。')
[void]$sb.AppendLine('- 批次一律短分支 + PR，合并前过 build / test / format / AOT 四道门禁；并发 5，完成一个补一个。')
[void]$sb.AppendLine('- 每条证据落 `artifacts/<batch>/`，文件名写清场景；本表「证据」列填绝对路径或 PR 号。')
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 2. 台账剩余（' + $rows.Count + ' 条）')
[void]$sb.AppendLine()
[void]$sb.AppendLine('| # | action id | 模块 | 台账现状 | 归属批次 | 负责人 | 状态 | 证据 |')
[void]$sb.AppendLine('| ---: | --- | --- | --- | --- | --- | --- | --- |')
$i = 0
foreach ($r in ($rows | Sort-Object @{Expression={ if ($_.Status -eq '部分') { 0 } else { 1 } }}, Batch, Module, Id)) {
    $i++
    [void]$sb.AppendLine("| $i | $($r.Id) | $($r.Module) | $($r.Status) | $($r.Batch) | — | 待派 | — |")
}
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 3. 重做与缺陷（优先于新功能）')
[void]$sb.AppendLine()
[void]$sb.AppendLine('| 批次 | 范围 | 验收要点 | 负责人 | 状态 | 证据 |')
[void]$sb.AppendLine('| --- | --- | --- | --- | --- | --- |')
[void]$sb.AppendLine('| GRID-SORT | 结果网格表头排序：三态切换 + 箭头、服务端 ORDER BY、Shift 多列、方言 NULL 排序、分页/过滤/聚合共存 | PG/MySQL/SQLServer/SQLite 四库真查；列头序号与箭头间距一致；三档缩放截图 | 网格 worker | 进行中 | — |')
[void]$sb.AppendLine('| GRID-FILTER | 筛选浮层改单层：一背景一边框一内边距，锚定漏斗不遮表头；条件/值列表/搜索/全选清空/应用取消 | 间距实测像素、浅深各一、边距标注图 | 同上 | 进行中 | — |')
[void]$sb.AppendLine('| GRID-SELECT | 选中行改 DataGrip 浅蓝并区分选中/悬停/失焦选中，正文对比度 ≥4.5:1 | 计算对比度值；不得整行压暗；NULL 色/修改标记仍可读 | 同上 | 进行中 | — |')
[void]$sb.AppendLine('| P4-1 | 设置页完整重做（7 分类树 + 右栏表单 + Apply/OK/Cancel + 持久化 + 语言切换即时生效） | 与 DataGrip 同位置对比；边距标注；100/150/200% × 浅深 | 待派 | 待派 | — |')
[void]$sb.AppendLine('| P4-2 | 数据源管理弹窗完整重做（5 分页：General/Options/SSH-SSL/Schemas/Advanced；驱动只读名称+版本） | 分页不跳位；左对齐基线齐；Test Connection 成功/失败回显 | 待派 | 待派 | — |')
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 4. 能力域批次')
[void]$sb.AppendLine()
[void]$sb.AppendLine('| 批次 | 范围 | 验收要点 | 负责人 | 状态 | 证据 |')
[void]$sb.AppendLine('| --- | --- | --- | --- | --- | --- |')
[void]$sb.AppendLine('| EDIT-ADV | 数据编辑高级：值编辑器、批量修改、复制粘贴规则、过滤、聚合、转置、CSV/JSON/Excel 导出、库间复制表数据 | 四库真改真读回；导出文件可打开；转置/聚合有结果截图 | 待派 | 待派 | — |')
[void]$sb.AppendLine('| CONSOLE-ADV | 控制台高级：执行计划可视化（树/图，四库）、参数化查询、事务控制、查询历史、结果集对比、SQL 格式化与重构 | 计划节点不重叠、可按节点看耗时；事务提交/回滚真落库 | 待派 | 待派 | — |')
[void]$sb.AppendLine('| STRUCT-TOOLS | 结构工具：完整 DDL、对象依赖、Schema 比较与同步、迁移脚本、ER 图、对象搜索与批量操作 | 生成 DDL 可在目标库执行；比较结果可生成同步脚本；ER 图不重叠可缩放 | 待派 | 待派 | — |')
[void]$sb.AppendLine('| DSRC-SEC | 数据源安全：SSH 隧道、SSL、Kerberos、云 IAM、代理、只读/生产保护、凭据安全存储 | SSH/SSL 真连；只读保护拦截写操作；凭据不进明文配置 | 待派 | 待派 | — |')
[void]$sb.AppendLine('| SETTINGS-FULL | 设置与个性化：完整设置树、键位映射（含冲突检测）、主题、编辑器行为、网格行为 | 改一项即生效或明示重启；冲突检测给替代键；重开持久化 | 待派 | 待派 | — |')
[void]$sb.AppendLine('| I18N | 中英资源底座、语言切换即时生效、全量英文翻译 | 无中文残留清单；伪本地化截断为 0；截图浅深 | i18n worker | 进行中 | — |')
[void]$sb.AppendLine('| VISUAL-AUDIT | 边距（4/8/12/16/24）、16px 图标五态、28/32px 按钮、100/125/150/200% 缩放、浅深主题、可视化（计划/ER/图表/空态/错误态） | 实测像素表进 docs/ui-parity-plan.md §5；错位/模糊/裁切即退回 | 随各批 | 进行中 | — |')
[void]$sb.AppendLine('| PERF-DELIVERY | 大结果集（≥10 万行）滚动与分页、冷启动、连接池、安装包与升级 | 10 万行滚动不掉帧；冷启动计时；安装包可装可升 | 待派 | 待派 | — |')
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 5. 派发队列')
[void]$sb.AppendLine()
[void]$sb.AppendLine('1. 结果网格三缺陷（进行中，最高优先）。')
[void]$sb.AppendLine('2. 收尾当前在跑批次：B5b 树检索、i18n 底座、P4 测绘、UI 冒烟套件。')
[void]$sb.AppendLine('3. 台账剩余 118 条按第 2 节归属批次滚动清理（每批 8–14 条）。')
[void]$sb.AppendLine('4. P4-1 设置页 → P4-2 数据源弹窗 → EDIT-ADV → CONSOLE-ADV → STRUCT-TOOLS → DSRC-SEC → SETTINGS-FULL → I18N 全量翻译 → PERF-DELIVERY。')
[void]$sb.AppendLine('5. 并发上限 5；每批合并前跑 UI 冒烟，fail>0 不合。')
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 6. 统计')
[void]$sb.AppendLine()
[void]$sb.AppendLine('- 台账部分：' + $partial.Count + ' 条')
[void]$sb.AppendLine('- 台账未实现：' + $missing.Count + ' 条')
[void]$sb.AppendLine('- 合计待闭环：' + $rows.Count + ' 条')

$outPath = Join-Path $RepoPath $OutFile
$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($outPath, $sb.ToString(), $utf8)
Write-Output ("rows=" + $rows.Count + " partial=" + $partial.Count + " missing=" + $missing.Count + " out=" + $outPath)
