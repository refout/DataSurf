# D21 二期：本地结果集谓词筛选与 AND/OR 组合（2026-12-11）

- 基线：`origin/main` = `65873b7`（#272 已合）
- 范围：结果网格**全局本地筛选框**支持「列 运算符 值」谓词与 AND / OR 组合，全部在客户端结果集上计算，**不下推 SQL**；非谓词输入保持既有整行子串匹配，向后兼容。
- 对账口径：`docs/backlog-reconcile.md` D21 原判「部分完成」——WHERE 内联条、网格筛选框列名补全、条件对话框值框补全已落地；本批收掉清单里剩余的「多列表达式语法」与「AND/OR 组合」两条硬骨头。

## 1. 改前现状

本地筛选原先只有**整行子串匹配**：筛选框输入按空白切词，每个词在任意一列的显示文本里做大小写不敏感包含（所有词 AND）。补全只给列名，用户键入 `email = a@b` 或 `id > 100 AND name LIKE A%` 时引擎不认，补全写了也没有结构意义。

## 2. 谓词语法

### 2.1 运算符全集（大小写不敏感）

| 运算符 | 含义 |
| --- | --- |
| `=` | 等值（大小写不敏感） |
| `!=` | 不等值 |
| `<>` | 不等值（等价 `!=`） |
| `>` | 大于 |
| `>=` | 大于等于 |
| `<` | 小于 |
| `<=` | 小于等于 |
| `LIKE` | 模式匹配，支持 `%` 与 `_` |
| `NOT LIKE` | 模式取反 |
| `IS NULL` | 列值为空（含 `null` / `DBNull`） |
| `IS NOT NULL` | 列值非空 |

### 2.2 值写法

- 裸值：`id > 100`。
- 单引号包裹：`name LIKE 'A%'`；值内含空格时用引号：`name = 'Alice Smith'`。
- 双引号包裹：`name = "Alice"`。
- `LIKE` 通配：`%` 匹配任意长度字符（含 0），`_` 匹配单个字符；匹配忽略大小写。

### 2.3 组合与优先级

- `AND` / `OR` 连接两个及以上条件；标准优先级：**括号 > 比较 / IS 运算符 > `NOT` > `AND` > `OR`**（六期落地，口径见第 12 节）。
- `NOT expr` 与 `NOT (expr)` 对紧随其后的条件 / 括号分组取反，优先级高于 `AND`。
- 括号不配对、多右括号或嵌套深度超过 `MaxParenDepth = 16` 判为**无效表达式**：不抛异常、不静默退化成子串匹配，整条 0 行。
- 函数与聚合仍不支持；其余条件求值按上述优先级在客户端结果集上计算。

### 2.4 类型比较口径

按列类型名（`TypeName` 数据库原文，小写后关键词包含）宽松分类；解析失败一律退化为字符串比较，界面不高亮报错：

| 分类 | 命中关键词 | 比较口径 |
| --- | --- | --- |
| 数值 | `int` / `decimal` / `numeric` / `float` / `double` / `real` / `money` / `serial` / `byte` | 按 `decimal` 数值比；任一解析失败退化为字符串比较 |
| 日期时间 | `date` / `time` / `timestamp` | 按 `DateTime` 解析比较；解析失败退化为字符串比较 |
| 布尔 | `bool` / `bit` | 字面量接受 `true` / `false` / `1` / `0` / `yes` / `no` / `on` / `off`；不可解析退化字符串 |
| 其余 | 未命中上述关键词 | 字符串比较（`OrdinalIgnoreCase`），`LIKE` 走 `%` / `_` 正则 |

### 2.5 列名不存在的行为

- 解析时按列名大小写不敏感匹配当前结果集列；**匹配不到的列名，整条表达式视为不匹配（0 行）**。
- 不静默退化成子串匹配：`missing_column = 1` 不会命中任何行，也不会退化为在整行里搜 `missing_column`。

## 3. 向后兼容保证

- 输入若**没有结构化运算符**（单个普通词、或列名之后接的仍是普通词），解析结果为**非谓词**，判定走既有整行子串路径 `Passes(values, tokens)`，旧的简单输入行为完全不变。
- 谓词判定只在命中「列 运算符 值」形态时启用；子串路径的切词、包含口径未改。
- 列头取值筛选（`_valueFilters`）与按列包含条件（`_columnConditions`）与本批谓词链并行叠加，原有行为保留。

## 4. 补全触发点

