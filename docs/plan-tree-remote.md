# 活库计划树 EXPLAIN 采集（#45-C）

## 1. 背景与口径

对应 backlog 条目 #45-C：在远端活库上对三方言各采一次真实执行计划，核对现有计划树解析口径。采集门控 `DS_REMOTE_PROBE=1`，探针不可达的方言记阻塞，不用本机 SQLite 冒充。

三方言采集方式：

- PostgreSQL：`EXPLAIN (FORMAT JSON) <查询>`，返回计划 JSON。
- MySQL：`EXPLAIN FORMAT=JSON <查询>`，返回计划 JSON。
- SQL Server：先 `SET SHOWPLAN_XML ON`，执行查询后取计划 XML，再 `SET SHOWPLAN_XML OFF`。

计划探针 SQL（三方言一致）：

```sql
select a, b, c from ds_plan_probe where a > 1 order by b
```

探针先在连接内建种子表 `ds_plan_probe(a int, b varchar(64), c int)` 并插入 4 行样本，采集完成后删除该表；不在样本库留残留对象。

## 2. 采集结果

原始计划与清单见 `artifacts/explain-plan-remote/`。下表记录方言、版本、端口、原始 SQL、返回字节数、原始节点数、现有解析器复解析节点数与操作链。

| 方言 | 版本 | 端口 | 原始 SQL | 返回字节数 | 原始节点数 | 复解析节点数 | 操作链 | 计划文件 |
| --- | --- | --- | --- | ---: | ---: | ---: | --- | --- |
| PostgreSQL | 19.0 | 54322 | `select a, b, c from ds_plan_probe where a > 1 order by b` | 724 | 2 | 2 | Sort → Seq Scan | explain-postgres-19.0.json |
| MySQL | 8.4.13 | 33307 | `select a, b, c from ds_plan_probe where a > 1 order by b` | 741 | 3 | 3 | Query Block → Sort → ALL | explain-mysql-8.4.13.json |
| SQL Server | 16.0.4315.2 | 31433 | `select a, b, c from ds_plan_probe where a > 1 order by b` | 4647 | 2 | 2 | Sort → Table Scan | explain-sqlserver-16.0.4315.2.xml |

原始版本字符串：

- PostgreSQL：PostgreSQL 19.0 (Debian 19.0-2.pgdg13+1) on x86_64-pc-linux-gnu，编译 gcc 14.2.0，64 位。
- MySQL：8.4.13。
- SQL Server：Microsoft SQL Server 2022 (RTM-CU27-GDR) (KB5129300) - 16.0.4315.2 (X64)，Developer Edition，运行于 Linux (Ubuntu 22.04.5 LTS)。

## 3. 解析差异（按实测记录，不硬凑挂载）

现有计划树解析器 `PlanTreeParser`（`src/DataSurf.Core/Console/PlanTreeParser.cs`）对三方言计划的复解析结果与原始结构对比如下：

- **PostgreSQL**：原始 JSON 含 `Sort` 与 `Seq Scan` 两个节点，复解析同为 2 个，操作链 `Sort → Seq Scan`，口径一致。
- **MySQL**：原始 JSON 含 `query_block`、`ordering_operation`、`table` 三个节点，复解析同为 3 个，操作链 `Query Block → Sort → ALL`，口径一致。
- **SQL Server（已修复）**：原始 XML 含 2 个 `RelOp`（外层 `Sort`、内层 `Table Scan`）。原解析器只取 `RelOp` 的直接子 `RelOp`，内层 `Table Scan` 嵌套在 `Sort` 元素下被丢掉，复解析只剩 `Sort` 一层（1 节点）。修复后按「最近祖先 `RelOp`」递归下钻所有包装节点，内层 `Table Scan` 挂到外层 `Sort` 之下，复解析为 2 个节点，操作链 `Sort → Table Scan`。PG / MySQL 解析口径未改动，仍为 2 节点 / 3 节点。

## 4. 未覆盖与限制

- 本批只跑单表过滤加排序的探针语句，未覆盖多表连接、子查询、聚合、窗口函数、索引扫描与并行计划；这些计划形态下的节点映射口径未在本轮核对。
- 样本表刚建表、统计信息为空，PG 计划估算行数（Plan Rows 147）与实际 4 行偏差较大，属空统计下的估算，不作为真实行数或代价依据。
- 采集只取估算计划，未取实际执行计划（含实际行数 / 实际耗时的运行态计划）；节点代价与估算行数仅作结构核对。
- Redis 不返回 SQL 执行计划，不在本批范围内。

## 5. 复现命令

```powershell
# 远端三方言计划采集（DS_REMOTE_PROBE=1；连接串 / 主机 / 端口可用 DS_PG_CONN / DS_MYSQL_CONN / DS_MSSQL_CONN / DS_PROBE_HOST / DS_PG_PORT / DS_MYSQL_PORT / DS_MSSQL_PORT 覆盖）
$env:DS_REMOTE_PROBE = "1"
dotnet test tests/DataSurf.ContractTests/DataSurf.ContractTests.csproj --filter "FullyQualifiedName~RemoteExplainPlanProbeTests"
```

采集产物落在 `artifacts/explain-plan-remote/`：三方言计划原文各一份，`manifest.md` 记录方言、版本、端口、原始 SQL、返回字节数与解析差异。
