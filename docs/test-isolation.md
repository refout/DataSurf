# 测试偏好文件根隔离（2026-12-11）

- 基线：`origin/main` = `41dea5a`（#266 已合，全量测试基线 1440）。
- 范围：修无头测试对本机持久化 `%APPDATA%\DataSurf\ui.json` 的隐式依赖。这是**测试卫生缺陷**（本机改过缩放档位就假红灯），不是产品缺陷。
- 承接：`docs/p29-assertions.md` §4 记录的「已知本地环境敏感项」在本批闭环。
- 第二批（2026-12-11，分支 `test/isolate-diagnostics-roots`）：收掉 #269 §6 登记的「诊断/恢复组件落盘根未覆盖」与「真实 125% 文件未复跑全量」两项；给 `Log` / `CrashReporter` / `SessionRecovery` / `DiagnosticsPackage` 补隔离用例，并在真实 125% 偏好在位下复跑全量。

## 1. 根因（一句话）

`UiSettings.CreateDefault()` 把偏好文件根目录硬编码为 `Environment.SpecialFolder.ApplicationData`，没有可注入覆盖；测试一旦经它构造设置，就会读到开发者本机真实的 `ui.json`，断言「代码默认值」时被本机残留档位带偏。

### 1.1 既有可注入点评估

- `UiSettings.Load(string path)` 与构造函数 `new UiSettings(path)` 都接受**显式路径**；已隔离的设置页无头测试与 Core 测试都用这条线，各自指向临时目录。
- `CreateDefault()` 不暴露路径参数，且额外做 `PolicySettings.Load(dir).Apply(loaded)`；它是唯一把默认根目录带进测试的入口。
- 结论：既有显式路径注入点覆盖不到 `CreateDefault()` 调用点；做**最小可注入改造**，不新增公开生产 API。

### 1.2 最小改造

- `UiSettings` 新增 `internal static string? TestAppDataRootOverride { get; set; }`：生产环境保持 `null`，路径解析与现状完全一致；`CreateDefault()` 优先取该覆盖根，为空才回退 `ApplicationData`。
- `DataSurf.Core.csproj` 补 `InternalsVisibleTo` 给 `DataSurf.Ui.Headless.Tests`（internal 接缝仅对测试工程开放，未进公开 API 面）。
- 无头夹具 `HeadlessFixture` 静态构造时把覆盖根指向 `%TEMP%\ds-headless-settings-<随机>`，进程退出时删除；所有经 `CreateDefault()` 的无头用例都落到该临时根。

## 2. 改造点清单

| 文件 | 改动 | 是否新增生产 API |
| --- | --- | --- |
| `src/DataSurf.Core/Settings/UiSettings.cs` | 加 internal `TestAppDataRootOverride`；`CreateDefault()` 解析覆盖根，默认行为不变 | 否（internal，非公开） |
| `src/DataSurf.Core/DataSurf.Core.csproj` | 补无头测试工程 IVT | 否（构建文件） |
| `tests/DataSurf.Ui.Headless.Tests/HeadlessFixture.cs` | 共享临时偏好根 + 进程退出清理，暴露 `SharedSettingsRoot` | 否（测试） |
| `tests/DataSurf.Ui.Headless.Tests/SettingsRootIsolationHeadlessTests.cs` | 3 条隔离真断言（新增） | 否（测试） |
| `src/DataSurf.Core/Diagnostics/Log.cs` | 加 internal `TestRootOverride`，覆盖根指向临时目录，`_folder` 缓存随覆盖根重置；默认行为不变 | 否（internal，非公开） |
| `src/DataSurf.Core/Diagnostics/CrashReporter.cs` | 加 internal `TestRootOverride`，崩溃转储落临时根；默认行为不变 | 否（internal，非公开） |
| `src/DataSurf.Desktop/Shell/Documents/SessionRecovery.cs` | 加 internal `TestRootOverride`，恢复日志落临时根；默认行为不变 | 否（internal，非公开） |
| `tests/DataSurf.Core.Tests/DiagnosticsRootIsolationTests.cs` | Log / CrashReporter / DiagnosticsPackage 落盘根隔离 3 条断言（新增） | 否（测试） |
| `tests/DataSurf.Ui.Tests/SessionRecoveryIsolationTests.cs` | SessionRecovery 落盘根隔离 1 条断言（新增） | 否（测试） |

