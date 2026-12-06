# GRID-PERF 网格渲染性能 + MEM 遗留项收口报告

- 分支：`wt/gridperf`，base `main`
- 构建配置：Debug（net11.0，AOT 库分析开启，`TreatWarningsAsErrors`）
- 探针库：PostgreSQL 19.0 `10.0.0.10:54321 / datasurf_probe`
- 自检入口：`DS_UI_GRIDPERF=1`（随 `DS_UI_SHOT` 触发），20 轮内存冒烟走 `tools/run-ui-memory.ps1 -Rounds 20`

## 1. 滚动帧率测量

### 口径

- 探针表 `ds_mem_probe`（服务端 100000 行：id / label）；受 `MaxRows` 上限约束，网格实际加载 **20000 行**。
- 查询路径执行 `select id, label from ds_mem_probe order by id`，等待结果格就绪后记 `first_ms`。
- 程序化滚动 60 步（`GoToRow` 逐段定位 + `ScrollIntoView`），每步用 `Stopwatch` 计定位+滚动耗时；步后让出一帧（16ms）排空渲染，等待时间不计入帧耗时。
- 帧耗时排序取 P50 / P95；`fps = 1000 / 帧耗时(ms)`。逐帧数据见 `grid-perf-curve-light.csv` / `grid-perf-curve-dark.csv`。

### 实测结果

| 主题 | rows | fps_p50 | fps_p95 | p50 帧 ms | p95 帧 ms | scroll_ms | first_ms | 行容器 containers |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| light | 20000 | 366.4 | 256.1 | 2.73 | 3.91 | 185 | 1585 | 9 |
| dark | 20000 | 406.9 | 265.5 | 2.46 | 3.77 | 169 | 2558 | 9 |

### 前后对比

- 基线 `docs/perf-baseline.md` §5 渲染侧指标（首屏耗时 / 滚动帧率 / 掉帧定位）此前标注「待补」，**没有历史 fps 基线可对照**；本批为桌面自检首次实测。
- 对照 30fps 阈值（单帧 ≤33.3ms）：两主题 P50 / P95 帧耗时均远低于阈值，**未触发性能修复条件**，本批不做行对象重建 / 整表重绘 / 布局计算改造。
- 首帧（frame 1）light 14.7ms / dark 15.3ms，为初始定位+布局排空；稳定帧 ≤3.9ms。除首帧外无显著离群帧，未形成单调卡顿。

## 2. 虚拟化验证

- 断言口径：统计视觉树中实际物化的 `DataGridRow` 行容器数量（`RealizedRowContainers`）。
- 实测：加载 20000 行时，两主题 `containers=9`，即视口外行**未被实例化**；容器数 ≈ 可见行 + 回收缓冲，远小于已加载行数。
- 结论：DataGrid 行容器虚拟化生效；数据模型 `_rows` 仍持有本页全部 `DataRow`（20000），行对象未随视口重复创建。

## 3. MEM 遗留 5 项收口结论

| # | 遗留项 | 结论 | 落地位置 |
| --- | --- | --- | --- |
| 1 | 列布局字典无界增长 | **已收口**。`TableColumnStates` 改为有界 LRU，容量上限 256，超容量淘汰最久未访问记录；读写加锁。 | `Grid/Columns/TableColumnStates.cs` |
| 2 | 导出整表拼 StringBuilder / DataTable | **已收口（CSV 选项路径 + INSERT）**。新增 `ResultWriter.WriteCsv` / `WriteInsertStatements` 与 `CsvExportOptions.Write`，逐行流式写 `TextWriter`；文件落盘直接走流式，不在内存拼整串。原字符串重载保留给 CLI / 剪贴板，字面量口径不变（Core 391 全过）。 | `Core/Export/ResultWriter.cs`、`Grid/Export/CsvExportOptions.cs`、`Shell/ShellWindow.Results.cs` |
| 3 | LOB / BLOB 按需分块读取 | **部分收口，Provider 读取侧遗留**。展示层 byte[] 单元格文本已截断为前 8 字节十六进制；全文经「查看大对象」分块查看（`LargeObjectWindow` 64KB 分块）。Provider 读取侧随页整体物化大字段未改：reader 在页读完即关闭，延迟取值需要引入延迟单元格模型并改造全部 provider，留作后续专项。 | 展示层现状；`Schema/Windows/LargeObjectWindow.cs` |
| 4 | 页签关闭事件残留订阅 | **已收口**。`ResultGridView.Release()` 解绑 `CellEditEnding` / `LoadingRow` / 菜单 `Opened` / 路由手势（DoubleTapped / PointerPressed / KeyDown）/ 行态焦点选中事件，并移除已物化行上的 `PropertyChanged` / 指针 / 树附加订阅；`TableDocument.Release()` 调用。 | `Grid/View/ResultGridView.Release.cs`、`Grid/View/ResultGridView.RowState.cs`、`Schema/Editor/Table/TableDocument.cs` |
| 5 | ImportWindow 关闭未取消在飞导入 | **已收口**。窗口 `Closed` 回调 `Cancel()` + `Dispose()` 导入令牌，释放飞导入任务。 | `Schema/Ddl/ImportWindow.cs` |

