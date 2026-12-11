# P1-5 库名候选三方言真机证据（2026-12-11）

- 基线：`origin/main` = `41fb91b`（#271 已合）；第二批回落链路基于 `6ae0468`（#274），并已合并 `origin/main` `6f4ea64`（#275）。
- 范围：核实 `DatabaseListSql` 三方言候选在真机探针库上列出的库名，与服务器独立目录查询取到的真实库清单集合相等；SQLite / Redis 空口径锁定。未改产品接线代码，仅补只读集成测试与文档口径。
- 对账口径：`docs/backlog-reconcile.md` P1-5 原判「部分完成」——旧记「只做了 PostgreSQL」，代码层三方言 SQL 实际已落地，缺的是真机候选证据。

## 1. 改前现状

候选 SQL 由 `src/DataSurf.Desktop/Shell/Documents/ShellWindow.Sessions.cs:85-97` 的 `DatabaseListSql(providerId)` 按方言给出：

| 方言 | 候选 SQL（源码原文） |
| --- | --- |
| PostgreSQL（`postgres` / `postgresql`） | `select datname from pg_database where datistemplate = false order by datname` |
| MySQL / MariaDB（`mysql` / `mariadb`） | `select schema_name from information_schema.schemata where schema_name not in ('mysql', 'information_schema', 'performance_schema', 'sys') order by schema_name` |
| SQL Server（`sqlserver` / `mssql`） | `select name from sys.databases where database_id > 4 order by name` |
| SQLite / Redis | `string.Empty` |

候选组装在 `LoadDatabaseNamesAsync`（同文件 `:99-119`）：SQL 为空串时只返回当前库；结果取首列、去空白、忽略大小写去重、排序；空结果回落当前库。连接 / 目录读取失败时 `RefreshDatabaseListAsync`（`:68-77`）捕获 `ProviderException` 与通用异常，候选项只保留当前库，不打断当前查询。

SQLite 是单文件库、Redis 无库概念，二者没有跨库枚举，候选 SQL 留空串，界面只显示当前库。

## 2. 真机验证（探针库）

测试工程：`tests/DataSurf.Ui.Headless.Tests`，测试类 `DatabaseCandidateEvidenceHeadlessTests`。三方言各开一次真实会话，分别跑候选 SQL 与独立目录查询，比对两个集合（排序无关、忽略大小写），并断言清单含探针库 `datasurf_probe`。无连接串 / 无网络时用例直接返回，不在 CI 硬失败。

连接串（任务书给定，未改）：

- PG：`Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe`
- MySQL：`Server=10.0.0.10;Port=33306;User ID=root;Password=88888888;Database=datasurf_probe;SslMode=None;AllowPublicKeyRetrieval=true`
- SQL Server：`Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;Encrypt=Optional;TrustServerCertificate=True`

### 2.1 PostgreSQL

- 独立真实清单：`select datname from pg_database where datistemplate = false`
- 候选清单（`DatabaseListSql("postgres")`）：`datasurf_cmp, datasurf_probe, postgres`
- 真实清单：`postgres, datasurf_probe, datasurf_cmp`
- 结论：集合相等；含 `datasurf_probe`。`postgres` 是 PG 内置维护库（`datistemplate=false`），候选与独立查询均未排除，两边口径一致。

### 2.2 MySQL

- 独立真实清单：`SHOW DATABASES`，应用层排除系统库 `mysql / information_schema / performance_schema / sys`
- 候选清单（`DatabaseListSql("mysql")`）：`datasurf_probe, datasurf_probe2`
- 真实清单：`datasurf_probe, datasurf_probe2`
- 结论：集合相等；四个系统库已从候选排除，未混入清单。

### 2.3 SQL Server

- 独立真实清单：`select name from sys.databases where database_id > 4`（`database_id <= 4` 的 master / model / msdb / tempdb 等系统库排除）
- 候选清单（`DatabaseListSql("sqlserver")`）：`datasurf_it, datasurf_probe`
- 真实清单：`datasurf_it, datasurf_probe`
- 结论：集合相等；系统库已从候选排除，未混入 `master` 等。

### 2.4 集合相等判定

三方言候选集合与真实清单双向子集相等（候选不超清单、清单不缺候选），系统库过滤口径与独立查询一致。未发现 MySQL 系统库残留、SQL Server 把 `master` 列出等缺陷；`DatabaseListSql` 未做改动。

## 3. SQLite / Redis 空口径

