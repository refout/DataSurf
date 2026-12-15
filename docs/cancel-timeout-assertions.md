# 取消 / 超时与 UI 线程断言（#43）

## 1. 背景与口径

对应 backlog 条目 #43：核对命令取消是否真中断在飞语句、取消 / 超时后界面是否回到可交互、回调改 UI 是否落在 UI 线程且不同步阻塞 UI。本批分两层：本机临时文件 SQLite 造慢查询，补无头 / 契约断言；远端 PG 19.0 / MySQL 8.4.13 / SQL Server 16.00.4315 三方言在新端口（PG 54322、MySQL 33307、MSSQL 31433）实跑中途 `DbCommand.Cancel()` 与命令超时，记录中断耗时、异常类型与消息、连接复用与进程退出。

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

### 4.1 远端三方言驱动路径实测（#43-B）

探针门控 `DS_REMOTE_PROBE=1`，原始记录 `artifacts/cancel-timeout-remote/result.md`。首批慢查询：PG `pg_sleep(30)`、MySQL `sleep(30)`、MSSQL `WAITFOR DELAY '00:00:30'`；取消在命令在飞约 300ms 后经 `DbCommand.Cancel()` 发出；超时 `CommandTimeout=2`。

| 方言 | 版本 / 端口 | 中途 Cancel 真中断 | Cancel→异常(ms) | Cancel 异常类型 / 消息 | 取消后可复用 | 命令超时返回 | 超时耗时(ms) | 超时异常类型 / 消息 | 进程正常 |
| --- | --- | ---: | ---: | --- | --- | --- | ---: | --- | --- |
| PostgreSQL | 19.0 / 54322 | 是 | 28 | `System.OperationCanceledException`：Query was cancelled | 是（复用取值 1） | 是 | 2020 | `Npgsql.NpgsqlException`：Exception while reading from stream | 是 |
| MySQL | 8.4.13 / 33307 | SLEEP 特例，见下 | 350 | 未抛驱动异常（`SLEEP` 返回 1） | 是（复用取值 1） | SLEEP 特例，见下 | 2038 | 未抛驱动异常（`SLEEP` 返回 1） | 是 |
| SQL Server | 16.00.4315.2 / 31433 | 是 | 20 | `Microsoft.Data.SqlClient.SqlException`：用户已取消操作（当前命令发生服务器错误，结果应被放弃） | 是（复用取值 1） | 是 | 2018 | `Microsoft.Data.SqlClient.SqlException`：执行超时已过期，完成操作之前已超时或服务器未响应 | 是 |

#### 4.1.1 MySQL 复测：真长扫描（非 SLEEP）

首批 MySQL 只用 `sleep(30)`，结论被 SLEEP 的服务端特例误导。复测探针 `RemoteMySqlCancelDiagnosticTests`（门控同上），原始记录 `artifacts/cancel-timeout-remote/mysql-diagnostic.md`。长扫描为 3000 行表 `md5` 笛卡尔积 `select count(*) from ds_cancel_scan a join ds_cancel_scan b where length(md5(concat(a.i, b.i))) > 0`，基线完整跑完约 18.3 s。

| MySQL 用例 | 超时(s) | 耗时(ms) | 抛异常 | 返回行 / 首值 | 异常链（外层 → 内层） | 取消后可复用 |
| --- | ---: | ---: | --- | --- | --- | --- |
| SLEEP(30) 中途 Cancel | 30 | 350 | 否 | 1 / 1 | — | 是 |
| SLEEP(30) CommandTimeout=2 | 2 | 2038 | 否 | 1 / 1 | — | 是 |
| 长扫描中途 Cancel | 30 | 335 | 是 | 0 / — | `OperationCanceledException: Query execution was interrupted` → `MySqlException 1317 QueryInterrupted (70100)` | 是 |
| 长扫描 CommandTimeout=2 | 2 | 2040 | 是 | 0 / — | `MySqlException CommandTimeoutExpired (Number=-1)` → `MySqlException 1317 QueryInterrupted (70100)` | 是 |

复测结论（三类可能逐条排除）：

- **令牌未下传（排除）**：会话骨架 `RelationalSession.ExecuteCoreAsync` 已把外部令牌交给链接令牌，异步读取与命令取消都挂在该令牌上；主控制台 / 选中 / 光标 / 脚本 / 分页入口复用同一执行取消源，令牌透传管道与会话。生产查询路径不存在令牌漏传。
- **Cancel 调用时机（排除）**：真长扫描在在飞约 300ms 调 `Cancel()`，335ms 内即中断并抛 1317，时机不是问题。
- **驱动 / 服务端 KILL 行为（已定位）**：`KILL QUERY` 只中断在飞语句、不断线程。对普通长扫描，中断后协议回 1317 QueryInterrupted，驱动经 `OperationCanceledException` / `CommandTimeoutExpired` 上报，连接可复用。`SLEEP` 是 MySQL 服务端特例：被 KILL 中断后 `SLEEP` 函数返回 1，不向协议抛 1317，驱动没有可上报的错误；这条边界不由 MySqlConnector 缺陷造成，也无法在客户端把它改成抛异常。
- **我方已补归类**：`CommandTimeoutExpired`（Number=-1）与 `QueryTimeout`（3024）原先落到 `Unknown`，现映射为 `ProviderErrorKind.Timeout`，与 SQL Server -2 口径对齐；1317 仍映射 `Cancelled`。

