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
```
