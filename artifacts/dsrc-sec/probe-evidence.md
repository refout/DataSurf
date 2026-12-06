# DSRC-SEC 探针原始输出

证据分两类：CLI `selftest` 直连成功/失败/超时；头探针 `probe/DsrcSecProbe` 跑的 SSH 隧道、HTTP 代理、TLS 各档位。失败条目均不含测试用错密码 `wrong-pass-0000`。`*.log` 被 .gitignore 忽略，仅作本地工作产物留存，结论以本汇总为准。

## 1. 直连成功 / 失败（CLI selftest）

### pg-success.log

```
exit=0
PASS ping (postgres)
PASS query (value=1)
PASS containers (3)
DS_SELFTEST=PASS
```

### pg-fail.log

```
exit=1
FAIL selftest (ProviderException: password authentication failed for user "postgres")
DS_SELFTEST=FAIL failed=1
```

### mysql-success.log

```
exit=0
PASS ping (mysql)
PASS query (value=1)
PASS containers (1)
DS_SELFTEST=PASS
```

### mysql-fail.log

```
exit=1
FAIL selftest (ProviderException: Access denied for user 'root'@'10.0.0.19' (using password: YES))
DS_SELFTEST=FAIL failed=1
```

### sqlserver-success.log

```
exit=0
PASS ping (sqlserver)
PASS query (value=1)
PASS containers (1)
DS_SELFTEST=PASS
```

### sqlserver-fail.log

```
exit=1
FAIL selftest (ProviderException: Login failed for user 'sa'.)
DS_SELFTEST=FAIL failed=1
```

### connect-timeout.log

```
exit=1
FAIL selftest (ProviderException: 连接超时，检查地址与网络)
DS_SELFTEST=FAIL failed=1
```

## 2. SSH 隧道（用户级 sshd 127.0.0.1:2222）

### ssh-key-pg.log（私钥 → PG）

```
exit=0
PASS provider=postgres value=1
```

### ssh-key-mysql.log（私钥 → MySQL）

```
exit=0
PASS provider=mysql value=1
```

### ssh-pw-pg.log（私钥+passphrase → PG）

```
exit=0
PASS provider=postgres value=1
```

### ssh-pw-mysql.log（私钥+passphrase → MySQL）

```
exit=0
PASS provider=mysql value=1
```

### ssh-down.log（kill sshd 后回落）

```
exit=1
FAIL ProviderException: SSH 隧道未建立：127.0.0.1:2222 → 10.0.0.10:54321，One or more errors occurred. (由于目标计算机积极拒绝，无法连接。)
```

## 3. HTTP CONNECT 代理

### proxy-http-pg.log（本地桩 127.0.0.1:11080 → 10.0.0.10:54321）

```
exit=0
PASS provider=postgres value=1
```

## 4. TLS 档位

### PostgreSQL

```
pg-disable.log      exit=0  PASS provider=postgres value=1
pg-require.log     exit=1  FAIL ProviderException: SSL connection requested. No SSL enabled connection from this host is configured.
pg-verify-ca.log    exit=1  FAIL ProviderException: 服务端未提供 TLS，无法做完全校验。请改用「要求加密」或「优先」模式，或联系管理员开启 TLS。原始错误：SSL connection requested. No SSL enabled connection from this host is configured.
pg-verify-full.log  exit=1  FAIL ProviderException: 服务端未提供 TLS，无法做完全校验。请改用「要求加密」或「优先」模式，或联系管理员开启 TLS。原始错误：SSL connection requested. No SSL enabled connection from this host is configured.
```

### MySQL

```
mysql-disable.log     exit=0  PASS provider=mysql value=1
mysql-require.log     exit=0  PASS provider=mysql value=1
mysql-verify-ca.log    exit=1  FAIL ProviderException: SSL Authentication Error
mysql-verify-full.log  exit=1  FAIL ProviderException: SSL Authentication Error
```

### SQL Server

```
sqlserver-disable.log     exit=0  PASS provider=sqlserver value=1
sqlserver-require.log      exit=1  FAIL ProviderException: 已成功与服务器建立连接，但是在登录过程中发生错误。 (provider: SSL 提供程序, error: 0 - 证书链是由不受信任的颁发机构颁发的。)
sqlserver-verify-ca.log    exit=1  FAIL ProviderException: 已成功与服务器建立连接，但是在登录过程中发生错误。 (provider: SSL 提供程序, error: 0 - 证书链是由不受信任的颁发机构颁发的。)
sqlserver-verify-full.log  exit=1  FAIL ProviderException: 由于登录前的连接初始化过程中发生错误，客户端无法建立连接。可能的原因包括: 客户端尝试连接到不受支持的 SQL Server 版本；服务器太忙，无法接受新连接；或服务器上存在资源限制(内存不足或允许的最大连接数)。 (provider: SSL 提供程序, error: 0 - 远程主机强迫关闭了一个现有的连接。)
```

## 5. 全量测试

`test-run-3.log`：架构 7、契约 37、Core 357、MySQL 17、SqlServer 15、Sql 结构 44、UI 151，合计 **628 通过 / 0 失败**。
