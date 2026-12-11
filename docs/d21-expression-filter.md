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

### 2.3 组合

- `AND` / `OR` 连接两个及以上条件，**左结合**。
- 本批**不做**括号、`NOT` 优先级、函数与聚合；条件求值按解析顺序串联，先拼出的条件先参与 AND/OR。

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

- **括号与 `NOT` 优先级**：不支持条件分组与 `NOT` 取反优先级，左结合串联。
- **函数与聚合**：不支持 `UPPER(...)`、`COUNT(...)`、`COALESCE(...)` 等表达式函数。
- **DB 侧下推**：全部客户端结果集计算，SQL 不改写；不在服务端做谓词过滤。
- **条件对话框谓词语法**：列头「编辑条件」对话框（`GridCriteriaDialog`）运算符走下拉、值框复用列名补全，本批未把谓词 / AND-OR 组合接进对话框；本批只覆盖全局筛选框。
- **值样本补全**：不统计常见值 / 样例值，值域不出候选。
- **引号内转义、带空格 / 带引号列名**：当前分词未处理列名本身含引号或空格的写法。
- **日期时间分量精度**：日期 / 时间按 `DateTime` 整体比较，未对日期只比年月日、时间只比时分秒做分量口径。