## 4. 大结果集上限可配（MaxRows）

- `UiSettings.ResultRowLimit`：默认 20000，读取时夹取 `[50, 1_000_000]`，随设置 JSON 持久化。
- 启动时同步到 `Abstractions.ProviderLimits.ResultRowLimit`；`RelationalSession.MaxRows` 改读该值（Postgres / SqlServer / MySql / Sqlite 四个 provider 均继承）。
- 超限结果 `Truncated=true`，状态栏标「已截断」；未新增设置页控件，设置页布局由 i18n3 批次负责。
- 字段读写闭环：设置落盘 `resultRowLimit`，加载回填夹取；旧配置缺字段回落默认 20000。

## 5. 内存冒烟（20 轮）

命令：`tools/run-ui-memory.ps1 -Rounds 20 -OutDir artifacts/grid-perf/memory-20`

| 口径 | 本批实测 | 基线（main 20 轮） | 判定 |
| --- | ---: | ---: | --- |
| total 轮次 | 20 | 20 | — |
| growth（MB，末轮-首轮托管堆） | **0.035** | 0.159 | 未退化（近零增长，无累积） |
| monotonic（托管堆单调不降） | 0 | 0 | 未退化 |
| released（文档/网格/结果集弱引用全释放） | **1**（alive=0） | 1 | 未退化 |
| docAlive / gridAlive / resultAlive | 0 / 0 / 0 | — | 每轮关闭即不可达 |
| 中位堆偏差（medianDeviation，字节） | 31316 | — | 轮次间抖动在 LOH 常态区间 |

明细：`memory-20/memory-result.txt`、`memory-20/memory-curve.csv`。

## 6. 构建 / 测试 / format 门禁

- `dotnet build DataSurf.slnx -c Debug`：**0 警告 0 错误**。
- `dotnet test`：**705 通过 / 0 失败**（Sql.Structure 62、SqlServer 15、MySql 17、Contract 37、Core 391、Ui 176、Architecture 7），与最新 main 基线一致，无减少。
- `dotnet format whitespace --verify-no-changes`：本批改动文件干净（exit 0）。
- 备注：main 既有两个文件（`Editors/EditorPairRenderer.cs`、`Shell/ShellWindow.EditorPair.cs`，#34 带入）存在 IDE0005 冗余 using，属上游遗留，本批未改动、未顺手修。

## 7. 产物清单

| 文件 | 说明 |
| --- | --- |
| `perf-grid-light.png` | 浅色主题滚动中段截图 |
| `perf-grid-dark.png` | 深色主题滚动中段截图 |
| `grid-perf-curve-light.csv` | 浅色 60 帧逐帧耗时（frame,target_row,ms） |
| `grid-perf-curve-dark.csv` | 深色 60 帧逐帧耗时 |
| `grid-perf-result-light.txt` / `grid-perf-result-dark.txt` | 两主题 `GRIDPERF` 汇总行 |
| `memory-20/` | 20 轮内存冒烟明细与曲线 |

## 8. 不做项 / 遗留

1. **Provider 侧 LOB 延迟分块读取**：需要延迟单元格模型（reader 关闭后仍可取块）并改造四个 provider，本批边界内未做；展示截断 + 分块预览已就位。
2. **JSON 导出流式**：JSON 为快照小结果集路径，仍整串序列化，未改。
3. **设置页上限控件**：本批只加数据字段与读取，设置页布局归 i18n3 批次。
4. **10 万行全量网格渲染**：仍受 `MaxRows` 上限约束（默认 20000）；10 万行真实渲染未覆盖。
5. **Release / AOT 帧率复测**：当前 fps 为 Debug 无头自检口径；Release / AOT 数值待具备工具链环境补采。
6. 测量为隐藏窗口无头口径，真机缩放（150% / 200%）与显示器实测帧率未目检。
