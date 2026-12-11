# CS1591 收口第三批（Workspace / Agent）

## 1. 结论

本批补 `src/DataSurf.Workspace` 与 `src/DataSurf.Agent` 两个工程的公共 API 中文 XML 注释，并把这两个工程升级为 CS1591 编译阻断。不改代码逻辑、方法签名与成员可见性。

- 基线：`origin/main`（`a84c296`，#250 Core 门禁合入后）。
- 计数口径：以构建日志中的 CS1591 行数为准；同一成员在编译期与文档文件生成期各出现一次，日志行数为去重成员数的两倍，与 `docs/cs1591-plan.md`、`docs/cs1591-gate.md`、`tools/scan-cs1591.ps1` 口径一致。
- 收口前（#250 探测实测）：`DataSurf.Workspace` **66** 行 / **33** 成员，`DataSurf.Agent` **52** 行 / **26** 成员。
- 收口后：两个工程单独构建均 **0** 警告、**0** 错误，CS1591 计数 **0**。
- 本批补注释成员：**59** 个（Workspace 33、Agent 26）。

## 2. 逐工程计数

| 工程 | 收口前（日志行 / 成员） | 收口后（日志行 / 成员） |
| --- | --- | --- |
| `DataSurf.Workspace` | 66 / 33 | 0 / 0 |
| `DataSurf.Agent` | 52 / 26 | 0 / 0 |
| 其余工程 | 见 `docs/cs1591-gate.md` 待补齐表 | 本批未改动 |

## 3. 逐文件收口清单（成员数）

### `src/DataSurf.Workspace`

| 文件 | 成员数 |
| --- | --- |
| `ApprovalChannel.cs` | 10 |
| `IntentChannel.cs` | 9 |
| `Workspace.cs` | 14 |

### `src/DataSurf.Agent`

| 文件 | 成员数 |
| --- | --- |
| `CliRunner.cs` | 1 |
| `McpEntry.cs` | 1 |
| `McpTools.cs` | 18 |
| `SessionBroker.cs` | 6 |

## 4. 注释口径与语义处理

注释只依据实现与调用点推断真实用途，不复述成员名，不写“获取值 / 设置值”这类空话；有参数补 `<param>`，有返回值补 `<returns>`，枚举成员逐项补 `<summary>`。

- **审批通道**：写操作先经 `ApprovalChannel` 由界面人工批准；桌面端没运行、超时、用户拒绝，统一按拒绝处理。`ApprovalDecision` 的两个静态工厂、管道名、默认超时、序列化与解析方法，以及桌面端 `Server` 的构造、启动、释放，均按其职责补注释。
- **意图通道**：`IntentKinds` 三种形态（draft / focus / tip）、管道名、文本解析与 `Server` 生命周期补齐；`TryParse` 的 out 参数与失败原因单独说明。
- **工作区模型与上下文**：`DocumentModel` 的版本号随文本写入递增，用于让跟随文本的缓存与诊断失效；`IntentBus` 发布事件；`WorkspaceContext` 保存当前连接、provider、容器与连接配置。
- **CLI 与 MCP 入口**：`CliRunner.RunAsync` 解析参数并执行子命令；`McpEntry.RunAsync` 以 stdio 启动 MCP 服务。`CliRunner.cs` 已达单文件行数守卫上限，注释压为单行摘要。
- **MCP 工具**：`McpTools` 的 18 个工具方法保留既有 `[Description]` 作为对智能体的契约，另补 XML `<summary>` 与 `<param>`；返回值一律是 JSON 文本。`SessionBroker` 是 MCP 侧会话登记簿，负责打开、按名取、关闭与释放会话。
- **异常与超时**：命令与工具的超时、只读、写操作批准等约束在 summary 中说明；不改变既有行为。

## 5. 建议降可见性清单

本批**未改动任何成员可见性**。逐条核对后，没有发现必须在本批降级的误暴露成员。

- `SessionBroker`、`McpTools`、`CliRunner` 中供框架反射或内部互调的成员，对外契约已由注释与 MCP 描述界定，保留现状。

## 6. 反向验证记录

正向之外，分别在两个工程各做一次反向验证，证明门禁真的会阻断缺注释代码：

1. **Workspace**：在 `ApprovalChannel.cs` 临时新增无注释的 `public static string TempUndocumentedProbe()`；单独构建该工程，编译失败，日志报
   `error CS1591: 缺少对公共可见类型或成员“ApprovalChannel.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除临时成员后复建：0 警告、0 错误。
2. **Agent**：在 `McpEntry.cs` 临时新增无注释的 `public static string TempUndocumentedProbe()`；单独构建该工程，编译失败，日志报
   `error CS1591: 缺少对公共可见类型或成员“McpEntry.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除临时成员后复建：0 警告、0 错误。

结论：这两个工程上，新增缺注释的公共成员会直接编译失败，门禁生效。

## 7. 门禁配置

两个工程 csproj 均按 Abstractions 既有模板加固，叠加在全局 `TreatWarningsAsErrors=true` 之上，不改动 `Directory.Build.props` 既有值：

```xml
<GenerateDocumentationFile>true</GenerateDocumentationFile>
<WarningsAsErrors>CS1591</WarningsAsErrors>
```

工程内不再保留 CS1591 的 `WarningsNotAsErrors` 降级项。

## 8. 剩余待补工程

本批收口 Workspace、Agent。下列工程仍有缺口（计数沿用 `docs/cs1591-gate.md` 探测口径，当期以构建日志实测为准）：

| 工程 | CS1591 日志行 | 约去重成员数 |
| --- | --- | --- |
| `DataSurf.Sql.Structure` | 80 | 40 |
| `DataSurf.Providers.Sql.Common` | 64 | 32 |
| `DataSurf.Desktop` | 44 | 22 |
| `DataSurf.Editor` | 40 | 20 |
| `DataSurf.Providers.MySql` | 30 | 15 |
| `DataSurf.Providers.SqlServer` | 30 | 15 |
| `DataSurf.Providers.Postgres` | 14 | 7 |
| `DataSurf.Grid` | 12 | 6 |
| `DataSurf.Providers.Sqlite` | 10 | 5 |
| `DataSurf.Providers.Redis` | 6 | 3 |

> 说明：`DataSurf.Sql.Structure`、`DataSurf.Providers.Sql.Common` 的收口在并行批次完成；与其合入后，本台账剩余待补合计为 186 行 / 约 93 成员。

## 9. 自检结果

- Release 全量构建：0 错误。
- `dotnet test`（Release）：0 失败；通过 1402，已跳过 0。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 改动范围：仅上述两个工程的 XML 注释、两个 csproj 与 `docs/`；未改 Desktop、Editor、Providers、tests、`Settings/Pages/*`、`ConnectDialog.TestHooks.cs`。
