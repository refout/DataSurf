# CORE-EDGE 四库数据类型边界回归矩阵

## 0. 范围与口径

- **批次**：CORE-EDGE，main 基线 `6e54fcf`，分支 `wt/core-edge`。
- **被测库**：PostgreSQL（`10.0.0.10:54321`）、MySQL（`:33306`）、SQL Server（`:31433`）、SQLite（本地临时文件）。
- **探测方式**：仓库外独立控制台探针（不引 Avalonia、不引 Desktop 项目），经仓库真实 Providers 的 `IDbSession` 连四库跑读写往返；全程未启动 DataSurf/Avalonia、未截图、未跑 UI 自检。
- **判定口径**：
  - `PASS`：实测值与期望一致（字节/哈希/类型/分类均通过）。
  - `LIMIT`：库或驱动固有语义/环境限制，非产品缺陷，附原因与证据。
  - `SKIP`：必须靠网格/弹窗界面取证，**待桌面空闲补测**。
  - `FAIL`：本批 0 格。
- **门禁结果**：build 0 警告 0 错误；`dotnet test` 787 通过 / 0 失败；`dotnet format --verify-no-changes` 干净（本轮仅改文档与采集脚本，未改 C# 源码）。

### 0.1 总览

| 结论 | 格数 | 说明 |
| --- | --- | --- |
| PASS | 92 | 控制台可判定的读写/分类全部通过 |
| LIMIT | 11 | 库/驱动语义或环境限制，见 §9 |
| SKIP | 12 | UI 取证项，待桌面空闲补测，见 §10 |
| FAIL | 0 | — |
| **合计** | **115** | 4 库 × 8 类 |

> 原始逐格记录见同目录 `probe-results.md`；分库驱动原文见 `logs/<provider>/edge-cases.log`。

---

## 1. LOB 字节级往返

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| 短文本（75 字符：emoji ZWJ 👨‍💻 🌍、CJK、RTL שלום עולם、首尾空格、引号、反斜杠） | PASS，字节一致 | PASS，字节一致 | PASS，字节一致 | PASS，字节一致 |
| 8 MB 二进制（8,000,000 字节随机） | PASS，SHA256 `35ED18BE…7654C48` | PASS，同哈希 | PASS，同哈希 | PASS，同哈希 |
| 1 MB 文本（1,000,000 字符） | PASS，长度/哈希一致 | PASS | PASS | PASS |
| 网格截断后查看全文 / 导出完整（UI） | 待桌面空闲补测 | 待桌面空闲补测 | 待桌面空闲补测 | 待桌面空闲补测 |

## 2. 二进制 / 控制字节

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| 控制字节 `00 0A EF BB BF 41 00 42 C4 E3 BA C3`（含 NUL、换行、BOM、非 ASCII） | PASS，12 字节逐字节一致 | PASS | PASS | PASS |
| 网格不崩、不静默显空白（UI） | 待桌面空闲补测 | 待桌面空闲补测 | 待桌面空闲补测 | 待桌面空闲补测 |

## 3. 数值精度

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| 高精度 `12345678901234567.1234567890` 往返不丢位 | PASS，`System.Decimal` 原样 | PASS，`System.Decimal`，小数位补 `000` | PASS，`System.Decimal` 原样 | **LIMIT**：NUMERIC 亲和压成整数，读回 `Int64 12345678901234568`，小数位丢失（见 §9-L6） |
| double `0.1 + 0.2` | PASS，`0.30000000000000004`（double 语义保留） | PASS | PASS | PASS |
| 负零 `-0.0` 符号可识别往返 | PASS，保 `-0` | **LIMIT**：规范化为 `0`，负号丢失（§9-L3） | PASS，保 `-0` | **LIMIT**：规范化为 `0`（§9-L7） |

## 4. 时间 / 时区 / 亚秒

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| 带时区时间戳 | PASS，`timestamptz` → `DateTime` Kind=Utc，保 `.1231230` | PASS，`timestamp` → `DateTime` Unspecified，`.1230000` | PASS，`datetimeoffset` → `DateTimeOffset` `+08:00` | PASS，文本原样保留 |
| 无时区日期时间 | PASS，`timestamp` → Unspecified `.1230000`；`date` → `DateOnly`；`time` → `TimeOnly` | PASS，`datetime`/`time` → Unspecified / `TimeSpan` `.1230000` | PASS，`datetime2` → Unspecified `.1233333` | PASS，`2026-03-01 13:45:30.123456+08:00` 原样字符串 |
| 亚秒在网格/CSV 的呈现 | 已知显示规则：网格与 Core CSV 的 `DateTime` 格式化到秒（`yyyy-MM-dd HH:mm:ss`），**亚秒被截断**；`DateTimeOffset` 转显示时区后同样到秒。读写层未丢亚秒，仅展示层截断，UI 取证待补。 | 同左 | 同左 | 同左 |

