# 性能与交付基线（PERF）

后续 PR 改动性能相关代码时，对照本页阈值报警；换机器或升级 SDK 后需重采并刷新本页。

## 1. 采集环境

| 项 | 值 |
| --- | --- |
| 采集时间 | 2026-12-07 |
| 机器 | AMD Ryzen 5 6600H（6 核 12 线程），15.2 GB RAM，SSD |
| 系统 | Windows 11 专业版 |
| SDK | .NET 11.0.100 |
| 构建配置 | 桌面测量为 **Debug**；打包产物为 Release win-x64 |
| 探针库 | PostgreSQL 19.0，`10.0.0.10:54321 / datasurf_probe` |
| 测量命令 | `DataSurf.exe cli perf --provider postgres --conn "<连接串>"` |

## 2. 冷启动（进程启动 → 主窗 Opened）

口径：`Process.StartTime` 到主窗 `Opened`（首次布局完成），每轮独立进程，3 次取中位数。

| 轮次 | cold_start_ms |
| ---: | ---: |
| 1 | 2122.6 |
| 2 | 2996.8 |
| 3 | 4015.9 |
| **中位数** | **2996.8** |

Debug 下抖动较大（JIT、安全软件扫描）；Release / AOT 数值待补。

## 3. 10 万行结果集（数据侧）

探针表 `ds_perf_100k`（100000 行：id / label / amount / created_at）。

> 口径限制：provider 会话 `MaxRows = 20_000`（`RelationalSession`），全量查询最多返回 20000 行；
> 服务端 100000 行已落库，网格内 10 万行真实渲染未在本批 exercise。

| 指标 | 轮 1 | 轮 2 | 轮 3 | **中位数** | 阈值 |
| --- | ---: | ---: | ---: | ---: | ---: |
| `rows`（服务端行数） | 100000 | 100000 | 100000 | 100000 | — |
| `returned`（实际返回行数） | 20000 | 20000 | 20000 | 20000 | — |
| `first_ms` / `fetch_ms`（全量拉取到本地） | 940.6 | 740.7 | 713.6 | **740.7** | ≤ 1200 |
| `sort_ms`（`order by amount desc limit 1000`） | 60.6 | 51.0 | 52.0 | **52.0** | ≤ 100 |
| `filter_ms`（`amount between 1 and 5000` limit 1000） | 52.2 | 49.9 | 51.6 | **51.6** | ≤ 100 |

### 连接复用稳定性

同一个会话内连续 10 次 `select 1`（复用同一条已打开连接，不重建连接）：

| 轮次 | min ms | median ms | max ms |
| --- | ---: | ---: | ---: |
| 1 | 4.3 | 5.3 | 6.8 |
| 2 | 3.8 | 5.1 | 7.9 |
| 3 | 3.4 | 4.7 | 20.6 |

阈值：median ≤ 10 ms，max ≤ 30 ms。第 3 轮 max 20.6 为单次抖动，未越限。

### 连接池结论

- 现状：**每个会话一条持久化 `DbConnection`**，命令复用该连接；查询不每次新建连接。
- 跨会话没有应用层连接池；重新开会话走 provider 默认池化（Npgsql 连接串默认 pooling）。
- 10 次连续查询中位数约 5 ms、无重建连接开销，当前单会话复用口径满足要求；**本批未改池化代码**。跨会话池化留作后续优化项。

## 4. 安装包（Windows 单文件自包含）

打包脚本：`tools/pack-windows.ps1`（`-c Release -r win-x64 -p:PublishSingleFile=true --self-contained true`）。

| 产物 | 体积 |
| --- | ---: |
| 发布目录合计（23 文件） | 239.42 MB |
| `DataSurf.exe`（打包主程序） | 118.01 MB |
| 压缩包 `DataSurf-win-x64-singlefile.zip` | **85.74 MB** |
| 阈值（zip） | ≤ 100 MB |

发布目录当前随包附带全部 `.pdb`（含 SkiaSharp / HarfBuzzSharp 符号，约 105 MB）；
正式包应排除 PDB 或在发布配置关闭调试符号，目录体积可明显下降。

### NativeAOT

本机未找到 MSVC 工具链（`link.exe` / `cl.exe` 均不在 PATH，VS2022 安装目录下无 `link.exe`），
**本批未出 AOT 体积**。脚本加 `-Aot` 会探测工具链，缺失时记录限制并跳过 AOT 产物，不影响单文件包。
AOT 体积与启动时间待具备 C++ 工具链的环境补采。

## 5. 渲染侧指标（待补）

以下指标无法在无头 CLI 采集，需在连库的桌面自检里测量，**随 ARC-1 Grid 拆分合并后落**：

- 10 万行首屏渲染耗时（控件建树 + 首屏布局）；
- 滚动帧率 / 滚动循环帧计数（`Stopwatch` + 渲染帧计数）；
- 掉帧定位：是否整表重绘、行对象是否重复创建；
- 滚动中截图（本批仅有首屏截图 `artifacts/perf/grid-100k-first.png`）。

