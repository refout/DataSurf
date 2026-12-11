# 数据根纯解析与显式建目录（2026-12-11）

- 基线：`origin/main` = `ff6a6a0`（#283 已合，全量测试基线 1511）。
- 范围：修 `DataSurfRoot` 把「解析根路径」和「创建目录」混在一起的副作用。诊断包导出、偏好读取、崩溃/恢复存在性判断这类只读路径，原本会顺手在真实 `%APPDATA%\DataSurf` 新建目录；本批拆成纯解析（无副作用）+ 显式 `EnsureRoot`，建目录只由真正写文件的调用方负责。
- 承接：`docs/data-root-override.md`（环境变量覆盖）、`docs/test-isolation.md`（落盘根隔离）。

## 1. 病灶（一句话）

`DataSurfRoot.ResolveRoot()` 内部对解析出的根直接调 `Directory.CreateDirectory`，于是「问路径」这件事本身就会建目录。本地 `%APPDATA%\DataSurf` 早已存在，前后都是 true，断言被掩盖；CI 干净 runner 上目录原本不存在，只读解析把它新建出来，真实根存在性由 `false` 变 `true`，隔离用例偶发红。

### 1.1 触发链路

`DiagnosticsPackage.Export` → `EnvironmentText` / `Log.Recent` 读数据根路径 → `DataSurfRoot.ResolveRoot()` / `ResolveLogRoot()` 内部 `EnsureCreated` → 在真实 `AppData\DataSurf` 建目录。`CrashReporter.PendingDumps()`、`SessionRecovery.Exists/Load()` 等只读存在性判断经同一根解析，也会顺带建目录。

## 2. 拆法

- **纯解析**：`ResolveRoot(storeOverride)`、`ResolveLogRoot(storeOverride)`、`ResolveSubFolder(name)` 只返回路径字符串，不建目录、不写文件、不触发磁盘日志。
- **显式建目录**：新增 `public static string EnsureRoot(string root)`，吞 `IOException` / `UnauthorizedAccessException`；写文件前由调用方显式调用，或沿用各存储既有的内联 `Directory.CreateDirectory`。
- **去日志回环**：纯解析判定环境变量为空、非法、指向文件、解析失败时直接回退默认根，不再回写 `Log.Warn`；避免「解析日志根 → 写日志 → 再解析日志根」互相递归。
- **落盘行为不变**：该建目录的在真正写文件前仍然建，只是不再由「问路径」顺手触发。

## 3. 逐调用点核对

| # | 文件:成员 | 解析入口 | 改后行为 | 写盘建目录落点 |
| --- | --- | --- | --- | --- |
| 1 | `UiSettings.CreateDefault()` | `ResolveRoot()` | 纯解析；随后只读 `Load(path)` | `Save()` 内 `Directory.CreateDirectory(folder)` |
| 2 | `ConnectionStore.DefaultDirectory()` | `ResolveRoot()` | 纯解析；`Default` 静态构造只拿路径，不建目录 | `EnsureDirectory()`，写路径（保存/凭据落盘）调用 |
| 3 | `AuditStore.DefaultFolder` | `ResolveSubFolder("audit")` | 纯解析 | `Append()` 内 `Directory.CreateDirectory(_folder)` |
| 4 | `FileHistoryStore.CreateDefault()` | `ResolveSubFolder("file-history")` | 纯解析 | `Snapshot()` 内 `Directory.CreateDirectory(folder)` |
| 5 | `KnownHosts.DefaultPath()` | `ResolveRoot()` | 纯解析 | `Save()` 内 `Directory.CreateDirectory(directory)` |
| 6 | `CrashReporter.ConnectionStoreFolder` | `ResolveRoot(_testRootOverride)` | 纯解析；`PendingDumps()` 仅判断 `Directory.Exists`，不建目录 | `Write()` 内 `Directory.CreateDirectory(Folder)` |
| 7 | `SessionRecovery.Folder` | `ResolveRoot(_testRootOverride)` | 纯解析；`Exists` / `Load()` 仅判断存在性，不建目录 | `Save()` 内 `Directory.CreateDirectory(Folder)` |
| 8 | `Log.EnsureFolder()` | `ResolveLogRoot(_testRootOverride)` | 纯解析 | `EnsureFolder()` 内 `Directory.CreateDirectory(folder)` |
| 9 | `CrashGuard.Record()` | `ResolveSubFolder("logs")` | 纯解析 | `Record()` 内 `Directory.CreateDirectory(logDirectory)` |