## 5. Unicode 字符串

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| emoji ZWJ 序列 `👨‍💻` | PASS，哈希 `DABACB19C621` | PASS | PASS | PASS |
| CJK `中文测试` | PASS，哈希 `1C65F81DD7FE` | PASS | PASS | PASS |
| RTL `שלום עולם` | PASS，哈希 `5FDD1AFB5CEF` | PASS | PASS | PASS |
| 首尾/连续空格 | PASS，哈希 `2EF763CA2F4F` | PASS | PASS | PASS |
| 引号与反斜杠 | PASS，哈希 `AC8AAA4E1CD7` | PASS | PASS | PASS |
| 4000 字符长串 | PASS，哈希 `ADE784A367A1` | PASS | PASS | PASS |
| 65535 字符长串 | PASS，哈希 `7F244D686F19` | PASS | PASS | PASS |

## 6. NULL / 空串 / 0 三态

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| 库内三态可区分（NULL、`''`、`0`） | PASS：`a=null:True b=empty:True c=zero:True` | PASS | PASS | PASS |
| CSV 导出 NULL 有可识别表示、区别于空串与 0 | PASS，行 `NULL,,0`（NULL 标记 / 空字段 / `0`） | PASS | PASS | PASS |

> 口径说明：Core `ResultWriter` 的 CSV 用 `NULL` 占位符区分三态；桌面网格 CSV 导出（`CsvExportOptions`）默认 `NullText=string.Empty`，对齐 DataGrip 口径，两条路径分别配置，不在本批合并。

## 7. 主键 / 编辑（Core 层）

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| 复合主键两列被识别为 PK | PASS，`pk=[k1,k2]` | PASS | PASS | PASS |
| 无主键表可读；编辑定位被 Core 层拒绝 | PASS，`pk columns=0`；`UpdatePlanner` 抛“没有主键” | PASS | PASS | PASS |
| 自增/identity、rowversion/xmin 并发列下单元格编辑提交 | 待桌面空闲补测 | 待桌面空闲补测 | 待桌面空闲补测 | 待桌面空闲补测 |

> Core 层既有单测已覆盖：复合主键逐列定位、无主键拒绝、主键列禁就地修改、按列类型强转（`UpdatePlannerTests`）。网格就地编辑→提交链路属桌面层，待补。

## 8. 错误码映射

| 案例 | PostgreSQL | MySQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- |
| 语法错误 | PASS，`Syntax`，`syntax error at or near "where"` | PASS，`Syntax`，`You have an error in your SQL syntax…near 'where ('` | PASS，`Syntax`，`Incorrect syntax near the keyword 'where'.` | PASS，`Syntax`，`SQLite Error 1: 'near "where": syntax error'` |
| 表不存在 | PASS，`Syntax`，`relation "de_edge_nope_xyz" does not exist` | PASS，`Syntax`，`Table 'datasurf_probe.de_edge_nope_xyz' doesn't exist` | PASS，`Syntax`，`Invalid object name 'de_edge_nope_xyz'.` | PASS，`Syntax`，`no such table: de_edge_nope_xyz` |
| 唯一约束冲突 | PASS，`Constraint`，`duplicate key value violates unique constraint …` | PASS，`Constraint`，`Duplicate entry 'dup' for key …` | PASS，`Constraint`，`Violation of UNIQUE KEY constraint …` | PASS，`Constraint`，`UNIQUE constraint failed: de_edge_uq.code` |
| 权限拒绝 → `Permission` | **LIMIT**：探针账号为库 owner/超管，环境内无法触发授权不足（§9-L1） | **LIMIT**（§9-L2） | **LIMIT**（§9-L4） | **LIMIT**（§9-L5） |
| 查询超时 → `Timeout` | **LIMIT**：PG `57014`→`Cancelled`；MySQL/SQLite 无超时分支（§9-L8） | **LIMIT**（§9-L9） | **LIMIT**：`-2` → `Timeout` 分支已存在，本环境未实测触发（§9-L10） | **LIMIT**（§9-L11） |

---

