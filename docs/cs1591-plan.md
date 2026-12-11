# CS1591 分期收口计划

CS1591 指公开可见类型或成员缺少 XML 文档注释。本计划把存量缺口按工程分批补齐，每批收口后把该工程的 CS1591 从警告降级改为编译阻断，并设计数闸门防止缺口回升。注释口径以 `docs/comment-conventions.md` §2 为准：`<summary>` 写用途与约束，不复述成员名。

## 1. 基线实测

基线基于 `origin/main`（`c13baee`）Debug Rebuild 构建日志实测，2026-12-07。

- 计数口径：以构建日志中的 CS1591 行数为准。同一成员在编译期与文档文件生成期各出现一次，日志行数为去重成员数的两倍；本计划与 CI 一律按行数统计。
- 全量 **760** 条：`DataSurf.Abstractions` **110** 条，`DataSurf.Core` **650** 条，其它工程 **0** 条。
- 最新 main（含上游 #86、#88 顺手补的 2 条 Core 注释）复测：Core **648** 条，全量 **648** 条。第 2、3 期分组条数按 c13baee 基线列出，当期以构建日志实测为准。
- 第 2 期上半轮收口后复测（2026-12-07，Debug Rebuild 日志行口径）：Core **498** 条，全量 **498** 条。
- 除 `src/DataSurf.Core/Localization/Generated/I18nResources.g.cs` 等生成文件外，缺口集中在下表 Top 10（并列第 11 一并列出）。

| # | 文件 | 工程 | CS1591 行数 |
| --- | --- | --- | --- |
| 1 | `src/DataSurf.Core/Import/DataImporter.cs` | Core | 56 |
| 2 | `src/DataSurf.Core/Tunneling/TunneledSession.cs` | Core | 44 |
| 3 | `src/DataSurf.Abstractions/SqlDialect.cs` | Abstractions | 44 |
| 4 | `src/DataSurf.Core/Values/ValueRules.cs` | Core | 28 |
| 5 | `src/DataSurf.Core/Config/ConfigPackage.cs` | Core | 28 |
| 6 | `src/DataSurf.Abstractions/ProviderDescriptor.cs` | Abstractions | 28 |
| 7 | `src/DataSurf.Core/Schema/Diff/SchemaCompare.cs` | Core | 26 |
| 8 | `src/DataSurf.Core/Results/ResultSetDiff.cs` | Core | 22 |
| 9 | `src/DataSurf.Core/SchemaSnapshot.cs` | Core | 22 |
| 10 | `src/DataSurf.Core/Diagnostics/ServerMetrics.cs` | Core | 22 |
| 11 | `src/DataSurf.Core/History/QueryHistoryStore.cs` | Core | 22 |

## 2. 分期表

Core 的 650 条按目录分两批收口；Abstractions 为第 1 期。每期只动本批文件，不顺手改其它工程。

| 期次 | 范围 | 基线条数 | 目标 | 收口后门禁动作 | 状态 |
| --- | --- | --- | --- | --- | --- |
| 第 1 期 | `DataSurf.Abstractions` 全部 12 个文件 | 110 | 0 | csproj 移除 CS1591 降级，`<WarningsAsErrors>CS1591</WarningsAsErrors>` 阻断 | 已收口（2026-12-07） |
| 第 2 期 | Core 连接 / 通道 / 导入 / 取值 / 配置 / 动作目录 | 290 | 本批文件清零，Core 剩余约 360 | 本批文件计数为 0 后，更新扫描器基线；暂不转工程级阻断 | 部分收口（2026-12-07）：导入 / 取值 / 配置 / 动作四目录清零，本轮 -150 行；连接 / 通道目录顺延第 3 期 |
| 第 3 期 | Core 其余目录、连接 / 通道目录与根文件 | 498 | Core 清零 | Core csproj 同 Abstractions 改为 CS1591 阻断，扫描器基线 Core=0 | 未开始 |

### 2.1 本轮实测收口（第 2 期上半轮，150 行）

Debug Rebuild 日志行口径，2026-12-07 实测；下列文件本轮收口后计数为 0。

| 目录 | 文件（条数） | 小计 |
| --- | --- | --- |
| `Import/` | `DataImporter` 56 | 56 |
| `Values/` | `ValueRules` 28、`ValueSampler` 10 | 38 |
| `Config/` | `ConfigPackage` 28 | 28 |
| `Actions/` | `CustomActionStore` 14、`NamedQueryStore` 12、`ParameterEditModel` 2 | 28 |

`Connections/`（70）与 `Tunneling/`（68）本轮未收口，并入第 3 期基线。

### 2.2 第 2 期历史基线分组（c13baee 口径，290 条）

| 目录 | 文件（条数） | 小计 |
| --- | --- | --- |
| `Connections/` | `ModelGroupStore` 16、`CustomDriverStore` 16、`LinkedMappingStore` 14、`ConnectionStore` 14、`DemoDatabaseDefinition` 6、`SecretBox` 4 | 70 |
| `Tunneling/` | `TunneledSession` 44、`KnownHosts` 12、`ProxyTunnel` 6、`SshTunnel` 4、`TunnelTarget` 2、`ILocalForward` 2 | 70 |
| `Import/` | `DataImporter` 56 | 56 |
| `Values/` | `ValueRules` 28、`ValueSampler` 10 | 38 |
| `Config/` | `ConfigPackage` 28 | 28 |
| `Actions/` | `CustomActionStore` 14、`NamedQueryStore` 12、`ParameterEditModel` 2 | 28 |