- SQLite 单文件、Redis 无库概念，库里不存在跨库枚举，`DatabaseListSql` 返回空串；组装路径在 SQL 为空时只显示当前库。
- 测试 `SingleDatabaseDialectsReturnEmptySql` 锁定 `sqlite` / `redis` 均返回空串。

## 4. 测试断言

| # | 测试方法 | 场景 | 断言 |
| --- | --- | --- | --- |
| 1 | `PostgresCandidatesMatchRealCatalog` | 连 PG 探针库 | 候选集合 == `pg_database` 真实清单；含 `datasurf_probe` |
| 2 | `MySqlCandidatesMatchRealCatalog` | 连 MySQL 探针库 | 候选集合 == `SHOW DATABASES` 过滤系统库后的真实清单；含 `datasurf_probe` |
| 3 | `SqlServerCandidatesMatchRealCatalog` | 连 SQL Server 探针库 | 候选集合 == `sys.databases` 过滤系统库后的真实清单；含 `datasurf_probe` |
| 4 | `SingleDatabaseDialectsReturnEmptySql`（Theory） | `sqlite` / `redis` | 候选 SQL 为空串 |

## 5. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Debug）：1454 通过、0 失败、0 跳过（基线 1449，本批新增 5 条）。
- `dotnet format --verify-no-changes`：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

### 5.1 第二批门禁实测（回落链路，2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Debug）：1479 通过、0 失败、0 跳过。基线 1458；合并 `origin/main` `6f4ea64`（#275）带入其测试，本批回落用例新增 10 条。
- `dotnet format --verify-no-changes`：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- 真机复核：三方言 10 条回落用例在探针库全绿；`%APPDATA%\DataSurf\ui.json` 4668 B、SHA 前缀 `E4453C0EC92C6436`、`zoomPercent=125` 未变。

## 6. 未覆盖项（如实登记）

- ~~**失败 / 权限不足链路未真机复现**~~：第二批已闭环，见 §7。错口令 / 不存在库 / 端口不通 / 低权限四类场景在三方言真机复现，异常归类、回落当前库、不含明文密码、超时预算内返回均有断言。
- **跨库权限场景未全覆盖**：PG / SQL Server 的库名对公共登录可见，受限账号仍能枚举全量清单，无法在真机裁剪候选（原因见 §7.4）；仅 MySQL 受限账号可复现候选裁剪。
- **无网络 / 未注入连接串时用例空转返回**：与既有真机用例范式一致，不记为 skip；CI 环境不连探针库，三方言真机用例在无连接串时空转通过。
- **未走 CLI 旁路复算**：本机无 `psql / mysql / sqlcmd`，清单以程序内独立目录查询交叉核对，未用命令行客户端二次复算。
- **连接默认超时未收敛**：SQL Server 驱动默认连接超时下，端口不通实测曾观测约 16s 才返回；测试连接串显式带 `Connect Timeout=5` 控制预算。Provider 侧默认超时数值本批未调整，留作后续体验项。

## 7. 失败与低权限回落链路（第二批真机闭环）

承接 §6 首条未覆盖项，测试类 `DatabaseCandidateFallbackHeadlessTests`（同 `tests/DataSurf.Ui.Headless.Tests`）。三方言各造错口令、不存在库、端口不通三类失败场景；低权限场景按各方言目录可见性实测，造不出的如实登记。无连接串 / 无网络时用例直接返回，不在 CI 硬失败。

### 7.1 实测异常归类矩阵

| 场景 | PostgreSQL | MySQL | SQL Server |
| --- | --- | --- | --- |
| 错口令 | `Authentication`（28P01） | `Authentication`（1045） | `Authentication`（18456） |
| 不存在库 | `Syntax`（3D000） | `Syntax`（1049） | `Syntax`（4060） |
| 端口不通 | `Unreachable`（SocketException / 拒绝） | `Unreachable`（1042） | `Unreachable`（258 等待响应超时） |
| 低权限 | 造不出（库名公共可见） | 候选用户库清单为空（1044 连指定库被拒） | 造不出（库名公共可见） |

### 7.2 各场景断言与实测行为

