# #43-B 远端三方言取消 / 超时驱动路径实测

采集门控：`DS_REMOTE_PROBE=1`；探针不可达的方言记阻塞，不用本机 SQLite 冒充。

慢查询：PG `pg_sleep(30)`、MySQL `sleep(30)`、MSSQL `WAITFOR DELAY '00:00:30'`；取消在命令在飞约 300ms 后发出。

| 方言 | 版本 | 端口 | 中途 Cancel 真中断 | Cancel→异常(ms) | Cancel 异常类型 / 消息 | 取消后可复用 | 复用取值 | 命令超时返回 | 超时耗时(ms) | 超时异常类型 / 消息 | 进程正常 |
| --- | --- | ---: | ---: | ---: | --- | --- | --- | --- | ---: | --- | --- |
| PostgreSQL | PostgreSQL 19.0 (Debian 19.0-2.pgdg13+1) on x86_64-pc-linux-gnu, compiled by gcc (Debian 14.2.0-19) 14.2.0, 64-bit | 54322 | 是 | 28 | System.OperationCanceledException: Query was cancelled | 是 | 1 | 是 | 2020 | Npgsql.NpgsqlException: Exception while reading from stream | 是 |
| MySQL | 8.4.13 | 33307 | 否 | 0 | —: — | 是 | 1 | 否 | 2032 | —: — | 是 |
| SQL Server | Microsoft SQL Server 2022 (RTM-CU27-GDR) (KB5129300) - 16.0.4315.2 (X64) 
	Oct 21 2026 13:09:05 
	Copyright (C) 2022 Microsoft Corporation
	Developer Edition (64-bit) on Linux (Ubuntu 22.04.5 LTS) <X64> | 31433 | 是 | 20 | Microsoft.Data.SqlClient.SqlException: 当前命令发生服务器错误。结果(如果有)应被放弃。
用户已取消操作。 | 是 | 1 | 是 | 2018 | Microsoft.Data.SqlClient.SqlException: 执行超时已过期。完成操作之前已超时或服务器未响应。  | 是 |