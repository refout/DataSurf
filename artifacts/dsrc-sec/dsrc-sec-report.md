# DSRC-SEC 数据源安全与隧道加固报告

- 分支：`wt/dsrc-sec`（基于 `origin/main` = `baea2ab`），PR #31 base `main`
- worktree：`C:\ds-wt-dsrc-sec`
- 自检门控：`DS_UI_DSRCSEC=1`
- 自检输出（本机实跑）：`DSRCSEC ssh=0 ssl=1 proxy=0 cred=1 timeout=1 checked=5`

> 说明：桌面自检里 `ssh=0 / proxy=0` 是门控跳过（未设置 `DS_SSH_HOST`/`DS_PROXY_HOST`，自检进程不起 sshd/代理），不代表能力未实现。SSH、HTTP 代理、TLS 各档位的本机真实证据由独立头探针 `probe/DsrcSecProbe` 跑出，原文见 §7、§8、§9 与同目录 `*.log`。

## 1. 范围与边界

改动仅限：`Connections/**`（自检块）、`Abstractions/**`（TLS 枚举/提示）、`Core/Connections/**`、`Core/Tunneling/**`、`Core/SessionHost.cs`、各关系库 Provider 工厂与关系库会话。
未触碰：`Grid/**`、`Schema/**`、`Shell/SettingsWindow*`；`TestConnection` 语义未改。

## 2. 总览（每项：已实现带证据 / 标不做 + 理由）

| 能力 | 状态 | 本机证据 | 备注 |
| --- | --- | --- | --- |
| SSH 密码认证 | 代码已实现；本机未跑通 | CI `ssh-aot.yml` SshProbe `PASS password_auth` | 本机无本地账户口令，见 §5.1 |
| SSH 私钥认证 | 已实现并本机跑通 | `ssh-key-pg.log` / `ssh-key-mysql.log`：`PASS provider=postgres value=1`、`PASS provider=mysql value=1` | 用户级 sshd `127.0.0.1:2222` |
| SSH 私钥 + passphrase | 已实现并本机跑通 | `ssh-pw-pg.log` / `ssh-pw-mysql.log`：`PASS provider=postgres value=1`、`PASS provider=mysql value=1` | 加密临时私钥，口令 `probe-pass-123` |
| SSH 断开回落 | 已实现并本机实测 | `ssh-down.log`：`FAIL ProviderException: SSH 隧道未建立：127.0.0.1:2222 → 10.0.0.10:54321，One or more errors occurred. (由于目标计算机积极拒绝，无法连接。)` | kill sshd 后连接状态正确回落为 `Unreachable/ProviderException` |
| PG `sslmode` 全档位 | 已实现 | 单测 `TlsMappingTests` 五档映射；本机实测 §8.1 | disable/prefer/require/verify-ca/verify-full |
| MySQL `SslMode` 全档位 | 已实现 | 单测五档映射；本机实测 §8.2 | None/Preferred/Required/VerifyCA/VerifyFull |
| SQL Server `Encrypt` 全档位 | 已实现 | 单测四档映射；本机实测 §8.3 | Optional/Mandatory/Strict；不支持按文件给证书 |
| verify-ca 自签失败原因 | 已实现提示文案 | 单测 `VerifyCA_SelfSignedFailure_ExplainsRootCauseWithoutIgnoreHint`；本机实测 MySQL/SqlServer 拒绝原文见 §8 | 探针 PG 未开 SSL，链校验未走到，见 §5.2 |
| HTTP 代理生效 | 已实现并本机跑通 | `proxy-http-pg.log`：`PASS provider=postgres value=1`（本地 HTTP CONNECT 桩 `127.0.0.1:11080` → `10.0.0.10:54321`） | SOCKS5 回环桩端到端由单测 `ProxyTunnelLoopbackTests` 覆盖 |
| SOCKS5 代理生效 | 已实现 | 单测 `ProxyTunnelLoopbackTests`：回环 SOCKS5 桩 + 回显目标，经 `ProxyTunnel` 转发收发一致 | — |
| 凭据不落 connections.json 明文 | 已实现并扩到 MySQL/SqlServer | 单测 `SavedConnection_PlaintextPassword_IsNotInConnectionsFile` + 自检 `DSRCSEC_CRED file_leak=0` | 见 §4 |
| 连接超时 / 命令超时 | 已实现 | CLI `connect-timeout.log`；单测 builder 超时断言 | 见 §6 |
| 连接建立可取消 | SSH 链路已传取消令牌并在取消时释放客户端 | 单测 `SshTunnel_AlreadyCancelledToken_ThrowsCancelled` | 代理链路取消受超时边界约束，见 §6 |

