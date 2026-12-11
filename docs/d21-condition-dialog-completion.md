# D21 条件对话框列名补全（2026-12-11）

- 基线：`origin/main` = `84e2bbd`（#260 已合）
- 范围：结果集列头「编辑条件」对话框（`GridCriteriaDialog`）值框接入既有通用补全框 `FilterCompletionBox`，作为结构树过滤框、结果网格筛选框之后的第三个补全入口。
- 对账口径：`docs/backlog-reconcile.md` D21 原判「部分完成」——WHERE 内联条已接 `SqlInlineAssistant`、结果网格本地筛选框补全已由 P2-11（#257）落地；条件对话框值框当时仍是裸 `TextBox`，无候选。

## 1. 改前现状

落点：`src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs`。

- 对话框由运算符 `ComboBox` 与值输入 `TextBox`（`_value`）组成；目标列名由列头固定传入（`_column`），对话框内不可改列。
- 值框没有候选来源、没有候选浮层、没有接受 / 关闭交互，也没有对应的无头断言。

## 2. 实现

### 2.1 复用既有通用补全框，不自造控件体系

值框复用 `Schema/Tree/Completion/FilterCompletionBox.cs`，内部继续沿用既有判据，不另起一套补全引擎：

- 按键处置：`CompletionAcceptPolicy`（Enter / Tab 接受、仅关闭、原样放行）；
- 选中移动：`CompletionSelection`（首项、末项、上下移动、Home / End）；
- 插入后缀：`CompletionInsertSuffix`（列名类不带函数括号后缀）。

### 2.2 对话框接线

- `_value` 类型由 `TextBox` 改为 `FilterCompletionBox`；`ShowAsync` 新增 `columns` 形参，调用方 `ResultGridView.EditFilterCriteriaAsync()` 传入 `ColumnNames.ToArray()`。
- 候选源接当前结果集列名；结果集为空（0 列）或只剩单列（1 列）时返回空集合，浮层不弹出。
- Enter / Tab 接受当前候选并把列名写回值框；Esc 关闭浮层，保留已键入的前缀文本。
- 浮层关闭时回车经 `FilterCompletionBox` 新增的 `EnterPressed` 事件走默认确认（`Confirm`），与原裸 `TextBox` 的 `IsDefault` 行为一致；浮层打开时回车只接受候选，不触发对话框确认。

### 2.3 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | 值框换用 `FilterCompletionBox`；候选源接结果集列名；0 / 1 列不出浮层；构造器放宽为 `internal` 供无头装配；`EnterPressed` 走默认确认 |
| `src/DataSurf.Desktop/Schema/Tree/Completion/FilterCompletionBox.cs` | 新增 `EnterPressed` 事件：浮层关闭回车时触发，供对话框类外壳走默认确认，不吞默认按钮 |
| `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs` | `EditFilterCriteriaAsync` 把 `ColumnNames.ToArray()` 传入条件对话框 |
| `tests/DataSurf.Ui.Headless.Tests/GridCriteriaCompletionHeadlessTests.cs` | 新增：条件对话框值框补全无头断言 |

## 3. 无头断言

测试工程：`tests/DataSurf.Ui.Headless.Tests`，会话与布局触发沿用既有网格 / 树补全测试套路。本批新增 5 条：

| # | 测试方法 | 场景 | 断言 |
| --- | --- | --- | --- |
| 1 | `TypingPrefix_OpensCompletionWithMatchingColumnNames` | 列名 `id / name / email`，键入前缀 `em` | 浮层打开；候选 1 条；候选文本恰为 `email`（候选集内容断言） |
| 2 | `EnterAcceptsSelectedCandidate_ReplacesPrefixAndCloses` | 列名 `id / name`，键入 `i` 后按 Enter | 接受前浮层打开；写回文本为 `id`；浮层关闭 |
| 3 | `EscapeClosesPopup_KeepsTypedText` | 列名 `id / name`，键入 `n` 后按 Esc | 关闭前浮层打开；关闭后浮层关闭；已键入文本 `n` 保留 |
| 4 | `SingleColumnSource_DoesNotOpenCompletion` | 候选源仅 1 列，键入字符 | 浮层不打开；候选数 0 |
| 5 | `EmptyColumnSource_DoesNotOpenCompletion` | 空结果集（0 列）键入字符 | 浮层不打开；候选数 0 |

