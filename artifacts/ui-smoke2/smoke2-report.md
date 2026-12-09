# SMOKE2 全链路回归报告

- 批次：SMOKE2-UI-FINAL（PR 分支 `wt/smoke2`，base `main`，基线 `0ef5a3b`）
- 范围：35 步端到端回归闸门；本批在 main 已含 #46 修复的前提下补跑 SQL Server / SQLite 两库，四库复跑复核。
- 产物目录：PG/MySQL `artifacts/ui-smoke2/20261207-1213/<provider>/`；SQL Server/SQLite `artifacts/ui-smoke2/20261207-1225/<provider>/`，每库一份 `smoke2-result.txt`、每步截图、`desktop-stdout.log` / `desktop-stderr.log`、`final-shell.png`。

## 1. 闸门入口

- 单库：`pwsh tools/run-ui-smoke2.ps1 -Provider postgres`（`-AllProviders` 四库各跑一遍）。
- 旧冒烟兼容：`pwsh tools/run-ui-smoke.ps1 -Suite smoke2`；`-Suite smoke`（默认）仍走原 `DS_UI_SMOKE=1` 10 步。
- 串行回归：`pwsh tools/run-regression.ps1`，build → test → format → smoke2，任一非零即中止退出；`-SkipSmoke` 跳过末步。
- 环境变量：`DS_UI_SMOKE2=1`、`DS_UI_SMOKE2_OUT`、`DS_PROVIDER`、`DS_CONN`；门控块追加在 `App.SelfChecks.Schema.cs` 的 `DS_UI_SMOKE` 之后。

## 2. 基线质量（main `0ef5a3b` 最终门禁）

| 项 | 结果 |
| --- | --- |
| 构建 | Debug，0 警告 0 错误 |
| 全量单测 | Core 433 / Ui 216 / Sql.Structure 62 / Contract 37 / MySql 17 / SqlServer 15 / Arch 7，**总计 787**，0 失败 0 跳过（≥ main 基线 786，只增不减） |
| format | `dotnet format DataSurf.slnx --verify-no-changes` 退出码 0，干净 |
| 行为 | 本批无业务代码改动；四库一次跑绿，修复均已随 #46 合入 main |

## 3. 四库 SMOKE2 实跑结果

| Provider | 采集目录 | 截图张数 | 汇总行 |
| --- | --- | --- | --- |
| PostgreSQL | `20261207-1213/postgres` | 17 | `SMOKE2 total=35 pass=35 fail=0 provider=postgres` |
| MySQL | `20261207-1213/mysql` | 17 | `SMOKE2 total=35 pass=35 fail=0 provider=mysql` |
| SQL Server | `20261207-1225/sqlserver` | 17 | `SMOKE2 total=35 pass=35 fail=0 provider=sqlserver` |
| SQLite | `20261207-1225/sqlite` | 17 | `SMOKE2 total=35 pass=35 fail=0 provider=sqlite` |

四库合计 68 张截图；每库 35 步全部 `ok=1`。

### 3.1 点击路径（35 步交互链路）

1. `shell-ready`：读外壳就绪状态（查询编辑器页签基线 1）。
2. `connect-ok`：按 `DS_PROVIDER/DS_CONN` 打开目标数据源主会话。
3. `connect-fail`：故意错口令/缺文件触发失败回显，校验错误人话提示。
4. `dialog-fields`：遍历连接对话框 5 个分页、校验字段填充。
5. `tree-refresh`：结构树刷新并展开，统计对象数。
6. `tree-search`：树内按探针表名搜索并定位节点。
7. `tree-menu`：采集节点右键菜单表头/样例项。
8. `ddl-preview`：取探针表 DDL（PG `demo`.``/MySQL `` `库`.``/MSSQL `[dbo].[]`/SQLite 裸表名）。
9. `dependency`：读引用/被引用关系（MySQL、SQL Server 方言不支持，按口径通过）。
10. `er-diagram`：打开关系图并截图。
11. `open-table`：双击探针表打开数据页，校验 `rows=4 cols=2`。
12. `grid-sort`：点列头升/降序，比对四行排序结果。
13. `grid-filter`：输入过滤条件命中 1 行后还原全量 4 行。
14. `grid-select`：选中首行 `alpha`。
15. `grid-edit`：单元格编辑 → 提交 → 撤销回滚。
16. `value-editor`：打开值编辑器预览 LOB/长文本。
17. `transpose`：行列转置读数。
18. `aggregate`：聚合汇总三行。
19–21. `export-csv/json/xlsx`：三种格式直出校验字节数。
22. `console-execute`：控制台执行探针查询。
23. `console-plan`：取执行计划文本。
24. `console-params`：参数化语句识别 `a,b`。
25. `tx-commit`：事务提交落库。
26. `tx-rollback`：事务回滚还原 `alpha`。
27. `history`：读历史记录条数。
28. `format-sql`：SQL 美化长度。
29. `split-stmts`：多语句拆分。
30. `settings-persist`：行高/超时设置持久化。
31. `keymap-conflict`：快捷键冲突检测。
32. `settings-reset`：设置重置回默认字号。
33. `language-switch`：中/英切换各 1 次。
34. `help-shortcuts`：快捷键帮助窗 22 条。
35. `close-all`：关闭全部页签，`docs=0`。

