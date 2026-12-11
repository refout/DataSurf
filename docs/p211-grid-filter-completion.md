# P2-11 结果网格本地筛选框补全（2026-12-11）

- 基线：`origin/main` = `252fc9a5`（#255 已合）
- 范围：结果网格工具条上的本地筛选框（`TableDocument._filter`）键入补全；复用既有补全控件与交互判据，未引入第三方依赖。
- 对账口径：`docs/backlog-reconcile.md` §4 P2-11 原判「未开始」——筛选框只有 `TextChanged → SetFilter` 子串过滤，无候选源、无浮层、无补全断言。

## 1. 改前现状

`src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.cs` 里的 `_filter` 是一个普通 `TextBox`：

- 占位文本「搜索当前结果」，宽 220；
- `TextChanged` 直接调 `_grid.SetFilter(_filter.Text)`，按整行文本做子串匹配，随后刷新行数摘要；
- 没有候选来源、没有候选浮层、没有接受 / 关闭交互，也没有对应的无头断言。

## 2. 实现

### 2.1 复用既有补全控件，不自造控件体系

把结构树过滤框原有的通用补全框 `TreeFilterBox` 通用化为 `FilterCompletionBox`（仍落在 `Schema/Tree/Completion/`，与树候选组装 `TreeFilterCandidates` 同目录）。控件内部继续复用既有判据，不另起一套补全引擎：

- 按键处置：`CompletionAcceptPolicy`（Enter / Tab 接受、仅关闭、原样放行）；
- 选中移动：`CompletionSelection`（首项、末项、上下移动、Home / End）；
- 插入后缀：`CompletionInsertSuffix`（列名 / 表名类不带函数括号后缀）。

### 2.2 网格筛选框接线

`TableDocument` 侧改动：

- `_filter` 类型由 `TextBox` 改为 `FilterCompletionBox`；
- 候选源接 `_grid.ColumnNames`，即当前结果集的列名；候选按已键入前缀做大小写不敏感匹配，排序后截断；
- 结果集为空（0 列）或只剩单列（1 列）时，候选源返回空集合，浮层不弹出；
- `Box.TextChanged` 仍走原链路：`_grid.SetFilter(_filter.Text)` + `UpdateSummary()`，接受候选写回文本后筛选照常落地；
- Enter / Tab 接受当前候选，把列名写回筛选框；Esc 关闭浮层，保留已键入的前缀文本，不改筛选结果。

### 2.3 改动文件

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/Schema/Tree/Completion/FilterCompletionBox.cs` | 新增：由原 `TreeFilterBox` 通用化的过滤补全框（候选源注入、接受 / 关闭交互、无头测试钩子） |
| `src/DataSurf.Desktop/Schema/Tree/Completion/TreeFilterBox.cs` | 删除：被 `FilterCompletionBox` 取代 |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.cs` | `_filter` 换用补全框；候选源接网格列名；0 / 1 列不出浮层；`TextChanged` 落地筛选 |
| `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.TestHooks.cs` | 内部钩子 `FilterBoxForTest`，供无头只读回读浮层状态 |
| `src/DataSurf.Desktop/Shell/Navigation/ShellWindow.Tree5b.cs` | 结构树过滤框字段 / 构造类型跟随改名 |
| `src/DataSurf.Desktop/Shell/Navigation/ShellWindow.TestHooks.cs` | `TreeFilterBoxForTest` 属性类型跟随改名 |
| `src/DataSurf.Desktop.SelfChecks/Shell/TreeFilterCompletionSelfCheck.cs` | 截图取证参数类型跟随改名 |
| `tests/DataSurf.Ui.Headless.Tests/TreeFilterCompletionHeadlessTests.cs` | 既有树补全测试类型跟随改名 |
| `tests/DataSurf.Ui.Headless.Tests/GridFilterCompletionHeadlessTests.cs` | 新增：网格筛选框补全无头断言 |

## 3. 无头断言

测试工程：`tests/DataSurf.Ui.Headless.Tests`，会话与布局触发沿用既有树补全测试套路。本批新增 6 条：

| # | 测试方法 | 场景 | 断言 |
| --- | --- | --- | --- |
| 1 | `TypingPrefix_OpensCompletionWithMatchingColumnNames` | 列名 `id / name / email`，键入前缀 `em` | 浮层打开；候选 1 条；候选文本恰为 `email`（候选集内容断言） |
| 2 | `EnterAcceptsSelectedCandidate_ReplacesPrefixAndCloses` | 列名 `id / name`，键入 `i` 后按 Enter | 接受前浮层打开；写回文本为 `id`；浮层关闭 |
| 3 | `TabAcceptsSelectedCandidate_ReplacesPrefixAndCloses` | 列名 `id / name`，键入 `n` 后按 Tab | 接受前浮层打开；写回文本为 `name`；浮层关闭 |
| 4 | `EscapeClosesPopup_KeepsTypedText` | 列名 `id / name`，键入 `n` 后按 Esc | 关闭前浮层打开；关闭后浮层关闭；已键入文本 `n` 保留 |
| 5 | `SingleColumnSource_DoesNotOpenCompletion` | 候选源仅 1 列，键入字符 | 浮层不打开；候选数 0 |
| 6 | `EmptyResultFilterBox_DoesNotOpenCompletion` | 空结果集的 `TableDocument` 筛选框键入字符 | 浮层不打开；候选数 0（文档级接线断言） |

## 4. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Debug）：1408 通过、0 失败、0 跳过；其中 `DataSurf.Ui.Headless.Tests` 282 条（含本批新增 6 条）。
- `dotnet format --verify-no-changes`：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。

## 5. 未覆盖项（如实登记）

- **多列表达式语法未实现**：候选只给列名，不支持 `列 = 值`、比较符（`> / < / LIKE`）、引号转义等表达式写法；接受候选后写回的仍是裸列名。
- **AND / OR 组合条件未实现**：不支持多条件拼接、括号与优先级；本地筛选仍是整行子串匹配，候选不参与条件组合。
- **筛选框未挂会话历史**：结构树过滤框有历史浮层，网格本地筛选框本批未接历史，也不做历史候选补全。
- **候选不含单元格值样本**：不统计常见值 / 样例值，不做值补全；补全范围仅限当前结果集列名。
- **未为网格场景另做视觉定制**：浮层尺寸、配色、列表项布局由既有 `FilterCompletionBox` 提供，本批未调整网格专用的间距、字号或图标。
