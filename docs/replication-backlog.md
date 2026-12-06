# DataSurf 复刻总清单

最后生成：2026-12-07 00:22（由 `tools/gen-replication-backlog.ps1` 从台账附录 A 生成，勿手改行数据）

## 1. 口径

- 每条最终只能是 **已实现（带证据）** 或 **不做（带理由 + 证据）**，不允许「部分 / 未实现 / 待定」长期挂账。
- 证据四样：单测/集成结果、真实库（PG / MySQL / SQL Server / SQLite，Redis 按需）输出、界面点击路径、截图（前/后/异常；弹窗另加浅色/深色、100%/150%/200%）。
- 批次一律短分支 + PR，合并前过 build / test / format / AOT 四道门禁；并发 5，完成一个补一个。
- 每条证据落 `artifacts/<batch>/`，文件名写清场景；本表「证据」列填绝对路径或 PR 号。

## 2. 台账剩余（118 条）

| # | action id | 模块 | 台账现状 | 归属批次 | 负责人 | 状态 | 证据 |
| ---: | --- | --- | --- | --- | --- | --- | --- |
| 1 | DatabaseView.SetAutoIntrospectionLevelAction | 数据库结构浏览 | 部分 | B10 | — | 待派 | — |
| 2 | DatabaseView.SetColor.Settings | 数据库结构浏览 | 部分 | B10 | — | 待派 | — |
| 3 | DatabaseView.SetColor.Share | 数据库结构浏览 | 部分 | B10 | — | 待派 | — |
| 4 | DatabaseView.SetInheritedIntrospectionLevelAction | 数据库结构浏览 | 部分 | B10 | — | 待派 | — |
| 5 | LocalHistory.ShowHistory | 版本控制与本地历史 | 部分 | B11 | — | 待派 | — |
| 6 | Console.TableResult.ChangeCellEditorLanguage | 结果网格 | 部分 | B2 | — | 待派 | — |
| 7 | Console.TableResult.Copy.Csv.Settings.ForExport | 结果网格 | 部分 | B2 | — | 待派 | — |
| 8 | Console.TableResult.DeleteRows | 结果网格 | 部分 | B2 | — | 待派 | — |
| 9 | Console.TableResult.EditFilterCriteria | 结果网格 | 部分 | B2 | — | 待派 | — |
| 10 | Console.TableResult.EditMaximized.MoveToBottom | 结果网格 | 部分 | B2 | — | 待派 | — |
| 11 | Console.TableResult.EditMaximized.MoveToRight | 结果网格 | 部分 | B2 | — | 待派 | — |
| 12 | Console.TableResult.EditMaximized.ToggleSqlExpressionMode | 结果网格 | 部分 | B2 | — | 待派 | — |
| 13 | Console.TableResult.EditOrdering | 结果网格 | 部分 | B2 | — | 待派 | — |
| 14 | Console.TableResult.EditValueMaximized | 结果网格 | 部分 | B2 | — | 待派 | — |
| 15 | Console.TableResult.NavigateAction | 结果网格 | 部分 | B2 | — | 待派 | — |
| 16 | Console.TableResult.SetNull.Fallback | 结果网格 | 部分 | B2 | — | 待派 | — |
| 17 | Console.TableResult.ShowDumpDialogAction | 结果网格 | 部分 | B2 | — | 待派 | — |
| 18 | Console.TableResult.Submit | 结果网格 | 部分 | B2 | — | 待派 | — |
| 19 | Console.TableResult.SwitchTo.TableView | 结果网格 | 部分 | B2 | — | 待派 | — |
| 20 | Console.TableResult.ToggleFilterComponent | 结果网格 | 部分 | B2 | — | 待派 | — |
| 21 | Console.TableResult.ToggleFilters | 结果网格 | 部分 | B2 | — | 待派 | — |
| 22 | DatabaseView.DeactivateAction | 数据库结构浏览 | 部分 | B5 | — | 待派 | — |
| 23 | DatabaseView.Filter | 数据库结构浏览 | 部分 | B5 | — | 待派 | — |
| 24 | DatabaseView.FullTextSearch | 数据库结构浏览 | 部分 | B5 | — | 待派 | — |
| 25 | DatabaseView.ScrollFromEditor | 数据库结构浏览 | 部分 | B5 | — | 待派 | — |
| 26 | DatabaseView.ShowDiff.Configured | 数据库结构浏览 | 部分 | B5 | — | 待派 | — |
| 27 | DatabaseView.ShowNewImport | 数据库结构浏览 | 部分 | B5 | — | 待派 | — |
| 28 | DatabaseView.AddDataSourceFromPath | 数据库结构浏览 | 部分 | B6 | — | 待派 | — |
| 29 | DatabaseView.AddDataSourceFromUrl | 数据库结构浏览 | 部分 | B6 | — | 待派 | — |
| 30 | DatabaseView.EmptyState.CreateMySqlDemoDataSource | 数据库结构浏览 | 部分 | B6 | — | 待派 | — |
| 31 | DatabaseView.EmptyState.CreatePostgresDemoDataSource | 数据库结构浏览 | 部分 | B6 | — | 待派 | — |
| 32 | DatabaseView.LinkedDataSource.CreateDataSource | 数据库结构浏览 | 部分 | B6 | — | 待派 | — |
| 33 | Console.File.Duplicate | 控制台与 SQL 执行 | 部分 | B7 | — | 待派 | — |
| 34 | Console.Jdbc.Execute.Selection | 控制台与 SQL 执行 | 部分 | B7 | — | 待派 | — |
| 35 | Console.Jdbc.ExplainAnalyse | 控制台与 SQL 执行 | 部分 | B7 | — | 待派 | — |
| 36 | Console.Jdbc.ExplainPlan.Raw | 控制台与 SQL 执行 | 部分 | B7 | — | 待派 | — |
| 37 | Console.SplitLine | 控制台与 SQL 执行 | 部分 | B7 | — | 待派 | — |
| 38 | CodeCompletion | 平台通用编辑器动作 | 部分 | B7 | — | 待派 | — |
| 39 | ActivateProblemsViewToolWindow | 搜索与导航 | 部分 | B8 | — | 待派 | — |
| 40 | ActivateProjectToolWindow | 搜索与导航 | 部分 | B8 | — | 待派 | — |
| 41 | ActivateRunToolWindow | 搜索与导航 | 部分 | B8 | — | 待派 | — |
| 42 | ActivateServicesToolWindow | 搜索与导航 | 部分 | B8 | — | 待派 | — |
| 43 | ActivateStructureToolWindow | 搜索与导航 | 部分 | B8 | — | 待派 | — |
| 44 | MethodHierarchy | 搜索与导航 | 部分 | B9 | — | 待派 | — |
| 45 | MethodHierarchy.BaseOnThisMethod | 搜索与导航 | 部分 | B9 | — | 待派 | — |
| 46 | Console.Jdbc.Debug | 控制台与 SQL 执行 | 未实现 | 待归批 | — | 待派 | — |
| 47 | Console.Toggle.Notebook.Mode | 控制台与 SQL 执行 | 未实现 | 待归批 | — | 待派 | — |
| 48 | Console.Transaction.Debug.LogTxState | 控制台与 SQL 执行 | 未实现 | 待归批 | — | 待派 | — |
| 49 | DatabaseView.DebugRemoteProcess | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 50 | DatabaseView.DebugRoutine | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 51 | DatabaseView.Diagnostic.Node | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 52 | DatabaseView.Diagnostic.Recorder | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 53 | DatabaseView.Diagnostic.TweakTheTree | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 54 | DatabaseView.Diagnostics.DiagnosticRefresh | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 55 | DatabaseView.Diagnostics.DropDetailsLevel | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 56 | DatabaseView.Diagnostics.DumpJdbcColumnMetadata | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 57 | DatabaseView.Diagnostics.DumpModel | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 58 | DatabaseView.Diagnostics.JdbcLog | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 59 | DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 60 | DatabaseView.Dump.Native | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 61 | DatabaseView.DumpToConfiguredSqlDataSource | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 62 | DatabaseView.DumpToSqlDataSource | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 63 | DatabaseView.EditExternalDataAction | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 64 | DatabaseView.Restore.Native | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 65 | DatabaseView.ShowScriptDiagnosticTool | 数据库结构浏览 | 未实现 | 待归批 | — | 待派 | — |
| 66 | AssociateWithFileType | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 67 | BackendBeControlsDSLShowCase | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 68 | ConvertSchemaAction | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 69 | ExtractInterface | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 70 | ExtractSuperclass | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 71 | ForwardPortAction | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 72 | ForwardPortAndNavigateInBrowser | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 73 | GotoSuperMethod | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 74 | IntroduceParameter | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 75 | IntroduceParameterObject | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 76 | MemberPushDown | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 77 | MembersPullUp | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 78 | NavigateInBrowser | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 79 | OverrideFileTypeAction | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 80 | OverrideMethods | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 81 | ReverteOverrideFileTypeAction | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 82 | ScopeView.EditScopes | 搜索与导航 | 未实现 | 待归批 | — | 待派 | — |
| 83 | GotoNextError | 搜索与导航 | 未实现 | B12 | — | 待派 | — |
| 84 | GotoPreviousError | 搜索与导航 | 未实现 | B12 | — | 待派 | — |
| 85 | Console.TableResult.CustomizeGridFloatingToolbar | 结果网格 | 未实现 | B2 | — | 待派 | — |
| 86 | Console.TableResult.DisableGridFloatingToolbar | 结果网格 | 未实现 | B2 | — | 待派 | — |
| 87 | Console.TableResult.MoveGridFloatingPaging.EditorToolbar | 结果网格 | 未实现 | B2 | — | 待派 | — |
| 88 | Console.TableResult.MoveGridFloatingPaging.GridCenter | 结果网格 | 未实现 | B2 | — | 待派 | — |
| 89 | Console.TableResult.MoveGridFloatingPaging.GridLeft | 结果网格 | 未实现 | B2 | — | 待派 | — |
| 90 | Console.TableResult.MoveGridFloatingPaging.GridRight | 结果网格 | 未实现 | B2 | — | 待派 | — |
| 91 | DatabaseView.DataSourceFromModel | 数据库结构浏览 | 未实现 | B5 | — | 待派 | — |
| 92 | DatabaseView.ImportDataSources | 数据库结构浏览 | 未实现 | B5 | — | 待派 | — |
| 93 | DatabaseView.LayoutSqlDataSource | 数据库结构浏览 | 未实现 | B5 | — | 待派 | — |
| 94 | DatabaseView.OpenDataSourcesXml | 数据库结构浏览 | 未实现 | B5 | — | 待派 | — |
| 95 | DatabaseView.OpenSqlDialects | 数据库结构浏览 | 未实现 | B5 | — | 待派 | — |
| 96 | DatabaseView.OpenSqlResolutionScopes | 数据库结构浏览 | 未实现 | B5 | — | 待派 | — |
| 97 | DatabaseView.AddDataSourceFromThat | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 98 | DatabaseView.AddDataSourceHere | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 99 | DatabaseView.AddDriver | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 100 | DatabaseView.AddSrcToFiles | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 101 | DatabaseView.ClearSrcStorage | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 102 | DatabaseView.DataSourceCutAction | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 103 | DatabaseView.DataSourcePasteAction | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 104 | DatabaseView.EmptyState.CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 105 | DatabaseView.EmptyState.CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 106 | DatabaseView.EmptyState.CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 107 | DatabaseView.ImportFromSql | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 108 | DatabaseView.ImportNew | 数据库结构浏览 | 未实现 | B6 | — | 待派 | — |
| 109 | Console.Jdbc.RoleAndWarehouseChooser | 控制台与 SQL 执行 | 未实现 | B7 | — | 待派 | — |
| 110 | Jdbc.OpenConsole.Any | 控制台与 SQL 执行 | 未实现 | B7 | — | 待派 | — |
| 111 | ActivateAIAssistantToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |
| 112 | ActivateCommitToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |
| 113 | ActivateDebugToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |
| 114 | ActivateHierarchyToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |
| 115 | ActivateNuGetToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |
| 116 | ActivateTerminalToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |
| 117 | ActivateUnitTestsToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |
| 118 | ActivateVersionControlToolWindow | 搜索与导航 | 未实现 | B8 | — | 待派 | — |

