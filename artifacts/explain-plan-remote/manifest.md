# #45-C 活库计划树 EXPLAIN 采集

采集门控：`DS_REMOTE_PROBE=1`；探针不可达的方言记阻塞，不用本机 SQLite 冒充。

计划探针 SQL：

```sql
select a, b, c from ds_plan_probe where a > 1 order by b
```

| 方言 | 版本 | 端口 | 原始 SQL | 返回字节数 | 原始节点数 | 复解析节点数 | 操作链 | 计划文件 |
| --- | --- | --- | --- | ---: | ---: | ---: | --- | --- |
| PostgreSQL | 19.0 | 54322 | `select a, b, c from ds_plan_probe where a > 1 order by b` | 724 | 2 | 2 | Sort → Seq Scan | explain-postgres-19.0.json |
| MySQL | 8.4.13 | 33307 | `select a, b, c from ds_plan_probe where a > 1 order by b` | 741 | 3 | 3 | Query Block → Sort → ALL | explain-mysql-8.4.13.json |
| SQL Server | 16.0.4315.2 | 31433 | `select a, b, c from ds_plan_probe where a > 1 order by b` | 4647 | 2 | 1 | Sort | explain-sqlserver-16.0.4315.2.xml |

## 原始版本字符串

- PostgreSQL：PostgreSQL 19.0 (Debian 19.0-2.pgdg13+1) on x86_64-pc-linux-gnu, compiled by gcc (Debian 14.2.0-19) 14.2.0, 64-bit
- MySQL：8.4.13
- SQL Server：Microsoft SQL Server 2022 (RTM-CU27-GDR) (KB5129300) - 16.0.4315.2 (X64) Oct 21 2026 13:09:05 Copyright (C) 2022 Microsoft Corporation Developer Edition (64-bit) on Linux (Ubuntu 22.04.5 LTS) <X64>

## 解析差异（按实测记录，不硬凑挂载）

- SQL Server：原始 XML 含 2 个 RelOp（Sort 与 Table Scan），现有解析器只取 RelOp 的直接子 RelOp；子 RelOp 嵌套在 Sort 元素下，复解析只挂到 Sort 一层，Table Scan 未被挂载，按实测记录为解析口径差异，未在探针里硬凑父子关系。