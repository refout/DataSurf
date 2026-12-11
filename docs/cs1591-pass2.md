# CS1591 收口第二批（Sql.Structure / Providers.Sql.Common）

## 1. 结论

本批补 `src/DataSurf.Sql.Structure` 与 `src/Providers/DataSurf.Providers.Sql.Common` 两个工程的公共 API 中文 XML 注释，并把这两个工程升级为 CS1591 编译阻断。不改代码逻辑、方法签名与成员可见性。

- 基线：`origin/main`（`9ea7858`，#248 backlog 对账合入后）。
- 计数口径：以构建日志中的 CS1591 行数为准；同一成员在编译期与文档文件生成期各出现一次，日志行数为去重成员数的两倍，与 `docs/cs1591-plan.md`、`docs/cs1591-gate.md`、`tools/scan-cs1591.ps1` 口径一致。
- 收口前（#250 探测实测）：`DataSurf.Sql.Structure` **80** 行 / **40** 成员，`DataSurf.Providers.Sql.Common` **64** 行 / **32** 成员。
- 收口后：两个工程单独构建均 **0** 警告、**0** 错误，CS1591 计数 **0**。
- 本批补注释成员：**72** 个（Structure 40、Common 32）。

## 2. 逐工程计数

| 工程 | 收口前（日志行 / 成员） | 收口后（日志行 / 成员） |
| --- | --- | --- |
| `DataSurf.Sql.Structure` | 80 / 40 | 0 / 0 |
| `DataSurf.Providers.Sql.Common` | 64 / 32 | 0 / 0 |
| 其余 src / Providers 工程 | 见 `docs/cs1591-gate.md` 待补齐表 | 本批未改动 |

## 3. 逐文件收口清单（成员数）

### `src/DataSurf.Sql.Structure`

| 文件 | 成员数 |
| --- | --- |
| `Spelling.cs` | 2 |
| `SqlBrackets.cs` | 1 |
| `SqlDiagnostics.cs` | 3 |
| `SqlLexer.cs` | 9 |
| `SqlOutline.cs` | 1 |
| `SqlPairMatcher.cs` | 6 |
| `SqlParameters.cs` | 8 |
| `SqlScope.cs` | 7 |
| `StatementSplitter.cs` | 1 |
| `TextRange.cs` | 2 |

### `src/Providers/DataSurf.Providers.Sql.Common`

| 文件 | 成员数 |
| --- | --- |
| `RelationalProviderFactory.cs` | 5 |
| `RelationalSession.cs` | 27 |

## 4. 注释口径与语义处理

注释只依据实现与调用点推断真实用途，不复述成员名，不写“获取值 / 设置值”这类空话；有参数补 `<param>`，有返回值补 `<returns>`，枚举成员逐项补 `<summary>`。

- **词法与结构识别**：`SqlLexer` 只记位置、文本回原文取；`SqlBrackets`、`SqlPairMatcher` 配对时先剥掉字符串、注释、引号标识符内的符号；`StatementSplitter` 跳过引号、美元引用与注释内的分号，并把独占一行的 `GO` 视为批次分隔。注释把这些边界条件写进 summary。
- **诊断与作用域**：`SqlDiagnostics.Run` 只报能确定的问题，拿不准不报；`SqlScope.Analyze` 区分表引用、别名、CTE 名字与派生表，派生表场景下列名不做可靠判定。
- **关系型会话骨架**：`RelationalSession` 的执行、元数据加载、探活、事务与关闭流程由公共骨架统一实现，各方言子类只提供连接、四段元数据查询与异常翻译。接口实现成员用 `<inheritdoc />` 继承 `IDbSession` / `IProviderFactory` 的既有文档；受保护抽象成员补中文摘要。
- **异常翻译**：`Translate` 由方言子类实现；`TranslateBySqlState` 按 SQLSTATE 归类认证、权限、语法、约束、取消等类型，注释写明归类口径。

## 5. 建议降可见性清单

本批**未改动任何成员可见性**。逐条核对后，没有发现必须在本批降级的误暴露成员。

- `RelationalSession.Connection`、`PingSql` 与各 `Load*Async` 均为 `protected`，只供方言子类使用，不构成对外公共面，保留现状。
- 其余公开成员均有真实对外用途，无需收回内部。

## 6. 反向验证记录

正向之外，分别在两个工程各做一次反向验证，证明门禁真的会阻断缺注释代码：

1. **Sql.Structure**：在 `Spelling.cs` 临时新增无注释的 `public static string TempUndocumentedProbe()`；单独构建该工程，编译失败，日志报
   `error CS1591: 缺少对公共可见类型或成员“Spelling.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除临时成员后复建：0 警告、0 错误。
2. **Providers.Sql.Common**：在 `RelationalProviderFactory.cs` 临时新增无注释的 `public string TempUndocumentedProbe()`；单独构建该工程，编译失败，日志报
   `error CS1591: 缺少对公共可见类型或成员“RelationalProviderFactory.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除临时成员后复建：0 警告、0 错误。

结论：这两个工程上，新增缺注释的公共成员会直接编译失败，门禁生效。

## 7. 门禁配置

两个工程 csproj 均按 Abstractions 既有模板加固，叠加在全局 `TreatWarningsAsErrors=true` 之上，不改动 `Directory.Build.props` 既有值：

```xml
<GenerateDocumentationFile>true</GenerateDocumentationFile>
<WarningsAsErrors>CS1591</WarningsAsErrors>
```

工程内不再保留 CS1591 的 `WarningsNotAsErrors` 降级项。

## 8. 剩余待补工程

下列工程仍有缺注释缺口，本批未加固；补完注释、单独构建复测 CS1591 为 0 后，再按 §7 同一模板加固。计数沿用 `docs/cs1591-gate.md` #250 探测口径，当期以构建日志实测为准。

| 工程 | CS1591 日志行 | 约去重成员数 |
| --- | --- | --- |
| `DataSurf.Workspace` | 66 | 33 |
| `DataSurf.Agent` | 52 | 26 |
| `DataSurf.Desktop` | 44 | 22 |
| `DataSurf.Editor` | 40 | 20 |
| `DataSurf.Providers.MySql` | 30 | 15 |
| `DataSurf.Providers.SqlServer` | 30 | 15 |
| `DataSurf.Providers.Postgres` | 14 | 7 |
| `DataSurf.Grid` | 12 | 6 |
| `DataSurf.Providers.Sqlite` | 10 | 5 |
| `DataSurf.Providers.Redis` | 6 | 3 |

## 9. 自检结果

- Release 全量构建：0 错误。
- `dotnet test`（Release）：0 失败；通过 1402，已跳过 0。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 改动范围：仅上述两个工程的 XML 注释、两个 csproj 与 `docs/`；未改 `src/DataSurf.Desktop`、`tests/`、`Settings/Pages/*`、`ConnectDialog.TestHooks.cs`。
