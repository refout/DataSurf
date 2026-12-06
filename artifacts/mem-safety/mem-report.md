# MEM-SAFE 内存冒烟与泄漏守卫报告

## 1. 本次运行结论

- 入口命令：`pwsh tools/run-ui-memory.ps1`（等价环境变量 `DS_UI_MEMORY=1 DS_UI_SHOT=1 DS_PROVIDER=postgres DS_CONN=<探针串>`）。
- 探针：PG `10.0.0.10:54321 / datasurf_probe`，表 `ds_mem_probe`（`id int pk, label varchar(64)`，100,000 行，`generate_series` 批量灌入）。
- 轮次：20 轮；每轮 打开表 → 滚动到中段 → 本地排序 → 本地筛选 → 清空筛选/排序 → 关闭页签。

```
MEMORY released=1 alive=0 aliveDocs=0 aliveGrids=0 aliveResults=0
MEMORY total=20 growth=0.159 MB monotonic=0
MEMORY first=59991568 last=60158232 median=59970368 medianDeviation=-21200
MEMORY cache count=46 capacity=256 hits=460 misses=46 evictions=0
```

| 指标 | 数值 | 判定 |
| --- | --- | --- |
| 首轮托管堆 | 59,991,568 B（57.21 MiB） | — |
| 末轮托管堆 | 60,158,232 B（57.37 MiB） | — |
| 首末差（增长口径） | +166,664 B（+0.159 MiB） | 通过：无持续增长 |
| 中位值 | 59,970,368 B（57.19 MiB） | — |
| 中位偏差（中位 − 首轮） | −21,200 B（−0.020 MiB） | 锯齿波动，非单调上涨 |
| LOH（第 4 代） | 44,806,248 B，20 轮持平 | 通过：LOH 不增长 |
| 单调上涨 `monotonic` | 0（存在回落轮次） | 通过 |
| 关闭释放 `released` | 1（文档/网格/结果集弱引用全部不可达） | 通过 |

> 口径：`managed=GC.GetTotalMemory(true)`；`loh=GC.GetGCMemoryInfo().GenerationInfo[3].SizeAfterBytes`（代序 Gen0/Gen1/Gen2/LOH）。中位偏差为中位值减首轮值，反映 GC 堆锯齿中枢；增长判定以首末差为准。

## 2. 产物路径

- 汇总：`artifacts/ui-memory/20261207-0155/memory-result.txt`
- 20 轮曲线 CSV：`artifacts/ui-memory/20261207-0155/memory-curve.csv`（`round,managed,loh,docAlive`）
- 桌面日志：`artifacts/ui-memory/20261207-0155/desktop-stdout.log`、`desktop-stderr.log`、`final-shell.png`

## 3. 关闭释放断言

每轮关闭页签后等待一轮 UI 调度排空挂起回调，再 `GC.Collect()` → `WaitForPendingFinalizers()` → `GC.Collect()`，分别对文档、网格、结果集持弱引用：

- 20 轮 `docAlive=0`、`gridAlive=0`、`resultAlive=0`；
- 全量关闭后复核：`aliveDocs=0 aliveGrids=0 aliveResults=0`，`released=1`。

断言排除了驱动侧干扰：捕获弱引用后立即把 Runner 局部引用置空，状态机槽位不会把当轮对象误保持住。

## 4. 资源释放审计

范围：`Grid/`、`Shell/`、`Connections/`、`Schema/`、Provider 公共层。连接 / 命令 / DataReader / 流 / 定时器 / 事件订阅逐项核对。

