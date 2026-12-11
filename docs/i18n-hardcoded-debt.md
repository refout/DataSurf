# i18n 硬编码债：Object / QuickDoc 副标题与按钮、表文档按钮

## 1. 背景

P2-10（`p210-i18n-hot-refresh.md`）只补齐了空态文案、查询页签前缀、历史 / 审计 / 大纲三标题的订阅与热刷新；Object / QuickDoc 副标题与按钮、表文档按钮里残留的中文硬编码被登记为后续债。本批把这三处抽成 resx 键并接入 `OnLanguageChanged` 热刷新，不扩大范围。

## 2. 范围（本批只做这三处）

### 2.1 Object 面板副标题

`Schema/Editor/Panels/ObjectPanel.cs` 对象页签下方那行「容器 · 类型 · N 列」：

- 类型词「视图 / 表」按对象类型取 resx；
- 列数后缀「N 列」按占位参数取 resx；
- 容器为空时省略容器段，不留「默认」占位。

### 2.2 QuickDoc 副标题与其按钮

`Schema/Editor/Panels/QuickDocPanel.cs` 浮层副标题与动作按钮：

- 对象级副标题「类型 · 容器」，列级副标题「列 · 表 · 容器」，容器为空取「默认」；
- 「完整定义」「复制限定名」「查看全部（+N）」「重试」按钮文案接 resx。

### 2.3 表文档按钮文案

`Schema/Editor/Table/TableDocument.cs` 数据操作与事务按钮：

- 「查看 SQL」「提交」「放弃」「提交事务」「回滚事务」按钮文案接 resx。

## 3. 新增资源键

en 与 zh-CN 同步新增以下 10 个键，`I18nResources.g.cs` 由 `tools/gen-i18n-resources.ps1` 重生成；本批后 en=zh=1517。

| 键 | en | zh-CN | 用途 |
| --- | --- | --- | --- |
| `Object Kind Table` | Table | 表 | Object / QuickDoc 副标题类型词（表） |
| `Object Kind View` | View | 视图 | Object / QuickDoc 副标题类型词（视图） |
| `Object Columns Count` | {0} columns | {0} 列 | Object 副标题列数后缀 |
| `Column Label` | Column | 列 | QuickDoc 列级副标题首段 |
| `Object Default Container` | default | 默认 | 容器为空时的占位标识 |
| `QuickDoc Definition` | Full definition | 完整定义 | QuickDoc「完整定义」按钮 |
| `QuickDoc Copy Qualified` | Copy qualified name | 复制限定名 | QuickDoc「复制限定名」按钮 |
| `QuickDoc Show More` | Show all (+{0}) | 查看全部（+{0}） | QuickDoc 「查看全部（+N）」按钮 |
| `Discard` | Discard | 放弃 | 表文档「放弃」按钮 |
| `View SQL` | View SQL | 查看 SQL | 表文档「查看 SQL」按钮 |

复用既有键：`Retry`（重试）、`Commit`（提交）、`Commit Transaction`（提交事务）、`Rollback Transaction`（回滚事务）。

## 4. 接线模式

沿用 P2-10 已验证的链路：

1. 各面板 / 文档内部加 `internal void RefreshLanguage()`，无条件重设副标题与按钮文案；数据类文案只在打开时刷新。
2. `ShellWindow.I18n.cs` 的 `OnLanguageChanged` 收口新增 `RefreshObjectAndDocumentsLanguage()`：无条件刷 `_objectPanel`、`_quickDoc`，并遍历 `_tableDocs` 逐个 `RefreshLanguage()`；未打开的面板下次露出即新语言。
3. 订阅跟随窗口生命周期：构造完成后订阅 `LocalizationService.Instance.Changed`，窗口 `Closed` 时退订。
4. 测试经 ShellWindow TestHooks 转发播种与回读钩子；TableDocument 独立挂载的用例直接调 `RefreshLanguage()`。

## 5. 无头断言

`tests/DataSurf.Ui.Headless.Tests/I18nDebtHeadlessTests.cs`，共 4 条 Fact，挂 `ShellWindowStaticStateCollection` 不并行；断言在 `Dispatch` 闭包内真读控件当前文本，不数 count：

1. `ObjectPanelSubtitle_RefreshesOnLanguageSwitch`：切到 en-US 后，Object 副标题发生变化且等于 en 资源拼接值。
2. `QuickDocButtonsAndSubtitle_RefreshOnLanguageSwitch`：切到 en-US 后，QuickDoc 副标题、「完整定义」「复制限定名」按钮同步切换，且等于 en 资源值。
3. `TableDocumentButtons_RefreshOnLanguageSwitch`：切到 en-US 后，查看 SQL / 提交 / 放弃 / 提交事务 / 回滚事务五按钮同步切换。
4. `RestoredToChinese_AfterSwitchBack`：先切 en-US 再切回 zh-CN，副标题与按钮复原为 zh 资源值。

## 6. 门禁结果

- Release 构建：0 错误 0 警告。
- 全量测试：1415 通过 / 0 失败（Headless 289，含本批新增 4 条）。
- `dotnet format --verify-no-changes`：退出 0。
- `tools/check-encoding.ps1`：0 违规。
- `tools/audit-i18n-keys.ps1`：en=zh=1517，只 en / 只 zh 差集 0，resx 与 g.cs 同步差异 0，代码引用缺失 resx 0（测试桩 1 条不计阻断）。

## 7. 未覆盖项与依据

- **树分组标签**（表 / 视图 / 键 / 序列 / 函数 / 触发器 / 存储过程 / 类型 / 域）：未连库时不渲染，无头会话不可回读；属独立一批 i18n 抽取，本批未动。
- **网格列头**：列头是结果集列名 / 别名（数据，不译）；行头只显示行号数字，没有静态列头文案。
- **ObjectPanel 其余硬编码**：DDL 按钮（复制 / 另存为… / 新标签页 / 重新生成 / 重置选项 / 隐藏选项 / 切换选项）、选项标签（带 schema / 引号 / 注释 / 索引）、页签标题（列 / DDL / 权限 / 依赖）、空态「没有可读的列」、权限 / 依赖内文与状态消息——**已由第二批结清**，见 `docs/i18n-hardcoded-debt2.md`。
- **QuickDoc 其余硬编码**：分区标题（注释 / 列 · N / 引用 / 类型 / 约束）与内文（可空 / 不可空 / 主键 / 默认 / 没有读到列 / 没有外键 / 这一列没有外键 / 这张表与它的列都没有注释 / 该引擎不提供注释 等）——**已由第二批结清**，见 `docs/i18n-hardcoded-debt2.md`。
- **TableDocument 其余硬编码**：历史条目与空态（还没有历史条件 / 全部行）、Tx 标签（Tx: 自动 / Tx: 手动）、工具条按钮 ToolTip、比较…按钮、占位符、纯固定状态文案——**已由第二批结清**；组合 summary 串（行 / 列 / 上限 / 条件 / 排序 / 本页命中）、`TableDocument.Editing.cs` / `Grid4.cs` / `StructurePage.cs` 内文仍未抽，见 `docs/i18n-hardcoded-debt2.md` §8。
- **TableEditorWindow 编辑器窗口**：窗口标题、只读 / 加载失败提示、未命名占位、工具栏按钮 ToolTip、预览开关、在控制台打开——**已由第二批结清**；表单列头与提交校验文案仍未抽，见 `docs/i18n-hardcoded-debt2.md` §8。
- **菜单与工具条**：另一批抽取，本批未碰。
- **固化列头**：网格现状不存在静态列头文案，因此没有可做的「列头热刷新」；该结论以当前代码为准。