- **错口令**：密码改为 `wrong-password`。三方言均抛 `ProviderException`，归类 `Authentication`；候选链路回落只保留当前库，进程不崩。断言异常（含内层递归）文本不含真实密码与错误密码，文案可识别认证失败（PG `password authentication failed`、MySQL `Access denied`、SQL Server `Login failed`）。
- **不存在库**：`Database=does_not_exist_xyz`。三方言连接阶段被拒，抛 `ProviderException`，归类 `Syntax`；文案可识别库不存在（消息含 `does_not_exist_xyz`）；不含密码。
- **端口不通**：端口改为 1（确定关闭）。PG 实测约 2.7s、MySQL 约 2.4s 返回（TCP 拒绝立即响应）；SQL Server 连接串带 `Connect Timeout=5`，约 5s 内返回。三方言均在 10s 预算内返回、不吊死；归类 `Unreachable`；不含密码。
- **低权限（MySQL）**：建仅 `USAGE` 授权的 `ds_nopriv` 账号，不指定库连入。候选 SQL 排除系统库后，可见用户库清单为空（`information_schema / performance_schema` 已被 SQL 排除），界面回落当前库；该账号连指定探针库被拒（1044，权限不足）。用例结束删除账号。

### 7.3 敏感信息断言

三方言错口令 / 不存在库 / 不可达场景，`ex.ToString()`（含 `InnerException` 递归栈）均不含真实口令（PG `88888888`、MySQL `88888888`、SQL Server `DataSurf2026x`）与错误口令 `wrong-password`。未发现明文密码进异常文本的缺陷。

### 7.4 低权限造不出的方言与原因

- **PostgreSQL**：`pg_database.datname` 对 `PUBLIC` 可见，实测受限角色 `ds_nopriv` 登录后仍枚举全量 3 个库（`datasurf_cmp / datasurf_probe / postgres`），候选无法被权限裁剪；本方言不造低权限用例，登记为数据库语义限制。
- **SQL Server**：`sys.databases` 库名对公共登录可见，实测受限登录 `ds_nopriv` 登录后仍枚举全量 6 个库（`datasurf_it / datasurf_probe / master / model / msdb / tempdb`），候选无法裁剪；同样不造低权限用例。
- 两类方言的低权限回落若未来出现，只会在「表 / 对象级」而非「库名级」裁剪，库名候选链路在当前方言语义下不产生空候选。

### 7.5 本批修复（最小改动，异常归类映射）

复测发现下列错误码落 `Unknown`，归类偏粗（界面按 `Kind` 给文案，分类错误会误导提示）。仅在各方言 `MapError` switch 增补分支，未改 `TranslateOpen` 结构、未改候选 SQL：

- PG `PostgresProviderFactory.MapError`：`3D000` → `Syntax`。
- MySQL `MySqlProviderFactory.MapError`：`1042` → `Unreachable`，`1049` → `Syntax`。
- SQL Server `SqlServerProviderFactory.MapError`：`258` → `Unreachable`，`4060` → `Syntax`。

### 7.6 测试断言（第二批）

| # | 测试方法 | 场景 | 断言 |
| --- | --- | --- | --- |
| 1 | `PostgresWrongPassword_AuthenticatedAndNoPasswordLeak` | PG 错口令 | `Authentication`；不含密码；文案可识别认证失败 |
| 2 | `PostgresMissingDatabase_RejectedAndIdentifiable` | PG 不存在库 | `Syntax`；含库名；不含密码 |
| 3 | `PostgresUnreachable_ReturnsWithinBudget` | PG 端口不通 | `Unreachable`；10s 内返回；不含密码 |
| 4 | `MySqlWrongPassword_AuthenticatedAndNoPasswordLeak` | MySQL 错口令 | `Authentication`；不含密码；`Access denied` |
| 5 | `MySqlMissingDatabase_RejectedAndIdentifiable` | MySQL 不存在库 | `Syntax`；含库名；不含密码 |
| 6 | `MySqlUnreachable_ReturnsWithinBudget` | MySQL 端口不通 | `Unreachable`；10s 内返回；不含密码 |
| 7 | `MySqlNoprivUser_CatalogRestrictedToSystemDatabases` | MySQL 受限账号 | 候选用户库清单为空；用例结束删账号 |
| 8 | `SqlServerWrongPassword_AuthenticatedAndNoPasswordLeak` | SQL Server 错口令 | `Authentication`；不含密码；`Login failed` |
| 9 | `SqlServerMissingDatabase_RejectedAndIdentifiable` | SQL Server 不存在库 | `Syntax`；含库名；不含密码 |
| 10 | `SqlServerUnreachable_ReturnsWithinBudget` | SQL Server 端口不通 | `Unreachable`；10s 内返回；不含密码 |