| 项 | 现状 | 处置 |
| --- | --- | --- |
| Provider 连接 | `RelationalSession.DisposeAsync` 释放连接；重连 / 断开会话走 `DisposeAsync` | 已核对，无需改 |
| Provider 命令 / Reader / 事务 | 各工厂 `ExecuteReader/Scalar/NonQuery` 均 `await using` 命令与 Reader；事务 `await using` | 已核对，无需改 |
| 表数据页在飞读取 | `TableDocument._loadCts`、`_countCancel` 原先只取消不释放，关闭页签后异步续体可能短暂挂住文档 | **本次修复**：新增 `Release()`，取消并释放两个 CTS、清结果集 / 历史 / 排序状态；`CloseDocument` 关闭表页签时调用 |
| 执行取消令牌 | `ShellWindow._execution` 在执行 finally 释放；超时令牌局部 `using` | 已核对，无需改 |
| Shell 定时器 | `_recoveryTimer` 关窗时 `Stop`；`_outlineTimer`、`_checkTimer` 为一次性 Tick 自停；`_toastTimer` 重赋值前释放旧实例 | 已核对，无需改 |
| 短生命周期窗口定时器 | `ApprovalWindow` 关闭走 `Finish(false)` 停表；`StatusWindow.Closed` 停表；`SqlInlineEditor._diagnosticTimer` 一次性 Tick 自停 | 已核对，无需改 |
| 导入取消令牌 | `ImportWindow._running` 在 finally 释放；中途关窗由后台任务结束后回收 | 观察项：可在 `Closed` 回调里补一次 `Cancel()`，随 Schema 批次处理 |
| 事件订阅 | Shell→文档、文档→网格为实例方法 / 闭包委托；关闭后文档与网格同批回收（弱引用断言通过） | 已核对；显式解绑作为可选加固，列入待办 |
| 流 / 文件 | 导出与写文件 `await using StreamWriter`；LOB 预览 `MemoryStream` 局部 `using`；`CellFileLoader.Http` 静态复用 | 已核对，无需改 |

## 5. 缓存上限

| 缓存 | 容量策略 | 命中统计（本次运行） |
| --- | --- | --- |
| 图标元数据（语义名 → 字形枚举） | **本次新增**有界 LRU `BoundedResourceCache`，容量 256，超容量淘汰最久未用；控件实例受 Avalonia 视觉树归属约束，不进缓存 | count=46 / capacity=256，hits=460，misses=46，evictions=0 |
| 调色板画刷 | 静态单例，键集固定 | 不增长 |
| Provider 品牌图标 | 静态字典，键集等于品牌数 | 不增长 |
| 导航历史 `NavigationHistory` | 固定上限 100 条，超量淘汰最旧 | 已核对 |
| 跨窗口对象历史 | 复用 `NavigationHistory` 上限 100 | 已核对 |

## 6. BLOB / 导出按需与流式核查

- **结果集大字段**：Reader 按已加载页读取单元格值，分页有 `MaxRows` / 页大小上限；未加载页不预取。LOB 单元格值在所在页读出时物化进行数组。
- **显式文件 / URL 装载**：`CellFileLoader` 只在用户主动装载时读文件 / 下载，带大小上限；`MemoryStream` 局部释放。
- **LOB 预览**：`LargeObjectWindow` 按 `ChunkSize` 分块切片渲染，不一次性拼全串。
- **导出**：`ResultWriter.ToCsv / ToInsertStatements` 当前在内存拼整串，落盘由 `StreamWriter` 流式写出；整串拼装仍是内存峰值点。

## 7. 待办（不在本 PR 抢改）

边界约定：`Grid/` 正被网格三缺陷批次修改，下列需要写 Grid / Core 的项先记录，待网格批次合并后再修。

1. `TableColumnStates.Layouts` 静态字典按「连接+表名」无限追加，缺容量上限与淘汰（`Grid/`）。
2. 导出整串 `StringBuilder` 改为逐行流式写（`Core/ResultWriter` + `Grid/ResultGridView.Export.cs`），百万行导出内存平稳。
3. Provider 读取侧 LOB/CLOB 按需分块：大字段不随所在页整体物化，改为点击 / 预览时按块取（Provider + 网格展示层）。
4. 文档 / 网格事件在关闭时显式解绑（当前靠同批回收，弱引用断言已通过；解绑是可选加固）。
5. `ImportWindow` 关闭回调补 `Cancel()` 并释放令牌（Schema 批次）。

## 8. 门禁

- `dotnet build`：0 警告 0 错误。
- `dotnet format --verify-no-changes`：本批改动文件通过；`Shell/SettingsWindow.Appearance.cs` 存在一处上游遗留的未使用 using（IDE0005），属 P4-1 占用文件，本批未改。
- `dotnet test`：584 通过 / 0 失败。
- 本自检门禁：`monotonic=1` 或 `released=0` 即判失败，退出码非 0。
