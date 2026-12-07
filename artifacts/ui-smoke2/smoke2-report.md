# SMOKE2 全链路回归报告

- 批次：SMOKE-EXPAND / SMOKE2-FIX（分支 `wt/smoke2`，base `main`，基线 `6e54fcf`）
- 范围：35 步端到端回归闸门 + 本批 5 个缺陷修复；驱动、自检门控、薄钩子与脚本之外不改业务行为。
- 产物目录：`artifacts/ui-smoke2/20261207-fix-{pg,mysql,mssql,sqlite}/`，每库一份 `smoke2-result.txt`、每步截图、`desktop-stdout.log` / `desktop-stderr.log`、`final-shell.png`。

## 1. 闸门入口

- 单库：`pwsh tools/run-ui-smoke2.ps1 -Provider postgres`（`-AllProviders` 四库各跑一遍）。
- 旧冒烟兼容：`pwsh tools/run-ui-smoke.ps1 -Suite smoke2`；`-Suite smoke`（默认）仍走原 `DS_UI_SMOKE=1` 10 步。
- 串行回归：`pwsh tools/run-regression.ps1`，build → test → format → smoke2，任一非零即中止退出；`-SkipSmoke` 跳过末步。
- 环境变量：`DS_UI_SMOKE2=1`、`DS_UI_SMOKE2_OUT`、`DS_PROVIDER`、`DS_CONN`；门控块追加在 `App.SelfChecks.Schema.cs` 的 `DS_UI_SMOKE` 之后。

## 2. 基线质量

| 项 | 结果 |
| --- | --- |
| 构建 | Debug，0 警告 0 错误 |
| 非 UI 单测 | Core 418 / MySql 17 / SqlServer 15 / Sql.Structure 62 / Contract 37 / Arch 7，0 失败；Ui.Tests 全套待桌面空闲补（见 §6） |
| format | `dotnet format DataSurf.slnx --verify-no-changes` 退出码 0，干净 |
| 行为 | 业务功能未改；改动集中在 TableDocument 重载回收、DDL 限定名、冒烟驱动/守卫/脚本隔离与冗余 using 清理 |

## 3. 四库实跑结果（停手前桌面空闲时段实测）

| Provider | 采集目录 | 汇总行 |
| --- | --- | --- |
| PostgreSQL | `20261207-fix-pg` | `SMOKE2 total=35 pass=35 fail=0 provider=postgres` |
| MySQL | `20261207-fix-mysql` | `SMOKE2 total=35 pass=35 fail=0 provider=mysql` |
| SQL Server | `20261207-fix-mssql` | `SMOKE2 total=35 pass=35 fail=0 provider=sqlserver` |
| SQLite | `20261207-fix-sqlite` | `SMOKE2 total=35 pass=35 fail=0 provider=sqlite` |

通用通过步骤：shell-ready、connect-ok、connect-fail、dialog-fields、tree-refresh、tree-search、tree-menu、ddl-preview、dependency、er-diagram、open-table、grid-sort、grid-filter、grid-select、grid-edit、value-editor、transpose、aggregate、export-csv/json/xlsx、console-execute/plan/params、tx-commit/rollback、history、format-sql、split-stmts、settings-persist、keymap-conflict、settings-reset、language-switch、help-shortcuts、close-all。

## 4. 缺陷清单与修复结论（现象 → 根因 → 改法 → 验证）

### D1 MySQL：`3F000 schema "datasurf_probe" does not exist`

- **现象**：连接握手成功（`connect-ok ok=1`），凡按 schema 限定名取对象的步骤抛 `ProviderException`，内层 `Npgsql.PostgresException 3F000: schema "datasurf_probe" does not exist`。
- **根因**：CLI 直连核实服务端 `datasurf_probe` 库、`ds_smoke2_probe` 表与 4 行种子齐全，**并非缺库**。真实原因是本机残留的 PG 已保存连接被结构树恢复；展开旧连接节点触发 `ConnectSavedAsync → ActivateTreeConnectionAsync`，把外壳主会话 `_session` 顶替成 Postgres 会话，后续 MySQL 步骤在错会话上执行限定名查询，落到 PG 报 3F000。
- **改法**：
  1. 脚本环境隔离：`run-ui-smoke2.ps1` 启动前备份并清空 `connections.json`，进程退出后原样还原，避免旧保存节点进树；
  2. `EnsureSessionAsync` 加 provider 一致性守卫：现有会话 `Descriptor.Id` 与目标 provider 不符时重连，不再沿用错会话；
  3. `EnsureProbeAsync` 幂等 bootstrap：MySQL 剥掉 Database 段连服务器 `create database if not exists datasurf_probe character set utf8mb4`。