## 6. 未达标 / 待办清单

1. 网格渲染 fps、滚动帧计数未测（见 §5），依赖 Grid 拆分后的桌面自检。
2. `MaxRows = 20000` 上限下，10 万行全量网格渲染未覆盖。
3. AOT 包未出（缺 C++ 工具链）。
4. 冷启动为 Debug 数值；Release / AOT 启动时间待补。
5. 发布包需剔除 PDB / 关闭调试符号后复测目录与 zip 体积。
6. 探针表 `ds_perf_100k` 仅用于本基线；`perf` 命令在行数不足 100000 时自动重建。

## 7. 复现命令

```powershell
# 数据侧性能
dotnet run -- cli perf --provider postgres --conn "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"

# 冷启动（主窗 Opened 后输出 PERF cold_start_ms=<n>）
$env:DS_PERF_COLDSTART = "1"
dotnet run

# 打包
pwsh tools/pack-windows.ps1          # 单文件自包含
pwsh tools/pack-windows.ps1 -Aot    # 额外尝试 AOT（缺工具链时自动跳过）

# 网格装饰层复核（纯控制台探针，不开窗、不启动 Avalonia）
dotnet run --project tools/GridPerfProbe
# 原始 CSV 默认落 artifacts/perf/grid-decor-20261207.csv，可用 DS_PERF_CSV 覆盖路径
```

## 8. 2026-12-07 装饰层复核（PR #55 网格装饰）

### 8.1 背景与口径

- 复核对象：PR #55 在 `RebuildRows` 收尾新增的两类装饰调用——顶部 ORDER BY 条文本刷新（`RefreshOrderBar` / `OrderByBarText`）与列级高亮 class 增删（`ApplyColumnHighlight`）；代码本体在 `DataSurf.Desktop`（`Grid/View/ResultGridView.HeaderGesture.cs`、`ResultGridView.ColumnHighlight.cs`）。
- 本批**不开窗、不启动 DataSurf/Avalonia、不跑 `DS_UI_*`、不截图**；滚动 fps 拿不到，**本轮 fps 未复测，沿用 #35（GRID-PERF）数值**：20000 行滚动 60 步，light 主题 fps P50 366.4 / P95 256.1，dark 主题 P50 406.9 / P95 265.5，物化行容器 9 个（见 `artifacts/grid-perf/grid-perf-report.md`）。
- 探针：`tools/GridPerfProbe/`，纯控制台，只引用 `DataSurf.Core`（`DataSurf.Abstractions` 经 Core 传递引用），**不引 Avalonia、不引 Desktop**。数据集为 10 万行 × 6 列（id / label / amount / category / created_at / note），固定随机种子。
- 度量口径：`Stopwatch` 计耗时，`GC.GetAllocatedBytesForCurrentThread()` 计每轮分配；每项 20 轮，首轮预热丢弃；P50 / P95 按排序后位次插值。判定回归阈值：耗时 +20% 或每轮分配 +8 MB；两条线均未达到记「无显著回归」。
- 说明：装饰代码只存在于 Desktop 程序集，控制台无法直接引用；探针按其纯计算口径**等价复刻**（排序比较器、值集合筛选、聚合求和、ORDER BY 文本拼装、class 增删判定均与 Desktop 现有实现逐句对齐），**非直接引用**。

### 8.2 数据侧三项指标（10 万行 × 6 列）

| 场景 | P50 ms | P95 ms | 分配中位 B/轮 | 分配均值 B/轮 |
| --- | ---: | ---: | ---: | ---: |
| 单列排序（amount 降序） | 165.742 | 215.488 | 1,600,056 | 1,600,056 |
| 多列追加排序（category 升序 + amount 降序） | 355.802 | 427.323 | 1,600,056 | 1,600,056 |
| 值集合筛选（category 命中三类）+ 计数 | 4.736 | 9.532 | 176 | 176 |
| 三列聚合摘要（SUM / 单元数 / 行数） | 172.490 | 214.641 | 41,713,624 | 41,713,852 |

聚合摘要文本口径：选中 3 列分别经 `ValueAggregates.Compute` 取 SUM，汇总后按 `GridStatusText.Sum` 生成 `SUM: {和}  {单元} 个单元  {行} 行`；单元数 = 行数 × 3。聚合路径每轮约 41.7 MB 分配来自既有取值 `.ToList()` 装箱口径，**不是 PR #55 新增装饰**，登记为后续优化观察项。

### 8.3 装饰层单项指标

