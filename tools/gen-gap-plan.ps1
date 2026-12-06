param(
    [string]$RepoPath = "C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat",
    [string]$ItemsCsv = "$env:TEMP\gap-items.csv"
)

$items = Import-Csv -LiteralPath $ItemsCsv

function Get-Route([string]$id, [string]$status) {
    if ($id -match '^(ToggleBookmark|GotoBookmark|EditBookmark)') {
        return @{ Batch='B3 字母书签 50+1'; Owner='W2-LETTERS'; Wave='1'; Evidence='App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1' }
    }
    if ($id -match '^Console\.TableResult\.') {
        return @{ Batch='B2 结果网格残量'; Owner='W5-GRID'; Wave='1'; Evidence='Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框' }
    }
    if ($id -match '^(DatabaseView\.Tools\.|DataSource\.History\.)') {
        return @{ Batch='B1 变更集与还原闭环'; Owner='W1-PENDING'; Wave='1'; Evidence='三库带 pending 的 Submit/Revert 实测（行数前后差）+ Restore 到新页签；表数据页接 grid4 四事件' }
    }
    if ($id -match '^(Usage)') {
        return @{ Batch='B4 查找用法视图残量'; Owner='W3-USAGE'; Wave='1'; Evidence='UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表' }
    }
    if ($id -match '^(sql\.|Sql\.|table\.structure\.editor|DatabaseView\.Ddl\.|DatabaseView\.OpenSql|DatabaseView\.Alterations\.|DatabaseView\.DataSourceFromModel|DatabaseView\.LayoutSqlDataSource|DatabaseView\.ImportDataSources|DatabaseView\.OpenDataSourcesXml|Jdbc\.OpenEditor|DatabaseView\.ForgetSchema|DatabaseView\.Filter|DatabaseView\.FullTextSearch|DatabaseView\.ScrollFromEditor|DatabaseView\.SqlGenerator|DatabaseView\.ShowDiff|DatabaseView\.ShowNewImport|DatabaseView\.DeactivateAction)') {
        return @{ Batch='B5 结构编辑器与 DDL 长尾'; Owner='W4-SCHEMA'; Wave='1'; Evidence='TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出' }
    }
    if ($id -match '^(DatabaseView\.AddDataSource|DatabaseView\.AddDriver|DatabaseView\.AddSrcToFiles|DatabaseView\.ClearSrcStorage|DatabaseView\.DataSourceCutAction|DatabaseView\.DataSourcePasteAction|DatabaseView\.ImportFromSql|DatabaseView\.ImportNew|DatabaseView\.EmptyState\.|DatabaseView\.LinkedDataSource\.)') {
        return @{ Batch='B6 数据源长尾'; Owner='W6-DSRC'; Wave='2'; Evidence='向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见' }
    }
    if ($id -match '^Console\.|^CodeCompletion$|^Jdbc\.OpenConsole\.') {
        return @{ Batch='B7 控制台残量'; Owner='W7-CONSOLE'; Wave='2'; Evidence='SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选' }
    }
    if ($id -match '^MethodHierarchy') {
        return @{ Batch='B9 方法层次'; Owner='W9-HIER'; Wave='2'; Evidence='例程依赖树双向（被调用/调用）+ BaseOnThisMethod 过滤' }
    }
    if ($id -match '^(DatabaseView\.SetAutoIntrospectionLevelAction|DatabaseView\.SetInheritedIntrospectionLevelAction|DatabaseView\.SetColor)') {
        return @{ Batch='B10 内省级别与配色分享'; Owner='W10-TAGS'; Wave='2'; Evidence='三库 level 切换后取数范围/列数断言；跨连接读取配色并影响树渲染' }
    }
    if ($id -match '^LocalHistory') {
        return @{ Batch='B11 本地历史'; Owner='W11-HIST'; Wave='2'; Evidence='SQL 编辑历史持久化 + 按时间回滚到编辑器内容' }
    }
    if ($id -match '^Activate.*ToolWindow$') {
        return @{ Batch='B8 工具窗激活'; Owner='W8-TOOLWIN'; Wave='2'; Evidence='对已有面板的激活逐条断言可见性；无面板者转不做并写明' }
    }
    if ($id -match '^(ExtractInterface|ExtractSuperclass|IntroduceParameter|IntroduceParameterObject|MemberPushDown|MembersPullUp|OverrideMethods|GotoSuperMethod|GotoNextError|GotoPreviousError|ScopeView\.EditScopes|ConvertSchemaAction|AssociateWithFileType|OverrideFileTypeAction|ReverteOverrideFileTypeAction|BackendBeControlsDSLShowCase|ForwardPort|NavigateInBrowser)') {
        return @{ Batch='C-REFACTOR 重构与语言服务'; Owner='收官审计'; Wave='3'; Evidence='不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节' }
    }
    if ($id -match '^(DatabaseView\.(Debug|Diagnostic|Diagnostics|Dump\.Native|Restore\.Native|DumpTo|EditExternalDataAction|ShowScriptDiagnosticTool))') {
        return @{ Batch='C-DIAG 调试器与诊断器'; Owner='收官审计'; Wave='3'; Evidence='不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节' }
    }
    return @{ Batch='C-UNSORTED 待定'; Owner='收官审计'; Wave='3'; Evidence='待补理由' }
}

