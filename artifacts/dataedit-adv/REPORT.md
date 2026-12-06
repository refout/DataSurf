# DATAEDIT-ADV 数据编辑高级 — 交付报告

- 分支：`wt/dataedit-adv`（worktree `C:\ds-wt-dataedit-adv`）
- PR base：`main`（remote `https://github.com/refout/DataSurf.git`）
- 基线：开分支时 `git fetch origin` 确认 GRID-PERF（#29）与 Grid 目录拆分（#30）已并入 main；`Schema/**`、`Connections/**` 未触碰。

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

## 逐项实现

### 1. 值编辑器（Grid/Editing、Grid/View 接线）
- 布尔：三态下拉 `true / false / NULL`（既有，保留）。
- 日期：`CalendarDatePicker`（既有，保留）。
- 文本/数值：文本框，按列类型 `ValueRules.Validate` 实时标红提示。
- NULL / 空串显式按钮：编辑器顶部 `NULL`（写回 SQL NULL）、`空串`（写回 `''`）。
- 二进制：显示字节数；`另存为…` 走系统保存对话框把原始 `byte[]` 落盘。
- 长文本弹层：`CellTextWindow` 表达式/多行模式；`Ctrl+Enter` 提交写回，`Esc` 关闭不写回。

### 2. 批量修改
- 作用域：多选行时只取选中行；无显式多选时覆盖全部可见行（与聚合条默认口径一致）。
- 四种口径：置 NULL / 置同值 / 递增填充（首行数值 + 步长逐行，非数值行跳过）/ 从源列复制到目标列。
- 改动先落 `Pending` 待提交集合，不直接执行 DML；DML 预览与提交复用既有 `UpdatePlanner` 参数化 UPDATE 链路（`ShellWindow.ResultEdit.Dml.cs`）。

### 3. 转置视图
- 网格内开关：原列名成为首列（固定表头 `column`），原每一行成为转置后的一列；再点还原原始视图。
- 转置模型走同一套 `DataGrid`，排序与导出沿用现有链路。
- 性能实测：10 列 × 1000 行纯算法转置 0.5 ms（`TransposeMatrix`，离线 Stopwatch）。

### 4. 聚合条
- 计数 / 非空 / 去重 / 求和 / 均值 / 最小 / 最大；均值分母只计非空且可解析的数值，NULL 与非数值不计入。
- 随选区变化；无多选时统计全部可见行。自检样本：`count=5 nonnull=5 sum=15 avg=3 min=1 max=5`。

### 5. 库间复制表数据
- 列名映射：按列名忽略大小写匹配；目标表无同名列标 `Incompatible` 跳过；文本↔非文本、跨类型给 `WarnConvert` 告警。
- 分批插入：固定 500 行/批，参数化 INSERT，不拼字面量；执行器在目标会话上开显式事务，任一失败回滚整批，进度经 `IProgress` 回调。
- 计划实测：1001 行 → 3 批（500 / 500 / 1），1 列无同名目标被跳过。

### 6. 导出
- CSV（RFC 4180 转义）、JSON（保留类型、列元数据）、XLSX（手写最小 OpenXML zip，数字/布尔/日期保留类型，首行加粗冻结 + 自动筛选）。
- 三格式自检均落盘并校验：CSV 表头匹配、JSON 可被 `JsonDocument` 解析、XLSX 为合法 zip（≥5 个 OOXML 条目）。

## 测试基线（本批改后）

| 测试工程 | 结果 |
| --- | --- |
| DataSurf.Core.Tests | 397 通过 / 0 失败（含本批新增 17 例：转置 4、聚合 4、批量计划 5、跨库计划 4） |
| DataSurf.Ui.Tests | 157 通过 / 0 失败 |
| DataSurf.Architecture.Tests | 7 通过 / 0 失败（单文件 ≤1000 行、目录 ≤20 个 .cs 守卫通过） |
| DataSurf.ContractTests | 30 通过 / 0 失败 |
| DataSurf.Sql.Structure.Tests | 44 通过 / 0 失败 |
| Providers.MySql.Tests | 11 通过 / 0 失败 |
| Providers.SqlServer.Tests | 10 通过 / 0 失败 |

解决方案编译：0 警告 / 0 错误。

## 导出文件（离线自检落盘）

目录：`artifacts/dataedit-adv/export/`

| 文件 | 大小 | 校验 |
| --- | --- | --- |
| `dataedit-sample.csv` | 184 B | 表头 `id,name,active,born,payload`，空串/NULL/十六进制二进制正确 |
| `dataedit-sample.json` | 854 B | `JsonDocument` 解析通过，rows=5 |
| `dataedit-sample.xlsx` | 2861 B | zip 魔数 `PK`，OOXML 条目 ≥5，可被表格程序打开 |

## 截图清单

目录：`artifacts/dataedit-adv/shots/`（1280×800，深色主题）

| 文件 | 内容 |
| --- | --- |
| `dataedit-0-normal.png` | 原始结果网格（含 NULL、空串、布尔、日期、二进制） |
| `dataedit-1-transpose.png` | 转置视图（首列 `column`，`row 1..N` 列表头） |
| `dataedit-2-bulk.png` | 批量置值后待提交状态 |
| `dataedit-3-aggregate.png` | 选区聚合状态 |
| `root.png` | 主窗整体回渲 |

## 未做项与理由

1. **四库互搬一轮的真实读写回查未执行**：仓库与本机只登记了 PostgreSQL 探针（`10.0.0.10:54321 / datasurf_probe`，TCP 可达）；MySQL、SQL Server、SQLite 的连接凭据/DSN 未配置，无法打开目标会话做真插入 + 抽样校验。本批跨库复制只到「计划 + 执行器事务/分批/进度」层面，在线四向搬数据留待凭据齐备后补证据。
2. **跨库复制目标连接/表选择对话框 UI 未接线**：执行器与计划已就绪，但目标会话下拉、目标表选择、映射兼容警告的人工确认弹窗本轮未做；现有选区/表上下文沿用外壳既有能力。
3. **导出流式化未改**：CSV/JSON/XLSX 现状仍是内存承载；流式写出属于 GRID-PERF 正在改的导出路径，本批不重叠改动，待其合并后按新路径 rebase 对接。
4. **浅色主题截图缺失**：应用启动主题固定深色，本轮未跑浅色 appearance 分支；截图均为深色。
5. **值编辑器打开态弹窗截图未单独采集**：离线自检未触发单元格进入编辑态，编辑器控件由编译与分类口径保证，未留打开态特写。

## 边界遵守

- 未改 `Schema/**`、`Connections/**`、`Shell/SettingsWindow*`。
- 新增 Core 纯逻辑置于 `Core/Editing`、`Core/Results`；桌面接线置于 `Grid/Editing/**`、`Grid/Actions/**`、`Grid/SelfChecks/**`。
- 自检钩子仅在 `App.SelfChecks.Schema.cs` 追加本批自己的块，未改动既有自检逻辑。