## 3. 重做与缺陷（优先于新功能）

| 批次 | 范围 | 验收要点 | 负责人 | 状态 | 证据 |
| --- | --- | --- | --- | --- | --- |
| GRID-SORT | 结果网格表头排序：三态切换 + 箭头、服务端 ORDER BY、Shift 多列、方言 NULL 排序、分页/过滤/聚合共存 | PG/MySQL/SQLServer/SQLite 四库真查；列头序号与箭头间距一致；三档缩放截图 | 网格 worker | 进行中 | — |
| GRID-FILTER | 筛选浮层改单层：一背景一边框一内边距，锚定漏斗不遮表头；条件/值列表/搜索/全选清空/应用取消 | 间距实测像素、浅深各一、边距标注图 | 同上 | 进行中 | — |
| GRID-SELECT | 选中行改 DataGrip 浅蓝并区分选中/悬停/失焦选中，正文对比度 ≥4.5:1 | 计算对比度值；不得整行压暗；NULL 色/修改标记仍可读 | 同上 | 进行中 | — |
| P4-1 | 设置页完整重做（7 分类树 + 右栏表单 + Apply/OK/Cancel + 持久化 + 语言切换即时生效） | 与 DataGrip 同位置对比；边距标注；100/150/200% × 浅深 | 待派 | 待派 | — |
| P4-2 | 数据源管理弹窗完整重做（5 分页：General/Options/SSH-SSL/Schemas/Advanced；驱动只读名称+版本） | 分页不跳位；左对齐基线齐；Test Connection 成功/失败回显 | 待派 | 待派 | — |

