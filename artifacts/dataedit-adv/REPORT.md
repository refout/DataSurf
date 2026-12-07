# DATAEDIT-ADV 数据编辑高级 — 交付报告（补证轮）

- 分支：`wt/dataedit-adv`（worktree `C:\ds-wt-dataedit-adv`），PR base `main`
- 远端：`https://github.com/refout/DataSurf.git`
- 基线：已 rebase 到 main 顶端（含 GRID-PERF #35、KEYMAP-HELP #36、本批首版 #38）；`Schema/**`、`Connections/**`、`Shell/SettingsWindow*` 未触碰。

## 自检输出（离线）

```
DATAEDIT value_null=1 date=1 bool=1 bulk_=1 transpose=1 aggregate=1 copy_rows=1001 export_csv=1/json=1/xlsx=1 checked=11
```

明细：

```
editor_null=1 date=1 bool=1 binary=1
bulk changes null=5 value=5 incr=5 copy=5
transpose 5x6 header=column restored=5x5
aggregate count=5 nonnull=5 sum=15 avg=3 min=1 max=5
transpose perf 10x1000 matrix=10x1001 headers=1001 ms=0.5
copy plan rows=1001 batches=3 last=1 skipped=1 warned=0
export csv=184B json=854B xlsx=2861B
```

## 四库互搬（在线真改真读回）

探针连接（四段均 TCP 可达并打通）：

- PostgreSQL：`Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe`
- MySQL：`Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe`
- SQL Server：`Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional`
- SQLite：本地临时文件 `Data Source=<temp>/datasurf-repl-probe.db`

每方向搬 1000 行，执行后回查目标表行数 + 抽样 5 行逐列归一化比对（`REPL ` 原始日志见 `repl-dark.log`）：

```
REPL pg->mysql rows=1000 sample_match=5/5 skipped=[] ok=1
REPL mysql->mssql rows=1000 sample_match=5/5 skipped=[] ok=1
REPL mssql->sqlite rows=1000 sample_match=5/5 skipped=[] ok=1
REPL sqlite->pg rows=1000 sample_match=5/5 skipped=[] ok=1
```

- 跳过列清单：四方向均为空（`skipped=[]`），无类型不兼容需要跳过的列。
- 种子表统一用可移植文本口径（id bigint，name/active/born/payload 全 text；active 存 `true`/`false`，born 存 `yyyy-MM-dd HH:mm:ss` 串），避免布尔/日期/二进制在四库往返归一化失配。
- SQL Server 单语句参数上限 2100：批次大小按方言回退（MSSQL `min(500, 2000/列数)`），其余方言 500 行/批。

## DATAEDIT-FIX 缺陷修复（D6 / D7 / D8）

静态审出三处缺陷，本轮在同一分支续做；Core 纯逻辑 + 对话框接线 + 在线真跑回查。

### D6 源侧 SQL 不带 schema 限定

- 原缺陷：`TableCopyReplication` 源表读取、`ReadCountAsync`、`ReadSampleAsync` 只拼表名，非默认 schema / 另一 database 下解析错对象。
- 修复点（`Core/Editing/TableCopyReplication.cs`）：
  - 源读 SQL 改为 `UpdatePlanner.Qualified(sourceContainer, sourceTable, sourceDialect)`（第 60–61 行）；行数回查与抽样读取同样带容器 + 方言限定（第 228–229、247–248 行）。
  - 容器定位 `ResolveContainerAsync`（第 142 行）：先按方言默认容器取列，取不到再逐容器扫描对象名，避免被猜成 `public` / 当前库。
  - 容器取源会话自身解析结果，不猜 `public`。
- 在线实测（非默认 schema / 另一 database 各一轮，20 行，抽样 5/5）：

```
D6 pg(probe2)->mysql rows=20 sample=5/5 skipped=[] ok=1
D6 mssql(probe2)->sqlite rows=20 sample=5/5 skipped=[] ok=1
D6 mysql(datasurf_probe2)->pg rows=20 sample=5/5 skipped=[] ok=1
```

### D7 默认容器缺 `dbo`

- 原缺陷：默认容器只找 `public` / `main` / 第一个非空，SQL Server 解析不到 `dbo`。
- 修复点：纯函数 `ResolveDefaultContainer`（第 191 行）按方言给首选——PG→`public`、MySQL→会话当前 database（`IDbSession.CurrentContainer`，`RelationalSession` 用 `_connection.Database` 实现）、SQL Server→`dbo`、SQLite→`main`；首选缺失退回第一个非空容器。
- 在线实测：

