# 取消 / 超时与 UI 线程断言（#43）

## 1. 背景与口径

对应 backlog 条目 #43：核对命令取消是否真中断在飞语句、取消 / 超时后界面是否回到可交互、回调改 UI 是否落在 UI 线程且不同步阻塞 UI。本批只做本机可覆盖部分：用临时文件 SQLite 造慢查询，补无头 / 契约断言；远端 PG / MySQL / MSSQL 探针本轮不可达（`10.0.0.10` 三端口 TCP 拒绝连接），其驱动下的取消 / 超时路径未复核，不冒充已覆盖。

断言分两层：

- **会话 / 行为层**：`tests/DataSurf.ContractTests/CancelTimeoutTests.cs`，真实 SQLite 会话，覆盖取消中断、会话可复用、重复取消不抛、超时不挂死。
- **UI 编排层**：`tests/DataSurf.Ui.Headless.Tests/CancelTimeoutUiThreadHeadlessTests.cs`，无头 ShellWindow 绑定 SQLite 会话执行语句，覆盖执行完成后的回调在 UI 线程、忙碌态复位。

## 2. 既有编排（本批之前已存在）

- 执行入口 `ShellWindow.ExecuteAsync()`（`ShellWindow.Results.cs:320`）为每条语句建一个 `CancellationTokenSource`，令牌经执行管道透传到会话；再次触发执行时对在飞令牌 `Cancel()`。
- 超时由 `Timer` 到点取消：`timeoutSeconds > 0` 时定时器到点置 `_commandTimedOut = true` 并 `execution.Cancel()`；`finally` 复位 `_busy`、释放定时器与取消源。
- 取消 / 超时 / 失败分支分别回写状态栏与输出区，忙碌态在 `finally` 统一复位，不留在半忙状态。

## 3. 本批补强

会话层 `RelationalSession.ExecuteCoreAsync`（`RelationalSession.cs:140`）原先只把外部令牌交给异步读取。本批改为创建链接令牌，并在外部取消时显式调用 `DbCommand.Cancel()`：

- 令牌取消除驱动响应令牌外，再走命令级取消，中断在飞语句；驱动不支持 `Cancel()` 时静默跳过，不抛到执行路径。
- 读取循环统一使用链接令牌；`OperationCanceledException` 仍翻译为 `ProviderException(ProviderErrorKind.Cancelled)`。

## 4. 新增断言实测

| 层 | 断言名 | 回读 / 断言口径 | 实测 |
| --- | --- | --- | --- |
| 契约 | `CancelInterruptsAndLeavesSessionReusable` | 递归 CTE 慢查询，令牌 120ms 后取消；断言中断归类为 `Cancelled`（或 `OperationCanceledException`）；取消后再跑快语句成功返回 | 389 无头 / 58 契约全绿；用例通过 |
| 契约 | `RepeatedCancelDoesNotThrowRaw` | 已取消令牌连跑两次慢查询，第二次不得抛裸异常；会话随后可复用 | 用例通过 |
| 契约 | `CommandTimeoutDoesNotHangProcess` | 命令超时设 1s 的慢语句不挂死进程，15s 宽松上限内返回（允许落到超时 / 取消翻译错误） | 用例通过 |
| 无头 | `ContinuationRunsOnUiThreadAndBusyResets` | 绑定 SQLite 会话执行 `select 1 as one`；断言执行完成后回调 `Dispatcher.UIThread.CheckAccess() == true`，`IsBusyForTest == false` | 用例通过 |

门禁记录：build 0 错误；Headless 389 过 / 0 失败 / 0 跳过；Ui 267 过 / 0 失败 / 0 跳过；Contract 58 过 / 0 失败；Core 730 过 / 0 失败；check-encoding 0 违规；check-doc-line-refs 基线外新漂移 0；CS1591 0 条。

## 5. 未覆盖与限制

- **SQLite 不强制命令超时**：Microsoft.Data.Sqlite 本地执行不在 `CommandTimeoutSeconds` deadline 自中断，慢查询要跑到语句结束才返回。契约测试只断言「不挂死」，不断言「1s 内被超时打断」。超时自中断仅对网络驱动（PG / MySQL / MSSQL）的服务端 / 命令超时路径成立，本轮远端不可达，未在真机复核。
- **取消中断延迟未量化**：CPU 密集语句在逐行读取之间才响应令牌；本批没有测取消延迟 P50 / P95，也没有断言中断必须在某个毫秒数内完成。
- **远端驱动路径未跑**：`10.0.0.10:54321 / 33306 / 31433` TCP 不可达，Npgsql / MySql / SqlClient 下的 `Cancel()` 与超时翻译本轮未验证；待网络恢复后在真机补对应契约用例。
- **同步阻塞为间接覆盖**：执行全程 `await` 编排，未对 `.Result` / `.Wait()` 做静态扫描；无头用例等待语句不空转、回调回到 UI 线程，间接佐证未同步阻塞 UI。
- **参数化 / 脚本批量路径**：本批断言走单条语句路径；脚本多结果集与参数对话框内的取消 / 超时行为未单独覆盖。