## 4. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：1416 通过、0 失败、0 跳过（基线 1411，加本批 5 条；其中 `DataSurf.Ui.Headless.Tests` 290 条，含本批新增 5 条）。
- `dotnet format --verify-no-changes`：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

## 5. 未覆盖项（如实登记）

- **AND / OR 组合条件（全局筛选框已落地，条件对话框未接入）**：全局筛选框已支持 AND / OR 左结合串联（不做括号与 NOT 优先级），见 `docs/d21-expression-filter.md`；本对话框提交只取首条件，不做多条件拼接与组合。
- **条件对话框未挂会话历史**：本批值框未接历史浮层，也不做历史候选补全；三期同样未挂，保持未覆盖。
- **对话框内未提供列名下拉切换**：目标列由列头固定传入，三期未在对话框内做列名选择器；值框录入完整谓词可覆盖列，但控件本身没有列名下拉。

> D21 三期收口：谓词语法接入、单元格值样本候选两项已从本节移除，口径见第 6 节。

## 6. D21 三期：谓词接入与值样本补全（2026-12-11）

### 6.1 改动

- 值框既可只填值（沿用当前列与下拉运算符），也可录入完整谓词「列 运算符 值」覆盖列选择；提交后经共享 `ExpressionFilter` 求值，与全局筛选框同一套引擎。
- 值位候选取当前结果集该列去重值前 N=20 个（`SampleValueLimit = 20`）；数值 / 日期列字符串化后去重参与；按前缀大小写不敏感过滤；长值浮层内视觉截断、接受后写回完整原值。
- 样本是当前已载入结果集的前 N 个去重值，**不是库内全量值枚举**；超过 N 个不错、不卡，截断在第 20 个即停止。

### 6.2 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | 接 `ExpressionFilter`；值位去重样本前 20；谓词覆盖列选；`GridCriteria` 增加表达式原文 |
| `src/DataSurf.Desktop/Schema/Tree/Completion/FilterCompletionBox.cs` | 候选长值视觉截断（省略号），写回原值不变 |
| `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs` | 对话框装配传入当前结果集 |
| `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs` | 本地条件回落存表达式原文 |
| `src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs` | 按列条件谓词走共享引擎，非谓词保留子串 |
| `tests/DataSurf.Ui.Headless.Tests/GridCriteriaCompletionHeadlessTests.cs` | 三期 6 条无头断言（含原 5 条列名补全回归） |

### 6.3 三期无头断言

| # | 测试方法 | 场景 | 实测 |
| --- | --- | --- | --- |
| 1 | `ValueCandidates_AreDistinctSampleTopN_TruncatedAtTwenty` | 25 个不同值 | 候选 20、去重 20，恰为前 20 个 |
| 2 | `ValueCandidates_PrefixFilterNarrowsSampleSet` | Alice / Anna / albert / Bob，前缀 `a` | 候选 albert / Alice / Anna，Bob 排除 |
| 3 | `AcceptCandidate_WritesBackOriginal_LongValueNotTruncated` | 超长值 | 写回完整原值，未被截断成显示串 |
| 4 | `PredicateInValueBox_OverridesSelectedColumn_EvaluatedAgainstNewColumn` | 当前列 id，录入 `name = Alice` | 列选覆盖为 name；按新列命中 Alice |
| 5 | `EmptyResultSet_ValuePositionDoesNotOpenPopup` | 0 行结果集 | 值位不出浮层、候选 0 |
| 6 | `SubmittedExpression_MatchesMainFilterEngine_SameRowCount` | `id > 100` 四行 | 主筛选框与按列条件同行数 2 |

