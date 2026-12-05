# DataGrip 内置 action 覆盖台账

- 基线清单：`docs/datagrip-actions.txt`（DataGrip 2026.3 内置 action id，共 2866 条）。
- 对照对象：DataSurf 基线 `try/fluentavalonia@46609ee`（worktree `wt/coverage-ledger`）。
- 生成日期：2026-12-05。
- 口径：本台账为“基线清单映射”，不是逐条行为等价证明，判定边界见第 5 节“方法与局限”。

## 1. 总览

覆盖率 =（已实现 + 0.5 × 部分）/ 该模块条数；合计行由附录 A 逐条状态加总复算，不接受无来源百分比。

| 模块 | action 条数 | 已实现 | 部分 | 未实现 | 覆盖率 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 版本控制与本地历史 | 329 | 0 | 1 | 328 | 0.2% |
| 调试与运行 | 154 | 0 | 0 | 154 | 0% |
| 结果网格 | 128 | 73 | 4 | 51 | 58.6% |
| 控制台与 SQL 执行 | 39 | 11 | 3 | 25 | 32.1% |
| 内置文本编辑 | 8 | 0 | 0 | 8 | 0% |
| 平台通用编辑器动作 | 1085 | 20 | 1 | 1064 | 1.9% |
| 数据库结构浏览 | 154 | 20 | 1 | 133 | 13.3% |
| 搜索与导航 | 217 | 24 | 2 | 191 | 11.5% |
| 图表与图示 | 121 | 0 | 0 | 121 | 0% |
| 外部系统与构建 | 263 | 0 | 0 | 263 | 0% |
| 文档与富文本 | 77 | 0 | 0 | 77 | 0% |
| 终端 | 57 | 0 | 0 | 57 | 0% |
| AI 助手与会话 | 234 | 0 | 0 | 234 | 0% |
| **合计** | **2866** | **148** | **12** | **2706** | **5.4%** |

回填记录：2026-12-05 波次 2（基线 `try/fluentavalonia@77c20de` 合并后）新增 18 条已实现、1 条部分——结果网格 9 条（Reload、ColumnLocalFilter、RestoreOriginalOrder、UnpinSelected、ClearCell、SetDefault、SubmitAndCommit、ShowQueryForResultSet.Execute、ShowQueryForResultSet.Highlight）与 1 条部分（ToggleFilters：只切换表头漏斗入口，不是完整筛选行）；数据库结构浏览 9 条（QuoteIdentifierAction、UnquoteIdentifierAction、CopyDdlFromDbAction、ExecuteRoutine、ExpandColumnList、ForceRefresh、ShowContentDiff、CopyTable、ModelStatistics）。`Console.TableResult.SetNull` 基线已由结果网格“设为 NULL”覆盖，本轮只是补了走 DML 预览的入口，不重复计数。


## 2. 分组规则与复算方法

### 2.1 分组口径

- 解析 `docs/datagrip-actions.txt`：前 5 行为注释与数量行，正文一条一行，丢弃空行；清单总数必须等于 2866，不等则修分组规则，不改数字。
- 分组按 action id 前缀正则有序匹配，首条命中归组；全部规则未命中兜底归入“平台通用编辑器动作”。
- 状态判定：证据台账（临时文件 `%TEMP%\ds-coverage\registry.csv`，不提交仓库）逐条标注“已实现 / 部分”；台账之外一律记“未实现”。证据只取自三类来源：代码中的菜单 / 命令 / 快捷键文案（file:line）、`docs/features.md` 的 F0x-n 条目、可运行自检名；找不到证据不凭 DataGrip 语义猜测。
- “部分”表示核心动作存在，但分支功能、参数口径或数据范围按 DataSurf 定位收窄；不把“模块里有一条实现”写成整模块已实现。

### 2.2 分组规则（可复现正则）

```powershell
# 有序规则：首条命中归组；未命中兜底“平台通用编辑器动作”
$rules = @(
    @{ Module = "内置文本编辑";         Regex = '^\$' },
    @{ Module = "AI 助手与会话";        Regex = '^(Air|AgentThreads|AgentPrompt|AgentSessionGenUi|AgentSessionPreset|AirAgents|AirAvailability|Activateair|AIHub|AIOnboarding|llm|Llm|LlmInstaller|LLmInstaller|AIAssistant|AgentSession)' },
    @{ Module = "结果网格";             Regex = '^Console\.TableResult\.' },
    @{ Module = "控制台与 SQL 执行";    Regex = '^(Console|Jdbc\.OpenConsole)' },
    @{ Module = "数据库结构浏览";       Regex = '^(DatabaseView|Database|DataSource|DataViews|DDL\.|table\.structure|Jdbc\.OpenEditor|sql\.|Sql\.)' },
    @{ Module = "版本控制与本地历史";   Regex = '^(Git|Vcs|ChangesView|CommittedChanges|ShelvedChanges|ShelveChanges|CommitView|DirDiffMenu|Diff|Compare|hg4idea|git4idea|gpg|IncomingChanges|VcsHistory|FileHistory|LocalHistory|AnnotateStackTraceAction|Annotate|CheckinFiles|CheckinProject|CheckStatusForFiles|CheckIgnored|VcsShow|ActivityView)' },
    @{ Module = "调试与运行";            Regex = '^(Debugger|XDebugger|Debug|RunDashboard|Runner|Profiler|MemoryView|ProblemsView|CodeInspection|AddBreakpoint|AddConditionalBreakpoint|AddLoggingBreakpoint|AttachProfiler|CaptureCPU|CaptureMemory|AnalyzeHeap|ChooseDebug|ContextDebug|ForceRunToCursor|ForceStepOver|StepOver|Rerun|RerunTests|RerunFailedTests|ChooseRunConfiguration|ContextRun|AllRunConfigurations|MoreRunToolbar|RunToolbar|DeleteRunConfiguration|UpdateRunningApplication|RunCoverage|HideCoverage|ImportCoverage|SwitchCoverage|GenerateCoverageReport)' },
    @{ Module = "终端";                 Regex = '^Terminal' },
    @{ Module = "搜索与导航";            Regex = '^(SearchEverywhere|SearchContext|ProjectView|Activate\w*ToolWindow|BookmarksView|Bookmark|AddAnotherBookmark|GotoBookmark|ToggleBookmark|ShowBookmarks|EditBookmark|BookmarkOpenTabs|Favorites|Structure|Hierarchy|UsageView|UsageGrouping|UsageFiltering|ScopeView|CallHierarchy|TypeHierarchy|MethodHierarchy|Navigate|Back|Forward|Switcher|FileStructurePopup|FindUsages|ShowUsages|HighlightUsages|GotoNextError|GotoPreviousError|GotoSuperMethod|MemberPushDown|MembersPullUp|ExtractInterface|ExtractSuperclass|IntroduceParameter|OverrideMethods|OverrideFileType|ReverteOverrideFileType|AssociateWithFileType|ConvertSchemaAction)' },
    @{ Module = "图表与图示";            Regex = '^(Graph|Diagram|Uml|Mermaid|XPathView|Charts|chart-demo|NewJavaDiagram|NewModulesDiagram|NewJigsawModuleDiagram|ShowUmlDiagram|ShowArchitectureDiagram|ShowTypeDependencyDiagram|SaveProjectDiagram|Rider\.Diagram|UML)' },
    @{ Module = "文档与富文本";          Regex = '^(Documentation|Markdown|TextEditorWithPreview|WysMd|Images|Jcef|Image|ExternalJavaDoc|ToggleRenderedDocPresentation)' },
    @{ Module = "外部系统与构建";        Regex = '^(ExternalSystem|Maven|Frontend|Rider|CLion|Kotlin|NuGet|BigDataTools|Servers|RemoteServers|ServiceView|TW|SettingsSync|performancePlugin|Performance|plugins|plugin|WelcomeScreen|NonModalWelcomeScreen|fontEditorPreview|CIDR|IDEtalk|CodeVision|EmojiPicker|UniversalFileChooser|FileChooser|NextEdit\.|NonModalWindow|Arrangement|Floating|CodeFloatingToolbar|CodeReview|TextComponent|ToggleSmartMode|FileEditor|BDI|GridGeoViewer|com\.|org\.|main\.|context\.|next\.|ml\.)' }
)
```

### 2.3 复算命令

在仓库根目录执行（生成总览 / 明细 / 未实现 / 附录四个片段，附录 2866 行由脚本从清单生成，不手抄）：

```powershell
pwsh -File $env:TEMP\ds-coverage\build.ps1 -RepoPath .
```

脚本退出前自校验并在控制台输出：清单 action 总数、已实现 / 部分 / 未实现条数、状态数合计、各模块条数与覆盖率，并断言：

- 清单总数 = 2866；
- 各模块条数合计 = 清单总数；
- 已实现 + 部分 + 未实现 = 清单总数。

不依赖台账的清单条数独立复算（仅核对基线规模）：

```powershell
$lines = Get-Content docs/datagrip-actions.txt
$actions = $lines[5..($lines.Count - 1)] | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne "" }
$actions.Count   # 必须为 2866
```

## 3. 已实现 / 部分明细表

仅列入有证据支撑的 action；“证据”列为 file:line 或确切菜单 / 命令文案；“功能编号”对应 `docs/features.md` 的 F0x-n 条目，无对应编号记“—”。

