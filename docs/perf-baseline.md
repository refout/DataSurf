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

## 5. 渲染侧指标（桌面侧基线已由 §9 补采；10 万行全量渲染仍未覆盖）

以下指标无法在无头 CLI 采集，需在连库的桌面自检里测量。120 行 jsonb / 1000 行的首屏与滚动帧耗时已在 §9 落基线；10 万行全量网格渲染、掉帧定位（是否整表重绘、行对象是否重复创建）仍待 Grid 拆分后复测：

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

## 9. 2026-12-12 五项实测基线（N=5，Release + 自检探针）

### 9.1 采集口径

- 构建：Release，`-p:EnableSelfChecks=true`（自检探针仅在该开关下参与编译）；采集命令由 `tools/measure-performance.ps1` 统一编排。
- 环境隔离：`DS_DATASURF_DATA_ROOT` 指向 `%TEMP%`，测量与取证不读写本机真实 `%APPDATA%\DataSurf`；测前、测后各校验一次红线文件 SHA（见 9.6）。
- 样本：每项 N=5，每轮独立进程；中位数 / P95 按排序位次插值，落点在脚本 `Get-Percentile`。
- 计时：`Stopwatch`。连接为 Provider/CLI 层 `OpenAsync + PingAsync`，不含桌面界面布局；树 / 网格 / 滚动在桌面自检进程内测量。
- 数据集：PG 探针库 `datasurf_probe`，探针表 `ds_perf_event`（120 行 jsonb）、`ds_perf_series`（1000 行），由探针每次 drop/create 后 `generate_series` 灌入，非库内既有表。
- 渲染口径：界面截图与滚动测量一律走 `RenderTargetBitmap` 离屏渲染，样本列记 `capture=offscreen-rtb`；本机屏幕 DC 不可用，未走真实屏幕合成路径。

### 9.2 实测表（中位 / P95，单位 ms，N=5）

