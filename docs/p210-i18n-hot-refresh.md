# P2-10 语言热刷新订阅点补齐

## 1. 背景

对应 backlog 条目 P2-10：`LocalizationService.Instance.Changed` 全仓订阅点此前只有 `Shell/Chrome/ShellWindow.I18n.cs` 一处，`OnLanguageChanged` 只重建工具条并刷新已打开面板；树标题、页签标题、工具窗标题、固化列头与空态文案在切语言后不即时刷新，也没有逐处断言。本批把当前可达位置的接线补齐，并补上无头回归。

## 2. 改前实测：切语言后不刷新的位置

- **空态三处**：标题「没有打开的查询」、提示「从左侧双击表看数据，或新建一个查询页」、按钮「新建查询」，硬编码在 `ShellWindow.Layout.cs`，构造期固化。
- **查询页签标题**：前缀「查询」散落在 `ShellWindow.Layout.cs`、`ShellWindow.Documents.cs` 与 `QueryDocument` 默认值，构造期固化；切语言后前缀不随语言变化。
- **历史 / 审计 / 大纲三工具窗标题**：构造期由 `Ui.T(...)` 取值后固化在面板 `_title`，切语言后标题不刷新。
- 树分组标签、对象 / 快捷文档副标题与段标题按钮、结果网格列头：见第 5 节未覆盖项。

## 3. 本批接线点

刷新逻辑收口在 `ShellWindow.I18n.cs` 的 `OnLanguageChanged`：

1. 重建工具条后，调用 `RefreshEmptyStateLanguage()` 重设空态三处文案；
2. `RefreshQueryHeadersForLanguage()` 遍历现存查询页签，没有文件名的页按当前语言重拼前缀与序号；已落盘文件保留原名；
3. `RefreshPanelTitlesLanguage()` 无条件重设历史、审计、大纲三面板标题——未打开的面板下次露出时已是新语言；
4. `RefreshOpenPanelsForLanguage()` 只对仍处于打开状态的面板 `Refresh()` 重载数据，未打开面板不刷列表内容。

订阅跟随窗口生命周期：构造完成后订阅 `Changed`，窗口 `Closed` 时退订，避免残留引用。本次只改文案，不触碰几何与尺寸语义。

## 4. 新增资源键

en 与 zh-CN 同步新增以下 5 个键，`I18nResources.g.cs` 由生成器重生成：

| 键 | en | zh-CN | 用途 |
| --- | --- | --- | --- |
| `Empty State Title` | No open query | 没有打开的查询 | 空态标题 |
| `Empty State Hint` | Double-click a table on the left to view data, or create a new query | 从左侧双击表看数据，或新建一个查询页 | 空态提示 |
| `New Query` | New Query | 新建查询 | 空态「新建查询」按钮 |
| `Outline` | Outline | 大纲 | 大纲面板标题 |
| `Outline Empty` | No statements in the editor | 编辑器里还没有语句 | 大纲空态文案 |

复用既有键：`Query`（查询 / Query）、`Execution History`、`Audit`。

## 5. 未覆盖项与依据

- **树分组标签**（表 / 视图 / 键 / 序列 / 函数 / 触发器 / 存储过程 / 类型 / 域）：未连库时不渲染，无头会话不可回读；标签取自 `SchemaTree.Nodes.cs` 的分组映射，属独立一批 i18n 抽取，本批未动。
- **Object / QuickDoc 副标题与按钮**：副标题类型词、容器占位、列数与动作按钮已在后续批抽 resx 并热刷新（见 `docs/i18n-hardcoded-debt.md`）；页签标题、分区段标题与内文仍未抽，留待后续批。主标题是对象名（数据），不在本批热刷新范围。
- **结果网格列头**：列头是结果集列名 / 别名（数据，不译）；行头只显示行号数字，没有静态列头文案。
- **表文档内按钮**：查看 SQL / 提交 / 放弃 / 提交事务 / 回滚事务按钮已在后续批抽 resx 并热刷新（见 `docs/i18n-hardcoded-debt.md`）；历史条目、Tx 标签、summary 状态文案与 ToolTip 仍未抽。
- **固化列头**：网格现状不存在静态列头文案，因此没有可做的「列头热刷新」；该结论以当前代码为准。

## 6. 无头断言

`tests/DataSurf.Ui.Headless.Tests/I18nHotRefreshHeadlessTests.cs`，共 3 条 Fact，挂 `ShellWindowStaticStateCollection` 不并行：

1. `EmptyState_RefreshesOnLanguageSwitch`：切到 en-US 后，空态标题、提示、按钮三处文案发生变化，且等于 en 资源值。
2. `QueryTabTitle_RefreshesOnLanguageSwitch`：切到 en-US 后，查询页签标题前缀发生变化，标题以 en `Query` 前缀开头（标题含序号后缀，按前缀匹配）。
3. `PanelTitles_RefreshOnLanguageSwitch`：切到 en-US 后，历史、审计、大纲三标题发生变化，且等于 en 资源值。

断言在 `Dispatch` 闭包内取值比对，避免恢复语言后取串错位；不通过截图判断文案。

## 7. 门禁结果

- Release 构建：0 错误 0 警告。
- 全量测试：1411 通过 / 0 失败（Headless 285，含本批新增 3 条）。
- `dotnet format --verify-no-changes`：退出 0。
- `tools/check-encoding.ps1`：0 违规。
- `tools/audit-i18n-keys.ps1`：en=zh=1507，只 en / 只 zh 差集 0，resx 与 g.cs 同步差异 0。