## 3. 全仓同类排查清单

grep `ApplicationData` / `GetFolderPath` / `ui.json` / `settings.json` / `SpecialFolder`，逐条核对是否在测试里实例化默认目录。

| 存储 / 路径入口 | 默认目录 | 测试是否经默认目录实例化 | 处置与安全性理由 |
| --- | --- | --- | --- |
| `UiSettings.CreateDefault()` | `%APPDATA%\DataSurf\ui.json` | 是（多个无头用例） | **本批修**：internal 覆盖根指向临时目录 |
| `ConnectionStore` | `DefaultDirectory()`（`%APPDATA%\DataSurf`，回退 `~/.config`） | 否；Core / 无头用例均 `new ConnectionStore(folder)` 显式临时目录 | 不改；默认目录仅生产运行期使用 |
| `FileHistoryStore.CreateDefault()` | `%APPDATA%\DataSurf` | 否；`FileHistoryStoreTests` 传显式 `_root` | 不改 |
| `QueryHistoryStore` / `EditorHistoryStore` | 各自构造路径 | 否；测试传显式临时文件路径 | 不改 |
| `AuditStore` | 构造传入目录 | 否；`AuditTests` `new AuditStore(folder)` 显式临时目录 | 不改 |
| `KnownHosts` | `%APPDATA%`（回退 `~/.config`） | 否；`SshTunnelE2eTests` 传显式临时路径 | 不改 |
| `Log` / `CrashReporter` / `SessionRecovery` | `%APPDATA%\DataSurf\logs`、`crash`、`recovery` | 否；单元 / 无头测试未实例化这些诊断与恢复组件 | 不改；仅生产运行期落盘，测试不触碰 |
| `DiagnosticsPackage` | 快照读取 `ui.json` / `connections.json` / `history.json` / `credentials.json` | 否；是诊断快照读取路径，非测试存储 | 不改 |

### 3.1 第二批：诊断 / 恢复组件落盘根覆盖结论（2026-12-11）

下表四条为 #269 §6 登记的「未被测试实例化、待覆盖」项，本批逐条补用例；未发现这四类另有其它隐式 `ApplicationData` 硬编码入口。

| 组件 | 落盘子目录 | 覆盖方式 | 结论 |
| --- | --- | --- | --- |
| `Log`（`src/DataSurf.Core/Diagnostics/Log.cs`） | `%APPDATA%\DataSurf\logs` | 加 internal `TestRootOverride`；临时根下写 `logs` 子目录，`_folder` 缓存随覆盖根重置 | **已无头覆盖**：日志文件落临时根；真实 `logs` 存在性与写入时间前后不变；临时目录用例结束清理 |
| `CrashReporter`（`src/DataSurf.Core/Diagnostics/CrashReporter.cs`） | `%APPDATA%\DataSurf\crash` | 加 internal `TestRootOverride`；临时根下写 `crash` 子目录 | **已无头覆盖**：`Write(launchMode, exception)` 直接用合成异常写出转储；真实 `crash` 不变；临时目录清理。`UnhandledException` / `TaskScheduler.UnobservedTaskException` 挂接仍只在真实进程启动时注册，测试不经该路径 |
| `SessionRecovery`（`src/DataSurf.Desktop/Shell/Documents/SessionRecovery.cs`） | `%APPDATA%\DataSurf\recovery` | 加 internal `TestRootOverride`；临时根下写 `recovery` 子目录 | **已无头覆盖**：保存后读回标题/正文/光标；真实 `recovery` 不变；临时目录清理 |
| `DiagnosticsPackage`（`src/DataSurf.Core/Diagnostics/DiagnosticsPackage.cs`） | 自身无落盘子目录；暂存用系统临时目录 `datasurf-diag-*`，目标 zip 由调用方显式传入 | 无需覆盖根；导出时仅按勾选读取连接/设置/历史（只读） | **已无头覆盖**：zip 落在显式临时路径；暂存目录由 `Export` 的 `finally` 清理；真实 `DataSurf` 根存在性与写入时间前后不变 |

