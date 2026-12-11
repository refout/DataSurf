# i18n 硬编码第二批：ObjectPanel / QuickDocPanel / TableDocument / TableEditorWindow

## 1. 背景

`docs/i18n-hardcoded-debt.md` 第一批只抽了 Object / QuickDoc 副标题与按钮、表文档按钮文案；第 7 节登记的其余硬编码在本批第二批收口。本批把四个控件内面向用户的固定中文文案抽成 resx 键（en / zh-CN 同步），沿用第一批已验证的接线链路：resx 真源 → `tools/gen-i18n-resources.ps1` 重生成 `I18nResources.g.cs` → 控件内部 `RefreshLanguage()` 无条件重设静态文案，数据类文案仅打开时刷新；语言切换经 `LocalizationService.Instance.Changed` 收口到 `ShellWindow.I18n.cs`。

## 2. 范围（本批只做这四个控件）

### 2.1 ObjectPanel

`Schema/Editor/Panels/ObjectPanel.cs`：页签标题（列 / 权限 / 依赖）、DDL 按钮（新标签页 / 重新生成；复制 / 另存为… 复用第一批既有键）、选项标签（带 schema / 引号 / 注释 / 索引）、选项操作（重置 / 隐藏 / 切换选项）、空态与权限 / 依赖内文、状态前缀。

### 2.2 QuickDocPanel

`Schema/Editor/Panels/QuickDocPanel.cs`：分区标题（注释 / 列 · N / 引用 / 类型 / 约束）与分区内文（可空 / 不可空 / 主键 / 默认 / 无注释 / 无外键 等）。

### 2.3 TableDocument

`Schema/Editor/Table/TableDocument.cs`（含 `TableDocument.DataPage.cs`）：历史条目空态、Tx 标签与提示、工具条按钮与 ToolTip、占位符、比较按钮、导出按钮 ToolTip、纯固定状态文案。

### 2.4 TableEditorWindow

`Schema/Editor/Table/TableEditorWindow.cs`（含 `TableEditorWindow.Layout.cs`）：窗口标题、只读 / 加载失败提示、未命名占位、工具栏按钮 ToolTip、预览开关与提示、在控制台打开；取消 / 确定复用既有键。

## 3. 新增资源键

en 与 zh-CN 同步新增以下 **86** 个键，`I18nResources.g.cs` 由 `tools/gen-i18n-resources.ps1` 重生成；本批基线 1517，合并 #282 / #284 后全仓 en=zh=1608。

### 3.1 ObjectPanel

| 键 | en | zh-CN |
| --- | --- | --- |
| `Columns` | Columns | 列 |
| `Privileges` | Privileges | 权限 |
| `Dependencies` | Dependencies | 依赖 |
| `New Tab` | New Tab | 新标签页 |
| `Regenerate` | Regenerate | 重新生成 |
| `Include Schema` | Include schema | 带 schema |
| `Quote Identifiers` | Quote identifiers | 引号 |
| `Include Comments` | Include comments | 注释 |
| `Include Indexes` | Include indexes | 索引 |
| `Reset Options` | Reset options | 重置选项 |
| `Hide Options` | Hide options | 隐藏选项 |
| `Toggle Options` | Toggle options | 切换选项 |
| `Definition Copied` | Definition copied | 已复制定义 |
| `Save Definition` | Save definition | 保存定义 |
| `Definition Saved` | Saved: {0} | 已保存：{0} |
| `Loading Columns…` | Loading columns… | 读取列定义… |
| `No Readable Columns` | No readable columns | 没有可读的列 |
| `Reading…` | Reading… | 读取中… |
| `Definition Rebuilt` | Rebuilt from structure; may differ from the original definition | 由结构重建，可能与原定义不同 |
| `Privilege Required` | Required: view definition privilege (SELECT on the table/view or ownership) | 需要：该对象的查看定义权限（表/视图的 SELECT 或属主权限） |
| `No Table Privilege View` | This object has no table-level privilege view. | 该对象没有表级权限视图。 |
| `Owner` | Owner: {0} | 所有者  {0} |
| `No Explicit Grants` | No explicit grants | 没有显式授权 |
| `Grantable` | (grantable) | （可转授） |
| `No Dependency View` | This object has no dependency view. | 该对象没有依赖视图。 |
| `Dependency Catalog Unsupported` | The current connection ({0}) does not support dependency catalog queries. | 当前连接（{0}）不支持依赖目录查询。 |
| `No Dependents` | No views or foreign keys depend on this object. | 没有依赖此对象的视图或外键。 |

### 3.2 QuickDocPanel

