# 诊断包导出测试并行隔离修复（2026-12-12）

- 基线：`origin/main` = `556a05edfc41cdf470fc4480eec25db8c9f70149`（#298 已合，全量测试基线 1543）。
- 分支：`test/diag-export-isolation`；工作树 `DataSurf-wt2/diag-isolation`。
- 范围：修 `DiagnosticsRootIsolationTests` 中反复在 CI 打红的隔离测试缺陷。这是**测试自身的并行设计缺陷**，不是产品缺陷；本批只改测试口径与一个 internal 测试接缝，未改产品打包 / 压缩 / 收集逻辑。

## 1. 根因（一句话）

多个调 `DiagnosticsPackage.Export` 的用例在 xUnit 下彼此并行，各自在系统临时目录建 `datasurf-diag-<guid>` 打包暂存目录；旧隔离测试的断言却扫**全局** `%TEMP%` 下 `datasurf-diag-*` 是否残留，于是把并行对手尚未 finally 清理的暂存目录误判为本用例残留，导致间歇性红灯。

### 1.1 涉及的 Export 用例

| 测试方法 | 工程 / 文件 | 是否在串行集合 |
| --- | --- | --- |
| `DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched` | `Core.Tests`（`DiagnosticsRootIsolationTests.cs`） | 否（独立 collection） |
| `EndToEnd_SaveSettingsAndExportDiagnosticsPackage_LandsInTemporaryRoot` | `Core.Tests`（`DataRootPureResolveTests.cs`） | 是（`DataRootEnvCollection`，串行） |
| `DiagnosticsPackageExport_DoesNotCreateOrTouchRealAppData` | `Core.Tests`（`DataRootPureResolveTests.cs`） | 是（`DataRootEnvCollection`，串行） |
| `DefaultPackageHasNoStatements` | `Core.Tests`（`DiagnosticsTests.cs`） | 否（独立 collection） |

> `DataRootPureResolveTests` 整体挂 `[Collection(DataRootEnvCollection.Name)]`（`DisableParallelization = true`），但该集合与其余无 collection 用例之间仍并行；隔离测试与 `DiagnosticsTests` 各自独立 collection，彼此并行。

### 1.2 产品侧核对

`DiagnosticsPackage.Export` 的打包暂存目录建在 `Path.GetTempPath()/datasurf-diag-<guid>`，`finally` 里 `Directory.Delete(temp, recursive: true)` 清理；打包完成后不向全局临时目录留持久产物。产品不存在“写错落盘位置”的缺陷，本批不改产品业务逻辑。

## 2. 复现记录

### 2.1 失败现象

组合筛选三个 Export 相关测试类（`DiagnosticsRootIsolationTests` / `DiagnosticsTests` / `DataRootPureResolveTests`），并行执行：

- 失败用例：`DiagnosticsRootIsolationTests.DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched`
- 断言位置：旧版 `DiagnosticsRootIsolationTests.cs:83`
- 断言：`Assert.Empty(Directory.GetDirectories(Path.GetTempPath(), "datasurf-diag-*"))`
- 失败信息：`Assert.Empty() Failure: Collection was not empty`，收集到 `C:\Users\hale\AppData\Local\Temp\datasurf-di···`。
- 归属：被全局扫描看到的目录是并行对手用例的打包暂存目录；本用例自己的暂存目录在导出结束时已被 `finally` 清理。

### 2.2 失败时扫描到的目录归属

并行对手的 `Export` 调用在系统临时目录创建 `datasurf-diag-<guid>`，在其 `finally` 删除前的窗口内，本用例的全局扫描把它收集到。暂存目录名带随机 guid，断言无法按“本用例 / 他用例”区分；这正是全局扫描口径的固有缺陷。

## 3. 修法

### 3.1 方案选择

- 首选（本批采用）：**独立根隔离**。补一个与 `Log.TestRootOverride` / `CrashReporter.TestRootOverride` / `DataSurfRoot.TestAppDataRootOverride` 同款的 internal 测试接缝，把打包暂存目录指到本用例自己的临时根；断言只检查自己的独立根与真实 AppData，不再扫全局临时目录。
- 次选（未采用）：把相关用例归入同一 `[Collection]` 串行执行。该方案保留全局扫描，但牺牲并行度；本批独立根即可消除共享状态竞争，且与仓库既有接缝模式一致，故未走串行集合。

### 3.2 产品侧最小接缝

`src/DataSurf.Core/Diagnostics/DiagnosticsPackage.cs`：

- 新增 `internal static string? TestTempRootOverride { get; set; }`：生产环境保持 `null`，暂存根解析行为与现状完全一致。
- 暂存目录解析：`var tempRoot = TestTempRootOverride ?? Path.GetTempPath();` 再接 `datasurf-diag-<guid>`。
- 未改动任何打包、压缩、条目收集或 manifest 逻辑；UI / CLI 的生产调用点（`DiagnosticsWindow.cs`、`DiagnosticsPage.cs`、`CliRunner.cs`）不设接缝，默认仍走系统临时目录。