> 真机不可伪造项：崩溃上报的「进程真实崩溃后回调写转储」需真实 `AppDomain` 未处理异常，无头用例不触发；本批只覆盖可确定性复现的 `Write` 写盘路径，不伪造崩溃回调。`ConnectionStore` 等默认目录仍仅生产运行期解析，未补可注入接缝（见 §6）。

## 4. 无头隔离断言（3 条）

测试文件：`tests/DataSurf.Ui.Headless.Tests/SettingsRootIsolationHeadlessTests.cs`。

| # | 测试方法 | 断言 |
| --- | --- | --- |
| 1 | `DefaultZoomFallsBackToCodeDefaultWhenRootEmpty` | 临时根为空时 `CreateDefault()` 缩放档位 = 代码默认 `UiScale.DefaultPercent`（100） |
| 2 | `PersistedZoomIsReadBackWhenOverridePointsToTempRoot` | 临时根写入 `zoomPercent=125` 后 `CreateDefault()` 读回 125（证明覆盖根确实生效，不是被绕过） |
| 3 | `RealAppDataPathIsUntouchedByTempRoot` | 覆盖根指向临时目录、改动设置后，真实 `%APPDATA%\DataSurf\ui.json` 的存在性与最后写入时间前后一致，未被创建或改写 |

### 4.1 第二批：诊断 / 恢复落盘根隔离断言（4 条）

| # | 测试方法 | 工程 | 断言 |
| --- | --- | --- | --- |
| 4 | `LogWritesToTempRootNotAppData` | `DataSurf.Core.Tests`（`DiagnosticsRootIsolationTests.cs`） | 覆盖根指向临时目录后写日志；`logs` 子目录下存在 `datasurf-*.log`；真实 `logs` 存在性与写入时间前后不变；用例结束临时目录删除 |
| 5 | `CrashReporterWritesToTempRootNotAppData` | `DataSurf.Core.Tests`（`DiagnosticsRootIsolationTests.cs`） | 覆盖根后用合成异常 `Write`；`crash` 子目录下存在 `crash-*.txt`；真实 `crash` 不变；临时目录清理 |
| 6 | `DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched` | `DataSurf.Core.Tests`（`DiagnosticsRootIsolationTests.cs`） | 导出到独立根临时 zip；包内条目与路径一致；独立根内无 `datasurf-diag-*` 暂存目录残留；真实 `DataSurf` 根存在性与写入时间不变（第四批改独立根口径，见 `docs/diag-export-isolation.md`） |
| 7 | `SaveAndLoadStayInTempRootNotAppData` | `DataSurf.Ui.Tests`（`SessionRecoveryIsolationTests.cs`） | 覆盖根后保存快照并读回标题/正文/光标；`recovery` 子目录下存在 `last-query.json`；真实 `recovery` 不变；临时目录清理 |

### 4.2 第三批：解析纯化解锁偶发红（2026-12-11）

> 第 6 条 `DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched` 曾在 CI 干净 runner 偶发红：旧实现 `DataSurfRoot.ResolveRoot()` 内部 `EnsureCreated`，只读解析就在真实 `AppData\DataSurf` 建目录，真实根存在性 `false → true` 导致断言波动。本批拆成纯解析（不建目录、不写盘、不回环日志）+ 显式 `EnsureRoot`，并补回归锁 `DiagnosticsPackageExport_DoesNotCreateOrTouchRealAppData`（`DataRootPureResolveTests.cs`）。根因、拆法与 9 个调用点核对见 `docs/dataroot-pure-resolve.md`。

