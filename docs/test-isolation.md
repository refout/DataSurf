# 测试偏好文件根隔离（2026-12-11）

- 基线：`origin/main` = `41dea5a`（#266 已合，全量测试基线 1440）。
- 范围：修无头测试对本机持久化 `%APPDATA%\DataSurf\ui.json` 的隐式依赖。这是**测试卫生缺陷**（本机改过缩放档位就假红灯），不是产品缺陷。
- 承接：`docs/p29-assertions.md` §4 记录的「已知本地环境敏感项」在本批闭环。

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

## 4. 无头隔离断言（3 条）

测试文件：`tests/DataSurf.Ui.Headless.Tests/SettingsRootIsolationHeadlessTests.cs`。

| # | 测试方法 | 断言 |
| --- | --- | --- |
| 1 | `DefaultZoomFallsBackToCodeDefaultWhenRootEmpty` | 临时根为空时 `CreateDefault()` 缩放档位 = 代码默认 `UiScale.DefaultPercent`（100） |
| 2 | `PersistedZoomIsReadBackWhenOverridePointsToTempRoot` | 临时根写入 `zoomPercent=125` 后 `CreateDefault()` 读回 125（证明覆盖根确实生效，不是被绕过） |
| 3 | `RealAppDataPathIsUntouchedByTempRoot` | 覆盖根指向临时目录、改动设置后，真实 `%APPDATA%\DataSurf\ui.json` 的存在性与最后写入时间前后一致，未被创建或改写 |

## 5. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release，全量）：**1443 通过、0 失败、0 跳过**；其中 `DataSurf.Ui.Headless.Tests` 317 条（基线 314 + 本批 3 条）。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

### 5.1 本机 125% 偏好场景验证记录

- 验证口径：不删、不改、不重建用户真实 `ui.json`；隔离断言在临时覆盖根内完成。
- 本次运行时，真实 `%APPDATA%\DataSurf\ui.json` 正被并发的 p22-zoom125 线备份为 `ui.json.bak-p22`（内含 `zoomPercent=125`），真实文件暂缺；该文件归属并发线处理，本批未触碰。
- 125 档位「读回生效」由断言 #2 在临时覆盖根内证明；无头全量 317 条在真实偏好文件缺失下通过，隔离后用例不依赖真实 `ui.json` 是否存在或其档位。
- 未在本机真实 125 文件上复跑全量（避免改动并发线正在整理的用户文件）；CI 容器无持久化偏好，按干净环境跑。

## 6. 未覆盖项（如实登记）

- 诊断 / 恢复组件（日志、崩溃上报、会话恢复）的默认落盘根未加测试覆盖；当前测试未实例化，暂无隔离需求，后续若无头用例拉起这些组件需比照本批补临时根。
- `ConnectionStore` 等默认目录仅在生产运行期解析；本批未为其补可注入接缝，保持现状。
- 覆盖根是 internal 静态接缝，靠无头集合独占运行 + 用例内 `finally` 还原旧值；跨测试并行时仍应避免在其它工程复用该静态状态。