沿用既有 `FilterCompletionBox` / `CompletionAcceptPolicy` / `CompletionSelection` / `CompletionInsertSuffix`，未新造控件体系。补全位置由 `ExpressionFilter.DetectCompletionPosition` 按当前录入文本判定：

| 语法位置 | 触发条件 | 候选 |
| --- | --- | --- |
| 列名位 | 空输入；`AND ` / `OR ` 之后；当前片段首词不是已知列名 | 当前结果集列名 |
| 运算符位 | 列名已录完、后接空格，尚未录运算符 | `=` `!=` `<>` `>` `>=` `<` `<=` `LIKE` `NOT LIKE` `IS NULL` `IS NOT NULL` |
| 值位 | 运算符之后录值 | 值域未知，**不出候选** |

运算符候选按关键字类插入，接受后补一个空格后缀；列名候选不带后缀。

## 5. 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Core/Results/GridParity/ExpressionFilter.cs` | 谓词引擎：分词、`Parse`、`Matches`、补全位置判定；运算符 / 条件 / 表达式记录类型 |
| `src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs` | `SetFilter` 解析表达式；`PassesTextFilter` 谓词感知判定；三处重置（`ResetView` / `ClearLocalView` / 清筛选）同步复位表达式 |
| `src/DataSurf.Desktop/Grid/View/ResultGridView.cs` | 缓存当前解析结果 `_expression` |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.cs` | 筛选框补全源按上下文切换列名 / 运算符 / 空；运算符候选集 |
| `tests/DataSurf.Core.Tests/Results/ExpressionFilterTests.cs` | 11 条真断言，真读命中行数与具体行值 |

本批未新增设置存储 / 落盘根的公开 API；引擎类型在 Core 内可见，产品侧接线不暴露新的对外接口。

## 6. 断言清单（Core.Tests 纯引擎）

夹具列：`id`（integer）、`name`（varchar）、`a`（integer）、`b`（integer）、`bio`（text，可空）、`active`（boolean）、`created`（date）。夹具四行：

| id | name | a | b | bio | active | created |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Alice | 1 | 2 | hi | true | 2024-01-01 |
| 150 | Bob | 3 | 4 | null | false | 2024-02-01 |
| 120 | Anna | 1 | 5 | wo | true | 2024-03-01 |
| 90 | albert | 7 | 8 | null | false | 2024-04-01 |

| # | 测试方法 | 输入 | 实测命中 |
| --- | --- | --- | --- |
| 1 | `PlainSubstringStillFollowsLegacyPath` | `Anna` | 解析为非谓词、有效；子串旧路径由网格既有测试覆盖 |
| 2 | `NumericGreaterThanReturnsMatchingRows` | `id > 100` | 2 行：150、120 |
| 3 | `NameLikePrefixMatchesCaseInsensitiveSet` | `name LIKE 'A%'` | 3 行：Alice、Anna、albert（大小写不敏感） |
| 4 | `AndCombinationRequiresBothConditions` | `a = 1 AND b = 2` | 1 行：id 1 |
| 5 | `OrCombinationDiffersFromAndCombination` | `a = 1 OR b = 4` | 3 行：1、150、120；与 AND 行数互不相同 |
| 6 | `IsNullMatchesOnlyEmptyCells` | `bio IS NULL` | 2 行：150、90 |
| 7 | `IsNotNullMatchesOnlyPopulatedCells` | `bio IS NOT NULL` | 2 行：1、120 |
| 8 | `UnknownColumnMatchesNothingWithoutFallingBackToSubstring` | `missing_column = 1` | 0 行；不退化为子串 |
| 9 | `BooleanLiteralAcceptsTrueFalseAndOneZero` | `active = true` / `active = 0` | 前者 2 行：1、120；后者 2 行：150、90 |
| 10 | `NotLikeExcludesPrefixMatches` | `name NOT LIKE 'A%'` | 1 行：150 |
| 11 | `CompletionPositionSwitchesBySyntaxContext` | 空 / `id > 100 AND ` / `id > 100 OR ` / `name ` / `name = ` | 列名位 / 列名位 / 列名位 / 运算符位 / 值位 |

## 7. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1464** 通过、0 失败、0 跳过（基线 1453，加本批 11 条）。分工程：Sql.Structure 62、SqlServer 24、Architecture 12、MySql 25、Contract 50、Ui 267、Core 701、Headless 323。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- 真实偏好文件在位复跑：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。

## 8. 未覆盖项（如实登记）

- **函数与聚合**：不支持 `UPPER(...)`、`COUNT(...)`、`COALESCE(...)` 等表达式函数。
- **DB 侧下推**：全部客户端结果集计算，SQL 不改写；不在服务端做谓词过滤。
- **引号内转义、带空格 / 带引号列名**：当前分词未处理列名本身含引号或空格的写法。
- **日期时间分量精度**：日期 / 时间按 `DateTime` 整体比较，未对日期只比年月日、时间只比时分秒做分量口径。
- **条件对话框 / 筛选框会话历史**：本批未挂历史浮层与历史候选补全；三期只接条件对话框谓词与值样本，会话历史仍保持未覆盖。

> D21 三期收口：条件对话框谓词语法接入、值样本补全两项已从本节移除，口径见第 9 节。

## 9. D21 三期：条件对话框接入表达式引擎与值样本补全（2026-12-11）

### 9.1 接入方式

- 列头「编辑条件」对话框（`GridCriteriaDialog`）值框既可只填值（沿用当前列与下拉运算符），也可录入完整谓词「列 运算符 值」覆盖列选择。
- 提交后条件经共享 `ExpressionFilter`（`Parse` / `Matches`）求值，与全局筛选框同一套引擎；对话框内不另写解析逻辑。
- 谓词形态：解析命中「列 运算符 值」时，按解析出的列名 / 运算符 / 字面量回写结果；非谓词（裸值）退回当前列 + 下拉运算符，本地条件走既有大小写不敏感包含。
- 本地条件链 `PassesColumnConditions`：谓词走引擎 `Matches`，非谓词保留子串包含；下推 WHERE 仍按既有 `GridQueryBuilder.BuildWhere` 单条件拼接，多条件 / AND-OR 不在本批下推范围。

### 9.2 值样本候选口径

- **N=20**：值位候选取当前结果集该列去重值前 20 个（`SampleValueLimit = 20`）；数值 / 日期列同样字符串化后去重参与。
- **样本非全量**：只取当前已载入结果集的前 N 个去重值，不是库内全量值枚举；超过 N 个不错、不卡，截断在第 20 个即停止。
- **前缀过滤**：候选按值框已键入前缀大小写不敏感过滤；空结果集（0 行）时值位不出浮层。
- **长值截断 / 写回**：候选在浮层内按宽度视觉截断（省略号），接受后写回的是完整原值，不被截断成显示串。
- **样本列解析**：值框片段里已出现已知列名时取该列样本；否则退回对话框当前列。

### 9.3 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | 接 `ExpressionFilter`；值位去重样本前 20；谓词覆盖列选；`GridCriteria` 增加表达式原文 |
| `src/DataSurf.Desktop/Schema/Tree/Completion/FilterCompletionBox.cs` | 候选长值视觉截断（省略号），写回原值不变 |
| `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs` | 对话框装配传入当前结果集 |
| `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs` | 本地条件回落存表达式原文 |
| `src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs` | 按列条件谓词走共享引擎，非谓词保留子串 |
| `tests/DataSurf.Ui.Headless.Tests/GridCriteriaCompletionHeadlessTests.cs` | 三期 6 条无头断言（含原 5 条列名补全回归） |

### 9.4 三期无头断言（Headless）

| # | 测试方法 | 场景 | 实测 |
| --- | --- | --- | --- |
| 1 | `ValueCandidates_AreDistinctSampleTopN_TruncatedAtTwenty` | 25 个不同值 | 候选 20、去重 20，恰为前 20 个 |
| 2 | `ValueCandidates_PrefixFilterNarrowsSampleSet` | Alice / Anna / albert / Bob，前缀 `a` | 候选 albert / Alice / Anna，Bob 排除 |
| 3 | `AcceptCandidate_WritesBackOriginal_LongValueNotTruncated` | 超长值 | 写回完整原值，未被截断成显示串 |
| 4 | `PredicateInValueBox_OverridesSelectedColumn_EvaluatedAgainstNewColumn` | 当前列 id，录入 `name = Alice` | 列选覆盖为 name；按新列命中 Alice |
| 5 | `EmptyResultSet_ValuePositionDoesNotOpenPopup` | 0 行结果集 | 值位不出浮层、候选 0 |
| 6 | `SubmittedExpression_MatchesMainFilterEngine_SameRowCount` | `id > 100` 四行 | 主筛选框与按列条件同行数 2 |

### 9.5 三期门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1475** 通过、0 失败、0 跳过（基线 1469，加本批 6 条）。分工程：Architecture 12、Sql.Structure 62、Core 701、Contract 50、SqlServer 24、MySql 25、Ui 267、Headless 334。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- 真实偏好文件在位复跑：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。

## 10. D21 四期：条件对话框多行条件 + 会话内筛选历史（2026-12-11）

### 10.1 多行条件

- 条件对话框由「一个列 + 一个值」扩为**多行谓词**：每行一条谓词，行间用 `AND` / `OR` 连接；第一行不显示连接符，其余行连接符可选。
- 提交后把各行谓词按连接符编译成一条完整表达式，交给共享 `ExpressionFilter` 求值；**不另起一套解析 / 求值**。组合规则左结合，不做括号与 `NOT` 优先级。
- 行数上限 `MaxConditionRows = 8`；达到上限后「添加条件」按钮禁用，并给提示文案（resx `Grid Criteria Limit Reached`，中英同步）。
- 删行后连接符重新归位：删掉首行时，新的首行不再带连接符；行数回到 1 时连接符全部隐藏。
- 复合条件（多行）不下推 WHERE，退回本地结果集筛选；单条条件沿用既有下推 / 本地路径。

### 10.2 会话内筛选历史

- 范围：当前结果集的筛选表达式历史，**只存在会话内存**，不落盘、不跨重启；进程退出即清空。
- 去重：同一表达式重复提交只保留一条，置顶到最新；上限 `FilterExpressionHistoryLimit = 20`，提交 25 条只留最新 20，顺序为最新在前。
- 共享：全局筛选框与条件对话框提交的表达式进入**同一份**历史桶（`FilterHistoryStore.FilterExpression`）。
- 回填：筛选框聚焦时按 ↑ / ↓ 在历史条目中翻，选中即写回筛选框并按该表达式执行；空历史时 ↑ / ↓ 无反应、不崩。

### 10.3 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | 多行谓词模型；AND/OR 连接符；上限 8 与提示；删行归位；复合条件标记；提交记入共享历史 |
| `src/DataSurf.Core/Results/GridParity/FilterHistory.cs` | 新增 `FilterExpression` 共享桶与 `FilterExpressionHistoryLimit = 20` |
| `src/DataSurf.Desktop/Schema/Tree/Completion/FilterCompletionBox.cs` | 历史容量可配；补全关闭时 ↑ / ↓ 翻历史条目并写回 |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.cs` | 全局筛选框挂共享筛选表达式历史 |
| `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs` | 复合条件跳过 WHERE 下推，退回本地筛选 |
| `tests/DataSurf.Core.Tests/Results/FilterExpressionHistoryTests.cs` | 历史去重 / 上限 20 / 空串不入列 3 条引擎断言 |
| `tests/DataSurf.Ui.Headless.Tests/GridCriteriaMultiConditionHeadlessTests.cs` | 多行 AND/OR、删行归位、上限禁用、历史回填执行、对话框入历史、空历史不崩 7 条无头断言 |