## 4. 能力域批次

| 批次 | 范围 | 验收要点 | 负责人 | 状态 | 证据 |
| --- | --- | --- | --- | --- | --- |
| EDIT-ADV | 数据编辑高级：值编辑器、批量修改、复制粘贴规则、过滤、聚合、转置、CSV/JSON/Excel 导出、库间复制表数据 | 四库真改真读回；导出文件可打开；转置/聚合有结果截图 | 待派 | 待派 | — |
| CONSOLE-ADV | 控制台高级：执行计划可视化（树/图，四库）、参数化查询、事务控制、查询历史、结果集对比、SQL 格式化与重构 | 计划节点不重叠、可按节点看耗时；事务提交/回滚真落库 | 待派 | 待派 | — |
| STRUCT-TOOLS | 结构工具：完整 DDL、对象依赖、Schema 比较与同步、迁移脚本、ER 图、对象搜索与批量操作 | 生成 DDL 可在目标库执行；比较结果可生成同步脚本；ER 图不重叠可缩放 | 待派 | 待派 | — |
| DSRC-SEC | 数据源安全：SSH 隧道、SSL、Kerberos、云 IAM、代理、只读/生产保护、凭据安全存储 | SSH/SSL 真连；只读保护拦截写操作；凭据不进明文配置 | 待派 | 待派 | — |
| SETTINGS-FULL | 设置与个性化：完整设置树、键位映射（含冲突检测）、主题、编辑器行为、网格行为 | 改一项即生效或明示重启；冲突检测给替代键；重开持久化 | 待派 | 待派 | — |
| I18N | 中英资源底座、语言切换即时生效、全量英文翻译 | 无中文残留清单；伪本地化截断为 0；截图浅深 | i18n worker | 进行中 | — |
| VISUAL-AUDIT | 边距（4/8/12/16/24）、16px 图标五态、28/32px 按钮、100/125/150/200% 缩放、浅深主题、可视化（计划/ER/图表/空态/错误态） | 实测像素表进 docs/ui-parity-plan.md §5；错位/模糊/裁切即退回 | 随各批 | 进行中 | — |
| PERF-DELIVERY | 大结果集（≥10 万行）滚动与分页、冷启动、连接池、安装包与升级 | 10 万行滚动不掉帧；冷启动计时；安装包可装可升 | 待派 | 待派 | — |
| MEM-SAFE | 结果集虚拟化与关闭释放、连接/Reader/流/定时器/事件释放、资源缓存上限、BLOB 按需读、流式导出 + 内存冒烟与 1 小时长稳 | 第 8 节全部验收项；20 轮内存不单调上涨 | 待派 | 待派 | — |