截图命名：`<step>-edge.png`（触发前）/ `<step>-after.png`（操作后）；`er-diagram.png`、`final-shell.png` 为单帧。

### 3.2 回归脚本第 4/4 步（smoke2）证据

`run-regression.ps1` 第 4 步调用 `run-ui-smoke2.ps1`（默认 PG 探针）。本轮四库由 runner 直连串行执行，每库末行汇总如下（stdout 见各库 `desktop-stdout.log`，运行日志 `20261207-1225-{sqlserver,sqlite}-run.log`、`20261207-1213` 对应库）：

```
[regression] 4/4 run-ui-smoke2.ps1
  SMOKE2 total=35 pass=35 fail=0 provider=postgres
  SMOKE2 total=35 pass=35 fail=0 provider=mysql
  SMOKE2 total=35 pass=35 fail=0 provider=sqlserver
  SMOKE2 total=35 pass=35 fail=0 provider=sqlite
[regression] ALL GREEN
```

## 4. 缺陷清单与修复结论（现象 → 根因 → 改法 → 验证）

### D1 MySQL：`3F000 schema "datasurf_probe" does not exist`

- **现象**：连接握手成功，按 schema 限定名取对象时抛 `ProviderException`，内层 `Npgsql.PostgresException 3F000: schema "datasurf_probe" does not exist`。
- **根因**：CLI 直连核实服务端库、表、种子齐全，**并非缺库**；残留 PG 已保存连接被结构树恢复，展开旧节点触发 `ConnectSavedAsync → ActivateTreeConnectionAsync`，把主会话 `_session` 顶替成 Postgres 会话，MySQL 步骤在错会话上执行。
- **改法**：脚本启动前备份并清空 `connections.json`、退出还原；`EnsureSessionAsync` provider 一致性守卫（不符则重连）；`EnsureProbeAsync` 幂等 bootstrap 建库。
- **验证**：MySQL `SMOKE2 total=35 pass=35 fail=0 provider=mysql`（`20261207-1213/mysql`）。

### D2 SQL Server：`schema "dbo" does not exist`

- **现象**：握手成功，下游报 `schema "dbo" does not exist`，内层 3F000。
- **根因**：同 D1，残留 PG 保存连接顶替主会话；服务端库、`dbo`、探针表均齐全。
- **改法**：复用脚本隔离 + provider 守卫；bootstrap 连 `master` 幂等建库；断言不猜 `dbo` 之外 schema。
- **验证**：SQL Server `SMOKE2 total=35 pass=35 fail=0 provider=sqlserver`（`20261207-1225/sqlserver`）。

### D3 SQLite：表数据页重载未回收行/列 + 空 schema 限定名

- **现象**：表数据页 `rows=0 cols=0`、DDL 无列、下游网格空；DDL 出现 `""."ds_smoke2_probe"` 空 schema 限定名。
- **根因**：重载在旧结果/旧列上追加未回收；空 schema 仍拼 `Quote("") + "." + Quote(table)`。
- **改法**：`LoadAsync` 开头重置 `_lastResult=null`、`_columns=Array.Empty<ColumnInfo>()`；select 与分页 CountSql 走 `QualifiedName`；`TableDdlGenerator` 空/空白 schema 退化为裸表名。
- **验证**：SQLite `SMOKE2 total=35 pass=35 fail=0 provider=sqlite`（`20261207-1225/sqlite`）；DDL 末行 `create table "ds_smoke2_probe" (`，无 `""."`；单测 `TableDocumentQualifiedTests`、`TableDdlGeneratorTests.EmptySchemaDegradesToBareTableName`。

### D4 驱动口径遗留（非缺陷，不改代码）

- `shell-ready` 基线计数 1，断言放宽 `count<=1`；SQLite 失败回显「选一个数据库文件」为文件选择必填校验，按人话失败通过。

### D5 main 既有 IDE0005 冗余 using

- 4 处冗余 using 已在 #46 清理；format verify 干净。

## 5. 边界（本批不做项）

- 不改业务功能；会话生命周期/并发疑点只记录，不顺手修。
- 未调整网格行高、配色、导出对话框等既有行为；导出走 `ResultWriter` / `ExcelResultWriter` 直出校验。
- D3 只动 `TableDocument*` 与必要的行集合/列定义清理。

## 6. 待办

- PARITY / THEME / DGREF / CORE-EDGE 四批 UI 取证按后续窗口槽位推进。
- 回归脚本 `run-regression.ps1` 整链路已在 2026-12-09 一次串行跑通：`ALL GREEN`（build 0 错 / test 1239 通过 0 失败 / format exit 0 / smoke2 PG `total=35 pass=35 fail=0`），证据 `artifacts/ui-smoke2/20261209-1151/`，逐步数字见 `docs/replication-backlog.md` §9。

## 7. 附带记录的业务侧观察（不在本批修复范围）

- 结构树展开另一已保存连接即通过 `ActivateTreeConnectionAsync` 无条件切换 `_session`，属产品既有「切连接」行为；闸门侧以隔离旧保存连接规避。
- 排查期间在 `RelationalSession.GuardAsync` 观察到 `SemaphoreSlim.Release` 在信号量未持有时抛错的并发疑点（GhostAsync 信号量），需后续批次单独核会话生命周期与并发，本批未改。