## 3. 测试结果

全量 `dotnet test DataSurf.slnx`：**628 通过 / 0 失败**（架构 7、契约 37、Core 357、MySQL 17、SqlServer 15、Sql 结构 44、UI 151）。

本批单测共 26 个：

- Core `DsrcSecSecurityTests`：PG/MySQL/SqlServer 密钥拆分往返；三种关系库落盘后 `connections.json` 无密码明文；TLS `Disable`/`VerifyCA` 持久化往返；SSH 已取消令牌抛 `Cancelled`。
- Core `TunnelTests`：既有 PG/Redis 隧道目标解析与回环改写；本轮新增 `MySqlTargetAndRewrite`、`SqlServerCommaPortTargetAndRewrite`（MySQL `Server`/`Host` 默认 3306；SqlServer `Server` 支持 `host,port` 逗号端口，默认 1433）。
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

### 5.1 SSH 密码认证（仍未本机实测）

- 私钥、私钥+passphrase、断连回落已在本机用户级 sshd 跑通（§7.1）。
- **密码认证本机无法造**：当前 Windows 账户没有可用于非管理员 sshd 口令登录的本地账户口令，不伪造成功。口径仍是 CI `.github/workflows/ssh-aot.yml`（ubuntu runner + `linuxserver/openssh-server` 等价镜像 + postgres:17 service）覆盖：`PASS password_auth/key_auth/hostkey_reject/port_released`。
- 代码侧：`SshTunnel` 已支持密码 / 私钥 / 私钥+passphrase / 键盘交互 OTP；`SessionHost.OpenAsync` 把取消令牌与连接超时传入隧道。

### 5.2 SSL/TLS 链校验（受探针库限制，非代码未实现）

- 探针 PG（`10.0.0.10:54321`）未开启 SSL：`require/verify-ca/verify-full` 都在 TLS 协商阶段失败，拿不到真实证书链；因此 **PG 的 verify-ca/verify-full 链校验握手失败未在本机实测**，现有证据是协商阶段拒绝 + 驱动/映射单测覆盖。要补这一证据，需要一台开启 SSL、可签发受信 CA 的 PG 服务（留后续批次或 CI service）。
- 本机已用一份无关自签 CA（CN=`unrelated-ca-O9X`）参与 verify-ca 场景；因探针 PG 未提供 TLS，校验停在协商前，未到“证书链不匹配”这一步。
- MySQL `verify-ca/verify-full` 本机失败于 `SSL Authentication Error`；SqlServer `require/verify-ca` 失败于“证书链由不受信任的颁发机构颁发”，`verify-full` Strict 被远端强制关闭。原文见 §8。
- SQL Server：驱动只认系统证书库，按文件给根/客户端证书直接拒绝（`ProviderErrorKind.Authentication`），不降级为不校验。

### 5.3 代理证据形态

- HTTP CONNECT 用本地 PowerShell `TcpListener` 桩转发到探针 PG 跑通一次（§7.2）；SOCKS5 由回环桩单测覆盖。
- 隧道/断连/代理/TLS 证据均为头探针控制台日志（§8、§9），没有隧道态 UI 截图；桌面主窗口截图 `desktop-main.png` 为直连自检态。

### 5.4 其他不做项

- 代理握手为同步阻塞，取消依赖连接超时边界回收，未做中途 socket 硬断开（见 §6）。
- 未在本批 CI 增加私钥+passphrase 夹具、隧道后 MySQL service、断连实时回落截图：CI 无 MySQL service、本地无法回跑校验 workflow 改动，避免提交未验证的流水线变更。

## 6. 超时与取消

- 连接超时：`ConnectTimeoutSeconds` 写入各驱动 builder（Npgsql `Timeout`、MySql `ConnectionTimeout`、SqlClient `ConnectTimeout`）；隧道阶段超时由 `SessionHost.TunnelTimeout(profile)` 传入 SSH/代理。
- 命令超时：`CommandTimeoutSeconds` 经工厂灌入 `RelationalSession.CommandTimeoutSeconds`，执行前在 `DbCommand.CommandTimeout` 上生效；null 走驱动默认，0 表示不限时。
- 取消：`OpenAsync` 链路全程传 `CancellationToken`；SSH 连接包在 `Task.Run(..., ct)` 中，取消时释放 SSH 客户端并抛 `ProviderException(Cancelled)`。代理握手为同步阻塞，取消依赖连接超时边界回收，未做中途 socket 硬断开。
- 本机超时实测（`connect-timeout.log`）：不可达地址 `10.255.255.1:5432`，2s 超时，归类 `ProviderException: 连接超时，检查地址与网络`；自检阶段 `elapsed=2.0s kind=Unreachable`。