| 场景（每轮 1000 次操作） | P50 ms | P95 ms | 分配中位 B/轮 | 分配均值 B/轮 | 单次均摊 |
| --- | ---: | ---: | ---: | ---: | ---: |
| ORDER BY 条文本刷新 | 0.599 | 2.563 | 368,120 | 368,120 | 约 0.60 ms / 1000 次，约 368 B/次 |
| 列高亮 class 增删（1000 次切列） | 0.154 | 0.326 | 1,160 | 1,160 | 约 0.15 ms / 1000 次，约 1.16 B/次 |

### 8.4 与 #35 基线对比及结论

- #35 批次只采过桌面滚动 fps、首屏耗时与物化容器数，**未采过本地排序 / 筛选 / 聚合的本地耗时与分配**，本批四项数据侧指标为控制台无头口径首次登记，无同口径历史值可逐指标算增幅。
- 装饰层两项：1000 次操作合计耗时在亚毫秒至毫秒级，分配为 KB 级 / 近零；相对数据侧排序、聚合的耗时与分配占比可忽略，未触发「耗时 +20%」或「每轮分配 +8 MB」回归线。
- **结论：无显著回归。** PR #55 新增的 ORDER BY 条刷新与列高亮 class 增删在数据侧未带来可度量的性能退化；遗留项：fps 沿用 #35 数值待桌面环境复测，Release / AOT 口径未采，聚合路径装箱分配留作后续优化。
- 原始逐轮数据：`artifacts/perf/grid-decor-20261207.csv`（120 行，6 场景 × 20 轮，列：`scenario,round,ms,alloc_bytes`）。

### 8.5 采集环境（本批）

| 项 | 值 |
| --- | --- |
| 采集时间 | 2026-12-07 |
| 机器 | AMD Ryzen 5 6600H（6 核 12 线程），15.2 GB RAM，SSD |
| 系统 | Windows 11 专业版（NT 10.0.26300） |
| SDK / 运行时 | .NET SDK 11.0.100；运行时 .NET 11.0.0 |
| 构建配置 | Debug，控制台无头探针 |
| 度量脚本 | `tools/GridPerfProbe/Program.cs` |

## 9. 2026-12-13 对象树加载 N+1 批量修复（PR 分支 `perf/tree-load-batching`）

### 9.1 背景与口径

- 基线（#300 真实 UI 口径，68 对象）：树加载中位 2250.2ms / P95 2308.3ms，判为异常值。
- 本线取证探针 `tools/PerfTreeProbe/`（纯控制台，不引 Avalonia / Desktop），度量「快照重抓 Level3 + 树全展开」两段；探针库 PG `10.0.0.10:54321 / datasurf_probe`，50 对象、39 个表/视图、144 列、35 索引/外键，N=5 取中位 / P95（秩 1+(N-1)×0.95，线性插值）。
- 往返条数硬证据：修复前单次 235 趟（快照段 118：对象 1 + 逐表列/索引/外键各 39；树段 117：逐表三类各 39）；修复后 4 趟（对象 1 + 批量列/索引/外键各 1），树段命中快照明细零往返。

### 9.2 前后对照（探针口径，ms）

| 指标 | 修复前中位 | 修复前 P95 | 修复后中位 | 修复后 P95 | 中位改善 | P95 改善 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 树加载 total | 2875.6 | 4403.6 | 1455.3 | 1934.0 | -49.4% | -56.1% |

- 快照段由逐表循环改为按容器批量取列 / 索引 / 外键；批量失败（老版本缺列报 42703）退回逐条循环，保留单点容错。
- 树侧展开子节点优先复用快照明细字典，缺明细再回退会话逐条查询；对象数量、排序、类型图标、筛选可见性不变。

### 9.3 残留成本（如实记录）

- 批量只消除往返 RTT：LAN 实测 RTT 中位 1.4ms/趟；单趟服务端目录查询成本基本不变。
- 快照段残留服务端工作主要在列查询（information_schema.columns 视图展开、逐列主键 EXISTS 子查询、`col_description` 列注释）。本线未改查 pg_catalog 直连，跨方言与老版本兼容风险高，留后续性能专项。
- 多连接场景只复用当前连接快照明细；其他连接节点命中不到明细时回退逐条查询，行为同修复前。

### 9.4 回归断言（`tests/DataSurf.ContractTests/TreeLoadPerfProbeTests.cs`，`DS_PG_PROBE=1` 门控）

1. `SnapshotLoadBatchesMetadataWithFewRoundTrips`：单次 Level3 快照目录往返 ≤ 12 趟（修后实测 4 趟 + 余量），防 N+1 复发。
2. `SnapshotObjectKindDistributionMatchesBaseline`：对象 50、表 37 / 视图 2 / 函数 3 / 序列 7 / 触发器 1，快照表 39、列 144、索引 35，防优化掉对象。
3. `SnapshotLoadStaysUnderLooseTimeBound`：Level3 快照抓取 ≤ 2600ms 宽松上限，防性能回退。

未设探针环境时三条用例早期返回跳过，CI 不依赖网络。逐轮样本与阶段拆解：`artifacts/perf-tree/`。
