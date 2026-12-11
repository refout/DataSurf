# DataGrip 内置 action 覆盖台账

- 基线清单：`docs/datagrip-actions.txt`（DataGrip 2026.3 内置 action id，共 2866 条）。
- 对照对象：DataSurf 基线 `try/fluentavalonia@71cd0a5`。
- 生成日期：2026-12-05，边界口径更新 2026-12-06。
- 口径：本台账为“基线清单映射”，不是逐条行为等价证明，判定边界见第 0 节与第 5 节。
- **支持范围（2026-12-08）**：当前支持 PostgreSQL / MySQL / SQL Server / SQLite / Redis 五种库。下文 2365 条「不做（边界）」中含 Oracle、DB2、Snowflake、H2 等**未支持方言**的动作，属故意排除，**不算未完成**；哪天真做某个方言，再按方言回填，不回灌当前计数。

## 0. 边界与 1:1 分母（用户裁决 2026-12-06）

DataSurf 的目标是 1:1 复刻 DataGrip 的**数据库工具能力**，不是复刻整个 IntelliJ 平台。以下四类明确“主动不做”，不再计入 1:1 目标：

1. **版本控制与本地历史**（VCS、Git 集成、本地历史、补丁）：不做。
2. **终端**（Terminal 会话、命令补全、终端分屏）：不做。
3. **AI 助手与会话**（AI Chat、Agent、Prompt 面板）：不做。
4. **调试器与运行配置**（断点、调试会话、运行配置、Profiler）：不做。

与上述四类同属平台能力、同样不计入 1:1 目标的还有：平台通用编辑器动作（IDE 级 Copy/Paste/Find/窗口布局等）、内置文本编辑（$Copy/$Cut 等动作别名）、外部系统与构建（Ant/Maven/Gradle/部署/文件监视）、图表与图示（Graph/Diagram/UML）、文档与富文本（Markdown/HTML 预览/文档弹窗）。

**分母收窄结果**：

- 全量清单 2866 条中，平台能力类共 2327 条（329 版本控制 + 154 调试 + 8 内置文本编辑 + 1084 平台通用 + 121 图表 + 263 外部构建 + 77 富文本 + 57 终端 + 234 AI；GotoDatabaseObject 属数据库对象跳转，已划回搜索与导航），标为“不做（边界）”，不计入 1:1 目标。
- **1:1 分母 = 数据库核心域 539 条**：结果网格 128 + 控制台与 SQL 执行 39 + 数据库结构浏览 154 + 搜索与导航 218。
- 覆盖率分两栏，不再混算：**数据库域覆盖率** =（域内已实现 + 0.5 × 域内部分）/ 539；**全量参考覆盖率** =（全部已实现 + 0.5 × 全部部分）/ 2866，仅作参考。
- 平台能力类中已存在的实现（如复制/粘贴/全局搜索）保留“已实现”状态，但不计入数据库域覆盖率的分子与分母。

### 0.1 数据源 Provider 现状（2026-12-06）

- 已接入的真实 Provider：PostgreSQL（Npgsql）、SQLite（Microsoft.Data.Sqlite）、MySQL（MySqlConnector 2.6.2）、SQL Server（Microsoft.Data.SqlClient 7.1.2）、Redis（StackExchange.Redis）。
- MySQL / SQL Server 的目录查询、DDL、采样、Ping 均落在各自 Provider 内（`src/Providers/DataSurf.Providers.MySql`、`...SqlServer`），Desktop 层只认 `QueryResult` / `ColumnInfo` / `ISqlDialect`。
- 因此台账中原本因“需 Provider”而记未实现的条目重新判定：`CreatePostgresDataSource` / `CreateMySQLDataSource` / `CreateMSSqlDataSource` 随新建数据源向导落地为**已实现**（驱动选择 → 既有连接表单填参/测试 → 落盘到连接列表）；`CreateMySqlDemoDataSource` 等演示库条目仍为未实现（缺内置演示库，与 Provider 无关）。
- 局限：本机无 Docker、3306/1433 不可达，MySQL / SQL Server 只有静态验证与 `DS_MYSQL_CONN` / `DS_MSSQL_CONN` 门控集成测试，尚无真实实例的端到端证据。
## 1. 总览

覆盖率口径见第 0 节；合计行由附录 A 逐条状态加总复算，不接受无来源百分比。

| 模块 | action 条数 | 已实现 | 部分 | 未实现 | 不做（边界） | 数据库域覆盖率 | 全量参考覆盖率 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 版本控制与本地历史 | 329 | 1 | 0 | 0 | 328 | — | 0.3% |
| 调试与运行 | 154 | 0 | 0 | 0 | 154 | — | 0% |
| 结果网格 | 128 | 128 | 0 | 0 | 0 | 100% | 100% |
| 控制台与 SQL 执行 | 39 | 36 | 0 | 0 | 3 | 92.3% | 92.3% |
| 内置文本编辑 | 8 | 0 | 0 | 0 | 8 | — | 0% |
| 平台通用编辑器动作 | 1084 | 21 | 0 | 0 | 1063 | — | 1.9% |
| 数据库结构浏览 | 154 | 137 | 0 | 0 | 17 | 89.0% | 89.0% |
| 搜索与导航 | 218 | 178 | 0 | 0 | 40 | 81.7% | 81.7% |
| 图表与图示 | 121 | 0 | 0 | 0 | 121 | — | 0% |
| 外部系统与构建 | 263 | 0 | 0 | 0 | 263 | — | 0% |
| 文档与富文本 | 77 | 0 | 0 | 0 | 77 | — | 0% |
| 终端 | 57 | 0 | 0 | 0 | 57 | — | 0% |
| AI 助手与会话 | 234 | 0 | 0 | 0 | 234 | — | 0% |
| **合计** | **2866** | **501** | **0** | **0** | **2365** | **88.9%** | **17.5%** |


## 2. 分组规则与复算方法

### 2.1 分组口径

- 解析 `docs/datagrip-actions.txt`：前 5 行为注释与数量行，正文一条一行，丢弃空行；清单总数必须等于 2866，不等则修分组规则，不改数字。
- 分组按 action id 前缀正则有序匹配，首条命中归组；全部规则未命中兜底归入“平台通用编辑器动作”。
- 状态判定：证据台账（临时文件 `%TEMP%\ds-coverage\registry.csv`，不提交仓库）逐条标注“已实现 / 部分”；台账之外一律记“未实现”。证据只取自三类来源：代码中的菜单 / 命令 / 快捷键文案（file:line）、`docs/archive/features.md` 的 F0x-n 条目、可运行自检名；找不到证据不凭 DataGrip 语义猜测。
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

脚本退出前自校验并在控制台输出：清单 action 总数、已实现 / 部分 / 未实现 / 不做（边界）条数、状态数合计、各模块条数与两栏覆盖率，并断言：

- 清单总数 = 2866；
- 各模块条数合计 = 清单总数；数据库域只统计 539 条内的行。
- 已实现 + 部分 + 未实现 + 不做（边界）= 清单总数；

不依赖台账的清单条数独立复算（仅核对基线规模）：

```powershell
$lines = Get-Content docs/datagrip-actions.txt
$actions = $lines[5..($lines.Count - 1)] | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne "" }
$actions.Count   # 必须为 2866
```

附录 A 逐条状态的独立复算（直接解析附录 A 的 `| action id | 模块 | 状态 |` 行，不依赖清单重分组）：

```powershell
pwsh -File $env:TEMP\ds-coverage\recompute-coverage.ps1 -RepoPath .
```

复算输出（2026-12-07，B2/B6/B7/B8/B9-B12 合入并回填后复算；C-DIAG 20 条、C-REFACTOR 17 条转「不做（边界）」）：

```text
=== 附录 A 复算输出 ===
清单 action 总数: 2866
已实现: 501  部分: 0  未实现: 0  不做（边界）: 2365
状态数合计: 2866

模块                 条数    已实现     部分    未实现     不做
版本控制与本地历史         329      1      0      0    328
调试与运行             154      0      0      0    154
结果网格              128    128      0      0      0
控制台与 SQL 执行        39     36      0      0      3
内置文本编辑              8      0      0      0      8
平台通用编辑器动作        1084     21      0      0   1063
数据库结构浏览           154    137      0      0     17
搜索与导航             218    178      0      0     40
图表与图示             121      0      0      0    121
外部系统与构建           263      0      0      0    263
文档与富文本             77      0      0      0     77
终端                 57      0      0      0     57
AI 助手与会话          234      0      0      0    234

数据库域: 已实现 479 部分 0 条数 539 / 539
数据库域覆盖率: 88.9%
全量参考覆盖率: 17.5%
```

## 3. 已实现 / 部分明细表

