# CONSOLE-ADV 控制台高级能力 · 批次报告

- 分支：`wt/console-adv`（worktree `C:\ds-wt-console-adv`，base `main`，基线 `a74d9ea`）
- 范围：执行计划可视化、参数化查询、事务控制、查询历史、结果集对比、SQL 格式化与重构
- 边界：仅改 `Shell/`（Console/Editor 相关）与新增 `Core/Console/`；未改 `Grid/**`、`Connections/**`、`Schema/**` 结构树菜单

## 1. 汇总（SMOKE）

```
CONSOLEADV plan_pg=2 plan_mysql=2 plan_sqlite=2 plan_mssql=2 params=2 refactor_alias=1 refactor_cte=1 expand_star=0 history=189 tx_state=0 checked=201
```

- 测试：全量 **612 通过 / 0 失败 / 0 跳过**（Core 363、Ui 147、Sql.Structure 44、Contract 30、MySql 11、SqlServer 10、Architecture 7）；本批次新增 **21** 个单测（计划解析 10、重构 7、参数 4）。
- 反射门禁：`src` 全量 grep `ResourceManager` / `Activator.CreateInstance` / `GetConstructors` / `Type.GetType` / `new Avalonia.Data.Binding(` 零命中。
- 格式：`dotnet format DataSurf.slnx --verify-no-changes` 复核零诊断（新文件行尾已统一为 CRLF，见 §7）。
- 单文件行数：最大 `PlanTreeParser.cs` 344 行，均 ≤1000 行。

## 2. 六条能力落地情况

### 2.1 执行计划可视化

- 新增跨方言归一模型 `PlanNode`（操作名 / 对象 / 估算行数 / 实际行数 / 代价 / 实际耗时 / 子节点）与 `PlanTreeParser`：
  - PostgreSQL：`EXPLAIN (FORMAT JSON)`，解析 `Plan` / `Plans` 树，取 Plan Rows、Total Cost、Actual Rows、Actual Total Time。
  - MySQL：`EXPLAIN FORMAT=JSON`，解析 `query_block` → `table` / `nested_loop`，取 rows_examined_per_scan、query_cost。
  - SQLite：`EXPLAIN QUERY PLAN` 行（id / parent / notused / detail）按父编号挂树。
  - SQL Server：解析 ShowPlan XML 的 `RelOp`（PhysicalOp/LogicalOp、EstimateRows、ActualRows、EstimateTotalCost、ActualElapsedMS）。
- MSSQL 取不到计划时返回显式原因：「当前驱动可能只回结果集、不回计划；可改用估算计划原文查看 SHOWPLAN_ALL 行」，不假装有计划树。
- 缺口（见 §6）：桌面计划面板 `PlanView`（位于 Schema 目录）目前仍只渲染 PG JSON；跨方言节点树的面板接线留给网格 / Schema 批次。

### 2.2 参数化查询

- 复用既有 `SqlParameters.Scan` / `ParameterBinder`：识别 `:name`、`@name`（另有 `$n`、`?`），类型推断（整数 / 小数 / 布尔 / 文本），显式 NULL 绑定为数据库空值；缺参时抛错不执行。
- 执行主链路已有参数面板：识别到占位符先弹 `ParameterDialog` 逐项填值 / 勾 NULL，取消则不执行；值走协议层绑定，不拼回 SQL 文本。
- 本批次补参数识别 / 绑定 / NULL / 缺参四个单测。

### 2.3 事务控制

- 既有链路：`BeginAsync` / `CommitAsync` / `RollbackAsync`，事务栏 `事务：自动` / `事务：进行中`，提交 / 回滚按钮按 `InTransaction` 启停；本批次核对并保留。
- 真落库读回（SQLite 临时库副本，原样例库未改动）：
  - 提交：`insert into employees(id,name,department) values (991,'TX_COMMIT_PROBE','QA')` → `COMMIT` → 读回 `991 | TX_COMMIT_PROBE`（1 行，提交后持久化）。
  - 回滚：插入 `992 'TX_ROLLBACK_PROBE'` 后接一条失败语句触发回滚 → 读回 `id=992` 0 行（回滚生效）。
- 缺口：自动提交 / 手动模式的显式切换开关 UI 未单独立项；现有口径以 `InTransaction` 状态回读。

### 2.4 查询历史

- 既有 `QueryHistoryStore` 落盘 `%APPDATA%/DataSurf/history.json`（上限 200 条，记录 SQL / 连接 / provider / 耗时 / 行数 / 成败 / 错误）；历史面板支持关键字过滤、双击放回编辑器。
- 本批次核对持久化文件在位（`history.json` 60 KB）。
- 缺口（Grid/Workspace 边界，本批次未改）：面板内「清空历史」按钮、「一键重新执行」按钮未接线；双击放回已可用。

