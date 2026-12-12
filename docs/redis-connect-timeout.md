# Redis 连接不可达超时与多路复用器释放

## 1. 背景与现状

P2-6 错误态取证时，Redis 失败帧采到了错误文案，但采集进程被 150s 外部超时强杀（`timedOut=True exit=-1`）。回看自检日志：失败文案已回读、兜底位图已落盘、`UI_SHOT=PASS` 已打印，检查流程跑完后进程不退。

## 2. 根因

两层原因叠加：

1. **初始连接重试叠加拉长挂起**：StackExchange.Redis 默认 `ConnectRetry=3`，不可达时按 `ConnectTimeout` 反复尝试，重试等待叠加；`AbortOnConnectFail=true` 只控制「初始连接失败是否抛错」，并不减少重试次数。
2. **失败路径泄漏内部多路复用器**：`ConnectionMultiplexer.ConnectAsync` 抛错后，工厂没有持有该内部实例引用，失败路径不关闭、不释放；其后台重连与心跳定时器/线程继续驻留进程，导致自检链路跑完后进程不退。

## 3. 修法（`src/Providers/DataSurf.Providers.Redis/RedisProviderFactory.cs`）

连接阶段口径：

| 参数 | 值 | 说明 |
| --- | --- | --- |
| `AbortOnConnectFail` | `true` | 初始连接不可达即在连接阶段抛错，不保留后台无限重连 |
| `ConnectTimeout` | `5000` ms | 连接阶段等待上限 |
| `SyncTimeout` | `5000` ms | 同步命令等待上限 |
| `AsyncTimeout` | `5000` ms | 异步命令等待上限 |
| `ConnectRetry` | `1` | 初始连接只试一次，不做重试叠加 |
| `KeepAlive` | `30` s | 保活探测间隔 |

失败路径：工厂在 `ConnectAsync` 抛错后持有 `ConnectionMultiplexer` 引用，先 `CloseAsync()` 再 `Dispose()`，释放后台重连/心跳定时器与线程；释放阶段的次级异常被吞掉，不再向外抛。

## 4. 断言与实测

测试项目：`tests/DataSurf.Providers.Redis.Tests/RedisProviderTests.cs`。

| 断言 | 口径 | 实测 |
| --- | --- | --- |
| `Descriptor_UsesRedisId_SoDialectResolves` | 描述符标识 `redis`、显示名、能力位静态契约 | 通过 |
| `ClosedPort_FailsWithinTimeout_PrintsMeasuredElapsed` | `127.0.0.1:1`，实测耗时打印并断言 ≤8s | 2128 ms，通过 |
| `ClosedPort_ClassifiedUnreachable_InnerIsRedisConnectionException_AndHidesPassword` | 异常 `Kind == ProviderErrorKind.Unreachable`；内层 `RedisConnectionException`；`Message` 与 `ToString()` 均不含明文口令 | 约 2.1 s，通过 |
| `RealInstance_ConnectsAndPings_WhenConnectionProvided` | `DS_REDIS_CONN=10.0.0.10:63791`，连接后 `PingAsync` 成功；未设环境变量则跳过 | 探针诊断 214 ms；CI 未设变量跳过 |

补充诊断（临时控制台，不入库）：不可达地址 `10.0.0.10:63999` 2.52s 抛 `Unreachable`，进程干净退出。

## 5. 未覆盖项

- **认证失败路径**：探针 `63791` 未开口令，错口令被服务端忽略，无法复现 AUTH 失败；认证失败归类（`Authentication` 还是 `Unreachable`）未测。
- **集群 / 哨兵 / 分片**：仅测 standalone 单节点，拓扑切换场景未覆盖。
- **取消令牌**：StackExchange.Redis 3.4.35 的 `ConnectAsync` 无 `CancellationToken` 重载，`OpenAsync` 入口先做 `ThrowIfCancellationRequested()`，驱动内部连接不可被令牌中途取消。
- **进程级驻留复现**：后台重连线程驻留未在 Avalonia 自检链路重放；释放路径以代码审查与驱动 `Dispose` 契约为准，后续若再遇进程不退需按本口径复跑。

## 6. 落点

- 生产改动：`src/Providers/DataSurf.Providers.Redis/RedisProviderFactory.cs`（连接配置、失败路径释放）。
- 测试：`tests/DataSurf.Providers.Redis.Tests/`（新增工程与用例，`DS_REDIS_CONN` 门控真实探针）。
- 错误态帧矩阵与观察项见 `docs/p26-error-states.md` §5 R4。