仅列入有证据支撑的 action；“证据”列为 file:line 或确切菜单 / 命令文案；“功能编号”对应 `docs/archive/features.md` 的 F0x-n 条目，无对应编号记“—”。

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
| Console.TableResult.EnableAllAggregators | 全部列聚合 | ResultGridView.cs:280 EnableAllAggregators()；:1130 菜单“为全部列开启聚合”；自检 GRIDACT allAgg=1 | F05-303 |
| Console.TableResult.DisableAllAggregators | 关闭全部列聚合 | ResultGridView.cs:293 DisableAllAggregators()；:1133 菜单“关闭全部列聚合”；自检 GRIDACT allAgg=1 | F05-303 |
| Console.TableResult.CloseChart | 关闭图表 | ResultGridView.cs:305 CloseChart()；:1139 菜单“关闭图表”；GridChartWindow.cs:31 注册窗口；自检 GRIDACT closeChart=1 | F05-304 |
| Console.TableResult.CopyColumnName | 复制列名清单 | ResultGridView.cs:935 菜单“复制列名清单” | F05-281 |
| Console.TableResult.CopyQueryToClipboard | 复制结果查询 SQL | ShellWindow.cs:1897 菜单“复制结果查询” | F05-239 |
| Console.TableResult.CountRows | 统计行数 | ResultGridView.cs:911 菜单“统计行数”；F05-287 可取消 | F05-268 |
| Console.TableResult.EditFilterCriteria | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:42`；对话框 `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs:82`；外壳下推/回退 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:24`；WHERE 构造 `src/DataSurf.Core/Sql/GridQueryBuilder.cs:32`；`DS_UI_GRID5=1`；三库在线条件命中：PG `where="\"id\" = 1" row=alpha`；MySQL `` where="`id` = 1" row=alpha ``；MSSQL `where="[id] = 1" row=alpha`；定位不到表退回本地包含筛选 | — |
| Console.TableResult.EditMaximized.ToggleFormattedMode | JSON/XML 格式化 | CellTextWindow.cs:44 “格式化”按钮；:93 仅 JSON/XML | F05-272 |
| Console.TableResult.EditMaximized.ToggleSoftWrap | 最大化自动换行 | CellTextWindow.cs:40 “自动换行”开关 | F05-271 |
| Console.TableResult.EditOrdering | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:68`；对话框 `src/DataSurf.Desktop/Grid/Filtering/GridOrderingDialog.cs:89`；外壳下推/回退 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:57`；ORDER BY 构造 `src/DataSurf.Core/Sql/GridQueryBuilder.cs:40`；`DS_UI_GRID5=1` | — |
| Console.TableResult.EditValue | 编辑值 | ResultGridView.cs:831 菜单“编辑值” | F08 |
| Console.TableResult.ExportToClipboard | 导出结果 | ShellWindow.cs:1504 “导出结果”；ResultGridView.cs:994 “导出为…” | F06 |
| Console.TableResult.Find | 在结果中查找 | ShellWindow.cs:1844 菜单“在结果中查找…” | F05-237 |
| Console.TableResult.FindInGrid | 查找下一个 | ShellWindow.cs:9585 FindInGridAsync；docs/archive/features.md F05-238 | F05-238 |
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
| Console.TableResult.SaveLobAs | LOB 二进制另存 | docs/archive/features.md F05-254；LargeObjectWindow.cs:30 | F05-254 |
| Console.TableResult.SelectColumn | 复制当前列 | ResultGridView.cs:926 菜单“复制当前列（每行一个值）” | F05-276 |
| Console.TableResult.SelectRow | 复制当前行 | ResultGridView.cs:923 菜单“复制当前行（制表分隔）” | F05-276 |
| Console.TableResult.SetNull | 设为 NULL | ResultGridView.cs:832 菜单“设为 NULL” | F08 |
| Console.TableResult.ShowAllColumns | 显示全部列 | ResultGridView.cs:942 菜单“显示全部列” | F21 |
| Console.TableResult.ShowChart | 结果图表 | ShellWindow.cs:1847 菜单“图表视图…”；GridChartWindow.cs:21 | F05-252 |
| Console.TableResult.ShowInEditor | 在编辑器中打开单元格 | ResultGridView.cs:812 菜单“在编辑器中打开” | F05-257 |
| Console.TableResult.ShowQuery | 查看当前页 SQL | ShellWindow.cs:1898/1900 “显示结果查询…”InfoWindow“结果查询” | F05-284 |
| Console.TableResult.ShowQueryForResultSet | 查看结果集 SQL | ShellWindow.cs:1900 InfoWindow“结果查询” | F05-284 |
| Console.TableResult.ShowRecordView | 记录视图 | ShellWindow.cs:1846 菜单“记录视图…”；GridRecordWindow.cs:19 | F05-239 |
| Console.TableResult.Submit | 已实现（B2） | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.GridOps.cs:168`（提交按钮）；`src/DataSurf.Desktop/Shell/Grid/ShellWindow.ResultEdit.cs:634` `CommitEditsAsync`（逐行参数化 UPDATE `:729`；默认列/表达式赋值 `:677-727`）；`DS_UI_GRID5=1`；三库在线提交回查：`committed=1 readback=alpha-updated`（PG/MySQL/MSSQL 回读一致） | — |
| Console.TableResult.SwitchTo.ChartView | 切到图表视图 | GridChartWindow.cs:21 标题“图表视图” | F05-252 |
| Console.TableResult.ToggleRecordView | 记录视图开关 | ShellWindow.cs:1846；GridRecordWindow.cs:19 | F05-239 |
| Console.TableResult.Transpose | 转置视图 | ShellWindow.cs:1848 菜单“转置视图…”；GridTransposeWindow.cs:16 | F05-255 |
| Console.TableResult.UnpinAllColumns | 取消冻结 | ResultGridView.cs:899 “取消冻结”；ShellWindow.cs:2710 | F05-243 |
| Console.TableResult.ViewAsExtractor | 提取器视图 | ResultGridView.cs:968 菜单“以提取器查看…”；GridExtractorWindow.cs:22 | F05-274 |
| Console.TableResult.ViewAsTable | 表格视图 | ResultGridView 主结果视图 | F05 |
| Console.TableResult.ViewAsTreeTable | 树形表视图 | ResultGridView.cs:951 菜单“树形表视图…”；GridTreeWindow.cs:20 | F05-265 |
| Console.Execute | 执行整个脚本 | ShellWindow.cs:1919 菜单“执行整个脚本” | F04 |
| Console.History.Browse | 执行历史面板 | ShellWindow.cs:1770 “执行历史”；HistoryPanel.cs:34 | F33 |
| Console.History.Next | 历史下一条 | docs/archive/features.md 附录B F04-1969“查询历史上下条” | F04-1969 |
| Console.History.Previous | 历史上一条 | docs/archive/features.md 附录B F04-1970 | F04-1970 |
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
| DatabaseView.Alterations.TruncateTableAction | 已实现（B5a） | 7；`src/DataSurf.Desktop.SelfChecks/Schema/Windows/Struct2SelfCheck.cs:228`（`TruncateBeatAsync`）；`src/DataSurf.Abstractions/SqlDialect.cs:23`（`Truncate` 方言生成）；三库 `truncate=2→0`：插 2 行 → TRUNCATE → 行数归零；动作前确认口径由菜单层负责 | — |
| DatabaseView.CopyAction | 复制名称 | SchemaTree.cs:806 菜单“复制名称” | F03 |
| DatabaseView.CopyDdlAction | 复制 DDL | SchemaTree.cs:1662 菜单“复制 DDL” | F03-10 |
| DatabaseView.FilterAction | 结构树筛选 | ShellWindow.cs:2521 菜单“筛选…” | F03 |
| DatabaseView.HideSchemasAction | 隐藏此模式 | SchemaTree.cs:1402 菜单“隐藏此模式” | F03 |
| DatabaseView.PropertiesAction | 快速文档 | SchemaTree.cs:1742 菜单“快速文档”；QuickDocPanel.cs:10 | F42 |
| DatabaseView.QualifyIdentifierAction | 复制限定名 | SchemaTree.cs:1634 菜单“复制限定名” | F03-9 |
| DatabaseView.Refresh | 刷新结构树 | SchemaTree.cs:771 菜单“刷新” | F03 |
| DatabaseView.ShowDiff | 结构比较 | SchemaCompareWindow.cs:43 标题“比较结构” | F25 |
| sql.SelectCurrentStatement | 选中当前语句 | ShellWindow.cs:1693 菜单“选中当前语句” | F04 |
| ActivateServicesToolWindow | 已实现（B8） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Menus.cs:770`（菜单“数据源 / Services Alt+8”）；快捷键 `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:69-72`（Alt+8）；`src/DataSurf.Desktop/Shell/Chrome/ShellWindow.ToolWindows.B8.cs:34-53`；面板本体 `src/DataSurf.Desktop/Connections/Profiles/LinkedDataSourcePanel.cs:55`；`ToolWindowSelfCheck.cs:48-55`：services=1（窗口可见）、servicesReopen=1（`Close()` 后再次激活重新开窗）；导航回调落到已保存连接并切换会话 | — |
| ActivateStructureToolWindow | 已实现（B8） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Menus.cs:769`（菜单“结构树 Alt+7”）；快捷键 `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:65-68`（Alt+7）；`src/DataSurf.Desktop/Shell/Chrome/ShellWindow.ToolWindows.B8.cs:23-31`；树本体 `src/DataSurf.Desktop/Schema/Tree/SchemaTree.cs:186-204`（`FocusTree` / `FocusTreeAndReportForTest`）；`ToolWindowSelfCheck.cs:42-45`：structure=1（`SchemaTree.View` 可见）、structureFocus=1（先 `Window.Activate()` 再 `tree.… | — |
| FileStructurePopup | 文件大纲 | OutlinePanel.cs:41 “大纲”；ShellWindow.cs:1765 “文件大纲” | F43 |
| FindUsages | 查找用法 | Schema/Tree/SchemaTree.Menus.cs:735 菜单“查找用法”；本体 Workspace/Search/UsageResultsPanel.cs:64 Show、Core/Schema/UsageSearch.cs LoadAsync；自检 DS_UI_USAGE `USAGE results=1 groups=1 jump=1 preview=1 regroup=1 rerun=1` | F03-12 |
| ShowUsages | 用法结果面板：按被引用对象分组、折叠、命中高亮、上下文预览、双击/回车跳转 | Workspace/Search/UsageResultsPanel.cs:185 LoadAsync、:234 分组行、:286 命中行、:308 预览；Core/Schema/UsageResultModel.cs 分组/排序/过滤；自检 USAGE results=1 groups=1 preview=1 | F03-12 |
| UsageView.Rerun | 结果面板工具条“重新搜索”重跑查询 | Workspace/Search/UsageResultsPanel.cs:129 按钮、:98 RerunForTestAsync；自检 USAGE rerun=1 | F03-12 |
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
| Console.TableResult.ToggleFilters | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:28`；总开关 `src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs:17` `FiltersEnabled`（停用保留勾选值、不筛行）；`DS_UI_GRID5=1`；三库离线回读：`filterRow=0 filtersEnabled=0 visible=0 total=0`；与过滤行开关叠加生效 | — |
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
| GotoDatabaseObject | 跨 schema 检索表 / 视图 / 列 / 例程并打开 | ObjectSearchWindow.cs:48 ShowAsync、:187 ActivateCurrentAsync；ShellWindow.cs:1756 菜单“对象检索…\tCtrl+Alt+O” | F05-305 |
| Back | 对象导航后退 | NavigationHistory.cs:52 GoBack；ShellWindow.cs:1594 菜单“后退\tAlt+Left”、:9174 NavigateBack（先走 SharedObjectHistory，再回退编辑器光标历史） | F05-306 |
| Forward | 对象导航前进 | NavigationHistory.cs:65 GoForward；ShellWindow.cs:1595 菜单“前进\tAlt+Right”、:9195 NavigateForward | F05-307 |
| SearchEverywhereComponent | 对象 / 文档 / 命令过滤面板 | SearchPalette.cs:16；ShellWindow.cs:1751 菜单“搜索…\tCtrl+K”、:202 面板实例 | F05-308 |
| SearchEverywhere.CompleteCommand | Tab 把当前候选标题填回查询框继续过滤 | SearchPalette.cs:110 Tab 键、:118 CompleteSelection | F05-309 |
| DatabaseView.FullTextSearch | 跨对象全文检索：对象名 + 定义文本，三方言目录检索（含 sqlite_master） | SchemaFullTextWindow.cs:48；DefinitionSearch.cs:60；ShellWindow.Tree5b.cs:31 | F05-316 |
| Console.Open | 确保编辑器可见并落到当前查询页 | ConsoleActions.cs:16 OpenConsole；ShellWindow.cs:1526 菜单“打开控制台” | F05-310 |
| Jdbc.OpenConsole.New | 新建空白控制台页 | ConsoleActions.cs:28 OpenConsoleNew；ShellWindow.cs:1527 菜单“新建空控制台” | F05-311 |
| Jdbc.OpenConsole.New.Generate | 新页生成当前目标表的 SELECT | ConsoleActions.cs:31 OpenConsoleNewGenerate；ShellWindow.cs:1528 菜单“生成查询的新控制台” | F05-312 |
| Jdbc.OpenConsole.New.InPath | 按文件路径新建控制台并载入脚本 | ConsoleActions.cs:44 OpenConsoleInPath、:68 文件选择器；ShellWindow.cs:1529 菜单“从路径打开控制台…” | F05-313 |
| Console.Execute.Multiline | 优先执行选中块（可跨多行），无选中跑光标语句 | ConsoleActions.cs:114 ExecuteMultilineAsync；ShellWindow.cs:1959 菜单“执行选中/多行语句” | F05-314 |
| Console.Jdbc.Execute.2 | 光标语句绕过执行管道直跑并标注 | ConsoleActions.cs:122 ExecuteCaretPlainAsync；ShellWindow.cs:1960 菜单“执行光标语句（直跑）” | F05-315 |
| Console.Jdbc.Execute.3 | 只跑选中语句；无选中不回退整段脚本 | ConsoleActions.cs:172 ExecuteSelectionAsync；ShellWindow.cs:1961 菜单“执行选中语句” | F05-316 |
| Console.Jdbc.Execute.Snippet | 选中片段；无选中取当前行作为片段 | ConsoleActions.cs:185 ExecuteSnippetAsync；ShellWindow.cs:1962 菜单“执行片段” | F05-317 |
| Console.Jdbc.ExplainAnalyse.Raw | Analyze 计划取文本原文；方言不支持时提示不支持，不发错 SQL | ConsoleActions.cs:261 ExplainAnalyzeRawAsync；SqlDialect.cs:63 PostgreSQL 提供 analyze 原文，:22/:41/:55/:83/:102 其余方言返回 null；ShellWindow.cs:1966 菜单“执行计划（Analyze 原文）…” | F05-318 |
| Console.Jdbc.ExplainPlan.ShowMissing | 真实取计划，结果为空时标注缺失 | ConsoleActions.cs:301 ShowMissingPlanAsync；ShellWindow.cs:1967 菜单“执行计划缺失提示” | F05-319 |
| Console.Jdbc.BrowseHistory | 展开历史面板并回读条数 | ConsoleActions.cs:94 BrowseQueryHistory；ShellWindow.cs:1968 菜单“浏览查询历史…” | F05-320 |
| Console.Jdbc.WorkspaceHint | 把当前工作区上下文写进输出面板 | ConsoleActions.cs:102 ShowWorkspaceHint；ShellWindow.cs:1969 菜单“工作区上下文” | F05-321 |
| Console.Transaction.RevertAndRollback | 先放弃网格待提交改动，再回滚事务 | ConsoleActions.cs:346 RevertAndRollbackAsync；ShellWindow.cs:1982 菜单“放弃改动并回滚” | F05-322 |
| Console.DbmsOutput | 切到输出面板；空面板先放一行标记 | ConsoleViewActions.cs:21 ShowDbmsOutput；ShellWindow.cs:1833 菜单“DBMS 输出面板” | F05-323 |
| ConsoleView.ClearAll | 清空输出面板全部内容 | ConsoleViewActions.cs:31 ClearConsoleOutput；ShellWindow.cs:1834 菜单“清空输出” | F05-324 |
| ConsoleView.ShowAsJsonAction | 选中内容（或当前行）转 JSON 字符串字面量回填 | ConsoleViewActions.cs:38 ShowSelectionAsJson；ShellWindow.cs:1721 菜单“选中内容转 JSON” | F05-325 |
| ConsoleView.FoldLinesLikeThis | 折叠所有与当前行文本相同的连续行块 | ConsoleViewActions.cs:65 FoldLinesLikeThis；ShellWindow.cs:1722 菜单“折叠同类行” | F05-326 |
| Console.Toggle.Shorten.Tab.Titles | 切换超长页签标题是否截断为省略号 | ConsoleViewActions.cs:114 ToggleShortenTabTitles、:125 菜单项；ShellWindow.cs:1835 | F05-327 |
| Console.SplitLine | 部分：包装既有断行动作，无独立控制台语义 | ConsoleActions.cs:89 ConsoleSplitLine；ShellWindow.cs:1720 菜单“在光标处断行” | — |
| Console.File.Duplicate | 部分：包装既有页签复制，无独立控制台语义 | ConsoleActions.cs:86 DuplicateQueryDocument；ShellWindow.cs:1538 菜单“复制当前查询页” | — |
| Database.DdlEditor.Schema.CopyToClipboard | 复制 DDL 定义到剪贴板 | ObjectPanel.cs:108 “复制”按钮、:255 CopyDdlAsync | F05-328 |
| Database.DdlEditor.Schema.SaveToFile | DDL 另存为 .sql 文件 | ObjectPanel.cs:109 “另存为…”按钮、:266 SaveDdlAsync | F05-329 |
| Database.DdlEditor.Schema.OpenInConsole | DDL 打开到新查询页 | ObjectPanel.cs:110 “新标签页”按钮、:371 OpenInConsoleForTest、:166 OpenDdlRequested | F05-330 |
| Database.DdlEditor.ResetDdlOptions | 重置 DDL 选项回出厂值并恢复选项行可见 | ObjectPanel.cs:207 “重置选项”；DdlEditorOptions.cs:28 ResetToDefaults | F05-331 |
| Database.DdlEditor.HideDdlOptions | 隐藏选项行，保留当前选项值 | ObjectPanel.cs:212 “隐藏选项”；DdlEditorOptions.cs:38 HideOptions | F05-332 |
| Database.DdlEditor.ToggleDdlOptionsVisibility | 切换选项行可见性 | ObjectPanel.cs:217 “切换选项”；DdlEditorOptions.cs:41 ToggleOptionsVisibility | F05-333 |
| Database.JoinAcrossDataSources | 跨数据源联表入口；单数据源给提示，多数据源只提示限定口径 | SchemaTree.cs:1867 “跨数据源联表…”；DdlRestGuard.cs:14 Describe | F05-334 |
| DatabaseView.DropAction | 删除表 / 视图 / 序列（写保护门控走 _dropObject 回调） | SchemaTree.cs:1786 删除菜单项、:1790 _dropObject 回调 | F05-335 |
| DatabaseView.OpenFamilyAction | 列出引用当前表 / 视图的视图与外键，只读弹窗 | SchemaTree.cs:1863 “相关对象（家族）…”、:1864 ShowFamilyAsync；SchemaRestFamily.cs:13 LoadAsync | F05-336 |
| ToggleBookmarkA | 设置字母书签 A（按当前查询页存光标行） | Shell/Chrome/ShellWindow.Menus.cs:797 挂入 BuildBookmarkLetterMenu；Shell/Editor/ShellWindow.BookmarkLetters.cs:70 菜单定义、:79 设置项 Click、:29 SetBookmarkLetter；自检 NAVREST bookmarkA=1 | F05-337 |
| GotoBookmarkA | 跳到字母书签 A | Shell/Chrome/ShellWindow.Menus.cs:797 挂入 BuildBookmarkLetterMenu；Shell/Editor/ShellWindow.BookmarkLetters.cs:70 菜单定义、:83 跳转项 Click、:43 GoToBookmarkLetter；自检 NAVREST gotoA=1 | F05-338 |
| ToggleBookmarkB | 设置字母书签 B | Shell/Chrome/ShellWindow.Menus.cs:797 挂入 BuildBookmarkLetterMenu；Shell/Editor/ShellWindow.BookmarkLetters.cs:70 菜单定义、:79 设置项 Click、:29 SetBookmarkLetter；自检 NAVREST bookmarkB=1 | F05-339 |
| GotoBookmarkB | 跳到字母书签 B | Shell/Chrome/ShellWindow.Menus.cs:797 挂入 BuildBookmarkLetterMenu；Shell/Editor/ShellWindow.BookmarkLetters.cs:70 菜单定义、:83 跳转项 Click、:43 GoToBookmarkLetter；自检 NAVREST gotoB=1 | F05-340 |
| ToggleBookmarkWithMnemonic | 助记符书签选择窗，点字母把当前行记入该槽 | Shell/Chrome/ShellWindow.Menus.cs:135 菜单“助记符书签…”；Shell/Navigation/ShellWindow.NavRest.cs:9 ShowMnemonicBookmark；Shell/Editor/ShellWindow.BookmarkLetters.cs:29 SetBookmarkLetter、:98 AssignMnemonicForTest；Workspace/MnemonicBookmarkWindow.cs:17；自检 NAVREST mnemonic=1 | F05-341 |
| Switcher | 切换器浮层：候选取自打开页签与已加载对象，回车打开 | Shell/Chrome/ShellWindow.Menus.cs:138 菜单“切换器…”；Shell/Chrome/ShellWindow.Switcher.cs:11 OpenSwitcher；Workspace/SwitcherOverlay.cs:73 Open；自检 NAVREST switcher=1 | F05-342 |
| SwitcherForward | 切换器候选后移 | Shell/Chrome/ShellWindow.Menus.cs:139 菜单“切换器下一个”；Shell/Chrome/ShellWindow.Switcher.cs:27 SwitcherForward；Workspace/SwitcherOverlay.cs:86 Move；自检 NAVREST switcherFwd=1 | F05-343 |
| SwitcherBackward | 切换器候选前移 | Shell/Chrome/ShellWindow.Menus.cs:140 菜单“切换器上一个”；Shell/Chrome/ShellWindow.Switcher.cs:29 SwitcherBackward；Workspace/SwitcherOverlay.cs:86 Move；自检 NAVREST switcherBack=1 | F05-344 |
| SearchEverywhere.NavigateToNextGroup | 面板候选跳到下一分组首项 | Shell/Chrome/ShellWindow.Menus.cs:141 菜单“下一候选分组”；Shell/Navigation/ShellWindow.NavRest.cs:78 SearchMoveToGroup；Workspace/SearchPalette.cs:78 MoveToGroup；自检 NAVREST paletteNextGroup=1 | F05-345 |
| SearchEverywhere.NavigateToPrevGroup | 面板候选跳到上一分组首项 | Shell/Chrome/ShellWindow.Menus.cs:142 菜单“上一候选分组”；Shell/Navigation/ShellWindow.NavRest.cs:78 SearchMoveToGroup；Workspace/SearchPalette.cs:78 MoveToGroup；自检 NAVREST palettePrevGroup=1 | F05-346 |
| SearchEverywhere.NextTab | 面板类型标签页向后循环 | Shell/Chrome/ShellWindow.Menus.cs:143 菜单“候选下一标签页”；Shell/Navigation/ShellWindow.NavRest.cs:80 SearchCycleTab；Workspace/SearchPalette.cs:90 CycleTab；自检 NAVREST paletteTabNext=1 | F05-347 |
| SearchEverywhere.PrevTab | 面板类型标签页向前循环 | Shell/Chrome/ShellWindow.Menus.cs:144 菜单“候选上一标签页”；Shell/Navigation/ShellWindow.NavRest.cs:80 SearchCycleTab；Workspace/SearchPalette.cs:90 CycleTab；自检 NAVREST paletteTabPrev=1 | F05-348 |
| BookmarksView.ShowPreview | 书签列表定位预览到编辑器对应行 | Workspace/Bookmarks/BookmarksListView.cs:45 “定位预览”按钮、:99 PreviewSelected；Shell/Navigation/ShellWindow.NavRest.cs:41 PreviewRequested、:46 GoToBookmarkLine；自检 NAVREST bmvPreview=1 | F05-349 |
| BookmarksView.MoveUp | 书签列表选中项上移 | Workspace/Bookmarks/BookmarksListView.cs:47 “上移”按钮、:110 MoveSelected；自检 NAVREST bmvMoveUp=1 | F05-350 |
| BookmarksView.MoveDown | 书签列表选中项下移 | Workspace/Bookmarks/BookmarksListView.cs:49 “下移”按钮、:110 MoveSelected；自检 NAVREST bmvMoveDown=1 | F05-351 |
| BookmarksView.SortGroupBookmarks | 书签列表按行号排序 | Workspace/Bookmarks/BookmarksListView.cs:51 “按行号排序”按钮、:129 SortByLine；自检 NAVREST bmvSort=1 | F05-352 |
| BookmarksView.Delete | 删除列表中选中书签 | Workspace/Bookmarks/BookmarksListView.cs:53 “删除选中”按钮、:135 DeleteSelected；Shell/Navigation/ShellWindow.NavRest.cs:42 DeleteRequested、:54 RemoveBookmarkLine；自检 NAVREST bmvDelete=1 | F05-353 |
| DatabaseView.UnqualifyIdentifierAction | 复制对象未限定名（不带 schema 前缀） | Schema/Tree/SchemaTree.Menus.cs:529 “复制未限定名”、:530 复制 reference.Name；自检 TREEREST unqualify=1 | F05-354 |
| DatabaseView.OpenDdlInConsole | 对象 DDL 装配后放入新查询页 | Schema/Tree/SchemaTree.Menus.cs:707 “在控制台打开 DDL”；Schema/Tree/SchemaTree.Actions.cs:44 OpenDdlInConsoleAsync；自检 TREEREST openddl=1 | F05-355 |
| DDL.Editor.Regenerate | DDL 面板清缓存后重读服务器定义 | Schema/Editor/Panels/ObjectPanel.cs:115 “重新生成”按钮、:379 RegenerateDdlAsync；自检 TREEREST regen=1 | F05-356 |
| DatabaseView.RefreshFragment | 对象级刷新：重读该对象列元数据 | Schema/Tree/SchemaTree.Menus.cs:649 “刷新此对象”；Schema/Tree/SchemaTree.Expand.cs:176 RefreshObjectFragmentAsync；自检 TREEREST fragment=1 | F05-357 |
| ActivateBookmarksToolWindow | 工具窗“书签列表”入口，复用既有书签列表窗 | Shell/Chrome/ShellWindow.Menus.cs:717 菜单“书签列表”；Shell/Chrome/ShellWindow.ToolWindows.cs:29 ActivateBookmarksList；自检 NAVREST toolBookmarks=1 | F05-358 |
| ActivateFindToolWindow | 工具窗“查找栏”入口，复用既有查找栏 | Shell/Chrome/ShellWindow.Menus.cs:718 菜单“查找栏”；Shell/Chrome/ShellWindow.ToolWindows.cs:31 ActivateFindBar；自检 NAVREST toolFind=1 | F05-359 |
| ActivateProjectToolWindow | 已实现（B8） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Menus.cs:768`（菜单“项目视图 Alt+1”）；快捷键 `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:61-64`（Alt+1）；`src/DataSurf.Desktop/Shell/Chrome/ShellWindow.ToolWindows.B8.cs:20`（委托既有 `ActivateProjectView`）；面板本体 `src/DataSurf.Desktop/Workspace/ProjectView/ProjectViewPanel.cs:91`；`ToolWindowSelfCheck.cs:32-39`：project=1（面板 `IsOpen`）、projectFocus=1（焦点落在过滤框 TextBox）、projectReopen=1（HidePanel 后再次激活重新出现） | — |
| ActivateRunToolWindow | 已实现（B8） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Menus.cs:771`（菜单“运行 / 结果 Alt+0”）；快捷键 `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:73-76`（Alt+0）；`src/DataSurf.Desktop/Shell/Chrome/ShellWindow.ToolWindows.B8.cs:57-69`；网格聚焦 `src/DataSurf.Desktop/Grid/View/ResultGridView.cs:194`（`FocusGrid`）；`ToolWindowSelfCheck.cs:58-60`：run=1（结果面板展开可见，焦点交给当前结果网格 DataGrid）；折叠态先 `ToggleResultCollapsed()` 展开 | — |
| ActivateProblemsViewToolWindow | 已实现（B8） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Menus.cs:772`（菜单“问题列表 Alt+6”）；快捷键 `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:77-80`（Alt+6）；`src/DataSurf.Desktop/Shell/Chrome/ShellWindow.ToolWindows.B8.cs:73-83`；列表窗本体 `src/DataSurf.Desktop/Shell/Windows/ProblemsListView.cs:31`；`ToolWindowSelfCheck.cs:64-71`：problems=1（窗口可见）、problemsCount=1（列表条数 = 覆盖层 `CurrentDiagnostics` 条数）、problemsJump=1（双击第一条跳回编辑器对应行；行号由 `Document.GetLineBy… | — |
| DatabaseView.DataSourceCopyAction | 复制数据源摘要（口令段先抹掉再上剪贴板） | Schema/Tree/SchemaTree.Menus.cs:137 菜单“复制数据源摘要”；Schema/Tree/SchemaTree.ObjectActions.cs:13 BuildConnectionSummary；自检 TREEOPS copyconn=1 | F05-360 |
| DatabaseView.FillCache | 预取容器对象元数据计数 | Schema/Tree/SchemaTree.Menus.cs:283 菜单“预取对象元数据”；Schema/Tree/SchemaTree.ObjectActions.cs:51 PrefetchContainerAsync；自检 TREEOPS fillcache=1 | F05-361 |
| DatabaseView.ForceUnloadModel | 丢弃树已加载子节点缓存，不重连 | Schema/Tree/SchemaTree.Menus.cs:287 菜单“丢弃已加载缓存”；Schema/Tree/SchemaTree.ObjectActions.cs:71 DiscardLoadedCache；自检 TREEOPS unload=1 | F05-362 |
| Jdbc.OpenEditor.Console | 对象查询语句送入新控制台页 | Schema/Tree/SchemaTree.Menus.cs:728 菜单“在控制台打开查询”；Schema/Tree/SchemaTree.ObjectActions.cs:78 OpenObjectQueryInConsole；自检 TREEOPS openconsole=1 | F05-363 |
| BookmarksView.Create | 当前行新建普通书签 | Shell/Chrome/ShellWindow.Menus.cs:137 菜单“新建书签”；Shell/Navigation/ShellWindow.NavRest.cs:153 CreateBookmarkOnCaret；自检 NAVP2 bmvCreate=1 | F05-364 |
| AddAnotherBookmark | 依次占用下一个空闲编号槽，满槽回退字母槽 | Shell/Chrome/ShellWindow.Menus.cs:138 菜单“分配下一个书签槽”；Shell/Navigation/ShellWindow.NavRest.cs:169 AddAnotherBookmarkSlot；自检 NAVP2 bmvAnother=1 | F05-365 |
| BookmarkOpenTabs | 收藏全部打开查询页签 | Shell/Chrome/ShellWindow.Menus.cs:139 菜单“收藏全部打开页签”；Shell/Navigation/ShellWindow.NavRest.cs:202 BookmarkOpenTabs；自检 NAVP2 bmvOpenTabs=1 | F05-366 |
| BookmarksView.Rename | 书签选中项重命名 | Workspace/Bookmarks/BookmarksListView.cs:90 “重命名”按钮、:64 RenameRequested、:215 RenameSelected、:226 ApplyRename；自检 NAVP2 bmvRename=1 | F05-367 |
| BookmarksView.OpenInPreviewTab | 打开选中书签到对应页签与行 | Workspace/Bookmarks/BookmarksListView.cs:88 “打开”按钮、:67 OpenRequested、:204 OpenSelected；自检 NAVP2 bmvOpen=1 | F05-368 |
| BookmarksView.AskBeforeDeletingLists | 删除前确认开关 | Shell/Chrome/ShellWindow.Menus.cs:728 CheckItem“删除前确认”；Workspace/Bookmarks/BookmarksListView.cs:19 AskBeforeDelete、:101 列表内开关；自检 NAVP2 bmvAskDelete=1 | F05-369 |
| BookmarksView.AutoscrollToSource | 选中条目定位到源行 | Shell/Chrome/ShellWindow.Menus.cs:731 CheckItem“定位到源”；Workspace/Bookmarks/BookmarksListView.cs:22 AutoscrollToSource、:102 开关；自检 NAVP2 bmvToSource=1 | F05-370 |
| BookmarksView.AutoscrollFromSource | 编辑器光标行回写列表选中 | Shell/Chrome/ShellWindow.Menus.cs:734 CheckItem“从源回写选中”；Workspace/Bookmarks/BookmarksListView.cs:25 AutoscrollFromSource、:103 开关；自检 NAVP2 bmvFromSource=1 | F05-371 |
| BookmarksView.GroupLineBookmarks | 同一行书签按行分组展示 | Shell/Chrome/ShellWindow.Menus.cs:737 CheckItem“按行分组”；Workspace/Bookmarks/BookmarksListView.cs:28 GroupByLine、:104 开关、:173 GroupedForTest；自检 NAVP2 bmvGroup=1 | F05-372 |
| SwitcherIterateItems | 切换器迭代到下一项并直接激活 | Shell/Chrome/ShellWindow.Menus.cs:145 菜单“循环选择下一项”；Shell/Navigation/ShellWindow.NavRest.cs:218 SwitcherIterate；Workspace/SwitcherOverlay.cs:120 ActivateNext；自检 NAVP2 switcherIterate=1 | F05-373 |
| SwitcherRecentEditedChangedToggleCheckBox | 切换器仅显示有未保存修改的页签 | Shell/Chrome/ShellWindow.Menus.cs:146 CheckItem“仅显示修改页”；Shell/Navigation/ShellWindow.NavRest.cs:221 ToggleSwitcherChangedOnly；Workspace/SwitcherOverlay.cs:62 ChangedOnly；自检 NAVP2 switcherChanged=1 | F05-374 |
| SearchEverywhereNewToolbarAction | 全局搜索工具条入口（同一命令面板浮层） | Shell/Chrome/ShellWindow.Menus.cs:151 菜单“全局搜索工具条”；Shell/Navigation/ShellWindow.NavRest.cs:229 OpenSearchEverywhereToolbar；自检 NAVP2 searchToolbar=1 | F05-375 |
| FindUsagesInFile | 文件内当前单词/选中文本全部匹配列表 | Shell/Chrome/ShellWindow.Menus.cs:152 菜单“文件内查找用法”；Shell/Navigation/ShellWindow.NavRest.cs:232 ShowOccurrencesInFile、:243 PrepareOccurrenceWindow；Workspace/Search/OccurrenceFinder.cs:17 FindOffsets；Workspace/Search/OccurrenceListWindow.cs；自检 NAVP2 occurrences=1 | F05-376 |
| Console.TableResult.Copy.Csv.Settings | CSV 导出/复制设置面板 | Grid/View/ResultGridView.Interaction.cs:326 菜单“CSV 导出设置…”；Grid/Export/CsvExportOptionsWindow.cs:11、:60；Grid/Export/ResultGridView.CsvOptions.cs:10 CsvOptions；自检 GRIDP2 csvPersist=1 | F05-377 |
| Console.TableResult.Csv.SetFirstRowIsHeader | CSV 首行作为表头开关 | Grid/View/ResultGridView.Interaction.cs:337 菜单“CSV 含表头”、:340 SaveCsvOptions；Grid/CsvExportOptions.cs:12 IncludeHeader；自检 GRIDP2 csvHeader=1 | F05-378 |
| Console.TableResult.ChangeColumnLanguage | 列语言标记 | Grid/View/ResultGridView.Interaction.cs:516 列语言菜单；Grid/Columns/ResultGridView.ColumnMarkers.cs:17 SetColumnLanguage；自检 GRIDP2 language=1 | F05-379 |
| Console.TableResult.ChangeCellEditorFileEncoding | 列编码标记 | Grid/View/ResultGridView.Interaction.cs:531 列编码菜单；Grid/Columns/ResultGridView.ColumnMarkers.cs:32 SetColumnEncoding；自检 GRIDP2 encoding=1 | F05-380 |
| Console.TableResult.CloneColumn | 定格克隆列快照 | Grid/View/ResultGridView.Interaction.cs:509 菜单“克隆此列”；Grid/Columns/ResultGridView.CloneColumns.cs:17 CloneCurrentColumn；自检 GRIDP2 clone=1 | F05-381 |
| Console.TableResult.DeleteColumns | 删除选中克隆列 | Grid/View/ResultGridView.Interaction.cs:512 菜单“删除克隆列”；Grid/Columns/ResultGridView.CloneColumns.cs:38 RemoveCurrentCloneColumn；自检 GRIDP2 cloneRemove=1 | F05-382 |
| Console.TableResult.ColumnsList.PinUpToHere | 固定到此列 | Grid/View/ResultGridView.Interaction.cs:575 菜单“冻结到当前列”；Grid/Columns/GridColumnsWindow.cs:99 “固定到此列”；Grid/View/ResultGridView.Columns.cs:215 FreezeThroughCurrent、:235 FreezeThroughColumn | F05-383 |
| Console.TableResult.UnpinColumns | 取消冻结 / 取消全部固定 | Grid/View/ResultGridView.Interaction.cs:578 菜单“取消冻结”、:580 “取消全部固定”；Grid/View/ResultGridView.Columns.cs:228 UnfreezeColumns、:388 UnpinAllColumns；与本地筛选共用 pin flag | F05-384 |
| Console.TableResult.ColumnLocalFilterToggle | 本地筛选启用/停用开关 | Grid/View/ResultGridView.Interaction.cs:412 菜单“启用/停用本地筛选”；Grid/Filtering/ResultGridView.Filter.cs:17 FiltersEnabled；与取消固定共用 pin flag | F05-385 |
| Console.TableResult.SetDefault.Fallback | 单元格置为列默认值（DML 预览 col = DEFAULT） | Grid/View/ResultGridView.Interaction.cs:487 菜单“设为 DEFAULT”；Grid/View/ResultGridView.cs:27 DefaultCellValue.Instance；便携结果集无主键，MySQL / SQL Server 预览不出 DEFAULT 子句，该两库默认值 flag 实测 0 | F05-386 |
| Console.TableResult.ShowPaginationAction | 分页状态入口 | Grid/View/ResultGridView.Interaction.cs:604 菜单“分页状态”；Grid/View/ResultGridView.Paging.cs:123 PageStatus | F05-387 |
| Console.TableResult.CopyQueryToConsole | 结果查询回送控制台（不执行） | Grid/View/ResultGridView.Interaction.cs:457 菜单“发送查询到控制台（不执行）”；Grid/View/ResultGridView.QuerySource.cs:37 CopyQueryToConsoleAsync；自检 GRIDP2 queryToConsole=1 | F05-388 |
| Console.TableResult.ShowQueryForResultSet.Copy | 复制结果集来源查询 | Grid/View/ResultGridView.Interaction.cs:454 菜单“复制结果查询”；Grid/View/ResultGridView.QuerySource.cs:56 CopyResultSetQueryAsync | F05-389 |
| Console.TableResult.Header.ChangeColumnLanguage | 表头列名后缀展示语言标记 | Grid/View/ResultGridView.Rendering.cs:85 MarkerSuffix；Grid/Columns/ResultGridView.ColumnMarkers.cs:47 MarkerSuffix、:17 SetColumnLanguage | F05-390 |
| DatabaseView.Alterations.RecompileAction | 例程重编译：SQL Server 走 `exec sp_recompile`；PG/MySQL 目录不支持，如实提示 | Schema/Tree/SchemaTree.DdlMenus.cs:42 菜单“重新编译”；Schema/Tree/SchemaTree.Ddl.cs:139 RecompileRoutineAsync、:150 `exec sp_recompile` | F05-391 |
| DatabaseView.Alterations.RefreshMatViewAction | 刷新物化视图：PG 走 `refresh materialized view`；其余方言不支持，如实提示 | Schema/Tree/SchemaTree.DdlMenus.cs:50 菜单“刷新物化视图”；Schema/Tree/SchemaTree.Ddl.cs:160 RefreshMatViewAsync、:171 `refresh materialized view` | F05-392 |
| DatabaseView.Ddl.AlterObject | 已实现（B5a） | 6；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:26`（模板钩子同区）；`src/DataSurf.Core/Schema/Ddl/AlterationService.cs:47`（`AddConstraint`）；回读 `:103`；PG `constraint=1 dropped=True`；MySQL `constraint=1 dropped=False`（CHECK 目录命名/摘除口径差异，清理不判失败）；MSSQL `probe=[ds_b5_check] schema=dbo`，约束真实落库并目录回读；`alterobj=1` | — |
| —（无对应附录 id） | 对象 DDL 定义预览：表/视图/例程/索引取服务器原文只读展示；PG 走 `pg_get_viewdef` / `pg_get_functiondef` / `pg_get_indexdef`，MySQL 走 `SHOW CREATE TABLE` / `show create function|procedure`，SQL Server 走 `OBJECT_DEFINITION` / `syscomments` | Schema/Tree/SchemaTree.DdlMenus.cs:26；Schema/Tree/SchemaTree.Ddl.cs:14；Core/Schema/Model/SchemaDefinition.cs:65、:117、:127、:138、:145；自检 DDLOPS PG `ddl_view=1 ddl_routine=1 ddl_index=1 ddl_table=1`，MySQL/MSSQL `ddl_routine=1 ddl_table=1`（探针库无视图/索引对象，`ddl_view=0`、`ddl_index=0` 不是路径失败） | 无对应附录 id，不计入分母 |
| —（无对应附录 id） | 依赖关系弹窗：引用者/被引用对象来自系统目录；PG 走 `pg_depend` / `pg_rewrite` / `pg_proc`，SQL Server 走 `sys.sql_expression_dependencies`，MySQL 走 `information_schema.key_column_usage` 外键；目录不覆盖返回空集并给如实说明 | Schema/Tree/SchemaTree.DdlMenus.cs:30；Schema/Tree/SchemaTree.Ddl.cs:54；Core/Schema/Dependency/SchemaDependencies.cs:28、:144、:164、:186、:196、:205；Schema/Dependency/DefinitionDependencyPopup.cs:19；自检 DDLOPS 三库 `deps=1` | 无对应附录 id，不计入分母 |
| —（无对应附录 id） | 同库同类型 DDL 比较：两段定义行级 LCS Diff，相同/左独有/右独有分别着色；只同库同类型两两对比，不跨库 | Schema/Tree/SchemaTree.DdlMenus.cs:34；Schema/Tree/SchemaTree.Ddl.cs:81；Core/Schema/Diff/SchemaDdlDiff.cs:18 Compare；Schema/Ddl/DiffView.cs:14；Schema/Ddl/DdlPreviewWindow.cs:93 ForDiff | 无对应附录 id，不计入分母 |
| EditBookmark | 已实现（B3） | `src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:208`（菜单「编辑当前行书签…」）；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:93`（`EditBookmark`，描述回写存储、列表与边栏标记）；`bookmark edit=desc=1` | — |
| Console.TableResult.ToggleFilterComponent | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:35`；可见性 `src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs:39` `FilterRowVisible`（表头漏斗联动 `:50`）；`DS_UI_GRID5=1`；三库离线回读：`filterRow=0 filtersEnabled=0 visible=0 total=0`；隐藏只收起入口，不清已存筛选 | — |
| Console.TableResult.SwitchTo.TableView | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:138` `SwitchToTableView`；事件 `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:19`；外壳双向切换面板 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:106` `ToggleRecordViewPanel`；`DS_UI_GRID5=1` | — |
| Console.TableResult.NavigateAction | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:147` `NavigateToDefinition`；事件 `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:22`；外壳定位 DDL `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:20` → `src/DataSurf.Desktop/Shell/Grid/ShellWindow.ResultEdit.cs:940` `ShowResultGridDdlAsync`；`DS_UI_GRID5=1` | — |
| Console.TableResult.SetNull.Fallback | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:162`（Ctrl+0 键钩 `:188`）；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:162-181` `SetNullFallback`（不可编辑/未选中返回确定 `false`，`SetCellValue(row,column,null)` `:178`）；`DS_UI_GRID5=1`；三库离线：`setNullFallback=0`（无选中可编辑格，确定回退不假成功）；选中格后置 NULL 进待提交 | — |
| Console.TableResult.ShowDumpDialogAction | 已实现（B2） | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Grid4.cs:10` `OpenGridDumpAsync`；语句生成 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Grid4.cs:28`；`src/DataSurf.Desktop/Grid/Actions/GridDumpDialog.cs`；方言字面量复用 `CopyAsSql` 规则；`DS_UI_GRID5=1`；三库在线 Dump 方言：PG `'\xdead'::bytea`；MySQL `X'DEAD'`；MSSQL `0xDEAD`；单引号转义 `'O''Brien'` 三库一致 | — |
| Console.TableResult.ChangeCellEditorLanguage | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:96`（菜单 `:225-227`）；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:96-115`；标记存取 `src/DataSurf.Desktop/Grid/Columns/ResultGridView.ColumnMarkers.cs:17`；`DS_UI_GRID5=1`；离线无选中列回退 text（`language=text`）；sql/text/json 归一化与列标记存取由 `GridP3Tests` 覆盖 | — |
| Console.TableResult.EditValueMaximized | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:126`；事件 `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:16`；外壳打开查看器 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:18` → `ShowCurrentCell`；`DS_UI_GRID5=1` | — |
| Console.TableResult.Copy.Csv.Settings.ForExport | 已实现（B2） | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Results.cs:65`；选项落地 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Results.cs:68-76`；文本拼接 `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:292`；编码解析 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:135`；`DS_UI_GRID5=1`；三库 CSV beat 一致：`delimiter=; quote=' bom=0 bytes=30 text='x;y';'it''s'\r\n`（分隔符/引号/表头/换行/NULL 占位/编码落字节；UTF-16 Preamble 由单测断言） | — |
| DatabaseView.Tools.SubmitChanges | 已实现（B1） | `src/DataSurf.Desktop/Workspace/Changeset/ChangesetPanel.cs:64`（提交按钮）→ 回调接线 `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:121`；`src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:23` `SubmitPendingAsync`；表数据页提交链路 `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.Editing.cs:264` `CommitAsync` / `:344` `DebugCommitAsync`；UPDATE 计划 `src/DataSurf.Core/Editing/UpdatePlanner.cs:20`；`DS_UI_B1=1`；PG/MySQL/MSSQL：`SUBMIT before=b1-origi… | — |
| ToggleBookmarkE | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:19`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark E=4:5 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkZ | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:40`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark Z=1:6 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkV | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:36`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark V=3:2 toggle=1 goto=1 ok=1` | — |
| Console.TableResult.EditMaximized.ToggleSqlExpressionMode | 已实现（B2） | `src/DataSurf.Desktop/Grid/Editing/CellTextWindow.cs:83`（查看器按钮钩）；网格态 `src/DataSurf.Desktop/Grid/Editing/ResultGridView.SqlExpression.cs:98` `ToggleExpressionMode`（`ExpressionMode` `:66`）；查看器联动 `src/DataSurf.Desktop/Grid/Editing/CellTextWindow.cs:218`；`DS_UI_GRID5=1`；三库离线：`maximized=layout=right hideDeleted=0 rows=0 expr=1`；表达式模式开启时正文只读切换、提交按 `SqlExpressionCellValue` | — |
| GotoBookmark0 | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:16`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark 0=1:2 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkP | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:30`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark P=3:6 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkX | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:38`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark X=5:4 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkD | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:18`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark D=3:4 toggle=1 goto=1 ok=1` | — |
| sql.SelectInDatabaseView | 已实现（B5a） | 5；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:34`；`src/DataSurf.Core/Sql/TableReferenceExtractor.cs:32`（`Extract`）；三库 `locate=1`：解析 SELECT/JOIN 表名并在已加载对象中定位匹配；限定名 `schema.table` 与别名均可解析 | — |
| ToggleBookmark0 | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:16`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark 0=1:2 toggle=1 goto=1 ok=1` | — |
| Sql.EditParameter | 已实现（B5a） | 4；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:45`；`src/DataSurf.Core/Actions/ParameterEditModel.cs:15`；三库 `param=1`：识别 `$1`/`?`/`@p0` 三类占位符；绑定计数 PG `0/0`、MySQL `1/3`、MSSQL `1/3`，改值后执行结果随值变化 | — |
| ToggleBookmarkZ | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:40`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark Z=1:6 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkE | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:19`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark E=4:5 toggle=1 goto=1 ok=1` | — |
| UsageFiltering.Comments | 已实现（B4） | `src/DataSurf.Desktop/Workspace/Search/UsageResultsPanel.cs:220`（注释复选框）；自检 `src/DataSurf.Desktop.SelfChecks/Workspace/UsageSelfCheck.cs:81`；注释判定 `src/DataSurf.Core/Schema/Usage/UsageClassifier.cs:37,45`；过滤谓词 `src/DataSurf.Desktop/Workspace/Search/UsageResultModel.cs:279`；`DS_UI_USAGE2=1`；PG `catComments=0`，关闭注释后可见 1→1（空注释集无减少）；单测 `CommentsFilterTogglesCommentHits`：2→1，开关双向生效 | — |
| ActivateAIAssistantToolWindow | 不做： | 7 | — |
| GotoBookmarkR | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:32`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark R=5:3 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkY | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:39`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark Y=6:5 toggle=1 goto=1 ok=1` | — |
| DatabaseView.SqlGenerator | 已实现（B5a） | 9；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:26`（`Struct2TemplatesAsync`）；`src/DataSurf.Core/Schema/Ddl/SqlScriptTemplates.cs:13`（`All`）；三库 `sqlgen=1`：按当前对象与方言出 SELECT/INSERT/UPDATE/DELETE 四类模板原文，引号随方言（PG `"`、MySQL 反引号、MSSQL `[]`），可直接执行 | — |
| UsageGrouping.UsageType | 已实现（B4） | `UsageResultsPanel.cs:48`（“按用法类型”）；自检 `UsageSelfCheck.cs:96`；层级键 `UsageTree.cs:110,141`（注释引用 / 导入声明 / 读访问 / 写访问 / 普通引用）；`DS_UI_USAGE2=1`；PG `typeGroups=1`；单测 `UsageTypeGroupingSeparatesCommentReadWrite`：注释 / 写 / 读三类各自成组 | — |
| ToggleBookmarkM | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:27`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark M=6:3 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkJ | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:24`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark J=3:5 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkO | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:29`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark O=2:5 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkF | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:20`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark F=5:6 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkV | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:36`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark V=3:2 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkL | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:26`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark L=5:2 toggle=1 goto=1 ok=1` | — |
| ActivateUnitTestsToolWindow | 不做： | 12 | — |
| ToggleBookmarkU | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:35`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark U=2:6 toggle=1 goto=1 ok=1` | — |
| DataSource.History.Restore.Missing | 已实现（B1） | `src/DataSurf.Desktop/Workspace/History/DataSourceHistoryPanel.cs:79`（还原缺失/已删对象到新页）；缺失识别 `:136`；当前文档按钮禁用 `:211`；缺失兜底路由 `:235`-`:253`；`src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:144` `RestoreHistoryAsNewAsync`；`DS_UI_B1=1`；PG/MySQL/MSSQL：`RESTORE_MISSING versions=1 missing=True currentEnabled=False newEnabled=True path=new tabs=4->5 title=历史还原 · history connected=True overCurrent=0`。快照对应的源文件删除后，当前文档还原按钮禁用，仅新页签路径可用；还… | — |
| UsageView.ShowRecentFindUsages | 已实现（B4） | “最近查找”按钮 `UsageResultsPanel.cs:229`；最近列表窗 `UsageResultsPanel.cs:417`（ShowRecent，点条目经 `LoadAsync` 恢复结果集）；记录与读取 `UsageResultModel.cs:212`（RecordRecent）、`UsageResultModel.cs:122`（Recent）；`DS_UI_USAGE2=1`；PG `recent=1`（记录 `public.demo_customer`，含目标 / 时间 / 命中数）；MySQL / SQL Server 空集 `recent=1`；单测 `RecentRecordsTargetAndCount` 断言条目与命中数 | — |
| ToggleBookmarkI | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:23`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark I=2:4 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkJ | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:24`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark J=3:5 toggle=1 goto=1 ok=1` | — |
| UsageView.Exclude | 已实现（B4） | 右键菜单 `UsageResultsPanel.cs:402`（ShowResultMenu，菜单项 408）；测试钩子 `UsageResultsPanel.cs:149`；排除子树记账 `UsageResultModel.cs:164`（ExcludeNode，整棵子树叶子键入排除集）；`DS_UI_USAGE2=1`；PG 排除首命中后可见 1→0（`exclude=0`），分组计数随之下降 | — |
| sql.ExtractNamedQueryAction | 已实现（B5a） | 13；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:48`（`Struct2SaveNamedQuery`）；`src/DataSurf.Core/Actions/NamedQueryStore.cs:17`（JSON 落盘/列表）；三库 `namedq=1`：命名查询写入用户库后回读列表可见（`B5 自检查询`）；NativeAOT 下 `JsonDocument` 读取，不反射装配 | — |
| UsageGrouping.ShortFilePath | 已实现（B4） | `UsageResultsPanel.cs:49`（“短文件名”）；标签键 `UsageTree.cs:111,127`（标签只取对象短名，不带 schema 全路径）；`DS_UI_USAGE2=1` | — |
| GotoBookmarkQ | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:31`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark Q=4:2 toggle=1 goto=1 ok=1` | — |
| Console.TableResult.EditMaximized.MoveToRight | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:233`；`src/DataSurf.Desktop/Grid/View/ResultGridView.Maximized.cs:41` `MoveLayoutRight`（事件 `:22`）；`DS_UI_GRID5=1` | — |
| GotoBookmarkC | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:17`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark C=2:3 toggle=1 goto=1 ok=1` | — |
| Jdbc.OpenEditor.DDL | 已实现（B5a） | 11；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:19`（`Struct2OpenDdlInTab`）；`src/DataSurf.Abstractions/IDbSession.cs:93`（`GetObjectDefinitionAsync`）；PG DDL `68 chars`；MySQL `299 chars`；MSSQL `226 chars`；`openddl=1`，DDL 页签内容与库内定义一致 | — |
| ActivateCommitToolWindow | 不做： | 8 | — |
| Console.TableResult.DeleteRows | 已实现（B2） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.cs:505`（事件接线）；`src/DataSurf.Desktop/Shell/Grid/ShellWindow.ResultEdit.cs:863` `DeleteSelectedResultRowsAsync`；无主键守卫 `:882-887`；按主键 DELETE `:921`；`DS_UI_GRID5=1`；三库在线：按行删除后 `remaining=1`；无主键表 `remaining=1 guarded=1`——不发 DELETE、不假成功（PG/MySQL/MSSQL 一致） | — |
| GotoBookmarkD | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:18`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark D=3:4 toggle=1 goto=1 ok=1` | — |
| ActivateHierarchyToolWindow | 已实现（B8） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Menus.cs:773`（菜单“层次视图”，无默认快捷键）；`src/DataSurf.Desktop/Shell/Chrome/ShellWindow.ToolWindows.B8.cs:87-108`（激活入口）、`111-156`（目录查询回落解析）、`158-167`（开窗）；窗口本体 `src/DataSurf.Desktop/Schema/Dependency/HierarchyWindow.cs`；`ToolWindowSelfCheck.cs:74-77`：hierarchy=1（窗口可见）；树无选中/未展开时回落到会话目录查询取首个表，再打开 Call/Both 层次窗；已有实例复用并 `Activate()` | — |
| sql.IntroduceAliasAction | 已实现（B5a） | 14；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:38`（`Struct2IntroduceAlias`）；`src/DataSurf.Core/Sql/AliasIntroducer.cs:20`（`Introduce`）；三库 `alias=1`：FROM/JOIN 无别名表引入别名（首字母 `u`，冲突递增），`表.列`/`schema.表.列` 引用改写为 `别名.列`；三方言标识符引用均成立 | — |
| GotoBookmarkW | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:37`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark W=4:3 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkP | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:30`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark P=3:6 toggle=1 goto=1 ok=1` | — |
| Console.TableResult.EditMaximized.MoveToBottom | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:232`；`src/DataSurf.Desktop/Grid/View/ResultGridView.Maximized.cs:33` `MoveLayoutBottom`（事件 `:22`）；`DS_UI_GRID5=1` | — |
| GotoBookmarkH | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:22`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark H=1:3 toggle=1 goto=1 ok=1` | — |
| UsageFiltering.GeneratedCode | 已实现（B4） | `UsageResultsPanel.cs:221`；自检 `UsageSelfCheck.cs:83`；生成对象判定 `UsageClassifier.cs:74`；命中标注 `src/DataSurf.Core/Schema/Usage/UsageSearch.cs:160`；过滤谓词 `UsageResultModel.cs:279`；`DS_UI_USAGE2=1`；PG `catGenerated=0`，关闭后可见 1→1；单测 `GeneratedCodeFilterHidesAutoGeneratedObjects`：2→1（索引类生成对象被滤除） | — |
| sql.ExtractFunctionAction | 已实现（B5a） | 12；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:41`（`Struct2ExtractRoutines`）；`src/DataSurf.Core/Actions/FunctionExtract.cs:15`（`ExtractAll`）；三库 `extractfn=1`：选中片段生成三方言原文 —— PG `CREATE FUNCTION`、MySQL `CREATE PROCEDURE`、MSSQL `CREATE PROCEDURE`，函数体落位片段 | — |
| UsageGrouping.DirectoryStructure | 已实现（B4） | `UsageResultsPanel.cs:43`（“按目录结构”）；层级键 `UsageTree.cs:106`（BySchema→ByObjectPath，标签为 `schema/object` 路径）；`DS_UI_USAGE2=1`；目录结构层级与 Directory 同构；两级结构由单测 `DirectoryGroupingBuildsSchemaObjectTwoLevels` 断言（顶层 2、深度 3、分支均有子节点） | — |
| GotoBookmarkT | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:34`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark T=1:5 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkT | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:34`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark T=1:5 toggle=1 goto=1 ok=1` | — |
| Console.TableResult.MoveGridFloatingPaging.GridCenter | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:241`；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs:94` `MoveFloatingPaging`（对齐分支 `:167`）；`DS_UI_GRID5=1`；三库离线回读：`dock=GridCenter enabled=1 align=Center` | — |
| ToggleBookmarkX | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:38`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark X=5:4 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkF | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:20`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark F=5:6 toggle=1 goto=1 ok=1` | — |
| ActivateNuGetToolWindow | 不做： | 10 | — |
| UsageGrouping.Module | 已实现（B4） | `UsageResultsPanel.cs:46`（“按模块”）；自检 `UsageSelfCheck.cs:117`；层级键 `UsageTree.cs:108`（ByKind→ByObject）；`DS_UI_USAGE2=1`；持久化切到 Module 回读 `persist=1`；单测 `ModuleGroupingGroupsByObjectKind`：顶层按“视图 / 表”分型 | — |
| Console.TableResult.CustomizeGridFloatingToolbar | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:245`；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs:112` `CustomizeFloatingToolbar`（恢复显隐 + 落点浮层 `:124`）；`DS_UI_GRID5=1`；三库离线回读：四落点切换后 `enabled=1`；禁用后 `enabled=0`；自定义入口打开浮层无异常（PG/MySQL/MSSQL 一致）；`artifacts/b2/shot-pg.png`、`shot-mysql.png`、`shot-mssql.png` | — |
| ToggleBookmarkG | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:21`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark G=6:2 toggle=1 goto=1 ok=1` | — |
| UsageGrouping.FlattenModules | 已实现（B4） | `UsageResultsPanel.cs:45`（“折叠模块”）；自检 `UsageSelfCheck.cs:98`；空层级 `UsageTree.cs:113`（叶子直接挂根下，不建中间模块层）；`DS_UI_USAGE2=1`；PG `flatDepth=1`：折叠模块后单层叶子；单测 `FlattenModulesCollapsesIntermediateLayers`：深度 1、命中 2 不丢 | — |
| ToggleBookmarkO | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:29`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark O=2:5 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkC | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:17`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark C=2:3 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkY | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:39`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark Y=6:5 toggle=1 goto=1 ok=1` | — |
| UsageFiltering.Imports | 已实现（B4） | `UsageResultsPanel.cs:222`；自检 `UsageSelfCheck.cs:85`；导入子句判定 `UsageClassifier.cs:52`；过滤谓词 `UsageResultModel.cs:279`；`DS_UI_USAGE2=1`；PG `catImports=0`，关闭后可见 1→1；单测 `ImportsFilterHidesImportClauseHits`：2→1（USING 子句被滤除） | — |
| GotoBookmarkI | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:23`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark I=2:4 toggle=1 goto=1 ok=1` | — |
| Console.TableResult.DisableGridFloatingToolbar | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:244`；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs:104` `DisableFloatingToolbar`（`ApplyPagingBarLayout` `:152`）；`DS_UI_GRID5=1`；三库离线回读：禁用后 `dock=GridRight enabled=0 align=Right`，分页条整体隐藏；可经自定义恢复 | — |
| UsageFiltering.WriteAccess | 已实现（B4） | `UsageResultsPanel.cs:224`；自检 `UsageSelfCheck.cs:89`；读写判定 `UsageClassifier.cs:55`；过滤谓词 `UsageResultModel.cs:279`；`DS_UI_USAGE2=1`；PG `catWrites=0`，关闭后可见 1→1；写访问口径由单测 `ReadWriteAccessFiltersSeparateByStatementType` 断言（UPDATE 命中归写） | — |
| ToggleBookmarkL | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:26`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark L=5:2 toggle=1 goto=1 ok=1` | — |
| UsageView.Include | 已实现（B4） | 菜单入口 `UsageResultsPanel.cs:402`（菜单项 406）；测试钩子 `UsageResultsPanel.cs:155`；恢复排除 `UsageResultModel.cs:180`（IncludeNode，从排除集移除叶子键）；`DS_UI_USAGE2=1`；PG 包含后可见 0→1（`include=1`），与 Exclude 反向恢复 | — |
| ActivateVersionControlToolWindow | 不做： | 13 | — |
| GotoBookmarkM | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:27`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark M=6:3 toggle=1 goto=1 ok=1` | — |
| Console.TableResult.MoveGridFloatingPaging.GridRight | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:242`；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs:94` `MoveFloatingPaging`（对齐分支 `:172`）；`DS_UI_GRID5=1`；三库离线回读：`dock=GridRight enabled=1 align=Right` | — |
| ToggleBookmarkK | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:25`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark K=4:6 toggle=1 goto=1 ok=1` | — |
| ActivateDebugToolWindow | 不做： | 9 | — |
| UsageGrouping.Directory | 已实现（B4） | `UsageResultsPanel.cs:42`（分组下拉“按目录”）；自检 `UsageSelfCheck.cs:93`；层级键 `src/DataSurf.Desktop/Workspace/Search/UsageTree.cs:105`（BySchema→ByObject）；建树 `UsageTree.cs:48`；`DS_UI_USAGE2=1`；PG `dirGroups=1 dirDepth=3`：schema → 对象 → 命中三级树，非换标题 | — |
| DatabaseView.ForgetSchemaAction | 已实现（B5a） | 8；`src/DataSurf.Desktop.SelfChecks/Schema/Windows/Struct2SelfCheck.cs:217`（`ForgetSchemaBeat`）；三库 `forget=1`：忘记 schema 后从已加载集合移除，重新刷新可再加载 | — |
| ToggleBookmarkH | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:22`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark H=1:3 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkS | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:33`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark S=6:4 toggle=1 goto=1 ok=1` | — |
| ToggleBookmarkQ | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:31`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark Q=4:2 toggle=1 goto=1 ok=1` | — |
| UsageFiltering.ReadAccess | 已实现（B4） | `UsageResultsPanel.cs:223`；自检 `UsageSelfCheck.cs:87`；读写判定 `UsageClassifier.cs:55`；过滤谓词 `UsageResultModel.cs:279`；`DS_UI_USAGE2=1`；PG `catReads=1`，读访问过滤关闭后可见 1→0（`readOff=0`），开启恢复 1；单测 `ReadWriteAccessFiltersSeparateByStatementType` 覆盖读/写分离 | — |
| UsageView.Remove | 已实现（B4） | 菜单入口 `UsageResultsPanel.cs:402`（菜单项 410）；测试钩子 `UsageResultsPanel.cs:162`；移除记账 `UsageResultModel.cs:196`（RemoveNode，入移除集；重跑搜索重建模型才回来）；`DS_UI_USAGE2=1`；PG 移除后可见 0（`remove=0`）；重跑 `rerun=1` 恢复可见 1；单测 `RemoveDropsHitUntilRerunRebuildsModel` 断言移除不跟随重建 | — |
| GotoBookmarkK | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:25`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark K=4:6 toggle=1 goto=1 ok=1` | — |
| UsageGrouping.Scope | 已实现（B4） | `UsageResultsPanel.cs:47`（“按作用域”）；层级键 `UsageTree.cs:109,136-139`（目录依赖 / 正文定义两作用域）；`DS_UI_USAGE2=1` | — |
| ToggleBookmarkS | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:33`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark S=6:4 toggle=1 goto=1 ok=1` | — |
| sql.ChangeDialect | 已实现（B5a） | 3；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs:57`；`src/DataSurf.Core/Actions/DialectSwitch.cs:13`（`Resolve`）/`:29`（`ProbeStatement`）；三库 `dialect=1`：PG 回读 `19.0 (Debian 19.0-2.pgdg13+1)`；MySQL `8.4.13`；MSSQL `Microsoft SQL Server 2022 ... 16.0.4315.2`。切换后解析/补全/执行路径按新方言取探测语句 | — |
| Jdbc.OpenEditor.Data | 已实现（B5a） | 10；`src/DataSurf.Desktop/Shell/Documents/ShellWindow.Documents.cs:96`（`OpenTableDocumentForTestAsync`）；PG `0 行 · 1 列`；MySQL `3 行 · 4 列`；MSSQL `3 行 · 3 列`；`opendata=1`，数据编辑器页签真实加载行 | — |
| ToggleBookmarkR | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:32`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark R=5:3 toggle=1 goto=1 ok=1` | — |
| Console.TableResult.MoveGridFloatingPaging.GridLeft | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:240`；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs:94` `MoveFloatingPaging`（对齐分支 `:178`）；`DS_UI_GRID5=1`；三库离线回读：`dock=GridLeft enabled=1 align=Left` | — |
| table.structure.editor.update | 已实现（B5a） | 2；`src/DataSurf.Desktop/Schema/Editor/Table/TableEditorWindow.Layout.cs:84`（应用按钮）；`src/DataSurf.Desktop/Schema/Editor/Table/TableEditorWindow.Submit.cs:162`（`ApplyAsync`）；事务链路 `TableEditorWindow.Submit.cs:172`；三库 `update=1`：校验 → 事务 Begin → 提交 Commit → 失败回滚 Rollback；自检提交路径 `submit=ok`，无待提交改动时正常关闭 | — |
| UsageGrouping.FileStructure | 已实现（B4） | `UsageResultsPanel.cs:44`（“按文件结构”）；层级键 `UsageTree.cs:107`（ByObject→ByAccess）；`DS_UI_USAGE2=1` | — |
| ToggleBookmarkW | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:37`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark W=4:3 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkG | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:21`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark G=6:2 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkU | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:35`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark U=2:6 toggle=1 goto=1 ok=1` | — |
| GotoBookmarkN | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:28`；菜单 `ShellWindow.BookmarkLetters.cs:201`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:74`；`bookmark N=1:4 toggle=1 goto=1 ok=1` | — |
| table.structure.editor.revert | 已实现（B5a） | 1；`src/DataSurf.Desktop/Schema/Editor/Table/TableEditorWindow.Layout.cs:83`；`src/DataSurf.Desktop/Schema/Editor/Table/TableEditorWindow.Revert.cs:24`（快照采集 `:12`） | — |
| ToggleBookmarkN | 已实现（B3） | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs:28`；菜单 `ShellWindow.BookmarkLetters.cs:197`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs:43`；`bookmark N=1:4 toggle=1 goto=1 ok=1` | — |
| ActivateTerminalToolWindow | 不做： | 11 | — |
| DatabaseView.Tools.RevertChanges | 已实现（B1） | `src/DataSurf.Desktop/Workspace/Changeset/ChangesetPanel.cs:65`（撤销选中）→ 回调接线 `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:122`；`src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:47` `RevertPendingRecord`；`DS_UI_B1=1`；PG/MySQL/MSSQL：`REVERT before=b1-original pendingBefore=1 pendingAfter=0 readback=b1-original grid=b1-original ok=True`。拍改一格后撤销，回查库标签保持 `b1-original` 未被写回，网格回滚到原值，pending 归零。 | — |
| Console.TableResult.MoveGridFloatingPaging.EditorToolbar | 已实现（B2） | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs:239`；`src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs:94` `MoveFloatingPaging`（对齐分支 `:162`）；`DS_UI_GRID5=1`；三库离线回读：`dock=EditorToolbar enabled=1 align=Stretch` | — |