### 4.3 第四批：诊断包导出并行竞态隔离（2026-12-12）

> 第 6 条在 #283 / #289 / #296 / #298 反复把 CI 打红，根因不是环境抖动：多个 `Export` 用例并行，各自在系统临时目录建 `datasurf-diag-<guid>` 暂存目录，旧断言扫**全局** `%TEMP%`，把并行对手尚未清理的暂存目录误判为残留。本批补 internal `DiagnosticsPackage.TestTempRootOverride` 接缝（生产默认 `null`、行为不变），暂存目录指到本用例独立根，断言只查自己的独立根与真实 AppData；另两个 `DataRootPureResolveTests` 用例与 `DiagnosticsTests.DefaultPackageHasNoStatements` 同口径覆盖独立暂存根。反向验证：旧全局扫描口径 6 轮 4 红，新独立根口径 5 轮全绿。根因、断言、轮次证据见 `docs/diag-export-isolation.md`。

## 5. 门禁实测（2026-12-11）

### 5.0 第二批门禁

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release，全量）：**1447 通过、0 失败、0 跳过**；分项：Core.Tests 690、Ui.Tests 267、Ui.Headless.Tests 317、Contract 50、MySql 25、SqlServer 24、Sql.Structure 62、Architecture 12。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

### 5.1 本机真实 125% 偏好复跑记录（第二批闭环）

- 复跑口径：用户真实 `%APPDATA%\DataSurf\ui.json` 在位（`zoomPercent=125`），不删、不改、不重建、不改名、不移动；目录内三个同名备份 `ui.json.prewiring.bak` / `ui.json.p28bak` / `ui.json.p28aside` 同样不动。
- 复跑前基线：`ui.json` **4668 B**，SHA256 前缀 `E4453C0EC92C6436`（完整 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`）。
- 全量 `dotnet test`（Release，真实 125% 偏好在位）：**1447 通过、0 失败、0 跳过**；无头用例经 `TestAppDataRootOverride` 落到临时根，新增诊断/恢复用例各自落在临时根，均不读取真实 `ui.json`。
- 复跑后校验：`ui.json` 仍为 **4668 B**，SHA256 与基线**完全一致**（`E4453C0EC92…`）；三个备份字节数与写入时间未变。
- 第一批遗留的「真实 125 文件未复跑全量」项至此闭环；CI 容器无持久化偏好，按干净环境跑。

### 5.2 第一批门禁（2026-12-11，历史记录）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release，全量）：**1443 通过、0 失败、0 跳过**；其中 `DataSurf.Ui.Headless.Tests` 317 条（基线 314 + 本批 3 条）。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

#### 5.2.1 第一批 125% 场景记录（历史，已被 §5.1 取代）

- 当时真实 `ui.json` 正被并发 p22-zoom125 线备份移走，真实文件暂缺；125 档位「读回生效」由断言 #2 在临时覆盖根内证明，未在真实 125 文件上复跑全量。

## 6. 未覆盖项（如实登记）

- `ConnectionStore` 等默认目录仅在生产运行期解析；本批未为其补可注入接缝，保持现状。
- 覆盖根是 internal 静态接缝，靠无头集合独占运行 + 用例内 `finally` 还原旧值；跨测试并行时仍应避免在其它工程复用该静态状态。
- 崩溃上报的真实进程崩溃回调（`UnhandledException` / `TaskScheduler.UnobservedTaskException` 路径）未在无头用例触发；当前仅覆盖可确定性复现的 `Write` 写盘路径，若后续需要取证崩溃回调，须在真实进程环境另立用例。
