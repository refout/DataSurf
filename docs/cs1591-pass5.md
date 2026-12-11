# CS1591 收口第五批（五个 Provider）

## 1. 结论

本批为五个 Provider 工程补公共 API 中文 XML 注释：`Providers.MySql`、`Providers.SqlServer`、`Providers.Postgres`、`Providers.Sqlite`、`Providers.Redis`。其中 Postgres、Sqlite、Redis 三个 csproj 升级为 CS1591 编译阻断；MySql、SqlServer 因 csproj 行尾噪声问题本批只补注释、门禁留到后续（原因见 §4）。不改代码逻辑、方法签名与成员可见性。

- 基线：`origin/main` `28627fd`（#252 第二批收口合入后）。
- 计数口径：以构建日志 CS1591 行数为准；同一成员编译期与文档生成期各一行，日志行数约为成员数两倍，与 `docs/cs1591-gate.md`、`tools/scan-cs1591.ps1` 一致。
- 本批补注释成员合计 **45** 个（探测实测，与给定口径一致）。

## 2. 逐工程计数与加固状态

| 工程 | 收口前（日志行 / 成员） | 注释后单独构建 | csproj 门禁 |
| --- | --- | --- | --- |
| `DataSurf.Providers.MySql` | 30 / 15 | 0 警告 0 错误 | 暂缓（行尾噪声，见 §4） |
| `DataSurf.Providers.SqlServer` | 30 / 15 | 0 警告 0 错误 | 暂缓（行尾噪声，见 §4） |
| `DataSurf.Providers.Postgres` | 14 / 7 | 0 警告 0 错误 | 已加固 |
| `DataSurf.Providers.Sqlite` | 10 / 5 | 0 警告 0 错误 | 已加固 |
| `DataSurf.Providers.Redis` | 6 / 3 | 0 警告 0 错误 | 已加固 |

## 3. 逐工程收口成员

### MySql（`MySqlProviderFactory.cs`，15 成员）
- 工厂：`MySqlDescriptor`、`Descriptor`、`CreateConnection(string)`、`CreateConnection(ConnectionProfile)`、`CreateSession`、`TranslateOpen(DbException)`。
- 目录 SQL：`Objects`、`ViewDefinition`、`RoutineDefinition`、`TriggerDefinition`、`QuoteIdentifier`。
- 结果映射：`Container`、`Object`、`Column`、`ForeignKey`。

### SqlServer（`SqlServerProviderFactory.cs`，15 成员）
- 工厂：`SqlServerDescriptor`、`Descriptor`、`CreateConnection(string)`、`CreateConnection(ConnectionProfile)`、`CreateSession`、`TranslateOpen(DbException)`。
- 目录 SQL：`Containers`、`Objects`、`Indexes`、`ForeignKeys`、`QuoteIdentifier`。
- 结果映射：`Container`、`Object`、`Column`、`ForeignKey`。

### Postgres（`PostgresProviderFactory.cs`，7 成员）
`PostgresDescriptor`、`Descriptor`、`CreateConnection(string)`、`CreateConnection(ConnectionProfile)`、`CreateSession`、`EnforceReadOnlyAsync`、`TranslateOpen(DbException)`。

### Sqlite（`SqliteProviderFactory.cs`，5 成员）
`SqliteDescriptor`、`Descriptor`、`CreateConnection(string)`、`CreateSession`、`TranslateOpen(DbException)`。

### Redis（`RedisProviderFactory.cs`，3 成员）
`RedisDescriptor`、`Descriptor`、`OpenAsync`。

## 4. MySql / SqlServer csproj 门禁暂缓说明

- 探测时 `git ls-files --eol` 显示这两个 csproj 被 git 判为 `i/-text w/-text`（非文本，不做行尾归一化）；磁盘与 blob 行尾存在差异，普通插入会让整文件 22 行全部翻转成 44 增 44 删的 diff。
- 为避免把整文件行尾噪声混进提交，本批**不动**这两个 csproj 的门禁配置；其源码注释已补齐，临时开启 doc 生成复测为 0 警告 0 错误。
- 后续择机单独处理：先把这两个文件按仓库 `.editorconfig` / `.gitattributes` 的 CRLF 口径归一化（一次性、纯行尾），再按 §2 模板加固门禁。

## 5. 注释口径

- 基类与接口已有的文档，override / 实现成员用 `<inheritdoc />` 继承；静态描述字段补 `<summary>`；目录 SQL 常量与纯映射方法补 `<summary>`，转义标识符补 `<param>` / `<returns>`。
- 注释语义取自实现与调用点，不复述成员名；未写“获取 / 设置”类空话。

## 6. 反向验证记录

- `DataSurf.Providers.Postgres`：在工厂类临时新增无注释的 `public static string TempUndocumentedProbe()`，单独构建失败，报
  `error CS1591: 缺少对公共可见类型或成员“PostgresProviderFactory.TempUndocumentedProbe()”的 XML 注释`，退出码 1；删除临时成员后复建 0 警告 0 错误。
- 其余已加固工程（Sqlite、Redis）以加固后单独构建 0 警告 0 错误为准；MySql、SqlServer 以临时开 doc 生成复测 0 告警为准。

## 7. 剩余待补工程

本批未触碰下列仍有缺口的工程（计数沿用 `docs/cs1591-gate.md` 探测口径）：

| 工程 | CS1591 日志行 | 约去重成员数 |
| --- | --- | --- |
| `DataSurf.Workspace` | 66 | 33 |
| `DataSurf.Agent` | 52 | 26 |
| `DataSurf.Desktop` | 44 | 22 |
| `DataSurf.Editor` | 40 | 20 |
| `DataSurf.Providers.MySql` | 30 | 15（注释已补，门禁暂缓） |
| `DataSurf.Providers.SqlServer` | 30 | 15（注释已补，门禁暂缓） |
| `DataSurf.Grid` | 12 | 6 |

## 8. 自检结果

- Release 全量构建：0 错误。
- `dotnet test -c Release`：0 失败；通过 1402，跳过 0。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 改动范围：仅 `src/Providers/*` 源码、Postgres/Sqlite/Redis 三个 csproj 与 `docs/`；未碰 Desktop、Workspace、Agent、Editor、Grid、tests、`Settings/Pages/*`、`ConnectDialog.TestHooks.cs`。