> 未在源码类内另写 `Environment.GetEnvironmentVariable`；环境变量口径仍集中在 `DataSurfRoot`。

## 4. 回归断言

测试文件：`tests/DataSurf.Core.Tests/DataRootPureResolveTests.cs`（4 条真断言，真读目录存在性与文件落位）。

| # | 测试方法 | 实测断言 |
| --- | --- | --- |
| 1 | `PureResolve_DoesNotCreateDirectoryAndLeavesRealAppDataUntouched` | 环境变量指向临时根后纯解析，临时根目录不存在；真实 `%APPDATA%\DataSurf` 存在性与最后写入时间前后不变 |
| 2 | `EnsureRoot_CreatesDirectory` | 显式 `EnsureRoot(root)` 后目录存在 |
| 3 | `EndToEnd_SaveSettingsAndExportDiagnosticsPackage_LandsInTemporaryRoot` | 经静态覆盖接缝：`ui.json` 落在临时根下 `DataSurf` 子目录；导出诊断包 zip 落在临时根，`logs` 目录被建（`Log.TestRootOverride` 指向临时根） |
| 4 | `DiagnosticsPackageExport_DoesNotCreateOrTouchRealAppData`（CI 偶发红回归锁） | `Log.TestRootOverride` 指向临时根后导出诊断包；真实 `AppData\DataSurf` 目录不被创建、存在性与写入时间不变 |

既有 `DataRootOverrideTests.cs` 中「解析即建目录」用例改名为 `PureResolve_DoesNotCreateDirectory_ExplicitEnsureRootCreatesIt`：纯解析后目录不存在，显式 `EnsureRoot` 后才存在。

> 隔离口径：环境变量 `DS_DATASURF_DATA_ROOT` 是进程级共享状态。`DataRootOverrideTests` 与 `DataRootPureResolveTests` 纳入串行集合 `DataRootEnvCollection`（`DisableParallelization = true`），避免跨类并行改写环境变量、使固定根断言读到被替换的临时根；端到端用例同时走静态覆盖接缝，日志根不依赖环境变量解析。

## 5. CI 偶发红解释

- 本地真实 `%APPDATA%\DataSurf` 长期存在，纯解析是否顺手建目录都不改变存在性，隔离断言始终通过。
- CI 干净 runner 上该目录不存在；旧实现只读解析就把它新建出来，`DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched` 等用例比对真实根存在性时 `false → true` 而偶发失败。
- 拆成纯解析后，只读路径不再触碰真实根；本地全量复跑 1530 全绿，干净环境下该用例稳定通过。CI `build-and-test` 偶发红情况在本轮流水线复核。

## 6. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1530 通过、0 失败、0 跳过**（基线 1511，加本批 4 条，并入 main 表达式引擎与无头共 15 条；Core.Tests 725、Ui.Tests 267、Ui.Headless.Tests 365、Contract 50、MySql 25、SqlServer 24、Sql.Structure 62、Architecture 12）。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- `tools/check-release-no-selfchecks.ps1`：SelfChecks count = 0，ALL GREEN。
- `tools/audit-i18n-keys.ps1`：en=zh=1608，差集 0、空值 0、resx↔g.cs 同步 0、缺失 resx 0、规范违例 0（本批未改词条）。
- 真实偏好文件在位复核：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。

## 7. 未覆盖项（如实登记）

- 纯解析异常路径不再落 `Log.Warn` 警告；该告警只在环境变量非法/为空时出现，丢失后无其他补偿记录，后续如需保留诊断可在不回环的前提下另立内存告警通道。
- 便携 / 安装目录的相对根解析未展开；当前根仍解析为绝对路径（沿用 `docs/data-root-override.md` §8）。
- 崩溃上报的真实进程崩溃回调路径未在无头用例触发，沿用 `docs/test-isolation.md` §6 口径。
