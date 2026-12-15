# 网格 NULL 落点与匹配数 / SUM 摘要取证（#45）

## 1. 范围与口径

对应 backlog 条目 #45：

- **B9**：各方言多列 ORDER BY 的 NULL 落点（ASC / DESC 组合，NULL 落在不同列位）；先 TCP 预检 `10.0.0.10` 端口，不通的方言记阻塞，不用 SQLite 冒充。
- **B10**：网格状态栏匹配数与 SUM 摘要串的本侧真实渲染文本与格式（空集 / 千分位 / 小数三态）；DataGrip 同框对照缺则写明。

证据落 `artifacts/grid-sumnull/evidence.txt`；断言在 `tests/DataSurf.ContractTests/GridNullSummaryTests.cs`。

## 2. 远端可达性预检（10.0.0.10）

2026-12-15 探针重启后改用新端口（旧 54321 / 33306 已作废）。TCP 预检结果：

| 方言 | 新端口 | 版本（实测） | 本轮结论 |
| --- | ---: | --- | --- |
| PostgreSQL | 54322 | PostgreSQL 19.0 (Debian 19.0-2.pgdg13+1) | 已采 NULL 落点 |
| MySQL | 33307 | MySQL 8.4.13 | 已采 NULL 落点 |
| SQL Server | 31433 | Microsoft SQL Server 2022 16.00.4315.2 (X64) | 已采 NULL 落点 |
| SQLite | 本地文件 | — | 本机临时库实测 |

连接串可由环境变量覆盖：`DS_PG_CONN` / `DS_MYSQL_CONN` / `DS_MSSQL_CONN`，主机与端口另可用 `DS_PROBE_HOST` / `DS_PG_PORT` / `DS_MYSQL_PORT` / `DS_MSSQL_PORT` 覆盖；未设置时缺省指向新容器。

## 3. B9 SQLite NULL 落点实测

样本表：

```sql
create table sample(a integer, b text, c integer);
insert into sample(a,b,c) values
(3,'apple',10),(null,'banana',20),(1,null,30),(2,'cherry',null),(null,null,50);
```

SQLite 语义：NULL 视为最小值，ASC 排最前、DESC 排最后。

### ORDER BY a ASC, b ASC

| 行序 | a | b | c |
| ---: | ---: | --- | ---: |
| 1 | NULL | NULL | 50 |
| 2 | NULL | 'banana' | 20 |
| 3 | 1 | NULL | 30 |
| 4 | 2 | 'cherry' | NULL |
| 5 | 3 | 'apple' | 10 |

第一列 NULL 行在前；同 `a=NULL` 按 `b` 升序，b 为 NULL 先于 'banana'。

### ORDER BY a DESC, b DESC

| 行序 | a | b | c |
| ---: | ---: | --- | ---: |
| 1 | 3 | 'apple' | 10 |
| 2 | 2 | 'cherry' | NULL |
| 3 | 1 | NULL | 30 |
| 4 | NULL | 'banana' | 20 |
| 5 | NULL | NULL | 50 |

非空值按 3,2,1 降序在前；第一列 NULL 行在最后，同 `a=NULL` 按 `b` 降序 'banana' 先于 NULL。

断言：`B9_Sqlite_Asc_NullsComeFirst`、`B9_Sqlite_Desc_NullsComeLast`、`B9_Sqlite_MultiColumn_OrderByAscAsc`。

### 3.1 PostgreSQL 19.0（`10.0.0.10:54322`，库 `postgres`）

PG 默认 `NULLS LAST`：`ASC` 下非空值在前、NULL 在后；`DESC` 下 NULL 最前、非空在后。

ORDER BY a ASC, b ASC：

| 行序 | a | b | c |
| ---: | ---: | --- | ---: |
| 1 | 1 | NULL | 30 |
| 2 | 2 | 'cherry' | NULL |
| 3 | 3 | 'apple' | 10 |
| 4 | NULL | 'banana' | 20 |
| 5 | NULL | NULL | 50 |

ORDER BY a DESC, b DESC：

| 行序 | a | b | c |
| ---: | ---: | --- | ---: |
| 1 | NULL | NULL | 50 |
| 2 | NULL | 'banana' | 20 |
| 3 | 3 | 'apple' | 10 |
| 4 | 2 | 'cherry' | NULL |
| 5 | 1 | NULL | 30 |