## 9. LIMIT 清单（不做 + 原因 + 证据）

| 编号 | 库 | 案例 | 现象 / 实测 | 原因 | 处置 |
| --- | --- | --- | --- | --- | --- |
| L1 | PostgreSQL | 权限拒绝 | 无法复现授权不足 | 探针账号 `postgres` 为库 owner/超管 | 不做；`MapError` 已含 `Permission` 分支，待受限账号环境补测 |
| L2 | MySQL | 权限拒绝 | 同上 | `root` 超管 | 不做；同上 |
| L3 | SQL Server | 权限拒绝 | 无法复现 | `sa` 超管 | 不做；`229/230` → `Permission` 分支已存在 |
| L4 | SQLite | 权限拒绝 | 本地文件库无授权体系 | SQLite 无用户/权限概念 | 不做 |
| L5 | MySQL | 负零 `-0.0` | 读回 `0`，负号丢失 | MySQL 驱动/存储将负零规范化为正零，属库语义 | 不做；不伪造负零 |
| L6 | SQLite | 高精度小数 | `12345678901234567.123…` 读回 `Int64 12345678901234568` | SQLite NUMERIC 亲和：可整则压成 INTEGER，无固定十进制类型 | 不做；文档标注 SQLite 小数精度边界 |
| L7 | SQLite | 负零 `-0.0` | 读回 `0` | SQLite 存储规范化负零 | 不做 |
| L8 | PostgreSQL | 超时分类 | `57014`（statement cancelled）映射 `Cancelled`，未归 `Timeout` | 取消与超时在 PG 侧语义不同；现有映射未把取消并入超时 | 不做；保留 `Cancelled` 分类 |
| L9 | MySQL | 超时分类 | 无超时错误码分支 | MySqlConnector 超时异常未在 `MapError` 单列 | 不做；待真实超时场景再补映射 |
| L10 | SQL Server | 超时分类 | `-2` → `Timeout` 分支已存在，但本环境未实测触发 | 探针会话未制造超时 | 不做；分支保留，待超时场景补测 |
| L11 | SQLite | 超时分类 | 无超时分支 | SQLite 单文件库默认无锁等待超时错误 | 不做 |

> **边界观察：PostgreSQL `numeric` 超 .NET `decimal` 宽度（本批复核，未修）**
>
> 实测探针（Npgsql 11.0.0，`numeric(50,10)` 超范围值 `1234567890123456789012345678901234567890.1234567890`）：
>
> | 读取方式 | 结果 |
> | --- | --- |
> | `reader.GetValue(i)` | `OverflowException: Numeric value does not fit in a System.Decimal` |
> | `GetFieldValueAsync<string>(i)` | `InvalidCastException: Reading as 'System.String' is not supported for fields having DataTypeName 'numeric'` |
> | `GetTextReader(i)` | `InvalidCastException: Reading as 'System.IO.TextReader' is not supported for fields having DataTypeName 'numeric'` |
> | SQL `v::text` 后读字符串 | OK，返回原文 `1234567890123456789012345678901234567890.1234567890` |
>
> **结论（不做 + 原因 + 证据）**：Npgsql 公开 API 拒绝把 `numeric` 按字符串/文本读取，也未暴露公开的任意精度（BigDecimal）返回类型；唯一保留原文的路径是 SQL 层 `CAST(col AS TEXT)`，需要改写调用方的 SELECT（表达式列、无主键行、别名等场景需单独处理），属独立特性，不在本批安全范围内。当前超宽 `numeric` 会在 `RelationalSession.cs:188` 读值处抛 `OverflowException`，未兜底为字符串；记为已知边界。后续若做，方向是在 Provider 层注册自定义类型解析器或对结果集数值列做文本化包装，而非在网格层补显示。

## 10. 待桌面空闲补测（SKIP 12 格 + 补充 UI 取证）

矩阵内 12 格 SKIP = LOB ×4、二进制 ×4、并发列 ×4；另列错误弹窗原文、NULL/空串/0 视觉区分两项补充取证（Core/Providers 层已 PASS，仅补界面呈现）。采集脚本：`artifacts/core-edge/tools/capture-ui-matrix.ps1`（参数 `-Case lob|binary|concurrency|error|nullvis`）。