### 6.4 三期门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1475** 通过、0 失败、0 跳过（基线 1469，加本批 6 条）。分工程：Architecture 12、Sql.Structure 62、Core 701、Contract 50、SqlServer 24、MySql 25、Ui 267、Headless 334。
- `dotnet format --verify-no-changes`：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

## 7. D21 四期：多行条件与共享筛选历史（2026-12-11）

### 7.1 改动

- 对话框扩为多行谓词：每行一条条件，行间 `AND` / `OR` 连接，首行无连接符；提交后编译成一条完整表达式交共享 `ExpressionFilter`，不另写求值；左结合，不做括号与 `NOT`。
- 行数上限 8，达到后「添加条件」禁用并提示；删行后连接符重新归位（新首行无连接符）。
- 筛选表达式会话历史：内存、去重、上限 20，最新在前；全局筛选框与条件对话框共享一份，不落盘；筛选框聚焦 ↑ / ↓ 回填并执行。
- 复合条件不下推 WHERE，退回本地结果集筛选。

### 7.2 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | 多行模型、连接符、上限与提示、删行归位、复合标记、入历史 |
| `src/DataSurf.Core/Results/GridParity/FilterHistory.cs` | `FilterExpression` 共享桶与上限 20 |
| `src/DataSurf.Desktop/Schema/Tree/Completion/FilterCompletionBox.cs` | 历史容量可配；↑ / ↓ 翻历史写回 |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.cs` | 全局筛选框挂共享历史 |
| `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs` | 复合条件退回本地筛选 |
| `tests/DataSurf.Core.Tests/Results/FilterExpressionHistoryTests.cs` | 历史去重 / 上限 20 / 空串 3 条 |
| `tests/DataSurf.Ui.Headless.Tests/GridCriteriaMultiConditionHeadlessTests.cs` | 多行 AND/OR、删行归位、上限禁用、回填执行、入历史、空历史 7 条 |

### 7.3 四期无头 / 引擎断言

| # | 测试方法 | 实测 |
| --- | --- | --- |
| 1 | `RepeatedExpression_IsDeduplicated_KeptOnce` | 重复条置顶，历史 2 条 |
| 2 | `TwentyFiveSubmissions_KeepLatestTwenty_OrderNewestFirst` | 留最新 20，首 `expr 25`、末 `expr 6` |
| 3 | `EmptyString_IsNotRecorded` | 空串不入列 |
| 4 | `TwoRowsAnd_CompoundsExpression_MatchesOneRow` | `id > 100 AND name = Bob` 命中 1 行 |
| 5 | `TwoRowsOr_CompoundsExpression_MatchesThreeRows` | `id > 100 OR name = Alice` 命中 3 行 |
| 6 | `DeleteFirstRow_ConnectorRepositioned_SingleRowResult` | 剩 1 行、连接符隐藏，命中 1 行 |
| 7 | `AtLimit_AddDisabled_HintEqualsResxValue` | 8 行时添加禁用，提示等于 resx 值 |
| 8 | `HistorySelect_WritesBackAndApplies_SameRowCountAsDirectInput` | 回填 `id > 100`，行数与直接输入一致（2 行） |
| 9 | `DialogSubmit_ExpressionEntersSharedHistory` | 表达式进入共享历史 |
| 10 | `EmptyHistory_UpDown_NoCrash_NoChange` | 空历史 ↑ / ↓ 不崩、文本不变 |

### 7.4 四期门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release 全量）：**1502** 通过、0 失败、0 跳过（基线 1492，加本批 10 条）。分工程：Architecture 12、Sql.Structure 62、Core 711、Contract 50、SqlServer 24、MySql 25、Ui 267、Headless 351。
- `dotnet format --verify-no-changes`：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- `tools/audit-i18n-keys.ps1`：差集 0。
- 真实偏好文件在位复跑：`%APPDATA%\DataSurf\ui.json` 4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，本批未改名、未移动、未覆盖。