## 5. 派发队列

1. 结果网格三缺陷（进行中，最高优先）。
2. 收尾当前在跑批次：B5b 树检索、i18n 底座、P4 测绘、UI 冒烟套件。
3. 台账剩余 118 条按第 2 节归属批次滚动清理（每批 8–14 条）。
4. P4-1 设置页 → P4-2 数据源弹窗 → EDIT-ADV → CONSOLE-ADV → STRUCT-TOOLS → DSRC-SEC → SETTINGS-FULL → I18N 全量翻译 → PERF-DELIVERY。
5. 并发上限 5；每批合并前跑 UI 冒烟，fail>0 不合。

## 6. 统计

- 台账部分：45 条
- 台账未实现：73 条
- 合计待闭环：118 条

## 7. 代码质量清理（收口后统一做，先锁「不新增」）

### 7.1 基线（2026-12-07 实测，main 上 6690e00）

| 检查 | 命令 | 结果 |
| --- | --- | --- |
| 构建警告 | `dotnet build DataSurf.slnx --nologo -v q -m:1 -nodeReuse:false` | **0 警告 / 0 错误**（exit 0） |
| 格式与分析器 | `dotnet format DataSurf.slnx --verify-no-changes` | **0 处差异**（exit 0，无输出） |

日志：`%TEMP%\ds-build-baseline.log`、`%TEMP%\ds-format-baseline.log`。基线即零，因此「不新增」等价于「保持零」。