### 3.3 测试侧改动

- `DiagnosticsRootIsolationTests.cs`：本用例独立根 `root` 下导出 zip；覆盖 `Log.TestRootOverride` 与 `DiagnosticsPackage.TestTempRootOverride = root`；断言独立根内无 `datasurf-diag-*` 暂存目录残留，并核对真实 AppData 未被创建 / 写入；`finally` 还原两个接缝覆盖并删除临时根。
- `DataRootPureResolveTests.cs`：两个 Export 用例同样把 `TestTempRootOverride` 指向各自独立根，`finally` 还原。
- `DiagnosticsTests.cs`：`DefaultPackageHasNoStatements` 改用独立暂存根（`ds-diag-test-<guid>`），目标 zip 与暂存目录都落在该根，`finally` 清理。

## 4. 加固断言清单

测试方法：`DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched`（`Core.Tests`，`DiagnosticsRootIsolationTests.cs`）。

| # | 断言 | 口径 |
| --- | --- | --- |
| 1 | `Assert.True(File.Exists(target))` | 诊断包 zip 落在本用例独立根内 |
| 2 | `Assert.Equal(target, result.Path)` | 导出结果路径与目标 zip 一致 |
| 3 | `Assert.Empty(Directory.GetDirectories(root, "datasurf-diag-*"))` | ① 独立根内打包暂存目录已被 `finally` 清理，无 `datasurf-diag-*` 残留 |
| 4 | `Assert.Equal(before.Exists, after.Exists)` | ② 真实 `%APPDATA%\DataSurf` 目录存在性前后一致，未被新建 |
| 5 | `Assert.Equal(before.LastWriteUtc, after.LastWriteUtc)` | ② 真实 AppData 最新写入时间前后一致，未被改写 |

> 并行稳定性为执行验证项：把本用例与另两个 Export 用例放进同一批并行执行，连跑多轮全绿（见 §6），不在代码内另立 Fact。

## 5. 反向验证（旧口径复现红 → 恢复后转绿）

按要求先把断言临时改回旧全局扫描口径，组合并行复现失败；再恢复新口径，确认转绿。

### 5.1 旧口径（全局扫描）组合并行轮次

筛选口径：`FullyQualifiedName~DiagnosticsRootIsolation|FullyQualifiedName~DiagnosticsTests|FullyQualifiedName~DataRootPureResolve`，共 11 个用例。

| 轮次 | 结果 |
| --- | --- |
| 1 | 失败 1 / 通过 10 |
| 2 | 通过 11 |
| 3 | 失败 1 / 通过 10 |
| 4 | 失败 1 / 通过 10 |
| 5 | 失败 1 / 通过 10 |
| 6 | 通过 11 |

旧口径 6 轮中 4 轮红、2 轮绿，复现间歇性竞态；失败用例稳定为 `DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched`。

### 5.2 新口径（独立根）组合并行轮次

恢复独立根口径后，同一筛选组合并行执行：

| 轮次 | 结果 |
| --- | --- |
| 1 | 通过 11，失败 0 |
| 2 | 通过 11，失败 0 |
| 3 | 通过 11，失败 0 |
| 4 | 通过 11，失败 0 |
| 5 | 通过 11，失败 0 |

新口径 5 轮全绿；旧口径在同机同筛选下可稳定复现红，证明问题确实出在全局扫描口径，修复有效。

## 6. 并行稳定性执行记录

- 组合筛选：同上 11 个 Export 相关用例，xUnit 默认并行（不额外串行化）。
- 新口径连续 5 轮，每轮 11 例全过、0 失败；本机全量 `dotnet test -c Release` 1543 通过、0 失败（分项见 §7）。
- 无头程序集（`Ui.Headless.Tests`）程序集级已关闭并行，其诊断页导出用例不在本批竞态范围内。

## 7. 门禁实测（2026-12-12）

- Release 构建：0 错误、0 警告。
- `dotnet test DataSurf.slnx -c Release --no-build`：**1543 通过、0 失败、0 跳过**。分项：Core.Tests 725、Ui.Headless.Tests 374、Ui.Tests 267、Contract 50、Sql.Structure 62、MySql 25、SqlServer 24、Architecture 12、Redis 4。
- `dotnet format DataSurf.slnx --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

## 8. 边界与未覆盖项

- 接缝为 internal 静态覆盖，靠用例内 `finally` 还原旧值；跨工程复用该静态状态仍应避免（沿用 `test-isolation.md` §6 口径）。
- 产品 `Export` 的打包暂存目录在生产运行期仍落在系统临时目录，`finally` 清理；本批未改该生产落点。
- 崩溃上报的真实进程崩溃回调路径未在无头用例触发，沿用既有口径。
