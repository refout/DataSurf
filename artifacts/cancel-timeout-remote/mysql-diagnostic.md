# MySQL 取消 / 超时静默诊断（#43-B 收口）

驱动：MySqlConnector 2.6.2；服务端：8.4.13；连接用户：root@%
扫描基线（无取消 / 无超时，完整跑完）：18321 ms

## 权限与 KILL 能力

```
- GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, DROP, RELOAD, SHUTDOWN, PROCESS, FILE, REFERENCES, INDEX, ALTER, SHOW DATABASES, SUPER, CREATE TEMPORARY TABLES, LOCK TABLES, EXECUTE, REPLICATION SLAVE, REPLICATION CLIENT, CREATE VIEW, SHOW VIEW, CREATE ROUTINE, ALTER ROUTINE, CREATE USER, EVENT, TRIGGER, CREATE TABLESPACE, CREATE ROLE, DROP ROLE ON *.* TO `root`@`%` WITH GRANT OPTION
- GRANT ALLOW_NONEXISTENT_DEFINER,APPLICATION_PASSWORD_ADMIN,AUDIT_ABORT_EXEMPT,AUDIT_ADMIN,AUTHENTICATION_POLICY_ADMIN,BACKUP_ADMIN,BINLOG_ADMIN,BINLOG_ENCRYPTION_ADMIN,CLONE_ADMIN,CONNECTION_ADMIN,ENCRYPTION_KEY_ADMIN,FIREWALL_EXEMPT,FLUSH_OPTIMIZER_COSTS,FLUSH_PRIVILEGES,FLUSH_STATUS,FLUSH_TABLES,FLUSH_USER_RESOURCES,GROUP_REPLICATION_ADMIN,GROUP_REPLICATION_STREAM,INNODB_REDO_LOG_ARCHIVE,INNODB_REDO_LOG_ENABLE,OPTIMIZE_LOCAL_TABLE,PASSWORDLESS_USER_ADMIN,PERSIST_RO_VARIABLES_ADMIN,REPLICATION_APPLIER,REPLICATION_SLAVE_ADMIN,RESOURCE_GROUP_ADMIN,RESOURCE_GROUP_USER,ROLE_ADMIN,SENSITIVE_VARIABLES_OBSERVER,SERVICE_CONNECTION_ADMIN,SESSION_VARIABLES_ADMIN,SET_ANY_DEFINER,SHOW_ROUTINE,SYSTEM_USER,SYSTEM_VARIABLES_ADMIN,TABLE_ENCRYPTION_ADMIN,TELEMETRY_LOG_ADMIN,TRANSACTION_GTID_TAG,XA_RECOVER_ADMIN ON *.* TO `root`@`%` WITH GRANT OPTION
```

## 诊断用例

| 用例 | SQL | 线程 Id | 超时(s) | 耗时(ms) | 抛异常 | 返回行 | 首值 | 异常 / 内层链 | 取消前 processlist | 取消后 processlist | 连接可复用 |
| --- | --- | ---: | ---: | ---: | --- | ---: | --- | --- | --- | --- | --- |
| SLEEP 中途 Cancel | `select sleep(30)` | 87 | 30 | 350 | 否 | 1 | 1 | — | id=87, user=root, db=datasurf_probe, time=18, state=—, info=—（共 3 行） | id=87, user=root, db=datasurf_probe, time=0, state=—, info=—（共 3 行） | 是 |
| SLEEP CommandTimeout=2 | `select sleep(30)` | 87 | 2 | 2038 | 否 | 1 | 1 | — | id=87, user=root, db=datasurf_probe, time=0, state=—, info=—（共 3 行） | id=87, user=root, db=datasurf_probe, time=0, state=—, info=—（共 3 行） | 是 |
| 笛卡尔积扫描中途 Cancel | `select count(*) from ds_cancel_scan a join ds_cancel_scan b where length(md5(concat(a.i, b.i))) > 0` | 87 | 30 | 335 | 是 | 0 | — | System.OperationCanceledException: Query execution was interrupted → MySqlConnector.MySqlException: Query execution was interrupted [Number=1317, ErrorCode=QueryInterrupted, SqlState=70100] | id=87, user=root, db=datasurf_probe, time=0, state=—, info=—（共 3 行） | id=87, user=root, db=datasurf_probe, time=0, state=—, info=—（共 3 行） | 是 |
| 笛卡尔积扫描 CommandTimeout=2 | `select count(*) from ds_cancel_scan a join ds_cancel_scan b where length(md5(concat(a.i, b.i))) > 0` | 87 | 2 | 2040 | 是 | 0 | — | MySqlConnector.MySqlException: The Command Timeout expired before the operation completed. [Number=-1, ErrorCode=CommandTimeoutExpired, SqlState=] → MySqlConnector.MySqlException: Query execution was interrupted [Number=1317, ErrorCode=QueryInterrupted, SqlState=70100] | id=87, user=root, db=datasurf_probe, time=0, state=—, info=—（共 3 行） | id=87, user=root, db=datasurf_probe, time=0, state=—, info=—（共 3 行） | 是 |

## processlist 全量转储

### SLEEP 中途 Cancel（线程 87）

取消前：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5742, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=18, state=—, info=—
```
取消后：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5742, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=0, state=—, info=—
```

### SLEEP CommandTimeout=2（线程 87）

取消前：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5742, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=0, state=—, info=—
```
取消后：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5744, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=0, state=—, info=—
```

### 笛卡尔积扫描中途 Cancel（线程 87）

取消前：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5744, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=0, state=—, info=—
```
取消后：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5745, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=0, state=—, info=—
```

### 笛卡尔积扫描 CommandTimeout=2（线程 87）

取消前：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5745, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=0, state=—, info=—
```
取消后：
```
id=88, user=root, db=datasurf_probe, time=0, state=executing, info=select id, user, db, time, state, info from information_schema.processlist
id=5, user=event_scheduler, db=, time=5747, state=Waiting on empty queue, info=—
id=87, user=root, db=datasurf_probe, time=0, state=—, info=—
```


## 判据说明

- 取消前 / 取消后用第二连接读 `information_schema.processlist` 按线程 Id 核对。`KILL QUERY` 只中断在飞语句、不断开线程，故目标行仍在；`Info` / `State` 仅在语句被采样到时可见，快照落在语句间隙会为空，不能单凭 `Info` 判 KILL。
- 异常链记录 `MySqlException.Number / ErrorCode / SqlState`：1317 = QueryInterrupted，-1 = CommandTimeoutExpired，3024 = QueryTimeout。
- SLEEP 是 MySQL 特例：被 KILL 中断后 `SLEEP` 返回 1，不向协议抛 1317；真长扫描用 3000 行表 `md5` 笛卡尔积复核，基线完整跑完 18.5 s。