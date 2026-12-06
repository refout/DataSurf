# DSRC-SEC 数据源安全与隧道加固报告

- 分支：`wt/dsrc-sec`（基于 `origin/main` = `baea2ab`），PR base `main`
- worktree：`C:\ds-wt-dsrc-sec`
- 自检门控：`DS_UI_DSRCSEC=1`
- 自检输出（本机实跑）：`DSRCSEC ssh=0 ssl=1 proxy=0 cred=1 timeout=1 checked=5`

## 1. 范围与边界

改动仅限：`Connections/**`（自检块）、`Abstractions/**`（TLS 枚举/提示）、`Core/Connections/**`、`Core/Tunneling/**`、`Core/SessionHost.cs`、各关系库 Provider 工厂与关系库会话。
未触碰：`Grid/**`、`Schema/**`、`Shell/SettingsWindow*`；`TestConnection` 语义未改。

## 2. 总览（每项：已实现带证据 / 标不做 + 理由）

| 能力 | 状态 | 本机证据 | 备注 |
| --- | --- | --- | --- |
| SSH 密码认证 | 代码已实现；本机未跑通 | CI `ssh-aot.yml` SshProbe `PASS password_auth` | 本机无 sshd / 无 Docker，见 §5.1 |
| SSH 私钥认证 | 代码已实现；本机未跑通 | CI `PASS key_auth` | 同上 |
| SSH 私钥 + passphrase | 代码已实现（`PrivateKeyFile(key, passphrase)`） | 缺加密密钥夹具，未独立验证 | 见 §5.1 未达标 |
| SSH 断开回落 | 代码已实现（隧道随会话 DisposeAsync 回收；错误归类 Unreachable） | 单测 `TunneledSessionTests` | 见 §5.1 |
| PG `sslmode` 全档位 | 已实现 | 单测 `TlsMappingTests` 五档映射 | disable/prefer/require/verify-ca/verify-full |
| MySQL `SslMode` 全档位 | 已实现 | 单测五档映射 | None/Preferred/Required/VerifyCA/VerifyFull |
| SQL Server `Encrypt` 全档位 | 已实现 | 单测四档映射 | Optional/Mandatory/Strict；不支持按文件给证书 |
| verify-ca 自签失败原因 | 已实现提示文案 | 单测 `VerifyCA_SelfSignedFailure_ExplainsRootCauseWithoutIgnoreHint` | 未连真实自签服务，见 §5.2 |
| HTTP/SOCKS 代理生效 | 已实现；SOCKS5 回环桩端到端跑通 | 单测 `ProxyTunnelLoopbackTests` | HTTP CONNECT 握手同路径，未起外部代理 |
| 凭据不落 connections.json 明文 | 已实现并扩到 MySQL/SqlServer | 单测 `SavedConnection_PlaintextPassword_IsNotInConnectionsFile` + 自检 `DSRCSEC_CRED file_leak=0` | 见 §4 |
| 连接超时 / 命令超时 | 已实现 | CLI `connect-timeout.log`；单测 builder 超时断言 | 见 §6 |
| 连接建立可取消 | SSH 链路已传取消令牌并在取消时释放客户端 | 单测 `SshTunnel_AlreadyCancelledToken_ThrowsCancelled` | 代理链路取消受超时边界约束，见 §6 |

## 3. 测试结果

全量 `dotnet test DataSurf.slnx`：**626 通过 / 0 失败**（架构 7、契约 37、Core 355、MySQL 17、SqlServer 15、Sql 结构 44、UI 151）。

本批新增单测 24 个：

- Core `DsrcSecSecurityTests`：PG/MySQL/SqlServer 密钥拆分往返；三种关系库落盘后 `connections.json` 无密码明文；TLS `Disable`/`VerifyCA` 持久化往返；SSH 已取消令牌抛 `Cancelled`。
- Core `ProxyTunnelLoopbackTests`：回环 SOCKS5 桩代理 + 回显目标，经 `ProxyTunnel` 转发收发一致。
- Contract `TlsMappingTests`：PG 五档 → Npgsql `SslMode`；PG 连接超时进 builder；verify-ca 自签失败提示不含“忽略证书”。
- MySQL 测试：五档 → `MySqlSslMode`；连接超时进 builder。
- SqlServer 测试：四档 → `Encrypt`/`TrustServerCertificate`；连接超时进 builder。

## 4. 凭据存储最终方案

- 落盘分两个文件：`connections.json` 只存连接串（密码已拆出），`credentials.json` 单独存凭据条目，条目带 `protected` 标记。
- 拆分器 `ConnectionSecretSplitter` 本批从仅 PostgreSQL/Redis 扩到 MySQL、SqlServer（统一按 `Password` 键拆/合）。
- 保护层 `SecretBox`：
  - Windows：DPAPI `ProtectedData.Protect/Unprotect`，`CurrentUser` 作用域，换账户解不开。
  - 非 Windows：无等价系统设施，退化为 0600 权限 base64，`protected=false` 如实标注；不自制加密冒充安全。
- 异常消息与自检回显不含密码：三库错密码失败原文见 §7，扫描无 `wrong-pass-0000` 泄漏。
- 未做：跨平台 keyring（Linux Secret Service / macOS Keychain）抽象封装——当前仅 Windows DPAPI + Linux 明文标注，理由：本批边界限定凭据抽象收口，keyring 原生绑定留后续批次。

## 5. 未达标 / 不做项及理由

### 5.1 SSH 隧道（本机证据不足）