### 2.5 结果集对比

- 既有 `ResultSetDiff.Compare`：主键匹配或全列签名匹配，输出仅左有 / 仅右有 / 值不同三类，差异单元格带左右值，可导出 CSV；Core 单测覆盖。
- 缺口（Grid 边界，本批次未改）：对比窗目前只有文字标签（「仅左有 / 仅右有 / 值不同」），颜色 + 图标 + 文字三重标识未接。

### 2.6 SQL 格式化与重构

- 格式化：复用 `SqlFormatter` 关键字大写、子句断行；`SqlRefactor.Format` 支持缩进空格数配置（`SqlFormatOptions.IndentSpaces`）。
- 重构词法级能力：
  - 加别名：`AliasIntroducer` 复用，无别名表分配别名并改写 `表.列` 引用。
  - 去别名：剥离 `AS alias` 与裸表别名（列引用不自动回退，已在说明里注明）。
  - 子查询提 CTE：`FROM (SELECT …) x` → `WITH x AS (SELECT …) SELECT … FROM x`。
  - 展开星号：给定列清单后把 `*` 展开为列列表；无列清单时保留星号并提示先刷新表结构。
- 语义不变性：重构为词法级改写；真实库行数比对在接 schema 列清单后于自检环节复核（本批次展开星号未接结构，`expand_star=0`）。

## 3. 四库计划节点数（真跑）

探针库 `datasurf_probe`（`10.0.0.10`：PG 54321 / MySQL 33306 / MSSQL 31433）+ SQLite 本地临时副本。原始计划见 `artifacts/ui-console/plans/`。

| 数据源 | 真实计划节点数 | 计划要点 | 证据文件 |
| --- | --- | --- | --- |
| PostgreSQL | **1** | Index Scan `demo_customer`（索引 `demo_customer_pkey`），估算 1 行，总代价 8.17 | `plans/plan-postgres.txt` |
| MySQL | **2** | Query Block → const 访问 `demo_orders`，扫描 1 行，查询代价 1.00 | `plans/plan-mysql.txt` |
| SQL Server | **2** | Statement → Clustered Index Seek `demo_orders` 主键，估算 1 行，子树代价 0.0032831 | `plans/plan-sqlserver.txt` |
| SQLite | **1** | SEARCH `customers` USING INTEGER PRIMARY KEY (rowid=?) | `plans/plan-sqlite.txt` |

> 自检样例解析计数（`CONSOLEADV` 行）：`plan_pg=2 plan_mysql=2 plan_sqlite=2 plan_mssql=2`，对应内置样例树；真跑节点数以上表为准。
> MSSQL 驱动经 SHOWPLAN_ALL 回计划行（非 ShowPlanXML）；行计划由 `ParseSqlServerShowplanRows` 挂树，XML RelOp 口径由样例单测覆盖。取不到计划时返回显式原因与「估算计划原文」入口提示，不伪造计划树。

## 4. 真跑记录

### 4.1 远程三库 EXPLAIN 链路（CLI，`10.0.0.10`）

| 数据源 | 语句 | EXPLAIN 结果 |
| --- | --- | --- |
| PostgreSQL | `select * from demo_customer where id = 1` | Index Scan using `demo_customer_pkey`，cost=0.15..8.17 rows=1；JSON 解析 1 节点 |
| MySQL | `select * from demo_orders where id = 1` | const 访问 PRIMARY，rows=1 filtered=100；JSON 解析 2 节点 |
| SQL Server | `select * from demo_orders where id = 1` | Clustered Index Seek 主键，EstimateRows=1，TotalSubtreeCost=0.0032831；行计划解析 2 节点 |

### 4.2 SQLite 本地临时副本（CLI，样例库 `datasurf-demo.db`）

| 环节 | 语句 / 动作 | 结果 |
| --- | --- | --- |
| 探活 | `ping --provider sqlite` | `PING=OK provider=sqlite` |
| 查询 | `select id,name,city from customers limit 5` | 5 行（林晓彤/成都 …），13.8 ms |
| 计划 | `explain select id,name from customers where id = 1` | 1 行 QP：`SEARCH customers USING INTEGER PRIMARY KEY (rowid=?)`，6.9 ms |
| 参数化 | `select id,name from customers where id = :id`，参数 `id=1` | 1 行 `1 | 林晓彤`，11.7 ms |
| 事务提交读回 | 插入 991 → commit → 读回 | 1 行 `991 | TX_COMMIT_PROBE` |
| 事务回滚读回 | 插入 992 → 失败回滚 → 读回 | 0 行，回滚生效 |

