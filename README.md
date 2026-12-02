# DataSurf

面向智能体协作的轻量数据库工作台（PostgreSQL / SQLite / Redis），NativeAOT 单文件交付，人类经界面、智能体经 MCP 与 CLI 使用同一套能力。

架构与功能规格见 `docs/`（architecture.md v3.1、features.md v2.7）。

## M0 技术验证

八个问题，全部已用真实产物回答，跑在三条 CI 工作流上：

| 项 | 判据 | 结论 |
| --- | --- | --- |
| .NET 11 + Avalonia 12 AOT | 三平台产物能启动并跑通自检 | 通过，win 22.6 MB / linux 24.5 MB / osx 19.5 MB，IL 告警 0 |
| AvaloniaEdit 在 Avalonia 12 与 AOT 下 | 能编译、能启动、能标色、能弹补全 | 通过，`Avalonia.AvaloniaEdit` 12.0.0；补全列表三平台都能渲染 |
| 结构检查能否支撑体验 | `where nsme = '111'` 标出并建议 `name` | 通过；接真实 PG 元数据后同样只报一处 |
| 检查耗时 | 单条语句 P95 不超过 100 ms | 通过：12 KB 为 2.9–8.9 ms；48 KB 已贴边缘（45–69 ms） |
| 三个 provider 最小连通 | 各跑通一条真实操作 | 通过，PG 19 / Redis 8.12 / SQLite 3.53 |
| Redis 官方客户端 AOT | 连得上、读写与订阅都能用 | 通过，RESP2 与 RESP3 双协议；INFO 需显式开管理命令 |
| MCP SDK 在 AOT 下 | 能起 stdio 服务并返回工具清单 | 通过，但必须显式保留工具类型，否则静默无工具 |
| 元数据成本 | 拉一次列元数据要多久 | 同机 15 ms、跨网 748 ms，差值全在连接建立，必须缓存 |
| SSH 隧道 | AOT 下能建隧道、两种认证、拒绝错主机 | 通过，SSH.NET 2026.0.1；口令与密钥认证、经隧道查库、错指纹拒绝、端口回收全过，IL 告警 0 |

复现方式：`aot-probe.yml`（三平台功能断言）、`drivers-aot.yml`（三驱动 + MCP）、`redis-aot.yml`（双协议）、`editor-pg.yml`（真实元数据与耗时）、`ssh-aot.yml`（隧道五问）。截图证据在 `probe/screenshots/`。

## probe/

M0 的验证工程，产品代码不从这里长出来：

- `EditorProbe`：Avalonia 12 + Avalonia.AvaloniaEdit 12 的最小窗口，含结构检查、诊断标色、补全弹层、真实 PG 元数据接入与耗时基线。
- `DriversProbe`：Npgsql / Microsoft.Data.Sqlite / MCP SDK 的 AOT 连通性。
- `RedisProbe`：StackExchange.Redis 的 PING、读写、发布订阅、双协议与服务端信息。
- `SshProbe`：SSH.NET 的隧道建立、口令与密钥认证、host key 校验与端口回收；`probe/ssh/Dockerfile` 是配套的 sshd 镜像。