- **验证**：隔离后 MySQL `SMOKE2 total=35 pass=35 fail=0 provider=mysql`（`20261207-fix-mysql`）。

### D2 SQL Server：`schema "dbo" does not exist`

- **现象**：握手成功，下游报 `schema "dbo" does not exist`，内层 3F000。
- **根因**：与 D1 同一根因——残留 PG 保存连接顶替主会话；CLI 核实服务端 `datasurf_probe` 库、`dbo` schema、探针表均齐全。
- **改法**：复用 D1 的脚本连接隔离 + provider 守卫；bootstrap 连 `master` 执行 `if db_id('datasurf_probe') is null create database datasurf_probe`；断言不硬编 `dbo` 之外的猜测 schema。
- **验证**：SQL Server `SMOKE2 total=35 pass=35 fail=0 provider=sqlserver`（`20261207-fix-mssql`）。

### D3 SQLite：表数据页重载未回收行/列 + 空 schema 限定名

- **现象**：直连 SQL、事务、控制台查询正常；双击打开表数据页 `rows=0 cols=0`，DDL 报「没有列信息，无法生成 DDL」，聚合/转置/值编辑器读到空网格，导出 Result 为 null；DDL 文本出现 `""."ds_smoke2_probe"` 空 schema 限定名。
- **根因**：`TableDocument` 重载路径在旧结果集/旧列定义上追加，未先回收；空 schema 时限定名仍拼 `Quote("") + "." + Quote(table)`，得到 `""."table"`。
- **改法**：
  1. `LoadAsync` 开头先重置 `_lastResult = null`、`_columns = Array.Empty<ColumnInfo>()`，不在旧行/旧列上追加；
  2. select 主体与 `Paging.CountSql` 改走 `QualifiedName`，空 schema 退化为裸表名；
  3. `TableDdlGenerator.CreateTable` 在 schema 为空/空白时同样退化为裸表名。
- **验证**：SQLite `SMOKE2 total=35 pass=35 fail=0 provider=sqlite`（`20261207-fix-sqlite`）；新增单测 `TableDocumentQualifiedTests`（空 schema / PG / MySQL / MSSQL 限定名）与 `TableDdlGeneratorTests.EmptySchemaDegradesToBareTableName`（DDL 文本不含 `""."`）。

### D4 驱动口径遗留（非缺陷，不改代码）

- `shell-ready` 基线计数为 1（启动自带一个查询编辑器页签），断言放宽为 `count <= 1`。
- SQLite 连接失败用例回显「选一个数据库文件」，为文件选择必填校验，按人话失败计入通过。
- 维持原记录，本批未改对应行为。

### D5 main 既有 IDE0005 冗余 using

- **现象**：`ResultGridView`、`DataEditAdvSelfCheck`、`EditorPairRenderer`、`ShellWindow.EditorPair` 存在冗余 using。
- **根因**：main 既有遗留，非本批引入。
- **改法**：清理上述 4 处冗余 using；rebase 到 `6e54fcf` 时确认 main 已做同口径清理，重复的 using 改动已按要求丢弃，不保留冲突副本。
- **验证**：`dotnet format --verify-no-changes` 退出码 0。

## 5. 边界（本批不做项）

- 不改业务功能；发现的业务会话生命周期/并发问题只记录，不在本批顺手修。
- 未调整网格行高、配色、导出对话框等既有行为；导出步骤走 `ResultWriter` / `ExcelResultWriter` 直出校验，不弹文件选择窗。
- D3 只动 `TableDocument*` 与必要的行集合/列定义清理，未扩到其它网格宿主。

## 6. 待桌面空闲补项

- **Ui.Tests 全套**：包含会拉起 Avalonia 窗口的用例，桌面占用期间未运行；本批新增的纯逻辑限定名/DDL 用例已随非 UI 项目覆盖，整套 Ui 测试需桌面空闲后复跑并核对总数只增不减。
- **`tools/run-regression.ps1` 四步**（build → test → format → smoke2）：未在本批完整串行跑过；smoke2 步属桌面冒烟，需桌面空闲后执行并回填四步输出。
- **四库冒烟复核**：§3 四条全绿汇总行为停手前空闲时段实测；合并前建议桌面空闲后按 `-AllProviders` 复跑一次确认。

## 7. 附带记录的业务侧观察（不在本批修复范围）

- 结构树展开另一已保存连接即通过 `ActivateTreeConnectionAsync` 无条件切换 `_session`，属产品既有「切连接」行为；闸门侧以隔离旧保存连接规避。
- 排查期间在 `RelationalSession.GuardAsync` 观察到 `SemaphoreSlim.Release` 在信号量未持有时抛错的并发疑点，需后续批次单独核会话生命周期与并发，本批未改。