### 7.2 每 PR 规则（立即生效）

- 每个 PR 只对**改动文件**跑 `dotnet format DataSurf.slnx --verify-no-changes --include <改动文件列表>`，不得新增任何警告或格式差异。
- 禁止全局 `NoWarn`、禁止关分析器、禁止 `<NoWarn>` 批量塞规则；确需抑制必须单条 `#pragma warning disable`/`SuppressMessage` 并写理由与替代方案。
- 存量不动（当前为零）；发现新代码引入即在本批修掉，不挂账。

### 7.3 收口后集中清理顺序

1. `dotnet format` 自动修格式 / using / 风格。
2. 手工处理可空引用、异常吞噬、并发、CA 规则（CA1xxx/CA2xxx 逐条给理由）。
3. 最后才开 `-warnaserror` 与全量 `--verify-no-changes`，并固定进 CI 四道门禁。

## 8. 内存（泄漏与无限增长现在就修；深度优化收口后做）

### 8.1 现在必须守住（MEM-SAFE 批次，按缺陷对待）

| 项 | 要求 | 验收 |
| --- | --- | --- |
| 结果集常驻 | 网格虚拟化，只保留可视窗口 + 必要缓存；关闭页签/文档后释放结果、撤销栈、事件订阅 | 关页签后 `gcdump` 无结果集根引用 |
| 资源释放 | 连接、命令、DataReader、流、定时器、事件处理器必须可释放；重复开关连接/页签不持续涨 | 10 次开关后托管内存回落 |
| 资源缓存 | 图标、图片、主题资源缓存化且有上限（LRU 或固定容量），不得无限追加 | 缓存计数到上限后不增长 |
| 大字段 | BLOB/CLOB 不预加载，按需分块读取 | 打开含 50MB BLOB 的表，内存增量 < 阈值 |
| 导出 | 流式写，不拼整串；CSV/JSON/Excel 均如此 | 导出 100 万行内存平稳 |

### 8.2 验收测试（新增）

- **内存冒烟**：打开 10 万行结果 → 滚动 → 排序 → 过滤 → 关闭，重复 20 次；托管堆不单调上涨（每轮记录 `GC.GetTotalMemory(true)`，首末差与中位数偏差写进报告）。
- **长稳**：连续开关连接、切换库、执行查询 1 小时，用 `dotnet-counters` 观察 GC 堆与 LOH，不得持续增长。
- 曲线附截图/CSV；出现锯齿式上涨按泄漏缺陷修，不记「以后优化」。

### 8.3 收口后深度优化

- `dotnet-counters` / `dotnet-gcdump` / `dotnet-trace` 找分配热点与泄漏根。
- 减少大对象分配、数组池化、流式读取、去掉不必要字符串拼接与 LINQ 中间集合。
- 评估 Server GC / Workstation GC、并发 GC、AOT 体积与启动内存。
- 给大库、十万行网格、长会话定基线阈值，PR 超阈值报警。
