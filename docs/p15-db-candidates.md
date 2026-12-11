# P1-5 库名候选三方言真机证据（2026-12-11）

- 基线：`origin/main` = `41fb91b`（#271 已合）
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

## 6. 未覆盖项（如实登记）

- **失败 / 权限不足链路未真机复现**：目录读取失败、账号无库枚举权限时的回落只保留当前库，代码兜底在 `RefreshDatabaseListAsync`（`:68-77`），本批未用受限账号实测该路径。
- **跨库权限场景未覆盖**：探针账号为高权限账号；低权限 / 部分可见库的候选裁剪未在真机核对。
- **无网络 / 未注入连接串时用例空转返回**：与既有真机用例范式一致，不记为 skip；CI 环境不连探针库，三方言真机用例在无连接串时空转通过。
- **未走 CLI 旁路复算**：本机无 `psql / mysql / sqlcmd`，清单以程序内独立目录查询交叉核对，未用命令行客户端二次复算。