## 5. 点击路径（控制台高级能力闭环，9 步）

1. 启动 DataSurf（desktop 模式）。
2. 连接数据源：选已保存连接或新建；SQLite 走样例库文件。
3. 打开控制台：Console → 新查询页，编辑器就绪。
4. 执行：选中语句 → 执行；若语句含 `:name` / `@name` 占位符，先在参数面板填值 / 勾 NULL，确认后绑定执行。
5. 看计划：切到「执行计划」页签，或走 Explain Analyze / 估算计划原文；计划按方言解析成节点树（操作 / 对象 / 行数 / 代价 / 耗时）。
6. 开事务：事务菜单 → 开始事务；状态栏切「事务：进行中」；写语句后提交或回滚，状态随 `InTransaction` 刷新。
7. 历史：打开历史面板查看 SQL / 连接 / 耗时 / 行数 / 成败；关键字过滤；双击条目放回编辑器。
8. 对比：对两次执行结果打开比较窗，按仅左有 / 仅右有 / 值不同查看差异，可导出 CSV。
9. 格式化与重构：编辑器内格式化（关键字大写、缩进可配）；加 / 去别名、子查询提 CTE、（有列清单时）展开星号。

## 6. 未达标 / 阻塞项

| 项 | 状态 | 归属 / 接到哪一步 |
| --- | --- | --- |
| 跨方言计划树桌面面板接线 | Core 解析器（PG/MySQL JSON、SQLite QP、MSSQL 行/XML）已就位并由真跑 + 单测覆盖；`PlanView` 仍只渲染 PG JSON，跨方言树的面板渲染、折叠/缩放/高 DPI 接线未做 | **Schema 批次**：把 `PlanNode` 树接进 `PlanView`，复用现有全部展开/收起/复制/保存；本批次不碰 `Schema/**` |
| 结果对比颜色 + 图标 + 文字三重标识 | `ResultSetDiff` 行/列差异已就位；对比窗现仅文字标签，颜色块与图标列未接 | **Grid 批次**：在 `ResultCompareWindow` 行内补颜色 + 图标 + 文字三重标识；本批次边界未改 `Grid/**` |
| 历史「清空」「一键重跑」按钮 | 双击放回编辑器可用；落盘持久化已验证；面板内清空与一键重跑按钮未接 | **Workspace / Grid 批次**：接 `QueryHistoryStore.Clear` 与重跑入口 |
| 展开星号接表结构列清单 | 现无列清单时保留星号并提示；语义行数比对待接结构 | 依赖 Schema 列读取，随表结构批次 |
| 自动 / 手动事务显式切换开关 | 现以 `InTransaction` 状态回读，无独立开关控件 | 后续 UI 批次 |
| 深色主题、150% / 200% 缩放截图 | 本次仅浅色 100% 主窗与参数面板 | 待截图矩阵补跑 |

## 7. 格式与工具链备注

- 初次 `dotnet format DataSurf.slnx --verify-no-changes` 仅报新文件 `ENDOFLINE`：行尾标记需由 LF 替换为 `\r\n`；已将本批次新增文件统一为 CRLF（UTF-8 无 BOM），复核 `--verify-no-changes` 零诊断。
- `dotnet format` 不支持 `--nologo` 参数（该参数被忽略 / 报未知参数）；本次未跑自动改写，格式以 `.editorconfig` 与人工核对为准。

## 8. 改动文件

新增：

- `src/DataSurf.Core/Console/PlanModel.cs`
- `src/DataSurf.Core/Console/PlanTreeParser.cs`
- `src/DataSurf.Core/Console/SqlRefactor.cs`
- `src/DataSurf.Desktop/Shell/ConsoleAdvActions.cs`
- `src/DataSurf.Desktop/Shell/ConsoleAdvSelfCheck.cs`
- `tests/DataSurf.Core.Tests/Console/PlanTreeParserTests.cs`
- `tests/DataSurf.Core.Tests/Console/SqlRefactorTests.cs`
- `tests/DataSurf.Core.Tests/Console/ParameterPromptTests.cs`

修改：

- `src/DataSurf.Desktop/App.SelfChecks.Schema.cs`（挂 `DS_UI_CONSOLEADV=1` 自检调度）
- `docs/i18n-plan.md`（登记本批次待抽取文案键位，§8.1）

产物：

- `artifacts/ui-console/01-main-light-100.png`
- `artifacts/ui-console/02-parameter-dialog-light-100.png`
- `artifacts/ui-console/plans/plan-postgres.txt`、`plan-mysql.txt`、`plan-sqlserver.txt`、`plan-sqlite.txt`
- 本报告 `artifacts/ui-console/console-adv-report.md`