```
D7 mssql_default_container=dbo ok=1
```

### D8 静默清空目标表

- 原缺陷：插入前无条件 `delete from <target>`，对话框无任何提示。
- 修复点：
  - `ReplicateAsync` 追加 `bool truncateTarget = false`（第 46 行），仅 `true` 才发 DELETE（第 80–85 行）；`false` 时原有行保留、新行追加。
  - 对话框 `CopyTableWindow`：「目标表已有数据：中止：保留原有行（默认）/ 清空后写入」单选；选清空时按钮文案变为「开始复制（先清空目标表）」并标红（`Palette.Error`），经 `ConfirmWindow.ShowAsync` 二次确认后才执行；取消则保留目标表不动。
- 在线实测（目标预置 3 行，源取 10 行）：

```
D8 non-truncate target=13 expect=13 ok=1
D8 truncate target=10 expect=10 ok=1
```

不清空口径：原有 3 行保留 + 追加 10 行 = 13；清空口径：先删后写，严格等于源行数 10。

### 本轮新增单测

`tests/DataSurf.Core.Tests/TableCopyReplicationTests.cs`，共 8 条：

- 限定表名 SQL 文本断言（PG 双引号 `schema.table`）。
- 四方言默认容器解析（PG `public` / MySQL 当前库 / MSSQL `dbo` / SQLite `main`）+ 首选缺失回退。
- `truncate=false` 不发 DELETE 且保留原行；`truncate=true` 发 DELETE 且行数等于源行数。

## 逐项实现

### 1. 值编辑器（Grid/Editing、Grid/Actions 接线）
- 布尔：三态下拉 `true / false / NULL`。
- 日期：`CalendarDatePicker`。
- 文本/数值：文本框，按列类型 `ValueRules.Validate` 实时标红提示。
- NULL / 空串显式按钮：编辑器顶部 `NULL`（写回 SQL NULL）、`空串`（写回 `''`）。
- 二进制：显示字节数；`另存为…` 走系统保存对话框把原始 `byte[]` 落盘。
- 长文本弹层：`CellTextWindow` 多行模式；`Ctrl+Enter` 提交写回，`Esc` 关闭不写回。

### 2. 批量修改
- 作用域：多选行时只取选中行；无显式多选时覆盖全部可见行（与聚合条默认口径一致）。
- 四种口径：置 NULL / 置同值 / 递增填充（首行数值 + 步长逐行，非数值行跳过）/ 从源列复制到目标列。
- 改动先落 `Pending` 待提交集合，不直接执行 DML；DML 预览与提交复用既有 `UpdatePlanner` 参数化 UPDATE 链路。

### 3. 转置视图
- 网格内开关：原列名成为首列（固定表头 `column`），原每一行成为转置后的一列；再点还原原始视图。
- 转置模型走同一套结果网格，排序与导出沿用现有链路。
- 性能实测：10 列 × 1000 行纯算法转置 0.5 ms（`TransposeMatrix`，离线 Stopwatch）。

### 4. 聚合条
- 计数 / 非空 / 求和 / 均值 / 最小 / 最大；均值分母只计非空且可解析的数值，NULL 与非数值不计入。
- 随选区变化；无多选时统计全部可见行。自检样本：`count=5 nonnull=5 sum=15 avg=3 min=1 max=5`。

### 5. 库间复制表数据（对话框已接线）
- 对话框 `CopyTableWindow`（`Grid/Actions`）：
  - 目标连接下拉（四个探针预设，代码构造 `ComboBoxItem` + Tag，不走反射绑定）。
  - 目标表选择 + 「目标表不存在时新建同名表」勾选。
  - 列映射表：每行可取消勾选；兼容徽章（兼容 / 需转换 / 不兼容）+ 告警文案。
  - 不兼容列的「跳过 / 强制」单选；强制语义落到 `ColumnMapping.Force=true`，不兼容列也进 INSERT 计划。
  - 进度条回传批次进度；完成摘要显示目标行数、抽样匹配比与跳过列。
- 列名映射按列名忽略大小写匹配；目标表无同名列标 `Incompatible` 跳过；文本↔非文本、跨类型给 `WarnConvert` 告警。
- 分批插入：参数化 INSERT，不拼字面量；目标会话开显式事务，任一失败回滚整批；进度经 `IProgress` 回调。
- 计划实测：1001 行 → 3 批（500 / 500 / 1），1 列无同名目标被跳过。