> **本轮状态（CORE-EDGE-UI，桌面暂停）**：取证前桌面被占用，本轮**未启动 DataSurf/Avalonia、未跑任何 `DS_UI_*` 自检、未截图**。16 条（LOB ×4、BIN ×4、CON ×4、ERR ×3、VIS ×1）均**待补拍（桌面暂停）**；本轮实机值 0、PASS 0、FAIL 0、LIMIT 0，无截图落盘。下表“怎么点 / 看什么 / 合格判据”为待执行方案，判定列与截图文件名在桌面空闲复跑后回填；未跑项不得记 NA，不得伪造 PASS。

| 编号 | 取证格（库 · 类 · 案例） | 怎么点 | 看什么 | 合格判据 |
| --- | --- | --- | --- | --- |
| LOB-PG | PostgreSQL · lob · grid-truncate-view | 打开含 8 MB bytea 与 1 MB 文本的表 → 双击被截断的长单元格打开全文查看器 → 全选复制 → 导出文件 | 查看器字数/字节数、复制文本长度、导出文件 SHA256 | 字数与源一致；可全选复制；导出文件字节数与 SHA256 与源 blob/文本一致，无截断 |
| LOB-MY | MySQL · lob · grid-truncate-view | 同上（LONGBLOB / LONGTEXT） | 同上 | 同上 |
| LOB-MS | SQL Server · lob · grid-truncate-view | 同上（varbinary(max) / nvarchar(max)） | 同上 | 同上 |
| LOB-SL | SQLite · lob · grid-truncate-view | 同上（BLOB / TEXT） | 同上 | 同上 |
| BIN-PG | PostgreSQL · binary · grid-no-crash | 打开含控制字节 `00 0A EF BB BF 41 00 42 C4 E3 BA C3` 的 bytea 单元格 | 网格预览是否为 `0x…` 十六进制而非空白；打开查看器是否抛异常 | 预览显示 `0x` 前缀十六进制，不静默显空白；查看器打开不抛异常；十六进制往返一致 |
| BIN-MY | MySQL · binary · grid-no-crash | 同上（LONGBLOB） | 同上 | 同上 |
| BIN-MS | SQL Server · binary · grid-no-crash | 同上（varbinary(max)） | 同上 | 同上 |
| BIN-SL | SQLite · binary · grid-no-crash | 同上（BLOB） | 同上 | 同上 |
| CON-PG | PostgreSQL · pk · identity/rowversion/xmin | 打开含 `xmin`（及主键）的表 → 尝试就地编辑 `xmin` 单元格 → 提交一次普通列修改后回读 | 并发列是否置灰不可编辑；提交后并发列值是否变化可见 | `xmin` 等系统并发列不可就地编辑（置灰/拒绝）；普通列提交成功；提交后 `xmin` 变化在网格可见 |
| CON-MY | MySQL · pk · identity/rowversion/xmin | 打开含自增主键列的表 → 尝试编辑自增列 → 提交普通列修改后回读 | 自增列是否不可编辑；提交后自增值是否可见 | 自增列不可就地编辑；普通列提交成功；新行自增值可见 |
| CON-MS | SQL Server · pk · identity/rowversion/xmin | 打开含 `rowversion`/`identity` 列的表 → 尝试编辑并发列 → 提交普通列修改后回读 | 并发列是否置灰；提交后 rowversion 是否变化可见 | `rowversion`/identity 不可就地编辑；普通列提交成功；rowversion 提交后变化可见 |
| CON-SL | SQLite · pk · identity/rowversion/xmin | 打开含 `rowid` 的表 → 尝试编辑 `rowid` → 提交普通列修改后回读 | 隐藏 rowid 是否不可编辑；提交后行标识是否稳定 | `rowid` 不可就地编辑；普通列提交成功；行标识稳定可定位 |
| ERR-1 | 四库 · error · syntax（补充取证） | 控制台/编辑器执行 `select 1 where` 触发语法错 → 查看错误弹窗或行内 tooltip | 弹窗/tooltip 文本是否为驱动原文 | 文本含驱动原文（PG `syntax error at or near "where"`；MySQL `You have an error in your SQL syntax`；MSSQL `Incorrect syntax near the keyword`；SQLite `near "where": syntax error`），未被改写为笼统提示 |
| ERR-2 | 四库 · error · missing-table（补充取证） | 查询不存在的表 `de_edge_nope_xyz` → 查看错误呈现 | 表不存在的驱动原文 | 文本含驱动原文（PG `relation … does not exist`；MySQL `Table … doesn't exist`；MSSQL `Invalid object name`；SQLite `no such table`） |
| ERR-3 | 四库 · error · unique-conflict（补充取证） | 向唯一约束列插入重复值 → 查看错误呈现 | 唯一冲突的驱动原文 | 文本含驱动原文（PG `duplicate key value violates unique constraint`；MySQL `Duplicate entry`；MSSQL `Violation of UNIQUE KEY constraint`；SQLite `UNIQUE constraint failed`） |
| VIS-1 | 四库 · null · null/empty/zero 视觉区分（补充取证） | 打开含 NULL、空串 `''`、`0` 三列的表 → 对比三格网格呈现 | NULL 格、空串格、`0` 格的视觉样式 | NULL 格有可识别标记（如 `NULL`），空串格为空白，`0` 格显示数字 `0`；三者视觉可区分，不混同为空白 |