### 2.3 第 3 期文件分组（基线 498 条）

| 目录 / 位置 | 文件（条数） | 小计 |
| --- | --- | --- |
| `Diagnostics/` | `ServerMetrics` 22、`Log` 18、`SessionQueries` 10、`DiagnosticsPackage` 8、`CrashReporter` 6 | 64 |
| `History/` | `QueryHistoryStore` 22、`LineDiff` 10、`QueryHistoryBrowser` 10、`FileHistoryStore` 10、`EditorHistoryStore` 8 | 60 |
| `Schema/` | `SchemaCompare` 26、`AlterationService` 8、`ReferencingRows` 4、`InsertTemplateGenerator` 4、`TableDdlGenerator` 4、`SchemaUsage` 4、`SchemaDiff` 2 | 52 |
| `Results/` | `ResultSetDiff` 22、`QueryPaging` 2、`TextDifference` 2 | 26 |
| `Sql/` | `GridQueryBuilder` 14、`CopyAsSql` 12 | 26 |
| `Settings/` | `UiSettings` 12、`PolicySettings` 6 | 18 |
| `Diagram/` | `ErLayout` 16 | 16 |
| `Audit/` | `AuditStore` 12 | 12 |
| `Catalog/` | `DatabaseCatalog` 12 | 12 |
| `Editing/` | `DeletePlanner` 4、`InsertPlanner` 4、`UpdatePlanner` 2、`ValueCoercion` 2 | 12 |
| `Export/` | `ResultWriter` 6、`ExcelResultWriter` 2 | 8 |
| `Safety/` | `SqlRisk` 8 | 8 |
| Core 根目录 | `SchemaSnapshot` 22、`ExecutionPipeline` 14、`SessionHost` 8、`SqlFormatter` 2 | 46 |

## 3. 每期验收

每期合并前在仓库根目录执行：

```powershell
dotnet build DataSurf.slnx -c Debug --nologo -v q -m:1 -nodeReuse:false > build.log
pwsh tools/scan-cs1591.ps1 -BuildLog build.log
```

判定标准：

1. 构建 **0 错误**；本期目标工程的 CS1591 计数为 **0**。
2. 扫描器无违规工程：任一工程计数不得超过扫描器内登记的基线。
3. 全量 CS1591 总行数降到当期预期档：第 1 期后 760 → 约 650（最新 main 实测 648）；第 2 期上半轮后实测 498；第 3 期后 0。
4. `dotnet test` 全绿，通过数不低于当期基线（最新 main 实测 874 通过、0 失败，门禁下限 859）。

## 4. 防回退手段

### 4.1 已收口工程：编译阻断

工程计数清零后，在该工程 csproj 中移除对 CS1591 的 `WarningsNotAsErrors` 降级，显式声明：

```xml
<WarningsAsErrors>CS1591</WarningsAsErrors>
```

全局 `TreatWarningsAsErrors=true` 已开启；CS1591 不再被降级后，新增缺注释的公开成员直接编译失败。Abstractions 已按此收口。

### 4.2 未收口工程：计数闸门

`tools/scan-cs1591.ps1` 按工程统计 CS1591 行数并对照基线，任一工程回升即退出码 1。基线随每期收口下调：

- 当前基线：`DataSurf.Abstractions=0`，`DataSurf.Core=498`（第 2 期上半轮后实测）。
- 第 3 期收口后：Core=0。

CI 接入位置：`.github/workflows/aot-gate.yml` 的 `quality-gate-nonblocking`（注释/规模扫描（非阻断））作业。该作业单独步骤构建 Debug 解决方案后跑 `pwsh tools/scan-cs1591.ps1 -BuildLog cs1591-build.log -Json`，扫描失败只出 warning 注解，不打断 CI；Core 清零后，计数闸门随 `build-and-test` 一起阻断合并。

### 4.3 新代码规则

- 新增公开类型、公开成员、枚举成员必须带 `<summary>`；枚举成员逐项补，不在类型注释里合并带过。
- `<summary>` 只写用途、约束与来源，不复述成员名，不写变更史；文风按 `docs/comment-conventions.md` §5。
- 评审清单加一条：本 PR 不得提高目标工程的 CS1591 计数；缺口只允许下降。

## 5. 排除项

以下生成产物不补注释，也不计入收口数量：

- `bin/`、`obj/` 目录下的编译器生成文件；
- `*.g.cs` 等模板生成文件，含 `src/DataSurf.Core/Localization/Generated/I18nResources.g.cs`；
- 源码生成器输出的程序集属性与全局 using 文件。

补注释只改手写源码，不改成员名、不改可读性语义。

## 6. 进度登记

| 期次 | 完成日期 | 收口结果 | 门禁状态 |
| --- | --- | --- | --- |
| 第 1 期 Abstractions | 2026-12-07 | 110 → 0 | 已转 CS1591 编译阻断 |
| 第 2 期 Core 导入 / 取值 / 配置 / 动作（上半轮） | 2026-12-07 | 648 → 498，本轮 -150；四目录清零，连接 / 通道顺延第 3 期 | 扫描器基线卡 498；CS1591 扫描进非阻断 job 出报告 |
| 第 3 期 Core 连接 / 通道、其余目录与根文件 | — | 未开始 | 扫描器基线卡 498，收口后 Core=0 |
