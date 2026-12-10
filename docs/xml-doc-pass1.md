# XML 注释收口第一批（DataSurf.Core）

## 1. 结论

本批只补 `src/DataSurf.Core` 一个工程的公共 API 中文 XML 注释，不改任何代码逻辑、方法签名与成员可见性。

- 基线：`origin/main`（`475fae0`），Debug 全量构建日志实测。
- 计数口径：以构建日志中的 CS1591 行数为准；同一成员在编译期与文档文件生成期各出现一次，日志行数为去重成员数的两倍，与 `docs/cs1591-plan.md`、`tools/scan-cs1591.ps1` 口径一致。
- 收口前：全量 **360** 条日志行（**180** 个去重成员），全部来自 `DataSurf.Core`，其它工程 **0**。
- 收口后：全量 **0** 条日志行（**0** 个成员）。
- 本批补注释成员：**180** 个，覆盖 38 个 Core 源文件。

## 2. 逐工程计数

| 工程 | 收口前（日志行 / 成员） | 收口后（日志行 / 成员） |
| --- | --- | --- |
| `DataSurf.Core` | 360 / 180 | 0 / 0 |
| `DataSurf.Abstractions` | 0 / 0 | 0 / 0 |
| 其余 src / Providers 工程 | 0 / 0 | 0 / 0 |
| **合计** | **360 / 180** | **0 / 0** |

## 3. 逐文件收口清单（成员数）

| 文件 | 成员数 |
| --- | --- |
| `src/DataSurf.Core/Audit/AuditStore.cs` | 6 |
| `src/DataSurf.Core/Catalog/DatabaseCatalog.cs` | 6 |
| `src/DataSurf.Core/Diagnostics/CrashReporter.cs` | 3 |
| `src/DataSurf.Core/Diagnostics/DiagnosticsPackage.cs` | 4 |
| `src/DataSurf.Core/Diagnostics/Log.cs` | 9 |
| `src/DataSurf.Core/Diagnostics/ServerMetrics.cs` | 11 |
| `src/DataSurf.Core/Diagnostics/SessionQueries.cs` | 5 |
| `src/DataSurf.Core/Diagram/ErLayout.cs` | 8 |
| `src/DataSurf.Core/Editing/DeletePlanner.cs` | 2 |
| `src/DataSurf.Core/Editing/InsertPlanner.cs` | 2 |
| `src/DataSurf.Core/Editing/UpdatePlanner.cs` | 1 |
| `src/DataSurf.Core/Editing/ValueCoercion.cs` | 1 |
| `src/DataSurf.Core/ExecutionPipeline.cs` | 7 |
| `src/DataSurf.Core/Export/ExcelResultWriter.cs` | 1 |
| `src/DataSurf.Core/Export/ResultWriter.cs` | 3 |
| `src/DataSurf.Core/History/EditorHistoryStore.cs` | 4 |
| `src/DataSurf.Core/History/FileHistoryStore.cs` | 5 |
| `src/DataSurf.Core/History/LineDiff.cs` | 5 |
| `src/DataSurf.Core/History/QueryHistoryBrowser.cs` | 5 |
| `src/DataSurf.Core/History/QueryHistoryStore.cs` | 11 |
| `src/DataSurf.Core/Results/QueryPaging.cs` | 1 |
| `src/DataSurf.Core/Results/ResultSetDiff.cs` | 11 |
| `src/DataSurf.Core/Results/TextDifference.cs` | 1 |
| `src/DataSurf.Core/Safety/SqlRisk.cs` | 4 |
| `src/DataSurf.Core/SchemaSnapshot.cs` | 11 |
| `src/DataSurf.Core/Schema/Ddl/AlterationService.cs` | 4 |
| `src/DataSurf.Core/Schema/Ddl/InsertTemplateGenerator.cs` | 2 |
| `src/DataSurf.Core/Schema/Ddl/TableDdlGenerator.cs` | 2 |
| `src/DataSurf.Core/Schema/Dependency/ReferencingRows.cs` | 2 |
| `src/DataSurf.Core/Schema/Diff/SchemaCompare.cs` | 13 |
| `src/DataSurf.Core/Schema/Diff/SchemaDiff.cs` | 1 |
| `src/DataSurf.Core/Schema/Usage/SchemaUsage.cs` | 2 |
| `src/DataSurf.Core/SessionHost.cs` | 4 |
| `src/DataSurf.Core/Settings/PolicySettings.cs` | 3 |
| `src/DataSurf.Core/Settings/UiSettings.cs` | 6 |
| `src/DataSurf.Core/SqlFormatter.cs` | 1 |
| `src/DataSurf.Core/Sql/CopyAsSql.cs` | 6 |
| `src/DataSurf.Core/Sql/GridQueryBuilder.cs` | 7 |