### 6. 导出
- CSV（RFC 4180 转义）、JSON（保留类型、列元数据）、XLSX（手写最小 OpenXML zip，数字/布尔/日期保留类型，首行加粗冻结 + 自动筛选）。
- 三格式自检均落盘并校验：CSV 表头匹配、JSON 可被 `JsonDocument` 解析、XLSX 为合法 zip（≥5 个 OOXML 条目）。
- 导出路径已对接 GRID-PERF #35 合并后的流式写出改动。

## 测试基线（本批改后，rebase 到 main 顶端重跑）

| 测试工程 | 结果 |
| --- | --- |
| DataSurf.Core.Tests | 416 通过 / 0 失败（含本轮新增 8 条） |
| DataSurf.Ui.Tests | 188 通过 / 0 失败 |
| DataSurf.Architecture.Tests | 7 通过 / 0 失败（单文件 ≤1000 行、目录 ≤20 个 .cs 守卫通过） |
| DataSurf.ContractTests | 37 通过 / 0 失败 |
| DataSurf.Sql.Structure.Tests | 62 通过 / 0 失败 |
| Providers.MySql.Tests | 17 通过 / 0 失败 |
| Providers.SqlServer.Tests | 15 通过 / 0 失败 |

合计 742 通过 / 0 失败。解决方案编译：0 警告 / 0 错误。

## 导出文件（离线自检落盘）

目录：`artifacts/dataedit-adv/export/`

| 文件 | 大小 | 校验 |
| --- | --- | --- |
| `dataedit-sample.csv` | 184 B | 表头 `id,name,active,born,payload`，空串/NULL/十六进制二进制正确 |
| `dataedit-sample.json` | 854 B | `JsonDocument` 解析通过，rows=5 |
| `dataedit-sample.xlsx` | 2861 B | zip 魔数 `PK`，OOXML 条目 ≥5，可被表格程序打开 |

## 截图清单

深色：`artifacts/dataedit-adv/shots-dark/`（1280×800，对话框 820×620）；浅色：`artifacts/dataedit-adv/shots-light/`（同尺寸，`DS_THEME=light` 跑一遍）。

| 文件 | 内容 | 深色 | 浅色 |
| --- | --- | --- | --- |
| `dataedit-0-normal.png` | 原始结果网格（含 NULL、空串、布尔、日期、二进制） | ✓ | ✓ |
| `dataedit-1-transpose.png` | 转置视图（首列 `column`，`row 1..N` 列表头） | ✓ | ✓ |
| `dataedit-2-bulk.png` | 批量置值后待提交状态 | ✓ | ✓ |
| `dataedit-3-aggregate.png` | 选区聚合状态 | ✓ | ✓ |
| `dataedit-4-copy.png` | 跨库复制对话框（默认「中止：保留原有行」，按钮常态） | ✓ | ✓ |
| `dataedit-5-copy-truncate.png` | 选「清空后写入」：按钮文案变红「开始复制（先清空目标表）」 | ✓ | ✓ |

合计 12 张（深浅各 6）。

## 未做项与理由

1. **「强制」写入在真实不兼容类型上未做在线端到端验证**：本轮在线种子表全部为可移植文本类型，映射列均 `Compatible`，没有触发 `Incompatible` 列；`Force=true` 的计划分支由 `TableCopyPlanner` 单测覆盖，真实异构类型强写留待后续专项。
2. **值编辑器打开态弹窗特写未单独采集**：离线自检未触发单元格进入编辑态，编辑器控件由编译与分类口径保证，未留打开态特写。
3. **对话框「开始复制」按钮的在线端到端点击未在无人值守自检里跑**：复制编排链路（打开目标连接 → 分批插入 → 回查行数/抽样）由 `RunReplicationAsync` 在线四方向自检覆盖；对话框按钮调用同一 `ReplicateAsync` 入口，进度与摘要回写已接线。

## 边界遵守

- 未改 `Schema/**`、`Connections/**`、`Shell/SettingsWindow*`。
- 新增 Core 纯逻辑置于 `Core/Editing`、`Core/Results`；桌面接线置于 `Grid/Editing/**`、`Grid/Actions/**`、`Grid/SelfChecks/**`。
- 自检钩子仅在 `App.SelfChecks.Schema.cs` 追加本批自己的块，未改动既有自检逻辑。
