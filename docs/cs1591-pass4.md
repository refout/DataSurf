# CS1591 收口第四批（Editor / Grid）

## 1. 结论

本批补 `src/DataSurf.Editor` 与 `src/DataSurf.Grid` 两个工程的公共 API 中文 XML 注释，并把这两个工程升级为 CS1591 编译阻断。不改代码逻辑、方法签名与成员可见性。

- 基线：`origin/main`（`41191b4`，#251 P1-2 复核合入后）。
- 计数口径：以构建日志中的 CS1591 行数为准；同一成员在编译期与文档文件生成期各出现一次，日志行数为去重成员数的两倍，与 `docs/cs1591-plan.md`、`docs/cs1591-gate.md`、`tools/scan-cs1591.ps1` 口径一致。
- 收口前（#250 探测实测）：`DataSurf.Editor` **40** 行 / **20** 成员，`DataSurf.Grid` **12** 行 / **6** 成员。
- 收口后：两个工程单独构建均 **0** 警告、**0** 错误，CS1591 计数 **0**。
- 本批补注释成员：**26** 个（Editor 20、Grid 6）。

## 2. 逐工程计数

| 工程 | 收口前（日志行 / 成员） | 收口后（日志行 / 成员） |
| --- | --- | --- |
| `DataSurf.Editor` | 40 / 20 | 0 / 0 |
| `DataSurf.Grid` | 12 / 6 | 0 / 0 |
| 其余工程 | 见 `docs/cs1591-gate.md` 待补齐表 | 本批未改动 |

## 3. 逐文件收口清单（成员数）

### `src/DataSurf.Editor`

| 文件 | 成员数 |
| --- | --- |
| `EditorState.cs` | 6 |
| `SqlCompletionProvider.cs` | 2 |
| `SqlFunctionCatalog.cs` | 5 |
| `SqlFunctionCatalogMore.cs` | 1 |
| `SqlKeywordCatalog.cs` | 5 |
| `SqlSnippets.cs` | 1 |

### `src/DataSurf.Grid`

| 文件 | 成员数 |
| --- | --- |
| `GridViewport.cs` | 6 |

## 4. 注释口径与语义处理

注释只依据实现与调用点推断真实用途，不复述成员名，不写“获取值 / 设置值”这类空话；有参数补 `<param>`，有返回值补 `<returns>`，记录类型用 `<param>` 标注各字段。

- **补全状态与提供方**：`ICompletionProvider` 定义补全契约；`EditorState` 保存光标偏移、选中文本长度与版本号，文本变化时递增版本号。`SqlCompletionProvider` 构造接收元数据字典、方言标识、带类型列字典与连接状态；其 `GetAsync` 为接口实现，用 `<inheritdoc />` 继承接口文档。
- **目录与候选记录**：函数目录、第二批函数目录、关键字目录、模板目录各自暴露 `All` 只读清单；`SqlFunction`、`SqlKeyword` 记录标注名称与类别字段。
- **网格视口**：`GridColumn` 记录列名、类型名与建议宽度；`GridViewport.Compute` 按视口高度、行高与纵向偏移算首末可见行下标，纯算术、与控件无关。

## 5. 建议降可见性清单

本批**未改动任何成员可见性**。逐条核对后，没有发现必须在本批降级的误暴露成员。

## 6. 反向验证记录

正向之外，分别在两个工程各做一次反向验证，证明门禁真的会阻断缺注释代码：

1. **Editor**：在 `EditorState.cs` 临时新增无注释的 `public static string TempUndocumentedProbe()`；单独构建该工程，编译失败，日志报
   `error CS1591: 缺少对公共可见类型或成员“EditorState.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除临时成员后复建：0 警告、0 错误。
2. **Grid**：在 `GridViewport.cs` 临时新增无注释的 `public static string TempUndocumentedProbe()`；单独构建该工程，编译失败，日志报
   `error CS1591: 缺少对公共可见类型或成员“GridViewport.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除临时成员后复建：0 警告、0 错误。

结论：这两个工程上，新增缺注释的公共成员会直接编译失败，门禁生效。

## 7. 门禁配置

两个工程 csproj 均按 Abstractions 既有模板加固，叠加在全局 `TreatWarningsAsErrors=true` 之上，不改动 `Directory.Build.props` 既有值：

```xml
<GenerateDocumentationFile>true</GenerateDocumentationFile>
<WarningsAsErrors>CS1591</WarningsAsErrors>
```

工程内不再保留 CS1591 的 `WarningsNotAsErrors` 降级项。

## 8. 剩余待补工程

本批收口 Editor、Grid。下列工程仍有缺口（计数沿用 `docs/cs1591-gate.md` 探测口径，当期以构建日志实测为准）：

| 工程 | CS1591 日志行 | 约去重成员数 |
| --- | --- | --- |
| `DataSurf.Sql.Structure` | 80 | 40 |
| `DataSurf.Providers.Sql.Common` | 64 | 32 |
| `DataSurf.Workspace` | 66 | 33 |
| `DataSurf.Agent` | 52 | 26 |
| `DataSurf.Desktop` | 44 | 22 |
| `DataSurf.Providers.MySql` | 30 | 15 |
| `DataSurf.Providers.SqlServer` | 30 | 15 |
| `DataSurf.Providers.Postgres` | 14 | 7 |
| `DataSurf.Providers.Sqlite` | 10 | 5 |
| `DataSurf.Providers.Redis` | 6 | 3 |

> 说明：表中前四项由并行批次收口；与其合入后，本台账剩余待补为 Desktop、MySql、SqlServer、Postgres、Sqlite、Redis 共 6 个工程。

## 9. 自检结果

- Release 全量构建：0 错误。
- `dotnet test`（Release）：0 失败；通过 1402，已跳过 0。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 改动范围：仅上述两个工程的 XML 注释、两个 csproj 与 `docs/`；未改 Desktop、Workspace、Agent、Providers、tests、`Settings/Pages/*`、`ConnectDialog.TestHooks.cs`。
