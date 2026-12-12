# 数据根环境变量覆盖（2026-12-11）

- 基线：`origin/main` = `60380a4`（#277 已合，全量测试基线 1475）。
- 范围：为取证 / 便携 / CI 场景加产品级数据根覆盖开关，使设置、连接、历史、日志、崩溃、恢复、审计全部落盘到指定临时根，不回写真实 `%APPDATA%\DataSurf\ui.json`。
- 承接：`docs/test-isolation.md` 的测试侧根隔离（`TestAppDataRootOverride`）只在无头测试工程内生效；本批把同一根解析提升为产品能力，供跑 exe / 取证帧采集 / 便携使用。

## 1. 变量名与语义

| 项 | 口径 |
| --- | --- |
| 环境变量 | `DS_DATASURF_DATA_ROOT`（沿用仓库既有 `DS_*` 前缀） |
| 作用 | 数据根目录整体改到该路径；`ui.json`、`connections.json`、`history.json`、`editor-history.json`、`bookmarks.json`、`known_hosts.json`、`logs` / `crash` / `recovery` / `audit` / `file-history` 全部随之 |
| 未设置时 | 行为与改造前完全一致：默认 `%APPDATA%\DataSurf`（取不到时退回用户主目录 `.config`） |
| 实现落点 | `src/DataSurf.Core/Settings/DataSurfRoot.cs`（集中解析点，不在各存储类内重复读环境变量） |

## 2. 优先级（从高到低）

1. **internal 测试覆盖**：`UiSettings.TestAppDataRootOverride`（既有 internal 接缝，仅测试工程可用）；
2. **环境变量**：`DS_DATASURF_DATA_ROOT`；
3. **平台默认**：`%APPDATA%\DataSurf`（回退 `~/.config`）。

> 两者不打架：internal 覆盖优先于环境变量。单存储内部测试覆盖（`Log` / `CrashReporter` / `SessionRecovery` 的 `TestRootOverride`）保留既有接缝，优先级在内部覆盖之后、环境变量之前。

## 3. 兜底行为

环境变量取值按下表校验，任一不满足即**回退默认根**，不抛崩、不中断启动；纯解析路径不再回写 `Log.Warn` 警告，避免解析日志根与写日志互相回环：

| 取值 | 处置 |
| --- | --- |
| 空串 / 纯空白 | 回退默认根 |
| 含非法路径字符 | 回退默认根 |
| 指向一个已存在的常规文件（非目录） | 回退默认根 |
| 路径解析抛异常 | 回退默认根 |
| 指向不存在的目录 | 视为有效根；纯解析不建目录，写文件前由 `DataSurfRoot.EnsureRoot`（或各存储写路径内联 `Directory.CreateDirectory`）负责创建 |

> 拆分口径见 `docs/dataroot-pure-resolve.md`：问路径不建目录，建目录只发生在真正写文件时。

## 4. 落盘范围核对

集中解析点被以下存储复用，未在各自类内另写 `Environment.GetEnvironmentVariable`：

| 存储 / 目录 | 文件 / 子目录 |
| --- | --- |
| `UiSettings` | `ui.json` |
| `ConnectionStore` | `connections.json`、`credentials.json` |
| `QueryHistoryStore` / `EditorHistoryStore` | `history.json`、`editor-history.json` |
| `FileHistoryStore` | `file-history/` |
| `AuditStore` | `audit/` |
| `KnownHosts` | `known_hosts.json` |
| `Log` | `logs/` |
| `CrashReporter` | `crash/` |
| `SessionRecovery` | `recovery/` |
| `CrashGuard` | `logs/`（崩溃补充日志） |

## 5. 无头断言（`DataSurf.Core.Tests`）

测试文件：`tests/DataSurf.Core.Tests/DataRootOverrideTests.cs`（下表 1–7；第 3 条已按纯解析口径改名）；纯解析 / 显式建目录的 4 条回归断言见 `tests/DataSurf.Core.Tests/DataRootPureResolveTests.cs`，口径见 `docs/dataroot-pure-resolve.md` §4。

| # | 测试方法 | 场景 | 实测 |
| --- | --- | --- | --- |
| 1 | `NoOverrideAndNoEnv_ResolvesToDefaultAppData` | 未设环境变量且无 internal 覆盖 | 解析到 `%APPDATA%\DataSurf`（具体路径相等断言） |
| 2 | `EnvRoot_IsResolvedAndUiJsonLandsInside` | 设了环境变量 | 解析到该路径；`ui.json` 落在其中 |
| 3 | `PureResolve_DoesNotCreateDirectory_ExplicitEnsureRootCreatesIt` | 环境变量指向不存在的嵌套目录 | 纯解析后目录不存在；显式 `EnsureRoot` 后才创建；解析路径与之一致 |
| 4 | `InternalOverride_TakesPrecedenceOverEnv` | 两者都设 | 取 internal 覆盖根，环境变量被让位 |
| 5 | `EndToEnd_EnvRootWriteReadback_LeavesRealAppDataUiJsonUntouched` | 设环境变量后写一份设置再读回 | 读回值一致；真实 `%APPDATA%\DataSurf\ui.json` 字节与 SHA 完全不变 |
| 6 | `EmptyEnvRoot_FallsBackToDefault` | 空串环境变量 | 回退默认根 |
| 7 | `EnvRootPointingAtFile_FallsBackToDefault` | 环境变量指向文件 | 回退默认根 |

## 6. 取证强制要求

> **跑 Debug / Release 应用做取证（帧采集、自检、真机走查）必须先设 `DS_DATASURF_DATA_ROOT` 指向临时目录**，避免退出时把设置写回真实偏好文件。

- 示例（PowerShell）：`$env:DS_DATASURF_DATA_ROOT = "$env:TEMP\ds-evidence-<随机>"`。
- 取证结束后临时目录随用例清理；真实 `%APPDATA%\DataSurf\ui.json` 不得被创建、改写、改名或移动。
- 无头测试仍走 `TestAppDataRootOverride` 临时根，不经环境变量；CI 容器无持久化偏好，按干净环境跑。

## 7. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1492 通过、0 失败、0 跳过**（基线 1475，加本批 7 条）。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- 真实偏好文件在位复核：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。

## 8. 未覆盖项（如实登记）

- 环境变量只改数据根位置；不做配置迁移、不合并旧根与新根。
- 便携 / 安装目录场景的相对根解析未在本批展开；当前根仍解析为绝对路径。
- 崩溃上报的真实进程崩溃回调路径未在无头用例触发（沿用 `docs/test-isolation.md` §6 口径）。
