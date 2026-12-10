# CS1591 门禁收口

## 1. 结论

把 CS1591（公共可见类型或成员缺 XML 注释）从告警升级为编译阻断。本批只给缺口已清零、实测不会引入新失败的工程加固；仍有缺口的工程留在待补齐清单，不在本批硬加门禁导致 CI 红。

- 已加固：`src/DataSurf.Abstractions`、`src/DataSurf.Core`、`src/DataSurf.Editor`、`src/DataSurf.Grid`。
- 未加固：下列仍有缺注释缺口的工程，等补完注释后再按同一模板加固。

## 2. 门禁配置口径

`Directory.Build.props` 全局设了 `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`，但 CS1591 只有在工程开启 `<GenerateDocumentationFile>true</GenerateDocumentationFile>` 时才会产生；Core 此前用 `<WarningsNotAsErrors>CS1591</WarningsNotAsErrors>` 把它降级为告警。

加固一个工程需要在其 csproj 里同时具备：

```xml
<GenerateDocumentationFile>true</GenerateDocumentationFile>
<WarningsAsErrors>CS1591</WarningsAsErrors>
```

- `GenerateDocumentationFile`：让编译器对缺注释的公共 API 报 CS1591。
- `WarningsAsErrors>CS1591`：把 CS1591 明确纳入错误集合；叠加在全局 `TreatWarningsAsErrors` 之上，不改动 `Directory.Build.props` 的既有值。
- 不再保留 `WarningsNotAsErrors` 里的 CS1591 降级项。

Abstractions 是既有模板；Core 本批按同一写法对齐。

## 3. 本批改动

| 工程 | 改动 |
| --- | --- |
| `DataSurf.Core` | 移除 CS1591 的 `WarningsNotAsErrors` 降级，新增 `<WarningsAsErrors>CS1591</WarningsAsErrors>`；doc 生成保持开启 |
| `DataSurf.Editor` | 补齐 20 个公共成员中文 XML 注释；新增 `<GenerateDocumentationFile>true</GenerateDocumentationFile>` 与 `<WarningsAsErrors>CS1591</WarningsAsErrors>`（见 `docs/cs1591-pass4.md`） |
| `DataSurf.Grid` | 补齐 6 个公共成员中文 XML 注释；新增 `<GenerateDocumentationFile>true</GenerateDocumentationFile>` 与 `<WarningsAsErrors>CS1591</WarningsAsErrors>`（见 `docs/cs1591-pass4.md`） |

未改动：`.editorconfig`、`Directory.Build.props` 既有值、任何源码逻辑、签名与可见性。

## 4. 各工程缺口探测记录

探测方法：在候选工程临时开启 doc 生成与 CS1591 阻断后构建，按日志统计 CS1591 行数；同一成员在编译期与文档文件生成期各出现一行，日志行数约为成员数两倍。探测后未达标的配置已全部回退，未进入提交。

### 已加固

| 工程 | 探测结果 |
| --- | --- |
| `DataSurf.Abstractions` | 0（此前已加固） |
| `DataSurf.Core` | 0，加固后 Core 单独构建 0 告警 0 错误 |
| `DataSurf.Editor` | 收口前 40 行 / 20 成员；收口后 0，单独构建 0 告警 0 错误 |
| `DataSurf.Grid` | 收口前 12 行 / 6 成员；收口后 0，单独构建 0 告警 0 错误 |

### 待补齐后再加门禁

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
| **本分支待补合计** | **396** | **198** |

> 上表含并行批次收口中的 Sql.Structure、Sql.Common、Workspace、Agent；与其合入后，剩余待补为 Desktop、MySql、SqlServer、Postgres、Sqlite、Redis 共 134 行 / 67 成员。

> 说明：全量构建在前置工程报错时会跳过下游工程，部分工程的缺口是单独构建该工程复测得到；上表行数为本地实测口径，后续补齐时以当次构建日志为准。
>
> `DataSurf`（可执行主程序）与 `DataSurf.Desktop.SelfChecks`（自检脚手架）本批未纳入门禁评估。

## 5. 反向验证记录

正向之外，必须证明门禁真的会阻断缺注释代码：

1. 在 Core 临时新增 `ReverseProbe.cs`：一个 `public static class` 与一个无注释的 `public static int MissingCommentMember()`。
2. 构建 Core：编译失败，日志报
   - `error CS1591: 缺少对公共可见类型或成员“ReverseProbe”的 XML 注释`
   - `error CS1591: 缺少对公共可见类型或成员“ReverseProbe.MissingCommentMember()”的 XML 注释`
3. 删除该临时文件，重新构建 Core：CS1591 0 条、错误 0 条。

结论：缺注释的新增公共 API 在 Core 上会直接编译失败，门禁生效。

4. **Editor**：在 `EditorState.cs` 临时新增无注释的 `public static string TempUndocumentedProbe()`；单独构建报 `error CS1591: 缺少对公共可见类型或成员“EditorState.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除后复建 0 告警 0 错误。
5. **Grid**：在 `GridViewport.cs` 临时新增无注释的 `public static string TempUndocumentedProbe()`；单独构建报 `error CS1591: 缺少对公共可见类型或成员“GridViewport.TempUndocumentedProbe()”的 XML 注释`，退出码 1。删除后复建 0 告警 0 错误。

## 6. 后续补齐计划

1. 按上表逐工程补中文 XML 注释（口径见 `docs/comment-conventions.md` §2、§5）；补完后单独构建复测 CS1591 为 0。
2. 达标工程再按 §2 的两行配置加固门禁；优先顺序建议：Sql.Structure、Sql.Common、Workspace、Agent、Desktop，最后各 Providers。
3. 全部工程加固后，再评估是否在 `Directory.Build.props` 统一开启 doc 生成与 CS1591 阻断；本批不动全局 props。

## 7. 自检结果

- Release 全量构建：0 错误。
- `dotnet test`：0 失败（1402 通过）。
- `dotnet format --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。

> 本批（Editor / Grid，见 `docs/cs1591-pass4.md`）复核结果同上：Release 构建 0 错误、测试 0 失败、格式与编码守卫退出 0。
