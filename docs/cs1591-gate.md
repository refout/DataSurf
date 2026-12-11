# CS1591 门禁收口

## 1. 结论

CS1591（公共可见类型或成员缺 XML 注释）已从告警升级为编译阻断，按工程逐个加固。原则：只给缺口已清零、实测不会引入新失败的工程加固；仍有缺口的工程留在待补齐清单，不在缺口未清时硬加门禁导致 CI 红。

- 已加固（CS1591 编译阻断）：`DataSurf.Abstractions`（既有模板）、`DataSurf.Core`（#247 清缺口 + 门禁批）、`DataSurf.Sql.Structure`、`DataSurf.Providers.Sql.Common`（第二批收口）、`DataSurf.Workspace`、`DataSurf.Agent`（第三批收口）、`DataSurf.Editor`、`DataSurf.Grid`（第四批收口）、`DataSurf.Providers.Postgres`、`DataSurf.Providers.Sqlite`、`DataSurf.Providers.Redis`（第五批收口）、`DataSurf.Providers.MySql`、`DataSurf.Providers.SqlServer`（第五批补充收口：csproj 行尾归一化后加固，见 `docs/cs1591-csproj-eol.md`）、`DataSurf.Desktop`（第六批收口）。
- 内采工程注释主干缺口已清零；`DataSurf`（可执行主程序）与 `DataSurf.Desktop.SelfChecks`（自检脚手架）未纳入门禁评估。

## 2. 门禁配置口径

`Directory.Build.props` 全局设了 `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`，但 CS1591 只有在工程开启 `<GenerateDocumentationFile>true</GenerateDocumentationFile>` 时才会产生；早期 Core 用 `<WarningsNotAsErrors>CS1591</WarningsNotAsErrors>` 把它降级为告警。加固一个工程需要在其 csproj 里同时具备：

```xml
<GenerateDocumentationFile>true</GenerateDocumentationFile>
<WarningsAsErrors>CS1591</WarningsAsErrors>
```

- `GenerateDocumentationFile`：让编译器对缺注释的公共 API 报 CS1591。
- `WarningsAsErrors>CS1591`：把 CS1591 明确纳入错误集合；叠加在全局 `TreatWarningsAsErrors` 之上，不改动 `Directory.Build.props` 的既有值。
- 不再保留 `WarningsNotAsErrors` 里的 CS1591 降级项。

Abstractions 是既有模板；Core、Sql.Structure、Providers.Sql.Common、Workspace、Agent、Editor、Grid、Providers.Postgres、Providers.Sqlite、Providers.Redis、Providers.MySql、Providers.SqlServer、Desktop 均按同一写法对齐。

## 3. 已加固工程改动

| 工程 | 改动 | 批次 |
| --- | --- | --- |
| `DataSurf.Core` | 移除 CS1591 的 `WarningsNotAsErrors` 降级，新增 `<WarningsAsErrors>CS1591</WarningsAsErrors>`；doc 生成保持开启 | 门禁批 |
| `DataSurf.Sql.Structure` | 同模板加固（doc 生成开启 + CS1591 纳入错误集合） | 第二批收口 |
| `DataSurf.Providers.Sql.Common` | 同模板加固 | 第二批收口 |
| `DataSurf.Workspace` | 同模板加固 | 第三批收口 |
| `DataSurf.Agent` | 同模板加固 | 第三批收口 |
| `DataSurf.Editor` | 补齐 20 个公共成员中文 XML 注释；新增 doc 生成与 CS1591 纳入错误集合 | 第四批收口 |
| `DataSurf.Grid` | 补齐 6 个公共成员中文 XML 注释；新增 doc 生成与 CS1591 纳入错误集合 | 第四批收口 |
| `DataSurf.Providers.Postgres` | 补齐 7 个公共成员中文注释；doc 生成开启 + `<WarningsAsErrors>CS1591</WarningsAsErrors>` | 第五批收口 |
| `DataSurf.Providers.Sqlite` | 补齐 5 个公共成员中文注释；同模板加固 | 第五批收口 |
| `DataSurf.Providers.Redis` | 补齐 3 个公共成员中文注释；同模板加固 | 第五批收口 |
| `DataSurf.Providers.MySql` | csproj 行尾归一化（索引统一 LF、清掉一枚 CRCRLF 残缺行尾）后补 `GenerateDocumentationFile` + `<WarningsAsErrors>CS1591</WarningsAsErrors>`；源码注释第五批已补 | 第五批补充收口 |
| `DataSurf.Providers.SqlServer` | 同上 | 第五批补充收口 |
| `DataSurf.Desktop` | 补齐 11 个公共成员中文注释；另修 9 处 CS1574 与 2 处 CS1573；新增 doc 生成与 CS1591 纳入错误集合 | 第六批收口 |

未改动：`.editorconfig`、`Directory.Build.props` 既有值、任何源码逻辑、签名与可见性。

## 4. 各工程缺口探测记录

探测方法：在候选工程临时开启 doc 生成与 CS1591 阻断后构建，按日志统计 CS1591 行数；同一成员在编译期与文档文件生成期各出现一行，日志行数约为成员数两倍。探测后未达标的配置已全部回退，未进入提交。

### 已加固