| 键 | en | zh-CN |
| --- | --- | --- |
| `Comment` | Comment | 注释 |
| `No Table Comment` | This table and its columns have no comment. | 这张表与它的列都没有注释 |
| `Engine No Comment` | This engine does not provide comments. | 该引擎不提供注释 |
| `Columns Count` | Columns · {0} | 列 · {0} |
| `No Columns Read` | No columns read | 没有读到列 |
| `References` | References | 引用 |
| `No Foreign Keys` | No foreign keys | 没有外键 |
| `Column Not Found` | Table {0} has no column {1} | 表 {0} 里没有列 {1} |
| `Constraints` | Constraints | 约束 |
| `Nullable` | Nullable | 可空 |
| `NotNull` | Not null | 不可空 |
| `Primary Key` | Primary key | 主键 |
| `Default Value` | Default {0} | 默认 {0} |
| `No Column Comment` | This column has no comment. | 这一列没有注释 |
| `No Column Foreign Key` | This column has no foreign key. | 这一列没有外键 |
| `Default Value Inline` | · default {0} | · 默认 {0} |

### 3.3 TableDocument

| 键 | en | zh-CN |
| --- | --- | --- |
| `Where Placeholder` | Filter condition | 筛选条件 |
| `Order Placeholder` | Order column | 排序列 |
| `Reload Data` | Reload data | 重新载入数据 |
| `Stop Reading` | Stop current read | 停止当前读取 |
| `Where Order History` | WHERE / ORDER BY history for this table | 这张表的 WHERE / ORDER BY 历史 |
| `Undo Cell Edits` | Undo uncommitted cell changes | 撤销未提交的单元格改动 |
| `Redo Cell Edits` | Redo uncommitted cell changes | 重做未提交的单元格改动 |
| `Search Current Results` | Search current results | 搜索当前结果 |
| `Toggle Header Filter` | Enable/disable local header filter | 启用/停用表头本地筛选 |
| `View Table Ddl` | View DDL of this table | 查看这张表的 DDL |
| `View Executed Select` | View the SELECT actually executed for this page, including filter, sort and paging | 查看当前页实际执行的 SELECT，含筛选、排序与分页 |
| `Table Data Query` | Table data query · {0} | 表数据查询 · {0} |
| `No Query Executed` | No query executed yet | 还没有执行过查询 |
| `Compare…` | Compare… | 比较… |
| `Compare With Other Table` | Compare content with another table | 与另一张表比较内容 |
| `Export Excel Workbook` | Export to Excel workbook | 导出为 Excel 工作簿 |
| `Export Insert Statement` | Export to INSERT statement | 导出为 INSERT 语句 |
| `No History Entries` | No history entries yet | 还没有历史条件 |
| `All Rows` | All rows | 全部行 |
| `Tx Auto` | Tx: auto | Tx: 自动 |
| `Tx Manual` | Tx: manual | Tx: 手动 |
| `Tx Tooltip` | Click to start a transaction; in manual mode use the buttons on the right to commit or roll back | 点一下开始事务；手动后可用右侧按钮提交或回滚 |
| `Already In Manual Transaction` | Already in a manual transaction; finish it with Commit or Roll back | 已在手动事务里，用“提交事务”或“回滚事务”结束 |
| `Transaction Started` | Transaction started; changes are not persisted until commit | 已开始事务：之后的改动在提交前不落库 |
| `Begin Transaction Failed` | Failed to start transaction: {0} | 开始事务失败：{0} |
| `Transaction Committed` | Transaction committed | 事务已提交 |
| `Transaction Rolled Back` | Transaction rolled back | 事务已回滚 |
| `Transaction Commit Failed` | Commit transaction failed: {0} | 提交事务失败：{0} |
| `Transaction Rollback Failed` | Roll back transaction failed: {0} | 回滚事务失败：{0} |
| `Loading…` | Loading… | 载入中… |
| `Read Cancelled` | Read cancelled | 已取消读取 |
| `Table Not Loaded` | Table has not been loaded yet | 表还没有加载 |

### 3.4 TableEditorWindow

| 键 | en | zh-CN |
| --- | --- | --- |
| `New Table` | New table | 新建表 |
| `Modify Table` | Modify table | 修改表 |
| `Load Structure Failed` | Failed to load structure: {0} | 读取结构失败：{0} |
| `ReadOnly Blocked` | The current connection is read-only; structural changes cannot be applied. | 当前连接是只读的，不能执行结构变更 |
| `Untitled` | (untitled) | （未命名） |
| `Add Object` | Add object | 添加对象 |
| `Revert All Changes` | Revert all changes | 撤销全部改动 |
| `Apply Structure Changes` | Apply structural changes | 应用结构变更 |
| `Preview` | Preview | 预览 |
| `Toggle Preview` | Collapse/expand preview | 折叠/展开预览 |
| `Open In Console` | Open in query console | 在查询控制台中打开 |

复用既有键：`Copy`（复制）、`Save As…`（另存为…）、`Delete`（删除）、`Move Up`（上移）、`Move Down`（下移）、`Cancel`（取消）、`OK`（确定）、`Export CSV`（导出 CSV）、`Type`（类型）、`View`（视图）、`No Readable Definition`（{0} 没有可读的定义）。

## 4. 接线模式