## 7. 本机 SSH 隧道与代理实测（用户级 sshd + 本地桩）

### 7.1 SSH 隧道（sshd `127.0.0.1:2222`，用户 `xizxi`）

现场（非仓库产物，不提交）：临时目录 `%TEMP%\ds-sshd\`；host key `host_key`（ed25519）；客户端私钥 `client_key`（无口令）、`client_key_pw`（口令 `probe-pass-123`）；两份公钥写入临时 `authorized_keys`；`sshd_config`：`Port 2222`、`ListenAddress 127.0.0.1`、`PubkeyAuthentication yes`、`PasswordAuthentication no`、`StrictModes no`、`Subsystem sftp internal-sftp`；`sshd.exe -D -f sshd_config` 常驻。

| 场景 | 目标 | 日志 | exit | 原文 |
| --- | --- | --- | --- | --- |
| 私钥认证 → PG | 隧道后 `10.0.0.10:54321`，`select 1` | `ssh-key-pg.log` | 0 | `PASS provider=postgres value=1` |
| 私钥认证 → MySQL | 隧道后 `10.0.0.10:33306`，`select 1` | `ssh-key-mysql.log` | 0 | `PASS provider=mysql value=1` |
| 私钥+passphrase → PG | 同上，加密私钥 | `ssh-pw-pg.log` | 0 | `PASS provider=postgres value=1` |
| 私钥+passphrase → MySQL | 同上，加密私钥 | `ssh-pw-mysql.log` | 0 | `PASS provider=mysql value=1` |
| 断连回落 | kill sshd 后再连 PG | `ssh-down.log` | 1 | `FAIL ProviderException: SSH 隧道未建立：127.0.0.1:2222 → 10.0.0.10:54321，One or more errors occurred. (由于目标计算机积极拒绝，无法连接。)` |

### 7.2 HTTP CONNECT 代理（本地桩）

- 桩：PowerShell `TcpListener` 监听 `127.0.0.1:11080`，解析 CONNECT 请求后逐字节转发到 `10.0.0.10:54321`，回 `HTTP/1.1 200 Connection established`。
- 结果（`proxy-http-pg.log`）：exit=0，`PASS provider=postgres value=1`。
- 不走代理的对照即 §7.1/§8 的直连场景；代理字段未填时 `ProxyOptions=null`，`SessionHost` 不起代理链路。

## 8. TLS 各档位本机实测（探针库 `10.0.0.10`）

探针 `probe/DsrcSecProbe` 经环境变量 `TLS_MODE`（disable/require/verify-ca/verify-full）、`TLS_ROOT_CERT` 组装 `TlsOptions`，走真实 `SessionHost.OpenAsync`。成功打 `PASS`，失败打 `FAIL <异常类型>: <原文>`。

### 8.1 PostgreSQL（`datasurf_probe` @ `10.0.0.10:54321`）

| 档位 | 日志 | exit | 原文 |
| --- | --- | --- | --- |
| `disable` | `pg-disable.log` | 0 | `PASS provider=postgres value=1` |
| `require` | `pg-require.log` | 1 | `FAIL ProviderException: SSL connection requested. No SSL enabled connection from this host is configured.` |
| `verify-ca`（无关 CA `unrelated-ca-O9X`） | `pg-verify-ca.log` | 1 | `FAIL ProviderException: 服务端未提供 TLS，无法做完全校验。请改用「要求加密」或「优先」模式，或联系管理员开启 TLS。原始错误：SSL connection requested. No SSL enabled connection from this host is configured.` |
| `verify-full` | `pg-verify-full.log` | 1 | `FAIL ProviderException: 服务端未提供 TLS，无法做完全校验。请改用「要求加密」或「优先」模式，或联系管理员开启 TLS。原始错误：SSL connection requested. No SSL enabled connection from this host is configured.` |

> 探针 PG 未开 SSL：三档加密都停在协商阶段，**未走到证书链校验**（区别见 §5.2）。

### 8.2 MySQL（`datasurf_probe` @ `10.0.0.10:33306`）

| 档位 | 日志 | exit | 原文 |
| --- | --- | --- | --- |
| `disable` | `mysql-disable.log` | 0 | `PASS provider=mysql value=1` |
| `require` | `mysql-require.log` | 0 | `PASS provider=mysql value=1` |
| `verify-ca`（无关 CA） | `mysql-verify-ca.log` | 1 | `FAIL ProviderException: SSL Authentication Error` |
| `verify-full` | `mysql-verify-full.log` | 1 | `FAIL ProviderException: SSL Authentication Error` |

### 8.3 SQL Server（`datasurf_probe` @ `10.0.0.10,31433`）

| 档位 | 日志 | exit | 原文 |
| --- | --- | --- | --- |
| `disable` | `sqlserver-disable.log` | 0 | `PASS provider=sqlserver value=1` |
| `require` | `sqlserver-require.log` | 1 | `FAIL ProviderException: 已成功与服务器建立连接，但是在登录过程中发生错误。 (provider: SSL 提供程序, error: 0 - 证书链是由不受信任的颁发机构颁发的。)` |
| `verify-ca` | `sqlserver-verify-ca.log` | 1 | `FAIL ProviderException: 已成功与服务器建立连接，但是在登录过程中发生错误。 (provider: SSL 提供程序, error: 0 - 证书链是由不受信任的颁发机构颁发的。)` |
| `verify-full`（Strict） | `sqlserver-verify-full.log` | 1 | `FAIL ProviderException: 由于登录前的连接初始化过程中发生错误，客户端无法建立连接。可能的原因包括: 客户端尝试连接到不受支持的 SQL Server 版本；服务器太忙，无法接受新连接；或服务器上存在资源限制(内存不足或允许的最大连接数)。 (provider: SSL 提供程序, error: 0 - 远程主机强迫关闭了一个现有的连接。)` |

## 9. 真实直连证据（四库直连，探针库 `10.0.0.10`）

成功与失败原文均来自 CLI `selftest`，日志存于本目录。

| 库 | 成功 | 错密码失败原文 |
| --- | --- | --- |
| PostgreSQL | `PASS ping (postgres)` / `PASS query (value=1)` / `PASS containers (3)` / `DS_SELFTEST=PASS` | `ProviderException: password authentication failed for user "postgres"` |
| MySQL | `PASS ping (mysql)` / `PASS query (value=1)` / `PASS containers (1)` / `DS_SELFTEST=PASS` | `ProviderException: Access denied for user 'root'@'10.0.0.19' (using password: YES)` |
| SQL Server | `PASS ping (sqlserver)` / `PASS query (value=1)` / `PASS containers (1)` / `DS_SELFTEST=PASS` | `ProviderException: Login failed for user 'sa'.` |
| SQLite | 无密码通道，不参与凭据/认证证据 | — |

失败日志扫描：`pg-fail.log`、`mysql-fail.log`、`sqlserver-fail.log` 均不含测试用错密码 `wrong-pass-0000`。

## 10. 产物清单

- `artifacts/dsrc-sec/dsrc-sec-report.md`（本报告）
- `artifacts/dsrc-sec/probe-evidence.md`（直连成功/失败/超时 + 本轮 SSH/代理/TLS 原始输出汇总）
- `artifacts/dsrc-sec/desktop-main.png`（桌面自检后主窗口 1000×620）
- 头探针源码：`probe/DsrcSecProbe/DsrcSecProbe.csproj`、`probe/DsrcSecProbe/Program.cs`（独立 Exe，未进 `DataSurf.slnx`，与 `probe/SshProbe`、`probe/RedisProbe` 同惯例）
- 本地工作产物（`*.log` 被 .gitignore 忽略，未入库，同目录留存）：`ssh-key-pg.log`、`ssh-key-mysql.log`、`ssh-pw-pg.log`、`ssh-pw-mysql.log`、`ssh-down.log`、`proxy-http-pg.log`、`pg-disable/require/verify-ca/verify-full.log`、`mysql-disable/require/verify-ca/verify-full.log`、`sqlserver-disable/require/verify-ca/verify-full.log`、`pg-success/pg-fail.log`、`mysql-success/mysql-fail.log`、`sqlserver-success/sqlserver-fail.log`、`connect-timeout.log`、`test-run.log`、`test-run-2.log`、`test-run-3.log`、`test-run-2.log`

## 11. 自检原始输出

```
DSRCSEC_CRED file_leak=0 credentials=1
DSRCSEC_AUTH_FAIL=ProviderException:password authentication failed for user "postgres" leak=0
DSRCSEC_SSL=成功=PostgreSQL 失败=ProviderException:password authentication failed for user "postgres"
DSRCSEC_TIMEOUT elapsed=2.0s kind=Unreachable
DSRCSEC_TIMEOUT=ProviderException:连接超时，检查地址与网络
DSRCSEC_SSH=SKIP:DS_SSH_HOST 未设置，跳过实时隧道；SSH 本机/CI 证据见 dsrc-sec-report.md
DSRCSEC_PROXY=SKIP:DS_PROXY_HOST 未设置，跳过实时代理；代理回环桩证据见 dsrc-sec-report.md
DSRCSEC ssh=0 ssl=1 proxy=0 cred=1 timeout=1 checked=5
```