| 指标 | 层 / 口径 | 中位 | P95 | 测量落点（文件:行） |
| --- | --- | ---: | ---: | --- |
| 冷启动 `cold_start_ms` | 进程 `StartTime` → 主窗 `Opened`（首次布局完成） | 5218.6 | 5529.1 | `src/DataSurf.Desktop/App.Startup.cs:67-74` |
| 连接 postgres `connect_ms` | Provider/CLI 层 `OpenAsync` + `PingAsync` | 405.3 | 436.8 | `src/DataSurf.Agent/CliRunner.Perf.cs:21-27` |
| 连接 mysql `connect_ms` | Provider/CLI 层 `OpenAsync` + `PingAsync` | 338.2 | 368.8 | `src/DataSurf.Agent/CliRunner.Perf.cs:21-27` |
| 连接 sqlserver `connect_ms` | Provider/CLI 层 `OpenAsync` + `PingAsync` | 685.7 | 1116.8 | `src/DataSurf.Agent/CliRunner.Perf.cs:21-27` |
| 树加载 `tree_ms` | 会话就绪 → 强制重抓模型 + 展开分组 → 对象枚举计数稳定 | 2250.2 | 2308.3 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:72-90` |
| 网格 event `sql_ms` | Provider 层 `ExecuteAsync`，120 行 jsonb | 7.3 | 8.9 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:127-164` |
| 网格 event `ui_ms` | `SetSql` + 执行 → 网格就绪（含二次拉取） | 330.6 | 442.1 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:127-164` |
| 网格 event `render_ms` | `ui_ms − sql_ms`，近似口径（UI 路径二次 fetch，render 内仍含一次拉取） | 321.7 | 434.8 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:127-164` |
| 网格 series `sql_ms` | Provider 层 `ExecuteAsync`，1000 行 | 32.9 | 47.5 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:127-164` |
| 网格 series `ui_ms` | `SetSql` + 执行 → 网格就绪（含二次拉取） | 172.3 | 210.8 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:127-164` |
| 网格 series `render_ms` | `ui_ms − sql_ms`，近似口径（同上） | 151.3 | 163.3 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:127-164` |
| 滚动 `frame_avg_ms` | 1000 行网格到底再回顶，20 跳，帧平均 | 5.3 | 5.6 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:176-200`；离屏渲染 `:244` |
| 滚动 `frame_p50_ms` | 20 跳帧耗时 P50 | 3.4 | 4.2 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:176-200` |
| 滚动 `frame_p95_ms` | 20 跳帧耗时 P95 | 6.1 | 9.8 | `src/DataSurf.Desktop.SelfChecks/Shell/PerfBaselineRunner.cs:176-200` |

### 9.3 数据集与口径限制

- 任务口径的 120 行 jsonb 表以探针表 `ds_perf_event` 等价实现；库内既有的 `demo_event` 未在本批核对。1000 行由 `generate_series(1,1000)` 生成。
- `render_ms` 为近似口径：UI 执行路径会二次拉取数据，`render_ms` 内仍含一次 fetch，不与 `sql_ms` 做严格相减。
- 连接阶段测的是 Provider/CLI 层；桌面「点击测试连接 → 返回成功」的全路径耗时未单独采集。
- 会话 `MaxRows = 20000`，本批 120 / 1000 行均未触上限；10 万行全量网格渲染仍未覆盖（见 §5、§6）。

### 9.4 可比性说明（不可比 / 不可测因素）

- **离屏替代**：滚动帧耗时与界面截图来自 `RenderTargetBitmap` 离屏渲染（`capture=offscreen-rtb`），非屏幕合成路径；与真实显示器刷新率、GPU 加速下的实际手感不可直接对照。
- **屏幕 DC 不可用**：本机为远程会话，屏幕 DC 取不到，未在本地物理显示器复测；界面侧指标只有离屏口径。
- **无 DataGrip 对照**：本环境未安装 DataGrip，全部数值为 DataSurf 单工具基线，不做跨工具性能排名。
- **冷启动口径**：含本批 Release 构建与自检探针加载，与纯单文件发布包 / AOT 产物的启动时间口径不同；Release / AOT 启动时间仍待补（见 §2、§6）。
- **采集机器**：AMD Ryzen 5 6600H（6 核 12 线程），15.2 GB RAM，SSD，Windows 11 专业版；SDK .NET 11.0.100，运行时 .NET 11.0.0。换机器或升级 SDK 后需重采并刷新本节数值。

### 9.5 复现命令与产物

```powershell
# 全量五项，每项 5 轮，产物落 artifacts/perf-baseline/baseline-20261211
pwsh tools/measure-performance.ps1 -Runs 5 -OutDir artifacts/perf-baseline/baseline-20261211