- 本机环境探测：无 `docker`、无运行中的 sshd、远端 `10.0.0.10:22` 不可达；因此无法在本机起真实 SSH 目标跑密码/私钥/passphrase 三认证。
- 现有 CI `.github/workflows/ssh-aot.yml`（ubuntu runner + `linuxserver/openssh-server` 等价镜像 + postgres:17 service）已覆盖：密码认证、私钥认证、host key 不符拒绝、转发端口回收、隧道后 PG 查询（`TUNNEL_PG=1/`、`PASS password_auth/key_auth/hostkey_reject/port_released`）。
- 本批**未在 CI 增加**：私钥 + passphrase 夹具、隧道后 MySQL 查询、断连实时回落截图。理由：CI 无 MySQL service、本地无法回跑校验 workflow 改动，避免提交未验证的流水线变更。
- 代码侧：`SshTunnel` 已支持密码 / 私钥 / 私钥+passphrase / 键盘交互 OTP；`SessionHost.OpenAsync` 把取消令牌与连接超时传入隧道。

### 5.2 SSL/TLS

- 未连真实自签 PG/MySQL 服务做 verify-ca 握手失败实测；现有探针库均为常规直连。verify-ca 失败路径由 `TlsFailureHint.Explain` 单测覆盖文案与归类。
- SQL Server：驱动只认系统证书库，按文件给根/客户端证书直接拒绝（`ProviderErrorKind.Authentication`），不降级为不校验。

### 5.3 代理

- 未起外部 HTTP/SOCKS 代理做真实出网转发；本机回环桩仅验证 SOCKS5 握手与转发闭环。HTTP CONNECT 实现同 `ProxyTunnel`，未单独桩测。

## 6. 超时与取消

- 连接超时：`ConnectTimeoutSeconds` 写入各驱动 builder（Npgsql `Timeout`、MySql `ConnectionTimeout`、SqlClient `ConnectTimeout`）；隧道阶段超时由 `SessionHost.TunnelTimeout(profile)` 传入 SSH/代理。
- 命令超时：`CommandTimeoutSeconds` 经工厂灌入 `RelationalSession.CommandTimeoutSeconds`，执行前在 `DbCommand.CommandTimeout` 上生效；null 走驱动默认，0 表示不限时。
- 取消：`OpenAsync` 链路全程传 `CancellationToken`；SSH 连接包在 `Task.Run(..., ct)` 中，取消时释放 SSH 客户端并抛 `ProviderException(Cancelled)`。代理握手为同步阻塞，取消依赖连接超时边界回收，未做中途 socket 硬断开。
- 本机超时实测（`connect-timeout.log`）：不可达地址 `10.255.255.1:5432`，2s 超时，归类 `ProviderException: 连接超时，检查地址与网络`；自检阶段 `elapsed=2.0s kind=Unreachable`。

## 7. 真实连接证据（四库直连，探针库 `10.0.0.10`）

成功与失败原文均来自 CLI `selftest`，日志存于本目录。

| 库 | 成功 | 错密码失败原文 |
| --- | --- | --- |
| PostgreSQL | `PASS ping (postgres)` / `PASS query (value=1)` / `PASS containers (3)` / `DS_SELFTEST=PASS` | `ProviderException: password authentication failed for user "postgres"` |
| MySQL | `PASS ping (mysql)` / `PASS query (value=1)` / `PASS containers (1)` / `DS_SELFTEST=PASS` | `ProviderException: Access denied for user 'root'@'10.0.0.19' (using password: YES)` |
| SQL Server | `PASS ping (sqlserver)` / `PASS query (value=1)` / `PASS containers (1)` / `DS_SELFTEST=PASS` | `ProviderException: Login failed for user 'sa'.` |
| SQLite | 无密码通道，不参与凭据/认证证据 | — |

失败日志扫描：`pg-fail.log`、`mysql-fail.log`、`sqlserver-fail.log` 均不含测试用错密码 `wrong-pass-0000`。

## 8. 产物清单

- `artifacts/dsrc-sec/dsrc-sec-report.md`（本报告）
- `artifacts/dsrc-sec/probe-evidence.md`（三库成功/失败/超时原始输出汇总）
- `artifacts/dsrc-sec/desktop-main.png`（桌面自检后主窗口 1000×620）
- 本地工作产物（`*.log` 被 .gitignore 忽略，未入库，同目录留存）：`pg-success.log`、`pg-fail.log`、`mysql-success.log`、`mysql-fail.log`、`sqlserver-success.log`、`sqlserver-fail.log`、`connect-timeout.log`、`test-run.log`

## 9. 自检原始输出

```
DSRCSEC_CRED file_leak=0 credentials=1
DSRCSEC_AUTH_FAIL=ProviderException:password authentication failed for user "postgres" leak=0
DSRCSEC_SSL=成功=PostgreSQL 失败=ProviderException:password authentication failed for user "postgres"
DSRCSEC_TIMEOUT elapsed=2.0s kind=Unreachable
DSRCSEC_TIMEOUT=ProviderException:连接超时，检查地址与网络
DSRCSEC_SSH=SKIP:DS_SSH_HOST 未设置；本地无 sshd/容器，SSH 三认证证据见 CI SshProbe 与报告
DSRCSEC_PROXY=SKIP:DS_PROXY_HOST 未设置；本地无代理，代理握手证据见单测与报告
DSRCSEC ssh=0 ssl=1 proxy=0 cred=1 timeout=1 checked=5
```
