# AOT 体积与冷启动基线（#44）

## 1. 背景与口径

对应 backlog 条目 #44：量取 NativeAOT 量产物体积（主机 / 程序集 / 依赖分项）与冷启动（进程启动到首窗可交互，多次取中位），给基线数字与复现命令，口径复用 `.github/workflows/aot-gate.yml`。不达标只登记差距与瓶颈，不为了数字裁剪功能。

**本批结论先行：本机不具备 NativeAOT 链接条件，AOT 二进制体积与 AOT 冷启动本轮未采到；下列体积 / 启动时间均为 Release 自包含 IL 产物（非 AOT）代理基线，口径单独标注，不与 AOT 数字混用。**

## 2. 采集环境

| 项 | 值 |
| --- | --- |
| 时间 | 2026-12-14 |
| 机器 | AMD Ryzen 5 6600H，15.2 GB RAM，SSD |
| 系统 | Windows 11 专业版 |
| SDK | .NET 11.0.100 |
| 配置 | Release，win-x64，自包含 |

## 3. NativeAOT 结果：本机工具链阻塞

### 3.1 复现命令（与 aot-gate publish 步骤一致）

```powershell
dotnet publish src/DataSurf/DataSurf.csproj -c Release -r win-x64 `
  -p:PublishAot=true -o "artifacts/aot-size-coldstart/native-aot"
```

### 3.2 失败摘录（`artifacts/aot-size-coldstart/publish-aot.log`）

```
microsoft.dotnet.ilcompiler\11.0.0\build\Microsoft.NETCore.Native.Windows.targets(142,5):
error : vswhere.exe not found at
'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'.
Ensure you have all the required prerequisites documented at
https://aka.ms/nativeaot-prerequisites.
```

### 3.3 阻塞判定

- 本机 `PATH` 与 VS 安装目录下均无 `link.exe` / `cl.exe`，也无 LLVM `clang` / `lld-link`；`Installer\vswhere.exe` 缺失，IL 编译器无法定位 MSVC 链接器，链接阶段直接失败，未产出 AOT 二进制。
- 云主机环境未装 .NET SDK 与 `clang` / `zlib1g-dev`，也无仓库克隆，本轮不构成可用的 AOT 构建机。
- AOT 产物的真实体积与冷启动（无 JIT 预热）只能在装好 C++ 工具链的本机或 CI runner（`aot-gate.yml` 的 ubuntu-24.04 / windows-2025 / macos-15）上采；本轮不拿 IL 包体积冒充 AOT 体积。

## 4. 代理基线：Release 自包含 IL 产物（非 AOT）

以下数字来自普通 IL 自包含发布（`--self-contained true -p:PublishAot=false`），用于在 AOT 不可采时先挂一条可对照的体积与启动线；AOT 裁剪 / 提前编译后的数值会明显不同，不能据此推断 AOT 包大小。

### 4.1 体积分项（win-x64，Release 自包含）

| 分项 | 体积 | 文件数 | 说明 |
| --- | ---: | ---: | --- |
| 发布目录合计（含 PDB） | 248.41 MB | 349 | 含调试符号与原生运行时 |
| 主机 `DataSurf.exe`（apphost） | 0.12 MB | 1 | 原生启动壳 |
| 自有程序集 `DataSurf.*.dll` | 4.22 MB | 15 | 本仓库编译产物 |
| 第三方 / 运行时依赖 | 244.07 MB | 333 | BCL、Skia/HarfBuzz、Avalonia 等 |
| 剔除 PDB 后合计 | 147.23 MB | 332 | 正式包应不带符号 |
| 其中第三方 / 运行时依赖（无 PDB） | 142.89 MB | — | AOT 后仍需保留的原生 / BCL 主体 |
| PDB 调试符号合计 | 101.18 MB | 17 | 主要为 SkiaSharp / HarfBuzzSharp 符号 |

### 4.2 体积瓶颈（无 PDB 口径下的大头）

| 依赖 | 体积 | 类别 |
| --- | ---: | --- |
| `System.Private.CoreLib.dll` | 17.39 MB | BCL 核心 |
| `libSkiaSharp.dll` | 11.09 MB | 原生渲染 |
| `System.Private.Xml.dll` | 7.27 MB | BCL |
| `av_libglesv2.dll` | 5.14 MB | 原生图形后端 |
| `BouncyCastle.Cryptography.dll` | 4.92 MB | 加密依赖 |
| `FluentIcons.Resources.Avalonia.dll` | 4.88 MB | 图标资源 |
| `coreclr.dll` | 4.67 MB | 运行时 |
| `System.Linq.Expressions.dll` | 3.70 MB | BCL（反射 / 表达式） |
| `FluentAvalonia.dll` | 3.50 MB | UI 框架 |

AOT 发布后 BCL 与未被裁剪的第三方会被提前编译进单个原生二进制；图标资源、原生图形库（Skia / HarfBuzz / GLES）仍是体积主体。具体裁剪收益待具备工具链后实测，本批不预估 AOT 包大小。

### 4.3 冷启动（Release 自包含 IL，非 AOT）

口径：进程 `StartTime` 到主窗 `Opened`（首次布局完成），与 `docs/perf-baseline.md` §2 同一埋点（`App.Startup.cs:73-80`，环境变量 `DS_PERF_COLDSTART=1` 输出 `PERF cold_start_ms=<ms>`）。5 轮独立进程，取中位。

| 轮次 | cold_start_ms |
| ---: | ---: |
| 1 | 3447.0 |
| 2 | 3715.6 |
| 3 | 3347.1 |
| 4 | 3638.1 |
| 5 | 3301.6 |
| **中位** | **3447.0** |
| 区间 | 3301.6 – 3715.6 |

> 既有 Debug 冷启动中位 2996.8 ms（`perf-baseline.md` §2）；本批 Release 自包含 IL 中位 3447.0 ms，两轮配置口径不同，且受 JIT、安全软件扫描与机器状态影响，不直接判回归。AOT 冷启动（无 JIT 预热）本轮未采。

## 5. 复现命令

```powershell
# 1. IL 自包含布局（非 AOT，用于体积分项对照）
dotnet publish src/DataSurf/DataSurf.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishAot=false -p:IncludeSqlServerInAot=false `
  -o "artifacts/aot-size-coldstart/il-layout"

# 2. NativeAOT（本机缺 C++ 工具链时链接失败，错误见 publish-aot.log）
dotnet publish src/DataSurf/DataSurf.csproj -c Release -r win-x64 `
  -p:PublishAot=true -o "artifacts/aot-size-coldstart/native-aot"

# 3. 冷启动采样（桌面模式，主窗 Opened 后输出 PERF cold_start_ms）
$env:DS_PERF_COLDSTART = "1"
& "artifacts/aot-size-coldstart/il-layout/DataSurf.exe"
```

## 6. 未覆盖 / 待办

1. AOT 原生二进制体积分项（主机 / 程序集 / 依赖）未采：本机与云主机均缺工具链，待装好 MSVC C++ 工具链或在 CI runner 上补采。
2. AOT 冷启动（无 JIT）未采；现有 3447.0 ms 为 IL 自包含代理值，不能代表 AOT 启动时间。
3. 四平台（linux-x64 / linux-arm64 / win-x64 / osx-arm64）分项体积未交叉核对，口径以 `aot-gate.yml` matrix 为准。
4. 体积优化未做：未裁剪功能、未关闭调试符号发布、未评估图标资源 / 原生图形库的瘦身空间；瓶颈清单见 §4.2，留待 AOT 基线落地后再议。