## 4. 语义难点与处理口径

注释只依据实现与调用点推断真实用途，不复述成员名，也不写“获取值 / 设置值”这类空话。几类需要结合实现才能写准的成员：

- **审计两阶段留痕**：`AuditStore.Begin` 先落 pending 记录，`Complete` 用执行结果收口；写不进审计就阻断本次写操作。注释区分了待收口记录、最终状态与备注回退口径。
- **只读预检与风险分级**：`SqlRisk.Classify` 只判定确定能判的危险语句；判不准的写法不在这里拦截。`QueryPaging` 只接受单条 SELECT（含 WITH），多条语句、写操作、DDL、锁定子句等一律拒绝并给可读原因。
- **方言差异**：`SqlDialect`、标识符引用、布尔与二进制字面量、类型转换后缀按 PG / SQLite / MySQL / SQL Server 分别说明；注释写清各方言取值与不补显式转换的口径。
- **历史与快照淘汰口径**：编辑器历史、文件历史、查询历史各自的条数上限、大文件档位、保留期限与脏数据跳过策略，注释按实现写明触发条件。
- **结果集与结构比较**：`ResultSetDiff` 区分按主键匹配与全列签名匹配；`SchemaCompare` 只生成从左侧补到右侧的脚本，不生成删除语句。注释把匹配策略与只读边界写进 summary。
- **诊断与指标**：指标、会话、锁查询按方言返回不支持原因而非 0 值；崩溃转储只写类型、消息与栈，不带语句原文。

## 5. 建议降可见性清单

本批**未改动任何成员可见性**。逐条核对后，没有发现必须在本批降级的误暴露成员。

边界观察项（留待后续 triage，本批不在代码里改）：

- `CopyAsSql.QualifiedInternal`：名称带 Internal，但被 `DataSurf.Desktop` 的网格加列对话框与 CSV 导入器两处复用，当前保留 public；后续若这两处改为走公共限定名包装，再评估是否收回内部。

## 6. 后续批次计划

1. Core 工程注释缺口已清零；门禁动作（不在本批执行）：在 `DataSurf.Core.csproj` 移除对 CS1591 的 `WarningsNotAsErrors` 降级，改为 `<WarningsAsErrors>CS1591</WarningsAsErrors>` 编译阻断，并把 `tools/scan-cs1591.ps1` 的 Core 基线下调到 0。
2. 后续批次复测其它工程（Providers、Editor、Grid、Workspace、Desktop 等）的 CS1591 实测条数；本批构建日志中这些工程为 0，若后续新代码引入缺口，再按同一口径逐工程收口。
3. 新增公开类型、公开成员、枚举成员继续按 `docs/comment-conventions.md` §2 与 §5 补注释；枚举成员逐项补，不在类型注释里合并带过。

## 7. 自检结果

- Release 全量构建：0 错误。
- `dotnet test`（Release）：0 失败；通过 1402，已跳过 0。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 改动范围：仅 `src/DataSurf.Core` 的 XML 注释与本文件、`docs/DOC-INDEX.md` 台账行；未改 `src/DataSurf.Desktop`、`tests/`、`Settings/Pages/*`、`ConnectDialog.TestHooks.cs`。