### 10.4 四期断言（Core 3 + Headless 7）

夹具四行：id 1 Alice、150 Bob、120 Anna、90 albert。

| # | 测试方法 | 场景 | 实测 |
| --- | --- | --- | --- |
| 1 | `RepeatedExpression_IsDeduplicated_KeptOnce` | 同表达式提交两次 | 历史 2 条；重复条置顶 |
| 2 | `TwentyFiveSubmissions_KeepLatestTwenty_OrderNewestFirst` | 提交 25 条 | 留最新 20；首条 `expr 25`、末条 `expr 6`，不含 `expr 5` |
| 3 | `EmptyString_IsNotRecorded` | 空串 / 空白 | 不入列 |
| 4 | `TwoRowsAnd_CompoundsExpression_MatchesOneRow` | `id > 100 AND name = Bob` | 表达式原文一致；命中 1 行 |
| 5 | `TwoRowsOr_CompoundsExpression_MatchesThreeRows` | `id > 100 OR name = Alice` | 表达式原文一致；命中 3 行 |
| 6 | `DeleteFirstRow_ConnectorRepositioned_SingleRowResult` | 两行删首行 | 剩 1 行、连接符隐藏；按 `name = Bob` 命中 1 行 |
| 7 | `AtLimit_AddDisabled_HintEqualsResxValue` | 加到 8 行 | 添加禁用；提示文案等于 resx 值 |
| 8 | `HistorySelect_WritesBackAndApplies_SameRowCountAsDirectInput` | 历史选中回填 | 写回 `id > 100`；回填后行数与直接输入一致（2 行） |
| 9 | `DialogSubmit_ExpressionEntersSharedHistory` | 对话框提交 | 表达式进入同一份共享历史 |
| 10 | `EmptyHistory_UpDown_NoCrash_NoChange` | 空历史按 ↑ / ↓ | 不崩；文本不变 |

