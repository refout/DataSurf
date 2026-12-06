# DSRC-SEC 探针原始输出

CLI `selftest` 实跑留存；失败条目均不含测试用错密码 `wrong-pass-0000`。

## pg-success.log

```
exit=0
PASS ping (postgres)
PASS query (value=1)
PASS containers (3)
DS_SELFTEST=PASS
```

## pg-fail.log

```
exit=1
FAIL selftest (ProviderException: password authentication failed for user "postgres")
DS_SELFTEST=FAIL failed=1
```

## mysql-success.log

```
exit=0
PASS ping (mysql)
PASS query (value=1)
PASS containers (1)
DS_SELFTEST=PASS
```

## mysql-fail.log

```
exit=1
FAIL selftest (ProviderException: Access denied for user 'root'@'10.0.0.19' (using password: YES))
DS_SELFTEST=FAIL failed=1
```

## sqlserver-success.log

```
exit=0
PASS ping (sqlserver)
PASS query (value=1)
PASS containers (1)
DS_SELFTEST=PASS
```

## sqlserver-fail.log

```
exit=1
FAIL selftest (ProviderException: Login failed for user 'sa'.)
DS_SELFTEST=FAIL failed=1
```

## connect-timeout.log

```
exit=1
FAIL selftest (ProviderException: 连接超时，检查地址与网络)
DS_SELFTEST=FAIL failed=1
```

## test-run.log

全量 `dotnet test DataSurf.slnx`：架构 7、契约 37、Core 355、MySQL 17、SqlServer 15、Sql 结构 44、UI 151，合计 626 通过 / 0 失败。原始输出见同目录 `test-run.log`（本地工作产物，`*.log` 被 .gitignore 忽略，未入库）。