| 工程 | 探测结果 |
| --- | --- |
| `DataSurf.Abstractions` | 0，已转 CS1591 编译阻断 |
| `DataSurf.Core` | 0，加固后 Core 单独构建 0 告警 0 错误 |
| `DataSurf.Sql.Structure` | 收口前 80 行 / 40 成员；补注释后单独构建 0 警告 0 错误，已加固 |
| `DataSurf.Providers.Sql.Common` | 收口前 64 行 / 32 成员；补注释后单独构建 0 警告 0 错误，已加固 |
| `DataSurf.Workspace` | 收口前 66 行 / 33 成员；补注释后单独构建 0 警告 0 错误，已加固 |
| `DataSurf.Agent` | 收口前 52 行 / 26 成员；补注释后单独构建 0 警告 0 错误，已加固 |
| `DataSurf.Editor` | 收口前 40 行 / 20 成员；收口后 0，单独构建 0 告警 0 错误 |
| `DataSurf.Grid` | 收口前 12 行 / 6 成员；收口后 0，单独构建 0 告警 0 错误 |
| `DataSurf.Providers.Postgres` | 收口前 14 行 / 7 成员；补注释后单独构建 0 警告 0 错误，已加固 |
| `DataSurf.Providers.Sqlite` | 收口前 10 行 / 5 成员；补注释后单独构建 0 警告 0 错误，已加固 |
| `DataSurf.Providers.Redis` | 收口前 6 行 / 3 成员；补注释后单独构建 0 警告 0 错误，已加固 |
| `DataSurf.Providers.MySql` | 收口前 30 行 / 15 成员；注释补完后 csproj 行尾归一化并加固，单独构建 0 警告 0 错误 |
| `DataSurf.Providers.SqlServer` | 收口前 30 行 / 15 成员；同上 |
| `DataSurf.Desktop` | #250 口径 44 行 / 22 成员；实测 11 CS1591 成员 + 9 CS1574 + 2 CS1573；补注释并修缺陷后单独构建 0 警告 0 错误，已加固 |

### 待补齐后再加门禁

内采工程注释缺口已清零；待补齐表无条目。

> 说明：全量构建在前置工程报错时会跳过下游工程，部分工程的缺口是单独构建该工程复测得到；行数为本地实测口径，后续补齐时以当次构建日志为准。

## 5. 反向验证记录

正向之外，必须证明门禁真的会阻断缺注释代码。

- `DataSurf.Core`：临时新增 `ReverseProbe.cs`（一个 `public static class` 与一个无注释的 `public static int MissingCommentMember()`），构建即失败，报两条 `error CS1591`（类型、成员各一）；删除后复建 CS1591 0 条、错误 0 条。
- `DataSurf.Sql.Structure`：临时新增无注释公共成员后单独构建，报 `error CS1591`，退出码 1；删除后复建 0。详见 `docs/cs1591-pass2.md` §6。
- `DataSurf.Providers.Sql.Common`：同上，临时成员触发 `error CS1591`，删除后复建 0。
- `DataSurf.Workspace`：`ApprovalChannel.TempUndocumentedProbe()` 临时成员触发 `error CS1591`，退出码 1；删除后复建 0。详见 `docs/cs1591-pass3.md`。
- `DataSurf.Agent`：`McpEntry.TempUndocumentedProbe()` 同上，删除后复建 0。
- `DataSurf.Editor`：`EditorState.TempUndocumentedProbe()` 临时成员触发 `error CS1591`，退出码 1；删除后复建 0。详见 `docs/cs1591-pass4.md`。
- `DataSurf.Grid`：`GridViewport.TempUndocumentedProbe()` 同上，删除后复建 0。
- `DataSurf.Desktop`：`App.ReverseProbeTemp()` 临时成员触发 `error CS1591`，退出码 1；删除后复建 0。详见 `docs/cs1591-pass6.md`。
- `DataSurf.Providers.Postgres`：`PostgresProviderFactory.TempUndocumentedProbe()` 临时成员触发 `error CS1591`，退出码 1；删除后复建 0。Sqlite、Redis 以加固后单独构建 0 警告 0 错误为准。
- `DataSurf.Providers.MySql`：新增 `TempUndocumentedProbe.cs`（`public static class` + 无注释 `Value()`），单独构建报两条 `error CS1591`（类型、成员各一）、2 个错误，退出码 1；删除后复建 0 警告 0 错误。详见 `docs/cs1591-csproj-eol.md` §4。

结论：缺注释的新增公共 API 在已加固工程上都会直接编译失败，门禁生效。

## 6. 后续补齐计划

1. 全部在评估范围内的工程已加固；后续再评估是否在 `Directory.Build.props` 统一开启 doc 生成与 CS1591 阻断，本批不动全局 props。

## 7. 自检结果

- Release 全量构建：0 错误。
- `dotnet test`：0 失败，通过 1402，跳过 0。
- `dotnet format --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。

> 第五批（Postgres / Sqlite / Redis 加固，见 `docs/cs1591-pass5.md`）复核结果同上：Release 构建 0 错误、测试 0 失败（1402 通过）、格式与编码守卫退出 0。
> 第五批补充收口（MySql / SqlServer csproj 行尾归一化 + 门禁加固，见 `docs/cs1591-csproj-eol.md`）复核结果：两个工程单独构建 0 警告 0 错误、反向验证报 `error CS1591`，全仓 Release 0 错误、测试 0 失败、格式与编码守卫退出 0。
> 第六批（Desktop 加固，见 `docs/cs1591-pass6.md`）复核结果同上：Release 构建 0 错误、测试 0 失败（1402 通过）、格式与编码守卫退出 0。