### 10.5 四期门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1502** 通过、0 失败、0 跳过（基线 1492，加本批 10 条）。分工程：Architecture 12、Sql.Structure 62、Core 711、Contract 50、SqlServer 24、MySql 25、Ui 267、Headless 351。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- `tools/audit-i18n-keys.ps1`：差集 0，resx / g.cs 同步。
- 真实偏好文件在位复跑：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。

## 11. D21 五期：全局筛选框接入值样本候选（2026-12-11）

### 11.1 背景与接入

- 三期在**条件对话框**值位给了列样本候选（去重前 20、长值视觉截断但写回原值）；**全局筛选框（主筛选条）**此前只在列名位 / 运算符位给候选，值位没有值样本，两处能力不一致。
- 本批把值样本来源抽成唯一公共提供者 `ValueSampleProvider`（`src/DataSurf.Desktop/Grid/Filtering/ValueSampleProvider.cs`），对话框与全局框**两处调用同一来源**，不各自复制去重 / 截断 / 字符串化逻辑。
- 全局框在 `ExpressionFilter.DetectCompletionPosition` 判定为值位时，候选取当前结果集该列去重值前 20；前缀过滤、长值截断写回原值、0 行不出浮层全部沿用三期实现，未另起一套求值。

### 11.2 两处一致性口径