## 6. 复现命令

```powershell
dotnet build DataSurf.slnx -c Debug
dotnet test tests/DataSurf.ContractTests/DataSurf.ContractTests.csproj --filter "FullyQualifiedName~CancelTimeoutTests"
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj --filter "FullyQualifiedName~CancelTimeoutUiThreadHeadlessTests"
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj --filter "FullyQualifiedName~ShellCancelTimeoutHeadlessTests"
dotnet test tests/DataSurf.Core.Tests/DataSurf.Core.Tests.csproj --filter "FullyQualifiedName~ExecutionPipelineTests"
```

## 7. 跟进补强（Shell 编排层剩余缺口）

#319 已交付会话层链接令牌 + 命令级 `DbCommand.Cancel()`、契约取消 / 复用 / 重复取消 / 超时不挂死、无头回调回 UI 线程与忙碌复位。本轮复核 Shell 编排层后，补以下仍未贯通的缺口：

- **备选执行入口原先不接取消源**：多行 / 选中 / 片段 / 光标直跑入口原先各自只置忙碌态、向管道或会话传 `CancellationToken.None`，停止按钮对这些路径的在飞语句无效。现与主入口复用同一 `BeginExecution()` 取消源，令牌下传管道 / 会话，并补 `OperationCanceledException` 分支复位忙碌态。
- **三个网格入口的生命周期收口**：结果主执行、脚本逐条执行、下一批分页原先各自建 `CancellationTokenSource` 与超时定时器；抽出 `BeginExecution()` / `EndExecution()` 统一忙标记、取消源、超时定时器与收尾释放，避免各入口重复一份易漂移的生命周期代码。
- **超时分类识别补全**：Shell 超时分支原先只在「计时触发且归类为 `Cancelled`」时提示超时；补识别 `ProviderErrorKind.Timeout`，驱动按超时上报的错误不再落到通用失败文案。
- **SQLite 中断归类**：`SQLITE_INTERRUPT`（错误码 9）原先落到 `Unknown`，现映射为 `ProviderErrorKind.Cancelled`，与其它关系型驱动的取消口径对齐。
- **管道令牌贯通断言**：补管道层断言，确认令牌透传到会话、外部取消时会话侧能观察到取消请求。

### 7.1 本轮新增断言实测

| 层 | 断言名 | 回读 / 断言口径 | 实测 |
| --- | --- | --- | --- |
| 无头 | `CancelInterruptsInFlightAndBusyResets` | 假会话阻塞在令牌上；进入忙碌后点停止，断言令牌已取消、忙碌态复位、无半成品结果集、回调在 UI 线程；重复取消不抛裸异常 | 用例通过 |
| 无头 | `TimeoutDeadlineResetsThenQuickStatementRecovers` | 超时 1s 的假会话阻塞在令牌；断言到点后忙碌态复位，随后快语句正常返回结果 | 用例通过 |
| 管道 | `PassesCancellationTokenToSession` | 管道把调用方令牌原样交给会话 | 用例通过 |
| 管道 | `CancelledTokenPropagatesToSession` | 令牌取消后，阻塞在令牌上的会话观察到取消请求并抛取消异常 | 用例通过 |

门禁记录（本轮复核）：build 0 错误 / 0 警告；Headless 391 过 / 0 失败；Core 732 过 / 0 失败；Contract 65 过 / 0 失败；check-encoding 0 违规；check-doc-line-refs 基线外新漂移 0。

### 7.2 仍未覆盖（承接第 5 节）

- 备选执行入口在 PG / MySQL / MSSQL / Redis 真机驱动下的取消中断与超时翻译，远端探针仍不可达，未在真机复核。
- 参数确认对话框等待期、连接打开阶段的取消线程归属未单独覆盖。
- 关闭查询页签连带取消在飞语句的链路当前未接线。
- SQLite 嵌入式驱动的长查询中断响应在 CI 内无法确定性驱动，本轮仍只断言不挂死，不断言中断延迟。