# 只跑连接与网格
pwsh tools/measure-performance.ps1 -Only connect,grid -Runs 5
```

- 脚本参数：`-Runs` 每项轮数（默认 5）；`-Only` 阶段子集（`startup,connect,tree,grid,scroll`）；`-OutDir` 产物目录；`-Configuration` 构建配置（默认 Release）；`-SkipBuild` 跳过构建直接用已有产物。
- 产物：`perf-baseline-samples.csv`（逐轮原始样本）、`perf-baseline-summary.csv`（中位 / P95 汇总）、`run-1..5/`（逐轮 `connect-*.log` 与离屏截图；`desktop-stdout/stderr.log` 按 `.gitignore` 不入库）。
- 后续任何启动慢、打开表慢的优化，一律以本节数值为对照基线。

### 9.6 红线文件校验

| 文件 | 大小 | SHA256 | 状态 |
| --- | ---: | --- | --- |
| `%APPDATA%\DataSurf\ui.json` | 4668 B | `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B` | 测前测后一致，未改 |
| `%APPDATA%\DataSurf\ui.json.prewiring.bak` | 4668 B | `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B` | 原样保留 |

## 10. 2026-12-13 对象树加载 N+1 批量修复（PR 分支 `perf/tree-load-batching`）

### 10.1 背景与口径

- 基线（§9 真实 UI 口径，68 对象）：树加载中位 2250.2ms / P95 2308.3ms，判为异常值。
- 本线取证探针 `tools/PerfTreeProbe/`（纯控制台，不引 Avalonia / Desktop），度量「快照重抓 Level3 + 树全展开」两段；探针库 PG `10.0.0.10:54321 / datasurf_probe`，50 对象、39 个表/视图、144 列、35 索引/外键，N=5 取中位 / P95（秩 1+(N-1)×0.95，线性插值）。
- 往返条数硬证据：修复前单次 235 趟（快照段 118：对象 1 + 逐表列/索引/外键各 39；树段 117：逐表三类各 39）；修复后 4 趟（对象 1 + 批量列/索引/外键各 1），树段命中快照明细零往返。

### 10.2 前后对照（探针口径，ms）

| 指标 | 修复前中位 | 修复前 P95 | 修复后中位 | 修复后 P95 | 中位改善 | P95 改善 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 树加载 total | 2875.6 | 4403.6 | 1455.3 | 1934.0 | -49.4% | -56.1% |

- 快照段由逐表循环改为按容器批量取列 / 索引 / 外键；批量失败（老版本缺列报 42703）退回逐条循环，保留单点容错。
- 树侧展开子节点优先复用快照明细字典，缺明细再回退会话逐条查询；对象数量、排序、类型图标、筛选可见性不变。

### 10.3 残留成本（如实记录）

- 批量只消除往返 RTT：LAN 实测 RTT 中位 1.4ms/趟；单趟服务端目录查询成本基本不变。
- 快照段残留服务端工作主要在列查询（information_schema.columns 视图展开、逐列主键 EXISTS 子查询、`col_description` 列注释）。本线未改查 pg_catalog 直连，跨方言与老版本兼容风险高，留后续性能专项。
- 多连接场景只复用当前连接快照明细；其他连接节点命中不到明细时回退逐条查询，行为同修复前。

### 10.4 回归断言（`tests/DataSurf.ContractTests/TreeLoadPerfProbeTests.cs`，`DS_PG_PROBE=1` 门控）

1. `SnapshotLoadBatchesMetadataWithFewRoundTrips`：单次 Level3 快照目录往返 ≤ 12 趟（修后实测 4 趟 + 余量），防 N+1 复发。
2. `SnapshotObjectKindDistributionMatchesBaseline`：对象 50、表 37 / 视图 2 / 函数 3 / 序列 7 / 触发器 1，快照表 39、列 144、索引 35，防优化掉对象。
3. `SnapshotLoadStaysUnderLooseTimeBound`：Level3 快照抓取 ≤ 2600ms 宽松上限，防性能回退。

未设探针环境时三条用例早期返回跳过，CI 不依赖网络。逐轮样本与阶段拆解：`artifacts/perf-tree/`。

## 11. 2026-12-13 PG 元数据 pg_catalog 直连（分支 `perf/pg-catalog-metadata`）

### 11.1 背景与改动

#303 批量只消除了往返 RTT，列查询服务端目录成本仍是大头：`information_schema.columns` 视图展开、逐列主键 `EXISTS` 子查询、`col_description` 注释取数。本线把 PG 列目录查询改为 `pg_catalog` 直连：

- 列：`pg_attribute` join `pg_class` / `pg_namespace`，`attnum > 0 AND NOT attisdropped`；
- 主键：一条 `pg_index`（`indisprimary`）`unnest(indkey)` 展开全部主键列，删掉逐列 `EXISTS`；
- 注释：直接 `col_description(attrelid, attnum)`，不再二次 `regclass` 转换；
- 类型：`format_type(atttypid, atttypmod)`，不再过 `information_schema.columns.data_type`；
- 索引 / 外键：本就走 `pg_index` / `pg_constraint`，维持不动；
- PG12 前缺 `attgenerated` 的降级变体保留，生成状态回未知，不压成 false。

### 11.2 取证与前后对照（探针库 datasurf_probe，N=5）

服务端执行计划（`EXPLAIN (ANALYZE, BUFFERS)`，落 `artifacts/perf-tree/pg-plans-before.txt` / `pg-plans-after.txt`）：

| 段 | 修复前 Execution Time | 修复后 Execution Time | 修复前缓冲命中 | 修复后缓冲命中 |
| --- | ---: | ---: | ---: | ---: |
| 批量列 | 129.425 ms | 4.541 ms | 3568 + 主键子计划 1752 + 规划 796 | 641 + 规划 221 |
| 批量索引 | 0.954 ms | 1.062 ms | 211 | 211 |
| 批量外键 | 0.298 ms | 0.277 ms | 45 | 45 |

分项直测（`artifacts/perf-tree/segment-breakdown.txt`，ms，中位 / P95）：

| 分项 | 旧 SQL 中位 | 旧 SQL P95 | 新 SQL / 产品中位 | 新 SQL / 产品 P95 |
| --- | ---: | ---: | ---: | ---: |
| 列查询（旧 information_schema / 新 pg_catalog 直测） | 137.4 | 258.7 | 9.9 / 7.6 | 29.6 / 47.1 |
| 索引（产品批量） | — | — | 6.7 | 18.3 |
| 外键（产品批量） | — | — | 13.7 | 21.1 |

快照整体（`artifacts/perf-tree/tree-load-after-samples.csv`，ms，中位 / P95）：

| 指标 | #303 批量后中位 | #303 批量后 P95 | 本线中位 | 本线 P95 |
| --- | ---: | ---: | ---: | ---: |
| 树加载 total | 1455.3 | 1934.0 | 33.1 | 73.9 |

### 11.3 逐字段等价比对

探针 `--parity` 对探针库双跑旧 / 新实现，按 `(表, 序号)` 逐字段比对：列名、类型、可空、序号、主键、identity、注释、默认值、生成标记，索引 / 外键按行集合比对；结果 **144 列、34 索引行、3 外键，diff=0**（`artifacts/perf-tree/parity-old-vs-new.txt`）。对象数、排序、类型图标、筛选可见性不变。

### 11.4 顺带修复的接口绑定缺陷

取证中发现：PG 批量覆盖方法此前未挂到 `IDbSession` 接口槽位，接口调用静默落到默认的逐条循环回退（外层计数看不到内层逐条调用，#303 的往返条数口径因此被低估）。本线把 `IDbSession` 列入 `PostgresSession` 部分类基类并完成接口重实现，批量方法真正绑定到接口槽位。§11.2 的 total 降幅是 **SQL 改写 + 绑定修复** 的共同结果；分项直测（旧 SQL / 新 SQL 各跑各的）已隔离出纯 SQL 效应：列查询直测中位 137.4 → 9.9 ms。

### 11.5 回归断言（`tests/DataSurf.ContractTests/TreeLoadPerfProbeTests.cs`，`DS_PG_PROBE=1` 门控）

1. `SnapshotLoadBatchesMetadataWithFewRoundTrips`：快照往返仍 ≤ 12 趟，防 N+1 复发。
2. `SnapshotColumnsBatch_StaysUnderImprovedColumnBound`：批量列分项 ≤ 修复前 P95（853.6 ms）的 60%（512.2 ms 宽松上限）；阈值只防明显回退，不锁绝对成本。
3. `ColumnMappingFlags_MatchFixedFixture`：固定 fixture 核对主键 / identity / 可空 / 注释 / 默认值 / 生成列标记映射，不连库。

未设探针环境时门控用例早期返回跳过，CI 不依赖网络。

### 11.6 未触碰范围与残留

- **MySQL / SQL Server / SQLite / Redis 未动**：仍走原路径；同一套 `pg_catalog` 直连手法可后移到其他关系型方言。
- 残留：直测列 SQL 仍有个位数 ms（目录扫描 + 网络 / 驱动往返）；索引 / 外键产品批量略高于直测 SQL，属会话 / 驱动层既有开销，留后续专项；千表以上大库规模未在本批探针覆盖。