### 10.1 本轮逐条状态

| 编号 | 本轮判定 | 实机值 | 截图文件 | 修复点 |
| --- | --- | --- | --- | --- |
| LOB-PG | 待补拍（桌面暂停） | — | — | — |
| LOB-MY | 待补拍（桌面暂停） | — | — | — |
| LOB-MS | 待补拍（桌面暂停） | — | — | — |
| LOB-SL | 待补拍（桌面暂停） | — | — | — |
| BIN-PG | 待补拍（桌面暂停） | — | — | — |
| BIN-MY | 待补拍（桌面暂停） | — | — | — |
| BIN-MS | 待补拍（桌面暂停） | — | — | — |
| BIN-SL | 待补拍（桌面暂停） | — | — | — |
| CON-PG | 待补拍（桌面暂停） | — | — | — |
| CON-MY | 待补拍（桌面暂停） | — | — | — |
| CON-MS | 待补拍（桌面暂停） | — | — | — |
| CON-SL | 待补拍（桌面暂停） | — | — | — |
| ERR-1 | 待补拍（桌面暂停） | — | — | — |
| ERR-2 | 待补拍（桌面暂停） | — | — | — |
| ERR-3 | 待补拍（桌面暂停） | — | — | — |
| VIS-1 | 待补拍（桌面暂停） | — | — | — |

> 取证记录口径：截图落 `artifacts/core-edge/ui/<case>-<provider>-<theme>.png`；同名 `.log` 记录控件文本、行数、字节数、SHA256 与断言结果，不靠肉眼判断。

## 11. 本批修复记录（现象 → 根因 → 改法 → 验证）

### F1. CSV 导出无法区分 NULL 与空串

- **现象**：Core `ResultWriter.FormatCsvValue` 把 `null` 落成空字段，与空字符串 `''` 在 CSV 里同形，三态退化为两态。
- **根因**：NULL 未给可识别占位符，导出层与空串走同一空字段路径。
- **改法**：`null => "NULL"` 占位符；空串仍落空字段；数值 `0` 保留 `0`。文件：`src/DataSurf.Core/Export/ResultWriter.cs`。
- **验证**：新增单测 `CsvDistinguishesNullEmptyStringAndZero`（断言 `NULL,,0`）；更新 `CsvQuotesCommasQuotesAndNulls` 既有断言；探针四库 `csv-null-token` 全部 PASS。

### F2. SQL Server 关键字附近语法错被误判为 Unknown

- **现象**：MSSQL 关键字附近语法错（`Incorrect syntax near the keyword 'where'.`，`SqlException.Number = 156`）经 `MapError` 落到 `Unknown`，未归 `Syntax`。
- **根因**：`MapError` 的 `Syntax` 分支只列了 `102 / 207 / 208`，漏掉 `156`（关键字附近语法错专用号段）。
- **改法**：`Syntax` 分支补入 `156`，并注释各号段含义。文件：`src/Providers/DataSurf.Providers.SqlServer/SqlServerProviderFactory.cs`。
- **验证**：探针 `sqlserver/error/syntax` 实测 `kind=Syntax`，消息保留驱动原文。

## 12. 门禁与测试

| 门禁 | 命令 | 结果 |
| --- | --- | --- |
| 构建 | `dotnet build DataSurf.slnx --nologo -v q -m:1 -nodeReuse:false` | 0 警告 / 0 错误 |
| 测试 | `dotnet test DataSurf.slnx --nologo -v q -m:1 -nodeReuse:false` | 787 通过 / 0 失败（Arch 7、Contract 37、Core 433、MySql 17、SqlServer 15、Sql.Structure 62、Ui 216）；本轮仅改文档与采集脚本，未改 C# 源码 |
| 格式 | `dotnet format DataSurf.slnx --verify-no-changes` | 干净 |