实测说明：

- PG 与 MSSQL 中途取消在数十毫秒内抛取消类异常，取消后同一连接再跑 `SELECT 1` 取回值 1，进程干净退出。
- PG 超时异常为 Npgsql 读流阶段通用错误，未拆出服务端 statement_timeout 与客户端命令超时两类；本机 SQLite 不强制命令超时（见下）。

门禁记录：build 0 错误；Headless 389 过 / 0 失败 / 0 跳过；Ui 267 过 / 0 失败 / 0 跳过；Contract 69 过 / 0 失败；Core 730 过 / 0 失败；check-encoding 0 违规；check-doc-line-refs 基线外新漂移 0；CS1591 0 条。

## 5. 未覆盖与限制

- **SQLite 不强制命令超时**：Microsoft.Data.Sqlite 本地执行不在 `CommandTimeoutSeconds` deadline 自中断，慢查询要跑到语句结束才返回。契约测试只断言「不挂死」，不断言「1s 内被超时打断」。超时自中断仅对网络驱动（PG / MySQL / MSSQL）的服务端 / 命令超时路径成立，三方已在新端口真机复核，MySQL 结论见 §4.1.1。
- **取消中断延迟未量化**：CPU 密集语句在逐行读取之间才响应令牌；本批没有测取消延迟 P50 / P95，也没有断言中断必须在某个毫秒数内完成。
- **MySQL SLEEP 边界（已定位，非缺陷）**：真长扫描上 MySQL 8.4.13 中途取消与 2s 命令超时都会中断并抛 1317 / CommandTimeoutExpired，连接可复用；仅 `SLEEP` 被 KILL 后返回 1、不抛 1317（MySQL 服务端特例，客户端无法改为抛异常）。`CommandTimeoutExpired` / `QueryTimeout` 已补归类为 `Timeout`，1317 归类 `Cancelled`。
- **同步阻塞为间接覆盖**：执行全程 `await` 编排，未对 `.Result` / `.Wait()` 做静态扫描；无头用例等待语句不空转、回调回到 UI 线程，间接佐证未同步阻塞 UI。
- **参数化 / 脚本批量路径**：本批断言走单条语句路径；脚本多结果集与参数对话框内的取消 / 超时行为未单独覆盖。

## 6. 复现命令

```powershell
dotnet build DataSurf.slnx -c Debug
dotnet test tests/DataSurf.ContractTests/DataSurf.ContractTests.csproj --filter "FullyQualifiedName~CancelTimeoutTests"
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj --filter "FullyQualifiedName~CancelTimeoutUiThreadHeadlessTests"
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj --filter "FullyQualifiedName~ShellCancelTimeoutHeadlessTests"
dotnet test tests/DataSurf.Core.Tests/DataSurf.Core.Tests.csproj --filter "FullyQualifiedName~ExecutionPipelineTests"
dotnet test tests/DataSurf.Providers.MySql.Tests/DataSurf.Providers.MySql.Tests.csproj --filter "FullyQualifiedName~MapErrorTests"

# 远端三方言取消 / 超时探针（DS_REMOTE_PROBE=1；连接串 / 主机 / 端口可用 DS_PG_CONN / DS_MYSQL_CONN / DS_MSSQL_CONN / DS_PROBE_HOST / DS_PG_PORT / DS_MYSQL_PORT / DS_MSSQL_PORT 覆盖）
$env:DS_REMOTE_PROBE = "1"
dotnet test tests/DataSurf.ContractTests/DataSurf.ContractTests.csproj --filter "FullyQualifiedName~RemoteCancelTimeoutProbeTests"
dotnet test tests/DataSurf.ContractTests/DataSurf.ContractTests.csproj --filter "FullyQualifiedName~RemoteMySqlCancelDiagnosticTests"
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
| provider | `TimeoutErrorsAreClassifiedAsTimeout` / `InterruptedQueryIsClassifiedAsCancelled` | `CommandTimeoutExpired` / `QueryTimeout` 归 `Timeout`；`QueryInterrupted` 归 `Cancelled` | 用例通过 |

门禁记录（本轮复核）：build 0 错误 / 0 警告；Headless 391 过 / 0 失败；Core 732 过 / 0 失败；Contract 65 过 / 0 失败；check-encoding 0 违规；check-doc-line-refs 基线外新漂移 0。

### 7.2 仍未覆盖（承接第 5 节）

- PG / MySQL / MSSQL 真机驱动下的取消中断与超时翻译已在新端口复核通过；MySQL 仅 `SLEEP` 特例不抛异常（见 §4.1.1）。Redis 未纳入本轮方言范围。
- 参数确认对话框等待期、连接打开阶段的取消线程归属未单独覆盖。
- 关闭查询页签连带取消在飞语句的链路当前未接线。
- SQLite 嵌入式驱动的长查询中断响应在 CI 内无法确定性驱动，本轮仍只断言不挂死，不断言中断延迟。