| action id | DataSurf 对应项 | 证据 | 功能编号 |
| --- | --- | --- | --- |
| LocalHistory.ShowHistory | 文件本地历史 | FileHistoryWindow.cs:37 标题“本地历史” | F44 |
| Console.TableResult.AddRow | 插入行 | InsertRowWindow.cs:26 标题“插入行” | F08 |
| Console.TableResult.AggregateView | 分组统计视图 | ResultGridView.cs:887 菜单“按当前列分组统计…” | F05-262 |
| Console.TableResult.CloneRow | 复制行（预填插入） | ResultGridView.cs:849 菜单“复制行…”；InsertRowWindow.cs:26 | F08 |
| Console.TableResult.ColumnLocalFilterClearAll | 清除列筛选 | ResultGridView.cs:876 菜单“清除当前列筛选” | F05-261 |
| Console.TableResult.ColumnLocalFilterWithCell | 按单元格值筛选 | ResultGridView.cs:873 菜单“只显示当前单元格值” | F05-261 |
| Console.TableResult.ColumnsList | 列面板 | ShellWindow.cs:1850 菜单“列…”；GridColumnsWindow.cs:18 | F05-240 |
| Console.TableResult.ColumnsList.CopyNames | 复制列名 | GridColumnsWindow.cs:48 “已复制 N 个列名” | F05-241 |
| Console.TableResult.ColumnsList.CopyNamesAndTypes | 复制列名与类型 | GridColumnsWindow.cs:56 “已复制 N 列的名称与类型” | F05-241 |
| Console.TableResult.ColumnsList.PinSelected | 固定选中列 | ResultGridView.cs:896 “冻结到当前列” | F05-243 |
| Console.TableResult.ColumnsList.UnpinAll | 取消全部固定 | ShellWindow.cs:1882 “取消全部固定” | F05-243 |
| Console.TableResult.ColumnSortAddAsc | 追加升序排序 | ResultGridView.cs:1666 菜单“追加本页升序” | F05-264 |
| Console.TableResult.ColumnSortAddDesc | 追加降序排序 | ResultGridView.cs:1668 菜单“追加本页降序” | F05-264 |
| Console.TableResult.ColumnSortAsc | 本页升序 | ResultGridView.cs:1652 菜单“本页升序（不重查）” | F21 |
| Console.TableResult.ColumnSortDesc | 本页降序 | ResultGridView.cs:1658 菜单“本页降序（不重查）” | F21 |
| Console.TableResult.ColumnSortReset | 清除本地排序 | ResultGridView.cs:908 菜单“清除本地排序” | F21 |
| Console.TableResult.ColumnVisibility | 列可见性 | ShellWindow.cs:2643 “列可见性”菜单组 | F21 |
| Console.TableResult.CompareCells | 比较单元格 | ResultGridView.cs:822 菜单“比较单元格…”；CellCompareWindow.cs:18 | F05-258 |
| Console.TableResult.Copy | 复制值 | ResultGridView.cs:710 菜单“复制值” | F05 |
| Console.TableResult.CopyAggregatorResult | 复制聚合结果 | ResultGridView.cs:920 菜单“复制聚合结果” | F05-269 |
| Console.TableResult.CopyColumnName | 复制列名清单 | ResultGridView.cs:935 菜单“复制列名清单” | F05-281 |
| Console.TableResult.CopyQueryToClipboard | 复制结果查询 SQL | ShellWindow.cs:1897 菜单“复制结果查询” | F05-239 |
| Console.TableResult.CountRows | 统计行数 | ResultGridView.cs:911 菜单“统计行数”；F05-287 可取消 | F05-268 |
| Console.TableResult.EditFilterCriteria | 本页筛选 | ResultGridView.cs:777 菜单“筛选”组 | F21 |
| Console.TableResult.EditMaximized.ToggleFormattedMode | JSON/XML 格式化 | CellTextWindow.cs:44 “格式化”按钮；:93 仅 JSON/XML | F05-272 |
| Console.TableResult.EditMaximized.ToggleSoftWrap | 最大化自动换行 | CellTextWindow.cs:40 “自动换行”开关 | F05-271 |
| Console.TableResult.EditOrdering | 本地排序 | ResultGridView.cs:1032 本页排序 | F21 |
| Console.TableResult.EditValue | 编辑值 | ResultGridView.cs:831 菜单“编辑值” | F08 |
| Console.TableResult.ExportToClipboard | 导出结果 | ShellWindow.cs:1504 “导出结果”；ResultGridView.cs:994 “导出为…” | F06 |
| Console.TableResult.Find | 在结果中查找 | ShellWindow.cs:1844 菜单“在结果中查找…” | F05-237 |
| Console.TableResult.FindInGrid | 查找下一个 | ShellWindow.cs:9585 FindInGridAsync；features.md F05-238 | F05-238 |
| Console.TableResult.FirstPage | 第一页 | ShellWindow.cs:1888 菜单“第一页” | F05-278 |
| Console.TableResult.GotoReferencedResult | 外键跳转被引用行 | ShellWindow.cs:8445 “外键跳转：打开被引用的表” | F32 |
| Console.TableResult.GotoReferencingResult | 反向引用行 | ResultGridView.cs:852 菜单“查找引用当前行的表…”；ReferencingWindow.cs:19 | F05-263 |
| Console.TableResult.HideColumn | 隐藏当前列 | ResultGridView.cs:867 菜单“隐藏当前列” | F21 |
| Console.TableResult.HideOtherColumns | 隐藏其他列 | ResultGridView.cs:870 菜单“隐藏其他列” | F05-260 |
| Console.TableResult.ImportTable | 导入数据 | ImportWindow.cs:61 标题“导入数据”；SchemaTree.cs:1856 | F23 |
| Console.TableResult.InsertRandomUUID | 插入随机 UUID | ResultGridView.cs:845 菜单“插入随机 UUID” | F05-266 |
| Console.TableResult.LastPage | 最后一页 | ShellWindow.cs:1891 菜单“最后一页” | F05-278 |
| Console.TableResult.LoadFullCell | 大对象查看 | ResultGridView.cs:803 菜单“查看大对象…”；LargeObjectWindow.cs:30 | F38 |
| Console.TableResult.MaximizeEditingCell | 最大化当前单元格 | ShellWindow.cs:1851 菜单“最大化当前单元格…”；CellTextWindow.cs:20 | F05-246 |
| Console.TableResult.NextPage | 下一页 | ShellWindow.cs:1890 菜单“下一页” | F05-244 |
| Console.TableResult.PinColumns | 冻结列 | ResultGridView.cs:896；ShellWindow.cs:2707 “冻结前 N 列” | F05-243 |
| Console.TableResult.PinColumnsUpToHere | 冻结到当前列 | ResultGridView.cs:896 | F05-243 |
| Console.TableResult.PreviewDml | DML 预览 | ShellWindow.cs:1895 菜单“预览 DML…”；ShowEditDmlPreview ShellWindow.cs:9920 | F05-245 |
| Console.TableResult.PreviousPage | 上一页 | ShellWindow.cs:1889 菜单“上一页” | F05-244 |
| Console.TableResult.RenameColumn | 重命名列 | ResultGridView.cs:857 菜单“重命名列…” | F05-259 |
| Console.TableResult.RenameTab | 重命名查询页签 | ShellWindow.cs:1558 菜单“重命名页签…”；自检 RENAMETAB ShellWindow.cs:9649 | F07-42 |
| Console.TableResult.ResetView | 重置视图 | ResultGridView.cs:945 “重置视图”；整表重置 ResultGridView.cs:1872 | F05-256 |
| Console.TableResult.RevertSelected | 撤销当前行改动 | ResultGridView.cs:839 菜单“撤销当前行改动” | F08 |
| Console.TableResult.SaveLobAs | LOB 二进制另存 | features.md F05-254；LargeObjectWindow.cs:30 | F05-254 |
| Console.TableResult.SelectColumn | 复制当前列 | ResultGridView.cs:926 菜单“复制当前列（每行一个值）” | F05-276 |
| Console.TableResult.SelectRow | 复制当前行 | ResultGridView.cs:923 菜单“复制当前行（制表分隔）” | F05-276 |
| Console.TableResult.SetNull | 设为 NULL | ResultGridView.cs:832 菜单“设为 NULL” | F08 |
| Console.TableResult.ShowAllColumns | 显示全部列 | ResultGridView.cs:942 菜单“显示全部列” | F21 |
| Console.TableResult.ShowChart | 结果图表 | ShellWindow.cs:1847 菜单“图表视图…”；GridChartWindow.cs:21 | F05-252 |
| Console.TableResult.ShowInEditor | 在编辑器中打开单元格 | ResultGridView.cs:812 菜单“在编辑器中打开” | F05-257 |
| Console.TableResult.ShowQuery | 查看当前页 SQL | ShellWindow.cs:1898/1900 “显示结果查询…”InfoWindow“结果查询” | F05-284 |
| Console.TableResult.ShowQueryForResultSet | 查看结果集 SQL | ShellWindow.cs:1900 InfoWindow“结果查询” | F05-284 |
| Console.TableResult.ShowRecordView | 记录视图 | ShellWindow.cs:1846 菜单“记录视图…”；GridRecordWindow.cs:19 | F05-239 |
| Console.TableResult.Submit | 提交待提交改动 | ResultGridView.cs:1211 提交/撤销记账；ShellWindow.cs:1316 提交事务 | F08 |
| Console.TableResult.SwitchTo.ChartView | 切到图表视图 | GridChartWindow.cs:21 标题“图表视图” | F05-252 |
| Console.TableResult.ToggleRecordView | 记录视图开关 | ShellWindow.cs:1846；GridRecordWindow.cs:19 | F05-239 |
| Console.TableResult.Transpose | 转置视图 | ShellWindow.cs:1848 菜单“转置视图…”；GridTransposeWindow.cs:16 | F05-255 |
| Console.TableResult.UnpinAllColumns | 取消冻结 | ResultGridView.cs:899 “取消冻结”；ShellWindow.cs:2710 | F05-243 |
| Console.TableResult.ViewAsExtractor | 提取器视图 | ResultGridView.cs:968 菜单“以提取器查看…”；GridExtractorWindow.cs:22 | F05-274 |
| Console.TableResult.ViewAsTable | 表格视图 | ResultGridView 主结果视图 | F05 |
| Console.TableResult.ViewAsTreeTable | 树形表视图 | ResultGridView.cs:951 菜单“树形表视图…”；GridTreeWindow.cs:20 | F05-265 |
| Console.Execute | 执行整个脚本 | ShellWindow.cs:1919 菜单“执行整个脚本” | F04 |
| Console.History.Browse | 执行历史面板 | ShellWindow.cs:1770 “执行历史”；HistoryPanel.cs:34 | F33 |
| Console.History.Next | 历史下一条 | features.md 附录B F04-1969“查询历史上下条” | F04-1969 |
| Console.History.Previous | 历史上一条 | features.md 附录B F04-1970 | F04-1970 |
| Console.Jdbc.Cancel | 停止执行 | ShellWindow.cs:1922 菜单“停止执行” | F04 |
| Console.Jdbc.Execute | 执行光标处语句 | ShellWindow.cs:1918 菜单“执行光标处语句 F5” | F04 |
| Console.Jdbc.Execute.Selection | 执行选中内容 | ShellWindow.cs:3680 提示“执行光标处语句或选中内容” | F04 |
| Console.Jdbc.ExplainAnalyse | Analyze 执行计划 | ShellWindow.cs:1921 菜单“执行计划（Analyze + Buffers）…” | F10 |
| Console.Jdbc.ExplainPlan | 查看执行计划 | ShellWindow.cs:1920 菜单“执行计划…”；PlanView.cs:55 “树形”页 | F10 |
| Console.Jdbc.ExplainPlan.CopyToBuffer | 复制计划文本 | PlanView.cs:67 “复制计划文本”按钮 | F10 |
| Console.Jdbc.ExplainPlan.Raw | 计划原始文本页 | PlanView.cs:56 “原始”页按钮 | F10 |
| Console.Jdbc.ToggleParameters | 参数面板 | ParameterDialog.cs:20 标题“参数” | F22 |
| Console.Transaction.Commit | 提交事务 | ShellWindow.cs:1316 “提交” | F05-288 |
| Console.Transaction.Rollback | 回滚事务 | ShellWindow.cs:1317 “回滚” | F05-288 |
| CodeCompletion | 代码补全 | SqlCompletionProvider.cs:9 补全候选（表列/表名/关键字/函数），无类型推导 | F20 |
| CommentByBlockComment | 切换块注释 | ShellWindow.cs:1704 菜单“切换块注释 Ctrl+Shift+/” | F20 |
| CommentByLineComment | 切换行注释 | ShellWindow.cs:1682 菜单“切换行注释 Ctrl+/” | F20 |
| EditorDeleteLine | 删除当前行 | ShellWindow.cs:1675 菜单“删除当前行 Ctrl+Shift+K” | F04 |
| EditorDuplicate | 复制选中或当前行 | ShellWindow.cs:1674 菜单“复制选中或当前行 Ctrl+D” | F04 |
| EditorIndentSelection | 增加缩进 | ShellWindow.cs:1729 菜单“增加缩进 Ctrl+]” | F04 |
| EditorJoinLines | 合并行 | ShellWindow.cs:1706 菜单“合并行 Ctrl+Shift+J” | F04 |
| EditorSortLines | 按字母排序选中行 | ShellWindow.cs:1708 菜单“按字母排序选中行” | F04 |
| EditorSplitLine | 在光标处断行 | ShellWindow.cs:1707 菜单“在光标处断行” | F04 |
| EditorToggleCase | 切换大小写 | ShellWindow.cs:1705 菜单“切换大小写 Ctrl+Shift+U” | F04 |
| EditorToggleShowLineNumbers | 显示/隐藏行号 | ShellWindow.cs:1824 菜单“显示 / 隐藏行号” | F04 |
| EditorUnindentSelection | 减少缩进 | ShellWindow.cs:1730 菜单“减少缩进 Ctrl+[” | F04 |
| GotoLine | 转到编辑器行 | ShellWindow.cs:1685 菜单“转到行…Ctrl+L” | F04 |
| GotoNextBookmark | 下一个书签 | ShellWindow.cs:7831 命令“下一个书签” | — |
| GotoPreviousBookmark | 上一个书签 | ShellWindow.cs:7832 命令“上一个书签” | — |
| InsertLiveTemplate | SQL 模板插入 | ShellWindow.cs:2584 “SQL 模板”菜单；SqlTemplates.cs | F20 |
| MoveLineDown | 下移当前行 | ShellWindow.cs:1677 菜单“下移当前行 Alt+Down” | F04 |
| MoveLineUp | 上移当前行 | ShellWindow.cs:1676 菜单“上移当前行 Alt+Up” | F04 |
| ReformatCode | 格式化 SQL | ShellWindow.cs:1662 菜单“格式化 SQL Ctrl+Alt+L” | F20 |
| ReopenClosedTab | 恢复关闭的查询页 | ShellWindow.cs:7825 命令“恢复关闭的查询页 Ctrl+Shift+T” | F07 |
| SaveAll | 全部保存 | ShellWindow.cs:7880 命令面板“全部保存” | F07 |
| DatabaseView.AddSchemasAction | 选择显示的 schema | SchemaTree.cs:1085 菜单“选择显示的 schema…” | F03 |
| DatabaseView.Alterations.ModifyObject | 修改表… | SchemaTree.cs:1524 菜单“修改表…” | F24 |
| DatabaseView.Alterations.TruncateTableAction | 生成 TRUNCATE 脚本 | SchemaTree.cs:1821 菜单“生成 TRUNCATE”（仅生成脚本不执行） | F03-15 |
| DatabaseView.CopyAction | 复制名称 | SchemaTree.cs:806 菜单“复制名称” | F03 |
| DatabaseView.CopyDdlAction | 复制 DDL | SchemaTree.cs:1662 菜单“复制 DDL” | F03-10 |
| DatabaseView.FilterAction | 结构树筛选 | ShellWindow.cs:2521 菜单“筛选…” | F03 |
| DatabaseView.HideSchemasAction | 隐藏此模式 | SchemaTree.cs:1402 菜单“隐藏此模式” | F03 |
| DatabaseView.PropertiesAction | 快速文档 | SchemaTree.cs:1742 菜单“快速文档”；QuickDocPanel.cs:10 | F42 |
| DatabaseView.QualifyIdentifierAction | 复制限定名 | SchemaTree.cs:1634 菜单“复制限定名” | F03-9 |
| DatabaseView.Refresh | 刷新结构树 | SchemaTree.cs:771 菜单“刷新” | F03 |
| DatabaseView.ShowDiff | 结构比较 | SchemaCompareWindow.cs:43 标题“比较结构” | F25 |
| sql.SelectCurrentStatement | 选中当前语句 | ShellWindow.cs:1693 菜单“选中当前语句” | F04 |
| ActivateServicesToolWindow | 会话与锁面板 | ShellWindow.cs:7915 命令“会话与锁”；SessionsWindow.cs:35 | F26 |
| ActivateStructureToolWindow | 大纲面板开关 | ShellWindow.cs:1765 “文件大纲”复选 | F43 |
| FileStructurePopup | 文件大纲 | OutlinePanel.cs:41 “大纲”；ShellWindow.cs:1765 “文件大纲” | F43 |
| FindUsages | 查找用法 | SchemaTree.cs:1753 菜单“查找用法” | F03-12 |
| GotoBookmark1 | 跳到编号书签 1 | ShellWindow.cs:2145 “Ctrl+1” | — |
| GotoBookmark2 | 跳到编号书签 2 | ShellWindow.cs:2145 “Ctrl+2” | — |
| GotoBookmark3 | 跳到编号书签 3 | ShellWindow.cs:2145 “Ctrl+3” | — |
| GotoBookmark4 | 跳到编号书签 4 | ShellWindow.cs:2145 “Ctrl+4” | — |
| GotoBookmark5 | 跳到编号书签 5 | ShellWindow.cs:2145 “Ctrl+5” | — |
| GotoBookmark6 | 跳到编号书签 6 | ShellWindow.cs:2145 “Ctrl+6” | — |
| GotoBookmark7 | 跳到编号书签 7 | ShellWindow.cs:2145 “Ctrl+7” | — |
| GotoBookmark8 | 跳到编号书签 8 | ShellWindow.cs:2145 “Ctrl+8” | — |
| GotoBookmark9 | 跳到编号书签 9 | ShellWindow.cs:2145 “Ctrl+9” | — |
| SearchEverywhere | 全局搜索面板 | ShellWindow.cs:1736 菜单“搜索…Ctrl+K”；SearchPalette.cs:35 | F19 |
| SearchEverywhere.SelectItem | 选中条目执行 | SearchPalette.cs:20 列表回车执行 | F19 |
| ShowBookmarks | 书签列表 | ShellWindow.cs:7833 命令“书签列表”；:2153 “编号书签列表…” | — |
| ToggleBookmark | 切换书签 | ShellWindow.cs:7830 命令“切换书签 F11” | — |
| ToggleBookmark1 | 设置编号书签 1 | ShellWindow.cs:2142 “Ctrl+Shift+1” | — |
| ToggleBookmark2 | 设置编号书签 2 | ShellWindow.cs:2142 “Ctrl+Shift+2” | — |
| ToggleBookmark3 | 设置编号书签 3 | ShellWindow.cs:2142 “Ctrl+Shift+3” | — |
| ToggleBookmark4 | 设置编号书签 4 | ShellWindow.cs:2142 “Ctrl+Shift+4” | — |
| ToggleBookmark5 | 设置编号书签 5 | ShellWindow.cs:2142 “Ctrl+Shift+5” | — |
| ToggleBookmark6 | 设置编号书签 6 | ShellWindow.cs:2142 “Ctrl+Shift+6” | — |
| ToggleBookmark7 | 设置编号书签 7 | ShellWindow.cs:2142 “Ctrl+Shift+7” | — |
| ToggleBookmark8 | 设置编号书签 8 | ShellWindow.cs:2142 “Ctrl+Shift+8” | — |
| ToggleBookmark9 | 设置编号书签 9 | ShellWindow.cs:2142 “Ctrl+Shift+9” | — |
| Console.TableResult.Reload | 重新执行结果查询 | ShellWindow.cs:1905 菜单；`ReloadCurrentResultAsync` | F05-290 |
| Console.TableResult.ToggleFilters | 显示 / 隐藏筛选行 | ShellWindow.cs:1910；ResultGridView.cs:131（仅表头漏斗入口显隐） | F05-291 |
| Console.TableResult.ColumnLocalFilter | 按列条件筛选… | ShellWindow.cs:1909；ResultGridView.cs:867、SetColumnCondition | F05-292 |
| Console.TableResult.ColumnsList.RestoreOriginalOrder | 恢复列原始顺序 | ShellWindow.cs:1906；ResultGridView.cs:1007、RestoreOriginalOrder | F05-293 |
| Console.TableResult.ColumnsList.UnpinSelected | 取消当前列固定 | ShellWindow.cs:1907；ResultGridView.cs:1010、UnpinSelectedColumn | F05-294 |
| Console.TableResult.ClearCell | 清空当前单元格改动 | ShellWindow.cs:1908；ResultGridView.cs:1013、ClearCurrentCellEdit | F05-295 |
| Console.TableResult.SetDefault | 置默认值（预览 UPDATE，提交走 `col = DEFAULT`） | ShellWindow.cs:1912；ResultGridView.cs:31 DefaultCellValue；UpdatePlanner.PlanWithDefaults | F05-296 |
| Console.TableResult.SubmitAndCommit | 提交修改并结束事务 | ShellWindow.cs:1913、SubmitAndCommitAsync | F05-297 |
| Console.TableResult.ShowQueryForResultSet.Execute | 在编辑器打开并执行结果查询 | ShellWindow.cs:1914、OpenAndExecuteResultSetQueryAsync | F05-298 |
| Console.TableResult.ShowQueryForResultSet.Highlight | 高亮编辑器中的结果查询 | ShellWindow.cs:1915、HighlightResultSetQuery | F05-299 |
| DatabaseView.QuoteIdentifierAction | 复制带引号限定名 / 列名 / 名称 | SchemaTree.cs:1659、:1489；CatalogWindow.cs:133 | F03-19 |
| DatabaseView.UnquoteIdentifierAction | 去除名称引号 | SchemaTree.cs:1668 | F03-20 |
| DatabaseView.CopyDdlFromDbAction | 复制服务器原文 DDL | SchemaTree.cs:1681 | F03-21 |
| DatabaseView.ExecuteRoutine | 生成调用语句 | SchemaTree.cs:1937、:1940；SchemaActions.RoutineCall | F03-22 |
| DatabaseView.ExpandColumnList | 展开列清单 | SchemaTree.cs:1863、ExpandColumnsAsync | F03-23 |
| DatabaseView.ForceRefresh | 强制刷新（重读元数据） | SchemaTree.cs:1767、ForceRefreshAsync | F03-24 |
| DatabaseView.ShowContentDiff | 与另一张表比较内容… | SchemaTree.cs:1867；TableDocument.cs:318 | F03-25 |
| DatabaseView.CopyTable | 复制表 → 建表脚本（空表 / 含数据） | SchemaTree.cs:1924/1926；SchemaActions.CopyTableAs | F03-26 |
| DatabaseView.ModelStatistics | 模型统计… | SchemaTree.cs:1401；SchemaActions.CountByKind | F03-27 |


## 4. 未实现清单

按模块列出未实现条数与代表性 action id；整模块无任何已实现 / 部分条目标注“整模块未实现”。未实现不逐条编理由。

- **版本控制与本地历史**：未实现 328 条 ；代表性 id：ActivityView.CreatePatch、ActivityView.Revert、ActivityView.RevertDifferences、ActivityView.ShowSystemLabelsAction、Annotate、AnnotateStackTraceAction.show.files.modification.info、ChangesView.AddUnversioned、ChangesView.ApplyPatch
- **调试与运行**：未实现 154 条 （整模块未实现）；代表性 id：AddBreakpoint、AddConditionalBreakpoint、AddLoggingBreakpoint、AllRunConfigurationsToggle、AnalyzeHeapDumpSnapshot、AttachProfilerToLocalProcess、CaptureCPUUsageData、CaptureMemorySnapShot
- **结果网格**：未实现 51 条 ；代表性 id：Console.TableResult.AddColumn、Console.TableResult.ChangeCellEditorFileEncoding、Console.TableResult.ChangeCellEditorLanguage、Console.TableResult.ChangeColumnLanguage、Console.TableResult.CloneColumn、Console.TableResult.CloseChart、Console.TableResult.CopyAggregator、Console.TableResult.CopyAggregator.Settings
- **控制台与 SQL 执行**：未实现 25 条 ；代表性 id：Console.DbmsOutput、Console.Execute.Multiline、Console.File.Duplicate、Console.Jdbc.BrowseHistory、Console.Jdbc.Debug、Console.Jdbc.Execute.2、Console.Jdbc.Execute.3、Console.Jdbc.Execute.Snippet
- **内置文本编辑**：未实现 8 条 （整模块未实现）；代表性 id：$Copy、$Cut、$Delete、$Paste、$Redo、$SearchWeb、$SelectAll、$Undo
- **平台通用编辑器动作**：未实现 1064 条 ；代表性 id：About、AddAfterLineEndInlayInternal、AddBom、AddCellPromoAction、AddGroupToTestSchemeAction、AddInlayBlockInternal、AddInlayInternal、ApplyFixedWindowSize
- **数据库结构浏览**：未实现 133 条 ；代表性 id：Database.DdlEditor.HideDdlOptions、Database.DdlEditor.ResetDdlOptions、Database.DdlEditor.Schema.CopyToClipboard、Database.DdlEditor.Schema.OpenInConsole、Database.DdlEditor.Schema.SaveToFile、Database.DdlEditor.ToggleDdlOptionsVisibility、Database.JoinAcrossDataSources、Database.Output.ChooseClient
- **搜索与导航**：未实现 191 条 ；代表性 id：ActivateAIAssistantToolWindow、ActivateBookmarksToolWindow、ActivateCommitToolWindow、ActivateDebugToolWindow、ActivateFavoritesToolWindow、ActivateFindToolWindow、ActivateHierarchyToolWindow、ActivateNuGetToolWindow
- **图表与图示**：未实现 121 条 （整模块未实现）；代表性 id：chart-demo、Charts.ExportChartToPng、Charts.ShowChartSettings、Charts.ShowSeriesSettings、Diagram.AnalyzeGraph.AutoClustering、Diagram.AnalyzeGraph.DropCentralityValues、Diagram.AnalyzeGraph.DropClustering、Diagram.AnalyzeGraph.DropFocus
- **外部系统与构建**：未实现 263 条 （整模块未实现）；代表性 id：Arrangement.Alias.Rule.Add、Arrangement.Alias.Rule.Edit、Arrangement.Alias.Rule.Match.Condition.Move.Down、Arrangement.Alias.Rule.Match.Condition.Move.Up、Arrangement.Alias.Rule.Remove、Arrangement.Custom.Token.Rule.Edit、Arrangement.Rule.Add、Arrangement.Rule.Edit
- **文档与富文本**：未实现 77 条 （整模块未实现）；代表性 id：Documentation.Back、Documentation.EditSource、Documentation.Forward、Documentation.KeepTab、Documentation.ToggleAutoShow、Documentation.ToggleAutoUpdate、Documentation.ToggleShowInPopup、Documentation.ViewExternal
- **终端**：未实现 57 条 （整模块未实现）；代表性 id：Terminal.AiAgents.LaunchJunieCli、Terminal.ClearBuffer、Terminal.ClearPrompt、Terminal.CloseSession、Terminal.CloseTab、Terminal.CommandCompletion、Terminal.CommandCompletion.InsertSuggestion、Terminal.CommandCompletion.Invoke
- **AI 助手与会话**：未实现 234 条 （整模块未实现）；代表性 id：Activateair.chatToolWindow、Activateair.threadsToolWindow、AgentPrompt.AddToAgentContext、AgentPrompt.AddToAgentContext.BackendVcs、AgentPrompt.AskAI、AgentPrompt.OpenGlobalPalette、AgentPrompt.OpenGlobalPaletteAutoSelect、AgentPrompt.OpenScratchAsPrompt


## 5. 方法与局限

1. **映射性质**：本台账是“基线清单映射”：只证明 DataSurf 存在与该 action 对应的入口或能力，未逐条验证交互路径、边界条件、分支与异常处理，不等价于行为等价证明。
2. **匹配依据**：分组靠 id 命名前缀规则；功能匹配靠代码文案检索与功能文档条目。DataGrip action id 与其界面文案并非一一对应，语义相近但无文案 / 文档证据支撑的，一律记未实现。
3. **收窄口径**：已列入“部分”的动作，核心路径可用，但 DataSurf 主动砍掉了分支或口径（如无类型推导、仅统计已加载行、仅 PostgreSQL 会话视图、导入无建表推导等），收窄边界以 `docs/features.md` 对照表为准。
4. **定位内不做的模块**：内置 AI 助手 / 智能体会话、版本控制、终端仿真、调试器与运行配置、Markdown / 富文本编辑、外部构建系统与部署、图表图编排（Graph / Diagram / UML 导出分析）等，在 DataSurf 当前定位内不做，整模块记未实现；这与 `docs/features.md` 对照表“不做 / 主动替换”行一致。
5. **后续回填**：每补一项能力，须在证据台账回填 file:line / 菜单文案 / F 编号后，再把对应 action 从未实现改为已实现 / 部分；覆盖率数字必须能从附录逐条状态重新加总复算。
6. **未覆盖项类型**：清单中含一批平台内部调试、插件内部统计、欢迎页 / 工具窗布局类 action，DataSurf 无对应界面面，记未实现；本表不逐条解释。

## 附录 A. 全部 2866 条逐条状态表

由脚本从 `docs/datagrip-actions.txt` 与第 2.2 节规则生成；状态列取值：已实现 / 部分 / 未实现。

| action id | 模块 | 状态 |
| --- | --- | --- |
| $Copy | 内置文本编辑 | 未实现 |
| $Cut | 内置文本编辑 | 未实现 |
| $Delete | 内置文本编辑 | 未实现 |
| $Paste | 内置文本编辑 | 未实现 |
| $Redo | 内置文本编辑 | 未实现 |
| $SearchWeb | 内置文本编辑 | 未实现 |
| $SelectAll | 内置文本编辑 | 未实现 |
| $Undo | 内置文本编辑 | 未实现 |
| About | 平台通用编辑器动作 | 未实现 |
| ActivateAIAssistantToolWindow | 搜索与导航 | 未实现 |
| Activateair.chatToolWindow | AI 助手与会话 | 未实现 |
| Activateair.threadsToolWindow | AI 助手与会话 | 未实现 |
| ActivateBookmarksToolWindow | 搜索与导航 | 未实现 |
| ActivateCommitToolWindow | 搜索与导航 | 未实现 |
| ActivateDebugToolWindow | 搜索与导航 | 未实现 |
| ActivateFavoritesToolWindow | 搜索与导航 | 未实现 |
| ActivateFindToolWindow | 搜索与导航 | 未实现 |
| ActivateHierarchyToolWindow | 搜索与导航 | 未实现 |
| ActivateNuGetToolWindow | 搜索与导航 | 未实现 |
| ActivateProblemsViewToolWindow | 搜索与导航 | 未实现 |
| ActivateProjectToolWindow | 搜索与导航 | 未实现 |
| ActivateRunToolWindow | 搜索与导航 | 未实现 |
| ActivateServicesToolWindow | 搜索与导航 | 部分 |
| ActivateStructureToolWindow | 搜索与导航 | 部分 |
| ActivateTerminalToolWindow | 搜索与导航 | 未实现 |
| ActivateUnitTestsToolWindow | 搜索与导航 | 未实现 |
| ActivateVersionControlToolWindow | 搜索与导航 | 未实现 |
| ActivityView.CreatePatch | 版本控制与本地历史 | 未实现 |
| ActivityView.Revert | 版本控制与本地历史 | 未实现 |
| ActivityView.RevertDifferences | 版本控制与本地历史 | 未实现 |
| ActivityView.ShowSystemLabelsAction | 版本控制与本地历史 | 未实现 |
| AddAfterLineEndInlayInternal | 平台通用编辑器动作 | 未实现 |
| AddAnotherBookmark | 搜索与导航 | 未实现 |
| AddBom | 平台通用编辑器动作 | 未实现 |
| AddBreakpoint | 调试与运行 | 未实现 |
| AddCellPromoAction | 平台通用编辑器动作 | 未实现 |
| AddConditionalBreakpoint | 调试与运行 | 未实现 |
| AddGroupToTestSchemeAction | 平台通用编辑器动作 | 未实现 |
| AddInlayBlockInternal | 平台通用编辑器动作 | 未实现 |
| AddInlayInternal | 平台通用编辑器动作 | 未实现 |
| AddLoggingBreakpoint | 调试与运行 | 未实现 |
| AgentPrompt.AddToAgentContext | AI 助手与会话 | 未实现 |
| AgentPrompt.AddToAgentContext.BackendVcs | AI 助手与会话 | 未实现 |
| AgentPrompt.AskAI | AI 助手与会话 | 未实现 |
| AgentPrompt.OpenGlobalPalette | AI 助手与会话 | 未实现 |
| AgentPrompt.OpenGlobalPaletteAutoSelect | AI 助手与会话 | 未实现 |
| AgentPrompt.OpenScratchAsPrompt | AI 助手与会话 | 未实现 |
| AgentSessionGenUi.OpenInBrowser | AI 助手与会话 | 未实现 |
| AgentSessionGenUi.OpenInEditor | AI 助手与会话 | 未实现 |
| AgentSessionGenUi.OpenInSplit | AI 助手与会话 | 未实现 |
| AgentSessionGenUi.ShowInSessionView | AI 助手与会话 | 未实现 |
| AgentSessionGenUi.ToggleCollapsed | AI 助手与会话 | 未实现 |
| AgentSessionPreset.Manage | AI 助手与会话 | 未实现 |
| AgentThreads.ArchiveThreadFromEditorTab | AI 助手与会话 | 未实现 |
| AgentThreads.AttachProject | AI 助手与会话 | 未实现 |
| AgentThreads.Automations.Add | AI 助手与会话 | 未实现 |
| AgentThreads.Automations.Delete | AI 助手与会话 | 未实现 |
| AgentThreads.Automations.Disable | AI 助手与会话 | 未实现 |
| AgentThreads.Automations.Enable | AI 助手与会话 | 未实现 |
| AgentThreads.Automations.Open | AI 助手与会话 | 未实现 |
| AgentThreads.Automations.ShowAgentChat | AI 助手与会话 | 未实现 |
| AgentThreads.BindPendingAgentThreadFromEditorTab | AI 助手与会话 | 未实现 |
| AgentThreads.ChangedFiles.AttachNotes | AI 助手与会话 | 未实现 |
| AgentThreads.ChangedFiles.ToggleRead | AI 助手与会话 | 未实现 |
| AgentThreads.ChangedFilesViewOptions.GroupByDirectory | AI 助手与会话 | 未实现 |
| AgentThreads.ChangedFilesViewOptions.ShowPath | AI 助手与会话 | 未实现 |
| AgentThreads.ChangesView.GroupBy.AgentSession | AI 助手与会话 | 未实现 |
| AgentThreads.ChangesView.OpenAgentSession | AI 助手与会话 | 未实现 |
| AgentThreads.ClassicalTreeView | AI 助手与会话 | 未实现 |
| AgentThreads.CodeFlight | AI 助手与会话 | 未实现 |
| AgentThreads.CommitChanges | AI 助手与会话 | 未实现 |
| AgentThreads.DeleteUnversionedFiles | AI 助手与会话 | 未实现 |
| AgentThreads.DetachedCommitChanges | AI 助手与会话 | 未实现 |
| AgentThreads.DetachedRollbackChanges | AI 助手与会话 | 未实现 |
| AgentThreads.GoToSourceProjectFromEditorTab | AI 助手与会话 | 未实现 |
| AgentThreads.GoToSourceProjectFromToolbar | AI 助手与会话 | 未实现 |
| AgentThreads.Layout.AiFirst | AI 助手与会话 | 未实现 |
| AgentThreads.Layout.IdeFirst | AI 助手与会话 | 未实现 |
| AgentThreads.Layout.MoveToolWindowsLeft | AI 助手与会话 | 未实现 |
| AgentThreads.Layout.MoveToolWindowsRight | AI 助手与会话 | 未实现 |
| AgentThreads.Layout.PinChatInEditorTab | AI 助手与会话 | 未实现 |
| AgentThreads.Layout.SessionsToolwindow | AI 助手与会话 | 未实现 |
| AgentThreads.MainToolbar.InstallAgent | AI 助手与会话 | 未实现 |
| AgentThreads.MainToolbar.NewThread | AI 助手与会话 | 未实现 |
| AgentThreads.MultilineSessionView | AI 助手与会话 | 未实现 |
| AgentThreads.OpenAgentSessionsWindow | AI 助手与会话 | 未实现 |
| AgentThreads.OpenSessionInToolWindow | AI 助手与会话 | 未实现 |
| AgentThreads.OpenThreadByRef | AI 助手与会话 | 未实现 |
| AgentThreads.Play | AI 助手与会话 | 未实现 |
| AgentThreads.Refresh | AI 助手与会话 | 未实现 |
| AgentThreads.RenameThreadFromEditorTab | AI 助手与会话 | 未实现 |
| AgentThreads.ResetChangedFileAssignments | AI 助手与会话 | 未实现 |
| AgentThreads.RevertChanges | AI 助手与会话 | 未实现 |
| AgentThreads.SelectOpenedSession | AI 助手与会话 | 未实现 |
| AgentThreads.SelectSession | AI 助手与会话 | 未实现 |
| AgentThreads.SelectThreadInAgentThreads | AI 助手与会话 | 未实现 |
| AgentThreads.SessionFilters.Show.CodeNotes | AI 助手与会话 | 未实现 |
| AgentThreads.SessionToolWindow.AgentUi | AI 助手与会话 | 未实现 |
| AgentThreads.SessionToolWindow.Remove | AI 助手与会话 | 未实现 |
| AgentThreads.SessionToolWindow.ShowInAllFrames | AI 助手与会话 | 未实现 |
| AgentThreads.SessionView.AgentUi | AI 助手与会话 | 未实现 |
| AgentThreads.SessionView.PromptFileStructure | AI 助手与会话 | 未实现 |
| AgentThreads.ShowArchivedThreads | AI 助手与会话 | 未实现 |
| AgentThreads.ShowPreviousChat | AI 助手与会话 | 未实现 |
| AgentThreads.ShowSessions | AI 助手与会话 | 未实现 |
| AgentThreads.Solitaire | AI 助手与会话 | 未实现 |
| AgentThreads.SwitchSourceAndAgentThreadView | AI 助手与会话 | 未实现 |
| AgentThreads.ThreadOutline.CopyText | AI 助手与会话 | 未实现 |
| AgentThreads.ThreadOutline.ShowFullText | AI 助手与会话 | 未实现 |
| AgentThreads.ThreadOutline.StartNewThreadFromHere | AI 助手与会话 | 未实现 |
| AgentThreads.ToggleChangedFiles | AI 助手与会话 | 未实现 |
| AgentThreads.ToggleCurrentProjectOnly | AI 助手与会话 | 未实现 |
| AgentThreads.ToggleThreadCost | AI 助手与会话 | 未实现 |
| AgentThreads.ToolWindow.Footer.OpenAirSettings | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.Archive | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CodeNotes.Detach | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CodeNotes.Edit | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CodeNotes.GoTo | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CodeNotes.GoToSession | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CodeNotes.Remove | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CollectLogs | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CopyProjectPath | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CopySession | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CopySessionLink | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CopySessionPath | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CopyThreadId | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CreateChainedSession | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.CreateSessionFolder | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.DeleteSessionFolder | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.DetachProject | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.MarkSessionFolderDone | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.MarkUnread | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.More | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.Open | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.OpenInWeb | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.Redo | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.RemoveFromSessionFolder | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.Rename | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.RenameSessionFolder | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.SetSessionFolderMetadata | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.TogglePin | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.Unarchive | AI 助手与会话 | 未实现 |
| AgentThreads.TreePopup.Undo | AI 助手与会话 | 未实现 |
| AgentThreads.Workflows.AddSession | AI 助手与会话 | 未实现 |
| AgentThreads.Workflows.CreateManually | AI 助手与会话 | 未实现 |
| AgentThreads.Workflows.CreateWithAgent | AI 助手与会话 | 未实现 |
| AgentThreads.Workflows.OpenDirectory | AI 助手与会话 | 未实现 |
| AgentThreads.Workflows.OpenInvocationLog | AI 助手与会话 | 未实现 |
| AgentThreads.Workflows.OpenInvocationLogFromNotification | AI 助手与会话 | 未实现 |
| AgentThreads.Workflows.OpenSessionWorkflow | AI 助手与会话 | 未实现 |
| AIAssistantHubPopupAction | AI 助手与会话 | 未实现 |
| AIHub.InstallJunie | AI 助手与会话 | 未实现 |
| AIHub.NotInstalled.InlineCompletionSettings | AI 助手与会话 | 未实现 |
| AIOnboarding2Force | AI 助手与会话 | 未实现 |
| AIOnboarding2Reset | AI 助手与会话 | 未实现 |
| AIOnboarding2Show | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.ClearCachedRegistry | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.DebugChat | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.DumpBundle | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.ImportSessionEvents | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.OpenConfiguration | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.OpenSessionEvents | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.ResetClientState | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.RevealSessionEvents | AI 助手与会话 | 未实现 |
| Air.Acp.Debug.ShowAgentInstallationState | AI 助手与会话 | 未实现 |
| Air.Acp.ReportProblem | AI 助手与会话 | 未实现 |
| Air.AiAssistant.ImportChats | AI 助手与会话 | 未实现 |
| Air.AiAssistant.SwitchBack | AI 助手与会话 | 未实现 |
| Air.AirControl | AI 助手与会话 | 未实现 |
| Air.Chat.DecreaseFontSize | AI 助手与会话 | 未实现 |
| Air.Chat.IncreaseFontSize | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.AddContext | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.AddToQueue | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.Goal | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.NewLine | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.Send | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.SendButton | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.SendInNewSession | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.SendNow | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.Stop | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.SubmitSplitButton | AI 助手与会话 | 未实现 |
| Air.Chat.Prompt.Unqueue | AI 助手与会话 | 未实现 |
| Air.Cloud.SessionHeader.ApplyLocally | AI 助手与会话 | 未实现 |
| Air.Cloud.SessionHeader.ApplyLocallyMenu | AI 助手与会话 | 未实现 |
| Air.Cloud.SessionHeader.StartCodeReview | AI 助手与会话 | 未实现 |
| Air.CodeNotes.Card.Delete | AI 助手与会话 | 未实现 |
| Air.CodeNotes.Card.Edit | AI 助手与会话 | 未实现 |
| Air.CodeNotes.Card.Hide | AI 助手与会话 | 未实现 |
| Air.CodeNotes.ConfigureGutter | AI 助手与会话 | 未实现 |
| Air.CodeNotes.CreateNote | AI 助手与会话 | 未实现 |
| Air.CodeNotes.DumpEditorState | AI 助手与会话 | 未实现 |
| Air.CodeNotes.GutterSandbox | AI 助手与会话 | 未实现 |
| Air.CodeNotes.ToggleGutterIcon | AI 助手与会话 | 未实现 |
| Air.LocalLaunch.RevokeGrants | AI 助手与会话 | 未实现 |
| Air.MobileControl.Debug.SendTestPush | AI 助手与会话 | 未实现 |
| Air.MobileControl.OpenSettings | AI 助手与会话 | 未实现 |
| Air.MobileControl.ResetMachineIdentity | AI 助手与会话 | 未实现 |
| Air.Prompt.ContextUsage | AI 助手与会话 | 未实现 |
| Air.Prompt.History.Next | AI 助手与会话 | 未实现 |
| Air.Prompt.History.Previous | AI 助手与会话 | 未实现 |
| Air.Prompt.Library | AI 助手与会话 | 未实现 |
| Air.Prompt.MakeDefault | AI 助手与会话 | 未实现 |
| Air.Prompt.Pin | AI 助手与会话 | 未实现 |
| Air.Prompt.ResetEcoPromo | AI 助手与会话 | 未实现 |
| Air.Prompt.SelectModel | AI 助手与会话 | 未实现 |
| Air.Prompt.TogglePlanMode | AI 助手与会话 | 未实现 |
| Air.Prompt.Voice | AI 助手与会话 | 未实现 |
| Air.Prompt.Voice.Discard | AI 助手与会话 | 未实现 |
| Air.ResetClaudeSubscriptionTerminalNotice | AI 助手与会话 | 未实现 |
| Air.ResetShortcutTakeoverTooltips | AI 助手与会话 | 未实现 |
| Air.Sql.OpenGlobalPalette.Wrapper | AI 助手与会话 | 未实现 |
| Air.SqlCodeFence.Copy | AI 助手与会话 | 未实现 |
| Air.SqlCodeFence.RunQuery | AI 助手与会话 | 未实现 |
| Air.SubmitFeedback | AI 助手与会话 | 未实现 |
| Air.ThreadGui.AgentResponse.Copy | AI 助手与会话 | 未实现 |
| Air.ThreadGui.CodeFence.Copy | AI 助手与会话 | 未实现 |
| Air.ThreadGui.CodeFence.RunInTerminal | AI 助手与会话 | 未实现 |
| Air.ThreadGui.CodeFence.ToggleSoftWraps | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Copy | AI 助手与会话 | 未实现 |
| Air.ThreadGui.CopyPlan | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Edit.CopyPatch | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Edit.OpenFile | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Edit.SavePatch | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Edit.ShowDiff | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Edit.ToggleSoftWraps | AI 助手与会话 | 未实现 |
| Air.ThreadGui.EditMessage | AI 助手与会话 | 未实现 |
| Air.ThreadGui.FindInChat | AI 助手与会话 | 未实现 |
| Air.ThreadGui.ForkLatestTurn | AI 助手与会话 | 未实现 |
| Air.ThreadGui.GoalMetadata | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Image.CopyCode | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Image.CopyImage | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Image.Download | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Image.Expand | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Image.OpenInEditor | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Image.ShowDiagram | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Image.ShowSource | AI 助手与会话 | 未实现 |
| Air.ThreadGui.OpenInEditor | AI 助手与会话 | 未实现 |
| Air.ThreadGui.OpenSettings | AI 助手与会话 | 未实现 |
| Air.ThreadGui.SavePlan | AI 助手与会话 | 未实现 |
| Air.ThreadGui.ShowLargeIdleSessionBanner | AI 助手与会话 | 未实现 |
| Air.ThreadGui.Timestamp | AI 助手与会话 | 未实现 |
| Air.ThreadGui.TurnCost | AI 助手与会话 | 未实现 |
| Air.UI.Showcase | AI 助手与会话 | 未实现 |
| Air.UniversalSelector.Sandbox | AI 助手与会话 | 未实现 |
| Air.Vcs.CommitMessageSettingsArrow | AI 助手与会话 | 未实现 |
| Air.Vcs.GenerateCommitMessage | AI 助手与会话 | 未实现 |
| Air.Vcs.PreviewCommitMessagePrompt | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.Add | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.CommitAndPush | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.DefaultList | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.Delete | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.GenerateMessage | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.IncludeOnly | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.MoveToList | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.NewList | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.Options | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.Push | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.Refresh | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.RemoveList | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.RenameList | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.Review | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.Rollback | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.UndoAdd | AI 助手与会话 | 未实现 |
| Air.Worktree.Commit.ViewBranch | AI 助手与会话 | 未实现 |
| Air.Worktree.SessionHeader.Commit | AI 助手与会话 | 未实现 |
| Air.Worktree.SessionHeader.CommitMenu | AI 助手与会话 | 未实现 |
| AirAgents.OpenPage | AI 助手与会话 | 未实现 |
| AirAvailability.EmulateAiDisabledInLicense | AI 助手与会话 | 未实现 |
| AllRunConfigurationsToggle | 调试与运行 | 未实现 |
| AnalyzeHeapDumpSnapshot | 调试与运行 | 未实现 |
| Annotate | 版本控制与本地历史 | 未实现 |
| AnnotateStackTraceAction.show.files.modification.info | 版本控制与本地历史 | 未实现 |
| ApplyFixedWindowSize | 平台通用编辑器动作 | 未实现 |
| Arrangement.Alias.Rule.Add | 外部系统与构建 | 未实现 |
| Arrangement.Alias.Rule.Edit | 外部系统与构建 | 未实现 |
| Arrangement.Alias.Rule.Match.Condition.Move.Down | 外部系统与构建 | 未实现 |
| Arrangement.Alias.Rule.Match.Condition.Move.Up | 外部系统与构建 | 未实现 |
| Arrangement.Alias.Rule.Remove | 外部系统与构建 | 未实现 |
| Arrangement.Custom.Token.Rule.Edit | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Add | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Edit | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Group.Condition.Move.Down | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Group.Condition.Move.Up | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Match.Condition.Move.Down | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Match.Condition.Move.Up | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Remove | 外部系统与构建 | 未实现 |
| Arrangement.Rule.Section.Add | 外部系统与构建 | 未实现 |
| AssociateWithFileType | 搜索与导航 | 未实现 |
| AttachDirectory | 平台通用编辑器动作 | 未实现 |
| AttachProfilerToLocalProcess | 调试与运行 | 未实现 |
| AttachProject | 平台通用编辑器动作 | 未实现 |
| AutoIndentLines | 平台通用编辑器动作 | 未实现 |
| AutorunAllLessons | 平台通用编辑器动作 | 未实现 |
| AutorunCurrentLesson | 平台通用编辑器动作 | 未实现 |
| AutoShowProcessWindow | 平台通用编辑器动作 | 未实现 |
| Back | 搜索与导航 | 未实现 |
| BackendBeControlsDSLShowCase | 搜索与导航 | 未实现 |
| BDI.Console.TableResult.Reload | 外部系统与构建 | 未实现 |
| BeControlsDSLShowCase | 平台通用编辑器动作 | 未实现 |
| BigDataTools.BdiCopyHeaderAction | 外部系统与构建 | 未实现 |
| BigDataTools.BdiTableCopyColumnAction | 外部系统与构建 | 未实现 |
| BigDataTools.BdiTableCopyRowAction | 外部系统与构建 | 未实现 |
| BigDataTools.BdiTableDumpToClipboardAction | 外部系统与构建 | 未实现 |
| BigDataTools.BdiTableDumpToFileAction | 外部系统与构建 | 未实现 |
| BigDataTools.BdtFullTextSearchAction | 外部系统与构建 | 未实现 |
| BigDataTools.CopyAbsolutePathAction | 外部系统与构建 | 未实现 |
| BigDataTools.CopyFilePathAction | 外部系统与构建 | 未实现 |
| BigDataTools.CopyKeyPathAction | 外部系统与构建 | 未实现 |
| BigDataTools.CopyPathFromDriverRootAction | 外部系统与构建 | 未实现 |
| BigDataTools.CopyPresignedPathAction | 外部系统与构建 | 未实现 |
| BigDataTools.CreateConnectionsAction | 外部系统与构建 | 未实现 |
| BigDataTools.CreateFileAction | 外部系统与构建 | 未实现 |
| BigDataTools.DeleteAction | 外部系统与构建 | 未实现 |
| BigDataTools.DeleteAction.WithIcon | 外部系统与构建 | 未实现 |
| BigDataTools.DisableConnectionAction | 外部系统与构建 | 未实现 |
| BigDataTools.EditSourceAction | 外部系统与构建 | 未实现 |
| BigDataTools.EnableConnectionAction | 外部系统与构建 | 未实现 |
| BigDataTools.FindInEditor | 外部系统与构建 | 未实现 |
| BigDataTools.FindInTables | 外部系统与构建 | 未实现 |
| BigDataTools.MonitoringTabsActions.DeleteAction | 外部系统与构建 | 未实现 |
| BigDataTools.MonitoringTabsActions.DisableAction | 外部系统与构建 | 未实现 |
| BigDataTools.MonitoringTabsActions.EnableAction | 外部系统与构建 | 未实现 |
| BigDataTools.MonitoringTabsActions.OpenSettingsAction | 外部系统与构建 | 未实现 |
| BigDataTools.MonitoringTabsActions.RefreshAction | 外部系统与构建 | 未实现 |
| BigDataTools.MonitoringTabsActions.RenameAction | 外部系统与构建 | 未实现 |
| BigDataTools.MoveFileInfoAction | 外部系统与构建 | 未实现 |
| BigDataTools.NewElement | 外部系统与构建 | 未实现 |
| BigDataTools.RefreshAction | 外部系统与构建 | 未实现 |
| BigDataTools.RemoveConnectionsAction | 外部系统与构建 | 未实现 |
| BigDataTools.RemoveConnectionsAction.WithoutShortcut | 外部系统与构建 | 未实现 |
| BigDataTools.RenameConnectionAction | 外部系统与构建 | 未实现 |
| BigDataTools.RenameFileInfoAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsCopyAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsCreateBucketAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsCutAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsMkdirAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsMkdirAction.WithIcon | 外部系统与构建 | 未实现 |
| BigDataTools.RfsOpenSettingsAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsOpenViewerAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsPasteAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsSaveToDiskAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsShowFileInfoAction | 外部系统与构建 | 未实现 |
| BigDataTools.RfsUploadFromDiskAction | 外部系统与构建 | 未实现 |
| BigDataTools.ShowInManagerAction | 外部系统与构建 | 未实现 |
| BigDataTools.ViewSourceAction | 外部系统与构建 | 未实现 |
| BookmarkOpenTabs | 搜索与导航 | 未实现 |
| BookmarksView.AskBeforeDeletingLists | 搜索与导航 | 未实现 |
| BookmarksView.AutoscrollFromSource | 搜索与导航 | 未实现 |
| BookmarksView.AutoscrollToSource | 搜索与导航 | 未实现 |
| BookmarksView.ChooseType | 搜索与导航 | 未实现 |
| BookmarksView.Create | 搜索与导航 | 未实现 |
| BookmarksView.DefaultGroup | 搜索与导航 | 未实现 |
| BookmarksView.Delete | 搜索与导航 | 未实现 |
| BookmarksView.DeleteType | 搜索与导航 | 未实现 |
| BookmarksView.GroupLineBookmarks | 搜索与导航 | 未实现 |
| BookmarksView.MoveDown | 搜索与导航 | 未实现 |
| BookmarksView.MoveUp | 搜索与导航 | 未实现 |
| BookmarksView.OpenInPreviewTab | 搜索与导航 | 未实现 |
| BookmarksView.Rename | 搜索与导航 | 未实现 |
| BookmarksView.RewriteBookmarkType | 搜索与导航 | 未实现 |
| BookmarksView.ShowPreview | 搜索与导航 | 未实现 |
| BookmarksView.SortGroupBookmarks | 搜索与导航 | 未实现 |
| BraceOrQuoteOut | 平台通用编辑器动作 | 未实现 |
| BrowseSpecialPaths | 平台通用编辑器动作 | 未实现 |
| BrowseWeb | 平台通用编辑器动作 | 未实现 |
| BuildViewFilterSuccessful | 平台通用编辑器动作 | 未实现 |
| BuildViewFilterWarnings | 平台通用编辑器动作 | 未实现 |
| CallHierarchy | 搜索与导航 | 未实现 |
| CallHierarchy.BaseOnThisMethod | 搜索与导航 | 未实现 |
| CallInlineCompletionAction | 平台通用编辑器动作 | 未实现 |
| CallSaul | 平台通用编辑器动作 | 未实现 |
| CaptureCPUUsageData | 调试与运行 | 未实现 |
| CaptureMemorySnapShot | 调试与运行 | 未实现 |
| ChangeCodeStyleScheme | 平台通用编辑器动作 | 未实现 |
| ChangeColorScheme | 平台通用编辑器动作 | 未实现 |
| ChangeFileEncodingAction | 平台通用编辑器动作 | 未实现 |
| ChangeIdeScale | 平台通用编辑器动作 | 未实现 |
| ChangeInspectionProfile | 平台通用编辑器动作 | 未实现 |
| ChangeKeymap | 平台通用编辑器动作 | 未实现 |
| ChangeLaf | 平台通用编辑器动作 | 未实现 |
| ChangeSignature | 平台通用编辑器动作 | 未实现 |
| ChangeSplitOrientation | 平台通用编辑器动作 | 未实现 |
| ChangesView.AddUnversioned | 版本控制与本地历史 | 未实现 |
| ChangesView.ApplyPatch | 版本控制与本地历史 | 未实现 |
| ChangesView.ApplyPatchFromClipboard | 版本控制与本地历史 | 未实现 |
| ChangesView.Browse | 版本控制与本地历史 | 未实现 |
| ChangesView.CreatePatch | 版本控制与本地历史 | 未实现 |
| ChangesView.CreatePatchFromChanges | 版本控制与本地历史 | 未实现 |
| ChangesView.CreatePatchToClipboard | 版本控制与本地历史 | 未实现 |
| ChangesView.Edit | 版本控制与本地历史 | 未实现 |
| ChangesView.EditSource | 版本控制与本地历史 | 未实现 |
| ChangesView.GroupBy.Directory | 版本控制与本地历史 | 未实现 |
| ChangesView.GroupBy.Module | 版本控制与本地历史 | 未实现 |
| ChangesView.GroupBy.Repository | 版本控制与本地历史 | 未实现 |
| ChangesView.Move | 版本控制与本地历史 | 未实现 |
| ChangesView.NewChangeList | 版本控制与本地历史 | 未实现 |
| ChangesView.Refresh | 版本控制与本地历史 | 未实现 |
| ChangesView.RemoveChangeList | 版本控制与本地历史 | 未实现 |
| ChangesView.RemoveDeleted | 版本控制与本地历史 | 未实现 |
| ChangesView.Rename | 版本控制与本地历史 | 未实现 |
| ChangesView.Revert | 版本控制与本地历史 | 未实现 |
| ChangesView.RevertFiles | 版本控制与本地历史 | 未实现 |
| ChangesView.SaveToShelve | 版本控制与本地历史 | 未实现 |
| ChangesView.SelectFile | 版本控制与本地历史 | 未实现 |
| ChangesView.SetDefault | 版本控制与本地历史 | 未实现 |
| ChangesView.Shelve | 版本控制与本地历史 | 未实现 |
| ChangesView.ShelveSilently | 版本控制与本地历史 | 未实现 |
| ChangesView.ShowCommitOptions | 版本控制与本地历史 | 未实现 |
| ChangesView.ShowIgnored | 版本控制与本地历史 | 未实现 |
| ChangesView.SingleClickPreview | 版本控制与本地历史 | 未实现 |
| ChangesView.ToggleCommitUi | 版本控制与本地历史 | 未实现 |
| ChangesView.UnshelveSilently | 版本控制与本地历史 | 未实现 |
| ChangeTemplateDataLanguage | 平台通用编辑器动作 | 未实现 |
| ChangeToolWindowLayout | 平台通用编辑器动作 | 未实现 |
| ChangeTypeSignature | 平台通用编辑器动作 | 未实现 |
| ChangeView | 平台通用编辑器动作 | 未实现 |
| chart-demo | 图表与图示 | 未实现 |
| Charts.ExportChartToPng | 图表与图示 | 未实现 |
| Charts.ShowChartSettings | 图表与图示 | 未实现 |
| Charts.ShowSeriesSettings | 图表与图示 | 未实现 |
| CheckClassLoading | 平台通用编辑器动作 | 未实现 |
| CheckForUpdate | 平台通用编辑器动作 | 未实现 |
| CheckIgnoredAndNotExcludedDirectories | 版本控制与本地历史 | 未实现 |
| CheckinFiles | 版本控制与本地历史 | 未实现 |
| CheckinProject | 版本控制与本地历史 | 未实现 |
| CheckStatusForFiles | 版本控制与本地历史 | 未实现 |
| CheckSuggestedPlugins | 平台通用编辑器动作 | 未实现 |
| CheckVfsSanity | 平台通用编辑器动作 | 未实现 |
| CheckVfsSanityInMenu | 平台通用编辑器动作 | 未实现 |
| ChooseDebugConfiguration | 调试与运行 | 未实现 |
| ChooseRunConfiguration | 调试与运行 | 未实现 |
| ChooseRuntime | 平台通用编辑器动作 | 未实现 |
| CIDR.Lang.Cpp.GenerateDefinitions | 外部系统与构建 | 未实现 |
| ClassNameCompletion | 平台通用编辑器动作 | 未实现 |
| CleanupEventsTestSchemeAction | 平台通用编辑器动作 | 未实现 |
| ClearAllNotifications | 平台通用编辑器动作 | 未实现 |
| ClearIDEStatistics | 平台通用编辑器动作 | 未实现 |
| ClickLink | 平台通用编辑器动作 | 未实现 |
| CLion.ConfigureCMakeWithAgent | 外部系统与构建 | 未实现 |
| CloseActiveTab | 平台通用编辑器动作 | 未实现 |
| CloseAllEditors | 平台通用编辑器动作 | 未实现 |
| CloseAllEditorsButActive | 平台通用编辑器动作 | 未实现 |
| CloseAllNotifications | 平台通用编辑器动作 | 未实现 |
| CloseAllProjects | 平台通用编辑器动作 | 未实现 |
| CloseAllReadonly | 平台通用编辑器动作 | 未实现 |
| CloseAllToTheLeft | 平台通用编辑器动作 | 未实现 |
| CloseAllToTheRight | 平台通用编辑器动作 | 未实现 |
| CloseAllUnmodifiedEditors | 平台通用编辑器动作 | 未实现 |
| CloseAllUnpinnedEditors | 平台通用编辑器动作 | 未实现 |
| CloseContent | 平台通用编辑器动作 | 未实现 |
| CloseDiffEditor | 平台通用编辑器动作 | 未实现 |
| CloseEditor | 平台通用编辑器动作 | 未实现 |
| CloseFirstNotification | 平台通用编辑器动作 | 未实现 |
| CloseGotItTooltip | 平台通用编辑器动作 | 未实现 |
| CloseOtherProjects | 平台通用编辑器动作 | 未实现 |
| CloseProject | 平台通用编辑器动作 | 未实现 |
| Code.Review.Editor.New.Comment | 平台通用编辑器动作 | 未实现 |
| Code.Review.Editor.Show.Diff | 平台通用编辑器动作 | 未实现 |
| CodeCleanup | 平台通用编辑器动作 | 未实现 |
| CodeCompletion | 平台通用编辑器动作 | 部分 |
| CodeFloatingToolbar.GotoNextMenu | 外部系统与构建 | 未实现 |
| CodeFloatingToolbar.GotoPrevMenu | 外部系统与构建 | 未实现 |
| CodeInspection.OnEditor | 调试与运行 | 未实现 |
| CodeReview.NextComment | 外部系统与构建 | 未实现 |
| CodeReview.PreviousComment | 外部系统与构建 | 未实现 |
| CodeVision.ShowMore | 外部系统与构建 | 未实现 |
| CodeVisionToggleAction | 外部系统与构建 | 未实现 |
| CollapseAll | 平台通用编辑器动作 | 未实现 |
| CollapseAllRegions | 平台通用编辑器动作 | 未实现 |
| CollapseBlock | 平台通用编辑器动作 | 未实现 |
| CollapseDocComments | 平台通用编辑器动作 | 未实现 |
| CollapseExpandableComponent | 平台通用编辑器动作 | 未实现 |
| CollapseRegion | 平台通用编辑器动作 | 未实现 |
| CollapseRegionRecursively | 平台通用编辑器动作 | 未实现 |
| CollapseSelection | 平台通用编辑器动作 | 未实现 |
| CollapseTreeNode | 平台通用编辑器动作 | 未实现 |
| CollapsiblePanel-toggle | 平台通用编辑器动作 | 未实现 |
| CollectFUStatisticsAction | 平台通用编辑器动作 | 未实现 |
| CollectTroubleshootingInformation | 平台通用编辑器动作 | 未实现 |
| CollectZippedLogs | 平台通用编辑器动作 | 未实现 |
| ColoredHeaderAction | 平台通用编辑器动作 | 未实现 |
| com.intellij.database.actions.ToDatabaseScriptTranslationCopyAction | 外部系统与构建 | 未实现 |
| com.intellij.database.actions.ToDatabaseScriptTranslationPreviewAction | 外部系统与构建 | 未实现 |
| com.intellij.junie.rpc.ide.chronicles.actions.ListRecentChroniclesAction | 外部系统与构建 | 未实现 |
| com.intellij.junie.rpc.ide.core.eap.RevertJunieEapAction | 外部系统与构建 | 未实现 |
| com.intellij.junie.rpc.ide.core.eap.SetupJunieEapAction | 外部系统与构建 | 未实现 |
| com.intellij.junie.rpc.ide.rpc.pairing.RevokeJunieCliPairingAction | 外部系统与构建 | 未实现 |
| com.intellij.junie.rpc.ShowEmbeddedJunieFeedbackDialogAction | 外部系统与构建 | 未实现 |
| com.intellij.platform.ijent.community.ui.actions.dashboard.EmulateIjentFreezeAction | 外部系统与构建 | 未实现 |
| com.intellij.platform.ijent.community.ui.actions.dashboard.ShowIjentDashboardAction | 外部系统与构建 | 未实现 |
| com.intellij.platform.ijent.impl.IjentDockerVerificationAction | 外部系统与构建 | 未实现 |
| com.intellij.platform.ijent.impl.IjentLocalVerificationAction | 外部系统与构建 | 未实现 |
| com.intellij.platform.ijent.impl.IjentWslVerificationAction | 外部系统与构建 | 未实现 |
| com.intellij.platform.ijent.impl.MultiRoutingFileSystemVerificationAction | 外部系统与构建 | 未实现 |
| com.intellij.searchEverywhereMl.ranking.core.actions.OpenFeaturesInScratchFileAction | 外部系统与构建 | 未实现 |
| com.intellij.searchEverywhereMl.typos.actions.CorpusToFileAction | 外部系统与构建 | 未实现 |
| com.intellij.searchEverywhereMl.typos.actions.DumpDictionaryToFileAction | 外部系统与构建 | 未实现 |
| CombinedWelcomeRemdevAction | 平台通用编辑器动作 | 未实现 |
| CommentByBlockComment | 平台通用编辑器动作 | 已实现 |
| CommentByLineComment | 平台通用编辑器动作 | 已实现 |
| CommittedChanges.Clear | 版本控制与本地历史 | 未实现 |
| CommittedChanges.Details | 版本控制与本地历史 | 未实现 |
| CommittedChanges.Filter | 版本控制与本地历史 | 未实现 |
| CommittedChanges.Refresh | 版本控制与本地历史 | 未实现 |
| CommittedChanges.Revert | 版本控制与本地历史 | 未实现 |
| CommitView.CloseWindowedFloatingTwOnCommit | 版本控制与本地历史 | 未实现 |
| CommitView.ShowOnDoubleClick.EditorPreview | 版本控制与本地历史 | 未实现 |
| CommitView.ShowOnDoubleClick.Source | 版本控制与本地历史 | 未实现 |
| Compare.LastVersion | 版本控制与本地历史 | 未实现 |
| Compare.SameVersion | 版本控制与本地历史 | 未实现 |
| Compare.Selected | 版本控制与本地历史 | 未实现 |
| Compare.Specified | 版本控制与本地历史 | 未实现 |
| CompareBackendAndFrontendHighlighterTrees | 版本控制与本地历史 | 未实现 |
| CompareClipboardWithSelection | 版本控制与本地历史 | 未实现 |
| CompareFileWithEditor | 版本控制与本地历史 | 未实现 |
| CompareKeymaps | 版本控制与本地历史 | 未实现 |
| CompareTwoFiles | 版本控制与本地历史 | 未实现 |
| Compile | 平台通用编辑器动作 | 未实现 |
| CompileDirty | 平台通用编辑器动作 | 未实现 |
| CompileProject | 平台通用编辑器动作 | 未实现 |
| CompletionQualityStats | 平台通用编辑器动作 | 未实现 |
| ComputeVFStatistics | 平台通用编辑器动作 | 未实现 |
| ConfigureDefaultSize | 平台通用编辑器动作 | 未实现 |
| ConfigureEditorTabs | 平台通用编辑器动作 | 未实现 |
| ConfigureEventsSchemeFileAction | 平台通用编辑器动作 | 未实现 |
| ConfigureInspectionsAction | 平台通用编辑器动作 | 未实现 |
| ConfigureSoftWraps | 平台通用编辑器动作 | 未实现 |
| ConnectToRemoteWelcomeButton | 平台通用编辑器动作 | 未实现 |
| Console.DbmsOutput | 控制台与 SQL 执行 | 未实现 |
| Console.Execute | 控制台与 SQL 执行 | 已实现 |
| Console.Execute.Multiline | 控制台与 SQL 执行 | 未实现 |
| Console.File.Duplicate | 控制台与 SQL 执行 | 未实现 |
| Console.History.Browse | 控制台与 SQL 执行 | 已实现 |
| Console.History.Next | 控制台与 SQL 执行 | 已实现 |
| Console.History.Previous | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.BrowseHistory | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.Cancel | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Debug | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.Execute | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Execute.2 | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.Execute.3 | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.Execute.Selection | 控制台与 SQL 执行 | 部分 |
| Console.Jdbc.Execute.Snippet | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.ExplainAnalyse | 控制台与 SQL 执行 | 部分 |
| Console.Jdbc.ExplainAnalyse.Raw | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.ExplainPlan | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainPlan.CopyToBuffer | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainPlan.Raw | 控制台与 SQL 执行 | 部分 |
| Console.Jdbc.ExplainPlan.ShowMissing | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.RoleAndWarehouseChooser | 控制台与 SQL 执行 | 未实现 |
| Console.Jdbc.ToggleParameters | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.WorkspaceHint | 控制台与 SQL 执行 | 未实现 |
| Console.Open | 控制台与 SQL 执行 | 未实现 |
| Console.SplitLine | 控制台与 SQL 执行 | 未实现 |
| Console.TableResult.AddColumn | 结果网格 | 未实现 |
| Console.TableResult.AddRow | 结果网格 | 已实现 |
| Console.TableResult.AggregateView | 结果网格 | 已实现 |
| Console.TableResult.ChangeCellEditorFileEncoding | 结果网格 | 未实现 |
| Console.TableResult.ChangeCellEditorLanguage | 结果网格 | 未实现 |
| Console.TableResult.ChangeColumnLanguage | 结果网格 | 未实现 |
| Console.TableResult.ClearCell | 结果网格 | 已实现 |
| Console.TableResult.CloneColumn | 结果网格 | 未实现 |
| Console.TableResult.CloneRow | 结果网格 | 已实现 |
| Console.TableResult.CloseChart | 结果网格 | 未实现 |
| Console.TableResult.ColumnLocalFilter | 结果网格 | 已实现 |
| Console.TableResult.ColumnLocalFilterClearAll | 结果网格 | 已实现 |
| Console.TableResult.ColumnLocalFilterToggle | 结果网格 | 未实现 |
| Console.TableResult.ColumnLocalFilterWithCell | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.CopyNames | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.CopyNamesAndTypes | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.PinSelected | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.PinUpToHere | 结果网格 | 未实现 |
| Console.TableResult.ColumnsList.RestoreOriginalOrder | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.UnpinAll | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.UnpinSelected | 结果网格 | 已实现 |
| Console.TableResult.ColumnSortAddAsc | 结果网格 | 已实现 |
| Console.TableResult.ColumnSortAddDesc | 结果网格 | 已实现 |
| Console.TableResult.ColumnSortAsc | 结果网格 | 已实现 |
| Console.TableResult.ColumnSortDesc | 结果网格 | 已实现 |
| Console.TableResult.ColumnSortReset | 结果网格 | 已实现 |
| Console.TableResult.ColumnVisibility | 结果网格 | 已实现 |
| Console.TableResult.CompareCells | 结果网格 | 已实现 |
| Console.TableResult.Copy | 结果网格 | 已实现 |
| Console.TableResult.Copy.Csv.Settings | 结果网格 | 未实现 |
| Console.TableResult.Copy.Csv.Settings.ForExport | 结果网格 | 未实现 |
| Console.TableResult.Copy.Csv.Settings.ForImport | 结果网格 | 未实现 |
| Console.TableResult.CopyAggregatorResult | 结果网格 | 已实现 |
| Console.TableResult.CopyColumnName | 结果网格 | 已实现 |
| Console.TableResult.CopyQueryToClipboard | 结果网格 | 已实现 |
| Console.TableResult.CopyQueryToConsole | 结果网格 | 未实现 |
| Console.TableResult.CountRows | 结果网格 | 已实现 |
| Console.TableResult.Csv.SetFirstRowIsHeader | 结果网格 | 未实现 |
| Console.TableResult.CustomizeGridFloatingToolbar | 结果网格 | 未实现 |
| Console.TableResult.DeleteColumns | 结果网格 | 未实现 |
| Console.TableResult.DeleteRows | 结果网格 | 未实现 |
| Console.TableResult.DisableAllAggregators | 结果网格 | 未实现 |
| Console.TableResult.DisableGridFloatingToolbar | 结果网格 | 未实现 |
| Console.TableResult.EditCellAsSqlExpression | 结果网格 | 未实现 |
| Console.TableResult.EditFilterCriteria | 结果网格 | 部分 |
| Console.TableResult.EditMaximized.ArrayGrid.ToggleHideDeleted | 结果网格 | 未实现 |
| Console.TableResult.EditMaximized.MoveToBottom | 结果网格 | 未实现 |
| Console.TableResult.EditMaximized.MoveToRight | 结果网格 | 未实现 |
| Console.TableResult.EditMaximized.Record.ToggleLayout | 结果网格 | 未实现 |
| Console.TableResult.EditMaximized.ToggleFormattedMode | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.ToggleSoftWrap | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.ToggleSqlExpressionMode | 结果网格 | 未实现 |
| Console.TableResult.EditOrdering | 结果网格 | 部分 |
| Console.TableResult.EditValue | 结果网格 | 已实现 |
| Console.TableResult.EditValueMaximized | 结果网格 | 未实现 |
| Console.TableResult.EnableAllAggregators | 结果网格 | 未实现 |
| Console.TableResult.ExportToClipboard | 结果网格 | 已实现 |
| Console.TableResult.Find | 结果网格 | 已实现 |
| Console.TableResult.FindInGrid | 结果网格 | 已实现 |
| Console.TableResult.FirstPage | 结果网格 | 已实现 |
| Console.TableResult.GoToAggregatorsScriptsDirectory | 结果网格 | 未实现 |
| Console.TableResult.GoToExtractorsScriptsDirectory | 结果网格 | 未实现 |
| Console.TableResult.GotoReferencedResult | 结果网格 | 已实现 |
| Console.TableResult.GotoReferencingResult | 结果网格 | 已实现 |
| Console.TableResult.Header.ChangeColumnLanguage | 结果网格 | 未实现 |
| Console.TableResult.HideColumn | 结果网格 | 已实现 |
| Console.TableResult.HideEditMaximized | 结果网格 | 未实现 |
| Console.TableResult.HideOtherColumns | 结果网格 | 已实现 |
| Console.TableResult.ImportTable | 结果网格 | 已实现 |
| Console.TableResult.InsertRandomUUID | 结果网格 | 已实现 |
| Console.TableResult.LastPage | 结果网格 | 已实现 |
| Console.TableResult.LoadFile | 结果网格 | 未实现 |
| Console.TableResult.LoadFullCell | 结果网格 | 已实现 |
| Console.TableResult.MaximizeEditingCell | 结果网格 | 已实现 |
| Console.TableResult.MoveGridFloatingPaging.EditorToolbar | 结果网格 | 未实现 |
| Console.TableResult.MoveGridFloatingPaging.GridCenter | 结果网格 | 未实现 |
| Console.TableResult.MoveGridFloatingPaging.GridLeft | 结果网格 | 未实现 |
| Console.TableResult.MoveGridFloatingPaging.GridRight | 结果网格 | 未实现 |
| Console.TableResult.NavigateAction | 结果网格 | 未实现 |
| Console.TableResult.NextPage | 结果网格 | 已实现 |
| Console.TableResult.OpenLocalFileAction | 结果网格 | 未实现 |
| Console.TableResult.OpenWebUrlAction | 结果网格 | 未实现 |
| Console.TableResult.PinColumns | 结果网格 | 已实现 |
| Console.TableResult.PinColumnsUpToHere | 结果网格 | 已实现 |
| Console.TableResult.PreviewDml | 结果网格 | 已实现 |
| Console.TableResult.PreviousPage | 结果网格 | 已实现 |
| Console.TableResult.Reload | 结果网格 | 已实现 |
| Console.TableResult.RenameColumn | 结果网格 | 已实现 |
| Console.TableResult.RenameTab | 结果网格 | 已实现 |
| Console.TableResult.ResetView | 结果网格 | 已实现 |
| Console.TableResult.RevertSelected | 结果网格 | 已实现 |
| Console.TableResult.SaveLobAs | 结果网格 | 已实现 |
| Console.TableResult.SelectColumn | 结果网格 | 已实现 |
| Console.TableResult.SelectRow | 结果网格 | 已实现 |
| Console.TableResult.SetDefault | 结果网格 | 已实现 |
| Console.TableResult.SetDefault.Fallback | 结果网格 | 未实现 |
| Console.TableResult.SetNull | 结果网格 | 已实现 |
| Console.TableResult.SetNull.Fallback | 结果网格 | 未实现 |
| Console.TableResult.SetSqlExpression.NOW | 结果网格 | 未实现 |
| Console.TableResult.ShowAllColumns | 结果网格 | 已实现 |
| Console.TableResult.ShowChart | 结果网格 | 已实现 |
| Console.TableResult.ShowDumpDialogAction | 结果网格 | 未实现 |
| Console.TableResult.ShowDumpDialogGrid | 结果网格 | 未实现 |
| Console.TableResult.ShowInEditor | 结果网格 | 已实现 |
| Console.TableResult.ShowPaginationAction | 结果网格 | 未实现 |
| Console.TableResult.ShowQuery | 结果网格 | 已实现 |
| Console.TableResult.ShowQueryForResultSet | 结果网格 | 已实现 |
| Console.TableResult.ShowQueryForResultSet.Copy | 结果网格 | 未实现 |
| Console.TableResult.ShowQueryForResultSet.Execute | 结果网格 | 已实现 |
| Console.TableResult.ShowQueryForResultSet.Highlight | 结果网格 | 已实现 |
| Console.TableResult.ShowRecordView | 结果网格 | 已实现 |
| Console.TableResult.SkipComputedColumns | 结果网格 | 未实现 |
| Console.TableResult.SkipGeneratedColumns | 结果网格 | 未实现 |
| Console.TableResult.Submit | 结果网格 | 部分 |
| Console.TableResult.SubmitAndCommit | 结果网格 | 已实现 |
| Console.TableResult.SwitchTo.ChartView | 结果网格 | 已实现 |
| Console.TableResult.SwitchTo.TableView | 结果网格 | 未实现 |
| Console.TableResult.ToggleFilterComponent | 结果网格 | 未实现 |
| Console.TableResult.ToggleFilters | 结果网格 | 部分 |
| Console.TableResult.ToggleRecordView | 结果网格 | 已实现 |
| Console.TableResult.ToggleSqlExpressionMode | 结果网格 | 未实现 |
| Console.TableResult.Transpose | 结果网格 | 已实现 |
| Console.TableResult.UnpinAllColumns | 结果网格 | 已实现 |
| Console.TableResult.UnpinColumns | 结果网格 | 未实现 |
| Console.TableResult.ViewAsExtractor | 结果网格 | 已实现 |
| Console.TableResult.ViewAsTable | 结果网格 | 已实现 |
| Console.TableResult.ViewAsTreeTable | 结果网格 | 已实现 |
| Console.Toggle.Notebook.Mode | 控制台与 SQL 执行 | 未实现 |
| Console.Toggle.Shorten.Tab.Titles | 控制台与 SQL 执行 | 未实现 |
| Console.Transaction.Commit | 控制台与 SQL 执行 | 已实现 |
| Console.Transaction.Debug.LogTxState | 控制台与 SQL 执行 | 未实现 |
| Console.Transaction.RevertAndRollback | 控制台与 SQL 执行 | 未实现 |
| Console.Transaction.Rollback | 控制台与 SQL 执行 | 已实现 |
| ConsoleView.ClearAll | 控制台与 SQL 执行 | 未实现 |
| ConsoleView.FoldLinesLikeThis | 控制台与 SQL 执行 | 未实现 |
| ConsoleView.ShowAsJsonAction | 控制台与 SQL 执行 | 未实现 |
| context.load | 外部系统与构建 | 未实现 |
| context.save | 外部系统与构建 | 未实现 |
| ContextDebug | 调试与运行 | 未实现 |
| ContextHelp | 平台通用编辑器动作 | 未实现 |
| ContextRun | 调试与运行 | 未实现 |
| ConvertIndentsToSpaces | 平台通用编辑器动作 | 未实现 |
| ConvertIndentsToTabs | 平台通用编辑器动作 | 未实现 |
| ConvertSchemaAction | 搜索与导航 | 未实现 |
| ConvertToMacLineSeparators | 平台通用编辑器动作 | 未实现 |
| ConvertToUnixLineSeparators | 平台通用编辑器动作 | 未实现 |
| ConvertToWindowsLineSeparators | 平台通用编辑器动作 | 未实现 |
| CopyAbsolutePath | 平台通用编辑器动作 | 未实现 |
| CopyAsPlainText | 平台通用编辑器动作 | 未实现 |
| CopyAsRichText | 平台通用编辑器动作 | 未实现 |
| CopyContentRootPath | 平台通用编辑器动作 | 未实现 |
| CopyElement | 平台通用编辑器动作 | 未实现 |
| CopyFileName | 平台通用编辑器动作 | 未实现 |
| CopyPathFromRepositoryRootProvider | 平台通用编辑器动作 | 未实现 |
| CopyPaths | 平台通用编辑器动作 | 未实现 |
| CopyPathWithLineNumber | 平台通用编辑器动作 | 未实现 |
| CopyReference | 平台通用编辑器动作 | 未实现 |
| CopySettingsPath | 平台通用编辑器动作 | 未实现 |
| CopySourceRootPath | 平台通用编辑器动作 | 未实现 |
| CopyTBXReference | 平台通用编辑器动作 | 未实现 |
| CopyUiLabel | 平台通用编辑器动作 | 未实现 |
| CopyUrl | 平台通用编辑器动作 | 未实现 |
| CountVfsFileChildren | 平台通用编辑器动作 | 未实现 |
| CreateAllServicesAndExtensions | 平台通用编辑器动作 | 未实现 |
| CreateDesktopEntry | 平台通用编辑器动作 | 未实现 |
| CreateLauncherScript | 平台通用编辑器动作 | 未实现 |
| CsatFeedbackAction | 平台通用编辑器动作 | 未实现 |
| CsatFeedbackNextDayAction | 平台通用编辑器动作 | 未实现 |
| CustomizeMainToolbarAction | 平台通用编辑器动作 | 未实现 |
| CustomizeUI | 平台通用编辑器动作 | 未实现 |
| DaemonControlAction | 平台通用编辑器动作 | 未实现 |
| Database.DdlEditor.HideDdlOptions | 数据库结构浏览 | 未实现 |
| Database.DdlEditor.ResetDdlOptions | 数据库结构浏览 | 未实现 |
| Database.DdlEditor.Schema.CopyToClipboard | 数据库结构浏览 | 未实现 |
| Database.DdlEditor.Schema.OpenInConsole | 数据库结构浏览 | 未实现 |
| Database.DdlEditor.Schema.SaveToFile | 数据库结构浏览 | 未实现 |
| Database.DdlEditor.ToggleDdlOptionsVisibility | 数据库结构浏览 | 未实现 |
| Database.JoinAcrossDataSources | 数据库结构浏览 | 未实现 |
| Database.Output.ChooseClient | 数据库结构浏览 | 未实现 |
| Database.Output.OpenClientInEditor | 数据库结构浏览 | 未实现 |
| Database.Output.RenameTab | 数据库结构浏览 | 未实现 |
| Database.SendQueryToWorkspaceConsole | 数据库结构浏览 | 未实现 |
| DatabaseView.AddDataSourceFromPath | 数据库结构浏览 | 未实现 |
| DatabaseView.AddDataSourceFromTemplate | 数据库结构浏览 | 未实现 |
| DatabaseView.AddDataSourceFromThat | 数据库结构浏览 | 未实现 |
| DatabaseView.AddDataSourceFromUrl | 数据库结构浏览 | 未实现 |
| DatabaseView.AddDataSourceHere | 数据库结构浏览 | 未实现 |
| DatabaseView.AddDriver | 数据库结构浏览 | 未实现 |
| DatabaseView.AddSchemasAction | 数据库结构浏览 | 已实现 |
| DatabaseView.AddSrcToFiles | 数据库结构浏览 | 未实现 |
| DatabaseView.AddWorkspaceDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.CommentOnObject | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.DisableConstraintsAction | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.DropForeignKey | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.DropPrimaryKey | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.EnableConstraintsAction | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.ModifyGrants | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.ModifyObject | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.RecompileAction | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.RefreshMatViewAction | 数据库结构浏览 | 未实现 |
| DatabaseView.Alterations.TruncateTableAction | 数据库结构浏览 | 部分 |
| DatabaseView.AssignColor | 数据库结构浏览 | 未实现 |
| DatabaseView.ClearSrcStorage | 数据库结构浏览 | 未实现 |
| DatabaseView.ConfigureLayout | 数据库结构浏览 | 未实现 |
| DatabaseView.ConvertToSubqueryAction | 数据库结构浏览 | 未实现 |
| DatabaseView.CopyAction | 数据库结构浏览 | 已实现 |
| DatabaseView.CopyDdlAction | 数据库结构浏览 | 已实现 |
| DatabaseView.CopyDdlFromDbAction | 数据库结构浏览 | 已实现 |
| DatabaseView.CopyTable | 数据库结构浏览 | 已实现 |
| DatabaseView.CreateDataSourceFromSettings | 数据库结构浏览 | 未实现 |
| DatabaseView.CreateDdlMapping | 数据库结构浏览 | 未实现 |
| DatabaseView.CreateNewFolder | 数据库结构浏览 | 未实现 |
| DatabaseView.DataSourceCopyAction | 数据库结构浏览 | 未实现 |
| DatabaseView.DataSourceCutAction | 数据库结构浏览 | 未实现 |
| DatabaseView.DataSourceFromModel | 数据库结构浏览 | 未实现 |
| DatabaseView.DataSourcePasteAction | 数据库结构浏览 | 未实现 |
| DatabaseView.Ddl.AlterObject | 数据库结构浏览 | 未实现 |
| DatabaseView.DeactivateAction | 数据库结构浏览 | 未实现 |
| DatabaseView.DebugRemoteProcess | 数据库结构浏览 | 未实现 |
| DatabaseView.DebugRoutine | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostic.Node | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostic.Recorder | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostic.TweakTheTree | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostics.DiagnosticRefresh | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostics.DropDetailsLevel | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostics.DumpJdbcColumnMetadata | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostics.DumpModel | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostics.JdbcLog | 数据库结构浏览 | 未实现 |
| DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic | 数据库结构浏览 | 未实现 |
| DatabaseView.DropAction | 数据库结构浏览 | 未实现 |
| DatabaseView.Dump.Native | 数据库结构浏览 | 未实现 |
| DatabaseView.DumpToConfiguredSqlDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.DumpToSqlDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.EditExternalDataAction | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateDataSource.CreateMSSqlDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateDataSource.CreateMySQLDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateDataSource.CreatePostgresDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateMySqlDemoDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreatePostgresDemoDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.EmptyState.CreateSqliteDemoDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.ExecuteRoutine | 数据库结构浏览 | 已实现 |
| DatabaseView.ExpandColumnList | 数据库结构浏览 | 已实现 |
| DatabaseView.FillCache | 数据库结构浏览 | 未实现 |
| DatabaseView.Filter | 数据库结构浏览 | 未实现 |
| DatabaseView.FilterAction | 数据库结构浏览 | 已实现 |
| DatabaseView.FlipExpressionAction | 数据库结构浏览 | 未实现 |
| DatabaseView.ForceLoadModel | 数据库结构浏览 | 未实现 |
| DatabaseView.ForceRefresh | 数据库结构浏览 | 已实现 |
| DatabaseView.ForceUnloadModel | 数据库结构浏览 | 未实现 |
| DatabaseView.ForestNodeMoveToTheTopLevelAction | 数据库结构浏览 | 未实现 |
| DatabaseView.ForestNodeShiftDownAction | 数据库结构浏览 | 未实现 |
| DatabaseView.ForestNodeShiftLeftAction | 数据库结构浏览 | 未实现 |
| DatabaseView.ForestNodeShiftRightAction | 数据库结构浏览 | 未实现 |
| DatabaseView.ForestNodeShiftUpAction | 数据库结构浏览 | 未实现 |
| DatabaseView.ForgetModelAction | 数据库结构浏览 | 未实现 |
| DatabaseView.ForgetSchemaAction | 数据库结构浏览 | 未实现 |
| DatabaseView.FullTextSearch | 数据库结构浏览 | 未实现 |
| DatabaseView.GoToScriptsDirectory | 数据库结构浏览 | 未实现 |
| DatabaseView.HideSchemasAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ImportDataSources | 数据库结构浏览 | 未实现 |
| DatabaseView.ImportFromSql | 数据库结构浏览 | 未实现 |
| DatabaseView.ImportNew | 数据库结构浏览 | 未实现 |
| DatabaseView.InjectLanguage | 数据库结构浏览 | 未实现 |
| DatabaseView.LayoutSqlDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.LinkedDataSource.ClearMapping | 数据库结构浏览 | 未实现 |
| DatabaseView.LinkedDataSource.CreateDataSource | 数据库结构浏览 | 未实现 |
| DatabaseView.LinkedDataSource.Navigate | 数据库结构浏览 | 未实现 |
| DatabaseView.ModelStatistics | 数据库结构浏览 | 已实现 |
| DatabaseView.MoveToGroup | 数据库结构浏览 | 未实现 |
| DatabaseView.OpenDataSourcesXml | 数据库结构浏览 | 未实现 |
| DatabaseView.OpenDdlInConsole | 数据库结构浏览 | 未实现 |
| DatabaseView.OpenFamilyAction | 数据库结构浏览 | 未实现 |
| DatabaseView.OpenSqlDialects | 数据库结构浏览 | 未实现 |
| DatabaseView.OpenSqlResolutionScopes | 数据库结构浏览 | 未实现 |
| DatabaseView.PropertiesAction | 数据库结构浏览 | 已实现 |
| DatabaseView.QualifyIdentifierAction | 数据库结构浏览 | 已实现 |
| DatabaseView.QuoteIdentifierAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Refresh | 数据库结构浏览 | 已实现 |
| DatabaseView.RefreshFragment | 数据库结构浏览 | 未实现 |
| DatabaseView.Restore.Native | 数据库结构浏览 | 未实现 |
| DatabaseView.ScrollFromEditor | 数据库结构浏览 | 未实现 |
| DatabaseView.SetAutoIntrospectionLevelAction | 数据库结构浏览 | 未实现 |
| DatabaseView.SetColor.Propagate | 数据库结构浏览 | 未实现 |
| DatabaseView.SetColor.Settings | 数据库结构浏览 | 未实现 |
| DatabaseView.SetColor.Share | 数据库结构浏览 | 未实现 |
| DatabaseView.SetInheritedIntrospectionLevelAction | 数据库结构浏览 | 未实现 |
| DatabaseView.SetIntrospectionLevel1Action | 数据库结构浏览 | 未实现 |
| DatabaseView.SetIntrospectionLevel2Action | 数据库结构浏览 | 未实现 |
| DatabaseView.SetIntrospectionLevel3Action | 数据库结构浏览 | 未实现 |
| DatabaseView.ShowContentDiff | 数据库结构浏览 | 已实现 |
| DatabaseView.ShowDiff | 数据库结构浏览 | 已实现 |
| DatabaseView.ShowDiff.Configured | 数据库结构浏览 | 未实现 |
| DatabaseView.ShowNewImport | 数据库结构浏览 | 未实现 |
| DatabaseView.ShowScriptDiagnosticTool | 数据库结构浏览 | 未实现 |
| DatabaseView.SqlGenerator | 数据库结构浏览 | 未实现 |
| DatabaseView.Tools.RevertChanges | 数据库结构浏览 | 未实现 |
| DatabaseView.Tools.ShowChanges | 数据库结构浏览 | 未实现 |
| DatabaseView.Tools.SubmitChanges | 数据库结构浏览 | 未实现 |
| DatabaseView.UnInjectLanguage | 数据库结构浏览 | 未实现 |
| DatabaseView.UnqualifyIdentifierAction | 数据库结构浏览 | 未实现 |
| DatabaseView.UnquoteIdentifierAction | 数据库结构浏览 | 已实现 |
| DataSharingOptions | 平台通用编辑器动作 | 未实现 |
| DataSource.History.Clear | 数据库结构浏览 | 未实现 |
| DataSource.History.Restore.Missing | 数据库结构浏览 | 未实现 |
| DataSource.History.Restore.Removed | 数据库结构浏览 | 未实现 |
| DataViews.Settings | 数据库结构浏览 | 未实现 |
| DataViews.Settings.Appearance | 数据库结构浏览 | 未实现 |
| DDL.Editor.Regenerate | 数据库结构浏览 | 未实现 |
| Debug | 调试与运行 | 未实现 |
| Debug.PsiViewer | 调试与运行 | 未实现 |
| Debug.PsiViewer.Toggle.UI | 调试与运行 | 未实现 |
| DebugClass | 调试与运行 | 未实现 |
| Debugger.AddInlineWatch | 调试与运行 | 未实现 |
| Debugger.AddToWatch | 调试与运行 | 未实现 |
| Debugger.CopyStack | 调试与运行 | 未实现 |
| Debugger.EvaluateInConsole | 调试与运行 | 未实现 |
| Debugger.FocusOnBreakpoint | 调试与运行 | 未实现 |
| Debugger.FocusOnFinish | 调试与运行 | 未实现 |
| Debugger.FreezeActiveThreadAction | 调试与运行 | 未实现 |
| Debugger.FreezeInactiveThreadsAction | 调试与运行 | 未实现 |
| Debugger.FreezeInactiveThreadsAmongSelected | 调试与运行 | 未实现 |
| Debugger.FreezeSelectedThreads | 调试与运行 | 未实现 |
| Debugger.MarkObject | 调试与运行 | 未实现 |
| Debugger.PopFrame | 调试与运行 | 未实现 |
| Debugger.RemoveAllBreakpoints | 调试与运行 | 未实现 |
| Debugger.RemoveAllBreakpointsInFile | 调试与运行 | 未实现 |
| Debugger.RestoreBreakpoint | 调试与运行 | 未实现 |
| Debugger.ShowLibraryFrames | 调试与运行 | 未实现 |
| Debugger.ShowReferring | 调试与运行 | 未实现 |
| Debugger.ThawActiveThreadAction | 调试与运行 | 未实现 |
| Debugger.ThawAllThreadsAction | 调试与运行 | 未实现 |
| Debugger.ThawSelectedThreads | 调试与运行 | 未实现 |
| Debugger.Tree.EvaluateInConsole | 调试与运行 | 未实现 |
| DecreaseColumnWidth | 平台通用编辑器动作 | 未实现 |
| DecrementWindowHeight | 平台通用编辑器动作 | 未实现 |
| DecrementWindowWidth | 平台通用编辑器动作 | 未实现 |
| DecryptTraceEvent | 平台通用编辑器动作 | 未实现 |
| DelegateMethods | 平台通用编辑器动作 | 未实现 |
| DeleteMnemonicFromBookmark | 平台通用编辑器动作 | 未实现 |
| DeleteOldAppDirs | 平台通用编辑器动作 | 未实现 |
| DeleteRecentFiles | 平台通用编辑器动作 | 未实现 |
| DeleteRecentFilesFallback | 平台通用编辑器动作 | 未实现 |
| DeleteRunConfiguration | 调试与运行 | 未实现 |
| DetachDirectory | 平台通用编辑器动作 | 未实现 |
| DetectProjectLeaks | 平台通用编辑器动作 | 未实现 |
| Diagram.AnalyzeGraph.AutoClustering | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.DropCentralityValues | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.DropClustering | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.DropFocus | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.FocusOnCycles | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.FocusOnNodeNeighbourhood | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.FocusOnPathsBetweenTwoNodes | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.FocusOnSelectedNodes | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.MeasureCentrality | 图表与图示 | 未实现 |
| Diagram.AnalyzeGraph.ShowCharacteristics | 图表与图示 | 未实现 |
| Diagram.CopyToClipboardGroup.Dot | 图表与图示 | 未实现 |
| Diagram.CopyToClipboardGroup.DotWithPositions | 图表与图示 | 未实现 |
| Diagram.CopyToClipboardGroup.Mermaid | 图表与图示 | 未实现 |
| Diagram.CopyToClipboardGroup.Plantuml | 图表与图示 | 未实现 |
| Diagram.DeleteSelection | 图表与图示 | 未实现 |
| Diagram.DeselectAll | 图表与图示 | 未实现 |
| Diagram.ExportToFileGroup.Dot | 图表与图示 | 未实现 |
| Diagram.ExportToFileGroup.DotWithPositions | 图表与图示 | 未实现 |
| Diagram.ExportToFileGroup.Graphml | 图表与图示 | 未实现 |
| Diagram.ExportToFileGroup.Mermaid | 图表与图示 | 未实现 |
| Diagram.ExportToFileGroup.Mxgraph | 图表与图示 | 未实现 |
| Diagram.ExportToFileGroup.Plantuml | 图表与图示 | 未实现 |
| Diagram.Layout.CustomLayouter | 图表与图示 | 未实现 |
| Diagram.OpenInOnlineEditorGroup.Dot | 图表与图示 | 未实现 |
| Diagram.OpenInOnlineEditorGroup.DotWithPositions | 图表与图示 | 未实现 |
| Diagram.OpenInOnlineEditorGroup.Graphml | 图表与图示 | 未实现 |
| Diagram.OpenInOnlineEditorGroup.Mermaid | 图表与图示 | 未实现 |
| Diagram.OpenInOnlineEditorGroup.Mxgraph | 图表与图示 | 未实现 |
| Diagram.OpenInOnlineEditorGroup.Plantuml | 图表与图示 | 未实现 |
| Diagram.OpenSettings | 图表与图示 | 未实现 |
| Diagram.RefreshDataModelManually | 图表与图示 | 未实现 |
| Diagram.SearchItemOnWeb | 图表与图示 | 未实现 |
| Diagram.SelectAll | 图表与图示 | 未实现 |
| Diff.AppendLeftSide | 版本控制与本地历史 | 未实现 |
| Diff.AppendRightSide | 版本控制与本地历史 | 未实现 |
| Diff.ApplyLeftSide | 版本控制与本地历史 | 未实现 |
| Diff.ApplyNonConflicts | 版本控制与本地历史 | 未实现 |
| Diff.ApplyNonConflicts.Left | 版本控制与本地历史 | 未实现 |
| Diff.ApplyNonConflicts.Right | 版本控制与本地历史 | 未实现 |
| Diff.ApplyRightSide | 版本控制与本地历史 | 未实现 |
| Diff.ComparePartial.Base.Left | 版本控制与本地历史 | 未实现 |
| Diff.ComparePartial.Base.Right | 版本控制与本地历史 | 未实现 |
| Diff.ComparePartial.Left.Right | 版本控制与本地历史 | 未实现 |
| Diff.CompareWithBase.Left | 版本控制与本地历史 | 未实现 |
| Diff.CompareWithBase.Result | 版本控制与本地历史 | 未实现 |
| Diff.CompareWithBase.Right | 版本控制与本地历史 | 未实现 |
| Diff.FocusOppositePane | 版本控制与本地历史 | 未实现 |
| Diff.FocusOppositePaneAndScroll | 版本控制与本地历史 | 未实现 |
| Diff.IgnoreLeftSide | 版本控制与本地历史 | 未实现 |
| Diff.IgnoreRightSide | 版本控制与本地历史 | 未实现 |
| Diff.MagicResolveConflicts | 版本控制与本地历史 | 未实现 |
| Diff.NextChange | 版本控制与本地历史 | 未实现 |
| Diff.NextConflict | 版本控制与本地历史 | 未实现 |
| Diff.OpenDiffInEditor | 版本控制与本地历史 | 未实现 |
| Diff.OpenInEditor | 版本控制与本地历史 | 未实现 |
| Diff.PrevChange | 版本控制与本地历史 | 未实现 |
| Diff.PreviousConflict | 版本控制与本地历史 | 未实现 |
| Diff.ResolveConflict | 版本控制与本地历史 | 未实现 |
| Diff.ShowDiff | 版本控制与本地历史 | 未实现 |
| Diff.ShowInExternalTool | 版本控制与本地历史 | 未实现 |
| Diff.ShowSettingsPopup | 版本控制与本地历史 | 未实现 |
| Diff.ShowStandaloneDiff | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.CancelComparingNewFilesWithEachOther | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.CompareNewFilesWithEachOtherAction | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.EnableEqual | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.EnableLeft | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.EnableNotEqual | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.EnableRight | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.Exclude | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.MirrorToLeft | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.MirrorToRight | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.SetCopyToLeft | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.SetCopyToRight | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.SetDefault | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.SetDelete | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.SetNoOperation | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.SynchronizeDiff | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.SynchronizeDiff.All | 版本控制与本地历史 | 未实现 |
| DirDiffMenu.WarnOnDeletion | 版本控制与本地历史 | 未实现 |
| DisableDeclarativeInlayAction | 平台通用编辑器动作 | 未实现 |
| DisableInspection | 平台通用编辑器动作 | 未实现 |
| DockPinnedMode | 平台通用编辑器动作 | 未实现 |
| DockToolWindow | 平台通用编辑器动作 | 未实现 |
| DockUnpinnedMode | 平台通用编辑器动作 | 未实现 |
| Documentation.Back | 文档与富文本 | 未实现 |
| Documentation.EditSource | 文档与富文本 | 未实现 |
| Documentation.Forward | 文档与富文本 | 未实现 |
| Documentation.KeepTab | 文档与富文本 | 未实现 |
| Documentation.ToggleAutoShow | 文档与富文本 | 未实现 |
| Documentation.ToggleAutoUpdate | 文档与富文本 | 未实现 |
| Documentation.ToggleShowInPopup | 文档与富文本 | 未实现 |
| Documentation.ViewExternal | 文档与富文本 | 未实现 |
| DomCollectionControl.Add | 平台通用编辑器动作 | 未实现 |
| DomCollectionControl.Edit | 平台通用编辑器动作 | 未实现 |
| DomCollectionControl.Remove | 平台通用编辑器动作 | 未实现 |
| DownloadBackendFileToClient | 平台通用编辑器动作 | 未实现 |
| DropAnError | 平台通用编辑器动作 | 未实现 |
| DropAnErrorWithAttachments | 平台通用编辑器动作 | 未实现 |
| DropAnOutOfMemoryError | 平台通用编辑器动作 | 未实现 |
| DropConnectionForShortTime | 平台通用编辑器动作 | 未实现 |
| DropPluginError | 平台通用编辑器动作 | 未实现 |
| DumbMode | 平台通用编辑器动作 | 未实现 |
| DumbModeTremble | 平台通用编辑器动作 | 未实现 |
| DumpAllHighlightersAction | 平台通用编辑器动作 | 未实现 |
| DumpCodeStyleCache | 平台通用编辑器动作 | 未实现 |
| DumpEditorsAction | 平台通用编辑器动作 | 未实现 |
| DumpEditorStateInternal | 平台通用编辑器动作 | 未实现 |
| DumpExtensions | 平台通用编辑器动作 | 未实现 |
| DumpFeaturesTrainerText | 平台通用编辑器动作 | 未实现 |
| DumpFoldingAction | 平台通用编辑器动作 | 未实现 |
| DumpFormattingModel | 平台通用编辑器动作 | 未实现 |
| DumpFrontendPsiAction | 平台通用编辑器动作 | 未实现 |
| DumpGutterMarksAction | 平台通用编辑器动作 | 未实现 |
| DumpHighlightersAction | 平台通用编辑器动作 | 未实现 |
| DumpHighlighterTextWithKeys | 平台通用编辑器动作 | 未实现 |
| DumpHintsAction | 平台通用编辑器动作 | 未实现 |
| DumpIElementTypes | 平台通用编辑器动作 | 未实现 |
| DumpInspectionDescriptions | 平台通用编辑器动作 | 未实现 |
| DumpIntentionsDescriptions | 平台通用编辑器动作 | 未实现 |
| DumpLoadedInspections | 平台通用编辑器动作 | 未实现 |
| DumpLookupElementWeights | 平台通用编辑器动作 | 未实现 |
| DumpMLCompletionFeatures | 平台通用编辑器动作 | 未实现 |
| DumpPluginDescriptorsAction | 平台通用编辑器动作 | 未实现 |
| DumpRunConfigurationTypes | 平台通用编辑器动作 | 未实现 |
| DumpScreenConfiguration | 平台通用编辑器动作 | 未实现 |
| DumpStickyLinesAction | 平台通用编辑器动作 | 未实现 |
| DumpTextAttributeKeysBreakdown | 平台通用编辑器动作 | 未实现 |
| DumpTextAttributeTroubleshootingData | 平台通用编辑器动作 | 未实现 |
| DumpVfsInfoForExcludedFiles | 平台通用编辑器动作 | 未实现 |
| DumpVfsInfoForFsRoot | 平台通用编辑器动作 | 未实现 |
| DumpWatchedRoots | 平台通用编辑器动作 | 未实现 |
| DuplicatesForm.SendToLeft | 平台通用编辑器动作 | 未实现 |
| DuplicatesForm.SendToRight | 平台通用编辑器动作 | 未实现 |
| DupLocate | 平台通用编辑器动作 | 未实现 |
| EditBookmark | 搜索与导航 | 未实现 |
| EditBreakpoint | 平台通用编辑器动作 | 未实现 |
| EditCellPromoAction | 平台通用编辑器动作 | 未实现 |
| EditCustomProperties | 平台通用编辑器动作 | 未实现 |
| EditCustomVmOptions | 平台通用编辑器动作 | 未实现 |
| EditInspectionSettings | 平台通用编辑器动作 | 未实现 |
| EditMacros | 平台通用编辑器动作 | 未实现 |
| EditorAddCaretPerSelectedLine | 平台通用编辑器动作 | 未实现 |
| EditorAddOrRemoveCaret | 平台通用编辑器动作 | 未实现 |
| EditorAddRectangularSelectionOnMouseDrag | 平台通用编辑器动作 | 未实现 |
| EditorBackSpace | 平台通用编辑器动作 | 未实现 |
| EditorBackwardParagraph | 平台通用编辑器动作 | 未实现 |
| EditorBackwardParagraphWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorBreadcrumbsHideBoth | 平台通用编辑器动作 | 未实现 |
| EditorBreadcrumbsShowAbove | 平台通用编辑器动作 | 未实现 |
| EditorBreadcrumbsShowBelow | 平台通用编辑器动作 | 未实现 |
| EditorCenterView | 平台通用编辑器动作 | 未实现 |
| EditorChooseLookupItem | 平台通用编辑器动作 | 未实现 |
| EditorChooseLookupItemCompleteStatement | 平台通用编辑器动作 | 未实现 |
| EditorChooseLookupItemDot | 平台通用编辑器动作 | 未实现 |
| EditorChooseLookupItemReplace | 平台通用编辑器动作 | 未实现 |
| EditorCloneCaretAbove | 平台通用编辑器动作 | 未实现 |
| EditorCloneCaretBelow | 平台通用编辑器动作 | 未实现 |
| EditorCodeBlockEnd | 平台通用编辑器动作 | 未实现 |
| EditorCodeBlockEndWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorCodeBlockStart | 平台通用编辑器动作 | 未实现 |
| EditorCodeBlockStartWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorCompleteStatement | 平台通用编辑器动作 | 未实现 |
| EditorContextInfo | 平台通用编辑器动作 | 未实现 |
| EditorCopy | 平台通用编辑器动作 | 未实现 |
| EditorCreateRectangularSelection | 平台通用编辑器动作 | 未实现 |
| EditorCreateRectangularSelectionOnMouseDrag | 平台通用编辑器动作 | 未实现 |
| EditorCut | 平台通用编辑器动作 | 未实现 |
| EditorCutLineBackward | 平台通用编辑器动作 | 未实现 |
| EditorCutLineEnd | 平台通用编辑器动作 | 未实现 |
| EditorDecreaseFontSize | 平台通用编辑器动作 | 未实现 |
| EditorDecreaseFontSizeGlobal | 平台通用编辑器动作 | 未实现 |
| EditorDelete | 平台通用编辑器动作 | 未实现 |
| EditorDeleteLine | 平台通用编辑器动作 | 已实现 |
| EditorDeleteToLineEnd | 平台通用编辑器动作 | 未实现 |
| EditorDeleteToLineStart | 平台通用编辑器动作 | 未实现 |
| EditorDeleteToWordEnd | 平台通用编辑器动作 | 未实现 |
| EditorDeleteToWordEndInDifferentHumpsMode | 平台通用编辑器动作 | 未实现 |
| EditorDeleteToWordStart | 平台通用编辑器动作 | 未实现 |
| EditorDeleteToWordStartInDifferentHumpsMode | 平台通用编辑器动作 | 未实现 |
| EditorDown | 平台通用编辑器动作 | 未实现 |
| EditorDownWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorDuplicate | 平台通用编辑器动作 | 已实现 |
| EditorDuplicateLines | 平台通用编辑器动作 | 未实现 |
| EditorEnter | 平台通用编辑器动作 | 未实现 |
| EditorEscape | 平台通用编辑器动作 | 未实现 |
| EditorFocusGutter | 平台通用编辑器动作 | 未实现 |
| EditorForwardParagraph | 平台通用编辑器动作 | 未实现 |
| EditorForwardParagraphWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorGutterToggleGlobalIndentLines | 平台通用编辑器动作 | 未实现 |
| EditorGutterToggleGlobalLineNumbers | 平台通用编辑器动作 | 未实现 |
| EditorGutterToggleGlobalStickyLines | 平台通用编辑器动作 | 未实现 |
| EditorHungryBackSpace | 平台通用编辑器动作 | 未实现 |
| EditorIncreaseFontSize | 平台通用编辑器动作 | 未实现 |
| EditorIncreaseFontSizeGlobal | 平台通用编辑器动作 | 未实现 |
| EditorIndentLineOrSelection | 平台通用编辑器动作 | 未实现 |
| EditorIndentSelection | 平台通用编辑器动作 | 已实现 |
| EditorJoinLines | 平台通用编辑器动作 | 已实现 |
| EditorKillRegion | 平台通用编辑器动作 | 未实现 |
| EditorKillRingSave | 平台通用编辑器动作 | 未实现 |
| EditorKillToWordEnd | 平台通用编辑器动作 | 未实现 |
| EditorKillToWordStart | 平台通用编辑器动作 | 未实现 |
| EditorLeft | 平台通用编辑器动作 | 未实现 |
| EditorLeftWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorLineEnd | 平台通用编辑器动作 | 未实现 |
| EditorLineEndWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorLineStart | 平台通用编辑器动作 | 未实现 |
| EditorLineStartWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorLookupDown | 平台通用编辑器动作 | 未实现 |
| EditorLookupSelectionDown | 平台通用编辑器动作 | 未实现 |
| EditorLookupSelectionUp | 平台通用编辑器动作 | 未实现 |
| EditorLookupUp | 平台通用编辑器动作 | 未实现 |
| EditorMatchBrace | 平台通用编辑器动作 | 未实现 |
| EditorMoveDownAndScroll | 平台通用编辑器动作 | 未实现 |
| EditorMoveDownAndScrollWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorMoveToPageBottom | 平台通用编辑器动作 | 未实现 |
| EditorMoveToPageBottomWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorMoveToPageTop | 平台通用编辑器动作 | 未实现 |
| EditorMoveToPageTopWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorMoveUpAndScroll | 平台通用编辑器动作 | 未实现 |
| EditorMoveUpAndScrollWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorNextWord | 平台通用编辑器动作 | 未实现 |
| EditorNextWordInDifferentHumpsMode | 平台通用编辑器动作 | 未实现 |
| EditorNextWordInDifferentHumpsModeWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorNextWordWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorPageDown | 平台通用编辑器动作 | 未实现 |
| EditorPageDownWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorPageUp | 平台通用编辑器动作 | 未实现 |
| EditorPageUpWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorPaste | 平台通用编辑器动作 | 未实现 |
| EditorPasteFromX11 | 平台通用编辑器动作 | 未实现 |
| EditorPasteSimple | 平台通用编辑器动作 | 未实现 |
| EditorPreviousWord | 平台通用编辑器动作 | 未实现 |
| EditorPreviousWordInDifferentHumpsMode | 平台通用编辑器动作 | 未实现 |
| EditorPreviousWordInDifferentHumpsModeWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorPreviousWordWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorResetFontSize | 平台通用编辑器动作 | 未实现 |
| EditorResetFontSizeGlobal | 平台通用编辑器动作 | 未实现 |
| EditorReverseLines | 平台通用编辑器动作 | 未实现 |
| EditorRight | 平台通用编辑器动作 | 未实现 |
| EditorRightWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorScrollBottom | 平台通用编辑器动作 | 未实现 |
| EditorScrollDown | 平台通用编辑器动作 | 未实现 |
| EditorScrollDownAndMove | 平台通用编辑器动作 | 未实现 |
| EditorScrollLeft | 平台通用编辑器动作 | 未实现 |
| EditorScrollRight | 平台通用编辑器动作 | 未实现 |
| EditorScrollToCenter | 平台通用编辑器动作 | 未实现 |
| EditorScrollTop | 平台通用编辑器动作 | 未实现 |
| EditorScrollUp | 平台通用编辑器动作 | 未实现 |
| EditorScrollUpAndMove | 平台通用编辑器动作 | 未实现 |
| EditorSearchSession.NextOccurrenceAction | 平台通用编辑器动作 | 未实现 |
| EditorSearchSession.PrevOccurrence | 平台通用编辑器动作 | 未实现 |
| EditorSearchSession.ToggleMatchCase | 平台通用编辑器动作 | 未实现 |
| EditorSearchSession.ToggleRegex | 平台通用编辑器动作 | 未实现 |
| EditorSearchSession.ToggleWholeWordsOnlyAction | 平台通用编辑器动作 | 未实现 |
| EditorSelectLine | 平台通用编辑器动作 | 未实现 |
| EditorSelectSingleLineAtCaret | 平台通用编辑器动作 | 未实现 |
| EditorSelectWord | 平台通用编辑器动作 | 未实现 |
| EditorSelectWordAtCurrentCaret | 平台通用编辑器动作 | 未实现 |
| EditorSetContentBasedBidiTextDirection | 平台通用编辑器动作 | 未实现 |
| EditorSetLtrBidiTextDirection | 平台通用编辑器动作 | 未实现 |
| EditorSetRtlBidiTextDirection | 平台通用编辑器动作 | 未实现 |
| EditorShowGutterIconTooltip | 平台通用编辑器动作 | 未实现 |
| EditorSortLines | 平台通用编辑器动作 | 已实现 |
| EditorSplitLine | 平台通用编辑器动作 | 已实现 |
| EditorStartNewLine | 平台通用编辑器动作 | 未实现 |
| EditorStartNewLineBefore | 平台通用编辑器动作 | 未实现 |
| EditorStickyConfigure | 平台通用编辑器动作 | 未实现 |
| EditorStickyLinesDisable | 平台通用编辑器动作 | 未实现 |
| EditorStickyLinesDisableForLang | 平台通用编辑器动作 | 未实现 |
| EditorSwapSelectionBoundaries | 平台通用编辑器动作 | 未实现 |
| EditorTab | 平台通用编辑器动作 | 未实现 |
| EditorTextEnd | 平台通用编辑器动作 | 未实现 |
| EditorTextEndWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorTextStart | 平台通用编辑器动作 | 未实现 |
| EditorTextStartWithSelection | 平台通用编辑器动作 | 未实现 |
| EditorToggleCase | 平台通用编辑器动作 | 已实现 |
| EditorToggleColumnMode | 平台通用编辑器动作 | 未实现 |
| EditorToggleInsertState | 平台通用编辑器动作 | 未实现 |
| EditorToggleShowBreadcrumbs | 平台通用编辑器动作 | 未实现 |
| EditorToggleShowGutterIcons | 平台通用编辑器动作 | 未实现 |
| EditorToggleShowIndentLines | 平台通用编辑器动作 | 未实现 |
| EditorToggleShowLineNumbers | 平台通用编辑器动作 | 已实现 |
| EditorToggleShowWhitespaces | 平台通用编辑器动作 | 未实现 |
| EditorToggleStickySelection | 平台通用编辑器动作 | 未实现 |
| EditorToggleUseSoftWraps | 平台通用编辑器动作 | 未实现 |
| EditorToggleUseSoftWrapsInPreview | 平台通用编辑器动作 | 未实现 |
| EditorTranspose | 平台通用编辑器动作 | 未实现 |
| EditorUnindentSelection | 平台通用编辑器动作 | 已实现 |
| EditorUniqueLines | 平台通用编辑器动作 | 未实现 |
| EditorUnSelectWord | 平台通用编辑器动作 | 未实现 |
| EditorUp | 平台通用编辑器动作 | 未实现 |
| EditorUpWithSelection | 平台通用编辑器动作 | 未实现 |
| editRunConfigurations | 平台通用编辑器动作 | 未实现 |
| EditSource | 平台通用编辑器动作 | 未实现 |
| EditSourceInNewWindow | 平台通用编辑器动作 | 未实现 |
| EditSourceNotInEditor | 平台通用编辑器动作 | 未实现 |
| EditTestSchemeAction | 平台通用编辑器动作 | 未实现 |
| EmacsStyleIndent | 平台通用编辑器动作 | 未实现 |
| EmmetNextEditPoint | 平台通用编辑器动作 | 未实现 |
| EmmetPreview | 平台通用编辑器动作 | 未实现 |
| EmmetPreviousEditPoint | 平台通用编辑器动作 | 未实现 |
| EmmetUpdateTag | 平台通用编辑器动作 | 未实现 |
| EmojiAndSymbols | 平台通用编辑器动作 | 未实现 |
| EmojiPicker.Open | 外部系统与构建 | 未实现 |
| EnableCommandCompletion | 平台通用编辑器动作 | 未实现 |
| EnableMetalRendering | 平台通用编辑器动作 | 未实现 |
| EnableWayland | 平台通用编辑器动作 | 未实现 |
| EnterMonolithMode | 平台通用编辑器动作 | 未实现 |
| EnterSplitMode | 平台通用编辑器动作 | 未实现 |
| EscapeEntities | 平台通用编辑器动作 | 未实现 |
| EvaluateExpression | 平台通用编辑器动作 | 未实现 |
| ExcludeFromProjectAction | 平台通用编辑器动作 | 未实现 |
| ExecutionTargets | 平台通用编辑器动作 | 未实现 |
| Exit | 平台通用编辑器动作 | 未实现 |
| ExpandAll | 平台通用编辑器动作 | 未实现 |
| ExpandAllRegions | 平台通用编辑器动作 | 未实现 |
| ExpandAllToLevel1 | 平台通用编辑器动作 | 未实现 |
| ExpandAllToLevel2 | 平台通用编辑器动作 | 未实现 |
| ExpandAllToLevel3 | 平台通用编辑器动作 | 未实现 |
| ExpandAllToLevel4 | 平台通用编辑器动作 | 未实现 |
| ExpandAllToLevel5 | 平台通用编辑器动作 | 未实现 |
| ExpandCollapseToggleAction | 平台通用编辑器动作 | 未实现 |
| ExpandDocComments | 平台通用编辑器动作 | 未实现 |
| ExpandExpandableComponent | 平台通用编辑器动作 | 未实现 |
| ExpandLiveTemplateByTab | 平台通用编辑器动作 | 未实现 |
| ExpandLiveTemplateCustom | 平台通用编辑器动作 | 未实现 |
| ExpandRecursively | 平台通用编辑器动作 | 未实现 |
| ExpandRegion | 平台通用编辑器动作 | 未实现 |
| ExpandRegionRecursively | 平台通用编辑器动作 | 未实现 |
| ExpandToLevel1 | 平台通用编辑器动作 | 未实现 |
| ExpandToLevel2 | 平台通用编辑器动作 | 未实现 |
| ExpandToLevel3 | 平台通用编辑器动作 | 未实现 |
| ExpandToLevel4 | 平台通用编辑器动作 | 未实现 |
| ExpandToLevel5 | 平台通用编辑器动作 | 未实现 |
| ExpandTreeNode | 平台通用编辑器动作 | 未实现 |
| ExportSettings | 平台通用编辑器动作 | 未实现 |
| ExportTestResults | 平台通用编辑器动作 | 未实现 |
| ExportToHTML | 平台通用编辑器动作 | 未实现 |
| ExportToTextFile | 平台通用编辑器动作 | 未实现 |
| ExpressionTypeInfo | 平台通用编辑器动作 | 未实现 |
| ExternalJavaDoc | 文档与富文本 | 未实现 |
| ExternalSystem.AfterCompile | 外部系统与构建 | 未实现 |
| ExternalSystem.AfterRebuild | 外部系统与构建 | 未实现 |
| ExternalSystem.AfterSync | 外部系统与构建 | 未实现 |
| ExternalSystem.AssignRunConfigurationShortcut | 外部系统与构建 | 未实现 |
| ExternalSystem.AssignShortcut | 外部系统与构建 | 未实现 |
| ExternalSystem.BeforeCompile | 外部系统与构建 | 未实现 |
| ExternalSystem.BeforeRebuild | 外部系统与构建 | 未实现 |
| ExternalSystem.BeforeRun | 外部系统与构建 | 未实现 |
| ExternalSystem.BeforeSync | 外部系统与构建 | 未实现 |
| ExternalSystem.CollapseAll | 外部系统与构建 | 未实现 |
| ExternalSystem.DetachProject | 外部系统与构建 | 未实现 |
| ExternalSystem.EditRunConfiguration | 外部系统与构建 | 未实现 |
| ExternalSystem.ExpandAll | 外部系统与构建 | 未实现 |
| ExternalSystem.GroupModules | 外部系统与构建 | 未实现 |
| ExternalSystem.GroupTasks | 外部系统与构建 | 未实现 |
| ExternalSystem.HideProjectRefreshAction | 外部系统与构建 | 未实现 |
| ExternalSystem.IgnoreProject | 外部系统与构建 | 未实现 |
| ExternalSystem.OpenConfig | 外部系统与构建 | 未实现 |
| ExternalSystem.OpenTasksActivationManager | 外部系统与构建 | 未实现 |
| ExternalSystem.ProjectRefreshAction | 外部系统与构建 | 未实现 |
| ExternalSystem.RefreshAllProjects | 外部系统与构建 | 未实现 |
| ExternalSystem.RefreshProject | 外部系统与构建 | 未实现 |
| ExternalSystem.RemoveRunConfiguration | 外部系统与构建 | 未实现 |
| ExternalSystem.RunTask | 外部系统与构建 | 未实现 |
| ExternalSystem.SelectProjectDataToImport | 外部系统与构建 | 未实现 |
| ExternalSystem.ShowCommonSettings | 外部系统与构建 | 未实现 |
| ExternalSystem.ShowIgnored | 外部系统与构建 | 未实现 |
| ExternalSystem.ShowInheritedTasks | 外部系统与构建 | 未实现 |
| ExternalSystem.ShowSettings | 外部系统与构建 | 未实现 |
| ExtractClass | 平台通用编辑器动作 | 未实现 |
| ExtractInclude | 平台通用编辑器动作 | 未实现 |
| ExtractInterface | 搜索与导航 | 未实现 |
| ExtractMethod | 平台通用编辑器动作 | 未实现 |
| ExtractModule | 平台通用编辑器动作 | 未实现 |
| ExtractSuperclass | 搜索与导航 | 未实现 |
| FileChooser.Delete | 外部系统与构建 | 未实现 |
| FileChooser.GoBackward | 外部系统与构建 | 未实现 |
| FileChooser.GoForward | 外部系统与构建 | 未实现 |
| FileChooser.GotoDesktop | 外部系统与构建 | 未实现 |
| FileChooser.GotoHome | 外部系统与构建 | 未实现 |
| FileChooser.GotoModule | 外部系统与构建 | 未实现 |
| FileChooser.GoToParent | 外部系统与构建 | 未实现 |
| FileChooser.GotoProject | 外部系统与构建 | 未实现 |
| FileChooser.GoToRoot | 外部系统与构建 | 未实现 |
| FileChooser.GoToWslHome | 外部系统与构建 | 未实现 |
| FileChooser.LightEditGotoOpenedFile | 外部系统与构建 | 未实现 |
| FileChooser.NewFile | 外部系统与构建 | 未实现 |
| FileChooser.NewFolder | 外部系统与构建 | 未实现 |
| FileChooser.Refresh | 外部系统与构建 | 未实现 |
| FileChooser.ShowHidden | 外部系统与构建 | 未实现 |
| FileChooser.ToggleDetection | 外部系统与构建 | 未实现 |
| FileChooser.TogglePathBar | 外部系统与构建 | 未实现 |
| FileEditor.ImportToDatabase | 外部系统与构建 | 未实现 |
| FileEditor.OpenDataEditor | 外部系统与构建 | 未实现 |
| FileEditor.OpenDataViewer | 外部系统与构建 | 未实现 |
| FileHistory.AnnotateRevision | 版本控制与本地历史 | 未实现 |
| FileStructurePopup | 搜索与导航 | 已实现 |
| FileTransferSimulation | 平台通用编辑器动作 | 未实现 |
| FillParagraph | 平台通用编辑器动作 | 未实现 |
| Find | 平台通用编辑器动作 | 未实现 |
| FindInPath | 平台通用编辑器动作 | 未实现 |
| FindNext | 平台通用编辑器动作 | 未实现 |
| FindPrevious | 平台通用编辑器动作 | 未实现 |
| FindPrevWordAtCaret | 平台通用编辑器动作 | 未实现 |
| FindSelectionInPath | 平台通用编辑器动作 | 未实现 |
| FindUsages | 搜索与导航 | 已实现 |
| FindUsagesInFile | 搜索与导航 | 未实现 |
| FindWordAtCaret | 平台通用编辑器动作 | 未实现 |
| FitColumnWidthToViewport | 平台通用编辑器动作 | 未实现 |
| FixCellPromoAction | 平台通用编辑器动作 | 未实现 |
| FixDocComment | 平台通用编辑器动作 | 未实现 |
| FixLineSeparators | 平台通用编辑器动作 | 未实现 |
| Floating.CodeToolbar.Disable | 外部系统与构建 | 未实现 |
| Floating.CodeToolbar.SurroundWithIf | 外部系统与构建 | 未实现 |
| Floating.CodeToolbar.SurroundWithTryCatch | 外部系统与构建 | 未实现 |
| Floating.CodeToolbar.SurroundWithTryCatchFinally | 外部系统与构建 | 未实现 |
| FloatMode | 平台通用编辑器动作 | 未实现 |
| FocusEditor | 平台通用编辑器动作 | 未实现 |
| FocusMainToolbar | 平台通用编辑器动作 | 未实现 |
| FocusStatusBar | 平台通用编辑器动作 | 未实现 |
| fontEditorPreview.ToggleBoldFont | 外部系统与构建 | 未实现 |
| ForceIndexRebuild | 平台通用编辑器动作 | 未实现 |
| ForceIndexRescanning | 平台通用编辑器动作 | 未实现 |
| ForceReconnect | 平台通用编辑器动作 | 未实现 |
| ForceRefresh | 平台通用编辑器动作 | 未实现 |
| ForceRunToCursor | 调试与运行 | 未实现 |
| ForceStepInto | 平台通用编辑器动作 | 未实现 |
| ForceStepOver | 调试与运行 | 未实现 |
| ForgetToolboxWasOpenedAction | 平台通用编辑器动作 | 未实现 |
| Forward | 搜索与导航 | 未实现 |
| ForwardPortAction | 搜索与导航 | 未实现 |
| ForwardPortAndNavigateInBrowser | 搜索与导航 | 未实现 |
| FrequentBackgroundReadAction | 平台通用编辑器动作 | 未实现 |
| FrequentBackgroundWriteAction | 平台通用编辑器动作 | 未实现 |
| Frontend.ChangesView.GroupBy.Directory | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.GroupBy.Module | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.GroupBy.Repository | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.Shelf.CreatePatchFromChanges | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.Shelf.CreatePatchFromChanges.Clipboard | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.Shelf.ImportFromPatches | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.Shelf.Rename | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.Shelf.Restore | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.ShowDiff | 外部系统与构建 | 未实现 |
| Frontend.ChangesView.UnshelveSilently | 外部系统与构建 | 未实现 |
| Frontend.Delete.Action | 外部系统与构建 | 未实现 |
| Frontend.EditSource | 外部系统与构建 | 未实现 |
| Frontend.ShelveChanges.UnshelveWithDialog | 外部系统与构建 | 未实现 |
| Frontend.Vcs.CompareWithLocal | 外部系统与构建 | 未实现 |
| Frontend.Vcs.ShowStandaloneDiff.window | 外部系统与构建 | 未实现 |
| FullLine.CommitMessageCompletionOptInSurveyAction | 平台通用编辑器动作 | 未实现 |
| FullLine.GenerateContextAction | 平台通用编辑器动作 | 未实现 |
| FullLine.ShowFeedbackDialogsAction | 平台通用编辑器动作 | 未实现 |
| FullLine.ShowSettingsAction | 平台通用编辑器动作 | 未实现 |
| FullyExpandTreeNode | 平台通用编辑器动作 | 未实现 |
| Generate | 平台通用编辑器动作 | 未实现 |
| GenerateCoverageReport | 调试与运行 | 未实现 |
| GenerateEventsScheme | 平台通用编辑器动作 | 未实现 |
| GenerateXmlTag | 平台通用编辑器动作 | 未实现 |
| Git.Add | 版本控制与本地历史 | 未实现 |
| Git.AddCommitToRemoteBranch | 版本控制与本地历史 | 未实现 |
| Git.Branches | 版本控制与本地历史 | 未实现 |
| git.branches.group.by.directory | 版本控制与本地历史 | 未实现 |
| git.branches.group.by.repository | 版本控制与本地历史 | 未实现 |
| Git.Branches.Popup.Fetch | 版本控制与本地历史 | 未实现 |
| git.branches.popup.filter.by.action | 版本控制与本地历史 | 未实现 |
| git.branches.popup.filter.by.repository | 版本控制与本地历史 | 未实现 |
| git.branches.popup.resize | 版本控制与本地历史 | 未实现 |
| git.branches.show.recent | 版本控制与本地历史 | 未实现 |
| git.branches.show.tags | 版本控制与本地历史 | 未实现 |
| Git.BrowseRepoAtRevision | 版本控制与本地历史 | 未实现 |
| Git.ChangesView.AcceptTheirs | 版本控制与本地历史 | 未实现 |
| Git.ChangesView.AcceptYours | 版本控制与本地历史 | 未实现 |
| Git.ChangesView.Merge | 版本控制与本地历史 | 未实现 |
| Git.Checkout.Update | 版本控制与本地历史 | 未实现 |
| Git.CheckoutRevision | 版本控制与本地历史 | 未实现 |
| Git.CherryPick.Abort | 版本控制与本地历史 | 未实现 |
| Git.CherryPick.Continue | 版本控制与本地历史 | 未实现 |
| Git.Cleanup.Branches | 版本控制与本地历史 | 未实现 |
| Git.Clone | 版本控制与本地历史 | 未实现 |
| Git.Commit.And.Push.Executor | 版本控制与本地历史 | 未实现 |
| Git.Commit.Stage | 版本控制与本地历史 | 未实现 |
| Git.CompareWithBranch | 版本控制与本地历史 | 未实现 |
| Git.Configure.Remotes | 版本控制与本地历史 | 未实现 |
| Git.CreateNewBranch | 版本控制与本地历史 | 未实现 |
| Git.CreateNewBranch.FromCommit | 版本控制与本地历史 | 未实现 |
| Git.CreateNewTag | 版本控制与本地历史 | 未实现 |
| Git.CreateNewWorkingTree | 版本控制与本地历史 | 未实现 |
| Git.Drop.Commits | 版本控制与本地历史 | 未实现 |
| Git.Drop.Selected.Changes | 版本控制与本地历史 | 未实现 |
| Git.Fetch | 版本控制与本地历史 | 未实现 |
| Git.FindMergedLocalBranches | 版本控制与本地历史 | 未实现 |
| Git.Fixup.To.Commit | 版本控制与本地历史 | 未实现 |
| Git.Init | 版本控制与本地历史 | 未实现 |
| Git.InMemory.Extract.Selected.Changes | 版本控制与本地历史 | 未实现 |
| Git.Interactive.Rebase | 版本控制与本地历史 | 未实现 |
| Git.Log | 版本控制与本地历史 | 未实现 |
| Git.Log.Branches.Change.Branch.Filter | 版本控制与本地历史 | 未实现 |
| Git.Log.Branches.Change.Branch.Filter.On.Selection | 版本控制与本地历史 | 未实现 |
| Git.Log.Branches.Navigate.Log.To.Branch.On.Selection | 版本控制与本地历史 | 未实现 |
| Git.Log.Branches.Navigate.Log.To.Selected.Branch | 版本控制与本地历史 | 未实现 |
| Git.Log.Hide.Branches | 版本控制与本地历史 | 未实现 |
| Git.Log.HighlightCherryPickedCommits | 版本控制与本地历史 | 未实现 |
| Git.Log.Show.Command | 版本控制与本地历史 | 未实现 |
| Git.Merge | 版本控制与本地历史 | 未实现 |
| Git.Merge.Abort | 版本控制与本地历史 | 未实现 |
| Git.Merge.Commit | 版本控制与本地历史 | 未实现 |
| Git.New.Branch.In.Log | 版本控制与本地历史 | 未实现 |
| Git.OpenExcludeFile | 版本控制与本地历史 | 未实现 |
| Git.PrefillRecentPushTargets | 版本控制与本地历史 | 未实现 |
| Git.Pull | 版本控制与本地历史 | 未实现 |
| Git.PushSelectedCommits | 版本控制与本地历史 | 未实现 |
| Git.PushUpToCommit | 版本控制与本地历史 | 未实现 |
| Git.Rebase | 版本控制与本地历史 | 未实现 |
| Git.Rebase.Abort | 版本控制与本地历史 | 未实现 |
| Git.Rebase.Continue | 版本控制与本地历史 | 未实现 |
| Git.Rebase.Skip | 版本控制与本地历史 | 未实现 |
| Git.Ref.Compare.With | 版本控制与本地历史 | 未实现 |
| Git.Ref.Diff.With.Local | 版本控制与本地历史 | 未实现 |
| Git.Rename.Local.Branch | 版本控制与本地历史 | 未实现 |
| Git.Reset | 版本控制与本地历史 | 未实现 |
| Git.Reset.In.Log | 版本控制与本地历史 | 未实现 |
| Git.ResolveConflicts | 版本控制与本地历史 | 未实现 |
| Git.Revert.Abort | 版本控制与本地历史 | 未实现 |
| Git.Revert.In.Log | 版本控制与本地历史 | 未实现 |
| Git.RevertResolved | 版本控制与本地历史 | 未实现 |
| Git.Reword.Commit | 版本控制与本地历史 | 未实现 |
| Git.Show.Stage | 版本控制与本地历史 | 未实现 |
| Git.Show.Stash | 版本控制与本地历史 | 未实现 |
| Git.Show.WorkingTrees | 版本控制与本地历史 | 未实现 |
| Git.ShowBranches | 版本控制与本地历史 | 未实现 |
| Git.Squash.Commits | 版本控制与本地历史 | 未实现 |
| Git.Squash.Into.Commit | 版本控制与本地历史 | 未实现 |
| Git.Stage.AcceptTheirs | 版本控制与本地历史 | 未实现 |
| Git.Stage.AcceptYours | 版本控制与本地历史 | 未实现 |
| Git.Stage.Add | 版本控制与本地历史 | 未实现 |
| Git.Stage.Add.All | 版本控制与本地历史 | 未实现 |
| Git.Stage.Add.No.Content | 版本控制与本地历史 | 未实现 |
| Git.Stage.Add.Tracked | 版本控制与本地历史 | 未实现 |
| Git.Stage.Compare.Local.Staged | 版本控制与本地历史 | 未实现 |
| Git.Stage.Compare.Staged.Head | 版本控制与本地历史 | 未实现 |
| Git.Stage.Compare.Staged.Local | 版本控制与本地历史 | 未实现 |
| Git.Stage.Compare.Three.Versions | 版本控制与本地历史 | 未实现 |
| Git.Stage.Disable | 版本控制与本地历史 | 未实现 |
| Git.Stage.Enable | 版本控制与本地历史 | 未实现 |
| Git.Stage.Merge | 版本控制与本地历史 | 未实现 |
| Git.Stage.Reset | 版本控制与本地历史 | 未实现 |
| Git.Stage.Revert | 版本控制与本地历史 | 未实现 |
| Git.Stage.Show.Local | 版本控制与本地历史 | 未实现 |
| Git.Stage.Show.Staged | 版本控制与本地历史 | 未实现 |
| Git.Stage.Stash.Files | 版本控制与本地历史 | 未实现 |
| Git.Stage.ThreeSideDiff | 版本控制与本地历史 | 未实现 |
| Git.Stage.ToggleCommitAll | 版本控制与本地历史 | 未实现 |
| Git.Stage.ToggleIgnored | 版本控制与本地历史 | 未实现 |
| Git.Stash | 版本控制与本地历史 | 未实现 |
| Git.Stash.Apply | 版本控制与本地历史 | 未实现 |
| Git.Stash.Clear | 版本控制与本地历史 | 未实现 |
| Git.Stash.Drop | 版本控制与本地历史 | 未实现 |
| Git.Stash.Pop | 版本控制与本地历史 | 未实现 |
| Git.Stash.Refresh | 版本控制与本地历史 | 未实现 |
| Git.Stash.Silently | 版本控制与本地历史 | 未实现 |
| Git.Stash.Toggle.Split.Preview | 版本控制与本地历史 | 未实现 |
| Git.Stash.UnstashAs | 版本控制与本地历史 | 未实现 |
| Git.Tag | 版本控制与本地历史 | 未实现 |
| Git.Tag.Push | 版本控制与本地历史 | 未实现 |
| Git.Toolbar.ShowMoreActions | 版本控制与本地历史 | 未实现 |
| Git.Uncommit | 版本控制与本地历史 | 未实现 |
| Git.Unshallow | 版本控制与本地历史 | 未实现 |
| Git.Unstash | 版本控制与本地历史 | 未实现 |
| git.update.force.pushed.branch | 版本控制与本地历史 | 未实现 |
| Git.WorkingTrees.Open | 版本控制与本地历史 | 未实现 |
| Git.WorkingTrees.OpenReview | 版本控制与本地历史 | 未实现 |
| Git.WorkingTrees.Prune | 版本控制与本地历史 | 未实现 |
| Git.WorkingTrees.Refresh | 版本控制与本地历史 | 未实现 |
| Git.WorkingTrees.Remove | 版本控制与本地历史 | 未实现 |
| Git.WorkingTrees.ToggleLock | 版本控制与本地历史 | 未实现 |
| git4idea.commands.TestGitHttpLoginDialogAction | 版本控制与本地历史 | 未实现 |
| GoGenerateFileAction | 平台通用编辑器动作 | 未实现 |
| GotoAction | 平台通用编辑器动作 | 未实现 |
| GotoBookmark0 | 搜索与导航 | 未实现 |
| GotoBookmark1 | 搜索与导航 | 已实现 |
| GotoBookmark2 | 搜索与导航 | 已实现 |
| GotoBookmark3 | 搜索与导航 | 已实现 |
| GotoBookmark4 | 搜索与导航 | 已实现 |
| GotoBookmark5 | 搜索与导航 | 已实现 |
| GotoBookmark6 | 搜索与导航 | 已实现 |
| GotoBookmark7 | 搜索与导航 | 已实现 |
| GotoBookmark8 | 搜索与导航 | 已实现 |
| GotoBookmark9 | 搜索与导航 | 已实现 |
| GotoBookmarkA | 搜索与导航 | 未实现 |
| GotoBookmarkB | 搜索与导航 | 未实现 |
| GotoBookmarkC | 搜索与导航 | 未实现 |
| GotoBookmarkD | 搜索与导航 | 未实现 |
| GotoBookmarkE | 搜索与导航 | 未实现 |
| GotoBookmarkF | 搜索与导航 | 未实现 |
| GotoBookmarkG | 搜索与导航 | 未实现 |
| GotoBookmarkH | 搜索与导航 | 未实现 |
| GotoBookmarkI | 搜索与导航 | 未实现 |
| GotoBookmarkJ | 搜索与导航 | 未实现 |
| GotoBookmarkK | 搜索与导航 | 未实现 |
| GotoBookmarkL | 搜索与导航 | 未实现 |
| GotoBookmarkM | 搜索与导航 | 未实现 |
| GotoBookmarkN | 搜索与导航 | 未实现 |
| GotoBookmarkO | 搜索与导航 | 未实现 |
| GotoBookmarkP | 搜索与导航 | 未实现 |
| GotoBookmarkQ | 搜索与导航 | 未实现 |
| GotoBookmarkR | 搜索与导航 | 未实现 |
| GotoBookmarkS | 搜索与导航 | 未实现 |
| GotoBookmarkT | 搜索与导航 | 未实现 |
| GotoBookmarkU | 搜索与导航 | 未实现 |
| GotoBookmarkV | 搜索与导航 | 未实现 |
| GotoBookmarkW | 搜索与导航 | 未实现 |
| GotoBookmarkX | 搜索与导航 | 未实现 |
| GotoBookmarkY | 搜索与导航 | 未实现 |
| GotoBookmarkZ | 搜索与导航 | 未实现 |
| GotoChangedFile | 平台通用编辑器动作 | 未实现 |
| GotoClass | 平台通用编辑器动作 | 未实现 |
| GotoCustomRegion | 平台通用编辑器动作 | 未实现 |
| GotoDatabaseObject | 平台通用编辑器动作 | 未实现 |
| GotoDeclaration | 平台通用编辑器动作 | 未实现 |
| GotoDeclarationOnly | 平台通用编辑器动作 | 未实现 |
| GotoFile | 平台通用编辑器动作 | 未实现 |
| GotoImplementation | 平台通用编辑器动作 | 未实现 |
| GoToLastTab | 平台通用编辑器动作 | 未实现 |
| GotoLine | 平台通用编辑器动作 | 已实现 |
| GoToLinkTarget | 平台通用编辑器动作 | 未实现 |
| GotoNextBookmark | 平台通用编辑器动作 | 已实现 |
| GotoNextBookmarkInEditor | 平台通用编辑器动作 | 未实现 |
| GotoNextElementUnderCaretUsage | 平台通用编辑器动作 | 未实现 |
| GotoNextError | 搜索与导航 | 未实现 |
| GotoPrevElementUnderCaretUsage | 平台通用编辑器动作 | 未实现 |
| GotoPreviousBookmark | 平台通用编辑器动作 | 已实现 |
| GotoPreviousBookmarkInEditor | 平台通用编辑器动作 | 未实现 |
| GotoPreviousError | 搜索与导航 | 未实现 |
| GotoRelated | 平台通用编辑器动作 | 未实现 |
| GotoRow | 平台通用编辑器动作 | 未实现 |
| GotoSuperMethod | 搜索与导航 | 未实现 |
| GotoSymbol | 平台通用编辑器动作 | 未实现 |
| GoToTab1 | 平台通用编辑器动作 | 未实现 |
| GoToTab2 | 平台通用编辑器动作 | 未实现 |
| GoToTab3 | 平台通用编辑器动作 | 未实现 |
| GoToTab4 | 平台通用编辑器动作 | 未实现 |
| GoToTab5 | 平台通用编辑器动作 | 未实现 |
| GoToTab6 | 平台通用编辑器动作 | 未实现 |
| GoToTab7 | 平台通用编辑器动作 | 未实现 |
| GoToTab8 | 平台通用编辑器动作 | 未实现 |
| GoToTab9 | 平台通用编辑器动作 | 未实现 |
| GotoTest | 平台通用编辑器动作 | 未实现 |
| GotoTypeDeclaration | 平台通用编辑器动作 | 未实现 |
| gpg.agent.configuration | 版本控制与本地历史 | 未实现 |
| Graph.ActualSize | 图表与图示 | 未实现 |
| Graph.AlignNodes.Bottom | 图表与图示 | 未实现 |
| Graph.AlignNodes.Center | 图表与图示 | 未实现 |
| Graph.AlignNodes.Left | 图表与图示 | 未实现 |
| Graph.AlignNodes.Middle | 图表与图示 | 未实现 |
| Graph.AlignNodes.Right | 图表与图示 | 未实现 |
| Graph.AlignNodes.Top | 图表与图示 | 未实现 |
| Graph.ApplyCurrentLayout | 图表与图示 | 未实现 |
| Graph.CopyDiagramSelectionToClipboard | 图表与图示 | 未实现 |
| Graph.CopyEntireDiagramToClipboard | 图表与图示 | 未实现 |
| Graph.Current.Node.Dependencies.Filter | 图表与图示 | 未实现 |
| Graph.Delete | 图表与图示 | 未实现 |
| Graph.DistributeNodes.Horizontally | 图表与图示 | 未实现 |
| Graph.DistributeNodes.Vertically | 图表与图示 | 未实现 |
| Graph.EdgeRealizer.ArcEdgeRealizer | 图表与图示 | 未实现 |
| Graph.EdgeRealizer.BezierEdgeRealizer | 图表与图示 | 未实现 |
| Graph.EdgeRealizer.QuadCurveEdgeRealizer | 图表与图示 | 未实现 |
| Graph.EdgeRealizer.SmoothedPolylineEdgeRealizer | 图表与图示 | 未实现 |
| Graph.EdgeRealizer.SplineEdgeRealizer | 图表与图示 | 未实现 |
| Graph.EdgeRealizer.StraightPolylineEdgeRealizer | 图表与图示 | 未实现 |
| Graph.ExportToFile | 图表与图示 | 未实现 |
| Graph.FitContent | 图表与图示 | 未实现 |
| Graph.Layout.ARTreeLayouter | 图表与图示 | 未实现 |
| Graph.Layout.BalloonEdgeBundledLayouter | 图表与图示 | 未实现 |
| Graph.Layout.BalloonLayouter | 图表与图示 | 未实现 |
| Graph.Layout.ChannelLayouter | 图表与图示 | 未实现 |
| Graph.Layout.CircularEdgeBundledLayouter | 图表与图示 | 未实现 |
| Graph.Layout.CircularLayouter | 图表与图示 | 未实现 |
| Graph.Layout.CompactOrthogonalLayouter | 图表与图示 | 未实现 |
| Graph.Layout.FamilyLayouter | 图表与图示 | 未实现 |
| Graph.Layout.Fit.Content | 图表与图示 | 未实现 |
| Graph.Layout.GenericLayouter | 图表与图示 | 未实现 |
| Graph.Layout.HierarchicGroupLayouter | 图表与图示 | 未实现 |
| Graph.Layout.HierarchicLayouter | 图表与图示 | 未实现 |
| Graph.Layout.HVTreeLayouter | 图表与图示 | 未实现 |
| Graph.Layout.OrganicEdgeBundledLayouter | 图表与图示 | 未实现 |
| Graph.Layout.OrganicLayouter | 图表与图示 | 未实现 |
| Graph.Layout.OrthogonalGroupLayouter | 图表与图示 | 未实现 |
| Graph.Layout.RadialEdgeBundledLayouter | 图表与图示 | 未实现 |
| Graph.Layout.RadialLayouter | 图表与图示 | 未实现 |
| Graph.Layout.RandomLayouter | 图表与图示 | 未实现 |
| Graph.Layout.SeriesParallelLayouter | 图表与图示 | 未实现 |
| Graph.Layout.SingleCycleLayouter | 图表与图示 | 未实现 |
| Graph.LayoutOrientation.BottomToTop | 图表与图示 | 未实现 |
| Graph.LayoutOrientation.LeftToRight | 图表与图示 | 未实现 |
| Graph.LayoutOrientation.RightToLeft | 图表与图示 | 未实现 |
| Graph.LayoutOrientation.TopToBottom | 图表与图示 | 未实现 |
| Graph.MergeEdges.BySources | 图表与图示 | 未实现 |
| Graph.MergeEdges.ByTargets | 图表与图示 | 未实现 |
| Graph.NeighborhoodViewPopup.CompactMode | 图表与图示 | 未实现 |
| Graph.NeighborhoodViewPopup.SameAsModelLayouter | 图表与图示 | 未实现 |
| Graph.RouteEdges | 图表与图示 | 未实现 |
| Graph.Show.Bridges | 图表与图示 | 未实现 |
| Graph.Show.Edge.Labels | 图表与图示 | 未实现 |
| Graph.ShowHideGrid | 图表与图示 | 未实现 |
| Graph.ShowStructureViewForSelectedNode | 图表与图示 | 未实现 |
| Graph.SnapToGrid | 图表与图示 | 未实现 |
| Graph.ZoomIn | 图表与图示 | 未实现 |
| Graph.ZoomOut | 图表与图示 | 未实现 |
| GridGeoViewer | 外部系统与构建 | 未实现 |
| GridGeoViewerClose | 外部系统与构建 | 未实现 |
| GuestForceOldReconnect | 平台通用编辑器动作 | 未实现 |
| GuestForceReconnect | 平台通用编辑器动作 | 未实现 |
| GuestForceReconnectWithDelay | 平台通用编辑器动作 | 未实现 |
| Help.JetBrainsTV | 平台通用编辑器动作 | 未实现 |
| Help.KeymapReference | 平台通用编辑器动作 | 未实现 |
| HelpTopics | 平台通用编辑器动作 | 未实现 |
| hg4idea.QFold | 版本控制与本地历史 | 未实现 |
| HideActiveWindow | 平台通用编辑器动作 | 未实现 |
| HideAllWindows | 平台通用编辑器动作 | 未实现 |
| HideBottomWindows | 平台通用编辑器动作 | 未实现 |
| HideCoverage | 调试与运行 | 未实现 |
| HideSideWindows | 平台通用编辑器动作 | 未实现 |
| HidpiInfo | 平台通用编辑器动作 | 未实现 |
| HighlightBeControlElements | 平台通用编辑器动作 | 未实现 |
| HighlightLuxElements | 平台通用编辑器动作 | 未实现 |
| HighlightUsagesInFile | 搜索与导航 | 未实现 |
| HippieBackwardCompletion | 平台通用编辑器动作 | 未实现 |
| HippieCompletion | 平台通用编辑器动作 | 未实现 |
| IconsLoadTime | 平台通用编辑器动作 | 未实现 |
| IdeScriptingConsole | 平台通用编辑器动作 | 未实现 |
| IDEtalk.SearchUserHistory | 外部系统与构建 | 未实现 |
| IdeUpdateToolbarWidget | 平台通用编辑器动作 | 未实现 |
| IdeUpdateToolbarWidget.ConfigureUpdates | 平台通用编辑器动作 | 未实现 |
| IdeUpdateToolbarWidget.DownloadUpdate | 平台通用编辑器动作 | 未实现 |
| IdeUpdateToolbarWidget.RemindMeLater | 平台通用编辑器动作 | 未实现 |
| IdeUpdateToolbarWidget.SkipThisUpdate | 平台通用编辑器动作 | 未实现 |
| IdeUpdateToolbarWidget.WhatsNew | 平台通用编辑器动作 | 未实现 |
| IjentSshVerificationAction | 平台通用编辑器动作 | 未实现 |
| IjLightMenuLabel | 平台通用编辑器动作 | 未实现 |
| ImageDuplicates | 文档与富文本 | 未实现 |
| Images.BinarizeImageAction | 文档与富文本 | 未实现 |
| Images.ChangeBackground | 文档与富文本 | 未实现 |
| Images.ConfigureActions | 文档与富文本 | 未实现 |
| Images.ConvertSvgToPng | 文档与富文本 | 未实现 |
| Images.CopyImageAction | 文档与富文本 | 未实现 |
| Images.EditExternalEditorPath | 文档与富文本 | 未实现 |
| Images.EditExternally | 文档与富文本 | 未实现 |
| Images.Editor.ActualSize | 文档与富文本 | 未实现 |
| Images.Editor.FitZoomToWindow | 文档与富文本 | 未实现 |
| Images.Editor.ToggleGrid | 文档与富文本 | 未实现 |
| Images.Editor.ZoomIn | 文档与富文本 | 未实现 |
| Images.Editor.ZoomOut | 文档与富文本 | 未实现 |
| Images.GrayscaleImageAction | 文档与富文本 | 未实现 |
| Images.InvertChannelsAction | 文档与富文本 | 未实现 |
| Images.NormalizeImageAction | 文档与富文本 | 未实现 |
| Images.RestoreOriginalImageAction | 文档与富文本 | 未实现 |
| Images.ReverseChannelsOrderAction | 文档与富文本 | 未实现 |
| Images.RotateImageAction | 文档与富文本 | 未实现 |
| Images.SaveImageAction | 文档与富文本 | 未实现 |
| Images.SetBackgroundImage | 文档与富文本 | 未实现 |
| Images.ShowBorder | 文档与富文本 | 未实现 |
| Images.Thumbnails.ToggleFileName | 文档与富文本 | 未实现 |
| Images.Thumbnails.ToggleFileSize | 文档与富文本 | 未实现 |
| Images.ToggleTransparencyChessboard | 文档与富文本 | 未实现 |
| ImplementMethods | 平台通用编辑器动作 | 未实现 |
| ImportCoverage | 调试与运行 | 未实现 |
| ImportSettingDialogAction | 平台通用编辑器动作 | 未实现 |
| ImportSettings | 平台通用编辑器动作 | 未实现 |
| ImportTestsFromFile | 平台通用编辑器动作 | 未实现 |
| InactiveStopActionPlaceholder | 平台通用编辑器动作 | 未实现 |
| IncludeToProjectAction | 平台通用编辑器动作 | 未实现 |
| IncomingChanges.Refresh | 版本控制与本地历史 | 未实现 |
| IncreaseColumnWidth | 平台通用编辑器动作 | 未实现 |
| IncrementalSearch | 平台通用编辑器动作 | 未实现 |
| IncrementWindowHeight | 平台通用编辑器动作 | 未实现 |
| IncrementWindowWidth | 平台通用编辑器动作 | 未实现 |
| InitializeMissingPluginUpdateSourcesAction | 平台通用编辑器动作 | 未实现 |
| InlayClickAction | 平台通用编辑器动作 | 未实现 |
| Inline | 平台通用编辑器动作 | 未实现 |
| InsertInlineCompletionAction | 平台通用编辑器动作 | 未实现 |
| InsertInlineCompletionLineAction | 平台通用编辑器动作 | 未实现 |
| InsertInlineCompletionWordAction | 平台通用编辑器动作 | 未实现 |
| InsertLiveTemplate | 平台通用编辑器动作 | 已实现 |
| InsertNextEditAction | 平台通用编辑器动作 | 未实现 |
| InspectCode | 平台通用编辑器动作 | 未实现 |
| InstallOrUpdateToolboxActionWrapper | 平台通用编辑器动作 | 未实现 |
| InstallToolboxAction | 平台通用编辑器动作 | 未实现 |
| InstallToolboxDaemonAction | 平台通用编辑器动作 | 未实现 |
| IntegrateFiles | 平台通用编辑器动作 | 未实现 |
| IntroduceConstant | 平台通用编辑器动作 | 未实现 |
| IntroduceField | 平台通用编辑器动作 | 未实现 |
| IntroduceParameter | 搜索与导航 | 未实现 |
| IntroduceParameterObject | 搜索与导航 | 未实现 |
| IntroduceVariable | 平台通用编辑器动作 | 未实现 |
| InvalidateCaches | 平台通用编辑器动作 | 未实现 |
| InvertBoolean | 平台通用编辑器动作 | 未实现 |
| IoFlooding | 平台通用编辑器动作 | 未实现 |
| JBCefOsrMeasureFps | 平台通用编辑器动作 | 未实现 |
| JBCefTestApp | 平台通用编辑器动作 | 未实现 |
| Jcef.Frontend.OpenDevTools | 文档与富文本 | 未实现 |
| Jdbc.OpenConsole.Any | 控制台与 SQL 执行 | 未实现 |
| Jdbc.OpenConsole.New | 控制台与 SQL 执行 | 未实现 |
| Jdbc.OpenConsole.New.Generate | 控制台与 SQL 执行 | 未实现 |
| Jdbc.OpenConsole.New.InPath | 控制台与 SQL 执行 | 未实现 |
| Jdbc.OpenEditor.Console | 数据库结构浏览 | 未实现 |
| Jdbc.OpenEditor.Data | 数据库结构浏览 | 未实现 |
| Jdbc.OpenEditor.DDL | 数据库结构浏览 | 未实现 |
| Jdbc.OpenEditor.Files | 数据库结构浏览 | 未实现 |
| Jdbc.OpenEditor.Grid.DDL | 数据库结构浏览 | 未实现 |
| JsonCopyPointer | 平台通用编辑器动作 | 未实现 |
| JsonJacksonReformatAction | 平台通用编辑器动作 | 未实现 |
| JumpToColorsAndFonts | 平台通用编辑器动作 | 未实现 |
| JumpToLastChange | 平台通用编辑器动作 | 未实现 |
| JumpToLastWindow | 平台通用编辑器动作 | 未实现 |
| JumpToNextChange | 平台通用编辑器动作 | 未实现 |
| KeepTabOpen | 平台通用编辑器动作 | 未实现 |
| KeymapToCsv | 平台通用编辑器动作 | 未实现 |
| Kotlin.AgentConvertJavaToKotlin | 外部系统与构建 | 未实现 |
| LaggingMode | 平台通用编辑器动作 | 未实现 |
| Light.Extend | 平台通用编辑器动作 | 未实现 |
| LightEditOpenFileInProject | 平台通用编辑器动作 | 未实现 |
| List-scrollDown | 平台通用编辑器动作 | 未实现 |
| List-scrollDownExtendSelection | 平台通用编辑器动作 | 未实现 |
| List-scrollUp | 平台通用编辑器动作 | 未实现 |
| List-scrollUpExtendSelection | 平台通用编辑器动作 | 未实现 |
| List-selectFirstRow | 平台通用编辑器动作 | 未实现 |
| List-selectFirstRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| List-selectLastRow | 平台通用编辑器动作 | 未实现 |
| List-selectLastRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| List-selectNextColumn | 平台通用编辑器动作 | 未实现 |
| List-selectNextColumnExtendSelection | 平台通用编辑器动作 | 未实现 |
| List-selectNextRow | 平台通用编辑器动作 | 未实现 |
| List-selectNextRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| List-selectPreviousColumn | 平台通用编辑器动作 | 未实现 |
| List-selectPreviousColumnExtendSelection | 平台通用编辑器动作 | 未实现 |
| List-selectPreviousRow | 平台通用编辑器动作 | 未实现 |
| List-selectPreviousRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| ListPersistentStateComponents | 平台通用编辑器动作 | 未实现 |
| llm.sandbox.spec.ToogleSpecProjectFileAction | AI 助手与会话 | 未实现 |
| LlmInstallerEditorContextMenuAction | AI 助手与会话 | 未实现 |
| LlmInstallerExplainCommitAction | AI 助手与会话 | 未实现 |
| LlmInstallerGenerateCommitMessageAction | AI 助手与会话 | 未实现 |
| LLmInstallerImproveCommitMessage | AI 助手与会话 | 未实现 |
| LoadAllContent | 平台通用编辑器动作 | 未实现 |
| LoadAllVFSContent | 平台通用编辑器动作 | 未实现 |
| LoadDefaultYamlProfile | 平台通用编辑器动作 | 未实现 |
| LocalHistory.PutLabel | 版本控制与本地历史 | 未实现 |
| LocalHistory.ShowHistory | 版本控制与本地历史 | 部分 |
| LocalHistory.ShowProjectHistory | 版本控制与本地历史 | 未实现 |
| LocalHistory.ShowSelectionHistory | 版本控制与本地历史 | 未实现 |
| LogDebugConfigure | 平台通用编辑器动作 | 未实现 |
| LogTraceScenarios | 平台通用编辑器动作 | 未实现 |
| LongBackgroundWriteAction | 平台通用编辑器动作 | 未实现 |
| main.toolbar.Filename | 外部系统与构建 | 未实现 |
| main.toolbar.git.Branches | 外部系统与构建 | 未实现 |
| main.toolbar.git.MergeRebase | 外部系统与构建 | 未实现 |
| main.toolbar.Project | 外部系统与构建 | 未实现 |
| MainMenuButton.ShowMenu | 平台通用编辑器动作 | 未实现 |
| ManageRecentProjects | 平台通用编辑器动作 | 未实现 |
| ManageTargets | 平台通用编辑器动作 | 未实现 |
| MarkActionType | 平台通用编辑器动作 | 未实现 |
| Markdown.ConfigurePandoc | 文档与富文本 | 未实现 |
| Markdown.Export | 文档与富文本 | 未实现 |
| Markdown.Extensions.CleanupExternalFiles | 文档与富文本 | 未实现 |
| Markdown.GenerateTableOfContents | 文档与富文本 | 未实现 |
| Markdown.ImportFromDocx | 文档与富文本 | 未实现 |
| Markdown.Insert | 文档与富文本 | 未实现 |
| Markdown.InsertEmptyTable | 文档与富文本 | 未实现 |
| Markdown.Layout.EditorOnly | 文档与富文本 | 未实现 |
| Markdown.Layout.LivePreview | 文档与富文本 | 未实现 |
| Markdown.NewFile | 文档与富文本 | 未实现 |
| Markdown.OpenDevtools | 文档与富文本 | 未实现 |
| Markdown.Preview.AdjustFontSize | 文档与富文本 | 未实现 |
| Markdown.Preview.DecreaseFontSize | 文档与富文本 | 未实现 |
| Markdown.Preview.Find | 文档与富文本 | 未实现 |
| Markdown.Preview.IncreaseFontSize | 文档与富文本 | 未实现 |
| Markdown.Preview.ResetFontSize | 文档与富文本 | 未实现 |
| Markdown.Styling.CreateLink | 文档与富文本 | 未实现 |
| Markdown.Styling.CreateOrChangeList | 文档与富文本 | 未实现 |
| Markdown.Styling.SetHeaderLevel | 文档与富文本 | 未实现 |
| Markdown.Table.InsertRow.InsertAbove | 文档与富文本 | 未实现 |
| Markdown.Table.InsertRow.InsertBelow | 文档与富文本 | 未实现 |
| Markdown.Table.InsertTableColumn.InsertAfter | 文档与富文本 | 未实现 |
| Markdown.Table.InsertTableColumn.InsertBefore | 文档与富文本 | 未实现 |
| Markdown.Table.RemoveCurrentColumn | 文档与富文本 | 未实现 |
| Markdown.Table.RemoveCurrentRow | 文档与富文本 | 未实现 |
| Markdown.Table.SelectCurrentColumn.SelectContentCells | 文档与富文本 | 未实现 |
| Markdown.Table.SelectRow | 文档与富文本 | 未实现 |
| Markdown.Table.SetColumnAlignment.Center | 文档与富文本 | 未实现 |
| Markdown.Table.SetColumnAlignment.Left | 文档与富文本 | 未实现 |
| Markdown.Table.SetColumnAlignment.Right | 文档与富文本 | 未实现 |
| Markdown.Table.SwapColumns.SwapWithLeftColumn | 文档与富文本 | 未实现 |
| Markdown.Table.SwapColumns.SwapWithRightColumn | 文档与富文本 | 未实现 |
| Markdown.Table.SwapRows.SwapWithAbove | 文档与富文本 | 未实现 |
| Markdown.Table.SwapRows.SwapWithBelow | 文档与富文本 | 未实现 |
| MarkFileDirty | 平台通用编辑器动作 | 未实现 |
| MarkNotificationsAsRead | 平台通用编辑器动作 | 未实现 |
| MarkVfsCorrupted | 平台通用编辑器动作 | 未实现 |
| Maven.Uml.Exclude | 外部系统与构建 | 未实现 |
| MaximizeActiveDialog | 平台通用编辑器动作 | 未实现 |
| MaximizeEditorInSplit | 平台通用编辑器动作 | 未实现 |
| MaximizeToolWindow | 平台通用编辑器动作 | 未实现 |
| MemberPushDown | 搜索与导航 | 未实现 |
| MembersPullUp | 搜索与导航 | 未实现 |
| MemoryView.ShowOnlyWithDiff | 调试与运行 | 未实现 |
| MemoryView.SwitchUpdateMode | 调试与运行 | 未实现 |
| Merge.AgentResolveConflicts | 平台通用编辑器动作 | 未实现 |
| MergeAllWindowsAction | 平台通用编辑器动作 | 未实现 |
| MergeMenuWithWindowTitleAction | 平台通用编辑器动作 | 未实现 |
| Mermaid.ExportDiagram | 图表与图示 | 未实现 |
| MethodDown | 平台通用编辑器动作 | 未实现 |
| MethodHierarchy | 搜索与导航 | 未实现 |
| MethodHierarchy.BaseOnThisMethod | 搜索与导航 | 未实现 |
| MethodOverloadSwitchDown | 平台通用编辑器动作 | 未实现 |
| MethodOverloadSwitchUp | 平台通用编辑器动作 | 未实现 |
| MethodUp | 平台通用编辑器动作 | 未实现 |
| MinimizeCurrentWindow | 平台通用编辑器动作 | 未实现 |
| ml.diagnostics.DumpDiagnosticsAction | 外部系统与构建 | 未实现 |
| ml.inline.completion.ClearCompletionCache | 外部系统与构建 | 未实现 |
| ml.llm.BuildRepoMapOnAllReferences | 外部系统与构建 | 未实现 |
| ml.llm.BuildRepoMapOnImports | 外部系统与构建 | 未实现 |
| ml.llm.ClearCompletionAvailability | 外部系统与构建 | 未实现 |
| ml.llm.DumpRepoMapOnAllReferences | 外部系统与构建 | 未实现 |
| ml.llm.DumpRepoMapOnImports | 外部系统与构建 | 未实现 |
| ml.llm.DumpRepoMapStartPathsOnAllReferences | 外部系统与构建 | 未实现 |
| ml.llm.DumpRepoMapStartPathsOnImports | 外部系统与构建 | 未实现 |
| ml.llm.ShowTerminalCompletionHttpDumps | 外部系统与构建 | 未实现 |
| ml.llm.ToggleTerminalCompletionHttpDump | 外部系统与构建 | 未实现 |
| MLCompletionDiagnostics | 平台通用编辑器动作 | 未实现 |
| MoreRunToolbarActions | 调试与运行 | 未实现 |
| Move | 平台通用编辑器动作 | 未实现 |
| MoveEditorToOppositeTabGroup | 平台通用编辑器动作 | 未实现 |
| MoveElementLeft | 平台通用编辑器动作 | 未实现 |
| MoveElementRight | 平台通用编辑器动作 | 未实现 |
| MoveFileToAnotherModule | 平台通用编辑器动作 | 未实现 |
| MoveLineDown | 平台通用编辑器动作 | 已实现 |
| MoveLineUp | 平台通用编辑器动作 | 已实现 |
| MoveStatementDown | 平台通用编辑器动作 | 未实现 |
| MoveStatementUp | 平台通用编辑器动作 | 未实现 |
| MoveTabDown | 平台通用编辑器动作 | 未实现 |
| MoveTabRight | 平台通用编辑器动作 | 未实现 |
| MoveToolWindowTabFromEditorToToolWindowAction | 平台通用编辑器动作 | 未实现 |
| MoveToolWindowTabToEditorAction | 平台通用编辑器动作 | 未实现 |
| MoveWindowBuiltinDisplayAction | 平台通用编辑器动作 | 未实现 |
| NavBar-return | 平台通用编辑器动作 | 未实现 |
| NavBar-selectDown | 平台通用编辑器动作 | 未实现 |
| NavBar-selectEnd | 平台通用编辑器动作 | 未实现 |
| NavBar-selectHome | 平台通用编辑器动作 | 未实现 |
| NavBar-selectLeft | 平台通用编辑器动作 | 未实现 |
| NavBar-selectRight | 平台通用编辑器动作 | 未实现 |
| NavBar-selectUp | 平台通用编辑器动作 | 未实现 |
| NavBarLocationBottom | 平台通用编辑器动作 | 未实现 |
| NavBarLocationHide | 平台通用编辑器动作 | 未实现 |
| NavBarLocationTop | 平台通用编辑器动作 | 未实现 |
| NavigateInBrowser | 搜索与导航 | 未实现 |
| NewDatabaseProject | 平台通用编辑器动作 | 未实现 |
| NewDir | 平台通用编辑器动作 | 未实现 |
| NewElement | 平台通用编辑器动作 | 未实现 |
| NewElementSamePlace | 平台通用编辑器动作 | 未实现 |
| NewFile | 平台通用编辑器动作 | 未实现 |
| NewHtmlFile | 平台通用编辑器动作 | 未实现 |
| NewJavaDiagram | 图表与图示 | 未实现 |
| NewJigsawModuleDiagram | 图表与图示 | 未实现 |
| NewModulesDiagram | 图表与图示 | 未实现 |
| NewRemoteDevelopmentConnection | 平台通用编辑器动作 | 未实现 |
| NewScratchBuffer | 平台通用编辑器动作 | 未实现 |
| NewScratchFile | 平台通用编辑器动作 | 未实现 |
| NewSqlFile | 平台通用编辑器动作 | 未实现 |
| NewUiRunWidget | 平台通用编辑器动作 | 未实现 |
| next.edit.trigger.action | 外部系统与构建 | 未实现 |
| NextDiff | 平台通用编辑器动作 | 未实现 |
| NextEdit.ResetStatistics | 外部系统与构建 | 未实现 |
| NextEdit.ShowFeedbackDialogsAction | 外部系统与构建 | 未实现 |
| NextEditorTab | 平台通用编辑器动作 | 未实现 |
| NextInlineCompletionSuggestionAction | 平台通用编辑器动作 | 未实现 |
| NextLessonAction | 平台通用编辑器动作 | 未实现 |
| NextOccurence | 平台通用编辑器动作 | 未实现 |
| NextParameter | 平台通用编辑器动作 | 未实现 |
| NextProjectWindow | 平台通用编辑器动作 | 未实现 |
| NextSplitter | 平台通用编辑器动作 | 未实现 |
| NextTab | 平台通用编辑器动作 | 未实现 |
| NextTemplateParameter | 平台通用编辑器动作 | 未实现 |
| NextTemplateVariable | 平台通用编辑器动作 | 未实现 |
| NextWindow | 平台通用编辑器动作 | 未实现 |
| NonModalWelcomeScreen.LeftTabActions.New.Action | 外部系统与构建 | 未实现 |
| NonModalWindow.PinUnpin | 外部系统与构建 | 未实现 |
| OnboardingTestDialogAction | 平台通用编辑器动作 | 未实现 |
| OnlineDocAction | 平台通用编辑器动作 | 未实现 |
| openAssertEqualsDiff | 平台通用编辑器动作 | 未实现 |
| OpenBlankEditorInBlankDiffWindow | 平台通用编辑器动作 | 未实现 |
| OpenBookmarkGroup | 平台通用编辑器动作 | 未实现 |
| OpenEditorInOppositeTabGroup | 平台通用编辑器动作 | 未实现 |
| OpenEelSshProjectAction | 平台通用编辑器动作 | 未实现 |
| OpenElementInNewWindow | 平台通用编辑器动作 | 未实现 |
| OpenEventsSchemeFileAction | 平台通用编辑器动作 | 未实现 |
| OpenEventsTestSchemeFileAction | 平台通用编辑器动作 | 未实现 |
| OpenFile | 平台通用编辑器动作 | 未实现 |
| OpenFileEditorInBlankDiffWindow | 平台通用编辑器动作 | 未实现 |
| OpenFullIdeFromEmbeddedFrontend | 平台通用编辑器动作 | 未实现 |
| OpenHtmlInEmbeddedBrowser | 平台通用编辑器动作 | 未实现 |
| OpenInAssociatedApplication | 平台通用编辑器动作 | 未实现 |
| OpenInBrowser | 平台通用编辑器动作 | 未实现 |
| OpenInRightSplit | 平台通用编辑器动作 | 未实现 |
| OpenLog | 平台通用编辑器动作 | 未实现 |
| OpenMouseWheelSmoothScrollSettings | 平台通用编辑器动作 | 未实现 |
| OpenProjectDiagramFromFile | 平台通用编辑器动作 | 未实现 |
| OpenStatisticsEventLogAction | 平台通用编辑器动作 | 未实现 |
| OptimizeImports | 平台通用编辑器动作 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.scrolling.AutoScrollAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.HeaderDownAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.HeaderUpAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.InsertImageAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.MarkdownIntroduceLinkReferenceAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleBoldAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleCodeSpanAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleItalicAction | 外部系统与构建 | 未实现 |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleStrikethroughAction | 外部系统与构建 | 未实现 |
| OverrideFileTypeAction | 搜索与导航 | 未实现 |
| OverrideMethods | 搜索与导航 | 未实现 |
| PaintEditorLineStripeComponent | 平台通用编辑器动作 | 未实现 |
| ParameterInfo | 平台通用编辑器动作 | 未实现 |
| PasteMultiple | 平台通用编辑器动作 | 未实现 |
| Pause | 平台通用编辑器动作 | 未实现 |
| PauseOutput | 平台通用编辑器动作 | 未实现 |
| PauseScanningAndIndexing | 平台通用编辑器动作 | 未实现 |
| Performance.ActivityMonitor | 外部系统与构建 | 未实现 |
| Performance.DumpThreads | 外部系统与构建 | 未实现 |
| performancePlugin.OpenIndexingDiagnosticsAction | 外部系统与构建 | 未实现 |
| performancePlugin.ProfileIndexingAction | 外部系统与构建 | 未实现 |
| performancePlugin.ShowMemoryDialogAction | 外部系统与构建 | 未实现 |
| performancePlugin.StartAsyncProfilerAction | 外部系统与构建 | 未实现 |
| PerformGC | 平台通用编辑器动作 | 未实现 |
| PinActiveEditorTab | 平台通用编辑器动作 | 未实现 |
| PinActiveTab | 平台通用编辑器动作 | 未实现 |
| PinActiveTabToggle | 平台通用编辑器动作 | 未实现 |
| PinBuildView | 平台通用编辑器动作 | 未实现 |
| PinToolwindowTab | 平台通用编辑器动作 | 未实现 |
| PlaybackLastMacro | 平台通用编辑器动作 | 未实现 |
| PlaySavedMacrosAction | 平台通用编辑器动作 | 未实现 |
| plugin.InstallFromDiskAction | 外部系统与构建 | 未实现 |
| PluginManagerFiltersConfigureResetTrustDebugAction | 外部系统与构建 | 未实现 |
| PluginManagerFiltersConfigureTrustOnlyJetBrainsDebugAction | 外部系统与构建 | 未实现 |
| plugins.autoupdate.repository.view | 外部系统与构建 | 未实现 |
| PluginUpdateSourcesReinitializeAction | 外部系统与构建 | 未实现 |
| PluginUpdateSourcesResetAction | 外部系统与构建 | 未实现 |
| PooledFreeze | 平台通用编辑器动作 | 未实现 |
| PopupHector | 平台通用编辑器动作 | 未实现 |
| PopupMenu-cancel | 平台通用编辑器动作 | 未实现 |
| PopupMenu-return | 平台通用编辑器动作 | 未实现 |
| PopupMenu-selectChild | 平台通用编辑器动作 | 未实现 |
| PopupMenu-selectNext | 平台通用编辑器动作 | 未实现 |
| PopupMenu-selectParent | 平台通用编辑器动作 | 未实现 |
| PopupMenu-selectPrevious | 平台通用编辑器动作 | 未实现 |
| PositionTrackerTest | 平台通用编辑器动作 | 未实现 |
| PrevInlineCompletionSuggestionAction | 平台通用编辑器动作 | 未实现 |
| PreviousDiff | 平台通用编辑器动作 | 未实现 |
| PreviousEditorTab | 平台通用编辑器动作 | 未实现 |
| PreviousLessonAction | 平台通用编辑器动作 | 未实现 |
| PreviousOccurence | 平台通用编辑器动作 | 未实现 |
| PreviousProjectWindow | 平台通用编辑器动作 | 未实现 |
| PreviousTab | 平台通用编辑器动作 | 未实现 |
| PreviousTemplateVariable | 平台通用编辑器动作 | 未实现 |
| PreviousWindow | 平台通用编辑器动作 | 未实现 |
| PrevParameter | 平台通用编辑器动作 | 未实现 |
| PrevSplitter | 平台通用编辑器动作 | 未实现 |
| PrevTemplateParameter | 平台通用编辑器动作 | 未实现 |
| Print | 平台通用编辑器动作 | 未实现 |
| PrintErrorAutoReporterState | 平台通用编辑器动作 | 未实现 |
| PrintModulesAndEntitySources | 平台通用编辑器动作 | 未实现 |
| ProblemsView.AutoscrollToSource | 调试与运行 | 未实现 |
| ProblemsView.CopyProblemDescription | 调试与运行 | 未实现 |
| ProblemsView.Frontend.AutoscrollToSource | 调试与运行 | 未实现 |
| ProblemsView.Frontend.CopyProblemDescription | 调试与运行 | 未实现 |
| ProblemsView.Frontend.EditSource | 调试与运行 | 未实现 |
| ProblemsView.Frontend.GroupByToolId | 调试与运行 | 未实现 |
| ProblemsView.Frontend.OpenInPreviewTab | 调试与运行 | 未实现 |
| ProblemsView.Frontend.QuickFixes | 调试与运行 | 未实现 |
| ProblemsView.Frontend.ShowPreview | 调试与运行 | 未实现 |
| ProblemsView.Frontend.SortByName | 调试与运行 | 未实现 |
| ProblemsView.Frontend.SortBySeverity | 调试与运行 | 未实现 |
| ProblemsView.Frontend.SortFoldersFirst | 调试与运行 | 未实现 |
| ProblemsView.Frontend.SwitchImplementation | 调试与运行 | 未实现 |
| ProblemsView.GroupByToolId | 调试与运行 | 未实现 |
| ProblemsView.OpenInPreviewTab | 调试与运行 | 未实现 |
| ProblemsView.QuickFixes | 调试与运行 | 未实现 |
| ProblemsView.ShowPreview | 调试与运行 | 未实现 |
| ProblemsView.SortByName | 调试与运行 | 未实现 |
| ProblemsView.SortBySeverity | 调试与运行 | 未实现 |
| ProblemsView.SortFoldersFirst | 调试与运行 | 未实现 |
| Profiler.CollapseAllGroups | 调试与运行 | 未实现 |
| Profiler.ExcludeCallAction | 调试与运行 | 未实现 |
| Profiler.ExcludeSubTreeAction | 调试与运行 | 未实现 |
| Profiler.ExpandAllGroups | 调试与运行 | 未实现 |
| Profiler.FocusOnCallAction | 调试与运行 | 未实现 |
| Profiler.FocusOnSubtreeAction | 调试与运行 | 未实现 |
| Profiler.OpenBackTracesAction | 调试与运行 | 未实现 |
| Profiler.OpenMergedCalleesAction | 调试与运行 | 未实现 |
| Profiler.RevealSnapshotAction | 调试与运行 | 未实现 |
| ProjectView.AbbreviatePackageNames | 搜索与导航 | 未实现 |
| ProjectView.AutoscrollFromSource | 搜索与导航 | 未实现 |
| ProjectView.AutoscrollToSource | 搜索与导航 | 未实现 |
| ProjectView.CompactDirectories | 搜索与导航 | 未实现 |
| ProjectView.CustomizeTrees | 搜索与导航 | 未实现 |
| ProjectView.FileNesting | 搜索与导航 | 未实现 |
| ProjectView.FlattenModules | 搜索与导航 | 未实现 |
| ProjectView.FlattenPackages | 搜索与导航 | 未实现 |
| ProjectView.FoldersAlwaysOnTop | 搜索与导航 | 未实现 |
| ProjectView.HideEmptyMiddlePackages | 搜索与导航 | 未实现 |
| ProjectView.ManualOrder | 搜索与导航 | 未实现 |
| ProjectView.OpenDirectoriesWithSingleClick | 搜索与导航 | 未实现 |
| ProjectView.OpenInPreviewTab | 搜索与导航 | 未实现 |
| ProjectView.ShowExcludedFiles | 搜索与导航 | 未实现 |
| ProjectView.ShowLibraryContents | 搜索与导航 | 未实现 |
| ProjectView.ShowMembers | 搜索与导航 | 未实现 |
| ProjectView.ShowModules | 搜索与导航 | 未实现 |
| ProjectView.ShowScratchesAndConsoles | 搜索与导航 | 未实现 |
| ProjectView.ShowVisibilityIcons | 搜索与导航 | 未实现 |
| ProjectView.SortByName | 搜索与导航 | 未实现 |
| ProjectView.SortByTimeAscending | 搜索与导航 | 未实现 |
| ProjectView.SortByTimeDescending | 搜索与导航 | 未实现 |
| ProjectView.SortByType | 搜索与导航 | 未实现 |
| ProjectViewEditSource | 搜索与导航 | 未实现 |
| ProjectViewExpandAll | 搜索与导航 | 未实现 |
| PruneEmptyDirectories | 平台通用编辑器动作 | 未实现 |
| PsiViewer | 平台通用编辑器动作 | 未实现 |
| PsiViewerForContext | 平台通用编辑器动作 | 未实现 |
| QueryExecution.Settings | 平台通用编辑器动作 | 未实现 |
| QuickActionPopup | 平台通用编辑器动作 | 未实现 |
| QuickChangeScheme | 平台通用编辑器动作 | 未实现 |
| QuickDocCopy | 平台通用编辑器动作 | 未实现 |
| QuickEvaluateExpression | 平台通用编辑器动作 | 未实现 |
| QuickImplementations | 平台通用编辑器动作 | 未实现 |
| QuickJavaDoc | 平台通用编辑器动作 | 未实现 |
| QuickPreview | 平台通用编辑器动作 | 未实现 |
| QuickTypeDefinition | 平台通用编辑器动作 | 未实现 |
| RdLanguageSplitGenerateTableAction | 平台通用编辑器动作 | 未实现 |
| RdLanguageSplitHelperAction | 平台通用编辑器动作 | 未实现 |
| RdSettingsSyncHelper | 平台通用编辑器动作 | 未实现 |
| RearrangeCode | 平台通用编辑器动作 | 未实现 |
| RecentChangedFiles | 平台通用编辑器动作 | 未实现 |
| RecentChangedFilesFallback | 平台通用编辑器动作 | 未实现 |
| RecentChanges | 平台通用编辑器动作 | 未实现 |
| RecentFiles | 平台通用编辑器动作 | 未实现 |
| RecentFilesFallback | 平台通用编辑器动作 | 未实现 |
| RecentLocations | 平台通用编辑器动作 | 未实现 |
| RecordStateCollectors | 平台通用编辑器动作 | 未实现 |
| RedesignedRunConfigurationSelector | 平台通用编辑器动作 | 未实现 |
| Refactorings.QuickListPopupAction | 平台通用编辑器动作 | 未实现 |
| ReformatCode | 平台通用编辑器动作 | 已实现 |
| Refresh | 平台通用编辑器动作 | 未实现 |
| Register | 平台通用编辑器动作 | 未实现 |
| ReloadAllClientToolWindows | 平台通用编辑器动作 | 未实现 |
| ReloadProject | 平台通用编辑器动作 | 未实现 |
| RemDevFrontendDownloadInternalAction | 平台通用编辑器动作 | 未实现 |
| RemoteServers.ChooseServerDeployment | 外部系统与构建 | 未实现 |
| RemoteServers.ChooseServerDeploymentWithDebug | 外部系统与构建 | 未实现 |
| RemoteServers.ConnectServer | 外部系统与构建 | 未实现 |
| RemoteServers.DisconnectServer | 外部系统与构建 | 未实现 |
| RemoteServers.EditDeploymentConfig | 外部系统与构建 | 未实现 |
| RemoteServers.EditServerConfig | 外部系统与构建 | 未实现 |
| RemoveBom | 平台通用编辑器动作 | 未实现 |
| RemoveMainToolbarActionsAction | 平台通用编辑器动作 | 未实现 |
| RenameElement | 平台通用编辑器动作 | 未实现 |
| RenameFile | 平台通用编辑器动作 | 未实现 |
| RenameProject | 平台通用编辑器动作 | 未实现 |
| ReopenClosedTab | 平台通用编辑器动作 | 已实现 |
| Replace | 平台通用编辑器动作 | 未实现 |
| ReplaceInPath | 平台通用编辑器动作 | 未实现 |
| ReportProblem | 平台通用编辑器动作 | 未实现 |
| ReportSettingsToFUS | 平台通用编辑器动作 | 未实现 |
| RequestCachesDefragmentation | 平台通用编辑器动作 | 未实现 |
| Rerun | 调试与运行 | 未实现 |
| RerunFailedTests | 调试与运行 | 未实现 |
| RerunTests | 调试与运行 | 未实现 |
| ResetColumnsWidth | 平台通用编辑器动作 | 未实现 |
| ResetFreezeNotificationState | 平台通用编辑器动作 | 未实现 |
| ResetGotItTooltips | 平台通用编辑器动作 | 未实现 |
| ResetIdeScaleAction | 平台通用编辑器动作 | 未实现 |
| ResetLearningProgressAction | 平台通用编辑器动作 | 未实现 |
| ResetOnboardingFeedbackState | 平台通用编辑器动作 | 未实现 |
| ResetPluginPermissions | 平台通用编辑器动作 | 未实现 |
| ResetSettingsNewBadges | 平台通用编辑器动作 | 未实现 |
| ResetWindowsDefenderNotification | 平台通用编辑器动作 | 未实现 |
| ResizeToolWindowDown | 平台通用编辑器动作 | 未实现 |
| ResizeToolWindowLeft | 平台通用编辑器动作 | 未实现 |
| ResizeToolWindowRight | 平台通用编辑器动作 | 未实现 |
| ResizeToolWindowUp | 平台通用编辑器动作 | 未实现 |
| RestartIde | 平台通用编辑器动作 | 未实现 |
| RestartIdeBackend | 平台通用编辑器动作 | 未实现 |
| RestartIdeBackendAndFrontend | 平台通用编辑器动作 | 未实现 |
| RestartIdeFrontend | 平台通用编辑器动作 | 未实现 |
| RestartLessonAction | 平台通用编辑器动作 | 未实现 |
| RestoreDefaultExtensionScripts | 平台通用编辑器动作 | 未实现 |
| RestoreDefaultLayout | 平台通用编辑器动作 | 未实现 |
| RestoreDefaultSettings | 平台通用编辑器动作 | 未实现 |
| RestoreFactoryDefaultLayout | 平台通用编辑器动作 | 未实现 |
| RestoreFontPreviewTextAction | 平台通用编辑器动作 | 未实现 |
| Resume | 平台通用编辑器动作 | 未实现 |
| RetypeFile | 平台通用编辑器动作 | 未实现 |
| RevealIn | 平台通用编辑器动作 | 未实现 |
| ReverteOverrideFileTypeAction | 搜索与导航 | 未实现 |
| Rider.Diagram.Layout.BusinessLogicLayouter | 图表与图示 | 未实现 |
| Rider.Diagram.Layout.CircularLayouter | 图表与图示 | 未实现 |
| Rider.Diagram.Layout.HierarchicLayouter | 图表与图示 | 未实现 |
| Rider.Diagram.Layout.OrganicLayouter | 图表与图示 | 未实现 |
| RiderExportToImageAction | 外部系统与构建 | 未实现 |
| RiderPrintGraphAction | 外部系统与构建 | 未实现 |
| RiderPrintPreviewAction | 外部系统与构建 | 未实现 |
| RiderProjectDiagramApplyCurrentLayout | 外部系统与构建 | 未实现 |
| RiderProjectDiagramCalcCouplingAction | 外部系统与构建 | 未实现 |
| RiderProjectDiagramShowGroupsAction | 外部系统与构建 | 未实现 |
| RiderProjectDiagramShowNeighbours | 外部系统与构建 | 未实现 |
| RiderProjectDiagramTransitiveRefsAction | 外部系统与构建 | 未实现 |
| Run | 平台通用编辑器动作 | 未实现 |
| RunAnything | 平台通用编辑器动作 | 未实现 |
| RunClass | 平台通用编辑器动作 | 未实现 |
| RunConfiguration | 平台通用编辑器动作 | 未实现 |
| RunConfigurationTemplatesForNewProjects | 平台通用编辑器动作 | 未实现 |
| RunCoverage | 调试与运行 | 未实现 |
| RunDashboard.AddConfiguration | 调试与运行 | 未实现 |
| RunDashboard.ClearConsole | 调试与运行 | 未实现 |
| RunDashboard.ClearContent | 调试与运行 | 未实现 |
| RunDashboard.CopyConfiguration | 调试与运行 | 未实现 |
| RunDashboard.Debug | 调试与运行 | 未实现 |
| RunDashboard.DoubleClickRun | 调试与运行 | 未实现 |
| RunDashboard.EditConfiguration | 调试与运行 | 未实现 |
| RunDashboard.GroupByStatus | 调试与运行 | 未实现 |
| RunDashboard.GroupByType | 调试与运行 | 未实现 |
| RunDashboard.GroupConfigurations | 调试与运行 | 未实现 |
| RunDashboard.HideConfiguration | 调试与运行 | 未实现 |
| RunDashboard.OpenRunningConfigInNewTab | 调试与运行 | 未实现 |
| RunDashboard.RemoveType | 调试与运行 | 未实现 |
| RunDashboard.RestoreConfiguration | 调试与运行 | 未实现 |
| RunDashboard.RestoreHiddenConfigurations | 调试与运行 | 未实现 |
| RunDashboard.Run | 调试与运行 | 未实现 |
| RunDashboard.Stop | 调试与运行 | 未实现 |
| RunDashboard.UngroupConfigurations | 调试与运行 | 未实现 |
| RunInspection | 平台通用编辑器动作 | 未实现 |
| RunInspectionOn | 平台通用编辑器动作 | 未实现 |
| Runner.CloseAllUnpinnedViews | 调试与运行 | 未实现 |
| Runner.CloseAllViews | 调试与运行 | 未实现 |
| Runner.CloseOtherViews | 调试与运行 | 未实现 |
| Runner.CloseView | 调试与运行 | 未实现 |
| Runner.FocusOnStartup | 调试与运行 | 未实现 |
| Runner.RestoreLayout | 调试与运行 | 未实现 |
| Runner.ToggleTabLabels | 调试与运行 | 未实现 |
| RunToCursor | 平台通用编辑器动作 | 未实现 |
| RunToolbarEditConfigurationAction | 调试与运行 | 未实现 |
| RunToolbarMainMultipleStopAction | 调试与运行 | 未实现 |
| RunToolbarMainRunConfigurationsAction | 调试与运行 | 未实现 |
| RunToolbarMainSlotActive | 调试与运行 | 未实现 |
| RunToolbarMainSlotInfoAction | 调试与运行 | 未实现 |
| RunToolbarMoveToTopAction | 调试与运行 | 未实现 |
| RunToolbarPauseAction | 调试与运行 | 未实现 |
| RunToolbarProcessStartedAction | 调试与运行 | 未实现 |
| RunToolbarRemoveSlotAction | 调试与运行 | 未实现 |
| RunToolbarRerunAction | 调试与运行 | 未实现 |
| RunToolbarResumeAction | 调试与运行 | 未实现 |
| RunToolbarRollbackToPrevious | 调试与运行 | 未实现 |
| RunToolbarRunConfigurationsAction | 调试与运行 | 未实现 |
| RunToolbarShowHidePopupAction | 调试与运行 | 未实现 |
| RunToolbarShowToolWindowTab | 调试与运行 | 未实现 |
| RunToolbarStopAction | 调试与运行 | 未实现 |
| RunToolbarWidgetAction | 调试与运行 | 未实现 |
| SafeDelete | 平台通用编辑器动作 | 未实现 |
| SaveAll | 平台通用编辑器动作 | 已实现 |
| SaveAs | 平台通用编辑器动作 | 未实现 |
| SaveAsTemplate | 平台通用编辑器动作 | 未实现 |
| SaveDocument | 平台通用编辑器动作 | 未实现 |
| SaveFileAsTemplate | 平台通用编辑器动作 | 未实现 |
| SaveProjectDiagram | 图表与图示 | 未实现 |
| SaveTemporaryRunConfiguration | 平台通用编辑器动作 | 未实现 |
| ScanSourceComments | 平台通用编辑器动作 | 未实现 |
| ScopeView.EditScopes | 搜索与导航 | 未实现 |
| Scratch.ChangeLanguage | 平台通用编辑器动作 | 未实现 |
| Scratch.ExportToScratch | 平台通用编辑器动作 | 未实现 |
| Scratch.ShowFilesPopup | 平台通用编辑器动作 | 未实现 |
| ScrollPane-scrollDown | 平台通用编辑器动作 | 未实现 |
| ScrollPane-scrollEnd | 平台通用编辑器动作 | 未实现 |
| ScrollPane-scrollHome | 平台通用编辑器动作 | 未实现 |
| ScrollPane-scrollLeft | 平台通用编辑器动作 | 未实现 |
| ScrollPane-scrollRight | 平台通用编辑器动作 | 未实现 |
| ScrollPane-scrollUp | 平台通用编辑器动作 | 未实现 |
| ScrollPane-unitScrollDown | 平台通用编辑器动作 | 未实现 |
| ScrollPane-unitScrollLeft | 平台通用编辑器动作 | 未实现 |
| ScrollPane-unitScrollRight | 平台通用编辑器动作 | 未实现 |
| ScrollPane-unitScrollUp | 平台通用编辑器动作 | 未实现 |
| ScrollTreeToCenter | 平台通用编辑器动作 | 未实现 |
| SearchContext.Anywhere | 搜索与导航 | 未实现 |
| SearchContext.ExceptComments | 搜索与导航 | 未实现 |
| SearchContext.ExceptCommentsAndStringLiterals | 搜索与导航 | 未实现 |
| SearchContext.ExceptStringLiterals | 搜索与导航 | 未实现 |
| SearchContext.InComments | 搜索与导航 | 未实现 |
| SearchContext.InStringLiterals | 搜索与导航 | 未实现 |
| SearchEverywhere | 搜索与导航 | 已实现 |
| SearchEverywhere.CompleteCommand | 搜索与导航 | 未实现 |
| SearchEverywhere.NavigateToNextGroup | 搜索与导航 | 未实现 |
| SearchEverywhere.NavigateToPrevGroup | 搜索与导航 | 未实现 |
| SearchEverywhere.NextTab | 搜索与导航 | 未实现 |
| SearchEverywhere.PrevTab | 搜索与导航 | 未实现 |
| SearchEverywhere.SelectItem | 搜索与导航 | 已实现 |
| SearchEverywhereComponent | 搜索与导航 | 未实现 |
| SearchEverywhereNewToolbarAction | 搜索与导航 | 未实现 |
| SegmentedButton-left | 平台通用编辑器动作 | 未实现 |
| SegmentedButton-right | 平台通用编辑器动作 | 未实现 |
| SegmentedVcsControlAction | 平台通用编辑器动作 | 未实现 |
| SelectAllOccurrences | 平台通用编辑器动作 | 未实现 |
| SelectIn | 平台通用编辑器动作 | 未实现 |
| SelectInProjectView | 平台通用编辑器动作 | 未实现 |
| SelectNextOccurrence | 平台通用编辑器动作 | 未实现 |
| SelectVirtualTemplateElement | 平台通用编辑器动作 | 未实现 |
| SendEOF | 平台通用编辑器动作 | 未实现 |
| SendEventLogStatistics | 平台通用编辑器动作 | 未实现 |
| SendFeedback | 平台通用编辑器动作 | 未实现 |
| SendMessageToAllGuests | 平台通用编辑器动作 | 未实现 |
| SeNewSearchToggleAction | 平台通用编辑器动作 | 未实现 |
| Servers.Deploy | 外部系统与构建 | 未实现 |
| Servers.DeployWithDebug | 外部系统与构建 | 未实现 |
| Servers.Undeploy | 外部系统与构建 | 未实现 |
| ServiceView.ConfigureServices | 外部系统与构建 | 未实现 |
| ServiceView.GroupByContributor | 外部系统与构建 | 未实现 |
| ServiceView.JumpToServices | 外部系统与构建 | 未实现 |
| ServiceView.OpenEachInNewTab | 外部系统与构建 | 未实现 |
| ServiceView.OpenInNewTab | 外部系统与构建 | 未实现 |
| ServiceView.OpenInToolWindow | 外部系统与构建 | 未实现 |
| ServiceView.SelectActiveService | 外部系统与构建 | 未实现 |
| ServiceView.ShowServices | 外部系统与构建 | 未实现 |
| ServiceView.SplitByType | 外部系统与构建 | 未实现 |
| ServiceView.SwitchImplementation | 外部系统与构建 | 未实现 |
| Session.Close | 平台通用编辑器动作 | 未实现 |
| Session.CloseAll | 平台通用编辑器动作 | 未实现 |
| Session.Rename | 平台通用编辑器动作 | 未实现 |
| SetCaretVisualAttributesInternalAction | 平台通用编辑器动作 | 未实现 |
| SetCurrentLessonAsPassed | 平台通用编辑器动作 | 未实现 |
| SetShortcutAction | 平台通用编辑器动作 | 未实现 |
| Settings.Paste | 平台通用编辑器动作 | 未实现 |
| settingsSync.history | 外部系统与构建 | 未实现 |
| settingsSync.manualPush | 外部系统与构建 | 未实现 |
| settingsSync.troubleShoot | 外部系统与构建 | 未实现 |
| SettingsSyncOpenSettingsAction | 外部系统与构建 | 未实现 |
| SettingsSyncSeparator | 外部系统与构建 | 未实现 |
| SettingsSyncStatusAction | 外部系统与构建 | 未实现 |
| SeverityEditorDialog | 平台通用编辑器动作 | 未实现 |
| ShelveChanges.UnshelveWithDialog | 版本控制与本地历史 | 未实现 |
| ShelvedChanges.ImportPatches | 版本控制与本地历史 | 未实现 |
| ShelvedChanges.Rename | 版本控制与本地历史 | 未实现 |
| ShelvedChanges.Restore | 版本控制与本地历史 | 未实现 |
| ShelvedChanges.ShowHideDeleted | 版本控制与本地历史 | 未实现 |
| ShortDumbMode | 平台通用编辑器动作 | 未实现 |
| Show.Current.Revision | 平台通用编辑器动作 | 未实现 |
| ShowArchitectureDiagramAction | 图表与图示 | 未实现 |
| ShowAutoTrialDialog | 平台通用编辑器动作 | 未实现 |
| ShowBlankDiffWindow | 平台通用编辑器动作 | 未实现 |
| ShowBookmarks | 搜索与导航 | 已实现 |
| ShowBundleLocalizationDialogAction | 平台通用编辑器动作 | 未实现 |
| ShowColorPicker | 平台通用编辑器动作 | 未实现 |
| ShowConnectionConfigurationWidgetInternalAction | 平台通用编辑器动作 | 未实现 |
| ShowContent | 平台通用编辑器动作 | 未实现 |
| ShowControlFlow | 平台通用编辑器动作 | 未实现 |
| ShowDemoAltClickPromoter | 平台通用编辑器动作 | 未实现 |
| ShowDemoFeedbackDialog | 平台通用编辑器动作 | 未实现 |
| ShowDemoFeedbackDialogWithEmail | 平台通用编辑器动作 | 未实现 |
| ShowDemoLuxWindow | 平台通用编辑器动作 | 未实现 |
| ShowDemoLuxWindowClient | 平台通用编辑器动作 | 未实现 |
| ShowEditorExperienceSurveyAction | 平台通用编辑器动作 | 未实现 |
| ShowEdtUtilizationChart | 平台通用编辑器动作 | 未实现 |
| ShowErrorDescription | 平台通用编辑器动作 | 未实现 |
| ShowEvaluationFeedbackRequest | 平台通用编辑器动作 | 未实现 |
| ShowExecutionPoint | 平台通用编辑器动作 | 未实现 |
| ShowExperiments | 平台通用编辑器动作 | 未实现 |
| ShowExternalDemoFeedbackWithStatsAction | 平台通用编辑器动作 | 未实现 |
| ShowFilePath | 平台通用编辑器动作 | 未实现 |
| ShowFilterPopup | 平台通用编辑器动作 | 未实现 |
| ShowFontsUsedByEditor | 平台通用编辑器动作 | 未实现 |
| ShowGotItDemo | 平台通用编辑器动作 | 未实现 |
| ShowGutterIconsSettings | 平台通用编辑器动作 | 未实现 |
| ShowHideDebugInfoInUi | 平台通用编辑器动作 | 未实现 |
| ShowHoverInfo | 平台通用编辑器动作 | 未实现 |
| ShowIconsNotPatchedForExpUi | 平台通用编辑器动作 | 未实现 |
| ShowInIdeDemoFeedbackWithStats | 平台通用编辑器动作 | 未实现 |
| ShowInlineCompletionStatistics | 平台通用编辑器动作 | 未实现 |
| ShowIntentionActions | 平台通用编辑器动作 | 未实现 |
| ShowLearnPanel | 平台通用编辑器动作 | 未实现 |
| ShowLegacyGlibcSurveyAction | 平台通用编辑器动作 | 未实现 |
| ShowLiveRunConfigurations | 平台通用编辑器动作 | 未实现 |
| ShowLocalizationFeedbackDialog | 平台通用编辑器动作 | 未实现 |
| ShowLog | 平台通用编辑器动作 | 未实现 |
| ShowLuxInspectorDialog | 平台通用编辑器动作 | 未实现 |
| ShowMainMenu | 平台通用编辑器动作 | 未实现 |
| ShowMcpTools | 平台通用编辑器动作 | 未实现 |
| ShowMembersInNavigationBar | 平台通用编辑器动作 | 未实现 |
| ShowNavBar | 平台通用编辑器动作 | 未实现 |
| ShowNonRetinaImages | 平台通用编辑器动作 | 未实现 |
| ShowOnDiagramHierarchyToolbar | 平台通用编辑器动作 | 未实现 |
| ShowOnDiagramUsageToolbar | 平台通用编辑器动作 | 未实现 |
| ShowOpenedComposites | 平台通用编辑器动作 | 未实现 |
| ShowParameterHintsSettings | 平台通用编辑器动作 | 未实现 |
| ShowPatchEngineDiagnosticDialog | 平台通用编辑器动作 | 未实现 |
| ShowPluginLoadingState | 平台通用编辑器动作 | 未实现 |
| ShowPlugins | 平台通用编辑器动作 | 未实现 |
| ShowPopupMenu | 平台通用编辑器动作 | 未实现 |
| ShowPoweredProgress | 平台通用编辑器动作 | 未实现 |
| ShowProcessWindow | 平台通用编辑器动作 | 未实现 |
| ShowProjectStructureSettings | 平台通用编辑器动作 | 未实现 |
| ShowPropertiesComponent | 平台通用编辑器动作 | 未实现 |
| ShowReformatFileDialog | 平台通用编辑器动作 | 未实现 |
| ShowRegisteredRemoteApis | 平台通用编辑器动作 | 未实现 |
| ShowRegistry | 平台通用编辑器动作 | 未实现 |
| ShowRemoteHostSettingsAction | 平台通用编辑器动作 | 未实现 |
| ShowSearchEverywhereItemInfo | 平台通用编辑器动作 | 未实现 |
| ShowSearchHistory | 平台通用编辑器动作 | 未实现 |
| ShowSettings | 平台通用编辑器动作 | 未实现 |
| ShowSettingsAndFindUsages | 平台通用编辑器动作 | 未实现 |
| ShowSettingsChangesLogFile | 平台通用编辑器动作 | 未实现 |
| ShowSettingsWithAddedPattern | 平台通用编辑器动作 | 未实现 |
| ShowSplash | 平台通用编辑器动作 | 未实现 |
| ShowSQLLog | 平台通用编辑器动作 | 未实现 |
| ShowTraceMachineId | 平台通用编辑器动作 | 未实现 |
| ShowTrialDialog | 平台通用编辑器动作 | 未实现 |
| ShowTrustProjectDialog | 平台通用编辑器动作 | 未实现 |
| ShowTypeBookmarks | 平台通用编辑器动作 | 未实现 |
| ShowTypeDependencyDiagramAction | 图表与图示 | 未实现 |
| ShowUmlDiagram | 图表与图示 | 未实现 |
| ShowUmlDiagramPopup | 图表与图示 | 未实现 |
| ShowUpdateDialogAction | 平台通用编辑器动作 | 未实现 |
| ShowUpgradeFeedbackNotification | 平台通用编辑器动作 | 未实现 |
| ShowUsageFeatures | 平台通用编辑器动作 | 未实现 |
| ShowUsages | 搜索与导航 | 未实现 |
| ShowWorkspaceFileState | 平台通用编辑器动作 | 未实现 |
| ShowWslSatisfactionDialog | 平台通用编辑器动作 | 未实现 |
| SilentCodeCleanup | 平台通用编辑器动作 | 未实现 |
| SilentHeapDumpSnapshot | 平台通用编辑器动作 | 未实现 |
| SimulateFreeze | 平台通用编辑器动作 | 未实现 |
| SimulateRWFreeze | 平台通用编辑器动作 | 未实现 |
| SkipWindowDeactivationEvents | 平台通用编辑器动作 | 未实现 |
| SliceBackward | 平台通用编辑器动作 | 未实现 |
| SliceForward | 平台通用编辑器动作 | 未实现 |
| SmartSelect | 平台通用编辑器动作 | 未实现 |
| SmartStepInto | 平台通用编辑器动作 | 未实现 |
| SmartTypeCompletion | 平台通用编辑器动作 | 未实现 |
| SmartUnSelect | 平台通用编辑器动作 | 未实现 |
| SpeedSearch | 平台通用编辑器动作 | 未实现 |
| SplitHorizontally | 平台通用编辑器动作 | 未实现 |
| SplitVertically | 平台通用编辑器动作 | 未实现 |
| sql.ChangeDialect | 数据库结构浏览 | 未实现 |
| Sql.EditParameter | 数据库结构浏览 | 未实现 |
| sql.ExtractFunctionAction | 数据库结构浏览 | 未实现 |
| sql.ExtractNamedQueryAction | 数据库结构浏览 | 未实现 |
| sql.IntroduceAliasAction | 数据库结构浏览 | 未实现 |
| sql.SelectCurrentStatement | 数据库结构浏览 | 已实现 |
| sql.SelectInDatabaseView | 数据库结构浏览 | 未实现 |
| SshPromptDialogsInternalAction | 平台通用编辑器动作 | 未实现 |
| Start.Use.Vcs | 平台通用编辑器动作 | 未实现 |
| StartDataGripOnboardingTour | 平台通用编辑器动作 | 未实现 |
| StartNewUiOnboarding | 平台通用编辑器动作 | 未实现 |
| StartStopMacroRecording | 平台通用编辑器动作 | 未实现 |
| StartWizardAction | 平台通用编辑器动作 | 未实现 |
| StatisticsPanel.Show.Compact | 平台通用编辑器动作 | 未实现 |
| StatisticsPanel.Show.Detailed | 平台通用编辑器动作 | 未实现 |
| StatisticsPanel.Show.Off | 平台通用编辑器动作 | 未实现 |
| StatusTextModeAction | 平台通用编辑器动作 | 未实现 |
| StepInto | 平台通用编辑器动作 | 未实现 |
| StepOut | 平台通用编辑器动作 | 未实现 |
| StepOver | 调试与运行 | 未实现 |
| Stop | 平台通用编辑器动作 | 未实现 |
| StopBackgroundProcesses | 平台通用编辑器动作 | 未实现 |
| StopForwardingAction | 平台通用编辑器动作 | 未实现 |
| StoreDefaultLayout | 平台通用编辑器动作 | 未实现 |
| StoreNewLayout | 平台通用编辑器动作 | 未实现 |
| StretchSplitToBottom | 平台通用编辑器动作 | 未实现 |
| StretchSplitToLeft | 平台通用编辑器动作 | 未实现 |
| StretchSplitToRight | 平台通用编辑器动作 | 未实现 |
| StretchSplitToTop | 平台通用编辑器动作 | 未实现 |
| StructuralSearchPlugin.StructuralReplaceAction | 平台通用编辑器动作 | 未实现 |
| StructuralSearchPlugin.StructuralSearchAction | 平台通用编辑器动作 | 未实现 |
| SurroundWith | 平台通用编辑器动作 | 未实现 |
| SurroundWithEmmet | 平台通用编辑器动作 | 未实现 |
| SurroundWithLiveTemplate | 平台通用编辑器动作 | 未实现 |
| SurroundWithTagTemplate | 平台通用编辑器动作 | 未实现 |
| SwapSidesInDiffWindow | 平台通用编辑器动作 | 未实现 |
| SwapThreeWayColorModeInDiffWindow | 平台通用编辑器动作 | 未实现 |
| SwitchCoverage | 调试与运行 | 未实现 |
| Switcher | 搜索与导航 | 未实现 |
| SwitcherBackward | 搜索与导航 | 未实现 |
| SwitcherBackwardFallback | 搜索与导航 | 未实现 |
| SwitcherFallback | 搜索与导航 | 未实现 |
| SwitcherForward | 搜索与导航 | 未实现 |
| SwitcherForwardFallback | 搜索与导航 | 未实现 |
| SwitcherIterateItems | 搜索与导航 | 未实现 |
| SwitcherIterateItemsFallback | 搜索与导航 | 未实现 |
| SwitcherNextProblem | 搜索与导航 | 未实现 |
| SwitcherNextProblemFallback | 搜索与导航 | 未实现 |
| SwitcherPreviousProblem | 搜索与导航 | 未实现 |
| SwitcherPreviousProblemFallback | 搜索与导航 | 未实现 |
| SwitcherRecentEditedChangedToggleCheckBox | 搜索与导航 | 未实现 |
| SwitcherRecentEditedChangedToggleCheckBoxFallback | 搜索与导航 | 未实现 |
| SwitchFileBasedIndexStorageAction | 平台通用编辑器动作 | 未实现 |
| SwitchHeaderSource | 平台通用编辑器动作 | 未实现 |
| SwitchIdeScaleAction | 平台通用编辑器动作 | 未实现 |
| Synchronize | 平台通用编辑器动作 | 未实现 |
| SynchronizeCurrentFile | 平台通用编辑器动作 | 未实现 |
| Table-scrollDownChangeSelection | 平台通用编辑器动作 | 未实现 |
| Table-scrollDownExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-scrollUpChangeSelection | 平台通用编辑器动作 | 未实现 |
| Table-scrollUpExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectFirstColumn | 平台通用编辑器动作 | 未实现 |
| Table-selectFirstColumnExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectFirstRow | 平台通用编辑器动作 | 未实现 |
| Table-selectFirstRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectLastColumn | 平台通用编辑器动作 | 未实现 |
| Table-selectLastColumnExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectLastRow | 平台通用编辑器动作 | 未实现 |
| Table-selectLastRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectNextColumn | 平台通用编辑器动作 | 未实现 |
| Table-selectNextColumnExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectNextRow | 平台通用编辑器动作 | 未实现 |
| Table-selectNextRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectPreviousColumn | 平台通用编辑器动作 | 未实现 |
| Table-selectPreviousColumnExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-selectPreviousRow | 平台通用编辑器动作 | 未实现 |
| Table-selectPreviousRowExtendSelection | 平台通用编辑器动作 | 未实现 |
| Table-startEditing | 平台通用编辑器动作 | 未实现 |
| table.structure.editor.apply | 数据库结构浏览 | 未实现 |
| table.structure.editor.revert | 数据库结构浏览 | 未实现 |
| table.structure.editor.update | 数据库结构浏览 | 未实现 |
| TableResult.GrowSelection | 平台通用编辑器动作 | 未实现 |
| TableResult.SelectAllOccurrences | 平台通用编辑器动作 | 未实现 |
| TableResult.SelectColumn | 平台通用编辑器动作 | 未实现 |
| TableResult.SelectNextOccurrence | 平台通用编辑器动作 | 未实现 |
| TableResult.ShrinkSelection | 平台通用编辑器动作 | 未实现 |
| TableResult.UnselectPreviousOccurrence | 平台通用编辑器动作 | 未实现 |
| TabList | 平台通用编辑器动作 | 未实现 |
| TechnicalSupport | 平台通用编辑器动作 | 未实现 |
| TemplateProjectProperties | 平台通用编辑器动作 | 未实现 |
| Terminal.AiAgents.LaunchJunieCli | 终端 | 未实现 |
| Terminal.ClearBuffer | 终端 | 未实现 |
| Terminal.ClearPrompt | 终端 | 未实现 |
| Terminal.CloseSession | 终端 | 未实现 |
| Terminal.CloseTab | 终端 | 未实现 |
| Terminal.CommandCompletion | 终端 | 未实现 |
| Terminal.CommandCompletion.InsertSuggestion | 终端 | 未实现 |
| Terminal.CommandCompletion.Invoke | 终端 | 未实现 |
| Terminal.CommandCompletion.SelectSuggestionAbove | 终端 | 未实现 |
| Terminal.CommandCompletion.SelectSuggestionBelow | 终端 | 未实现 |
| Terminal.Completion.ShowFeedbackNotification | 终端 | 未实现 |
| Terminal.CopyBlock | 终端 | 未实现 |
| Terminal.CopySelectedText | 终端 | 未实现 |
| Terminal.CreateRectangularSelectionOnMouseDrag | 终端 | 未实现 |
| Terminal.DeletePreviousWord | 终端 | 未实现 |
| Terminal.Escape | 终端 | 未实现 |
| Terminal.ExpandBlockSelectionAbove | 终端 | 未实现 |
| Terminal.ExpandBlockSelectionBelow | 终端 | 未实现 |
| Terminal.Find | 终端 | 未实现 |
| Terminal.InsertInlineCompletion | 终端 | 未实现 |
| Terminal.LineDown | 终端 | 未实现 |
| Terminal.LineUp | 终端 | 未实现 |
| Terminal.MoveToEditor | 终端 | 未实现 |
| Terminal.MoveToolWindowTabLeft | 终端 | 未实现 |
| Terminal.MoveToolWindowTabRight | 终端 | 未实现 |
| Terminal.NewTab | 终端 | 未实现 |
| Terminal.OpenInReworkedTerminal | 终端 | 未实现 |
| Terminal.OpenInTerminal | 终端 | 未实现 |
| Terminal.PageDown | 终端 | 未实现 |
| Terminal.PageUp | 终端 | 未实现 |
| Terminal.Paste | 终端 | 未实现 |
| Terminal.PasteFromHistory | 终端 | 未实现 |
| Terminal.PasteSelection | 终端 | 未实现 |
| Terminal.RenameSession | 终端 | 未实现 |
| Terminal.RenameSessionInEditor | 终端 | 未实现 |
| Terminal.SearchInCommandHistory | 终端 | 未实现 |
| Terminal.SelectAll | 终端 | 未实现 |
| Terminal.SelectBlockAbove | 终端 | 未实现 |
| Terminal.SelectBlockBelow | 终端 | 未实现 |
| Terminal.SelectLastBlock | 终端 | 未实现 |
| Terminal.SelectPrompt | 终端 | 未实现 |
| Terminal.Settings | 终端 | 未实现 |
| Terminal.ShowDocumentation | 终端 | 未实现 |
| Terminal.SmartCommandExecution.Debug | 终端 | 未实现 |
| Terminal.SmartCommandExecution.Run | 终端 | 未实现 |
| Terminal.SwitchFocusToEditor | 终端 | 未实现 |
| Terminal.ToggleEmulatorBadge | 终端 | 未实现 |
| Terminal.UseClassicEngine | 终端 | 未实现 |
| Terminal.UseDoubleLinePrompt | 终端 | 未实现 |
| Terminal.UseNewTerminalEngine | 终端 | 未实现 |
| Terminal.UseReworkedEngine | 终端 | 未实现 |
| Terminal.UseShellPrompt | 终端 | 未实现 |
| Terminal.UseSingleLinePrompt | 终端 | 未实现 |
| TerminalDecreaseFontSize | 终端 | 未实现 |
| TerminalIncreaseFontSize | 终端 | 未实现 |
| TerminalNewPredefinedSession | 终端 | 未实现 |
| TerminalResetFontSize | 终端 | 未实现 |
| TestCoroutineProgress | 平台通用编辑器动作 | 未实现 |
| TestGestureAction | 平台通用编辑器动作 | 未实现 |
| TestIconMappings | 平台通用编辑器动作 | 未实现 |
| TestJbProtocolCommand | 平台通用编辑器动作 | 未实现 |
| TestParseEventsSchemeAction | 平台通用编辑器动作 | 未实现 |
| TestProgressWindow | 平台通用编辑器动作 | 未实现 |
| TestRubberDuckDebuggerAction | 平台通用编辑器动作 | 未实现 |
| TestSearchContributors | 平台通用编辑器动作 | 未实现 |
| TextComponent.ClearAction | 外部系统与构建 | 未实现 |
| TextEditorWithPreview.Layout.EditorAndPreview | 文档与富文本 | 未实现 |
| TextEditorWithPreview.Layout.EditorOnly | 文档与富文本 | 未实现 |
| TextEditorWithPreview.Layout.PreviewOnly | 文档与富文本 | 未实现 |
| TextEditorWithPreview.SplitHorizontally | 文档与富文本 | 未实现 |
| TextEditorWithPreview.SplitVertically | 文档与富文本 | 未实现 |
| TextSearchAction | 平台通用编辑器动作 | 未实现 |
| ThinClientCompletionLatencyReport | 平台通用编辑器动作 | 未实现 |
| ThinClientVersionMismatch | 平台通用编辑器动作 | 未实现 |
| TodoViewEditSource | 平台通用编辑器动作 | 未实现 |
| TodoViewGroupByFlattenPackage | 平台通用编辑器动作 | 未实现 |
| TodoViewGroupByShowModules | 平台通用编辑器动作 | 未实现 |
| TodoViewGroupByShowPackages | 平台通用编辑器动作 | 未实现 |
| ToggleBookmark | 搜索与导航 | 已实现 |
| ToggleBookmark0 | 搜索与导航 | 未实现 |
| ToggleBookmark1 | 搜索与导航 | 已实现 |
| ToggleBookmark2 | 搜索与导航 | 已实现 |
| ToggleBookmark3 | 搜索与导航 | 已实现 |
| ToggleBookmark4 | 搜索与导航 | 已实现 |
| ToggleBookmark5 | 搜索与导航 | 已实现 |
| ToggleBookmark6 | 搜索与导航 | 已实现 |
| ToggleBookmark7 | 搜索与导航 | 已实现 |
| ToggleBookmark8 | 搜索与导航 | 已实现 |
| ToggleBookmark9 | 搜索与导航 | 已实现 |
| ToggleBookmarkA | 搜索与导航 | 未实现 |
| ToggleBookmarkB | 搜索与导航 | 未实现 |
| ToggleBookmarkC | 搜索与导航 | 未实现 |
| ToggleBookmarkD | 搜索与导航 | 未实现 |
| ToggleBookmarkE | 搜索与导航 | 未实现 |
| ToggleBookmarkF | 搜索与导航 | 未实现 |
| ToggleBookmarkG | 搜索与导航 | 未实现 |
| ToggleBookmarkH | 搜索与导航 | 未实现 |
| ToggleBookmarkI | 搜索与导航 | 未实现 |
| ToggleBookmarkJ | 搜索与导航 | 未实现 |
| ToggleBookmarkK | 搜索与导航 | 未实现 |
| ToggleBookmarkL | 搜索与导航 | 未实现 |
| ToggleBookmarkM | 搜索与导航 | 未实现 |
| ToggleBookmarkN | 搜索与导航 | 未实现 |
| ToggleBookmarkO | 搜索与导航 | 未实现 |
| ToggleBookmarkP | 搜索与导航 | 未实现 |
| ToggleBookmarkQ | 搜索与导航 | 未实现 |
| ToggleBookmarkR | 搜索与导航 | 未实现 |
| ToggleBookmarkS | 搜索与导航 | 未实现 |
| ToggleBookmarkT | 搜索与导航 | 未实现 |
| ToggleBookmarkU | 搜索与导航 | 未实现 |
| ToggleBookmarkV | 搜索与导航 | 未实现 |
| ToggleBookmarkW | 搜索与导航 | 未实现 |
| ToggleBookmarkWithMnemonic | 搜索与导航 | 未实现 |
| ToggleBookmarkX | 搜索与导航 | 未实现 |
| ToggleBookmarkY | 搜索与导航 | 未实现 |
| ToggleBookmarkZ | 搜索与导航 | 未实现 |
| ToggleBreakpointEnabled | 平台通用编辑器动作 | 未实现 |
| ToggleCompactMode | 平台通用编辑器动作 | 未实现 |
| ToggleCompletionHintsAction | 平台通用编辑器动作 | 未实现 |
| ToggleContentUiTypeMode | 平台通用编辑器动作 | 未实现 |
| ToggleDistractionFreeMode | 平台通用编辑器动作 | 未实现 |
| ToggleDockMode | 平台通用编辑器动作 | 未实现 |
| ToggleEssentialHighlighting | 平台通用编辑器动作 | 未实现 |
| ToggleFileBasedIndexes | 平台通用编辑器动作 | 未实现 |
| ToggleFindInSelection | 平台通用编辑器动作 | 未实现 |
| ToggleFlameGraphViewAction | 平台通用编辑器动作 | 未实现 |
| ToggleFloatingMode | 平台通用编辑器动作 | 未实现 |
| ToggleFocusMode | 平台通用编辑器动作 | 未实现 |
| ToggleFullScreen | 平台通用编辑器动作 | 未实现 |
| ToggleIncompleteMode | 平台通用编辑器动作 | 未实现 |
| ToggleInlayHintsGloballyAction | 平台通用编辑器动作 | 未实现 |
| ToggleInlineHintsAction | 平台通用编辑器动作 | 未实现 |
| ToggleLineBreakpoint | 平台通用编辑器动作 | 未实现 |
| ToggleMarkupDebugModeAction | 平台通用编辑器动作 | 未实现 |
| TogglePinnedMode | 平台通用编辑器动作 | 未实现 |
| TogglePopupHints | 平台通用编辑器动作 | 未实现 |
| TogglePowerSave | 平台通用编辑器动作 | 未实现 |
| TogglePresentationAssistantAction | 平台通用编辑器动作 | 未实现 |
| TogglePresentationMode | 平台通用编辑器动作 | 未实现 |
| ToggleProjectedMainFrameVisibility | 平台通用编辑器动作 | 未实现 |
| ToggleReadOnlyAttribute | 平台通用编辑器动作 | 未实现 |
| ToggleRenderedDocPresentation | 文档与富文本 | 未实现 |
| ToggleRenderedDocPresentationForAll | 文档与富文本 | 未实现 |
| ToggleScrollToResultsDuringTypingAction | 平台通用编辑器动作 | 未实现 |
| ToggleSearchEverywhereMlSorting | 平台通用编辑器动作 | 未实现 |
| ToggleSideMode | 平台通用编辑器动作 | 未实现 |
| ToggleSmartMode.DaemonConnection | 外部系统与构建 | 未实现 |
| ToggleSmartMode.SplitMode | 外部系统与构建 | 未实现 |
| ToggleSmartMode.TcpLink | 外部系统与构建 | 未实现 |
| ToggleTableViewColorBooleanColumnsAction | 平台通用编辑器动作 | 未实现 |
| ToggleTableViewColoringModeDivergingAction | 平台通用编辑器动作 | 未实现 |
| ToggleTableViewColoringModeOffAction | 平台通用编辑器动作 | 未实现 |
| ToggleTableViewColoringModeSequentialAction | 平台通用编辑器动作 | 未实现 |
| ToggleTableViewColorPerColumnAction | 平台通用编辑器动作 | 未实现 |
| ToggleTableViewColorPerTableAction | 平台通用编辑器动作 | 未实现 |
| ToggleTemporaryLineBreakpoint | 平台通用编辑器动作 | 未实现 |
| ToggleThreeSideInBlankDiffWindow | 平台通用编辑器动作 | 未实现 |
| ToggleUnusedState | 平台通用编辑器动作 | 未实现 |
| ToggleWindowedMode | 平台通用编辑器动作 | 未实现 |
| ToggleZenMode | 平台通用编辑器动作 | 未实现 |
| ToolboxWelcomeRemdevAction | 平台通用编辑器动作 | 未实现 |
| ToolWindowShowNamesAction | 平台通用编辑器动作 | 未实现 |
| TopStripeEnableAction | 平台通用编辑器动作 | 未实现 |
| TransferSettingsDemoAction | 平台通用编辑器动作 | 未实现 |
| Tree-scrollDownChangeSelection | 平台通用编辑器动作 | 未实现 |
| Tree-scrollDownExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-scrollUpChangeSelection | 平台通用编辑器动作 | 未实现 |
| Tree-scrollUpExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-selectAll | 平台通用编辑器动作 | 未实现 |
| Tree-selectChild | 平台通用编辑器动作 | 未实现 |
| Tree-selectChildExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-selectFirst | 平台通用编辑器动作 | 未实现 |
| Tree-selectFirstExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-selectLast | 平台通用编辑器动作 | 未实现 |
| Tree-selectLastExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-selectNext | 平台通用编辑器动作 | 未实现 |
| Tree-selectNextExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-selectNextSibling | 平台通用编辑器动作 | 未实现 |
| Tree-selectParent | 平台通用编辑器动作 | 未实现 |
| Tree-selectParentExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-selectParentNoCollapse | 平台通用编辑器动作 | 未实现 |
| Tree-selectPrevious | 平台通用编辑器动作 | 未实现 |
| Tree-selectPreviousExtendSelection | 平台通用编辑器动作 | 未实现 |
| Tree-selectPreviousSibling | 平台通用编辑器动作 | 未实现 |
| Tree-startEditing | 平台通用编辑器动作 | 未实现 |
| TriggerLowMemoryNotification | 平台通用编辑器动作 | 未实现 |
| TriggerProjectIndexableFilesFilterHealthCheck | 平台通用编辑器动作 | 未实现 |
| TrustProject | 平台通用编辑器动作 | 未实现 |
| TW.CloseAllTabs | 外部系统与构建 | 未实现 |
| TW.CloseOtherTabs | 外部系统与构建 | 未实现 |
| TW.MoveToNextSplitter | 外部系统与构建 | 未实现 |
| TW.MoveToPreviousSplitter | 外部系统与构建 | 未实现 |
| TW.SplitAndMoveDown | 外部系统与构建 | 未实现 |
| TW.SplitAndMoveRight | 外部系统与构建 | 未实现 |
| TW.SplitDown | 外部系统与构建 | 未实现 |
| TW.SplitRight | 外部系统与构建 | 未实现 |
| TW.Unsplit | 外部系统与构建 | 未实现 |
| TypeChars | 平台通用编辑器动作 | 未实现 |
| TypeHierarchy | 搜索与导航 | 未实现 |
| TypeHierarchy.Class | 搜索与导航 | 未实现 |
| TypeHierarchy.Subtypes | 搜索与导航 | 未实现 |
| TypeHierarchy.Supertypes | 搜索与导航 | 未实现 |
| TypeHierarchyBase.BaseOnThisType | 搜索与导航 | 未实现 |
| TypingLatencyReport | 平台通用编辑器动作 | 未实现 |
| UiDebugger | 平台通用编辑器动作 | 未实现 |
| UIFreeze | 平台通用编辑器动作 | 未实现 |
| UiInspector | 平台通用编辑器动作 | 未实现 |
| UiThemeColorPickerAction | 平台通用编辑器动作 | 未实现 |
| Uml.CollapseNodes | 图表与图示 | 未实现 |
| Uml.ExpandNodes | 图表与图示 | 未实现 |
| UML.Find | 图表与图示 | 未实现 |
| Uml.NewElement | 图表与图示 | 未实现 |
| Uml.NodeIntentions | 图表与图示 | 未实现 |
| UML.SaveDiagram | 图表与图示 | 未实现 |
| UML.ShowChanges | 图表与图示 | 未实现 |
| Uml.ShowDiff | 图表与图示 | 未实现 |
| UML.ShowStructure | 图表与图示 | 未实现 |
| UnattendedHostMenuLabel | 平台通用编辑器动作 | 未实现 |
| UndockMode | 平台通用编辑器动作 | 未实现 |
| UndoClearAction | 平台通用编辑器动作 | 未实现 |
| UndoDumpAction | 平台通用编辑器动作 | 未实现 |
| UniversalFileChooser.FocusPath | 外部系统与构建 | 未实现 |
| Unscramble | 平台通用编辑器动作 | 未实现 |
| UnselectPreviousOccurrence | 平台通用编辑器动作 | 未实现 |
| Unsplit | 平台通用编辑器动作 | 未实现 |
| UnsplitAll | 平台通用编辑器动作 | 未实现 |
| UntrustProject | 平台通用编辑器动作 | 未实现 |
| Unwrap | 平台通用编辑器动作 | 未实现 |
| UpdateFiles | 平台通用编辑器动作 | 未实现 |
| UpdateRunningApplication | 调试与运行 | 未实现 |
| UsageFiltering.Comments | 搜索与导航 | 未实现 |
| UsageFiltering.GeneratedCode | 搜索与导航 | 未实现 |
| UsageFiltering.Imports | 搜索与导航 | 未实现 |
| UsageFiltering.ReadAccess | 搜索与导航 | 未实现 |
| UsageFiltering.WriteAccess | 搜索与导航 | 未实现 |
| UsageGrouping.Directory | 搜索与导航 | 未实现 |
| UsageGrouping.DirectoryStructure | 搜索与导航 | 未实现 |
| UsageGrouping.FileStructure | 搜索与导航 | 未实现 |
| UsageGrouping.FlattenModules | 搜索与导航 | 未实现 |
| UsageGrouping.Module | 搜索与导航 | 未实现 |
| UsageGrouping.Scope | 搜索与导航 | 未实现 |
| UsageGrouping.ShortFilePath | 搜索与导航 | 未实现 |
| UsageGrouping.UsageType | 搜索与导航 | 未实现 |
| UsageView.Exclude | 搜索与导航 | 未实现 |
| UsageView.Include | 搜索与导航 | 未实现 |
| UsageView.Remove | 搜索与导航 | 未实现 |
| UsageView.Rerun | 搜索与导航 | 未实现 |
| UsageView.ShowRecentFindUsages | 搜索与导航 | 未实现 |
| UserInvokedFullAnalysis | 平台通用编辑器动作 | 未实现 |
| ValidateLocalHistory | 平台通用编辑器动作 | 未实现 |
| ValidateXml | 平台通用编辑器动作 | 未实现 |
| Vcs.ApplySelectedChanges | 版本控制与本地历史 | 未实现 |
| Vcs.CherryPick | 版本控制与本地历史 | 未实现 |
| Vcs.CombinedDiff.CaretToNextBlock | 版本控制与本地历史 | 未实现 |
| Vcs.CombinedDiff.CaretToPrevBlock | 版本控制与本地历史 | 未实现 |
| Vcs.CombinedDiff.ToggleCollapseAllBlock | 版本控制与本地历史 | 未实现 |
| Vcs.CombinedDiff.ToggleCollapseBlock | 版本控制与本地历史 | 未实现 |
| Vcs.Commit.CloseDialog | 版本控制与本地历史 | 未实现 |
| Vcs.CopyCommitSubjectAction | 版本控制与本地历史 | 未实现 |
| Vcs.CopyCurrentBranchName | 版本控制与本地历史 | 未实现 |
| Vcs.CopyRevisionNumberAction | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.EnableDisableCombinedDiff | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.ExcludeChangedLinesFromCommit | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.IncludeChangedLinesIntoCommit | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.IncludeWholeChangedLinesIntoCommit | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.ResolveConflictsInImports | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.ShowCombinedDiff | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.ShowDiffInEditorTab | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.ShowDiffInNewWindow | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.ToggleDiffAligningMode | 版本控制与本地历史 | 未实现 |
| Vcs.Diff.ToggleSearchInChanges | 版本控制与本地历史 | 未实现 |
| Vcs.EditSource | 版本控制与本地历史 | 未实现 |
| Vcs.GetVersion | 版本控制与本地历史 | 未实现 |
| Vcs.IntegrateProject | 版本控制与本地历史 | 未实现 |
| Vcs.Log.AlignLabels | 版本控制与本地历史 | 未实现 |
| Vcs.Log.AnnotateRevisionAction | 版本控制与本地历史 | 未实现 |
| Vcs.Log.CheckFirstCommitsIndexData | 版本控制与本地历史 | 未实现 |
| Vcs.Log.CheckSelectedCommitsIndexData | 版本控制与本地历史 | 未实现 |
| Vcs.Log.CollapseAll | 版本控制与本地历史 | 未实现 |
| Vcs.Log.CompactReferencesView | 版本控制与本地历史 | 未实现 |
| Vcs.Log.CompareRevisions | 版本控制与本地历史 | 未实现 |
| Vcs.Log.EnableFilterByRegexAction | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ExpandAll | 版本控制与本地历史 | 未实现 |
| Vcs.Log.FocusTextFilter | 版本控制与本地历史 | 未实现 |
| Vcs.Log.GoToChild | 版本控制与本地历史 | 未实现 |
| Vcs.Log.GoToParent | 版本控制与本地历史 | 未实现 |
| Vcs.Log.GoToRef | 版本控制与本地历史 | 未实现 |
| Vcs.Log.InvalidateCaches | 版本控制与本地历史 | 未实现 |
| Vcs.Log.MatchCaseAction | 版本控制与本地历史 | 未实现 |
| Vcs.Log.MoveDiffPreviewToBottom | 版本控制与本地历史 | 未实现 |
| Vcs.Log.MoveDiffPreviewToRight | 版本控制与本地历史 | 未实现 |
| Vcs.Log.OpenAnotherTab | 版本控制与本地历史 | 未实现 |
| Vcs.Log.OpenAnotherTabInEditor | 版本控制与本地历史 | 未实现 |
| Vcs.Log.OpenRepositoryVersion | 版本控制与本地历史 | 未实现 |
| Vcs.Log.PreferCommitDate | 版本控制与本地历史 | 未实现 |
| Vcs.Log.Refresh | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ResumeIndexing | 版本控制与本地历史 | 未实现 |
| Vcs.Log.SelectInLog | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowAllAffected | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowBigRepositories | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowChangesFromParents | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowDetailsAction | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowDiffPreview | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowLongEdges | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowOnlyAffectedChanges | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowRootsColumnAction | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowSettingsAction | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowTagNames | 版本控制与本地历史 | 未实现 |
| Vcs.Log.ShowTooltip | 版本控制与本地历史 | 未实现 |
| Vcs.MoveChangedLinesToChangelist | 版本控制与本地历史 | 未实现 |
| Vcs.OpenRepositoryVersion | 版本控制与本地历史 | 未实现 |
| Vcs.Operations.Popup.Annotate | 版本控制与本地历史 | 未实现 |
| Vcs.Push | 版本控制与本地历史 | 未实现 |
| Vcs.Push.Force | 版本控制与本地历史 | 未实现 |
| Vcs.Push.Simple | 版本控制与本地历史 | 未实现 |
| Vcs.QuickListPopupAction | 版本控制与本地历史 | 未实现 |
| Vcs.ReformatCommitMessage | 版本控制与本地历史 | 未实现 |
| Vcs.RefreshFileHistory | 版本控制与本地历史 | 未实现 |
| Vcs.RevertSelectedChanges | 版本控制与本地历史 | 未实现 |
| Vcs.RollbackChangedLines | 版本控制与本地历史 | 未实现 |
| Vcs.RunCommitChecks | 版本控制与本地历史 | 未实现 |
| Vcs.Shelf.Apply | 版本控制与本地历史 | 未实现 |
| Vcs.Shelf.Drop | 版本控制与本地历史 | 未实现 |
| Vcs.Shelf.Pop | 版本控制与本地历史 | 未实现 |
| Vcs.Shelf.UnshelveChanges | 版本控制与本地历史 | 未实现 |
| Vcs.Shelf.UnshelveChangesAndRemove | 版本控制与本地历史 | 未实现 |
| Vcs.Show.Local.Changes | 版本控制与本地历史 | 未实现 |
| Vcs.Show.Log | 版本控制与本地历史 | 未实现 |
| Vcs.Show.Shelf | 版本控制与本地历史 | 未实现 |
| Vcs.ShowConsoleTab | 版本控制与本地历史 | 未实现 |
| Vcs.ShowDiffChangedLines | 版本控制与本地历史 | 未实现 |
| Vcs.ShowDiffWithLocal | 版本控制与本地历史 | 未实现 |
| Vcs.ShowDiffWithLocal.Before | 版本控制与本地历史 | 未实现 |
| Vcs.ShowHistoryForBlock | 版本控制与本地历史 | 未实现 |
| Vcs.ShowHistoryForRevision | 版本控制与本地历史 | 未实现 |
| Vcs.ShowMessageHistory | 版本控制与本地历史 | 未实现 |
| Vcs.ShowTabbedFileHistory | 版本控制与本地历史 | 未实现 |
| Vcs.ToggleAmendCommitMode | 版本控制与本地历史 | 未实现 |
| Vcs.Toolbar.ShowMoreActions | 版本控制与本地历史 | 未实现 |
| Vcs.UpdateProject | 版本控制与本地历史 | 未实现 |
| Vcs.VcsClone | 版本控制与本地历史 | 未实现 |
| VcsHistory.ShowAllAffected | 版本控制与本地历史 | 未实现 |
| VcsShowCurrentChangeMarker | 版本控制与本地历史 | 未实现 |
| VcsShowNextChangeMarker | 版本控制与本地历史 | 未实现 |
| VcsShowPrevChangeMarker | 版本控制与本地历史 | 未实现 |
| VcsToolbarLabelAction | 版本控制与本地历史 | 未实现 |
| VerifyRdEelAction | 平台通用编辑器动作 | 未实现 |
| ViewBreakpoints | 平台通用编辑器动作 | 未实现 |
| ViewImportPopups | 平台通用编辑器动作 | 未实现 |
| ViewInplaceComments | 平台通用编辑器动作 | 未实现 |
| ViewMainMenu | 平台通用编辑器动作 | 未实现 |
| ViewMembersInNavigationBar | 平台通用编辑器动作 | 未实现 |
| ViewNavigationBar | 平台通用编辑器动作 | 未实现 |
| ViewNewToolbarAction | 平台通用编辑器动作 | 未实现 |
| ViewObsoleteNavBarAction | 平台通用编辑器动作 | 未实现 |
| ViewObsoleteToolbarAction | 平台通用编辑器动作 | 未实现 |
| ViewOfflineInspection | 平台通用编辑器动作 | 未实现 |
| ViewSource | 平台通用编辑器动作 | 未实现 |
| ViewStatusBar | 平台通用编辑器动作 | 未实现 |
| ViewToolBar | 平台通用编辑器动作 | 未实现 |
| ViewToolButtons | 平台通用编辑器动作 | 未实现 |
| VirtualFileInfo | 平台通用编辑器动作 | 未实现 |
| WebBrowser | 平台通用编辑器动作 | 未实现 |
| WebOpenInAction | 平台通用编辑器动作 | 未实现 |
| welcome.screen.left.tab.new.empty.file | 平台通用编辑器动作 | 未实现 |
| WelcomeFileChangeLanguage | 平台通用编辑器动作 | 未实现 |
| WelcomeMarkdownNewFile | 平台通用编辑器动作 | 未实现 |
| WelcomeNewEmptyFile | 平台通用编辑器动作 | 未实现 |
| WelcomeOpenGateway | 平台通用编辑器动作 | 未实现 |
| WelcomeOpenToolbox | 平台通用编辑器动作 | 未实现 |
| WelcomeReopenProjectAction | 平台通用编辑器动作 | 未实现 |
| WelcomeSaveFileAction | 平台通用编辑器动作 | 未实现 |
| WelcomeScreen.Branches | 外部系统与构建 | 未实现 |
| WelcomeScreen.CancelRecentProjectTask | 外部系统与构建 | 未实现 |
| WelcomeScreen.ChangeProjectIcon | 外部系统与构建 | 未实现 |
| WelcomeScreen.Configure.Export | 外部系统与构建 | 未实现 |
| WelcomeScreen.Configure.Import | 外部系统与构建 | 未实现 |
| WelcomeScreen.CopyProjectPath | 外部系统与构建 | 未实现 |
| WelcomeScreen.CreateDirectoryProject | 外部系统与构建 | 未实现 |
| WelcomeScreen.EditGroup | 外部系统与构建 | 未实现 |
| WelcomeScreen.NewGroup | 外部系统与构建 | 未实现 |
| WelcomeScreen.OpenDirectoryProject | 外部系统与构建 | 未实现 |
| WelcomeScreen.OpenSelected | 外部系统与构建 | 未实现 |
| WelcomeScreen.RemoveSelected | 外部系统与构建 | 未实现 |
| WelcomeScreen.RevealIn | 外部系统与构建 | 未实现 |
| WhatsNewAction | 平台通用编辑器动作 | 未实现 |
| WindowMode | 平台通用编辑器动作 | 未实现 |
| WorkspaceEntitiesJsonClipboard | 平台通用编辑器动作 | 未实现 |
| WorkspaceEntitiesJsonLog | 平台通用编辑器动作 | 未实现 |
| WorkspaceEntitiesJsonLogFile | 平台通用编辑器动作 | 未实现 |
| WriteActionUnderProgress | 平台通用编辑器动作 | 未实现 |
| WslSyncAction | 平台通用编辑器动作 | 未实现 |
| WysMd.RoundTripAgentReview | 文档与富文本 | 未实现 |
| XDebugger.Attach.Dialog.ShowOnlyMyProcessesToggleAction | 调试与运行 | 未实现 |
| XDebugger.AttachToProcess | 调试与运行 | 未实现 |
| XDebugger.CompareValueWithClipboard | 调试与运行 | 未实现 |
| XDebugger.CopyName | 调试与运行 | 未实现 |
| XDebugger.CopyValue | 调试与运行 | 未实现 |
| XDebugger.CopyWatch | 调试与运行 | 未实现 |
| XDebugger.DisableAllButThisBreakpoint | 调试与运行 | 未实现 |
| XDebugger.EditWatch | 调试与运行 | 未实现 |
| XDebugger.Hotswap.Modified.Files | 调试与运行 | 未实现 |
| XDebugger.Inline | 调试与运行 | 未实现 |
| XDebugger.Inspect | 调试与运行 | 未实现 |
| XDebugger.JumpToSource | 调试与运行 | 未实现 |
| XDebugger.JumpToTypeSource | 调试与运行 | 未实现 |
| XDebugger.MoveWatchDown | 调试与运行 | 未实现 |
| XDebugger.MoveWatchUp | 调试与运行 | 未实现 |
| XDebugger.MuteBreakpoints | 调试与运行 | 未实现 |
| XDebugger.NewWatch | 调试与运行 | 未实现 |
| XDebugger.PauseWatch | 调试与运行 | 未实现 |
| XDebugger.PinToTop | 调试与运行 | 未实现 |
| XDebugger.PreviewTab | 调试与运行 | 未实现 |
| XDebugger.RemoveAllButThisBreakpoint | 调试与运行 | 未实现 |
| XDebugger.RemoveAllWatches | 调试与运行 | 未实现 |
| XDebugger.RemoveWatch | 调试与运行 | 未实现 |
| XDebugger.SeparateWatches | 调试与运行 | 未实现 |
| XDebugger.SetValue | 调试与运行 | 未实现 |
| XDebugger.Show.Breakpoints.Over.Line.Numbers | 调试与运行 | 未实现 |
| XDebugger.ToggleEvaluateExpressionField | 调试与运行 | 未实现 |
| XDebugger.ToggleSortValues | 调试与运行 | 未实现 |
| XDebugger.UnmuteOnStop | 调试与运行 | 未实现 |
| XPathView.Actions.Evaluate | 图表与图示 | 未实现 |
| XPathView.Actions.FindByExpression | 图表与图示 | 未实现 |
| XPathView.Actions.ShowPath | 图表与图示 | 未实现 |
| ZoomCurrentWindow | 平台通用编辑器动作 | 未实现 |
| ZoomInIdeAction | 平台通用编辑器动作 | 未实现 |
| ZoomOutIdeAction | 平台通用编辑器动作 | 未实现 |