1. 控件内部 `internal void RefreshLanguage()`：无条件重设页签、按钮、选项标签、ToolTip、占位符、Tx 标签等静态文案；依赖当前会话 / 数据的内文（对象名、列名、注释、默认值、列数、dialect.Id）只在打开时按当前语言渲染，不进静态重刷。
2. `SqlInlineEditor` 补 `PlaceholderText` 属性包装底层 `WatermarkText`，供 WHERE / ORDER BY 占位符热刷新。
3. 语言切换经 `ShellWindow.I18n.cs` 既有 `OnLanguageChanged` 收口：`RefreshObjectAndDocumentsLanguage()` 已遍历 `_objectPanel`、`_quickDoc`、`_tableDocs` 调 `RefreshLanguage()`，本批无需新增订阅点；未打开的面板下次露出即新语言。
4. 测试经 ShellWindow TestHooks 转发播种与回读钩子；TableDocument 独立挂载用例直接调 `RefreshLanguage()`。

## 5. 无头断言

`tests/DataSurf.Ui.Headless.Tests/I18nDebt2HeadlessTests.cs`，共 4 条 Fact，挂 `ShellWindowStaticStateCollection` 不并行；断言在 `Dispatch` 闭包内真读控件当前文本，不数 count：

1. `ObjectPanelTabsAndButtons_RefreshOnLanguageSwitch`：切到 en-US 后，Object 列页签标题、DDL「新标签页」按钮发生变化且等于 en 资源值（`Columns`、`New Tab`）。
2. `QuickDocSectionTitles_RefreshOnLanguageSwitch`：构造 QuickDoc 并以空会话渲染后，en 分区标题 `Comment`、`Columns Count`（0）、`References` 命中当前 body 文本。
3. `TableDocumentControls_RefreshOnLanguageSwitch`：切到 en-US 并 `RefreshLanguage()` 后，刷新按钮 ToolTip（`Reload Data`）、比较按钮（`Compare…`）、Tx 标签（`Tx Auto`）同步切换且等于 en 资源值。
4. `RestoredToChinese_AfterSwitchBack`：先切 en-US 再切回 zh-CN，列页签标题、新标签页按钮复原为 zh 资源值（`列`、`新标签页`）。

真读控件文本的断言合计 12 条（页签 / 按钮 / 分区标题 / ToolTip / Tx 标签 / 复原）。

## 6. 数据派生文案处理

- 带对象名 / 列名 / 注释 / 默认值 / 列数 / dialect.Id 的串只抽固定前缀或后缀模板，数据部分作为 `{0}` / `{1}` 占位参数，不把数据塞进 resx：`Definition Saved`（路径）、`Owner`（属主）、`Columns Count`（列数）、`Column Not Found`（表 / 列名）、`Default Value` / `Default Value Inline`（默认值）、`Table Data Query`（限定名）、`Dependency Catalog Unsupported`（dialect.Id）、`Load Structure Failed` / `Begin Transaction Failed` / `Transaction Commit Failed` / `Transaction Rollback Failed`（异常消息体）。
- 异常消息体保留原始 `ex.Message` 拼接，固定前缀走 resx；错误文案全文归 P2-6 采集线另批处理，本批不碰。

## 7. 门禁结果

- Release 构建：0 错误 0 警告。
- 全量测试：1511 通过 / 0 失败（Core 711、Ui 267、Headless 360，含本批新增 4 条无头断言；合并 #282 / #284 后实测）。
- `dotnet format --verify-no-changes`：退出 0。
- `tools/check-encoding.ps1`：0 违规。
- `tools/audit-i18n-keys.ps1`：en=zh=1608，只 en / 只 zh 差集 0，resx 与 g.cs 同步差异 0，代码引用缺失 resx 0（测试桩 1 条不计阻断）。

## 8. 未覆盖项与依据

- **树分组标签**（表 / 视图 / 键 / 索引 / 外键 / 检查 / 对象）：未连库时不渲染，无头会话不可回读；属独立一批 i18n 抽取，本批未动。
- **网格列头**：列头是结果集列名 / 别名（数据，不译）。
- **TableDocument 组合 summary 串**：行 / 列 / 上限 / 条件 / 排序 / 本页命中等单位与数值拼在同一串里，混着数据与错误消息，本批只抽纯固定状态文案；组合前缀与单位留后续批次。
- **TableDocument.Editing.cs / Grid4.cs / StructurePage.cs**：行内编辑提示、行操作确认、网格动作菜单、列管理浮层内文，本批未抽。
- **TableEditorWindow 表单列头与校验文案**：列 / 键 / 外键 / 检查表单的字段名（名称 / 注释 / 持久性 / 数据类型 …）、提交校验错误文案，本批未抽；`SeedSampleForDebug` 内的「应用用户」为调试桩，不动。
- **错误文案**：连接失败、读取失败、事务失败消息体全文归 P2-6 采集线另批处理，避免撞车。
- **菜单与工具条**：另一批抽取，本批未碰。