- **同一来源**：对话框 `SampleCandidates` 与全局框 `BuildGlobalCandidates` 都转调 `ValueSampleProvider.Candidates(...)`；去重集合、截断上限、空值跳过、字符串化口径完全相同。
- **候选集一致**：同列、同前缀下，全局框与对话框给出的候选序列逐项相同（一致性断言防两处漂移）；前缀过滤由 `FilterCompletionBox` 统一执行，提供者本身不做前缀裁剪。
- **对话框行为不变**：三期 / 四期既有断言继续全绿；本批只把公共方法解耦到提供者，未改对话框候选顺序、写回与浮层行为。

### 11.3 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/Grid/Filtering/ValueSampleProvider.cs` | 新增公共值样本提供者：去重前 20、空 / 空串跳过、列名解析、单元格字符串化 |
| `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | 样本方法转调 `ValueSampleProvider`；`SampleValueLimit` 改为提供者常量别名；移除私有去重 / 截断实现 |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.cs` | 抽出 `BuildGlobalCandidates(text)`；全局框值位接 `ValueSampleProvider` |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.TestHooks.cs` | 自检钩子：直喂结果集、按文本取全局候选 |
| `tests/DataSurf.Ui.Headless.Tests/GridFilterValueCandidatesHeadlessTests.cs` | 全局框值样本 5 条无头断言（含两处一致性断言） |

### 11.4 五期无头断言（Headless）

夹具列：`id`（integer）、`name`（varchar）。

| # | 测试方法 | 场景 | 实测 |
| --- | --- | --- | --- |
| 1 | `GlobalValueCandidates_TopTwentyDistinctFromTwentyFive` | 25 个不同值 | 候选 20、去重 20，恰为前 20 个 |
| 2 | `GlobalValueCandidates_PrefixFilterNarrowsSampleSet` | Alice / Anna / albert / Bob，前缀 `a` | 候选 albert / Alice / Anna，Bob 排除 |
| 3 | `AcceptGlobalCandidate_WritesBackOriginalLongValue` | 超长值 | 写回完整原值，未被截断成显示串 |
| 4 | `EmptyResult_GlobalValuePositionDoesNotOpenPopup` | 0 行结果集 | 值位不出浮层、候选 0 |
| 5 | `GlobalAndDialogValueCandidates_IdenticalSet` | 同列同前缀 | 全局框与对话框候选序列逐项相同 |

### 11.5 五期门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1516** 通过、0 失败、0 跳过（基线 1507，加本批 5 条；合并 #283 i18n 第二批 4 条后实测 1516）。分工程：Architecture 12、Sql.Structure 62、Core 711、Contract 50、SqlServer 24、MySql 25、Ui 267、Headless 365。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- `tools/audit-i18n-keys.ps1`：差集 0，resx / g.cs 同步。
- 真实偏好文件在位复跑：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。

## 12. D21 六期：括号分组与 NOT 优先级（2026-12-11）

### 12.1 语法与优先级

- 引擎由扁平条件链改为**递归下降 AST**：`OR` → `AND` → `NOT` → 比较条件 / 括号分组，标准优先级 **括号 > 比较 / IS 运算符 > `NOT` > `AND` > `OR`**。
- 成对括号可任意嵌套；`a = 1 AND (b = 2 OR c = 3)` 与 `(a = 1 AND b = 2) OR c = 3` 按各自分组求值，结果不同且各自正确。
- `NOT expr` 对紧随其后的条件取反；`NOT (expr)` 对括号分组整体取反；`NOT` 优先级高于 `AND` / `OR`。
- 既有单条件、纯 `AND`、纯 `OR` 表达式结果保持不变（回归断言锁定）。

### 12.2 无效判定与深度上限

- **括号不配对**（有左无右）、**多右括号**、解析后仍有残留 token，一律判为无效：`IsPredicate = true`、`IsValid = false`，`Matches` 返回 0 行；不抛异常，也不退化成整行子串匹配。
- **嵌套深度上限** `MaxParenDepth = 16`：括号层数超过 16 即判无效，防病态深嵌套输入；16 层及以内正常求值。
- 列名不存在仍按既有口径：整条不匹配（0 行），不退化为子串。

### 12.3 补全位置扩展

- `(` 之后、`AND `/`OR ` 之后接 `(` 仍弹列名候选。
- `)` 之后新增连接词位置 `FilterCompletionPosition.Connector`，弹 `AND` / `OR` 候选；全局筛选框与条件对话框两处同步接入。

### 12.4 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Core/Results/GridParity/ExpressionFilter.cs` | 递归下降 AST（条件 / `NOT` / 二元节点）；括号分组、`NOT`、优先级、深度上限与无效判定；补全位置新增 `Connector` |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.cs` | 全局框连接词位置弹 `AND` / `OR` 候选 |
| `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | 对话框连接词位置弹 `AND` / `OR` 候选 |
| `tests/DataSurf.Core.Tests/Results/ExpressionFilterTests.cs` | 六期 10 条引擎断言（括号分组、优先级差异、深嵌套、三类无效、回归、`NOT`、补全位置） |

### 12.5 六期断言（Core 纯引擎）

夹具四行：id 1 Alice(a=1,b=2)、150 Bob(a=3,b=4)、120 Anna(a=1,b=5)、90 albert(a=7,b=8)。

| # | 测试方法 | 输入 / 场景 | 实测命中 |
| --- | --- | --- | --- |
| 1 | `ParenAndOrGroupEvaluatesCorrectly` | `a = 1 AND (b = 2 OR b = 4)` | 1 行：1 |
| 2 | `TwoParenPositionsYieldDifferentSets` | `(a = 1 AND b = 2) OR b = 4` vs `a = 1 AND (b = 2 OR b = 4)` | 前者 1、150；后者 1；两集合不同 |
| 3 | `DeepNestedThreeLevelsEvaluateCorrectly` | `(((a = 1 AND b = 2)))` | 1 行：1 |
| 4 | `UnbalancedOpenParenIsInvalidWithoutSubstringFallback` | `a = 1 AND (b = 2 OR b = 5` | `IsValid = false`，0 行，不退化为子串 |
| 5 | `ExtraRightParenIsInvalidWithoutSubstringFallback` | `a = 1 AND b = 2)` | `IsValid = false`，0 行 |
| 6 | `ParenDepthAboveLimitIsInvalid` | 17 层括号包裹 `a = 1` | `IsValid = false`，0 行 |
| 7 | `LegacyAndOrCombinationsUnchanged` | `a = 1 AND b = 2` / `a = 1 OR b = 4` | 1 行：1；3 行：1、150、120（回归锁） |
| 8 | `NotNegatesSingleCondition` | `NOT a = 3` | 3 行：1、120、90 |
| 9 | `NotNegatesGroupedCondition` | `NOT (a = 1 OR b = 4)` | 1 行：90 |
| 10 | `CompletionPositionAfterOpenAndCloseParen` | `(` / `AND (` / `)` 后 | 列名位 / 列名位 / 连接词位 |

### 12.6 六期门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1526** 通过、0 失败、0 跳过（基线 1511，加本批 10 条）。分工程：Architecture 12、Sql.Structure 62、Core 721、Contract 50、SqlServer 24、MySql 25、Ui 267、Headless 365。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- `tools/audit-i18n-keys.ps1`：差集 0，resx / g.cs 同步。
- 真实偏好文件在位复跑：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。