> 实测差异：`DESC,DESC` 同 `a=NULL` 的两行里，`b` 为 NULL 的行排在 'banana' 之前，即 DESC 下 NULL 仍按 NULLS FIRST 落点；与「b 降序时 'banana' 先于 NULL」的推断不同，以本表实测为准。

### 3.2 MySQL 8.4.13（`10.0.0.10:33307`，库 `datasurf_probe`）

MySQL 把 NULL 当最小值：`ASC` NULL 最前、`DESC` NULL 最后，与 SQLite 同向。

ORDER BY a ASC, b ASC：

| 行序 | a | b | c |
| ---: | ---: | --- | ---: |
| 1 | NULL | NULL | 50 |
| 2 | NULL | 'banana' | 20 |
| 3 | 1 | NULL | 30 |
| 4 | 2 | 'cherry' | NULL |
| 5 | 3 | 'apple' | 10 |

ORDER BY a DESC, b DESC：

| 行序 | a | b | c |
| ---: | ---: | --- | ---: |
| 1 | 3 | 'apple' | 10 |
| 2 | 2 | 'cherry' | NULL |
| 3 | 1 | NULL | 30 |
| 4 | NULL | 'banana' | 20 |
| 5 | NULL | NULL | 50 |

### 3.3 SQL Server 16.00.4315.2（`10.0.0.10:31433`，库 `datasurf_probe`）

SQL Server 同样把 NULL 当最小值，落点与 MySQL 一致（ASC NULL 最前、DESC NULL 最后）。行序与 3.2 相同，原始 CSV 见 `artifacts/grid-sumnull/null-order-sqlserver.csv`。

远端断言：`B9_Remote_Postgres_NullPlacement`、`B9_Remote_MySql_NullPlacement`、`B9_Remote_SqlServer_NullPlacement`；不可达时用例直接跳过，不硬失败。

## 4. B10 匹配数与 SUM 摘要串三态

格式来源：`GridStatusText.Sum`（`SUM: <和>  <单元> 个单元  <行> 行`，`GridParityText.cs:45`）、`FilterPopupSpec.Matched`（`匹配数 <N>`，`GridParityText.cs:25`）；求和经 `ValueAggregates.Compute`（`ValueAggregates.cs:30`），数值按 InvariantCulture 直出，**不写千分位分隔符**。

| 三态 | 样本数值 | 匹配数串 | SUM 摘要串 | 断言 |
| --- | --- | --- | --- | --- |
| 空集 | 0 行 | `匹配数 0` | `SUM: 0  0 个单元  0 行` | `B10_EmptySet_SummaryAndMatched` |
| 千分位 | 1,000,000 + 2,345,678 + NULL | `匹配数 3` | `SUM: 3345678  3 个单元  3 行` | `B10_Thousands_SumHasNoGroupingSeparator` |
| 小数 | 115.25 + 88.40 | `匹配数 2` | `SUM: 203.65  2 个单元  2 行` | `B10_Decimal_SumKeepsFraction` |

## 5. 未覆盖 / 阻塞

1. 本轮只测了各方言**默认** NULL 排序口径（PG NULLS LAST/ FIRST，MySQL/SQL Server NULL 最小）；显式 `NULLS FIRST` / `NULLS LAST` 子句、混合升/降序多列的边界组合未单独断言。
2. DataGrip 同框对照缺：本机无 DG 桌面与输入注入通道，匹配数 / SUM 摘要串无 DG 实拍比对；上表为本侧绑定文本来源直出，不反推 DG 显示值。
3. 千分位分组：当前摘要串不写 `,` 分隔符；是否对齐 DG 的千分位显示留待 DG 对照落地后再议，本批不改格式化口径。

## 6. 复现命令

```powershell
dotnet test tests/DataSurf.ContractTests/DataSurf.ContractTests.csproj `
  --filter "FullyQualifiedName~GridNullSummaryTests"

# 证据导出（本机 SQLite 行序与三态摘要串打到控制台；远端三方言在门控下写 CSV / SQL 到 artifacts/grid-sumnull/）
$env:DS_GRID_SUMNULL = "1"
dotnet test tests/DataSurf.ContractTests/DataSurf.ContractTests.csproj `
  --filter "FullyQualifiedName~EmitEvidence|EmitRemoteEvidence"
```