$routed = foreach ($it in $items) {
    $r = Get-Route $it.Id $it.S
    [pscustomobject]@{ Id=$it.Id; M=$it.M; S=$it.S; Batch=$r.Batch; Owner=$r.Owner; Wave=$r.Wave; Evidence=$r.Evidence }
}

$order = @('B1','B2','B3','B4','B5','B6','B7','B8','B9','B10','B11','C-REFACTOR','C-DIAG','C-UNSORTED')
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# DataSurf 剩余 203 条缺口排期（94 未实现 + 109 部分）')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('口径：每条最终只允许两种状态——`已实现`（带入口 file:line、可运行自检/测试、台账条目）或 `不做`（带具体理由，不允许「边界」一词了事）。本文件是阶段计划，状态列随批次合入逐条回填；覆盖率分母固定 539（数据库核心域）。')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## 1. 批次与波次')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| 批次 | 条数 | 未实现 | 部分 | owner | 波次 | 验收证据 |')
[void]$sb.AppendLine('| --- | ---: | ---: | ---: | --- | ---: | --- |')
foreach ($b in $order) {
    $g = $routed | Where-Object { $_.Batch.Split(" ")[0] -eq $b }
    if (-not $g) { continue }
    $u = ($g | Where-Object S -eq '未实现').Count
    $p = ($g | Where-Object S -eq '部分').Count
    $first = $g | Select-Object -First 1
    [void]$sb.AppendLine("| $($first.Batch) | $($g.Count) | $u | $p | $($first.Owner) | $($first.Wave) | $($first.Evidence) |")
}
[void]$sb.AppendLine('')
[void]$sb.AppendLine('波次 1 与波次 2 各 5 个并发位滚动；worker 一过验收立即派下一批，合批即重算覆盖率。每批走短分支 + PR（base main，rebase 后 CI 三必需检查 pass 才合）。')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## 2. 逐条清单')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| # | action id | 模块 | 现状 | 批次 | owner | 目标证据 |')
[void]$sb.AppendLine('| ---: | --- | --- | --- | --- | --- | --- |')
$n = 0
foreach ($b in $order) {
    $g = $routed | Where-Object { $_.Batch.Split(" ")[0] -eq $b } | Sort-Object M, Id
    foreach ($r in $g) {
        $n++
        $ev = $r.Evidence -replace '\|', '/'
        [void]$sb.AppendLine("| $n | $($r.Id) | $($r.M) | $($r.S) | $($r.Batch) | $($r.Owner) | $ev |")
    }
}
[void]$sb.AppendLine('')
[void]$sb.AppendLine("合计 $n 条。")
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## 3. 已知缺口闭环顺序（部分类优先）')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('1. `DatabaseView.Tools.SubmitChanges` / `RevertChanges`：三库造 pending 行（改一列 + 插一行），断言提交后库内值变化、撤销后库内值不变且网格回滚。')
[void]$sb.AppendLine('2. `DataSource.History.Restore.Missing`：历史条目指向已删数据源时，还原走新页签并重建连接，断言新页签标题与可用性。')
[void]$sb.AppendLine('3. `Schema/TableDocument` 数据页签接 grid4 四事件（Dump/AddColumn/ImportCsv/ColumnOptions）：三个入口在表数据页可见且执行后行数/列数变化。')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## 4. C 类（转不做）逐条理由')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('以下条目在 DataGrip 中属于 IDE 平台能力（JVM 调试器、诊断 dump、语言重构引擎、端口转发、云厂商插件），与数据库工具行为无对应，且本项目为 NativeAOT 桌面端、无 JVM/插件容器：')
[void]$sb.AppendLine('')
$c = $routed | Where-Object { $_.Batch -like 'C-*' } | Sort-Object Batch, Id
foreach ($r in $c) { [void]$sb.AppendLine("- ``$($r.Id)`` —— $($r.Batch)") }
[void]$sb.AppendLine('')
[void]$sb.AppendLine('若后续要求把 C 类也做成自有实现（如自带 SQL 重构、内建诊断面板），需要单独立项，不占用这 539 条分母。')

$out = Join-Path $RepoPath 'docs\datagrip-gap-plan.md'
[System.IO.File]::WriteAllText($out, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))
"written: $out  rows=$n  c=$($c.Count)"
$routed | Group-Object Batch | Sort-Object Name | Select-Object Name, Count | Format-Table -AutoSize
$routed | Where-Object { $_.Batch -like 'C-UNSORTED*' } | ForEach-Object { "UNSORTED: $($_.Id)" }