工具窗子菜单其余入口（BuildToolWindowMenu，Shell/Chrome/ShellWindow.Menus.cs:710）：文件大纲对应 ActivateStructureToolWindow（维持部分，见上）；切换器、命令搜索分别对应已有条目 Switcher（F05-342）与 SearchEverywhere（F19），本轮仅补入口，不重复计入分母；导航历史（Shell/Chrome/ShellWindow.ToolWindows.cs:33 ActivateNavigationHistory）在附录 A 无对应 id，不计入分母。

DDL 批次接线：菜单分组由 Schema/Tree/SchemaTree.Menus.cs:916 `AddDdlMenuItems` 挂到对象右键菜单末尾；无人值守自检入口 App.SelfChecks.Schema.cs:728 环境变量 `DS_UI_DDLOPS=1` 门控、:730 调 `SchemaDdlOpsSelfCheck.RunAsync`，自检本体 SelfChecks/Schema/Ddl/SchemaDdlOpsSelfCheck.cs:18 `RunAsync`，输出一行 `DDLOPS menu_preview=… menu_deps=… menu_diff=… ddl_view=… ddl_routine=… ddl_index=… ddl_table=… deps=…`。定义预览、依赖关系、同库同类型 DDL 比较三个入口在附录 A 无独立 id，不占功能号、不计入分母，明细见上表三行。


## 4. 未实现清单（历史快照，2026-12-07 前口径）

> **本节只作追溯，不作为现状。** 下列 26 + 5 + 39 + 44 = 114 条已在 B2 / B5 / B6 / B7 / B8 / B9–B12 / B13 批次里逐条回填，现台账为「未实现 0 条」（见 §2 第 117 行复算输出与附录 A）。保留原文是为了让当初的分组与代表 id 可查，数字不再与总计相加。

原文：只列数据库核心域（539 条）的未实现项；平台能力类见 4.2，不计入 1:1 目标。

- **结果网格**：未实现 26 条；代表性 id：Console.TableResult.AddColumn、Console.TableResult.DeleteRows、Console.TableResult.LoadFile、Console.TableResult.OpenLocalFileAction、Console.TableResult.ShowDumpDialogGrid、Console.TableResult.SkipComputedColumns、Console.TableResult.ToggleSqlExpressionMode、Console.TableResult.EditMaximized.Record.ToggleLayout
- **控制台与 SQL 执行**：未实现 5 条；代表性 id：Console.Jdbc.Debug、Console.Jdbc.RoleAndWarehouseChooser、Console.Toggle.Notebook.Mode、Console.Transaction.Debug.LogTxState、Jdbc.OpenConsole.Any
- **数据库结构浏览**：未实现 39 条；代表性 id：Database.Output.ChooseClient、Database.Output.OpenClientInEditor、Database.Output.RenameTab、Database.SendQueryToWorkspaceConsole、DatabaseView.AddDataSourceFromUrl、DatabaseView.AddDriver
- **搜索与导航**：未实现 44 条；代表性 id：ActivateAIAssistantToolWindow、ActivateCommitToolWindow、ActivateDebugToolWindow、ActivateFavoritesToolWindow、ActivateHierarchyToolWindow、ActivateNuGetToolWindow

本批判不做的主要成因（按分组，不逐条铺开）：

- **新建数据源/驱动向导**：连接对话框只落既有 Provider 配置，不提供按驱动模板新建数据源的向导与驱动下载/登记入口。
- **分组排序**：结果分组与列分组的自定义排序规则未落地，仅保留本页升/降序与分组统计。
- **配色**：网格与编辑器配色跟随主题，未提供按列/按值的条件着色配置。
- **诊断调试**：无断点、调试会话、运行配置与 Profiler，问题诊断只靠审计留痕与状态栏提示。
- **内省级别**：结构树只内省表/视图/列/索引/外键等常用对象，例程参数、触发器细节、扩展属性等内省级别未展开。
- **重构与语言注入**：无重命名/提取接口等结构重构；SQL 之外的语言注入（JSON/XML/XPath 编辑器增强）未提供。
- **结构变更写接口**：表/列/索引新建与变更走受写保护门控的既有回调，通用 DDL 写对象接口与脚本生成未开放。
- **层次视图**：类型/方法/调用层次弹窗未落地。
- **用法视图**：跨文件/跨对象用法聚合视图未落地，仅保留文件内匹配与对象引用弹窗。
- **ProjectView**：工程目录视图与文件树未做，工作区以查询页签与结构树为中心。
- **文件类型关联**：文件类型识别、关联编辑器与图标映射未落地。
- **表达式列/DML 删除行**：表达式计算列、生成列跳过与 DML 删除行的独立入口未落地。
- **DDL 结构变更与外部进程**：DDL 映射/链接数据源、对象注释、约束开关与删除、授权、变更集（Show/Submit/RevertChanges）、原生转储还原、SQL AST 重构未落地，缺对应模型/外部进程编排。

### 4.2 不做（边界）

以下模块整体“主动不做”，附录 A 对应条目状态为“不做（边界）”，不进 1:1 分母（口径见第 0 节）：

- **版本控制与本地历史**：328 条不做（另有 1 条部分，保留原判定）
- **调试与运行**：154 条不做
- **内置文本编辑**：8 条不做
- **平台通用编辑器动作**：1063 条不做（另有 20 条已实现、1 条部分，保留但只计入全量参考覆盖率）
- **图表与图示**：121 条不做
- **外部系统与构建**：263 条不做
- **文档与富文本**：77 条不做
- **终端**：57 条不做
- **AI 助手与会话**：234 条不做

合计 2305 条不做（边界），占全量清单 80.4%。

## 5. 方法与局限

1. **映射性质**：本台账是“基线清单映射”：只证明 DataSurf 存在与该 action 对应的入口或能力，未逐条验证交互路径、边界条件、分支与异常处理，不等价于行为等价证明。
2. **匹配依据**：分组靠 id 命名前缀规则；功能匹配靠代码文案检索与功能文档条目。DataGrip action id 与其界面文案并非一一对应，语义相近但无文案 / 文档证据支撑的，一律记未实现。
3. **收窄口径**：已列入“部分”的动作，核心路径可用，但 DataSurf 主动砍掉了分支或口径（如无类型推导、仅统计已加载行、仅 PostgreSQL 会话视图、导入无建表推导等），收窄边界以 `docs/archive/features.md` 对照表为准。
4. **定位内不做的模块**：内置 AI 助手 / 智能体会话、版本控制、终端仿真、调试器与运行配置、Markdown / 富文本编辑、外部构建系统与部署、图表图编排（Graph / Diagram / UML 导出分析）等，在 DataSurf 当前定位内不做，整模块记未实现；这与 `docs/archive/features.md` 对照表“不做 / 主动替换”行一致。
5. **后续回填**：每补一项能力，须在证据台账回填 file:line / 菜单文案 / F 编号后，再把对应 action 从未实现改为已实现 / 部分；覆盖率数字必须能从附录逐条状态重新加总复算。
6. **未覆盖项类型**：清单中含一批平台内部调试、插件内部统计、欢迎页 / 工具窗布局类 action，DataSurf 无对应界面面，记未实现；本表不逐条解释。

## 附录 A. 全部 2866 条逐条状态表

由脚本从 `docs/datagrip-actions.txt` 与第 2.2 节规则生成；状态列取值：已实现 / 部分 / 未实现。

| action id | 模块 | 状态 |
| --- | --- | --- |
| $Copy | 内置文本编辑 | 不做（边界） |
| $Cut | 内置文本编辑 | 不做（边界） |
| $Delete | 内置文本编辑 | 不做（边界） |
| $Paste | 内置文本编辑 | 不做（边界） |
| $Redo | 内置文本编辑 | 不做（边界） |
| $SearchWeb | 内置文本编辑 | 不做（边界） |
| $SelectAll | 内置文本编辑 | 不做（边界） |
| $Undo | 内置文本编辑 | 不做（边界） |
| About | 平台通用编辑器动作 | 不做（边界） |
| ActivateAIAssistantToolWindow | 搜索与导航 | 不做（边界） |
| Activateair.chatToolWindow | AI 助手与会话 | 不做（边界） |
| Activateair.threadsToolWindow | AI 助手与会话 | 不做（边界） |
| ActivateBookmarksToolWindow | 搜索与导航 | 已实现 |
| ActivateCommitToolWindow | 搜索与导航 | 不做（边界） |
| ActivateDebugToolWindow | 搜索与导航 | 不做（边界） |
| ActivateFavoritesToolWindow | 搜索与导航 | 已实现 |
| ActivateFindToolWindow | 搜索与导航 | 已实现 |
| ActivateHierarchyToolWindow | 搜索与导航 | 已实现 |
| ActivateNuGetToolWindow | 搜索与导航 | 不做（边界） |
| ActivateProblemsViewToolWindow | 搜索与导航 | 已实现 |
| ActivateProjectToolWindow | 搜索与导航 | 已实现 |
| ActivateRunToolWindow | 搜索与导航 | 已实现 |
| ActivateServicesToolWindow | 搜索与导航 | 已实现 |
| ActivateStructureToolWindow | 搜索与导航 | 已实现 |
| ActivateTerminalToolWindow | 搜索与导航 | 不做（边界） |
| ActivateUnitTestsToolWindow | 搜索与导航 | 不做（边界） |
| ActivateVersionControlToolWindow | 搜索与导航 | 不做（边界） |
| ActivityView.CreatePatch | 版本控制与本地历史 | 不做（边界） |
| ActivityView.Revert | 版本控制与本地历史 | 不做（边界） |
| ActivityView.RevertDifferences | 版本控制与本地历史 | 不做（边界） |
| ActivityView.ShowSystemLabelsAction | 版本控制与本地历史 | 不做（边界） |
| AddAfterLineEndInlayInternal | 平台通用编辑器动作 | 不做（边界） |
| AddAnotherBookmark | 搜索与导航 | 已实现 |
| AddBom | 平台通用编辑器动作 | 不做（边界） |
| AddBreakpoint | 调试与运行 | 不做（边界） |
| AddCellPromoAction | 平台通用编辑器动作 | 不做（边界） |
| AddConditionalBreakpoint | 调试与运行 | 不做（边界） |
| AddGroupToTestSchemeAction | 平台通用编辑器动作 | 不做（边界） |
| AddInlayBlockInternal | 平台通用编辑器动作 | 不做（边界） |
| AddInlayInternal | 平台通用编辑器动作 | 不做（边界） |
| AddLoggingBreakpoint | 调试与运行 | 不做（边界） |
| AgentPrompt.AddToAgentContext | AI 助手与会话 | 不做（边界） |
| AgentPrompt.AddToAgentContext.BackendVcs | AI 助手与会话 | 不做（边界） |
| AgentPrompt.AskAI | AI 助手与会话 | 不做（边界） |
| AgentPrompt.OpenGlobalPalette | AI 助手与会话 | 不做（边界） |
| AgentPrompt.OpenGlobalPaletteAutoSelect | AI 助手与会话 | 不做（边界） |
| AgentPrompt.OpenScratchAsPrompt | AI 助手与会话 | 不做（边界） |
| AgentSessionGenUi.OpenInBrowser | AI 助手与会话 | 不做（边界） |
| AgentSessionGenUi.OpenInEditor | AI 助手与会话 | 不做（边界） |
| AgentSessionGenUi.OpenInSplit | AI 助手与会话 | 不做（边界） |
| AgentSessionGenUi.ShowInSessionView | AI 助手与会话 | 不做（边界） |
| AgentSessionGenUi.ToggleCollapsed | AI 助手与会话 | 不做（边界） |
| AgentSessionPreset.Manage | AI 助手与会话 | 不做（边界） |
| AgentThreads.ArchiveThreadFromEditorTab | AI 助手与会话 | 不做（边界） |
| AgentThreads.AttachProject | AI 助手与会话 | 不做（边界） |
| AgentThreads.Automations.Add | AI 助手与会话 | 不做（边界） |
| AgentThreads.Automations.Delete | AI 助手与会话 | 不做（边界） |
| AgentThreads.Automations.Disable | AI 助手与会话 | 不做（边界） |
| AgentThreads.Automations.Enable | AI 助手与会话 | 不做（边界） |
| AgentThreads.Automations.Open | AI 助手与会话 | 不做（边界） |
| AgentThreads.Automations.ShowAgentChat | AI 助手与会话 | 不做（边界） |
| AgentThreads.BindPendingAgentThreadFromEditorTab | AI 助手与会话 | 不做（边界） |
| AgentThreads.ChangedFiles.AttachNotes | AI 助手与会话 | 不做（边界） |
| AgentThreads.ChangedFiles.ToggleRead | AI 助手与会话 | 不做（边界） |
| AgentThreads.ChangedFilesViewOptions.GroupByDirectory | AI 助手与会话 | 不做（边界） |
| AgentThreads.ChangedFilesViewOptions.ShowPath | AI 助手与会话 | 不做（边界） |
| AgentThreads.ChangesView.GroupBy.AgentSession | AI 助手与会话 | 不做（边界） |
| AgentThreads.ChangesView.OpenAgentSession | AI 助手与会话 | 不做（边界） |
| AgentThreads.ClassicalTreeView | AI 助手与会话 | 不做（边界） |
| AgentThreads.CodeFlight | AI 助手与会话 | 不做（边界） |
| AgentThreads.CommitChanges | AI 助手与会话 | 不做（边界） |
| AgentThreads.DeleteUnversionedFiles | AI 助手与会话 | 不做（边界） |
| AgentThreads.DetachedCommitChanges | AI 助手与会话 | 不做（边界） |
| AgentThreads.DetachedRollbackChanges | AI 助手与会话 | 不做（边界） |
| AgentThreads.GoToSourceProjectFromEditorTab | AI 助手与会话 | 不做（边界） |
| AgentThreads.GoToSourceProjectFromToolbar | AI 助手与会话 | 不做（边界） |
| AgentThreads.Layout.AiFirst | AI 助手与会话 | 不做（边界） |
| AgentThreads.Layout.IdeFirst | AI 助手与会话 | 不做（边界） |
| AgentThreads.Layout.MoveToolWindowsLeft | AI 助手与会话 | 不做（边界） |
| AgentThreads.Layout.MoveToolWindowsRight | AI 助手与会话 | 不做（边界） |
| AgentThreads.Layout.PinChatInEditorTab | AI 助手与会话 | 不做（边界） |
| AgentThreads.Layout.SessionsToolwindow | AI 助手与会话 | 不做（边界） |
| AgentThreads.MainToolbar.InstallAgent | AI 助手与会话 | 不做（边界） |
| AgentThreads.MainToolbar.NewThread | AI 助手与会话 | 不做（边界） |
| AgentThreads.MultilineSessionView | AI 助手与会话 | 不做（边界） |
| AgentThreads.OpenAgentSessionsWindow | AI 助手与会话 | 不做（边界） |
| AgentThreads.OpenSessionInToolWindow | AI 助手与会话 | 不做（边界） |
| AgentThreads.OpenThreadByRef | AI 助手与会话 | 不做（边界） |
| AgentThreads.Play | AI 助手与会话 | 不做（边界） |
| AgentThreads.Refresh | AI 助手与会话 | 不做（边界） |
| AgentThreads.RenameThreadFromEditorTab | AI 助手与会话 | 不做（边界） |
| AgentThreads.ResetChangedFileAssignments | AI 助手与会话 | 不做（边界） |
| AgentThreads.RevertChanges | AI 助手与会话 | 不做（边界） |
| AgentThreads.SelectOpenedSession | AI 助手与会话 | 不做（边界） |
| AgentThreads.SelectSession | AI 助手与会话 | 不做（边界） |
| AgentThreads.SelectThreadInAgentThreads | AI 助手与会话 | 不做（边界） |
| AgentThreads.SessionFilters.Show.CodeNotes | AI 助手与会话 | 不做（边界） |
| AgentThreads.SessionToolWindow.AgentUi | AI 助手与会话 | 不做（边界） |
| AgentThreads.SessionToolWindow.Remove | AI 助手与会话 | 不做（边界） |
| AgentThreads.SessionToolWindow.ShowInAllFrames | AI 助手与会话 | 不做（边界） |
| AgentThreads.SessionView.AgentUi | AI 助手与会话 | 不做（边界） |
| AgentThreads.SessionView.PromptFileStructure | AI 助手与会话 | 不做（边界） |
| AgentThreads.ShowArchivedThreads | AI 助手与会话 | 不做（边界） |
| AgentThreads.ShowPreviousChat | AI 助手与会话 | 不做（边界） |
| AgentThreads.ShowSessions | AI 助手与会话 | 不做（边界） |
| AgentThreads.Solitaire | AI 助手与会话 | 不做（边界） |
| AgentThreads.SwitchSourceAndAgentThreadView | AI 助手与会话 | 不做（边界） |
| AgentThreads.ThreadOutline.CopyText | AI 助手与会话 | 不做（边界） |
| AgentThreads.ThreadOutline.ShowFullText | AI 助手与会话 | 不做（边界） |
| AgentThreads.ThreadOutline.StartNewThreadFromHere | AI 助手与会话 | 不做（边界） |
| AgentThreads.ToggleChangedFiles | AI 助手与会话 | 不做（边界） |
| AgentThreads.ToggleCurrentProjectOnly | AI 助手与会话 | 不做（边界） |
| AgentThreads.ToggleThreadCost | AI 助手与会话 | 不做（边界） |
| AgentThreads.ToolWindow.Footer.OpenAirSettings | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.Archive | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CodeNotes.Detach | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CodeNotes.Edit | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CodeNotes.GoTo | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CodeNotes.GoToSession | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CodeNotes.Remove | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CollectLogs | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CopyProjectPath | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CopySession | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CopySessionLink | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CopySessionPath | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CopyThreadId | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CreateChainedSession | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.CreateSessionFolder | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.DeleteSessionFolder | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.DetachProject | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.MarkSessionFolderDone | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.MarkUnread | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.More | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.Open | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.OpenInWeb | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.Redo | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.RemoveFromSessionFolder | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.Rename | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.RenameSessionFolder | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.SetSessionFolderMetadata | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.TogglePin | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.Unarchive | AI 助手与会话 | 不做（边界） |
| AgentThreads.TreePopup.Undo | AI 助手与会话 | 不做（边界） |
| AgentThreads.Workflows.AddSession | AI 助手与会话 | 不做（边界） |
| AgentThreads.Workflows.CreateManually | AI 助手与会话 | 不做（边界） |
| AgentThreads.Workflows.CreateWithAgent | AI 助手与会话 | 不做（边界） |
| AgentThreads.Workflows.OpenDirectory | AI 助手与会话 | 不做（边界） |
| AgentThreads.Workflows.OpenInvocationLog | AI 助手与会话 | 不做（边界） |
| AgentThreads.Workflows.OpenInvocationLogFromNotification | AI 助手与会话 | 不做（边界） |
| AgentThreads.Workflows.OpenSessionWorkflow | AI 助手与会话 | 不做（边界） |
| AIAssistantHubPopupAction | AI 助手与会话 | 不做（边界） |
| AIHub.InstallJunie | AI 助手与会话 | 不做（边界） |
| AIHub.NotInstalled.InlineCompletionSettings | AI 助手与会话 | 不做（边界） |
| AIOnboarding2Force | AI 助手与会话 | 不做（边界） |
| AIOnboarding2Reset | AI 助手与会话 | 不做（边界） |
| AIOnboarding2Show | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.ClearCachedRegistry | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.DebugChat | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.DumpBundle | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.ImportSessionEvents | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.OpenConfiguration | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.OpenSessionEvents | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.ResetClientState | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.RevealSessionEvents | AI 助手与会话 | 不做（边界） |
| Air.Acp.Debug.ShowAgentInstallationState | AI 助手与会话 | 不做（边界） |
| Air.Acp.ReportProblem | AI 助手与会话 | 不做（边界） |
| Air.AiAssistant.ImportChats | AI 助手与会话 | 不做（边界） |
| Air.AiAssistant.SwitchBack | AI 助手与会话 | 不做（边界） |
| Air.AirControl | AI 助手与会话 | 不做（边界） |
| Air.Chat.DecreaseFontSize | AI 助手与会话 | 不做（边界） |
| Air.Chat.IncreaseFontSize | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.AddContext | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.AddToQueue | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.Goal | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.NewLine | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.Send | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.SendButton | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.SendInNewSession | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.SendNow | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.Stop | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.SubmitSplitButton | AI 助手与会话 | 不做（边界） |
| Air.Chat.Prompt.Unqueue | AI 助手与会话 | 不做（边界） |
| Air.Cloud.SessionHeader.ApplyLocally | AI 助手与会话 | 不做（边界） |
| Air.Cloud.SessionHeader.ApplyLocallyMenu | AI 助手与会话 | 不做（边界） |
| Air.Cloud.SessionHeader.StartCodeReview | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.Card.Delete | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.Card.Edit | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.Card.Hide | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.ConfigureGutter | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.CreateNote | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.DumpEditorState | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.GutterSandbox | AI 助手与会话 | 不做（边界） |
| Air.CodeNotes.ToggleGutterIcon | AI 助手与会话 | 不做（边界） |
| Air.LocalLaunch.RevokeGrants | AI 助手与会话 | 不做（边界） |
| Air.MobileControl.Debug.SendTestPush | AI 助手与会话 | 不做（边界） |
| Air.MobileControl.OpenSettings | AI 助手与会话 | 不做（边界） |
| Air.MobileControl.ResetMachineIdentity | AI 助手与会话 | 不做（边界） |
| Air.Prompt.ContextUsage | AI 助手与会话 | 不做（边界） |
| Air.Prompt.History.Next | AI 助手与会话 | 不做（边界） |
| Air.Prompt.History.Previous | AI 助手与会话 | 不做（边界） |
| Air.Prompt.Library | AI 助手与会话 | 不做（边界） |
| Air.Prompt.MakeDefault | AI 助手与会话 | 不做（边界） |
| Air.Prompt.Pin | AI 助手与会话 | 不做（边界） |
| Air.Prompt.ResetEcoPromo | AI 助手与会话 | 不做（边界） |
| Air.Prompt.SelectModel | AI 助手与会话 | 不做（边界） |
| Air.Prompt.TogglePlanMode | AI 助手与会话 | 不做（边界） |
| Air.Prompt.Voice | AI 助手与会话 | 不做（边界） |
| Air.Prompt.Voice.Discard | AI 助手与会话 | 不做（边界） |
| Air.ResetClaudeSubscriptionTerminalNotice | AI 助手与会话 | 不做（边界） |
| Air.ResetShortcutTakeoverTooltips | AI 助手与会话 | 不做（边界） |
| Air.Sql.OpenGlobalPalette.Wrapper | AI 助手与会话 | 不做（边界） |
| Air.SqlCodeFence.Copy | AI 助手与会话 | 不做（边界） |
| Air.SqlCodeFence.RunQuery | AI 助手与会话 | 不做（边界） |
| Air.SubmitFeedback | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.AgentResponse.Copy | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.CodeFence.Copy | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.CodeFence.RunInTerminal | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.CodeFence.ToggleSoftWraps | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Copy | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.CopyPlan | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Edit.CopyPatch | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Edit.OpenFile | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Edit.SavePatch | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Edit.ShowDiff | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Edit.ToggleSoftWraps | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.EditMessage | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.FindInChat | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.ForkLatestTurn | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.GoalMetadata | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Image.CopyCode | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Image.CopyImage | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Image.Download | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Image.Expand | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Image.OpenInEditor | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Image.ShowDiagram | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Image.ShowSource | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.OpenInEditor | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.OpenSettings | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.SavePlan | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.ShowLargeIdleSessionBanner | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.Timestamp | AI 助手与会话 | 不做（边界） |
| Air.ThreadGui.TurnCost | AI 助手与会话 | 不做（边界） |
| Air.UI.Showcase | AI 助手与会话 | 不做（边界） |
| Air.UniversalSelector.Sandbox | AI 助手与会话 | 不做（边界） |
| Air.Vcs.CommitMessageSettingsArrow | AI 助手与会话 | 不做（边界） |
| Air.Vcs.GenerateCommitMessage | AI 助手与会话 | 不做（边界） |
| Air.Vcs.PreviewCommitMessagePrompt | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.Add | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.CommitAndPush | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.DefaultList | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.Delete | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.GenerateMessage | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.IncludeOnly | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.MoveToList | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.NewList | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.Options | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.Push | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.Refresh | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.RemoveList | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.RenameList | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.Review | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.Rollback | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.UndoAdd | AI 助手与会话 | 不做（边界） |
| Air.Worktree.Commit.ViewBranch | AI 助手与会话 | 不做（边界） |
| Air.Worktree.SessionHeader.Commit | AI 助手与会话 | 不做（边界） |
| Air.Worktree.SessionHeader.CommitMenu | AI 助手与会话 | 不做（边界） |
| AirAgents.OpenPage | AI 助手与会话 | 不做（边界） |
| AirAvailability.EmulateAiDisabledInLicense | AI 助手与会话 | 不做（边界） |
| AllRunConfigurationsToggle | 调试与运行 | 不做（边界） |
| AnalyzeHeapDumpSnapshot | 调试与运行 | 不做（边界） |
| Annotate | 版本控制与本地历史 | 不做（边界） |
| AnnotateStackTraceAction.show.files.modification.info | 版本控制与本地历史 | 不做（边界） |
| ApplyFixedWindowSize | 平台通用编辑器动作 | 不做（边界） |
| Arrangement.Alias.Rule.Add | 外部系统与构建 | 不做（边界） |
| Arrangement.Alias.Rule.Edit | 外部系统与构建 | 不做（边界） |
| Arrangement.Alias.Rule.Match.Condition.Move.Down | 外部系统与构建 | 不做（边界） |
| Arrangement.Alias.Rule.Match.Condition.Move.Up | 外部系统与构建 | 不做（边界） |
| Arrangement.Alias.Rule.Remove | 外部系统与构建 | 不做（边界） |
| Arrangement.Custom.Token.Rule.Edit | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Add | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Edit | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Group.Condition.Move.Down | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Group.Condition.Move.Up | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Match.Condition.Move.Down | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Match.Condition.Move.Up | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Remove | 外部系统与构建 | 不做（边界） |
| Arrangement.Rule.Section.Add | 外部系统与构建 | 不做（边界） |
| AssociateWithFileType | 搜索与导航 | 不做（边界） |
| AttachDirectory | 平台通用编辑器动作 | 不做（边界） |
| AttachProfilerToLocalProcess | 调试与运行 | 不做（边界） |
| AttachProject | 平台通用编辑器动作 | 不做（边界） |
| AutoIndentLines | 平台通用编辑器动作 | 不做（边界） |
| AutorunAllLessons | 平台通用编辑器动作 | 不做（边界） |
| AutorunCurrentLesson | 平台通用编辑器动作 | 不做（边界） |
| AutoShowProcessWindow | 平台通用编辑器动作 | 不做（边界） |
| Back | 搜索与导航 | 已实现 |
| BackendBeControlsDSLShowCase | 搜索与导航 | 不做（边界） |
| BDI.Console.TableResult.Reload | 外部系统与构建 | 不做（边界） |
| BeControlsDSLShowCase | 平台通用编辑器动作 | 不做（边界） |
| BigDataTools.BdiCopyHeaderAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.BdiTableCopyColumnAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.BdiTableCopyRowAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.BdiTableDumpToClipboardAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.BdiTableDumpToFileAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.BdtFullTextSearchAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.CopyAbsolutePathAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.CopyFilePathAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.CopyKeyPathAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.CopyPathFromDriverRootAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.CopyPresignedPathAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.CreateConnectionsAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.CreateFileAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.DeleteAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.DeleteAction.WithIcon | 外部系统与构建 | 不做（边界） |
| BigDataTools.DisableConnectionAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.EditSourceAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.EnableConnectionAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.FindInEditor | 外部系统与构建 | 不做（边界） |
| BigDataTools.FindInTables | 外部系统与构建 | 不做（边界） |
| BigDataTools.MonitoringTabsActions.DeleteAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.MonitoringTabsActions.DisableAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.MonitoringTabsActions.EnableAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.MonitoringTabsActions.OpenSettingsAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.MonitoringTabsActions.RefreshAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.MonitoringTabsActions.RenameAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.MoveFileInfoAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.NewElement | 外部系统与构建 | 不做（边界） |
| BigDataTools.RefreshAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RemoveConnectionsAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RemoveConnectionsAction.WithoutShortcut | 外部系统与构建 | 不做（边界） |
| BigDataTools.RenameConnectionAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RenameFileInfoAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsCopyAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsCreateBucketAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsCutAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsMkdirAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsMkdirAction.WithIcon | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsOpenSettingsAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsOpenViewerAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsPasteAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsSaveToDiskAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsShowFileInfoAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.RfsUploadFromDiskAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.ShowInManagerAction | 外部系统与构建 | 不做（边界） |
| BigDataTools.ViewSourceAction | 外部系统与构建 | 不做（边界） |
| BookmarkOpenTabs | 搜索与导航 | 已实现 |
| BookmarksView.AskBeforeDeletingLists | 搜索与导航 | 已实现 |
| BookmarksView.AutoscrollFromSource | 搜索与导航 | 已实现 |
| BookmarksView.AutoscrollToSource | 搜索与导航 | 已实现 |
| BookmarksView.ChooseType | 搜索与导航 | 已实现 |
| BookmarksView.Create | 搜索与导航 | 已实现 |
| BookmarksView.DefaultGroup | 搜索与导航 | 已实现 |
| BookmarksView.Delete | 搜索与导航 | 已实现 |
| BookmarksView.DeleteType | 搜索与导航 | 已实现 |
| BookmarksView.GroupLineBookmarks | 搜索与导航 | 已实现 |
| BookmarksView.MoveDown | 搜索与导航 | 已实现 |
| BookmarksView.MoveUp | 搜索与导航 | 已实现 |
| BookmarksView.OpenInPreviewTab | 搜索与导航 | 已实现 |
| BookmarksView.Rename | 搜索与导航 | 已实现 |
| BookmarksView.RewriteBookmarkType | 搜索与导航 | 已实现 |
| BookmarksView.ShowPreview | 搜索与导航 | 已实现 |
| BookmarksView.SortGroupBookmarks | 搜索与导航 | 已实现 |
| BraceOrQuoteOut | 平台通用编辑器动作 | 不做（边界） |
| BrowseSpecialPaths | 平台通用编辑器动作 | 不做（边界） |
| BrowseWeb | 平台通用编辑器动作 | 不做（边界） |
| BuildViewFilterSuccessful | 平台通用编辑器动作 | 不做（边界） |
| BuildViewFilterWarnings | 平台通用编辑器动作 | 不做（边界） |
| CallHierarchy | 搜索与导航 | 已实现 |
| CallHierarchy.BaseOnThisMethod | 搜索与导航 | 已实现 |
| CallInlineCompletionAction | 平台通用编辑器动作 | 不做（边界） |
| CallSaul | 平台通用编辑器动作 | 不做（边界） |
| CaptureCPUUsageData | 调试与运行 | 不做（边界） |
| CaptureMemorySnapShot | 调试与运行 | 不做（边界） |
| ChangeCodeStyleScheme | 平台通用编辑器动作 | 不做（边界） |
| ChangeColorScheme | 平台通用编辑器动作 | 不做（边界） |
| ChangeFileEncodingAction | 平台通用编辑器动作 | 不做（边界） |
| ChangeIdeScale | 平台通用编辑器动作 | 不做（边界） |
| ChangeInspectionProfile | 平台通用编辑器动作 | 不做（边界） |
| ChangeKeymap | 平台通用编辑器动作 | 不做（边界） |
| ChangeLaf | 平台通用编辑器动作 | 不做（边界） |
| ChangeSignature | 平台通用编辑器动作 | 不做（边界） |
| ChangeSplitOrientation | 平台通用编辑器动作 | 不做（边界） |
| ChangesView.AddUnversioned | 版本控制与本地历史 | 不做（边界） |
| ChangesView.ApplyPatch | 版本控制与本地历史 | 不做（边界） |
| ChangesView.ApplyPatchFromClipboard | 版本控制与本地历史 | 不做（边界） |
| ChangesView.Browse | 版本控制与本地历史 | 不做（边界） |
| ChangesView.CreatePatch | 版本控制与本地历史 | 不做（边界） |
| ChangesView.CreatePatchFromChanges | 版本控制与本地历史 | 不做（边界） |
| ChangesView.CreatePatchToClipboard | 版本控制与本地历史 | 不做（边界） |
| ChangesView.Edit | 版本控制与本地历史 | 不做（边界） |
| ChangesView.EditSource | 版本控制与本地历史 | 不做（边界） |
| ChangesView.GroupBy.Directory | 版本控制与本地历史 | 不做（边界） |
| ChangesView.GroupBy.Module | 版本控制与本地历史 | 不做（边界） |
| ChangesView.GroupBy.Repository | 版本控制与本地历史 | 不做（边界） |
| ChangesView.Move | 版本控制与本地历史 | 不做（边界） |
| ChangesView.NewChangeList | 版本控制与本地历史 | 不做（边界） |
| ChangesView.Refresh | 版本控制与本地历史 | 不做（边界） |
| ChangesView.RemoveChangeList | 版本控制与本地历史 | 不做（边界） |
| ChangesView.RemoveDeleted | 版本控制与本地历史 | 不做（边界） |
| ChangesView.Rename | 版本控制与本地历史 | 不做（边界） |
| ChangesView.Revert | 版本控制与本地历史 | 不做（边界） |
| ChangesView.RevertFiles | 版本控制与本地历史 | 不做（边界） |
| ChangesView.SaveToShelve | 版本控制与本地历史 | 不做（边界） |
| ChangesView.SelectFile | 版本控制与本地历史 | 不做（边界） |
| ChangesView.SetDefault | 版本控制与本地历史 | 不做（边界） |
| ChangesView.Shelve | 版本控制与本地历史 | 不做（边界） |
| ChangesView.ShelveSilently | 版本控制与本地历史 | 不做（边界） |
| ChangesView.ShowCommitOptions | 版本控制与本地历史 | 不做（边界） |
| ChangesView.ShowIgnored | 版本控制与本地历史 | 不做（边界） |
| ChangesView.SingleClickPreview | 版本控制与本地历史 | 不做（边界） |
| ChangesView.ToggleCommitUi | 版本控制与本地历史 | 不做（边界） |
| ChangesView.UnshelveSilently | 版本控制与本地历史 | 不做（边界） |
| ChangeTemplateDataLanguage | 平台通用编辑器动作 | 不做（边界） |
| ChangeToolWindowLayout | 平台通用编辑器动作 | 不做（边界） |
| ChangeTypeSignature | 平台通用编辑器动作 | 不做（边界） |
| ChangeView | 平台通用编辑器动作 | 不做（边界） |
| chart-demo | 图表与图示 | 不做（边界） |
| Charts.ExportChartToPng | 图表与图示 | 不做（边界） |
| Charts.ShowChartSettings | 图表与图示 | 不做（边界） |
| Charts.ShowSeriesSettings | 图表与图示 | 不做（边界） |
| CheckClassLoading | 平台通用编辑器动作 | 不做（边界） |
| CheckForUpdate | 平台通用编辑器动作 | 不做（边界） |
| CheckIgnoredAndNotExcludedDirectories | 版本控制与本地历史 | 不做（边界） |
| CheckinFiles | 版本控制与本地历史 | 不做（边界） |
| CheckinProject | 版本控制与本地历史 | 不做（边界） |
| CheckStatusForFiles | 版本控制与本地历史 | 不做（边界） |
| CheckSuggestedPlugins | 平台通用编辑器动作 | 不做（边界） |
| CheckVfsSanity | 平台通用编辑器动作 | 不做（边界） |
| CheckVfsSanityInMenu | 平台通用编辑器动作 | 不做（边界） |
| ChooseDebugConfiguration | 调试与运行 | 不做（边界） |
| ChooseRunConfiguration | 调试与运行 | 不做（边界） |
| ChooseRuntime | 平台通用编辑器动作 | 不做（边界） |
| CIDR.Lang.Cpp.GenerateDefinitions | 外部系统与构建 | 不做（边界） |
| ClassNameCompletion | 平台通用编辑器动作 | 不做（边界） |
| CleanupEventsTestSchemeAction | 平台通用编辑器动作 | 不做（边界） |
| ClearAllNotifications | 平台通用编辑器动作 | 不做（边界） |
| ClearIDEStatistics | 平台通用编辑器动作 | 不做（边界） |
| ClickLink | 平台通用编辑器动作 | 不做（边界） |
| CLion.ConfigureCMakeWithAgent | 外部系统与构建 | 不做（边界） |
| CloseActiveTab | 平台通用编辑器动作 | 不做（边界） |
| CloseAllEditors | 平台通用编辑器动作 | 不做（边界） |
| CloseAllEditorsButActive | 平台通用编辑器动作 | 不做（边界） |
| CloseAllNotifications | 平台通用编辑器动作 | 不做（边界） |
| CloseAllProjects | 平台通用编辑器动作 | 不做（边界） |
| CloseAllReadonly | 平台通用编辑器动作 | 不做（边界） |
| CloseAllToTheLeft | 平台通用编辑器动作 | 不做（边界） |
| CloseAllToTheRight | 平台通用编辑器动作 | 不做（边界） |
| CloseAllUnmodifiedEditors | 平台通用编辑器动作 | 不做（边界） |
| CloseAllUnpinnedEditors | 平台通用编辑器动作 | 不做（边界） |
| CloseContent | 平台通用编辑器动作 | 不做（边界） |
| CloseDiffEditor | 平台通用编辑器动作 | 不做（边界） |
| CloseEditor | 平台通用编辑器动作 | 不做（边界） |
| CloseFirstNotification | 平台通用编辑器动作 | 不做（边界） |
| CloseGotItTooltip | 平台通用编辑器动作 | 不做（边界） |
| CloseOtherProjects | 平台通用编辑器动作 | 不做（边界） |
| CloseProject | 平台通用编辑器动作 | 不做（边界） |
| Code.Review.Editor.New.Comment | 平台通用编辑器动作 | 不做（边界） |
| Code.Review.Editor.Show.Diff | 平台通用编辑器动作 | 不做（边界） |
| CodeCleanup | 平台通用编辑器动作 | 不做（边界） |
| CodeCompletion | 平台通用编辑器动作 | 已实现 |
| CodeFloatingToolbar.GotoNextMenu | 外部系统与构建 | 不做（边界） |
| CodeFloatingToolbar.GotoPrevMenu | 外部系统与构建 | 不做（边界） |
| CodeInspection.OnEditor | 调试与运行 | 不做（边界） |
| CodeReview.NextComment | 外部系统与构建 | 不做（边界） |
| CodeReview.PreviousComment | 外部系统与构建 | 不做（边界） |
| CodeVision.ShowMore | 外部系统与构建 | 不做（边界） |
| CodeVisionToggleAction | 外部系统与构建 | 不做（边界） |
| CollapseAll | 平台通用编辑器动作 | 不做（边界） |
| CollapseAllRegions | 平台通用编辑器动作 | 不做（边界） |
| CollapseBlock | 平台通用编辑器动作 | 不做（边界） |
| CollapseDocComments | 平台通用编辑器动作 | 不做（边界） |
| CollapseExpandableComponent | 平台通用编辑器动作 | 不做（边界） |
| CollapseRegion | 平台通用编辑器动作 | 不做（边界） |
| CollapseRegionRecursively | 平台通用编辑器动作 | 不做（边界） |
| CollapseSelection | 平台通用编辑器动作 | 不做（边界） |
| CollapseTreeNode | 平台通用编辑器动作 | 不做（边界） |
| CollapsiblePanel-toggle | 平台通用编辑器动作 | 不做（边界） |
| CollectFUStatisticsAction | 平台通用编辑器动作 | 不做（边界） |
| CollectTroubleshootingInformation | 平台通用编辑器动作 | 不做（边界） |
| CollectZippedLogs | 平台通用编辑器动作 | 不做（边界） |
| ColoredHeaderAction | 平台通用编辑器动作 | 不做（边界） |
| com.intellij.database.actions.ToDatabaseScriptTranslationCopyAction | 外部系统与构建 | 不做（边界） |
| com.intellij.database.actions.ToDatabaseScriptTranslationPreviewAction | 外部系统与构建 | 不做（边界） |
| com.intellij.junie.rpc.ide.chronicles.actions.ListRecentChroniclesAction | 外部系统与构建 | 不做（边界） |
| com.intellij.junie.rpc.ide.core.eap.RevertJunieEapAction | 外部系统与构建 | 不做（边界） |
| com.intellij.junie.rpc.ide.core.eap.SetupJunieEapAction | 外部系统与构建 | 不做（边界） |
| com.intellij.junie.rpc.ide.rpc.pairing.RevokeJunieCliPairingAction | 外部系统与构建 | 不做（边界） |
| com.intellij.junie.rpc.ShowEmbeddedJunieFeedbackDialogAction | 外部系统与构建 | 不做（边界） |
| com.intellij.platform.ijent.community.ui.actions.dashboard.EmulateIjentFreezeAction | 外部系统与构建 | 不做（边界） |
| com.intellij.platform.ijent.community.ui.actions.dashboard.ShowIjentDashboardAction | 外部系统与构建 | 不做（边界） |
| com.intellij.platform.ijent.impl.IjentDockerVerificationAction | 外部系统与构建 | 不做（边界） |
| com.intellij.platform.ijent.impl.IjentLocalVerificationAction | 外部系统与构建 | 不做（边界） |
| com.intellij.platform.ijent.impl.IjentWslVerificationAction | 外部系统与构建 | 不做（边界） |
| com.intellij.platform.ijent.impl.MultiRoutingFileSystemVerificationAction | 外部系统与构建 | 不做（边界） |
| com.intellij.searchEverywhereMl.ranking.core.actions.OpenFeaturesInScratchFileAction | 外部系统与构建 | 不做（边界） |
| com.intellij.searchEverywhereMl.typos.actions.CorpusToFileAction | 外部系统与构建 | 不做（边界） |
| com.intellij.searchEverywhereMl.typos.actions.DumpDictionaryToFileAction | 外部系统与构建 | 不做（边界） |
| CombinedWelcomeRemdevAction | 平台通用编辑器动作 | 不做（边界） |
| CommentByBlockComment | 平台通用编辑器动作 | 已实现 |
| CommentByLineComment | 平台通用编辑器动作 | 已实现 |
| CommittedChanges.Clear | 版本控制与本地历史 | 不做（边界） |
| CommittedChanges.Details | 版本控制与本地历史 | 不做（边界） |
| CommittedChanges.Filter | 版本控制与本地历史 | 不做（边界） |
| CommittedChanges.Refresh | 版本控制与本地历史 | 不做（边界） |
| CommittedChanges.Revert | 版本控制与本地历史 | 不做（边界） |
| CommitView.CloseWindowedFloatingTwOnCommit | 版本控制与本地历史 | 不做（边界） |
| CommitView.ShowOnDoubleClick.EditorPreview | 版本控制与本地历史 | 不做（边界） |
| CommitView.ShowOnDoubleClick.Source | 版本控制与本地历史 | 不做（边界） |
| Compare.LastVersion | 版本控制与本地历史 | 不做（边界） |
| Compare.SameVersion | 版本控制与本地历史 | 不做（边界） |
| Compare.Selected | 版本控制与本地历史 | 不做（边界） |
| Compare.Specified | 版本控制与本地历史 | 不做（边界） |
| CompareBackendAndFrontendHighlighterTrees | 版本控制与本地历史 | 不做（边界） |
| CompareClipboardWithSelection | 版本控制与本地历史 | 不做（边界） |
| CompareFileWithEditor | 版本控制与本地历史 | 不做（边界） |
| CompareKeymaps | 版本控制与本地历史 | 不做（边界） |
| CompareTwoFiles | 版本控制与本地历史 | 不做（边界） |
| Compile | 平台通用编辑器动作 | 不做（边界） |
| CompileDirty | 平台通用编辑器动作 | 不做（边界） |
| CompileProject | 平台通用编辑器动作 | 不做（边界） |
| CompletionQualityStats | 平台通用编辑器动作 | 不做（边界） |
| ComputeVFStatistics | 平台通用编辑器动作 | 不做（边界） |
| ConfigureDefaultSize | 平台通用编辑器动作 | 不做（边界） |
| ConfigureEditorTabs | 平台通用编辑器动作 | 不做（边界） |
| ConfigureEventsSchemeFileAction | 平台通用编辑器动作 | 不做（边界） |
| ConfigureInspectionsAction | 平台通用编辑器动作 | 不做（边界） |
| ConfigureSoftWraps | 平台通用编辑器动作 | 不做（边界） |
| ConnectToRemoteWelcomeButton | 平台通用编辑器动作 | 不做（边界） |
| Console.DbmsOutput | 控制台与 SQL 执行 | 已实现 |
| Console.Execute | 控制台与 SQL 执行 | 已实现 |
| Console.Execute.Multiline | 控制台与 SQL 执行 | 已实现 |
| Console.File.Duplicate | 控制台与 SQL 执行 | 已实现 |
| Console.History.Browse | 控制台与 SQL 执行 | 已实现 |
| Console.History.Next | 控制台与 SQL 执行 | 已实现 |
| Console.History.Previous | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.BrowseHistory | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Cancel | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Debug | 控制台与 SQL 执行 | 不做（边界） |
| Console.Jdbc.Execute | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Execute.2 | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Execute.3 | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Execute.Selection | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.Execute.Snippet | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainAnalyse | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainAnalyse.Raw | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainPlan | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainPlan.CopyToBuffer | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainPlan.Raw | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ExplainPlan.ShowMissing | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.RoleAndWarehouseChooser | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.ToggleParameters | 控制台与 SQL 执行 | 已实现 |
| Console.Jdbc.WorkspaceHint | 控制台与 SQL 执行 | 已实现 |
| Console.Open | 控制台与 SQL 执行 | 已实现 |
| Console.SplitLine | 控制台与 SQL 执行 | 已实现 |
| Console.TableResult.AddColumn | 结果网格 | 已实现 |
| Console.TableResult.AddRow | 结果网格 | 已实现 |
| Console.TableResult.AggregateView | 结果网格 | 已实现 |
| Console.TableResult.ChangeCellEditorFileEncoding | 结果网格 | 已实现 |
| Console.TableResult.ChangeCellEditorLanguage | 结果网格 | 已实现 |
| Console.TableResult.ChangeColumnLanguage | 结果网格 | 已实现 |
| Console.TableResult.ClearCell | 结果网格 | 已实现 |
| Console.TableResult.CloneColumn | 结果网格 | 已实现 |
| Console.TableResult.CloneRow | 结果网格 | 已实现 |
| Console.TableResult.CloseChart | 结果网格 | 已实现 |
| Console.TableResult.ColumnLocalFilter | 结果网格 | 已实现 |
| Console.TableResult.ColumnLocalFilterClearAll | 结果网格 | 已实现 |
| Console.TableResult.ColumnLocalFilterToggle | 结果网格 | 已实现 |
| Console.TableResult.ColumnLocalFilterWithCell | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.CopyNames | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.CopyNamesAndTypes | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.PinSelected | 结果网格 | 已实现 |
| Console.TableResult.ColumnsList.PinUpToHere | 结果网格 | 已实现 |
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
| Console.TableResult.Copy.Csv.Settings | 结果网格 | 已实现 |
| Console.TableResult.Copy.Csv.Settings.ForExport | 结果网格 | 已实现 |
| Console.TableResult.Copy.Csv.Settings.ForImport | 结果网格 | 已实现 |
| Console.TableResult.CopyAggregatorResult | 结果网格 | 已实现 |
| Console.TableResult.CopyColumnName | 结果网格 | 已实现 |
| Console.TableResult.CopyQueryToClipboard | 结果网格 | 已实现 |
| Console.TableResult.CopyQueryToConsole | 结果网格 | 已实现 |
| Console.TableResult.CountRows | 结果网格 | 已实现 |
| Console.TableResult.Csv.SetFirstRowIsHeader | 结果网格 | 已实现 |
| Console.TableResult.CustomizeGridFloatingToolbar | 结果网格 | 已实现 |
| Console.TableResult.DeleteColumns | 结果网格 | 已实现 |
| Console.TableResult.DeleteRows | 结果网格 | 已实现 |
| Console.TableResult.DisableAllAggregators | 结果网格 | 已实现 |
| Console.TableResult.DisableGridFloatingToolbar | 结果网格 | 已实现 |
| Console.TableResult.EditCellAsSqlExpression | 结果网格 | 已实现 |
| Console.TableResult.EditFilterCriteria | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.ArrayGrid.ToggleHideDeleted | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.MoveToBottom | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.MoveToRight | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.Record.ToggleLayout | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.ToggleFormattedMode | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.ToggleSoftWrap | 结果网格 | 已实现 |
| Console.TableResult.EditMaximized.ToggleSqlExpressionMode | 结果网格 | 已实现 |
| Console.TableResult.EditOrdering | 结果网格 | 已实现 |
| Console.TableResult.EditValue | 结果网格 | 已实现 |
| Console.TableResult.EditValueMaximized | 结果网格 | 已实现 |
| Console.TableResult.EnableAllAggregators | 结果网格 | 已实现 |
| Console.TableResult.ExportToClipboard | 结果网格 | 已实现 |
| Console.TableResult.Find | 结果网格 | 已实现 |
| Console.TableResult.FindInGrid | 结果网格 | 已实现 |
| Console.TableResult.FirstPage | 结果网格 | 已实现 |
| Console.TableResult.GoToAggregatorsScriptsDirectory | 结果网格 | 已实现 |
| Console.TableResult.GoToExtractorsScriptsDirectory | 结果网格 | 已实现 |
| Console.TableResult.GotoReferencedResult | 结果网格 | 已实现 |
| Console.TableResult.GotoReferencingResult | 结果网格 | 已实现 |
| Console.TableResult.Header.ChangeColumnLanguage | 结果网格 | 已实现 |
| Console.TableResult.HideColumn | 结果网格 | 已实现 |
| Console.TableResult.HideEditMaximized | 结果网格 | 已实现 |
| Console.TableResult.HideOtherColumns | 结果网格 | 已实现 |
| Console.TableResult.ImportTable | 结果网格 | 已实现 |
| Console.TableResult.InsertRandomUUID | 结果网格 | 已实现 |
| Console.TableResult.LastPage | 结果网格 | 已实现 |
| Console.TableResult.LoadFile | 结果网格 | 已实现 |
| Console.TableResult.LoadFullCell | 结果网格 | 已实现 |
| Console.TableResult.MaximizeEditingCell | 结果网格 | 已实现 |
| Console.TableResult.MoveGridFloatingPaging.EditorToolbar | 结果网格 | 已实现 |
| Console.TableResult.MoveGridFloatingPaging.GridCenter | 结果网格 | 已实现 |
| Console.TableResult.MoveGridFloatingPaging.GridLeft | 结果网格 | 已实现 |
| Console.TableResult.MoveGridFloatingPaging.GridRight | 结果网格 | 已实现 |
| Console.TableResult.NavigateAction | 结果网格 | 已实现 |
| Console.TableResult.NextPage | 结果网格 | 已实现 |
| Console.TableResult.OpenLocalFileAction | 结果网格 | 已实现 |
| Console.TableResult.OpenWebUrlAction | 结果网格 | 已实现 |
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
| Console.TableResult.SetDefault.Fallback | 结果网格 | 已实现 |
| Console.TableResult.SetNull | 结果网格 | 已实现 |
| Console.TableResult.SetNull.Fallback | 结果网格 | 已实现 |
| Console.TableResult.SetSqlExpression.NOW | 结果网格 | 已实现 |
| Console.TableResult.ShowAllColumns | 结果网格 | 已实现 |
| Console.TableResult.ShowChart | 结果网格 | 已实现 |
| Console.TableResult.ShowDumpDialogAction | 结果网格 | 已实现 |
| Console.TableResult.ShowDumpDialogGrid | 结果网格 | 已实现 |
| Console.TableResult.ShowInEditor | 结果网格 | 已实现 |
| Console.TableResult.ShowPaginationAction | 结果网格 | 已实现 |
| Console.TableResult.ShowQuery | 结果网格 | 已实现 |
| Console.TableResult.ShowQueryForResultSet | 结果网格 | 已实现 |
| Console.TableResult.ShowQueryForResultSet.Copy | 结果网格 | 已实现 |
| Console.TableResult.ShowQueryForResultSet.Execute | 结果网格 | 已实现 |
| Console.TableResult.ShowQueryForResultSet.Highlight | 结果网格 | 已实现 |
| Console.TableResult.ShowRecordView | 结果网格 | 已实现 |
| Console.TableResult.SkipComputedColumns | 结果网格 | 已实现 |
| Console.TableResult.SkipGeneratedColumns | 结果网格 | 已实现 |
| Console.TableResult.Submit | 结果网格 | 已实现 |
| Console.TableResult.SubmitAndCommit | 结果网格 | 已实现 |
| Console.TableResult.SwitchTo.ChartView | 结果网格 | 已实现 |
| Console.TableResult.SwitchTo.TableView | 结果网格 | 已实现 |
| Console.TableResult.ToggleFilterComponent | 结果网格 | 已实现 |
| Console.TableResult.ToggleFilters | 结果网格 | 已实现 |
| Console.TableResult.ToggleRecordView | 结果网格 | 已实现 |
| Console.TableResult.ToggleSqlExpressionMode | 结果网格 | 已实现 |
| Console.TableResult.Transpose | 结果网格 | 已实现 |
| Console.TableResult.UnpinAllColumns | 结果网格 | 已实现 |
| Console.TableResult.UnpinColumns | 结果网格 | 已实现 |
| Console.TableResult.ViewAsExtractor | 结果网格 | 已实现 |
| Console.TableResult.ViewAsTable | 结果网格 | 已实现 |
| Console.TableResult.ViewAsTreeTable | 结果网格 | 已实现 |
| Console.Toggle.Notebook.Mode | 控制台与 SQL 执行 | 不做（边界） |
| Console.Toggle.Shorten.Tab.Titles | 控制台与 SQL 执行 | 已实现 |
| Console.Transaction.Commit | 控制台与 SQL 执行 | 已实现 |
| Console.Transaction.Debug.LogTxState | 控制台与 SQL 执行 | 不做（边界） |
| Console.Transaction.RevertAndRollback | 控制台与 SQL 执行 | 已实现 |
| Console.Transaction.Rollback | 控制台与 SQL 执行 | 已实现 |
| ConsoleView.ClearAll | 控制台与 SQL 执行 | 已实现 |
| ConsoleView.FoldLinesLikeThis | 控制台与 SQL 执行 | 已实现 |
| ConsoleView.ShowAsJsonAction | 控制台与 SQL 执行 | 已实现 |
| context.load | 外部系统与构建 | 不做（边界） |
| context.save | 外部系统与构建 | 不做（边界） |
| ContextDebug | 调试与运行 | 不做（边界） |
| ContextHelp | 平台通用编辑器动作 | 不做（边界） |
| ContextRun | 调试与运行 | 不做（边界） |
| ConvertIndentsToSpaces | 平台通用编辑器动作 | 不做（边界） |
| ConvertIndentsToTabs | 平台通用编辑器动作 | 不做（边界） |
| ConvertSchemaAction | 搜索与导航 | 不做（边界） |
| ConvertToMacLineSeparators | 平台通用编辑器动作 | 不做（边界） |
| ConvertToUnixLineSeparators | 平台通用编辑器动作 | 不做（边界） |
| ConvertToWindowsLineSeparators | 平台通用编辑器动作 | 不做（边界） |
| CopyAbsolutePath | 平台通用编辑器动作 | 不做（边界） |
| CopyAsPlainText | 平台通用编辑器动作 | 不做（边界） |
| CopyAsRichText | 平台通用编辑器动作 | 不做（边界） |
| CopyContentRootPath | 平台通用编辑器动作 | 不做（边界） |
| CopyElement | 平台通用编辑器动作 | 不做（边界） |
| CopyFileName | 平台通用编辑器动作 | 不做（边界） |
| CopyPathFromRepositoryRootProvider | 平台通用编辑器动作 | 不做（边界） |
| CopyPaths | 平台通用编辑器动作 | 不做（边界） |
| CopyPathWithLineNumber | 平台通用编辑器动作 | 不做（边界） |
| CopyReference | 平台通用编辑器动作 | 不做（边界） |
| CopySettingsPath | 平台通用编辑器动作 | 不做（边界） |
| CopySourceRootPath | 平台通用编辑器动作 | 不做（边界） |
| CopyTBXReference | 平台通用编辑器动作 | 不做（边界） |
| CopyUiLabel | 平台通用编辑器动作 | 不做（边界） |
| CopyUrl | 平台通用编辑器动作 | 不做（边界） |
| CountVfsFileChildren | 平台通用编辑器动作 | 不做（边界） |
| CreateAllServicesAndExtensions | 平台通用编辑器动作 | 不做（边界） |
| CreateDesktopEntry | 平台通用编辑器动作 | 不做（边界） |
| CreateLauncherScript | 平台通用编辑器动作 | 不做（边界） |
| CsatFeedbackAction | 平台通用编辑器动作 | 不做（边界） |
| CsatFeedbackNextDayAction | 平台通用编辑器动作 | 不做（边界） |
| CustomizeMainToolbarAction | 平台通用编辑器动作 | 不做（边界） |
| CustomizeUI | 平台通用编辑器动作 | 不做（边界） |
| DaemonControlAction | 平台通用编辑器动作 | 不做（边界） |
| Database.DdlEditor.HideDdlOptions | 数据库结构浏览 | 已实现 |
| Database.DdlEditor.ResetDdlOptions | 数据库结构浏览 | 已实现 |
| Database.DdlEditor.Schema.CopyToClipboard | 数据库结构浏览 | 已实现 |
| Database.DdlEditor.Schema.OpenInConsole | 数据库结构浏览 | 已实现 |
| Database.DdlEditor.Schema.SaveToFile | 数据库结构浏览 | 已实现 |
| Database.DdlEditor.ToggleDdlOptionsVisibility | 数据库结构浏览 | 已实现 |
| Database.JoinAcrossDataSources | 数据库结构浏览 | 已实现 |
| Database.Output.ChooseClient | 数据库结构浏览 | 已实现 |
| Database.Output.OpenClientInEditor | 数据库结构浏览 | 已实现 |
| Database.Output.RenameTab | 数据库结构浏览 | 已实现 |
| Database.SendQueryToWorkspaceConsole | 数据库结构浏览 | 已实现 |
| DatabaseView.AddDataSourceFromPath | 数据库结构浏览 | 已实现 |
| DatabaseView.AddDataSourceFromTemplate | 数据库结构浏览 | 已实现 |
| DatabaseView.AddDataSourceFromThat | 数据库结构浏览 | 已实现 |
| DatabaseView.AddDataSourceFromUrl | 数据库结构浏览 | 已实现 |
| DatabaseView.AddDataSourceHere | 数据库结构浏览 | 已实现 |
| DatabaseView.AddDriver | 数据库结构浏览 | 已实现 |
| DatabaseView.AddSchemasAction | 数据库结构浏览 | 已实现 |
| DatabaseView.AddSrcToFiles | 数据库结构浏览 | 已实现 |
| DatabaseView.AddWorkspaceDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.CommentOnObject | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.DisableConstraintsAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.DropForeignKey | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.DropPrimaryKey | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.EnableConstraintsAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.ModifyGrants | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.ModifyObject | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.RecompileAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.RefreshMatViewAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Alterations.TruncateTableAction | 数据库结构浏览 | 已实现 |
| DatabaseView.AssignColor | 数据库结构浏览 | 已实现 |
| DatabaseView.ClearSrcStorage | 数据库结构浏览 | 已实现 |
| DatabaseView.ConfigureLayout | 数据库结构浏览 | 已实现 |
| DatabaseView.ConvertToSubqueryAction | 数据库结构浏览 | 已实现 |
| DatabaseView.CopyAction | 数据库结构浏览 | 已实现 |
| DatabaseView.CopyDdlAction | 数据库结构浏览 | 已实现 |
| DatabaseView.CopyDdlFromDbAction | 数据库结构浏览 | 已实现 |
| DatabaseView.CopyTable | 数据库结构浏览 | 已实现 |
| DatabaseView.CreateDataSourceFromSettings | 数据库结构浏览 | 已实现 |
| DatabaseView.CreateDdlMapping | 数据库结构浏览 | 已实现 |
| DatabaseView.CreateNewFolder | 数据库结构浏览 | 已实现 |
| DatabaseView.DataSourceCopyAction | 数据库结构浏览 | 已实现 |
| DatabaseView.DataSourceCutAction | 数据库结构浏览 | 已实现 |
| DatabaseView.DataSourceFromModel | 数据库结构浏览 | 已实现 |
| DatabaseView.DataSourcePasteAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Ddl.AlterObject | 数据库结构浏览 | 已实现 |
| DatabaseView.DeactivateAction | 数据库结构浏览 | 已实现 |
| DatabaseView.DebugRemoteProcess | 数据库结构浏览 | 不做（边界） |
| DatabaseView.DebugRoutine | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostic.Node | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostic.Recorder | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostic.TweakTheTree | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostics.DiagnosticRefresh | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostics.DropDetailsLevel | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostics.DumpJdbcColumnMetadata | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostics.DumpModel | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostics.JdbcLog | 数据库结构浏览 | 不做（边界） |
| DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic | 数据库结构浏览 | 不做（边界） |
| DatabaseView.DropAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Dump.Native | 数据库结构浏览 | 不做（边界） |
| DatabaseView.DumpToConfiguredSqlDataSource | 数据库结构浏览 | 不做（边界） |
| DatabaseView.DumpToSqlDataSource | 数据库结构浏览 | 不做（边界） |
| DatabaseView.EditExternalDataAction | 数据库结构浏览 | 不做（边界） |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreateDataSource.CreateMSSqlDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreateDataSource.CreateMySQLDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreateDataSource.CreatePostgresDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreateMySqlDemoDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreatePostgresDemoDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.EmptyState.CreateSqliteDemoDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.ExecuteRoutine | 数据库结构浏览 | 已实现 |
| DatabaseView.ExpandColumnList | 数据库结构浏览 | 已实现 |
| DatabaseView.FillCache | 数据库结构浏览 | 已实现 |
| DatabaseView.Filter | 数据库结构浏览 | 已实现 |
| DatabaseView.FilterAction | 数据库结构浏览 | 已实现 |
| DatabaseView.FlipExpressionAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ForceLoadModel | 数据库结构浏览 | 已实现 |
| DatabaseView.ForceRefresh | 数据库结构浏览 | 已实现 |
| DatabaseView.ForceUnloadModel | 数据库结构浏览 | 已实现 |
| DatabaseView.ForestNodeMoveToTheTopLevelAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ForestNodeShiftDownAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ForestNodeShiftLeftAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ForestNodeShiftRightAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ForestNodeShiftUpAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ForgetModelAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ForgetSchemaAction | 数据库结构浏览 | 已实现 |
| DatabaseView.FullTextSearch | 数据库结构浏览 | 已实现 |
| DatabaseView.GoToScriptsDirectory | 数据库结构浏览 | 已实现 |
| DatabaseView.HideSchemasAction | 数据库结构浏览 | 已实现 |
| DatabaseView.ImportDataSources | 数据库结构浏览 | 已实现 |
| DatabaseView.ImportFromSql | 数据库结构浏览 | 已实现 |
| DatabaseView.ImportNew | 数据库结构浏览 | 已实现 |
| DatabaseView.InjectLanguage | 数据库结构浏览 | 已实现 |
| DatabaseView.LayoutSqlDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.LinkedDataSource.ClearMapping | 数据库结构浏览 | 已实现 |
| DatabaseView.LinkedDataSource.CreateDataSource | 数据库结构浏览 | 已实现 |
| DatabaseView.LinkedDataSource.Navigate | 数据库结构浏览 | 已实现 |
| DatabaseView.ModelStatistics | 数据库结构浏览 | 已实现 |
| DatabaseView.MoveToGroup | 数据库结构浏览 | 已实现 |
| DatabaseView.OpenDataSourcesXml | 数据库结构浏览 | 已实现 |
| DatabaseView.OpenDdlInConsole | 数据库结构浏览 | 已实现 |
| DatabaseView.OpenFamilyAction | 数据库结构浏览 | 已实现 |
| DatabaseView.OpenSqlDialects | 数据库结构浏览 | 已实现 |
| DatabaseView.OpenSqlResolutionScopes | 数据库结构浏览 | 已实现 |
| DatabaseView.PropertiesAction | 数据库结构浏览 | 已实现 |
| DatabaseView.QualifyIdentifierAction | 数据库结构浏览 | 已实现 |
| DatabaseView.QuoteIdentifierAction | 数据库结构浏览 | 已实现 |
| DatabaseView.Refresh | 数据库结构浏览 | 已实现 |
| DatabaseView.RefreshFragment | 数据库结构浏览 | 已实现 |
| DatabaseView.Restore.Native | 数据库结构浏览 | 不做（边界） |
| DatabaseView.ScrollFromEditor | 数据库结构浏览 | 已实现 |
| DatabaseView.SetAutoIntrospectionLevelAction | 数据库结构浏览 | 已实现 |
| DatabaseView.SetColor.Propagate | 数据库结构浏览 | 已实现 |
| DatabaseView.SetColor.Settings | 数据库结构浏览 | 已实现 |
| DatabaseView.SetColor.Share | 数据库结构浏览 | 已实现 |
| DatabaseView.SetInheritedIntrospectionLevelAction | 数据库结构浏览 | 已实现 |
| DatabaseView.SetIntrospectionLevel1Action | 数据库结构浏览 | 已实现 |
| DatabaseView.SetIntrospectionLevel2Action | 数据库结构浏览 | 已实现 |
| DatabaseView.SetIntrospectionLevel3Action | 数据库结构浏览 | 已实现 |
| DatabaseView.ShowContentDiff | 数据库结构浏览 | 已实现 |
| DatabaseView.ShowDiff | 数据库结构浏览 | 已实现 |
| DatabaseView.ShowDiff.Configured | 数据库结构浏览 | 已实现 |
| DatabaseView.ShowNewImport | 数据库结构浏览 | 已实现 |
| DatabaseView.ShowScriptDiagnosticTool | 数据库结构浏览 | 不做（边界） |
| DatabaseView.SqlGenerator | 数据库结构浏览 | 已实现 |
| DatabaseView.Tools.RevertChanges | 数据库结构浏览 | 已实现 |
| DatabaseView.Tools.ShowChanges | 数据库结构浏览 | 已实现 |
| DatabaseView.Tools.SubmitChanges | 数据库结构浏览 | 已实现 |
| DatabaseView.UnInjectLanguage | 数据库结构浏览 | 已实现 |
| DatabaseView.UnqualifyIdentifierAction | 数据库结构浏览 | 已实现 |
| DatabaseView.UnquoteIdentifierAction | 数据库结构浏览 | 已实现 |
| DataSharingOptions | 平台通用编辑器动作 | 不做（边界） |
| DataSource.History.Clear | 数据库结构浏览 | 已实现 |
| DataSource.History.Restore.Missing | 数据库结构浏览 | 已实现 |
| DataSource.History.Restore.Removed | 数据库结构浏览 | 已实现 |
| DataViews.Settings | 数据库结构浏览 | 已实现 |
| DataViews.Settings.Appearance | 数据库结构浏览 | 已实现 |
| DDL.Editor.Regenerate | 数据库结构浏览 | 已实现 |
| Debug | 调试与运行 | 不做（边界） |
| Debug.PsiViewer | 调试与运行 | 不做（边界） |
| Debug.PsiViewer.Toggle.UI | 调试与运行 | 不做（边界） |
| DebugClass | 调试与运行 | 不做（边界） |
| Debugger.AddInlineWatch | 调试与运行 | 不做（边界） |
| Debugger.AddToWatch | 调试与运行 | 不做（边界） |
| Debugger.CopyStack | 调试与运行 | 不做（边界） |
| Debugger.EvaluateInConsole | 调试与运行 | 不做（边界） |
| Debugger.FocusOnBreakpoint | 调试与运行 | 不做（边界） |
| Debugger.FocusOnFinish | 调试与运行 | 不做（边界） |
| Debugger.FreezeActiveThreadAction | 调试与运行 | 不做（边界） |
| Debugger.FreezeInactiveThreadsAction | 调试与运行 | 不做（边界） |
| Debugger.FreezeInactiveThreadsAmongSelected | 调试与运行 | 不做（边界） |
| Debugger.FreezeSelectedThreads | 调试与运行 | 不做（边界） |
| Debugger.MarkObject | 调试与运行 | 不做（边界） |
| Debugger.PopFrame | 调试与运行 | 不做（边界） |
| Debugger.RemoveAllBreakpoints | 调试与运行 | 不做（边界） |
| Debugger.RemoveAllBreakpointsInFile | 调试与运行 | 不做（边界） |
| Debugger.RestoreBreakpoint | 调试与运行 | 不做（边界） |
| Debugger.ShowLibraryFrames | 调试与运行 | 不做（边界） |
| Debugger.ShowReferring | 调试与运行 | 不做（边界） |
| Debugger.ThawActiveThreadAction | 调试与运行 | 不做（边界） |
| Debugger.ThawAllThreadsAction | 调试与运行 | 不做（边界） |
| Debugger.ThawSelectedThreads | 调试与运行 | 不做（边界） |
| Debugger.Tree.EvaluateInConsole | 调试与运行 | 不做（边界） |
| DecreaseColumnWidth | 平台通用编辑器动作 | 不做（边界） |
| DecrementWindowHeight | 平台通用编辑器动作 | 不做（边界） |
| DecrementWindowWidth | 平台通用编辑器动作 | 不做（边界） |
| DecryptTraceEvent | 平台通用编辑器动作 | 不做（边界） |
| DelegateMethods | 平台通用编辑器动作 | 不做（边界） |
| DeleteMnemonicFromBookmark | 平台通用编辑器动作 | 不做（边界） |
| DeleteOldAppDirs | 平台通用编辑器动作 | 不做（边界） |
| DeleteRecentFiles | 平台通用编辑器动作 | 不做（边界） |
| DeleteRecentFilesFallback | 平台通用编辑器动作 | 不做（边界） |
| DeleteRunConfiguration | 调试与运行 | 不做（边界） |
| DetachDirectory | 平台通用编辑器动作 | 不做（边界） |
| DetectProjectLeaks | 平台通用编辑器动作 | 不做（边界） |
| Diagram.AnalyzeGraph.AutoClustering | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.DropCentralityValues | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.DropClustering | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.DropFocus | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.FocusOnCycles | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.FocusOnNodeNeighbourhood | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.FocusOnPathsBetweenTwoNodes | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.FocusOnSelectedNodes | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.MeasureCentrality | 图表与图示 | 不做（边界） |
| Diagram.AnalyzeGraph.ShowCharacteristics | 图表与图示 | 不做（边界） |
| Diagram.CopyToClipboardGroup.Dot | 图表与图示 | 不做（边界） |
| Diagram.CopyToClipboardGroup.DotWithPositions | 图表与图示 | 不做（边界） |
| Diagram.CopyToClipboardGroup.Mermaid | 图表与图示 | 不做（边界） |
| Diagram.CopyToClipboardGroup.Plantuml | 图表与图示 | 不做（边界） |
| Diagram.DeleteSelection | 图表与图示 | 不做（边界） |
| Diagram.DeselectAll | 图表与图示 | 不做（边界） |
| Diagram.ExportToFileGroup.Dot | 图表与图示 | 不做（边界） |
| Diagram.ExportToFileGroup.DotWithPositions | 图表与图示 | 不做（边界） |
| Diagram.ExportToFileGroup.Graphml | 图表与图示 | 不做（边界） |
| Diagram.ExportToFileGroup.Mermaid | 图表与图示 | 不做（边界） |
| Diagram.ExportToFileGroup.Mxgraph | 图表与图示 | 不做（边界） |
| Diagram.ExportToFileGroup.Plantuml | 图表与图示 | 不做（边界） |
| Diagram.Layout.CustomLayouter | 图表与图示 | 不做（边界） |
| Diagram.OpenInOnlineEditorGroup.Dot | 图表与图示 | 不做（边界） |
| Diagram.OpenInOnlineEditorGroup.DotWithPositions | 图表与图示 | 不做（边界） |
| Diagram.OpenInOnlineEditorGroup.Graphml | 图表与图示 | 不做（边界） |
| Diagram.OpenInOnlineEditorGroup.Mermaid | 图表与图示 | 不做（边界） |
| Diagram.OpenInOnlineEditorGroup.Mxgraph | 图表与图示 | 不做（边界） |
| Diagram.OpenInOnlineEditorGroup.Plantuml | 图表与图示 | 不做（边界） |
| Diagram.OpenSettings | 图表与图示 | 不做（边界） |
| Diagram.RefreshDataModelManually | 图表与图示 | 不做（边界） |
| Diagram.SearchItemOnWeb | 图表与图示 | 不做（边界） |
| Diagram.SelectAll | 图表与图示 | 不做（边界） |
| Diff.AppendLeftSide | 版本控制与本地历史 | 不做（边界） |
| Diff.AppendRightSide | 版本控制与本地历史 | 不做（边界） |
| Diff.ApplyLeftSide | 版本控制与本地历史 | 不做（边界） |
| Diff.ApplyNonConflicts | 版本控制与本地历史 | 不做（边界） |
| Diff.ApplyNonConflicts.Left | 版本控制与本地历史 | 不做（边界） |
| Diff.ApplyNonConflicts.Right | 版本控制与本地历史 | 不做（边界） |
| Diff.ApplyRightSide | 版本控制与本地历史 | 不做（边界） |
| Diff.ComparePartial.Base.Left | 版本控制与本地历史 | 不做（边界） |
| Diff.ComparePartial.Base.Right | 版本控制与本地历史 | 不做（边界） |
| Diff.ComparePartial.Left.Right | 版本控制与本地历史 | 不做（边界） |
| Diff.CompareWithBase.Left | 版本控制与本地历史 | 不做（边界） |
| Diff.CompareWithBase.Result | 版本控制与本地历史 | 不做（边界） |
| Diff.CompareWithBase.Right | 版本控制与本地历史 | 不做（边界） |
| Diff.FocusOppositePane | 版本控制与本地历史 | 不做（边界） |
| Diff.FocusOppositePaneAndScroll | 版本控制与本地历史 | 不做（边界） |
| Diff.IgnoreLeftSide | 版本控制与本地历史 | 不做（边界） |
| Diff.IgnoreRightSide | 版本控制与本地历史 | 不做（边界） |
| Diff.MagicResolveConflicts | 版本控制与本地历史 | 不做（边界） |
| Diff.NextChange | 版本控制与本地历史 | 不做（边界） |
| Diff.NextConflict | 版本控制与本地历史 | 不做（边界） |
| Diff.OpenDiffInEditor | 版本控制与本地历史 | 不做（边界） |
| Diff.OpenInEditor | 版本控制与本地历史 | 不做（边界） |
| Diff.PrevChange | 版本控制与本地历史 | 不做（边界） |
| Diff.PreviousConflict | 版本控制与本地历史 | 不做（边界） |
| Diff.ResolveConflict | 版本控制与本地历史 | 不做（边界） |
| Diff.ShowDiff | 版本控制与本地历史 | 不做（边界） |
| Diff.ShowInExternalTool | 版本控制与本地历史 | 不做（边界） |
| Diff.ShowSettingsPopup | 版本控制与本地历史 | 不做（边界） |
| Diff.ShowStandaloneDiff | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.CancelComparingNewFilesWithEachOther | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.CompareNewFilesWithEachOtherAction | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.EnableEqual | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.EnableLeft | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.EnableNotEqual | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.EnableRight | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.Exclude | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.MirrorToLeft | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.MirrorToRight | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.SetCopyToLeft | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.SetCopyToRight | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.SetDefault | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.SetDelete | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.SetNoOperation | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.SynchronizeDiff | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.SynchronizeDiff.All | 版本控制与本地历史 | 不做（边界） |
| DirDiffMenu.WarnOnDeletion | 版本控制与本地历史 | 不做（边界） |
| DisableDeclarativeInlayAction | 平台通用编辑器动作 | 不做（边界） |
| DisableInspection | 平台通用编辑器动作 | 不做（边界） |
| DockPinnedMode | 平台通用编辑器动作 | 不做（边界） |
| DockToolWindow | 平台通用编辑器动作 | 不做（边界） |
| DockUnpinnedMode | 平台通用编辑器动作 | 不做（边界） |
| Documentation.Back | 文档与富文本 | 不做（边界） |
| Documentation.EditSource | 文档与富文本 | 不做（边界） |
| Documentation.Forward | 文档与富文本 | 不做（边界） |
| Documentation.KeepTab | 文档与富文本 | 不做（边界） |
| Documentation.ToggleAutoShow | 文档与富文本 | 不做（边界） |
| Documentation.ToggleAutoUpdate | 文档与富文本 | 不做（边界） |
| Documentation.ToggleShowInPopup | 文档与富文本 | 不做（边界） |
| Documentation.ViewExternal | 文档与富文本 | 不做（边界） |
| DomCollectionControl.Add | 平台通用编辑器动作 | 不做（边界） |
| DomCollectionControl.Edit | 平台通用编辑器动作 | 不做（边界） |
| DomCollectionControl.Remove | 平台通用编辑器动作 | 不做（边界） |
| DownloadBackendFileToClient | 平台通用编辑器动作 | 不做（边界） |
| DropAnError | 平台通用编辑器动作 | 不做（边界） |
| DropAnErrorWithAttachments | 平台通用编辑器动作 | 不做（边界） |
| DropAnOutOfMemoryError | 平台通用编辑器动作 | 不做（边界） |
| DropConnectionForShortTime | 平台通用编辑器动作 | 不做（边界） |
| DropPluginError | 平台通用编辑器动作 | 不做（边界） |
| DumbMode | 平台通用编辑器动作 | 不做（边界） |
| DumbModeTremble | 平台通用编辑器动作 | 不做（边界） |
| DumpAllHighlightersAction | 平台通用编辑器动作 | 不做（边界） |
| DumpCodeStyleCache | 平台通用编辑器动作 | 不做（边界） |
| DumpEditorsAction | 平台通用编辑器动作 | 不做（边界） |
| DumpEditorStateInternal | 平台通用编辑器动作 | 不做（边界） |
| DumpExtensions | 平台通用编辑器动作 | 不做（边界） |
| DumpFeaturesTrainerText | 平台通用编辑器动作 | 不做（边界） |
| DumpFoldingAction | 平台通用编辑器动作 | 不做（边界） |
| DumpFormattingModel | 平台通用编辑器动作 | 不做（边界） |
| DumpFrontendPsiAction | 平台通用编辑器动作 | 不做（边界） |
| DumpGutterMarksAction | 平台通用编辑器动作 | 不做（边界） |
| DumpHighlightersAction | 平台通用编辑器动作 | 不做（边界） |
| DumpHighlighterTextWithKeys | 平台通用编辑器动作 | 不做（边界） |
| DumpHintsAction | 平台通用编辑器动作 | 不做（边界） |
| DumpIElementTypes | 平台通用编辑器动作 | 不做（边界） |
| DumpInspectionDescriptions | 平台通用编辑器动作 | 不做（边界） |
| DumpIntentionsDescriptions | 平台通用编辑器动作 | 不做（边界） |
| DumpLoadedInspections | 平台通用编辑器动作 | 不做（边界） |
| DumpLookupElementWeights | 平台通用编辑器动作 | 不做（边界） |
| DumpMLCompletionFeatures | 平台通用编辑器动作 | 不做（边界） |
| DumpPluginDescriptorsAction | 平台通用编辑器动作 | 不做（边界） |
| DumpRunConfigurationTypes | 平台通用编辑器动作 | 不做（边界） |
| DumpScreenConfiguration | 平台通用编辑器动作 | 不做（边界） |
| DumpStickyLinesAction | 平台通用编辑器动作 | 不做（边界） |
| DumpTextAttributeKeysBreakdown | 平台通用编辑器动作 | 不做（边界） |
| DumpTextAttributeTroubleshootingData | 平台通用编辑器动作 | 不做（边界） |
| DumpVfsInfoForExcludedFiles | 平台通用编辑器动作 | 不做（边界） |
| DumpVfsInfoForFsRoot | 平台通用编辑器动作 | 不做（边界） |
| DumpWatchedRoots | 平台通用编辑器动作 | 不做（边界） |
| DuplicatesForm.SendToLeft | 平台通用编辑器动作 | 不做（边界） |
| DuplicatesForm.SendToRight | 平台通用编辑器动作 | 不做（边界） |
| DupLocate | 平台通用编辑器动作 | 不做（边界） |
| EditBookmark | 搜索与导航 | 已实现 |
| EditBreakpoint | 平台通用编辑器动作 | 不做（边界） |
| EditCellPromoAction | 平台通用编辑器动作 | 不做（边界） |
| EditCustomProperties | 平台通用编辑器动作 | 不做（边界） |
| EditCustomVmOptions | 平台通用编辑器动作 | 不做（边界） |
| EditInspectionSettings | 平台通用编辑器动作 | 不做（边界） |
| EditMacros | 平台通用编辑器动作 | 不做（边界） |
| EditorAddCaretPerSelectedLine | 平台通用编辑器动作 | 不做（边界） |
| EditorAddOrRemoveCaret | 平台通用编辑器动作 | 不做（边界） |
| EditorAddRectangularSelectionOnMouseDrag | 平台通用编辑器动作 | 不做（边界） |
| EditorBackSpace | 平台通用编辑器动作 | 不做（边界） |
| EditorBackwardParagraph | 平台通用编辑器动作 | 不做（边界） |
| EditorBackwardParagraphWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorBreadcrumbsHideBoth | 平台通用编辑器动作 | 不做（边界） |
| EditorBreadcrumbsShowAbove | 平台通用编辑器动作 | 不做（边界） |
| EditorBreadcrumbsShowBelow | 平台通用编辑器动作 | 不做（边界） |
| EditorCenterView | 平台通用编辑器动作 | 不做（边界） |
| EditorChooseLookupItem | 平台通用编辑器动作 | 不做（边界） |
| EditorChooseLookupItemCompleteStatement | 平台通用编辑器动作 | 不做（边界） |
| EditorChooseLookupItemDot | 平台通用编辑器动作 | 不做（边界） |
| EditorChooseLookupItemReplace | 平台通用编辑器动作 | 不做（边界） |
| EditorCloneCaretAbove | 平台通用编辑器动作 | 不做（边界） |
| EditorCloneCaretBelow | 平台通用编辑器动作 | 不做（边界） |
| EditorCodeBlockEnd | 平台通用编辑器动作 | 不做（边界） |
| EditorCodeBlockEndWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorCodeBlockStart | 平台通用编辑器动作 | 不做（边界） |
| EditorCodeBlockStartWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorCompleteStatement | 平台通用编辑器动作 | 不做（边界） |
| EditorContextInfo | 平台通用编辑器动作 | 不做（边界） |
| EditorCopy | 平台通用编辑器动作 | 不做（边界） |
| EditorCreateRectangularSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorCreateRectangularSelectionOnMouseDrag | 平台通用编辑器动作 | 不做（边界） |
| EditorCut | 平台通用编辑器动作 | 不做（边界） |
| EditorCutLineBackward | 平台通用编辑器动作 | 不做（边界） |
| EditorCutLineEnd | 平台通用编辑器动作 | 不做（边界） |
| EditorDecreaseFontSize | 平台通用编辑器动作 | 不做（边界） |
| EditorDecreaseFontSizeGlobal | 平台通用编辑器动作 | 不做（边界） |
| EditorDelete | 平台通用编辑器动作 | 不做（边界） |
| EditorDeleteLine | 平台通用编辑器动作 | 已实现 |
| EditorDeleteToLineEnd | 平台通用编辑器动作 | 不做（边界） |
| EditorDeleteToLineStart | 平台通用编辑器动作 | 不做（边界） |
| EditorDeleteToWordEnd | 平台通用编辑器动作 | 不做（边界） |
| EditorDeleteToWordEndInDifferentHumpsMode | 平台通用编辑器动作 | 不做（边界） |
| EditorDeleteToWordStart | 平台通用编辑器动作 | 不做（边界） |
| EditorDeleteToWordStartInDifferentHumpsMode | 平台通用编辑器动作 | 不做（边界） |
| EditorDown | 平台通用编辑器动作 | 不做（边界） |
| EditorDownWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorDuplicate | 平台通用编辑器动作 | 已实现 |
| EditorDuplicateLines | 平台通用编辑器动作 | 不做（边界） |
| EditorEnter | 平台通用编辑器动作 | 不做（边界） |
| EditorEscape | 平台通用编辑器动作 | 不做（边界） |
| EditorFocusGutter | 平台通用编辑器动作 | 不做（边界） |
| EditorForwardParagraph | 平台通用编辑器动作 | 不做（边界） |
| EditorForwardParagraphWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorGutterToggleGlobalIndentLines | 平台通用编辑器动作 | 不做（边界） |
| EditorGutterToggleGlobalLineNumbers | 平台通用编辑器动作 | 不做（边界） |
| EditorGutterToggleGlobalStickyLines | 平台通用编辑器动作 | 不做（边界） |
| EditorHungryBackSpace | 平台通用编辑器动作 | 不做（边界） |
| EditorIncreaseFontSize | 平台通用编辑器动作 | 不做（边界） |
| EditorIncreaseFontSizeGlobal | 平台通用编辑器动作 | 不做（边界） |
| EditorIndentLineOrSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorIndentSelection | 平台通用编辑器动作 | 已实现 |
| EditorJoinLines | 平台通用编辑器动作 | 已实现 |
| EditorKillRegion | 平台通用编辑器动作 | 不做（边界） |
| EditorKillRingSave | 平台通用编辑器动作 | 不做（边界） |
| EditorKillToWordEnd | 平台通用编辑器动作 | 不做（边界） |
| EditorKillToWordStart | 平台通用编辑器动作 | 不做（边界） |
| EditorLeft | 平台通用编辑器动作 | 不做（边界） |
| EditorLeftWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorLineEnd | 平台通用编辑器动作 | 不做（边界） |
| EditorLineEndWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorLineStart | 平台通用编辑器动作 | 不做（边界） |
| EditorLineStartWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorLookupDown | 平台通用编辑器动作 | 不做（边界） |
| EditorLookupSelectionDown | 平台通用编辑器动作 | 不做（边界） |
| EditorLookupSelectionUp | 平台通用编辑器动作 | 不做（边界） |
| EditorLookupUp | 平台通用编辑器动作 | 不做（边界） |
| EditorMatchBrace | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveDownAndScroll | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveDownAndScrollWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveToPageBottom | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveToPageBottomWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveToPageTop | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveToPageTopWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveUpAndScroll | 平台通用编辑器动作 | 不做（边界） |
| EditorMoveUpAndScrollWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorNextWord | 平台通用编辑器动作 | 不做（边界） |
| EditorNextWordInDifferentHumpsMode | 平台通用编辑器动作 | 不做（边界） |
| EditorNextWordInDifferentHumpsModeWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorNextWordWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorPageDown | 平台通用编辑器动作 | 不做（边界） |
| EditorPageDownWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorPageUp | 平台通用编辑器动作 | 不做（边界） |
| EditorPageUpWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorPaste | 平台通用编辑器动作 | 不做（边界） |
| EditorPasteFromX11 | 平台通用编辑器动作 | 不做（边界） |
| EditorPasteSimple | 平台通用编辑器动作 | 不做（边界） |
| EditorPreviousWord | 平台通用编辑器动作 | 不做（边界） |
| EditorPreviousWordInDifferentHumpsMode | 平台通用编辑器动作 | 不做（边界） |
| EditorPreviousWordInDifferentHumpsModeWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorPreviousWordWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorResetFontSize | 平台通用编辑器动作 | 不做（边界） |
| EditorResetFontSizeGlobal | 平台通用编辑器动作 | 不做（边界） |
| EditorReverseLines | 平台通用编辑器动作 | 不做（边界） |
| EditorRight | 平台通用编辑器动作 | 不做（边界） |
| EditorRightWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollBottom | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollDown | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollDownAndMove | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollLeft | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollRight | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollToCenter | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollTop | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollUp | 平台通用编辑器动作 | 不做（边界） |
| EditorScrollUpAndMove | 平台通用编辑器动作 | 不做（边界） |
| EditorSearchSession.NextOccurrenceAction | 平台通用编辑器动作 | 不做（边界） |
| EditorSearchSession.PrevOccurrence | 平台通用编辑器动作 | 不做（边界） |
| EditorSearchSession.ToggleMatchCase | 平台通用编辑器动作 | 不做（边界） |
| EditorSearchSession.ToggleRegex | 平台通用编辑器动作 | 不做（边界） |
| EditorSearchSession.ToggleWholeWordsOnlyAction | 平台通用编辑器动作 | 不做（边界） |
| EditorSelectLine | 平台通用编辑器动作 | 不做（边界） |
| EditorSelectSingleLineAtCaret | 平台通用编辑器动作 | 不做（边界） |
| EditorSelectWord | 平台通用编辑器动作 | 不做（边界） |
| EditorSelectWordAtCurrentCaret | 平台通用编辑器动作 | 不做（边界） |
| EditorSetContentBasedBidiTextDirection | 平台通用编辑器动作 | 不做（边界） |
| EditorSetLtrBidiTextDirection | 平台通用编辑器动作 | 不做（边界） |
| EditorSetRtlBidiTextDirection | 平台通用编辑器动作 | 不做（边界） |
| EditorShowGutterIconTooltip | 平台通用编辑器动作 | 不做（边界） |
| EditorSortLines | 平台通用编辑器动作 | 已实现 |
| EditorSplitLine | 平台通用编辑器动作 | 已实现 |
| EditorStartNewLine | 平台通用编辑器动作 | 不做（边界） |
| EditorStartNewLineBefore | 平台通用编辑器动作 | 不做（边界） |
| EditorStickyConfigure | 平台通用编辑器动作 | 不做（边界） |
| EditorStickyLinesDisable | 平台通用编辑器动作 | 不做（边界） |
| EditorStickyLinesDisableForLang | 平台通用编辑器动作 | 不做（边界） |
| EditorSwapSelectionBoundaries | 平台通用编辑器动作 | 不做（边界） |
| EditorTab | 平台通用编辑器动作 | 不做（边界） |
| EditorTextEnd | 平台通用编辑器动作 | 不做（边界） |
| EditorTextEndWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorTextStart | 平台通用编辑器动作 | 不做（边界） |
| EditorTextStartWithSelection | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleCase | 平台通用编辑器动作 | 已实现 |
| EditorToggleColumnMode | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleInsertState | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleShowBreadcrumbs | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleShowGutterIcons | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleShowIndentLines | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleShowLineNumbers | 平台通用编辑器动作 | 已实现 |
| EditorToggleShowWhitespaces | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleStickySelection | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleUseSoftWraps | 平台通用编辑器动作 | 不做（边界） |
| EditorToggleUseSoftWrapsInPreview | 平台通用编辑器动作 | 不做（边界） |
| EditorTranspose | 平台通用编辑器动作 | 不做（边界） |
| EditorUnindentSelection | 平台通用编辑器动作 | 已实现 |
| EditorUniqueLines | 平台通用编辑器动作 | 不做（边界） |
| EditorUnSelectWord | 平台通用编辑器动作 | 不做（边界） |
| EditorUp | 平台通用编辑器动作 | 不做（边界） |
| EditorUpWithSelection | 平台通用编辑器动作 | 不做（边界） |
| editRunConfigurations | 平台通用编辑器动作 | 不做（边界） |
| EditSource | 平台通用编辑器动作 | 不做（边界） |
| EditSourceInNewWindow | 平台通用编辑器动作 | 不做（边界） |
| EditSourceNotInEditor | 平台通用编辑器动作 | 不做（边界） |
| EditTestSchemeAction | 平台通用编辑器动作 | 不做（边界） |
| EmacsStyleIndent | 平台通用编辑器动作 | 不做（边界） |
| EmmetNextEditPoint | 平台通用编辑器动作 | 不做（边界） |
| EmmetPreview | 平台通用编辑器动作 | 不做（边界） |
| EmmetPreviousEditPoint | 平台通用编辑器动作 | 不做（边界） |
| EmmetUpdateTag | 平台通用编辑器动作 | 不做（边界） |
| EmojiAndSymbols | 平台通用编辑器动作 | 不做（边界） |
| EmojiPicker.Open | 外部系统与构建 | 不做（边界） |
| EnableCommandCompletion | 平台通用编辑器动作 | 不做（边界） |
| EnableMetalRendering | 平台通用编辑器动作 | 不做（边界） |
| EnableWayland | 平台通用编辑器动作 | 不做（边界） |
| EnterMonolithMode | 平台通用编辑器动作 | 不做（边界） |
| EnterSplitMode | 平台通用编辑器动作 | 不做（边界） |
| EscapeEntities | 平台通用编辑器动作 | 不做（边界） |
| EvaluateExpression | 平台通用编辑器动作 | 不做（边界） |
| ExcludeFromProjectAction | 平台通用编辑器动作 | 不做（边界） |
| ExecutionTargets | 平台通用编辑器动作 | 不做（边界） |
| Exit | 平台通用编辑器动作 | 不做（边界） |
| ExpandAll | 平台通用编辑器动作 | 不做（边界） |
| ExpandAllRegions | 平台通用编辑器动作 | 不做（边界） |
| ExpandAllToLevel1 | 平台通用编辑器动作 | 不做（边界） |
| ExpandAllToLevel2 | 平台通用编辑器动作 | 不做（边界） |
| ExpandAllToLevel3 | 平台通用编辑器动作 | 不做（边界） |
| ExpandAllToLevel4 | 平台通用编辑器动作 | 不做（边界） |
| ExpandAllToLevel5 | 平台通用编辑器动作 | 不做（边界） |
| ExpandCollapseToggleAction | 平台通用编辑器动作 | 不做（边界） |
| ExpandDocComments | 平台通用编辑器动作 | 不做（边界） |
| ExpandExpandableComponent | 平台通用编辑器动作 | 不做（边界） |
| ExpandLiveTemplateByTab | 平台通用编辑器动作 | 不做（边界） |
| ExpandLiveTemplateCustom | 平台通用编辑器动作 | 不做（边界） |
| ExpandRecursively | 平台通用编辑器动作 | 不做（边界） |
| ExpandRegion | 平台通用编辑器动作 | 不做（边界） |
| ExpandRegionRecursively | 平台通用编辑器动作 | 不做（边界） |
| ExpandToLevel1 | 平台通用编辑器动作 | 不做（边界） |
| ExpandToLevel2 | 平台通用编辑器动作 | 不做（边界） |
| ExpandToLevel3 | 平台通用编辑器动作 | 不做（边界） |
| ExpandToLevel4 | 平台通用编辑器动作 | 不做（边界） |
| ExpandToLevel5 | 平台通用编辑器动作 | 不做（边界） |
| ExpandTreeNode | 平台通用编辑器动作 | 不做（边界） |
| ExportSettings | 平台通用编辑器动作 | 不做（边界） |
| ExportTestResults | 平台通用编辑器动作 | 不做（边界） |
| ExportToHTML | 平台通用编辑器动作 | 不做（边界） |
| ExportToTextFile | 平台通用编辑器动作 | 不做（边界） |
| ExpressionTypeInfo | 平台通用编辑器动作 | 不做（边界） |
| ExternalJavaDoc | 文档与富文本 | 不做（边界） |
| ExternalSystem.AfterCompile | 外部系统与构建 | 不做（边界） |
| ExternalSystem.AfterRebuild | 外部系统与构建 | 不做（边界） |
| ExternalSystem.AfterSync | 外部系统与构建 | 不做（边界） |
| ExternalSystem.AssignRunConfigurationShortcut | 外部系统与构建 | 不做（边界） |
| ExternalSystem.AssignShortcut | 外部系统与构建 | 不做（边界） |
| ExternalSystem.BeforeCompile | 外部系统与构建 | 不做（边界） |
| ExternalSystem.BeforeRebuild | 外部系统与构建 | 不做（边界） |
| ExternalSystem.BeforeRun | 外部系统与构建 | 不做（边界） |
| ExternalSystem.BeforeSync | 外部系统与构建 | 不做（边界） |
| ExternalSystem.CollapseAll | 外部系统与构建 | 不做（边界） |
| ExternalSystem.DetachProject | 外部系统与构建 | 不做（边界） |
| ExternalSystem.EditRunConfiguration | 外部系统与构建 | 不做（边界） |
| ExternalSystem.ExpandAll | 外部系统与构建 | 不做（边界） |
| ExternalSystem.GroupModules | 外部系统与构建 | 不做（边界） |
| ExternalSystem.GroupTasks | 外部系统与构建 | 不做（边界） |
| ExternalSystem.HideProjectRefreshAction | 外部系统与构建 | 不做（边界） |
| ExternalSystem.IgnoreProject | 外部系统与构建 | 不做（边界） |
| ExternalSystem.OpenConfig | 外部系统与构建 | 不做（边界） |
| ExternalSystem.OpenTasksActivationManager | 外部系统与构建 | 不做（边界） |
| ExternalSystem.ProjectRefreshAction | 外部系统与构建 | 不做（边界） |
| ExternalSystem.RefreshAllProjects | 外部系统与构建 | 不做（边界） |
| ExternalSystem.RefreshProject | 外部系统与构建 | 不做（边界） |
| ExternalSystem.RemoveRunConfiguration | 外部系统与构建 | 不做（边界） |
| ExternalSystem.RunTask | 外部系统与构建 | 不做（边界） |
| ExternalSystem.SelectProjectDataToImport | 外部系统与构建 | 不做（边界） |
| ExternalSystem.ShowCommonSettings | 外部系统与构建 | 不做（边界） |
| ExternalSystem.ShowIgnored | 外部系统与构建 | 不做（边界） |
| ExternalSystem.ShowInheritedTasks | 外部系统与构建 | 不做（边界） |
| ExternalSystem.ShowSettings | 外部系统与构建 | 不做（边界） |
| ExtractClass | 平台通用编辑器动作 | 不做（边界） |
| ExtractInclude | 平台通用编辑器动作 | 不做（边界） |
| ExtractInterface | 搜索与导航 | 不做（边界） |
| ExtractMethod | 平台通用编辑器动作 | 不做（边界） |
| ExtractModule | 平台通用编辑器动作 | 不做（边界） |
| ExtractSuperclass | 搜索与导航 | 不做（边界） |
| FileChooser.Delete | 外部系统与构建 | 不做（边界） |
| FileChooser.GoBackward | 外部系统与构建 | 不做（边界） |
| FileChooser.GoForward | 外部系统与构建 | 不做（边界） |
| FileChooser.GotoDesktop | 外部系统与构建 | 不做（边界） |
| FileChooser.GotoHome | 外部系统与构建 | 不做（边界） |
| FileChooser.GotoModule | 外部系统与构建 | 不做（边界） |
| FileChooser.GoToParent | 外部系统与构建 | 不做（边界） |
| FileChooser.GotoProject | 外部系统与构建 | 不做（边界） |
| FileChooser.GoToRoot | 外部系统与构建 | 不做（边界） |
| FileChooser.GoToWslHome | 外部系统与构建 | 不做（边界） |
| FileChooser.LightEditGotoOpenedFile | 外部系统与构建 | 不做（边界） |
| FileChooser.NewFile | 外部系统与构建 | 不做（边界） |
| FileChooser.NewFolder | 外部系统与构建 | 不做（边界） |
| FileChooser.Refresh | 外部系统与构建 | 不做（边界） |
| FileChooser.ShowHidden | 外部系统与构建 | 不做（边界） |
| FileChooser.ToggleDetection | 外部系统与构建 | 不做（边界） |
| FileChooser.TogglePathBar | 外部系统与构建 | 不做（边界） |
| FileEditor.ImportToDatabase | 外部系统与构建 | 不做（边界） |
| FileEditor.OpenDataEditor | 外部系统与构建 | 不做（边界） |
| FileEditor.OpenDataViewer | 外部系统与构建 | 不做（边界） |
| FileHistory.AnnotateRevision | 版本控制与本地历史 | 不做（边界） |
| FileStructurePopup | 搜索与导航 | 已实现 |
| FileTransferSimulation | 平台通用编辑器动作 | 不做（边界） |
| FillParagraph | 平台通用编辑器动作 | 不做（边界） |
| Find | 平台通用编辑器动作 | 不做（边界） |
| FindInPath | 平台通用编辑器动作 | 不做（边界） |
| FindNext | 平台通用编辑器动作 | 不做（边界） |
| FindPrevious | 平台通用编辑器动作 | 不做（边界） |
| FindPrevWordAtCaret | 平台通用编辑器动作 | 不做（边界） |
| FindSelectionInPath | 平台通用编辑器动作 | 不做（边界） |
| FindUsages | 搜索与导航 | 已实现 |
| FindUsagesInFile | 搜索与导航 | 已实现 |
| FindWordAtCaret | 平台通用编辑器动作 | 不做（边界） |
| FitColumnWidthToViewport | 平台通用编辑器动作 | 不做（边界） |
| FixCellPromoAction | 平台通用编辑器动作 | 不做（边界） |
| FixDocComment | 平台通用编辑器动作 | 不做（边界） |
| FixLineSeparators | 平台通用编辑器动作 | 不做（边界） |
| Floating.CodeToolbar.Disable | 外部系统与构建 | 不做（边界） |
| Floating.CodeToolbar.SurroundWithIf | 外部系统与构建 | 不做（边界） |
| Floating.CodeToolbar.SurroundWithTryCatch | 外部系统与构建 | 不做（边界） |
| Floating.CodeToolbar.SurroundWithTryCatchFinally | 外部系统与构建 | 不做（边界） |
| FloatMode | 平台通用编辑器动作 | 不做（边界） |
| FocusEditor | 平台通用编辑器动作 | 不做（边界） |
| FocusMainToolbar | 平台通用编辑器动作 | 不做（边界） |
| FocusStatusBar | 平台通用编辑器动作 | 不做（边界） |
| fontEditorPreview.ToggleBoldFont | 外部系统与构建 | 不做（边界） |
| ForceIndexRebuild | 平台通用编辑器动作 | 不做（边界） |
| ForceIndexRescanning | 平台通用编辑器动作 | 不做（边界） |
| ForceReconnect | 平台通用编辑器动作 | 不做（边界） |
| ForceRefresh | 平台通用编辑器动作 | 不做（边界） |
| ForceRunToCursor | 调试与运行 | 不做（边界） |
| ForceStepInto | 平台通用编辑器动作 | 不做（边界） |
| ForceStepOver | 调试与运行 | 不做（边界） |
| ForgetToolboxWasOpenedAction | 平台通用编辑器动作 | 不做（边界） |
| Forward | 搜索与导航 | 已实现 |
| ForwardPortAction | 搜索与导航 | 不做（边界） |
| ForwardPortAndNavigateInBrowser | 搜索与导航 | 不做（边界） |
| FrequentBackgroundReadAction | 平台通用编辑器动作 | 不做（边界） |
| FrequentBackgroundWriteAction | 平台通用编辑器动作 | 不做（边界） |
| Frontend.ChangesView.GroupBy.Directory | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.GroupBy.Module | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.GroupBy.Repository | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.Shelf.CreatePatchFromChanges | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.Shelf.CreatePatchFromChanges.Clipboard | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.Shelf.ImportFromPatches | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.Shelf.Rename | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.Shelf.Restore | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.ShowDiff | 外部系统与构建 | 不做（边界） |
| Frontend.ChangesView.UnshelveSilently | 外部系统与构建 | 不做（边界） |
| Frontend.Delete.Action | 外部系统与构建 | 不做（边界） |
| Frontend.EditSource | 外部系统与构建 | 不做（边界） |
| Frontend.ShelveChanges.UnshelveWithDialog | 外部系统与构建 | 不做（边界） |
| Frontend.Vcs.CompareWithLocal | 外部系统与构建 | 不做（边界） |
| Frontend.Vcs.ShowStandaloneDiff.window | 外部系统与构建 | 不做（边界） |
| FullLine.CommitMessageCompletionOptInSurveyAction | 平台通用编辑器动作 | 不做（边界） |
| FullLine.GenerateContextAction | 平台通用编辑器动作 | 不做（边界） |
| FullLine.ShowFeedbackDialogsAction | 平台通用编辑器动作 | 不做（边界） |
| FullLine.ShowSettingsAction | 平台通用编辑器动作 | 不做（边界） |
| FullyExpandTreeNode | 平台通用编辑器动作 | 不做（边界） |
| Generate | 平台通用编辑器动作 | 不做（边界） |
| GenerateCoverageReport | 调试与运行 | 不做（边界） |
| GenerateEventsScheme | 平台通用编辑器动作 | 不做（边界） |
| GenerateXmlTag | 平台通用编辑器动作 | 不做（边界） |
| Git.Add | 版本控制与本地历史 | 不做（边界） |
| Git.AddCommitToRemoteBranch | 版本控制与本地历史 | 不做（边界） |
| Git.Branches | 版本控制与本地历史 | 不做（边界） |
| git.branches.group.by.directory | 版本控制与本地历史 | 不做（边界） |
| git.branches.group.by.repository | 版本控制与本地历史 | 不做（边界） |
| Git.Branches.Popup.Fetch | 版本控制与本地历史 | 不做（边界） |
| git.branches.popup.filter.by.action | 版本控制与本地历史 | 不做（边界） |
| git.branches.popup.filter.by.repository | 版本控制与本地历史 | 不做（边界） |
| git.branches.popup.resize | 版本控制与本地历史 | 不做（边界） |
| git.branches.show.recent | 版本控制与本地历史 | 不做（边界） |
| git.branches.show.tags | 版本控制与本地历史 | 不做（边界） |
| Git.BrowseRepoAtRevision | 版本控制与本地历史 | 不做（边界） |
| Git.ChangesView.AcceptTheirs | 版本控制与本地历史 | 不做（边界） |
| Git.ChangesView.AcceptYours | 版本控制与本地历史 | 不做（边界） |
| Git.ChangesView.Merge | 版本控制与本地历史 | 不做（边界） |
| Git.Checkout.Update | 版本控制与本地历史 | 不做（边界） |
| Git.CheckoutRevision | 版本控制与本地历史 | 不做（边界） |
| Git.CherryPick.Abort | 版本控制与本地历史 | 不做（边界） |
| Git.CherryPick.Continue | 版本控制与本地历史 | 不做（边界） |
| Git.Cleanup.Branches | 版本控制与本地历史 | 不做（边界） |
| Git.Clone | 版本控制与本地历史 | 不做（边界） |
| Git.Commit.And.Push.Executor | 版本控制与本地历史 | 不做（边界） |
| Git.Commit.Stage | 版本控制与本地历史 | 不做（边界） |
| Git.CompareWithBranch | 版本控制与本地历史 | 不做（边界） |
| Git.Configure.Remotes | 版本控制与本地历史 | 不做（边界） |
| Git.CreateNewBranch | 版本控制与本地历史 | 不做（边界） |
| Git.CreateNewBranch.FromCommit | 版本控制与本地历史 | 不做（边界） |
| Git.CreateNewTag | 版本控制与本地历史 | 不做（边界） |
| Git.CreateNewWorkingTree | 版本控制与本地历史 | 不做（边界） |
| Git.Drop.Commits | 版本控制与本地历史 | 不做（边界） |
| Git.Drop.Selected.Changes | 版本控制与本地历史 | 不做（边界） |
| Git.Fetch | 版本控制与本地历史 | 不做（边界） |
| Git.FindMergedLocalBranches | 版本控制与本地历史 | 不做（边界） |
| Git.Fixup.To.Commit | 版本控制与本地历史 | 不做（边界） |
| Git.Init | 版本控制与本地历史 | 不做（边界） |
| Git.InMemory.Extract.Selected.Changes | 版本控制与本地历史 | 不做（边界） |
| Git.Interactive.Rebase | 版本控制与本地历史 | 不做（边界） |
| Git.Log | 版本控制与本地历史 | 不做（边界） |
| Git.Log.Branches.Change.Branch.Filter | 版本控制与本地历史 | 不做（边界） |
| Git.Log.Branches.Change.Branch.Filter.On.Selection | 版本控制与本地历史 | 不做（边界） |
| Git.Log.Branches.Navigate.Log.To.Branch.On.Selection | 版本控制与本地历史 | 不做（边界） |
| Git.Log.Branches.Navigate.Log.To.Selected.Branch | 版本控制与本地历史 | 不做（边界） |
| Git.Log.Hide.Branches | 版本控制与本地历史 | 不做（边界） |
| Git.Log.HighlightCherryPickedCommits | 版本控制与本地历史 | 不做（边界） |
| Git.Log.Show.Command | 版本控制与本地历史 | 不做（边界） |
| Git.Merge | 版本控制与本地历史 | 不做（边界） |
| Git.Merge.Abort | 版本控制与本地历史 | 不做（边界） |
| Git.Merge.Commit | 版本控制与本地历史 | 不做（边界） |
| Git.New.Branch.In.Log | 版本控制与本地历史 | 不做（边界） |
| Git.OpenExcludeFile | 版本控制与本地历史 | 不做（边界） |
| Git.PrefillRecentPushTargets | 版本控制与本地历史 | 不做（边界） |
| Git.Pull | 版本控制与本地历史 | 不做（边界） |
| Git.PushSelectedCommits | 版本控制与本地历史 | 不做（边界） |
| Git.PushUpToCommit | 版本控制与本地历史 | 不做（边界） |
| Git.Rebase | 版本控制与本地历史 | 不做（边界） |
| Git.Rebase.Abort | 版本控制与本地历史 | 不做（边界） |
| Git.Rebase.Continue | 版本控制与本地历史 | 不做（边界） |
| Git.Rebase.Skip | 版本控制与本地历史 | 不做（边界） |
| Git.Ref.Compare.With | 版本控制与本地历史 | 不做（边界） |
| Git.Ref.Diff.With.Local | 版本控制与本地历史 | 不做（边界） |
| Git.Rename.Local.Branch | 版本控制与本地历史 | 不做（边界） |
| Git.Reset | 版本控制与本地历史 | 不做（边界） |
| Git.Reset.In.Log | 版本控制与本地历史 | 不做（边界） |
| Git.ResolveConflicts | 版本控制与本地历史 | 不做（边界） |
| Git.Revert.Abort | 版本控制与本地历史 | 不做（边界） |
| Git.Revert.In.Log | 版本控制与本地历史 | 不做（边界） |
| Git.RevertResolved | 版本控制与本地历史 | 不做（边界） |
| Git.Reword.Commit | 版本控制与本地历史 | 不做（边界） |
| Git.Show.Stage | 版本控制与本地历史 | 不做（边界） |
| Git.Show.Stash | 版本控制与本地历史 | 不做（边界） |
| Git.Show.WorkingTrees | 版本控制与本地历史 | 不做（边界） |
| Git.ShowBranches | 版本控制与本地历史 | 不做（边界） |
| Git.Squash.Commits | 版本控制与本地历史 | 不做（边界） |
| Git.Squash.Into.Commit | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.AcceptTheirs | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.AcceptYours | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Add | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Add.All | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Add.No.Content | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Add.Tracked | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Compare.Local.Staged | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Compare.Staged.Head | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Compare.Staged.Local | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Compare.Three.Versions | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Disable | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Enable | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Merge | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Reset | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Revert | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Show.Local | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Show.Staged | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.Stash.Files | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.ThreeSideDiff | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.ToggleCommitAll | 版本控制与本地历史 | 不做（边界） |
| Git.Stage.ToggleIgnored | 版本控制与本地历史 | 不做（边界） |
| Git.Stash | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.Apply | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.Clear | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.Drop | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.Pop | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.Refresh | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.Silently | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.Toggle.Split.Preview | 版本控制与本地历史 | 不做（边界） |
| Git.Stash.UnstashAs | 版本控制与本地历史 | 不做（边界） |
| Git.Tag | 版本控制与本地历史 | 不做（边界） |
| Git.Tag.Push | 版本控制与本地历史 | 不做（边界） |
| Git.Toolbar.ShowMoreActions | 版本控制与本地历史 | 不做（边界） |
| Git.Uncommit | 版本控制与本地历史 | 不做（边界） |
| Git.Unshallow | 版本控制与本地历史 | 不做（边界） |
| Git.Unstash | 版本控制与本地历史 | 不做（边界） |
| git.update.force.pushed.branch | 版本控制与本地历史 | 不做（边界） |
| Git.WorkingTrees.Open | 版本控制与本地历史 | 不做（边界） |
| Git.WorkingTrees.OpenReview | 版本控制与本地历史 | 不做（边界） |
| Git.WorkingTrees.Prune | 版本控制与本地历史 | 不做（边界） |
| Git.WorkingTrees.Refresh | 版本控制与本地历史 | 不做（边界） |
| Git.WorkingTrees.Remove | 版本控制与本地历史 | 不做（边界） |
| Git.WorkingTrees.ToggleLock | 版本控制与本地历史 | 不做（边界） |
| git4idea.commands.TestGitHttpLoginDialogAction | 版本控制与本地历史 | 不做（边界） |
| GoGenerateFileAction | 平台通用编辑器动作 | 不做（边界） |
| GotoAction | 平台通用编辑器动作 | 不做（边界） |
| GotoBookmark0 | 搜索与导航 | 已实现 |
| GotoBookmark1 | 搜索与导航 | 已实现 |
| GotoBookmark2 | 搜索与导航 | 已实现 |
| GotoBookmark3 | 搜索与导航 | 已实现 |
| GotoBookmark4 | 搜索与导航 | 已实现 |
| GotoBookmark5 | 搜索与导航 | 已实现 |
| GotoBookmark6 | 搜索与导航 | 已实现 |
| GotoBookmark7 | 搜索与导航 | 已实现 |
| GotoBookmark8 | 搜索与导航 | 已实现 |
| GotoBookmark9 | 搜索与导航 | 已实现 |
| GotoBookmarkA | 搜索与导航 | 已实现 |
| GotoBookmarkB | 搜索与导航 | 已实现 |
| GotoBookmarkC | 搜索与导航 | 已实现 |
| GotoBookmarkD | 搜索与导航 | 已实现 |
| GotoBookmarkE | 搜索与导航 | 已实现 |
| GotoBookmarkF | 搜索与导航 | 已实现 |
| GotoBookmarkG | 搜索与导航 | 已实现 |
| GotoBookmarkH | 搜索与导航 | 已实现 |
| GotoBookmarkI | 搜索与导航 | 已实现 |
| GotoBookmarkJ | 搜索与导航 | 已实现 |
| GotoBookmarkK | 搜索与导航 | 已实现 |
| GotoBookmarkL | 搜索与导航 | 已实现 |
| GotoBookmarkM | 搜索与导航 | 已实现 |
| GotoBookmarkN | 搜索与导航 | 已实现 |
| GotoBookmarkO | 搜索与导航 | 已实现 |
| GotoBookmarkP | 搜索与导航 | 已实现 |
| GotoBookmarkQ | 搜索与导航 | 已实现 |
| GotoBookmarkR | 搜索与导航 | 已实现 |
| GotoBookmarkS | 搜索与导航 | 已实现 |
| GotoBookmarkT | 搜索与导航 | 已实现 |
| GotoBookmarkU | 搜索与导航 | 已实现 |
| GotoBookmarkV | 搜索与导航 | 已实现 |
| GotoBookmarkW | 搜索与导航 | 已实现 |
| GotoBookmarkX | 搜索与导航 | 已实现 |
| GotoBookmarkY | 搜索与导航 | 已实现 |
| GotoBookmarkZ | 搜索与导航 | 已实现 |
| GotoChangedFile | 平台通用编辑器动作 | 不做（边界） |
| GotoClass | 平台通用编辑器动作 | 不做（边界） |
| GotoCustomRegion | 平台通用编辑器动作 | 不做（边界） |
| GotoDatabaseObject | 搜索与导航 | 已实现 |
| GotoDeclaration | 平台通用编辑器动作 | 不做（边界） |
| GotoDeclarationOnly | 平台通用编辑器动作 | 不做（边界） |
| GotoFile | 平台通用编辑器动作 | 不做（边界） |
| GotoImplementation | 平台通用编辑器动作 | 不做（边界） |
| GoToLastTab | 平台通用编辑器动作 | 不做（边界） |
| GotoLine | 平台通用编辑器动作 | 已实现 |
| GoToLinkTarget | 平台通用编辑器动作 | 不做（边界） |
| GotoNextBookmark | 平台通用编辑器动作 | 已实现 |
| GotoNextBookmarkInEditor | 平台通用编辑器动作 | 不做（边界） |
| GotoNextElementUnderCaretUsage | 平台通用编辑器动作 | 不做（边界） |
| GotoNextError | 搜索与导航 | 已实现 |
| GotoPrevElementUnderCaretUsage | 平台通用编辑器动作 | 不做（边界） |
| GotoPreviousBookmark | 平台通用编辑器动作 | 已实现 |
| GotoPreviousBookmarkInEditor | 平台通用编辑器动作 | 不做（边界） |
| GotoPreviousError | 搜索与导航 | 已实现 |
| GotoRelated | 平台通用编辑器动作 | 不做（边界） |
| GotoRow | 平台通用编辑器动作 | 不做（边界） |
| GotoSuperMethod | 搜索与导航 | 不做（边界） |
| GotoSymbol | 平台通用编辑器动作 | 不做（边界） |
| GoToTab1 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab2 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab3 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab4 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab5 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab6 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab7 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab8 | 平台通用编辑器动作 | 不做（边界） |
| GoToTab9 | 平台通用编辑器动作 | 不做（边界） |
| GotoTest | 平台通用编辑器动作 | 不做（边界） |
| GotoTypeDeclaration | 平台通用编辑器动作 | 不做（边界） |
| gpg.agent.configuration | 版本控制与本地历史 | 不做（边界） |
| Graph.ActualSize | 图表与图示 | 不做（边界） |
| Graph.AlignNodes.Bottom | 图表与图示 | 不做（边界） |
| Graph.AlignNodes.Center | 图表与图示 | 不做（边界） |
| Graph.AlignNodes.Left | 图表与图示 | 不做（边界） |
| Graph.AlignNodes.Middle | 图表与图示 | 不做（边界） |
| Graph.AlignNodes.Right | 图表与图示 | 不做（边界） |
| Graph.AlignNodes.Top | 图表与图示 | 不做（边界） |
| Graph.ApplyCurrentLayout | 图表与图示 | 不做（边界） |
| Graph.CopyDiagramSelectionToClipboard | 图表与图示 | 不做（边界） |
| Graph.CopyEntireDiagramToClipboard | 图表与图示 | 不做（边界） |
| Graph.Current.Node.Dependencies.Filter | 图表与图示 | 不做（边界） |
| Graph.Delete | 图表与图示 | 不做（边界） |
| Graph.DistributeNodes.Horizontally | 图表与图示 | 不做（边界） |
| Graph.DistributeNodes.Vertically | 图表与图示 | 不做（边界） |
| Graph.EdgeRealizer.ArcEdgeRealizer | 图表与图示 | 不做（边界） |
| Graph.EdgeRealizer.BezierEdgeRealizer | 图表与图示 | 不做（边界） |
| Graph.EdgeRealizer.QuadCurveEdgeRealizer | 图表与图示 | 不做（边界） |
| Graph.EdgeRealizer.SmoothedPolylineEdgeRealizer | 图表与图示 | 不做（边界） |
| Graph.EdgeRealizer.SplineEdgeRealizer | 图表与图示 | 不做（边界） |
| Graph.EdgeRealizer.StraightPolylineEdgeRealizer | 图表与图示 | 不做（边界） |
| Graph.ExportToFile | 图表与图示 | 不做（边界） |
| Graph.FitContent | 图表与图示 | 不做（边界） |
| Graph.Layout.ARTreeLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.BalloonEdgeBundledLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.BalloonLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.ChannelLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.CircularEdgeBundledLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.CircularLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.CompactOrthogonalLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.FamilyLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.Fit.Content | 图表与图示 | 不做（边界） |
| Graph.Layout.GenericLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.HierarchicGroupLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.HierarchicLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.HVTreeLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.OrganicEdgeBundledLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.OrganicLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.OrthogonalGroupLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.RadialEdgeBundledLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.RadialLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.RandomLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.SeriesParallelLayouter | 图表与图示 | 不做（边界） |
| Graph.Layout.SingleCycleLayouter | 图表与图示 | 不做（边界） |
| Graph.LayoutOrientation.BottomToTop | 图表与图示 | 不做（边界） |
| Graph.LayoutOrientation.LeftToRight | 图表与图示 | 不做（边界） |
| Graph.LayoutOrientation.RightToLeft | 图表与图示 | 不做（边界） |
| Graph.LayoutOrientation.TopToBottom | 图表与图示 | 不做（边界） |
| Graph.MergeEdges.BySources | 图表与图示 | 不做（边界） |
| Graph.MergeEdges.ByTargets | 图表与图示 | 不做（边界） |
| Graph.NeighborhoodViewPopup.CompactMode | 图表与图示 | 不做（边界） |
| Graph.NeighborhoodViewPopup.SameAsModelLayouter | 图表与图示 | 不做（边界） |
| Graph.RouteEdges | 图表与图示 | 不做（边界） |
| Graph.Show.Bridges | 图表与图示 | 不做（边界） |
| Graph.Show.Edge.Labels | 图表与图示 | 不做（边界） |
| Graph.ShowHideGrid | 图表与图示 | 不做（边界） |
| Graph.ShowStructureViewForSelectedNode | 图表与图示 | 不做（边界） |
| Graph.SnapToGrid | 图表与图示 | 不做（边界） |
| Graph.ZoomIn | 图表与图示 | 不做（边界） |
| Graph.ZoomOut | 图表与图示 | 不做（边界） |
| GridGeoViewer | 外部系统与构建 | 不做（边界） |
| GridGeoViewerClose | 外部系统与构建 | 不做（边界） |
| GuestForceOldReconnect | 平台通用编辑器动作 | 不做（边界） |
| GuestForceReconnect | 平台通用编辑器动作 | 不做（边界） |
| GuestForceReconnectWithDelay | 平台通用编辑器动作 | 不做（边界） |
| Help.JetBrainsTV | 平台通用编辑器动作 | 不做（边界） |
| Help.KeymapReference | 平台通用编辑器动作 | 不做（边界） |
| HelpTopics | 平台通用编辑器动作 | 不做（边界） |
| hg4idea.QFold | 版本控制与本地历史 | 不做（边界） |
| HideActiveWindow | 平台通用编辑器动作 | 不做（边界） |
| HideAllWindows | 平台通用编辑器动作 | 不做（边界） |
| HideBottomWindows | 平台通用编辑器动作 | 不做（边界） |
| HideCoverage | 调试与运行 | 不做（边界） |
| HideSideWindows | 平台通用编辑器动作 | 不做（边界） |
| HidpiInfo | 平台通用编辑器动作 | 不做（边界） |
| HighlightBeControlElements | 平台通用编辑器动作 | 不做（边界） |
| HighlightLuxElements | 平台通用编辑器动作 | 不做（边界） |
| HighlightUsagesInFile | 搜索与导航 | 已实现 |
| HippieBackwardCompletion | 平台通用编辑器动作 | 不做（边界） |
| HippieCompletion | 平台通用编辑器动作 | 不做（边界） |
| IconsLoadTime | 平台通用编辑器动作 | 不做（边界） |
| IdeScriptingConsole | 平台通用编辑器动作 | 不做（边界） |
| IDEtalk.SearchUserHistory | 外部系统与构建 | 不做（边界） |
| IdeUpdateToolbarWidget | 平台通用编辑器动作 | 不做（边界） |
| IdeUpdateToolbarWidget.ConfigureUpdates | 平台通用编辑器动作 | 不做（边界） |
| IdeUpdateToolbarWidget.DownloadUpdate | 平台通用编辑器动作 | 不做（边界） |
| IdeUpdateToolbarWidget.RemindMeLater | 平台通用编辑器动作 | 不做（边界） |
| IdeUpdateToolbarWidget.SkipThisUpdate | 平台通用编辑器动作 | 不做（边界） |
| IdeUpdateToolbarWidget.WhatsNew | 平台通用编辑器动作 | 不做（边界） |
| IjentSshVerificationAction | 平台通用编辑器动作 | 不做（边界） |
| IjLightMenuLabel | 平台通用编辑器动作 | 不做（边界） |
| ImageDuplicates | 文档与富文本 | 不做（边界） |
| Images.BinarizeImageAction | 文档与富文本 | 不做（边界） |
| Images.ChangeBackground | 文档与富文本 | 不做（边界） |
| Images.ConfigureActions | 文档与富文本 | 不做（边界） |
| Images.ConvertSvgToPng | 文档与富文本 | 不做（边界） |
| Images.CopyImageAction | 文档与富文本 | 不做（边界） |
| Images.EditExternalEditorPath | 文档与富文本 | 不做（边界） |
| Images.EditExternally | 文档与富文本 | 不做（边界） |
| Images.Editor.ActualSize | 文档与富文本 | 不做（边界） |
| Images.Editor.FitZoomToWindow | 文档与富文本 | 不做（边界） |
| Images.Editor.ToggleGrid | 文档与富文本 | 不做（边界） |
| Images.Editor.ZoomIn | 文档与富文本 | 不做（边界） |
| Images.Editor.ZoomOut | 文档与富文本 | 不做（边界） |
| Images.GrayscaleImageAction | 文档与富文本 | 不做（边界） |
| Images.InvertChannelsAction | 文档与富文本 | 不做（边界） |
| Images.NormalizeImageAction | 文档与富文本 | 不做（边界） |
| Images.RestoreOriginalImageAction | 文档与富文本 | 不做（边界） |
| Images.ReverseChannelsOrderAction | 文档与富文本 | 不做（边界） |
| Images.RotateImageAction | 文档与富文本 | 不做（边界） |
| Images.SaveImageAction | 文档与富文本 | 不做（边界） |
| Images.SetBackgroundImage | 文档与富文本 | 不做（边界） |
| Images.ShowBorder | 文档与富文本 | 不做（边界） |
| Images.Thumbnails.ToggleFileName | 文档与富文本 | 不做（边界） |
| Images.Thumbnails.ToggleFileSize | 文档与富文本 | 不做（边界） |
| Images.ToggleTransparencyChessboard | 文档与富文本 | 不做（边界） |
| ImplementMethods | 平台通用编辑器动作 | 不做（边界） |
| ImportCoverage | 调试与运行 | 不做（边界） |
| ImportSettingDialogAction | 平台通用编辑器动作 | 不做（边界） |
| ImportSettings | 平台通用编辑器动作 | 不做（边界） |
| ImportTestsFromFile | 平台通用编辑器动作 | 不做（边界） |
| InactiveStopActionPlaceholder | 平台通用编辑器动作 | 不做（边界） |
| IncludeToProjectAction | 平台通用编辑器动作 | 不做（边界） |
| IncomingChanges.Refresh | 版本控制与本地历史 | 不做（边界） |
| IncreaseColumnWidth | 平台通用编辑器动作 | 不做（边界） |
| IncrementalSearch | 平台通用编辑器动作 | 不做（边界） |
| IncrementWindowHeight | 平台通用编辑器动作 | 不做（边界） |
| IncrementWindowWidth | 平台通用编辑器动作 | 不做（边界） |
| InitializeMissingPluginUpdateSourcesAction | 平台通用编辑器动作 | 不做（边界） |
| InlayClickAction | 平台通用编辑器动作 | 不做（边界） |
| Inline | 平台通用编辑器动作 | 不做（边界） |
| InsertInlineCompletionAction | 平台通用编辑器动作 | 不做（边界） |
| InsertInlineCompletionLineAction | 平台通用编辑器动作 | 不做（边界） |
| InsertInlineCompletionWordAction | 平台通用编辑器动作 | 不做（边界） |
| InsertLiveTemplate | 平台通用编辑器动作 | 已实现 |
| InsertNextEditAction | 平台通用编辑器动作 | 不做（边界） |
| InspectCode | 平台通用编辑器动作 | 不做（边界） |
| InstallOrUpdateToolboxActionWrapper | 平台通用编辑器动作 | 不做（边界） |
| InstallToolboxAction | 平台通用编辑器动作 | 不做（边界） |
| InstallToolboxDaemonAction | 平台通用编辑器动作 | 不做（边界） |
| IntegrateFiles | 平台通用编辑器动作 | 不做（边界） |
| IntroduceConstant | 平台通用编辑器动作 | 不做（边界） |
| IntroduceField | 平台通用编辑器动作 | 不做（边界） |
| IntroduceParameter | 搜索与导航 | 不做（边界） |
| IntroduceParameterObject | 搜索与导航 | 不做（边界） |
| IntroduceVariable | 平台通用编辑器动作 | 不做（边界） |
| InvalidateCaches | 平台通用编辑器动作 | 不做（边界） |
| InvertBoolean | 平台通用编辑器动作 | 不做（边界） |
| IoFlooding | 平台通用编辑器动作 | 不做（边界） |
| JBCefOsrMeasureFps | 平台通用编辑器动作 | 不做（边界） |
| JBCefTestApp | 平台通用编辑器动作 | 不做（边界） |
| Jcef.Frontend.OpenDevTools | 文档与富文本 | 不做（边界） |
| Jdbc.OpenConsole.Any | 控制台与 SQL 执行 | 已实现 |
| Jdbc.OpenConsole.New | 控制台与 SQL 执行 | 已实现 |
| Jdbc.OpenConsole.New.Generate | 控制台与 SQL 执行 | 已实现 |
| Jdbc.OpenConsole.New.InPath | 控制台与 SQL 执行 | 已实现 |
| Jdbc.OpenEditor.Console | 数据库结构浏览 | 已实现 |
| Jdbc.OpenEditor.Data | 数据库结构浏览 | 已实现 |
| Jdbc.OpenEditor.DDL | 数据库结构浏览 | 已实现 |
| Jdbc.OpenEditor.Files | 数据库结构浏览 | 已实现 |
| Jdbc.OpenEditor.Grid.DDL | 数据库结构浏览 | 已实现 |
| JsonCopyPointer | 平台通用编辑器动作 | 不做（边界） |
| JsonJacksonReformatAction | 平台通用编辑器动作 | 不做（边界） |
| JumpToColorsAndFonts | 平台通用编辑器动作 | 不做（边界） |
| JumpToLastChange | 平台通用编辑器动作 | 不做（边界） |
| JumpToLastWindow | 平台通用编辑器动作 | 不做（边界） |
| JumpToNextChange | 平台通用编辑器动作 | 不做（边界） |
| KeepTabOpen | 平台通用编辑器动作 | 不做（边界） |
| KeymapToCsv | 平台通用编辑器动作 | 不做（边界） |
| Kotlin.AgentConvertJavaToKotlin | 外部系统与构建 | 不做（边界） |
| LaggingMode | 平台通用编辑器动作 | 不做（边界） |
| Light.Extend | 平台通用编辑器动作 | 不做（边界） |
| LightEditOpenFileInProject | 平台通用编辑器动作 | 不做（边界） |
| List-scrollDown | 平台通用编辑器动作 | 不做（边界） |
| List-scrollDownExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| List-scrollUp | 平台通用编辑器动作 | 不做（边界） |
| List-scrollUpExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| List-selectFirstRow | 平台通用编辑器动作 | 不做（边界） |
| List-selectFirstRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| List-selectLastRow | 平台通用编辑器动作 | 不做（边界） |
| List-selectLastRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| List-selectNextColumn | 平台通用编辑器动作 | 不做（边界） |
| List-selectNextColumnExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| List-selectNextRow | 平台通用编辑器动作 | 不做（边界） |
| List-selectNextRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| List-selectPreviousColumn | 平台通用编辑器动作 | 不做（边界） |
| List-selectPreviousColumnExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| List-selectPreviousRow | 平台通用编辑器动作 | 不做（边界） |
| List-selectPreviousRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| ListPersistentStateComponents | 平台通用编辑器动作 | 不做（边界） |
| llm.sandbox.spec.ToogleSpecProjectFileAction | AI 助手与会话 | 不做（边界） |
| LlmInstallerEditorContextMenuAction | AI 助手与会话 | 不做（边界） |
| LlmInstallerExplainCommitAction | AI 助手与会话 | 不做（边界） |
| LlmInstallerGenerateCommitMessageAction | AI 助手与会话 | 不做（边界） |
| LLmInstallerImproveCommitMessage | AI 助手与会话 | 不做（边界） |
| LoadAllContent | 平台通用编辑器动作 | 不做（边界） |
| LoadAllVFSContent | 平台通用编辑器动作 | 不做（边界） |
| LoadDefaultYamlProfile | 平台通用编辑器动作 | 不做（边界） |
| LocalHistory.PutLabel | 版本控制与本地历史 | 不做（边界） |
| LocalHistory.ShowHistory | 版本控制与本地历史 | 已实现 |
| LocalHistory.ShowProjectHistory | 版本控制与本地历史 | 不做（边界） |
| LocalHistory.ShowSelectionHistory | 版本控制与本地历史 | 不做（边界） |
| LogDebugConfigure | 平台通用编辑器动作 | 不做（边界） |
| LogTraceScenarios | 平台通用编辑器动作 | 不做（边界） |
| LongBackgroundWriteAction | 平台通用编辑器动作 | 不做（边界） |
| main.toolbar.Filename | 外部系统与构建 | 不做（边界） |
| main.toolbar.git.Branches | 外部系统与构建 | 不做（边界） |
| main.toolbar.git.MergeRebase | 外部系统与构建 | 不做（边界） |
| main.toolbar.Project | 外部系统与构建 | 不做（边界） |
| MainMenuButton.ShowMenu | 平台通用编辑器动作 | 不做（边界） |
| ManageRecentProjects | 平台通用编辑器动作 | 不做（边界） |
| ManageTargets | 平台通用编辑器动作 | 不做（边界） |
| MarkActionType | 平台通用编辑器动作 | 不做（边界） |
| Markdown.ConfigurePandoc | 文档与富文本 | 不做（边界） |
| Markdown.Export | 文档与富文本 | 不做（边界） |
| Markdown.Extensions.CleanupExternalFiles | 文档与富文本 | 不做（边界） |
| Markdown.GenerateTableOfContents | 文档与富文本 | 不做（边界） |
| Markdown.ImportFromDocx | 文档与富文本 | 不做（边界） |
| Markdown.Insert | 文档与富文本 | 不做（边界） |
| Markdown.InsertEmptyTable | 文档与富文本 | 不做（边界） |
| Markdown.Layout.EditorOnly | 文档与富文本 | 不做（边界） |
| Markdown.Layout.LivePreview | 文档与富文本 | 不做（边界） |
| Markdown.NewFile | 文档与富文本 | 不做（边界） |
| Markdown.OpenDevtools | 文档与富文本 | 不做（边界） |
| Markdown.Preview.AdjustFontSize | 文档与富文本 | 不做（边界） |
| Markdown.Preview.DecreaseFontSize | 文档与富文本 | 不做（边界） |
| Markdown.Preview.Find | 文档与富文本 | 不做（边界） |
| Markdown.Preview.IncreaseFontSize | 文档与富文本 | 不做（边界） |
| Markdown.Preview.ResetFontSize | 文档与富文本 | 不做（边界） |
| Markdown.Styling.CreateLink | 文档与富文本 | 不做（边界） |
| Markdown.Styling.CreateOrChangeList | 文档与富文本 | 不做（边界） |
| Markdown.Styling.SetHeaderLevel | 文档与富文本 | 不做（边界） |
| Markdown.Table.InsertRow.InsertAbove | 文档与富文本 | 不做（边界） |
| Markdown.Table.InsertRow.InsertBelow | 文档与富文本 | 不做（边界） |
| Markdown.Table.InsertTableColumn.InsertAfter | 文档与富文本 | 不做（边界） |
| Markdown.Table.InsertTableColumn.InsertBefore | 文档与富文本 | 不做（边界） |
| Markdown.Table.RemoveCurrentColumn | 文档与富文本 | 不做（边界） |
| Markdown.Table.RemoveCurrentRow | 文档与富文本 | 不做（边界） |
| Markdown.Table.SelectCurrentColumn.SelectContentCells | 文档与富文本 | 不做（边界） |
| Markdown.Table.SelectRow | 文档与富文本 | 不做（边界） |
| Markdown.Table.SetColumnAlignment.Center | 文档与富文本 | 不做（边界） |
| Markdown.Table.SetColumnAlignment.Left | 文档与富文本 | 不做（边界） |
| Markdown.Table.SetColumnAlignment.Right | 文档与富文本 | 不做（边界） |
| Markdown.Table.SwapColumns.SwapWithLeftColumn | 文档与富文本 | 不做（边界） |
| Markdown.Table.SwapColumns.SwapWithRightColumn | 文档与富文本 | 不做（边界） |
| Markdown.Table.SwapRows.SwapWithAbove | 文档与富文本 | 不做（边界） |
| Markdown.Table.SwapRows.SwapWithBelow | 文档与富文本 | 不做（边界） |
| MarkFileDirty | 平台通用编辑器动作 | 不做（边界） |
| MarkNotificationsAsRead | 平台通用编辑器动作 | 不做（边界） |
| MarkVfsCorrupted | 平台通用编辑器动作 | 不做（边界） |
| Maven.Uml.Exclude | 外部系统与构建 | 不做（边界） |
| MaximizeActiveDialog | 平台通用编辑器动作 | 不做（边界） |
| MaximizeEditorInSplit | 平台通用编辑器动作 | 不做（边界） |
| MaximizeToolWindow | 平台通用编辑器动作 | 不做（边界） |
| MemberPushDown | 搜索与导航 | 不做（边界） |
| MembersPullUp | 搜索与导航 | 不做（边界） |
| MemoryView.ShowOnlyWithDiff | 调试与运行 | 不做（边界） |
| MemoryView.SwitchUpdateMode | 调试与运行 | 不做（边界） |
| Merge.AgentResolveConflicts | 平台通用编辑器动作 | 不做（边界） |
| MergeAllWindowsAction | 平台通用编辑器动作 | 不做（边界） |
| MergeMenuWithWindowTitleAction | 平台通用编辑器动作 | 不做（边界） |
| Mermaid.ExportDiagram | 图表与图示 | 不做（边界） |
| MethodDown | 平台通用编辑器动作 | 不做（边界） |
| MethodHierarchy | 搜索与导航 | 已实现 |
| MethodHierarchy.BaseOnThisMethod | 搜索与导航 | 已实现 |
| MethodOverloadSwitchDown | 平台通用编辑器动作 | 不做（边界） |
| MethodOverloadSwitchUp | 平台通用编辑器动作 | 不做（边界） |
| MethodUp | 平台通用编辑器动作 | 不做（边界） |
| MinimizeCurrentWindow | 平台通用编辑器动作 | 不做（边界） |
| ml.diagnostics.DumpDiagnosticsAction | 外部系统与构建 | 不做（边界） |
| ml.inline.completion.ClearCompletionCache | 外部系统与构建 | 不做（边界） |
| ml.llm.BuildRepoMapOnAllReferences | 外部系统与构建 | 不做（边界） |
| ml.llm.BuildRepoMapOnImports | 外部系统与构建 | 不做（边界） |
| ml.llm.ClearCompletionAvailability | 外部系统与构建 | 不做（边界） |
| ml.llm.DumpRepoMapOnAllReferences | 外部系统与构建 | 不做（边界） |
| ml.llm.DumpRepoMapOnImports | 外部系统与构建 | 不做（边界） |
| ml.llm.DumpRepoMapStartPathsOnAllReferences | 外部系统与构建 | 不做（边界） |
| ml.llm.DumpRepoMapStartPathsOnImports | 外部系统与构建 | 不做（边界） |
| ml.llm.ShowTerminalCompletionHttpDumps | 外部系统与构建 | 不做（边界） |
| ml.llm.ToggleTerminalCompletionHttpDump | 外部系统与构建 | 不做（边界） |
| MLCompletionDiagnostics | 平台通用编辑器动作 | 不做（边界） |
| MoreRunToolbarActions | 调试与运行 | 不做（边界） |
| Move | 平台通用编辑器动作 | 不做（边界） |
| MoveEditorToOppositeTabGroup | 平台通用编辑器动作 | 不做（边界） |
| MoveElementLeft | 平台通用编辑器动作 | 不做（边界） |
| MoveElementRight | 平台通用编辑器动作 | 不做（边界） |
| MoveFileToAnotherModule | 平台通用编辑器动作 | 不做（边界） |
| MoveLineDown | 平台通用编辑器动作 | 已实现 |
| MoveLineUp | 平台通用编辑器动作 | 已实现 |
| MoveStatementDown | 平台通用编辑器动作 | 不做（边界） |
| MoveStatementUp | 平台通用编辑器动作 | 不做（边界） |
| MoveTabDown | 平台通用编辑器动作 | 不做（边界） |
| MoveTabRight | 平台通用编辑器动作 | 不做（边界） |
| MoveToolWindowTabFromEditorToToolWindowAction | 平台通用编辑器动作 | 不做（边界） |
| MoveToolWindowTabToEditorAction | 平台通用编辑器动作 | 不做（边界） |
| MoveWindowBuiltinDisplayAction | 平台通用编辑器动作 | 不做（边界） |
| NavBar-return | 平台通用编辑器动作 | 不做（边界） |
| NavBar-selectDown | 平台通用编辑器动作 | 不做（边界） |
| NavBar-selectEnd | 平台通用编辑器动作 | 不做（边界） |
| NavBar-selectHome | 平台通用编辑器动作 | 不做（边界） |
| NavBar-selectLeft | 平台通用编辑器动作 | 不做（边界） |
| NavBar-selectRight | 平台通用编辑器动作 | 不做（边界） |
| NavBar-selectUp | 平台通用编辑器动作 | 不做（边界） |
| NavBarLocationBottom | 平台通用编辑器动作 | 不做（边界） |
| NavBarLocationHide | 平台通用编辑器动作 | 不做（边界） |
| NavBarLocationTop | 平台通用编辑器动作 | 不做（边界） |
| NavigateInBrowser | 搜索与导航 | 不做（边界） |
| NewDatabaseProject | 平台通用编辑器动作 | 不做（边界） |
| NewDir | 平台通用编辑器动作 | 不做（边界） |
| NewElement | 平台通用编辑器动作 | 不做（边界） |
| NewElementSamePlace | 平台通用编辑器动作 | 不做（边界） |
| NewFile | 平台通用编辑器动作 | 不做（边界） |
| NewHtmlFile | 平台通用编辑器动作 | 不做（边界） |
| NewJavaDiagram | 图表与图示 | 不做（边界） |
| NewJigsawModuleDiagram | 图表与图示 | 不做（边界） |
| NewModulesDiagram | 图表与图示 | 不做（边界） |
| NewRemoteDevelopmentConnection | 平台通用编辑器动作 | 不做（边界） |
| NewScratchBuffer | 平台通用编辑器动作 | 不做（边界） |
| NewScratchFile | 平台通用编辑器动作 | 不做（边界） |
| NewSqlFile | 平台通用编辑器动作 | 不做（边界） |
| NewUiRunWidget | 平台通用编辑器动作 | 不做（边界） |
| next.edit.trigger.action | 外部系统与构建 | 不做（边界） |
| NextDiff | 平台通用编辑器动作 | 不做（边界） |
| NextEdit.ResetStatistics | 外部系统与构建 | 不做（边界） |
| NextEdit.ShowFeedbackDialogsAction | 外部系统与构建 | 不做（边界） |
| NextEditorTab | 平台通用编辑器动作 | 不做（边界） |
| NextInlineCompletionSuggestionAction | 平台通用编辑器动作 | 不做（边界） |
| NextLessonAction | 平台通用编辑器动作 | 不做（边界） |
| NextOccurence | 平台通用编辑器动作 | 不做（边界） |
| NextParameter | 平台通用编辑器动作 | 不做（边界） |
| NextProjectWindow | 平台通用编辑器动作 | 不做（边界） |
| NextSplitter | 平台通用编辑器动作 | 不做（边界） |
| NextTab | 平台通用编辑器动作 | 不做（边界） |
| NextTemplateParameter | 平台通用编辑器动作 | 不做（边界） |
| NextTemplateVariable | 平台通用编辑器动作 | 不做（边界） |
| NextWindow | 平台通用编辑器动作 | 不做（边界） |
| NonModalWelcomeScreen.LeftTabActions.New.Action | 外部系统与构建 | 不做（边界） |
| NonModalWindow.PinUnpin | 外部系统与构建 | 不做（边界） |
| OnboardingTestDialogAction | 平台通用编辑器动作 | 不做（边界） |
| OnlineDocAction | 平台通用编辑器动作 | 不做（边界） |
| openAssertEqualsDiff | 平台通用编辑器动作 | 不做（边界） |
| OpenBlankEditorInBlankDiffWindow | 平台通用编辑器动作 | 不做（边界） |
| OpenBookmarkGroup | 平台通用编辑器动作 | 不做（边界） |
| OpenEditorInOppositeTabGroup | 平台通用编辑器动作 | 不做（边界） |
| OpenEelSshProjectAction | 平台通用编辑器动作 | 不做（边界） |
| OpenElementInNewWindow | 平台通用编辑器动作 | 不做（边界） |
| OpenEventsSchemeFileAction | 平台通用编辑器动作 | 不做（边界） |
| OpenEventsTestSchemeFileAction | 平台通用编辑器动作 | 不做（边界） |
| OpenFile | 平台通用编辑器动作 | 不做（边界） |
| OpenFileEditorInBlankDiffWindow | 平台通用编辑器动作 | 不做（边界） |
| OpenFullIdeFromEmbeddedFrontend | 平台通用编辑器动作 | 不做（边界） |
| OpenHtmlInEmbeddedBrowser | 平台通用编辑器动作 | 不做（边界） |
| OpenInAssociatedApplication | 平台通用编辑器动作 | 不做（边界） |
| OpenInBrowser | 平台通用编辑器动作 | 不做（边界） |
| OpenInRightSplit | 平台通用编辑器动作 | 不做（边界） |
| OpenLog | 平台通用编辑器动作 | 不做（边界） |
| OpenMouseWheelSmoothScrollSettings | 平台通用编辑器动作 | 不做（边界） |
| OpenProjectDiagramFromFile | 平台通用编辑器动作 | 不做（边界） |
| OpenStatisticsEventLogAction | 平台通用编辑器动作 | 不做（边界） |
| OptimizeImports | 平台通用编辑器动作 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.scrolling.AutoScrollAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.HeaderDownAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.HeaderUpAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.InsertImageAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.MarkdownIntroduceLinkReferenceAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleBoldAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleCodeSpanAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleItalicAction | 外部系统与构建 | 不做（边界） |
| org.intellij.plugins.markdown.ui.actions.styling.ToggleStrikethroughAction | 外部系统与构建 | 不做（边界） |
| OverrideFileTypeAction | 搜索与导航 | 不做（边界） |
| OverrideMethods | 搜索与导航 | 不做（边界） |
| PaintEditorLineStripeComponent | 平台通用编辑器动作 | 不做（边界） |
| ParameterInfo | 平台通用编辑器动作 | 不做（边界） |
| PasteMultiple | 平台通用编辑器动作 | 不做（边界） |
| Pause | 平台通用编辑器动作 | 不做（边界） |
| PauseOutput | 平台通用编辑器动作 | 不做（边界） |
| PauseScanningAndIndexing | 平台通用编辑器动作 | 不做（边界） |
| Performance.ActivityMonitor | 外部系统与构建 | 不做（边界） |
| Performance.DumpThreads | 外部系统与构建 | 不做（边界） |
| performancePlugin.OpenIndexingDiagnosticsAction | 外部系统与构建 | 不做（边界） |
| performancePlugin.ProfileIndexingAction | 外部系统与构建 | 不做（边界） |
| performancePlugin.ShowMemoryDialogAction | 外部系统与构建 | 不做（边界） |
| performancePlugin.StartAsyncProfilerAction | 外部系统与构建 | 不做（边界） |
| PerformGC | 平台通用编辑器动作 | 不做（边界） |
| PinActiveEditorTab | 平台通用编辑器动作 | 不做（边界） |
| PinActiveTab | 平台通用编辑器动作 | 不做（边界） |
| PinActiveTabToggle | 平台通用编辑器动作 | 不做（边界） |
| PinBuildView | 平台通用编辑器动作 | 不做（边界） |
| PinToolwindowTab | 平台通用编辑器动作 | 不做（边界） |
| PlaybackLastMacro | 平台通用编辑器动作 | 不做（边界） |
| PlaySavedMacrosAction | 平台通用编辑器动作 | 不做（边界） |
| plugin.InstallFromDiskAction | 外部系统与构建 | 不做（边界） |
| PluginManagerFiltersConfigureResetTrustDebugAction | 外部系统与构建 | 不做（边界） |
| PluginManagerFiltersConfigureTrustOnlyJetBrainsDebugAction | 外部系统与构建 | 不做（边界） |
| plugins.autoupdate.repository.view | 外部系统与构建 | 不做（边界） |
| PluginUpdateSourcesReinitializeAction | 外部系统与构建 | 不做（边界） |
| PluginUpdateSourcesResetAction | 外部系统与构建 | 不做（边界） |
| PooledFreeze | 平台通用编辑器动作 | 不做（边界） |
| PopupHector | 平台通用编辑器动作 | 不做（边界） |
| PopupMenu-cancel | 平台通用编辑器动作 | 不做（边界） |
| PopupMenu-return | 平台通用编辑器动作 | 不做（边界） |
| PopupMenu-selectChild | 平台通用编辑器动作 | 不做（边界） |
| PopupMenu-selectNext | 平台通用编辑器动作 | 不做（边界） |
| PopupMenu-selectParent | 平台通用编辑器动作 | 不做（边界） |
| PopupMenu-selectPrevious | 平台通用编辑器动作 | 不做（边界） |
| PositionTrackerTest | 平台通用编辑器动作 | 不做（边界） |
| PrevInlineCompletionSuggestionAction | 平台通用编辑器动作 | 不做（边界） |
| PreviousDiff | 平台通用编辑器动作 | 不做（边界） |
| PreviousEditorTab | 平台通用编辑器动作 | 不做（边界） |
| PreviousLessonAction | 平台通用编辑器动作 | 不做（边界） |
| PreviousOccurence | 平台通用编辑器动作 | 不做（边界） |
| PreviousProjectWindow | 平台通用编辑器动作 | 不做（边界） |
| PreviousTab | 平台通用编辑器动作 | 不做（边界） |
| PreviousTemplateVariable | 平台通用编辑器动作 | 不做（边界） |
| PreviousWindow | 平台通用编辑器动作 | 不做（边界） |
| PrevParameter | 平台通用编辑器动作 | 不做（边界） |
| PrevSplitter | 平台通用编辑器动作 | 不做（边界） |
| PrevTemplateParameter | 平台通用编辑器动作 | 不做（边界） |
| Print | 平台通用编辑器动作 | 不做（边界） |
| PrintErrorAutoReporterState | 平台通用编辑器动作 | 不做（边界） |
| PrintModulesAndEntitySources | 平台通用编辑器动作 | 不做（边界） |
| ProblemsView.AutoscrollToSource | 调试与运行 | 不做（边界） |
| ProblemsView.CopyProblemDescription | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.AutoscrollToSource | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.CopyProblemDescription | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.EditSource | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.GroupByToolId | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.OpenInPreviewTab | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.QuickFixes | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.ShowPreview | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.SortByName | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.SortBySeverity | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.SortFoldersFirst | 调试与运行 | 不做（边界） |
| ProblemsView.Frontend.SwitchImplementation | 调试与运行 | 不做（边界） |
| ProblemsView.GroupByToolId | 调试与运行 | 不做（边界） |
| ProblemsView.OpenInPreviewTab | 调试与运行 | 不做（边界） |
| ProblemsView.QuickFixes | 调试与运行 | 不做（边界） |
| ProblemsView.ShowPreview | 调试与运行 | 不做（边界） |
| ProblemsView.SortByName | 调试与运行 | 不做（边界） |
| ProblemsView.SortBySeverity | 调试与运行 | 不做（边界） |
| ProblemsView.SortFoldersFirst | 调试与运行 | 不做（边界） |
| Profiler.CollapseAllGroups | 调试与运行 | 不做（边界） |
| Profiler.ExcludeCallAction | 调试与运行 | 不做（边界） |
| Profiler.ExcludeSubTreeAction | 调试与运行 | 不做（边界） |
| Profiler.ExpandAllGroups | 调试与运行 | 不做（边界） |
| Profiler.FocusOnCallAction | 调试与运行 | 不做（边界） |
| Profiler.FocusOnSubtreeAction | 调试与运行 | 不做（边界） |
| Profiler.OpenBackTracesAction | 调试与运行 | 不做（边界） |
| Profiler.OpenMergedCalleesAction | 调试与运行 | 不做（边界） |
| Profiler.RevealSnapshotAction | 调试与运行 | 不做（边界） |
| ProjectView.AbbreviatePackageNames | 搜索与导航 | 不做（边界） |
| ProjectView.AutoscrollFromSource | 搜索与导航 | 已实现 |
| ProjectView.AutoscrollToSource | 搜索与导航 | 已实现 |
| ProjectView.CompactDirectories | 搜索与导航 | 不做（边界） |
| ProjectView.CustomizeTrees | 搜索与导航 | 不做（边界） |
| ProjectView.FileNesting | 搜索与导航 | 不做（边界） |
| ProjectView.FlattenModules | 搜索与导航 | 不做（边界） |
| ProjectView.FlattenPackages | 搜索与导航 | 不做（边界） |
| ProjectView.FoldersAlwaysOnTop | 搜索与导航 | 已实现 |
| ProjectView.HideEmptyMiddlePackages | 搜索与导航 | 已实现 |
| ProjectView.ManualOrder | 搜索与导航 | 不做（边界） |
| ProjectView.OpenDirectoriesWithSingleClick | 搜索与导航 | 已实现 |
| ProjectView.OpenInPreviewTab | 搜索与导航 | 不做（边界） |
| ProjectView.ShowExcludedFiles | 搜索与导航 | 不做（边界） |
| ProjectView.ShowLibraryContents | 搜索与导航 | 不做（边界） |
| ProjectView.ShowMembers | 搜索与导航 | 不做（边界） |
| ProjectView.ShowModules | 搜索与导航 | 不做（边界） |
| ProjectView.ShowScratchesAndConsoles | 搜索与导航 | 不做（边界） |
| ProjectView.ShowVisibilityIcons | 搜索与导航 | 不做（边界） |
| ProjectView.SortByName | 搜索与导航 | 已实现 |
| ProjectView.SortByTimeAscending | 搜索与导航 | 不做（边界） |
| ProjectView.SortByTimeDescending | 搜索与导航 | 不做（边界） |
| ProjectView.SortByType | 搜索与导航 | 已实现 |
| ProjectViewEditSource | 搜索与导航 | 已实现 |
| ProjectViewExpandAll | 搜索与导航 | 已实现 |
| PruneEmptyDirectories | 平台通用编辑器动作 | 不做（边界） |
| PsiViewer | 平台通用编辑器动作 | 不做（边界） |
| PsiViewerForContext | 平台通用编辑器动作 | 不做（边界） |
| QueryExecution.Settings | 平台通用编辑器动作 | 不做（边界） |
| QuickActionPopup | 平台通用编辑器动作 | 不做（边界） |
| QuickChangeScheme | 平台通用编辑器动作 | 不做（边界） |
| QuickDocCopy | 平台通用编辑器动作 | 不做（边界） |
| QuickEvaluateExpression | 平台通用编辑器动作 | 不做（边界） |
| QuickImplementations | 平台通用编辑器动作 | 不做（边界） |
| QuickJavaDoc | 平台通用编辑器动作 | 不做（边界） |
| QuickPreview | 平台通用编辑器动作 | 不做（边界） |
| QuickTypeDefinition | 平台通用编辑器动作 | 不做（边界） |
| RdLanguageSplitGenerateTableAction | 平台通用编辑器动作 | 不做（边界） |
| RdLanguageSplitHelperAction | 平台通用编辑器动作 | 不做（边界） |
| RdSettingsSyncHelper | 平台通用编辑器动作 | 不做（边界） |
| RearrangeCode | 平台通用编辑器动作 | 不做（边界） |
| RecentChangedFiles | 平台通用编辑器动作 | 不做（边界） |
| RecentChangedFilesFallback | 平台通用编辑器动作 | 不做（边界） |
| RecentChanges | 平台通用编辑器动作 | 不做（边界） |
| RecentFiles | 平台通用编辑器动作 | 不做（边界） |
| RecentFilesFallback | 平台通用编辑器动作 | 不做（边界） |
| RecentLocations | 平台通用编辑器动作 | 不做（边界） |
| RecordStateCollectors | 平台通用编辑器动作 | 不做（边界） |
| RedesignedRunConfigurationSelector | 平台通用编辑器动作 | 不做（边界） |
| Refactorings.QuickListPopupAction | 平台通用编辑器动作 | 不做（边界） |
| ReformatCode | 平台通用编辑器动作 | 已实现 |
| Refresh | 平台通用编辑器动作 | 不做（边界） |
| Register | 平台通用编辑器动作 | 不做（边界） |
| ReloadAllClientToolWindows | 平台通用编辑器动作 | 不做（边界） |
| ReloadProject | 平台通用编辑器动作 | 不做（边界） |
| RemDevFrontendDownloadInternalAction | 平台通用编辑器动作 | 不做（边界） |
| RemoteServers.ChooseServerDeployment | 外部系统与构建 | 不做（边界） |
| RemoteServers.ChooseServerDeploymentWithDebug | 外部系统与构建 | 不做（边界） |
| RemoteServers.ConnectServer | 外部系统与构建 | 不做（边界） |
| RemoteServers.DisconnectServer | 外部系统与构建 | 不做（边界） |
| RemoteServers.EditDeploymentConfig | 外部系统与构建 | 不做（边界） |
| RemoteServers.EditServerConfig | 外部系统与构建 | 不做（边界） |
| RemoveBom | 平台通用编辑器动作 | 不做（边界） |
| RemoveMainToolbarActionsAction | 平台通用编辑器动作 | 不做（边界） |
| RenameElement | 平台通用编辑器动作 | 不做（边界） |
| RenameFile | 平台通用编辑器动作 | 不做（边界） |
| RenameProject | 平台通用编辑器动作 | 不做（边界） |
| ReopenClosedTab | 平台通用编辑器动作 | 已实现 |
| Replace | 平台通用编辑器动作 | 不做（边界） |
| ReplaceInPath | 平台通用编辑器动作 | 不做（边界） |
| ReportProblem | 平台通用编辑器动作 | 不做（边界） |
| ReportSettingsToFUS | 平台通用编辑器动作 | 不做（边界） |
| RequestCachesDefragmentation | 平台通用编辑器动作 | 不做（边界） |
| Rerun | 调试与运行 | 不做（边界） |
| RerunFailedTests | 调试与运行 | 不做（边界） |
| RerunTests | 调试与运行 | 不做（边界） |
| ResetColumnsWidth | 平台通用编辑器动作 | 不做（边界） |
| ResetFreezeNotificationState | 平台通用编辑器动作 | 不做（边界） |
| ResetGotItTooltips | 平台通用编辑器动作 | 不做（边界） |
| ResetIdeScaleAction | 平台通用编辑器动作 | 不做（边界） |
| ResetLearningProgressAction | 平台通用编辑器动作 | 不做（边界） |
| ResetOnboardingFeedbackState | 平台通用编辑器动作 | 不做（边界） |
| ResetPluginPermissions | 平台通用编辑器动作 | 不做（边界） |
| ResetSettingsNewBadges | 平台通用编辑器动作 | 不做（边界） |
| ResetWindowsDefenderNotification | 平台通用编辑器动作 | 不做（边界） |
| ResizeToolWindowDown | 平台通用编辑器动作 | 不做（边界） |
| ResizeToolWindowLeft | 平台通用编辑器动作 | 不做（边界） |
| ResizeToolWindowRight | 平台通用编辑器动作 | 不做（边界） |
| ResizeToolWindowUp | 平台通用编辑器动作 | 不做（边界） |
| RestartIde | 平台通用编辑器动作 | 不做（边界） |
| RestartIdeBackend | 平台通用编辑器动作 | 不做（边界） |
| RestartIdeBackendAndFrontend | 平台通用编辑器动作 | 不做（边界） |
| RestartIdeFrontend | 平台通用编辑器动作 | 不做（边界） |
| RestartLessonAction | 平台通用编辑器动作 | 不做（边界） |
| RestoreDefaultExtensionScripts | 平台通用编辑器动作 | 不做（边界） |
| RestoreDefaultLayout | 平台通用编辑器动作 | 不做（边界） |
| RestoreDefaultSettings | 平台通用编辑器动作 | 不做（边界） |
| RestoreFactoryDefaultLayout | 平台通用编辑器动作 | 不做（边界） |
| RestoreFontPreviewTextAction | 平台通用编辑器动作 | 不做（边界） |
| Resume | 平台通用编辑器动作 | 不做（边界） |
| RetypeFile | 平台通用编辑器动作 | 不做（边界） |
| RevealIn | 平台通用编辑器动作 | 不做（边界） |
| ReverteOverrideFileTypeAction | 搜索与导航 | 不做（边界） |
| Rider.Diagram.Layout.BusinessLogicLayouter | 图表与图示 | 不做（边界） |
| Rider.Diagram.Layout.CircularLayouter | 图表与图示 | 不做（边界） |
| Rider.Diagram.Layout.HierarchicLayouter | 图表与图示 | 不做（边界） |
| Rider.Diagram.Layout.OrganicLayouter | 图表与图示 | 不做（边界） |
| RiderExportToImageAction | 外部系统与构建 | 不做（边界） |
| RiderPrintGraphAction | 外部系统与构建 | 不做（边界） |
| RiderPrintPreviewAction | 外部系统与构建 | 不做（边界） |
| RiderProjectDiagramApplyCurrentLayout | 外部系统与构建 | 不做（边界） |
| RiderProjectDiagramCalcCouplingAction | 外部系统与构建 | 不做（边界） |
| RiderProjectDiagramShowGroupsAction | 外部系统与构建 | 不做（边界） |
| RiderProjectDiagramShowNeighbours | 外部系统与构建 | 不做（边界） |
| RiderProjectDiagramTransitiveRefsAction | 外部系统与构建 | 不做（边界） |
| Run | 平台通用编辑器动作 | 不做（边界） |
| RunAnything | 平台通用编辑器动作 | 不做（边界） |
| RunClass | 平台通用编辑器动作 | 不做（边界） |
| RunConfiguration | 平台通用编辑器动作 | 不做（边界） |
| RunConfigurationTemplatesForNewProjects | 平台通用编辑器动作 | 不做（边界） |
| RunCoverage | 调试与运行 | 不做（边界） |
| RunDashboard.AddConfiguration | 调试与运行 | 不做（边界） |
| RunDashboard.ClearConsole | 调试与运行 | 不做（边界） |
| RunDashboard.ClearContent | 调试与运行 | 不做（边界） |
| RunDashboard.CopyConfiguration | 调试与运行 | 不做（边界） |
| RunDashboard.Debug | 调试与运行 | 不做（边界） |
| RunDashboard.DoubleClickRun | 调试与运行 | 不做（边界） |
| RunDashboard.EditConfiguration | 调试与运行 | 不做（边界） |
| RunDashboard.GroupByStatus | 调试与运行 | 不做（边界） |
| RunDashboard.GroupByType | 调试与运行 | 不做（边界） |
| RunDashboard.GroupConfigurations | 调试与运行 | 不做（边界） |
| RunDashboard.HideConfiguration | 调试与运行 | 不做（边界） |
| RunDashboard.OpenRunningConfigInNewTab | 调试与运行 | 不做（边界） |
| RunDashboard.RemoveType | 调试与运行 | 不做（边界） |
| RunDashboard.RestoreConfiguration | 调试与运行 | 不做（边界） |
| RunDashboard.RestoreHiddenConfigurations | 调试与运行 | 不做（边界） |
| RunDashboard.Run | 调试与运行 | 不做（边界） |
| RunDashboard.Stop | 调试与运行 | 不做（边界） |
| RunDashboard.UngroupConfigurations | 调试与运行 | 不做（边界） |
| RunInspection | 平台通用编辑器动作 | 不做（边界） |
| RunInspectionOn | 平台通用编辑器动作 | 不做（边界） |
| Runner.CloseAllUnpinnedViews | 调试与运行 | 不做（边界） |
| Runner.CloseAllViews | 调试与运行 | 不做（边界） |
| Runner.CloseOtherViews | 调试与运行 | 不做（边界） |
| Runner.CloseView | 调试与运行 | 不做（边界） |
| Runner.FocusOnStartup | 调试与运行 | 不做（边界） |
| Runner.RestoreLayout | 调试与运行 | 不做（边界） |
| Runner.ToggleTabLabels | 调试与运行 | 不做（边界） |
| RunToCursor | 平台通用编辑器动作 | 不做（边界） |
| RunToolbarEditConfigurationAction | 调试与运行 | 不做（边界） |
| RunToolbarMainMultipleStopAction | 调试与运行 | 不做（边界） |
| RunToolbarMainRunConfigurationsAction | 调试与运行 | 不做（边界） |
| RunToolbarMainSlotActive | 调试与运行 | 不做（边界） |
| RunToolbarMainSlotInfoAction | 调试与运行 | 不做（边界） |
| RunToolbarMoveToTopAction | 调试与运行 | 不做（边界） |
| RunToolbarPauseAction | 调试与运行 | 不做（边界） |
| RunToolbarProcessStartedAction | 调试与运行 | 不做（边界） |
| RunToolbarRemoveSlotAction | 调试与运行 | 不做（边界） |
| RunToolbarRerunAction | 调试与运行 | 不做（边界） |
| RunToolbarResumeAction | 调试与运行 | 不做（边界） |
| RunToolbarRollbackToPrevious | 调试与运行 | 不做（边界） |
| RunToolbarRunConfigurationsAction | 调试与运行 | 不做（边界） |
| RunToolbarShowHidePopupAction | 调试与运行 | 不做（边界） |
| RunToolbarShowToolWindowTab | 调试与运行 | 不做（边界） |
| RunToolbarStopAction | 调试与运行 | 不做（边界） |
| RunToolbarWidgetAction | 调试与运行 | 不做（边界） |
| SafeDelete | 平台通用编辑器动作 | 不做（边界） |
| SaveAll | 平台通用编辑器动作 | 已实现 |
| SaveAs | 平台通用编辑器动作 | 不做（边界） |
| SaveAsTemplate | 平台通用编辑器动作 | 不做（边界） |
| SaveDocument | 平台通用编辑器动作 | 不做（边界） |
| SaveFileAsTemplate | 平台通用编辑器动作 | 不做（边界） |
| SaveProjectDiagram | 图表与图示 | 不做（边界） |
| SaveTemporaryRunConfiguration | 平台通用编辑器动作 | 不做（边界） |
| ScanSourceComments | 平台通用编辑器动作 | 不做（边界） |
| ScopeView.EditScopes | 搜索与导航 | 不做（边界） |
| Scratch.ChangeLanguage | 平台通用编辑器动作 | 不做（边界） |
| Scratch.ExportToScratch | 平台通用编辑器动作 | 不做（边界） |
| Scratch.ShowFilesPopup | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-scrollDown | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-scrollEnd | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-scrollHome | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-scrollLeft | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-scrollRight | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-scrollUp | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-unitScrollDown | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-unitScrollLeft | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-unitScrollRight | 平台通用编辑器动作 | 不做（边界） |
| ScrollPane-unitScrollUp | 平台通用编辑器动作 | 不做（边界） |
| ScrollTreeToCenter | 平台通用编辑器动作 | 不做（边界） |
| SearchContext.Anywhere | 搜索与导航 | 已实现 |
| SearchContext.ExceptComments | 搜索与导航 | 已实现 |
| SearchContext.ExceptCommentsAndStringLiterals | 搜索与导航 | 已实现 |
| SearchContext.ExceptStringLiterals | 搜索与导航 | 已实现 |
| SearchContext.InComments | 搜索与导航 | 已实现 |
| SearchContext.InStringLiterals | 搜索与导航 | 已实现 |
| SearchEverywhere | 搜索与导航 | 已实现 |
| SearchEverywhere.CompleteCommand | 搜索与导航 | 已实现 |
| SearchEverywhere.NavigateToNextGroup | 搜索与导航 | 已实现 |
| SearchEverywhere.NavigateToPrevGroup | 搜索与导航 | 已实现 |
| SearchEverywhere.NextTab | 搜索与导航 | 已实现 |
| SearchEverywhere.PrevTab | 搜索与导航 | 已实现 |
| SearchEverywhere.SelectItem | 搜索与导航 | 已实现 |
| SearchEverywhereComponent | 搜索与导航 | 已实现 |
| SearchEverywhereNewToolbarAction | 搜索与导航 | 已实现 |
| SegmentedButton-left | 平台通用编辑器动作 | 不做（边界） |
| SegmentedButton-right | 平台通用编辑器动作 | 不做（边界） |
| SegmentedVcsControlAction | 平台通用编辑器动作 | 不做（边界） |
| SelectAllOccurrences | 平台通用编辑器动作 | 不做（边界） |
| SelectIn | 平台通用编辑器动作 | 不做（边界） |
| SelectInProjectView | 平台通用编辑器动作 | 不做（边界） |
| SelectNextOccurrence | 平台通用编辑器动作 | 不做（边界） |
| SelectVirtualTemplateElement | 平台通用编辑器动作 | 不做（边界） |
| SendEOF | 平台通用编辑器动作 | 不做（边界） |
| SendEventLogStatistics | 平台通用编辑器动作 | 不做（边界） |
| SendFeedback | 平台通用编辑器动作 | 不做（边界） |
| SendMessageToAllGuests | 平台通用编辑器动作 | 不做（边界） |
| SeNewSearchToggleAction | 平台通用编辑器动作 | 不做（边界） |
| Servers.Deploy | 外部系统与构建 | 不做（边界） |
| Servers.DeployWithDebug | 外部系统与构建 | 不做（边界） |
| Servers.Undeploy | 外部系统与构建 | 不做（边界） |
| ServiceView.ConfigureServices | 外部系统与构建 | 不做（边界） |
| ServiceView.GroupByContributor | 外部系统与构建 | 不做（边界） |
| ServiceView.JumpToServices | 外部系统与构建 | 不做（边界） |
| ServiceView.OpenEachInNewTab | 外部系统与构建 | 不做（边界） |
| ServiceView.OpenInNewTab | 外部系统与构建 | 不做（边界） |
| ServiceView.OpenInToolWindow | 外部系统与构建 | 不做（边界） |
| ServiceView.SelectActiveService | 外部系统与构建 | 不做（边界） |
| ServiceView.ShowServices | 外部系统与构建 | 不做（边界） |
| ServiceView.SplitByType | 外部系统与构建 | 不做（边界） |
| ServiceView.SwitchImplementation | 外部系统与构建 | 不做（边界） |
| Session.Close | 平台通用编辑器动作 | 不做（边界） |
| Session.CloseAll | 平台通用编辑器动作 | 不做（边界） |
| Session.Rename | 平台通用编辑器动作 | 不做（边界） |
| SetCaretVisualAttributesInternalAction | 平台通用编辑器动作 | 不做（边界） |
| SetCurrentLessonAsPassed | 平台通用编辑器动作 | 不做（边界） |
| SetShortcutAction | 平台通用编辑器动作 | 不做（边界） |
| Settings.Paste | 平台通用编辑器动作 | 不做（边界） |
| settingsSync.history | 外部系统与构建 | 不做（边界） |
| settingsSync.manualPush | 外部系统与构建 | 不做（边界） |
| settingsSync.troubleShoot | 外部系统与构建 | 不做（边界） |
| SettingsSyncOpenSettingsAction | 外部系统与构建 | 不做（边界） |
| SettingsSyncSeparator | 外部系统与构建 | 不做（边界） |
| SettingsSyncStatusAction | 外部系统与构建 | 不做（边界） |
| SeverityEditorDialog | 平台通用编辑器动作 | 不做（边界） |
| ShelveChanges.UnshelveWithDialog | 版本控制与本地历史 | 不做（边界） |
| ShelvedChanges.ImportPatches | 版本控制与本地历史 | 不做（边界） |
| ShelvedChanges.Rename | 版本控制与本地历史 | 不做（边界） |
| ShelvedChanges.Restore | 版本控制与本地历史 | 不做（边界） |
| ShelvedChanges.ShowHideDeleted | 版本控制与本地历史 | 不做（边界） |
| ShortDumbMode | 平台通用编辑器动作 | 不做（边界） |
| Show.Current.Revision | 平台通用编辑器动作 | 不做（边界） |
| ShowArchitectureDiagramAction | 图表与图示 | 不做（边界） |
| ShowAutoTrialDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowBlankDiffWindow | 平台通用编辑器动作 | 不做（边界） |
| ShowBookmarks | 搜索与导航 | 已实现 |
| ShowBundleLocalizationDialogAction | 平台通用编辑器动作 | 不做（边界） |
| ShowColorPicker | 平台通用编辑器动作 | 不做（边界） |
| ShowConnectionConfigurationWidgetInternalAction | 平台通用编辑器动作 | 不做（边界） |
| ShowContent | 平台通用编辑器动作 | 不做（边界） |
| ShowControlFlow | 平台通用编辑器动作 | 不做（边界） |
| ShowDemoAltClickPromoter | 平台通用编辑器动作 | 不做（边界） |
| ShowDemoFeedbackDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowDemoFeedbackDialogWithEmail | 平台通用编辑器动作 | 不做（边界） |
| ShowDemoLuxWindow | 平台通用编辑器动作 | 不做（边界） |
| ShowDemoLuxWindowClient | 平台通用编辑器动作 | 不做（边界） |
| ShowEditorExperienceSurveyAction | 平台通用编辑器动作 | 不做（边界） |
| ShowEdtUtilizationChart | 平台通用编辑器动作 | 不做（边界） |
| ShowErrorDescription | 平台通用编辑器动作 | 不做（边界） |
| ShowEvaluationFeedbackRequest | 平台通用编辑器动作 | 不做（边界） |
| ShowExecutionPoint | 平台通用编辑器动作 | 不做（边界） |
| ShowExperiments | 平台通用编辑器动作 | 不做（边界） |
| ShowExternalDemoFeedbackWithStatsAction | 平台通用编辑器动作 | 不做（边界） |
| ShowFilePath | 平台通用编辑器动作 | 不做（边界） |
| ShowFilterPopup | 平台通用编辑器动作 | 不做（边界） |
| ShowFontsUsedByEditor | 平台通用编辑器动作 | 不做（边界） |
| ShowGotItDemo | 平台通用编辑器动作 | 不做（边界） |
| ShowGutterIconsSettings | 平台通用编辑器动作 | 不做（边界） |
| ShowHideDebugInfoInUi | 平台通用编辑器动作 | 不做（边界） |
| ShowHoverInfo | 平台通用编辑器动作 | 不做（边界） |
| ShowIconsNotPatchedForExpUi | 平台通用编辑器动作 | 不做（边界） |
| ShowInIdeDemoFeedbackWithStats | 平台通用编辑器动作 | 不做（边界） |
| ShowInlineCompletionStatistics | 平台通用编辑器动作 | 不做（边界） |
| ShowIntentionActions | 平台通用编辑器动作 | 不做（边界） |
| ShowLearnPanel | 平台通用编辑器动作 | 不做（边界） |
| ShowLegacyGlibcSurveyAction | 平台通用编辑器动作 | 不做（边界） |
| ShowLiveRunConfigurations | 平台通用编辑器动作 | 不做（边界） |
| ShowLocalizationFeedbackDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowLog | 平台通用编辑器动作 | 不做（边界） |
| ShowLuxInspectorDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowMainMenu | 平台通用编辑器动作 | 不做（边界） |
| ShowMcpTools | 平台通用编辑器动作 | 不做（边界） |
| ShowMembersInNavigationBar | 平台通用编辑器动作 | 不做（边界） |
| ShowNavBar | 平台通用编辑器动作 | 不做（边界） |
| ShowNonRetinaImages | 平台通用编辑器动作 | 不做（边界） |
| ShowOnDiagramHierarchyToolbar | 平台通用编辑器动作 | 不做（边界） |
| ShowOnDiagramUsageToolbar | 平台通用编辑器动作 | 不做（边界） |
| ShowOpenedComposites | 平台通用编辑器动作 | 不做（边界） |
| ShowParameterHintsSettings | 平台通用编辑器动作 | 不做（边界） |
| ShowPatchEngineDiagnosticDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowPluginLoadingState | 平台通用编辑器动作 | 不做（边界） |
| ShowPlugins | 平台通用编辑器动作 | 不做（边界） |
| ShowPopupMenu | 平台通用编辑器动作 | 不做（边界） |
| ShowPoweredProgress | 平台通用编辑器动作 | 不做（边界） |
| ShowProcessWindow | 平台通用编辑器动作 | 不做（边界） |
| ShowProjectStructureSettings | 平台通用编辑器动作 | 不做（边界） |
| ShowPropertiesComponent | 平台通用编辑器动作 | 不做（边界） |
| ShowReformatFileDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowRegisteredRemoteApis | 平台通用编辑器动作 | 不做（边界） |
| ShowRegistry | 平台通用编辑器动作 | 不做（边界） |
| ShowRemoteHostSettingsAction | 平台通用编辑器动作 | 不做（边界） |
| ShowSearchEverywhereItemInfo | 平台通用编辑器动作 | 不做（边界） |
| ShowSearchHistory | 平台通用编辑器动作 | 不做（边界） |
| ShowSettings | 平台通用编辑器动作 | 不做（边界） |
| ShowSettingsAndFindUsages | 平台通用编辑器动作 | 不做（边界） |
| ShowSettingsChangesLogFile | 平台通用编辑器动作 | 不做（边界） |
| ShowSettingsWithAddedPattern | 平台通用编辑器动作 | 不做（边界） |
| ShowSplash | 平台通用编辑器动作 | 不做（边界） |
| ShowSQLLog | 平台通用编辑器动作 | 不做（边界） |
| ShowTraceMachineId | 平台通用编辑器动作 | 不做（边界） |
| ShowTrialDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowTrustProjectDialog | 平台通用编辑器动作 | 不做（边界） |
| ShowTypeBookmarks | 平台通用编辑器动作 | 不做（边界） |
| ShowTypeDependencyDiagramAction | 图表与图示 | 不做（边界） |
| ShowUmlDiagram | 图表与图示 | 不做（边界） |
| ShowUmlDiagramPopup | 图表与图示 | 不做（边界） |
| ShowUpdateDialogAction | 平台通用编辑器动作 | 不做（边界） |
| ShowUpgradeFeedbackNotification | 平台通用编辑器动作 | 不做（边界） |
| ShowUsageFeatures | 平台通用编辑器动作 | 不做（边界） |
| ShowUsages | 搜索与导航 | 已实现 |
| ShowWorkspaceFileState | 平台通用编辑器动作 | 不做（边界） |
| ShowWslSatisfactionDialog | 平台通用编辑器动作 | 不做（边界） |
| SilentCodeCleanup | 平台通用编辑器动作 | 不做（边界） |
| SilentHeapDumpSnapshot | 平台通用编辑器动作 | 不做（边界） |
| SimulateFreeze | 平台通用编辑器动作 | 不做（边界） |
| SimulateRWFreeze | 平台通用编辑器动作 | 不做（边界） |
| SkipWindowDeactivationEvents | 平台通用编辑器动作 | 不做（边界） |
| SliceBackward | 平台通用编辑器动作 | 不做（边界） |
| SliceForward | 平台通用编辑器动作 | 不做（边界） |
| SmartSelect | 平台通用编辑器动作 | 不做（边界） |
| SmartStepInto | 平台通用编辑器动作 | 不做（边界） |
| SmartTypeCompletion | 平台通用编辑器动作 | 不做（边界） |
| SmartUnSelect | 平台通用编辑器动作 | 不做（边界） |
| SpeedSearch | 平台通用编辑器动作 | 不做（边界） |
| SplitHorizontally | 平台通用编辑器动作 | 不做（边界） |
| SplitVertically | 平台通用编辑器动作 | 不做（边界） |
| sql.ChangeDialect | 数据库结构浏览 | 已实现 |
| Sql.EditParameter | 数据库结构浏览 | 已实现 |
| sql.ExtractFunctionAction | 数据库结构浏览 | 已实现 |
| sql.ExtractNamedQueryAction | 数据库结构浏览 | 已实现 |
| sql.IntroduceAliasAction | 数据库结构浏览 | 已实现 |
| sql.SelectCurrentStatement | 数据库结构浏览 | 已实现 |
| sql.SelectInDatabaseView | 数据库结构浏览 | 已实现 |
| SshPromptDialogsInternalAction | 平台通用编辑器动作 | 不做（边界） |
| Start.Use.Vcs | 平台通用编辑器动作 | 不做（边界） |
| StartDataGripOnboardingTour | 平台通用编辑器动作 | 不做（边界） |
| StartNewUiOnboarding | 平台通用编辑器动作 | 不做（边界） |
| StartStopMacroRecording | 平台通用编辑器动作 | 不做（边界） |
| StartWizardAction | 平台通用编辑器动作 | 不做（边界） |
| StatisticsPanel.Show.Compact | 平台通用编辑器动作 | 不做（边界） |
| StatisticsPanel.Show.Detailed | 平台通用编辑器动作 | 不做（边界） |
| StatisticsPanel.Show.Off | 平台通用编辑器动作 | 不做（边界） |
| StatusTextModeAction | 平台通用编辑器动作 | 不做（边界） |
| StepInto | 平台通用编辑器动作 | 不做（边界） |
| StepOut | 平台通用编辑器动作 | 不做（边界） |
| StepOver | 调试与运行 | 不做（边界） |
| Stop | 平台通用编辑器动作 | 不做（边界） |
| StopBackgroundProcesses | 平台通用编辑器动作 | 不做（边界） |
| StopForwardingAction | 平台通用编辑器动作 | 不做（边界） |
| StoreDefaultLayout | 平台通用编辑器动作 | 不做（边界） |
| StoreNewLayout | 平台通用编辑器动作 | 不做（边界） |
| StretchSplitToBottom | 平台通用编辑器动作 | 不做（边界） |
| StretchSplitToLeft | 平台通用编辑器动作 | 不做（边界） |
| StretchSplitToRight | 平台通用编辑器动作 | 不做（边界） |
| StretchSplitToTop | 平台通用编辑器动作 | 不做（边界） |
| StructuralSearchPlugin.StructuralReplaceAction | 平台通用编辑器动作 | 不做（边界） |
| StructuralSearchPlugin.StructuralSearchAction | 平台通用编辑器动作 | 不做（边界） |
| SurroundWith | 平台通用编辑器动作 | 不做（边界） |
| SurroundWithEmmet | 平台通用编辑器动作 | 不做（边界） |
| SurroundWithLiveTemplate | 平台通用编辑器动作 | 不做（边界） |
| SurroundWithTagTemplate | 平台通用编辑器动作 | 不做（边界） |
| SwapSidesInDiffWindow | 平台通用编辑器动作 | 不做（边界） |
| SwapThreeWayColorModeInDiffWindow | 平台通用编辑器动作 | 不做（边界） |
| SwitchCoverage | 调试与运行 | 不做（边界） |
| Switcher | 搜索与导航 | 已实现 |
| SwitcherBackward | 搜索与导航 | 已实现 |
| SwitcherBackwardFallback | 搜索与导航 | 已实现 |
| SwitcherFallback | 搜索与导航 | 已实现 |
| SwitcherForward | 搜索与导航 | 已实现 |
| SwitcherForwardFallback | 搜索与导航 | 已实现 |
| SwitcherIterateItems | 搜索与导航 | 已实现 |
| SwitcherIterateItemsFallback | 搜索与导航 | 已实现 |
| SwitcherNextProblem | 搜索与导航 | 已实现 |
| SwitcherNextProblemFallback | 搜索与导航 | 已实现 |
| SwitcherPreviousProblem | 搜索与导航 | 已实现 |
| SwitcherPreviousProblemFallback | 搜索与导航 | 已实现 |
| SwitcherRecentEditedChangedToggleCheckBox | 搜索与导航 | 已实现 |
| SwitcherRecentEditedChangedToggleCheckBoxFallback | 搜索与导航 | 已实现 |
| SwitchFileBasedIndexStorageAction | 平台通用编辑器动作 | 不做（边界） |
| SwitchHeaderSource | 平台通用编辑器动作 | 不做（边界） |
| SwitchIdeScaleAction | 平台通用编辑器动作 | 不做（边界） |
| Synchronize | 平台通用编辑器动作 | 不做（边界） |
| SynchronizeCurrentFile | 平台通用编辑器动作 | 不做（边界） |
| Table-scrollDownChangeSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-scrollDownExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-scrollUpChangeSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-scrollUpExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectFirstColumn | 平台通用编辑器动作 | 不做（边界） |
| Table-selectFirstColumnExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectFirstRow | 平台通用编辑器动作 | 不做（边界） |
| Table-selectFirstRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectLastColumn | 平台通用编辑器动作 | 不做（边界） |
| Table-selectLastColumnExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectLastRow | 平台通用编辑器动作 | 不做（边界） |
| Table-selectLastRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectNextColumn | 平台通用编辑器动作 | 不做（边界） |
| Table-selectNextColumnExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectNextRow | 平台通用编辑器动作 | 不做（边界） |
| Table-selectNextRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectPreviousColumn | 平台通用编辑器动作 | 不做（边界） |
| Table-selectPreviousColumnExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-selectPreviousRow | 平台通用编辑器动作 | 不做（边界） |
| Table-selectPreviousRowExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Table-startEditing | 平台通用编辑器动作 | 不做（边界） |
| table.structure.editor.apply | 数据库结构浏览 | 已实现 |
| table.structure.editor.revert | 数据库结构浏览 | 已实现 |
| table.structure.editor.update | 数据库结构浏览 | 已实现 |
| TableResult.GrowSelection | 平台通用编辑器动作 | 不做（边界） |
| TableResult.SelectAllOccurrences | 平台通用编辑器动作 | 不做（边界） |
| TableResult.SelectColumn | 平台通用编辑器动作 | 不做（边界） |
| TableResult.SelectNextOccurrence | 平台通用编辑器动作 | 不做（边界） |
| TableResult.ShrinkSelection | 平台通用编辑器动作 | 不做（边界） |
| TableResult.UnselectPreviousOccurrence | 平台通用编辑器动作 | 不做（边界） |
| TabList | 平台通用编辑器动作 | 不做（边界） |
| TechnicalSupport | 平台通用编辑器动作 | 不做（边界） |
| TemplateProjectProperties | 平台通用编辑器动作 | 不做（边界） |
| Terminal.AiAgents.LaunchJunieCli | 终端 | 不做（边界） |
| Terminal.ClearBuffer | 终端 | 不做（边界） |
| Terminal.ClearPrompt | 终端 | 不做（边界） |
| Terminal.CloseSession | 终端 | 不做（边界） |
| Terminal.CloseTab | 终端 | 不做（边界） |
| Terminal.CommandCompletion | 终端 | 不做（边界） |
| Terminal.CommandCompletion.InsertSuggestion | 终端 | 不做（边界） |
| Terminal.CommandCompletion.Invoke | 终端 | 不做（边界） |
| Terminal.CommandCompletion.SelectSuggestionAbove | 终端 | 不做（边界） |
| Terminal.CommandCompletion.SelectSuggestionBelow | 终端 | 不做（边界） |
| Terminal.Completion.ShowFeedbackNotification | 终端 | 不做（边界） |
| Terminal.CopyBlock | 终端 | 不做（边界） |
| Terminal.CopySelectedText | 终端 | 不做（边界） |
| Terminal.CreateRectangularSelectionOnMouseDrag | 终端 | 不做（边界） |
| Terminal.DeletePreviousWord | 终端 | 不做（边界） |
| Terminal.Escape | 终端 | 不做（边界） |
| Terminal.ExpandBlockSelectionAbove | 终端 | 不做（边界） |
| Terminal.ExpandBlockSelectionBelow | 终端 | 不做（边界） |
| Terminal.Find | 终端 | 不做（边界） |
| Terminal.InsertInlineCompletion | 终端 | 不做（边界） |
| Terminal.LineDown | 终端 | 不做（边界） |
| Terminal.LineUp | 终端 | 不做（边界） |
| Terminal.MoveToEditor | 终端 | 不做（边界） |
| Terminal.MoveToolWindowTabLeft | 终端 | 不做（边界） |
| Terminal.MoveToolWindowTabRight | 终端 | 不做（边界） |
| Terminal.NewTab | 终端 | 不做（边界） |
| Terminal.OpenInReworkedTerminal | 终端 | 不做（边界） |
| Terminal.OpenInTerminal | 终端 | 不做（边界） |
| Terminal.PageDown | 终端 | 不做（边界） |
| Terminal.PageUp | 终端 | 不做（边界） |
| Terminal.Paste | 终端 | 不做（边界） |
| Terminal.PasteFromHistory | 终端 | 不做（边界） |
| Terminal.PasteSelection | 终端 | 不做（边界） |
| Terminal.RenameSession | 终端 | 不做（边界） |
| Terminal.RenameSessionInEditor | 终端 | 不做（边界） |
| Terminal.SearchInCommandHistory | 终端 | 不做（边界） |
| Terminal.SelectAll | 终端 | 不做（边界） |
| Terminal.SelectBlockAbove | 终端 | 不做（边界） |
| Terminal.SelectBlockBelow | 终端 | 不做（边界） |
| Terminal.SelectLastBlock | 终端 | 不做（边界） |
| Terminal.SelectPrompt | 终端 | 不做（边界） |
| Terminal.Settings | 终端 | 不做（边界） |
| Terminal.ShowDocumentation | 终端 | 不做（边界） |
| Terminal.SmartCommandExecution.Debug | 终端 | 不做（边界） |
| Terminal.SmartCommandExecution.Run | 终端 | 不做（边界） |
| Terminal.SwitchFocusToEditor | 终端 | 不做（边界） |
| Terminal.ToggleEmulatorBadge | 终端 | 不做（边界） |
| Terminal.UseClassicEngine | 终端 | 不做（边界） |
| Terminal.UseDoubleLinePrompt | 终端 | 不做（边界） |
| Terminal.UseNewTerminalEngine | 终端 | 不做（边界） |
| Terminal.UseReworkedEngine | 终端 | 不做（边界） |
| Terminal.UseShellPrompt | 终端 | 不做（边界） |
| Terminal.UseSingleLinePrompt | 终端 | 不做（边界） |
| TerminalDecreaseFontSize | 终端 | 不做（边界） |
| TerminalIncreaseFontSize | 终端 | 不做（边界） |
| TerminalNewPredefinedSession | 终端 | 不做（边界） |
| TerminalResetFontSize | 终端 | 不做（边界） |
| TestCoroutineProgress | 平台通用编辑器动作 | 不做（边界） |
| TestGestureAction | 平台通用编辑器动作 | 不做（边界） |
| TestIconMappings | 平台通用编辑器动作 | 不做（边界） |
| TestJbProtocolCommand | 平台通用编辑器动作 | 不做（边界） |
| TestParseEventsSchemeAction | 平台通用编辑器动作 | 不做（边界） |
| TestProgressWindow | 平台通用编辑器动作 | 不做（边界） |
| TestRubberDuckDebuggerAction | 平台通用编辑器动作 | 不做（边界） |
| TestSearchContributors | 平台通用编辑器动作 | 不做（边界） |
| TextComponent.ClearAction | 外部系统与构建 | 不做（边界） |
| TextEditorWithPreview.Layout.EditorAndPreview | 文档与富文本 | 不做（边界） |
| TextEditorWithPreview.Layout.EditorOnly | 文档与富文本 | 不做（边界） |
| TextEditorWithPreview.Layout.PreviewOnly | 文档与富文本 | 不做（边界） |
| TextEditorWithPreview.SplitHorizontally | 文档与富文本 | 不做（边界） |
| TextEditorWithPreview.SplitVertically | 文档与富文本 | 不做（边界） |
| TextSearchAction | 平台通用编辑器动作 | 不做（边界） |
| ThinClientCompletionLatencyReport | 平台通用编辑器动作 | 不做（边界） |
| ThinClientVersionMismatch | 平台通用编辑器动作 | 不做（边界） |
| TodoViewEditSource | 平台通用编辑器动作 | 不做（边界） |
| TodoViewGroupByFlattenPackage | 平台通用编辑器动作 | 不做（边界） |
| TodoViewGroupByShowModules | 平台通用编辑器动作 | 不做（边界） |
| TodoViewGroupByShowPackages | 平台通用编辑器动作 | 不做（边界） |
| ToggleBookmark | 搜索与导航 | 已实现 |
| ToggleBookmark0 | 搜索与导航 | 已实现 |
| ToggleBookmark1 | 搜索与导航 | 已实现 |
| ToggleBookmark2 | 搜索与导航 | 已实现 |
| ToggleBookmark3 | 搜索与导航 | 已实现 |
| ToggleBookmark4 | 搜索与导航 | 已实现 |
| ToggleBookmark5 | 搜索与导航 | 已实现 |
| ToggleBookmark6 | 搜索与导航 | 已实现 |
| ToggleBookmark7 | 搜索与导航 | 已实现 |
| ToggleBookmark8 | 搜索与导航 | 已实现 |
| ToggleBookmark9 | 搜索与导航 | 已实现 |
| ToggleBookmarkA | 搜索与导航 | 已实现 |
| ToggleBookmarkB | 搜索与导航 | 已实现 |
| ToggleBookmarkC | 搜索与导航 | 已实现 |
| ToggleBookmarkD | 搜索与导航 | 已实现 |
| ToggleBookmarkE | 搜索与导航 | 已实现 |
| ToggleBookmarkF | 搜索与导航 | 已实现 |
| ToggleBookmarkG | 搜索与导航 | 已实现 |
| ToggleBookmarkH | 搜索与导航 | 已实现 |
| ToggleBookmarkI | 搜索与导航 | 已实现 |
| ToggleBookmarkJ | 搜索与导航 | 已实现 |
| ToggleBookmarkK | 搜索与导航 | 已实现 |
| ToggleBookmarkL | 搜索与导航 | 已实现 |
| ToggleBookmarkM | 搜索与导航 | 已实现 |
| ToggleBookmarkN | 搜索与导航 | 已实现 |
| ToggleBookmarkO | 搜索与导航 | 已实现 |
| ToggleBookmarkP | 搜索与导航 | 已实现 |
| ToggleBookmarkQ | 搜索与导航 | 已实现 |
| ToggleBookmarkR | 搜索与导航 | 已实现 |
| ToggleBookmarkS | 搜索与导航 | 已实现 |
| ToggleBookmarkT | 搜索与导航 | 已实现 |
| ToggleBookmarkU | 搜索与导航 | 已实现 |
| ToggleBookmarkV | 搜索与导航 | 已实现 |
| ToggleBookmarkW | 搜索与导航 | 已实现 |
| ToggleBookmarkWithMnemonic | 搜索与导航 | 已实现 |
| ToggleBookmarkX | 搜索与导航 | 已实现 |
| ToggleBookmarkY | 搜索与导航 | 已实现 |
| ToggleBookmarkZ | 搜索与导航 | 已实现 |
| ToggleBreakpointEnabled | 平台通用编辑器动作 | 不做（边界） |
| ToggleCompactMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleCompletionHintsAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleContentUiTypeMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleDistractionFreeMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleDockMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleEssentialHighlighting | 平台通用编辑器动作 | 不做（边界） |
| ToggleFileBasedIndexes | 平台通用编辑器动作 | 不做（边界） |
| ToggleFindInSelection | 平台通用编辑器动作 | 不做（边界） |
| ToggleFlameGraphViewAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleFloatingMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleFocusMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleFullScreen | 平台通用编辑器动作 | 不做（边界） |
| ToggleIncompleteMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleInlayHintsGloballyAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleInlineHintsAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleLineBreakpoint | 平台通用编辑器动作 | 不做（边界） |
| ToggleMarkupDebugModeAction | 平台通用编辑器动作 | 不做（边界） |
| TogglePinnedMode | 平台通用编辑器动作 | 不做（边界） |
| TogglePopupHints | 平台通用编辑器动作 | 不做（边界） |
| TogglePowerSave | 平台通用编辑器动作 | 不做（边界） |
| TogglePresentationAssistantAction | 平台通用编辑器动作 | 不做（边界） |
| TogglePresentationMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleProjectedMainFrameVisibility | 平台通用编辑器动作 | 不做（边界） |
| ToggleReadOnlyAttribute | 平台通用编辑器动作 | 不做（边界） |
| ToggleRenderedDocPresentation | 文档与富文本 | 不做（边界） |
| ToggleRenderedDocPresentationForAll | 文档与富文本 | 不做（边界） |
| ToggleScrollToResultsDuringTypingAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleSearchEverywhereMlSorting | 平台通用编辑器动作 | 不做（边界） |
| ToggleSideMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleSmartMode.DaemonConnection | 外部系统与构建 | 不做（边界） |
| ToggleSmartMode.SplitMode | 外部系统与构建 | 不做（边界） |
| ToggleSmartMode.TcpLink | 外部系统与构建 | 不做（边界） |
| ToggleTableViewColorBooleanColumnsAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleTableViewColoringModeDivergingAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleTableViewColoringModeOffAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleTableViewColoringModeSequentialAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleTableViewColorPerColumnAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleTableViewColorPerTableAction | 平台通用编辑器动作 | 不做（边界） |
| ToggleTemporaryLineBreakpoint | 平台通用编辑器动作 | 不做（边界） |
| ToggleThreeSideInBlankDiffWindow | 平台通用编辑器动作 | 不做（边界） |
| ToggleUnusedState | 平台通用编辑器动作 | 不做（边界） |
| ToggleWindowedMode | 平台通用编辑器动作 | 不做（边界） |
| ToggleZenMode | 平台通用编辑器动作 | 不做（边界） |
| ToolboxWelcomeRemdevAction | 平台通用编辑器动作 | 不做（边界） |
| ToolWindowShowNamesAction | 平台通用编辑器动作 | 不做（边界） |
| TopStripeEnableAction | 平台通用编辑器动作 | 不做（边界） |
| TransferSettingsDemoAction | 平台通用编辑器动作 | 不做（边界） |
| Tree-scrollDownChangeSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-scrollDownExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-scrollUpChangeSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-scrollUpExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectAll | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectChild | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectChildExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectFirst | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectFirstExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectLast | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectLastExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectNext | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectNextExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectNextSibling | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectParent | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectParentExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectParentNoCollapse | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectPrevious | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectPreviousExtendSelection | 平台通用编辑器动作 | 不做（边界） |
| Tree-selectPreviousSibling | 平台通用编辑器动作 | 不做（边界） |
| Tree-startEditing | 平台通用编辑器动作 | 不做（边界） |
| TriggerLowMemoryNotification | 平台通用编辑器动作 | 不做（边界） |
| TriggerProjectIndexableFilesFilterHealthCheck | 平台通用编辑器动作 | 不做（边界） |
| TrustProject | 平台通用编辑器动作 | 不做（边界） |
| TW.CloseAllTabs | 外部系统与构建 | 不做（边界） |
| TW.CloseOtherTabs | 外部系统与构建 | 不做（边界） |
| TW.MoveToNextSplitter | 外部系统与构建 | 不做（边界） |
| TW.MoveToPreviousSplitter | 外部系统与构建 | 不做（边界） |
| TW.SplitAndMoveDown | 外部系统与构建 | 不做（边界） |
| TW.SplitAndMoveRight | 外部系统与构建 | 不做（边界） |
| TW.SplitDown | 外部系统与构建 | 不做（边界） |
| TW.SplitRight | 外部系统与构建 | 不做（边界） |
| TW.Unsplit | 外部系统与构建 | 不做（边界） |
| TypeChars | 平台通用编辑器动作 | 不做（边界） |
| TypeHierarchy | 搜索与导航 | 已实现 |
| TypeHierarchy.Class | 搜索与导航 | 已实现 |
| TypeHierarchy.Subtypes | 搜索与导航 | 已实现 |
| TypeHierarchy.Supertypes | 搜索与导航 | 已实现 |
| TypeHierarchyBase.BaseOnThisType | 搜索与导航 | 已实现 |
| TypingLatencyReport | 平台通用编辑器动作 | 不做（边界） |
| UiDebugger | 平台通用编辑器动作 | 不做（边界） |
| UIFreeze | 平台通用编辑器动作 | 不做（边界） |
| UiInspector | 平台通用编辑器动作 | 不做（边界） |
| UiThemeColorPickerAction | 平台通用编辑器动作 | 不做（边界） |
| Uml.CollapseNodes | 图表与图示 | 不做（边界） |
| Uml.ExpandNodes | 图表与图示 | 不做（边界） |
| UML.Find | 图表与图示 | 不做（边界） |
| Uml.NewElement | 图表与图示 | 不做（边界） |
| Uml.NodeIntentions | 图表与图示 | 不做（边界） |
| UML.SaveDiagram | 图表与图示 | 不做（边界） |
| UML.ShowChanges | 图表与图示 | 不做（边界） |
| Uml.ShowDiff | 图表与图示 | 不做（边界） |
| UML.ShowStructure | 图表与图示 | 不做（边界） |
| UnattendedHostMenuLabel | 平台通用编辑器动作 | 不做（边界） |
| UndockMode | 平台通用编辑器动作 | 不做（边界） |
| UndoClearAction | 平台通用编辑器动作 | 不做（边界） |
| UndoDumpAction | 平台通用编辑器动作 | 不做（边界） |
| UniversalFileChooser.FocusPath | 外部系统与构建 | 不做（边界） |
| Unscramble | 平台通用编辑器动作 | 不做（边界） |
| UnselectPreviousOccurrence | 平台通用编辑器动作 | 不做（边界） |
| Unsplit | 平台通用编辑器动作 | 不做（边界） |
| UnsplitAll | 平台通用编辑器动作 | 不做（边界） |
| UntrustProject | 平台通用编辑器动作 | 不做（边界） |
| Unwrap | 平台通用编辑器动作 | 不做（边界） |
| UpdateFiles | 平台通用编辑器动作 | 不做（边界） |
| UpdateRunningApplication | 调试与运行 | 不做（边界） |
| UsageFiltering.Comments | 搜索与导航 | 已实现 |
| UsageFiltering.GeneratedCode | 搜索与导航 | 已实现 |
| UsageFiltering.Imports | 搜索与导航 | 已实现 |
| UsageFiltering.ReadAccess | 搜索与导航 | 已实现 |
| UsageFiltering.WriteAccess | 搜索与导航 | 已实现 |
| UsageGrouping.Directory | 搜索与导航 | 已实现 |
| UsageGrouping.DirectoryStructure | 搜索与导航 | 已实现 |
| UsageGrouping.FileStructure | 搜索与导航 | 已实现 |
| UsageGrouping.FlattenModules | 搜索与导航 | 已实现 |
| UsageGrouping.Module | 搜索与导航 | 已实现 |
| UsageGrouping.Scope | 搜索与导航 | 已实现 |
| UsageGrouping.ShortFilePath | 搜索与导航 | 已实现 |
| UsageGrouping.UsageType | 搜索与导航 | 已实现 |
| UsageView.Exclude | 搜索与导航 | 已实现 |
| UsageView.Include | 搜索与导航 | 已实现 |
| UsageView.Remove | 搜索与导航 | 已实现 |
| UsageView.Rerun | 搜索与导航 | 已实现 |
| UsageView.ShowRecentFindUsages | 搜索与导航 | 已实现 |
| UserInvokedFullAnalysis | 平台通用编辑器动作 | 不做（边界） |
| ValidateLocalHistory | 平台通用编辑器动作 | 不做（边界） |
| ValidateXml | 平台通用编辑器动作 | 不做（边界） |
| Vcs.ApplySelectedChanges | 版本控制与本地历史 | 不做（边界） |
| Vcs.CherryPick | 版本控制与本地历史 | 不做（边界） |
| Vcs.CombinedDiff.CaretToNextBlock | 版本控制与本地历史 | 不做（边界） |
| Vcs.CombinedDiff.CaretToPrevBlock | 版本控制与本地历史 | 不做（边界） |
| Vcs.CombinedDiff.ToggleCollapseAllBlock | 版本控制与本地历史 | 不做（边界） |
| Vcs.CombinedDiff.ToggleCollapseBlock | 版本控制与本地历史 | 不做（边界） |
| Vcs.Commit.CloseDialog | 版本控制与本地历史 | 不做（边界） |
| Vcs.CopyCommitSubjectAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.CopyCurrentBranchName | 版本控制与本地历史 | 不做（边界） |
| Vcs.CopyRevisionNumberAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.EnableDisableCombinedDiff | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.ExcludeChangedLinesFromCommit | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.IncludeChangedLinesIntoCommit | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.IncludeWholeChangedLinesIntoCommit | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.ResolveConflictsInImports | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.ShowCombinedDiff | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.ShowDiffInEditorTab | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.ShowDiffInNewWindow | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.ToggleDiffAligningMode | 版本控制与本地历史 | 不做（边界） |
| Vcs.Diff.ToggleSearchInChanges | 版本控制与本地历史 | 不做（边界） |
| Vcs.EditSource | 版本控制与本地历史 | 不做（边界） |
| Vcs.GetVersion | 版本控制与本地历史 | 不做（边界） |
| Vcs.IntegrateProject | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.AlignLabels | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.AnnotateRevisionAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.CheckFirstCommitsIndexData | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.CheckSelectedCommitsIndexData | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.CollapseAll | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.CompactReferencesView | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.CompareRevisions | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.EnableFilterByRegexAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ExpandAll | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.FocusTextFilter | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.GoToChild | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.GoToParent | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.GoToRef | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.InvalidateCaches | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.MatchCaseAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.MoveDiffPreviewToBottom | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.MoveDiffPreviewToRight | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.OpenAnotherTab | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.OpenAnotherTabInEditor | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.OpenRepositoryVersion | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.PreferCommitDate | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.Refresh | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ResumeIndexing | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.SelectInLog | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowAllAffected | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowBigRepositories | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowChangesFromParents | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowDetailsAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowDiffPreview | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowLongEdges | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowOnlyAffectedChanges | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowRootsColumnAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowSettingsAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowTagNames | 版本控制与本地历史 | 不做（边界） |
| Vcs.Log.ShowTooltip | 版本控制与本地历史 | 不做（边界） |
| Vcs.MoveChangedLinesToChangelist | 版本控制与本地历史 | 不做（边界） |
| Vcs.OpenRepositoryVersion | 版本控制与本地历史 | 不做（边界） |
| Vcs.Operations.Popup.Annotate | 版本控制与本地历史 | 不做（边界） |
| Vcs.Push | 版本控制与本地历史 | 不做（边界） |
| Vcs.Push.Force | 版本控制与本地历史 | 不做（边界） |
| Vcs.Push.Simple | 版本控制与本地历史 | 不做（边界） |
| Vcs.QuickListPopupAction | 版本控制与本地历史 | 不做（边界） |
| Vcs.ReformatCommitMessage | 版本控制与本地历史 | 不做（边界） |
| Vcs.RefreshFileHistory | 版本控制与本地历史 | 不做（边界） |
| Vcs.RevertSelectedChanges | 版本控制与本地历史 | 不做（边界） |
| Vcs.RollbackChangedLines | 版本控制与本地历史 | 不做（边界） |
| Vcs.RunCommitChecks | 版本控制与本地历史 | 不做（边界） |
| Vcs.Shelf.Apply | 版本控制与本地历史 | 不做（边界） |
| Vcs.Shelf.Drop | 版本控制与本地历史 | 不做（边界） |
| Vcs.Shelf.Pop | 版本控制与本地历史 | 不做（边界） |
| Vcs.Shelf.UnshelveChanges | 版本控制与本地历史 | 不做（边界） |
| Vcs.Shelf.UnshelveChangesAndRemove | 版本控制与本地历史 | 不做（边界） |
| Vcs.Show.Local.Changes | 版本控制与本地历史 | 不做（边界） |
| Vcs.Show.Log | 版本控制与本地历史 | 不做（边界） |
| Vcs.Show.Shelf | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowConsoleTab | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowDiffChangedLines | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowDiffWithLocal | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowDiffWithLocal.Before | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowHistoryForBlock | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowHistoryForRevision | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowMessageHistory | 版本控制与本地历史 | 不做（边界） |
| Vcs.ShowTabbedFileHistory | 版本控制与本地历史 | 不做（边界） |
| Vcs.ToggleAmendCommitMode | 版本控制与本地历史 | 不做（边界） |
| Vcs.Toolbar.ShowMoreActions | 版本控制与本地历史 | 不做（边界） |
| Vcs.UpdateProject | 版本控制与本地历史 | 不做（边界） |
| Vcs.VcsClone | 版本控制与本地历史 | 不做（边界） |
| VcsHistory.ShowAllAffected | 版本控制与本地历史 | 不做（边界） |
| VcsShowCurrentChangeMarker | 版本控制与本地历史 | 不做（边界） |
| VcsShowNextChangeMarker | 版本控制与本地历史 | 不做（边界） |
| VcsShowPrevChangeMarker | 版本控制与本地历史 | 不做（边界） |
| VcsToolbarLabelAction | 版本控制与本地历史 | 不做（边界） |
| VerifyRdEelAction | 平台通用编辑器动作 | 不做（边界） |
| ViewBreakpoints | 平台通用编辑器动作 | 不做（边界） |
| ViewImportPopups | 平台通用编辑器动作 | 不做（边界） |
| ViewInplaceComments | 平台通用编辑器动作 | 不做（边界） |
| ViewMainMenu | 平台通用编辑器动作 | 不做（边界） |
| ViewMembersInNavigationBar | 平台通用编辑器动作 | 不做（边界） |
| ViewNavigationBar | 平台通用编辑器动作 | 不做（边界） |
| ViewNewToolbarAction | 平台通用编辑器动作 | 不做（边界） |
| ViewObsoleteNavBarAction | 平台通用编辑器动作 | 不做（边界） |
| ViewObsoleteToolbarAction | 平台通用编辑器动作 | 不做（边界） |
| ViewOfflineInspection | 平台通用编辑器动作 | 不做（边界） |
| ViewSource | 平台通用编辑器动作 | 不做（边界） |
| ViewStatusBar | 平台通用编辑器动作 | 不做（边界） |
| ViewToolBar | 平台通用编辑器动作 | 不做（边界） |
| ViewToolButtons | 平台通用编辑器动作 | 不做（边界） |
| VirtualFileInfo | 平台通用编辑器动作 | 不做（边界） |
| WebBrowser | 平台通用编辑器动作 | 不做（边界） |
| WebOpenInAction | 平台通用编辑器动作 | 不做（边界） |
| welcome.screen.left.tab.new.empty.file | 平台通用编辑器动作 | 不做（边界） |
| WelcomeFileChangeLanguage | 平台通用编辑器动作 | 不做（边界） |
| WelcomeMarkdownNewFile | 平台通用编辑器动作 | 不做（边界） |
| WelcomeNewEmptyFile | 平台通用编辑器动作 | 不做（边界） |
| WelcomeOpenGateway | 平台通用编辑器动作 | 不做（边界） |
| WelcomeOpenToolbox | 平台通用编辑器动作 | 不做（边界） |
| WelcomeReopenProjectAction | 平台通用编辑器动作 | 不做（边界） |
| WelcomeSaveFileAction | 平台通用编辑器动作 | 不做（边界） |
| WelcomeScreen.Branches | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.CancelRecentProjectTask | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.ChangeProjectIcon | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.Configure.Export | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.Configure.Import | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.CopyProjectPath | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.CreateDirectoryProject | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.EditGroup | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.NewGroup | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.OpenDirectoryProject | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.OpenSelected | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.RemoveSelected | 外部系统与构建 | 不做（边界） |
| WelcomeScreen.RevealIn | 外部系统与构建 | 不做（边界） |
| WhatsNewAction | 平台通用编辑器动作 | 不做（边界） |
| WindowMode | 平台通用编辑器动作 | 不做（边界） |
| WorkspaceEntitiesJsonClipboard | 平台通用编辑器动作 | 不做（边界） |
| WorkspaceEntitiesJsonLog | 平台通用编辑器动作 | 不做（边界） |
| WorkspaceEntitiesJsonLogFile | 平台通用编辑器动作 | 不做（边界） |
| WriteActionUnderProgress | 平台通用编辑器动作 | 不做（边界） |
| WslSyncAction | 平台通用编辑器动作 | 不做（边界） |
| WysMd.RoundTripAgentReview | 文档与富文本 | 不做（边界） |
| XDebugger.Attach.Dialog.ShowOnlyMyProcessesToggleAction | 调试与运行 | 不做（边界） |
| XDebugger.AttachToProcess | 调试与运行 | 不做（边界） |
| XDebugger.CompareValueWithClipboard | 调试与运行 | 不做（边界） |
| XDebugger.CopyName | 调试与运行 | 不做（边界） |
| XDebugger.CopyValue | 调试与运行 | 不做（边界） |
| XDebugger.CopyWatch | 调试与运行 | 不做（边界） |
| XDebugger.DisableAllButThisBreakpoint | 调试与运行 | 不做（边界） |
| XDebugger.EditWatch | 调试与运行 | 不做（边界） |
| XDebugger.Hotswap.Modified.Files | 调试与运行 | 不做（边界） |
| XDebugger.Inline | 调试与运行 | 不做（边界） |
| XDebugger.Inspect | 调试与运行 | 不做（边界） |
| XDebugger.JumpToSource | 调试与运行 | 不做（边界） |
| XDebugger.JumpToTypeSource | 调试与运行 | 不做（边界） |
| XDebugger.MoveWatchDown | 调试与运行 | 不做（边界） |
| XDebugger.MoveWatchUp | 调试与运行 | 不做（边界） |
| XDebugger.MuteBreakpoints | 调试与运行 | 不做（边界） |
| XDebugger.NewWatch | 调试与运行 | 不做（边界） |
| XDebugger.PauseWatch | 调试与运行 | 不做（边界） |
| XDebugger.PinToTop | 调试与运行 | 不做（边界） |
| XDebugger.PreviewTab | 调试与运行 | 不做（边界） |
| XDebugger.RemoveAllButThisBreakpoint | 调试与运行 | 不做（边界） |
| XDebugger.RemoveAllWatches | 调试与运行 | 不做（边界） |
| XDebugger.RemoveWatch | 调试与运行 | 不做（边界） |
| XDebugger.SeparateWatches | 调试与运行 | 不做（边界） |
| XDebugger.SetValue | 调试与运行 | 不做（边界） |
| XDebugger.Show.Breakpoints.Over.Line.Numbers | 调试与运行 | 不做（边界） |
| XDebugger.ToggleEvaluateExpressionField | 调试与运行 | 不做（边界） |
| XDebugger.ToggleSortValues | 调试与运行 | 不做（边界） |
| XDebugger.UnmuteOnStop | 调试与运行 | 不做（边界） |
| XPathView.Actions.Evaluate | 图表与图示 | 不做（边界） |
| XPathView.Actions.FindByExpression | 图表与图示 | 不做（边界） |
| XPathView.Actions.ShowPath | 图表与图示 | 不做（边界） |
| ZoomCurrentWindow | 平台通用编辑器动作 | 不做（边界） |
| ZoomInIdeAction | 平台通用编辑器动作 | 不做（边界） |
| ZoomOutIdeAction | 平台通用编辑器动作 | 不做（边界） |
