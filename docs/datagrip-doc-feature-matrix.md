# DataGrip 官方文档功能点 ↔ DataSurf 本地实现矩阵

- 取证渠道：仅 JetBrains 官方 `jetbrains.com/help/datagrip` 与 `jetbrains.com.cn/help/datagrip`；优先 `/2026.3/` 版本化 URL；取不到版本化页时记「版本无关页 + 抓取日期」。
- 目录入口：一律从 `https://www.jetbrains.com/help/datagrip/2026.3/getting-started.html` 逐层进入，不猜 URL；目录有条目但页面取不到的，在状态列注明。
- 对齐台账：`docs/datagrip-coverage.md`（539 条数据库核心域 action）。能映射的填 action id 并标「台账已收口」；映射不上的汇总到本文末「台账遗漏」一节。
- 原文归档：关键段落英文原词落 `artifacts/datagrip-docs/<topic>.md`，本矩阵「文档原文要点」列保留英文原词，不翻译。
- 基线：首轮 worktree `C:\ds-wt-docmatrix`，分支 `docs/datagrip-feature-matrix`，基线 commit `e6c590a`；第二轮 worktree `C:\ds-wt-docmatrix2`，分支 `docs/datagrip-feature-matrix-r2`，基于 `origin/main`（`eb35d04`）。

## 状态图例

| 状态 | 判定口径 |
| --- | --- |
| `已实现` | 代码中存在对应入口或类型，证据可追溯到文件 / 类型名；必须在末列给代码位置，不凭印象打勾。 |
| `部分` | 核心路径可用，但分支功能、参数口径、回显或持久化缺一半；末列写清缺哪一半（入口 / 参数 / 回显 / 持久化）。 |
| `未做` | 台账无映射、代码无证据；列入 backlog。 |
| `不在范围` | 按 DataSurf 当前定位主动不做（如依赖 JCEF 地图组件的 Geo viewer、平台级调试器 / VCS / AI 等）。 |

## 列定义

`功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置`

## 覆盖顺序（11 个主题）

1. Data editor and viewer（首轮完整）
2. Run queries（首轮完整）
3. Database Explorer
4. User interface
5. Connection to a database
6. Database objects
7. Export and import
8. Schema comparison and migration
9. Database diagrams
10. Modify source code
11. User files

> 首轮交付：第 1、2 节完整行；第二轮补全第 3–11 节。全量总行数目标 200–300。

---

## 1. Data editor and viewer

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/data-editor-and-viewer.html`（Last modified 04 November 2026，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/data-editor-and-viewer.md`。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 打开数据库对象数据（双击 / F4 / Edit Data / 右键 Edit Data） | `data-editor-and-viewer.html#open-database-object-data` | Double-click a database object. Select a database object and press F4. Select a database object and click Edit Data on the toolbar. Right-click an object and select Edit Data. | 已实现 | `Jdbc.OpenEditor.Data`（台账已收口）；`src/DataSurf.Desktop/Shell/ShellWindow.Documents.cs:96` `OpenTableDocumentForTestAsync`；树入口 `src/DataSurf.Desktop/Schema/Tree/SchemaTree.cs` |
| 查询结果在 Database Output 的 Result 标签页打开 | `data-editor-and-viewer.html#view-query-result-set` | Run an SQL query. The data editor opens in the Result tab of the Database Output tool window. | 已实现 | `Console.TableResult.*` 系列（台账已收口）；结果页签 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Results.cs` |
| In-Editor Results（控制台内联结果窗格） | `viewing-query-results.html#in-editor-results-in-query-consoles` | Click In-Editor Results on the toolbar and run a query. The data editor opens in the query console in-editor results pane. | 未做 | 台账无映射；结果统一落外壳结果区，无内联结果开关与窗格 |
| 用户文件表格视图（DSV / 表格型文件，只读） | `data-editor-and-viewer.html#view-user-files-data-as-a-table` | For tabular data user files of supported formats … For such files, the table view is read-only. | 未做 | 台账无映射；DSV/CSV 用户文件只读表格视图未落地 |
| 视图模式切换：Table / Tree / Text / Transpose | `tables-view-data.html#data-view-modes` | You can browse and edit data in three modes: Table, Tree, Text, and Transpose. | 部分 | `Console.TableResult.ViewAsTable` / `ViewAsTreeTable` / `Transpose` / `ViewAsExtractor`（台账已收口）；`GridTreeWindow.cs`、`GridTransposeWindow.cs`、`GridExtractorWindow.cs`；缺：Text 提取器文本视图的完整切换闭环（待静态复核） |
| 单列 / 多列转置视图 | `tables-view-data.html#transpose-a-table-a-view-or-a-virtual-view` | You can rotate the table data from rows to columns and from columns to rows. You can combine the transpose action with other viewing modes. | 已实现 | `Console.TableResult.Transpose`（台账已收口）；`src/DataSurf.Desktop/Grid/Actions/GridTransposeWindow.cs` |
| 重新加载数据（Reload Page / Ctrl+F5） | `tables-view-data.html#reload-data-for-the-table-view` | Reload data for the table view to synchronize the data that you see in the editor with the contents of the database. | 已实现 | `Console.TableResult.Reload`（台账已收口）；`ShellWindow.ReloadCurrentResultAsync`（菜单「重新执行结果查询」） |
| 列管理弹窗（查找 / 显隐 / 排序 / 固定 / 复制名与类型） | `tables-view-data.html#manage-columns` | Use the Manage Columns popup to find columns, show or hide them, change their order, and pin or unpin them. | 部分 | `Console.TableResult.ColumnsList` / `ColumnsList.CopyNames` / `ColumnsList.CopyNamesAndTypes`（台账已收口）；`src/DataSurf.Desktop/Grid/Columns/GridColumnsWindow.cs`；缺：弹窗内按名搜索定位、Alt+Up/Down 列序调整（待静态复核） |
| 固定列 Pin / Pin Up To Here / Unpin All | `tables-view-data.html#pin-columns` | To pin one or more columns, select them, right-click on the header, and select Pin Column or Pin Columns. You can also select Pin Columns Up to Here. | 已实现 | `Console.TableResult.PinColumns` / `PinColumnsUpToHere` / `UnpinAllColumns` / `ColumnsList.UnpinSelected`（台账已收口）；固定列逻辑 `src/DataSurf.Desktop/Grid/` 列固定相关部分 |
| 适应列宽（Fit Columns to Window） | `tables-view-data.html#fit-columns-to-the-editor-width` | To automatically resize columns to fit the available width of the data editor, right-click a column header and select Fit Columns to Window. | 已实现 | #62 列头菜单「使列适应窗口」；`src/DataSurf.Desktop/Grid/View/ResultGridView.Interaction.cs` `autoFit` 项 |
| 查看生成结果表的查询（View Query） | `tables-view-data.html#view-the-query-that-generated-the-result-table` | To see the query that was used to generate the result table, click Show Options Menu and select View Query. | 已实现 | `Console.TableResult.ShowQuery` / `ShowQueryForResultSet`（台账已收口）；`ShellWindow.cs:1898/1900`「显示结果查询…」 |
| 预览 DML（Preview Pending Changes） | `tables-view-data.html#preview-dml` | When you insert, delete, or modify data in a table editor, you can preview the query that DataGrip uses to perform selected operations. | 已实现 | `Console.TableResult.PreviewDml`（台账已收口）；`ShellWindow.cs:9920` `ShowEditDmlPreview` |
| 热力图配色（Sequential / Diverging） | `tables-view-data.html#apply-a-heatmap` | On the grid toolbar, click Table Coloring Options and select the color schemes: Sequential … Diverging … | 未做 | 台账无映射；按列 / 按值的条件着色与热力图未落地 |
| 值编辑器（Value editor：换行 / 软换行 / 格式化 / 数组网格） | `tables-view-data.html#value-editor` | Value editor is a separate editor where you can edit data that is stored in the cell. To enable soft wrap in the editor, click Toggle Soft-Wrap. … You can view and edit the arrays in a dedicated grid in Value editor. | 部分 | `Console.TableResult.MaximizeEditingCell`（台账已收口）；`src/DataSurf.Desktop/Grid/Editing/CellTextWindow.cs:40` 自动换行、`:44` 格式化；缺：数组专用编辑网格、Hide Deleted Elements 开关 |
| 图片预览（Preview images，LOB 字节上限） | `tables-view-data.html#preview-images` | You can preview images in the value editor. … the default LOB size is limited to 1024 bytes. | 未做 | 台账无映射；大对象查看 `LargeObjectWindow.cs:30` 存在，但图片渲染预览未落地 |
| 聚合视图（Aggregate view，多格选值汇总） | `tables-view-data.html#aggregate-view` | In the Aggregate view, you can select values of multiple cells and get a single summary value. | 已实现 | `Console.TableResult.AggregateView` / `EnableAllAggregators` / `DisableAllAggregators` / `CopyAggregatorResult`（台账已收口）；`src/DataSurf.Desktop/Grid/Editing/ResultGridView.Aggregate.cs` |
| 单记录视图（Record View，单 / 双列布局） | `tables-view-data.html#single-record-view` | You can view and edit the values of a certain record using a single record view in a side panel of the data editor. | 已实现 | `Console.TableResult.ShowRecordView` / `ToggleRecordView`（台账已收口）；`src/DataSurf.Desktop/Grid/Actions/GridRecordWindow.cs` |
| 图表可视化（多图型 / 多系列 / 导出 PNG） | `tables-view-data.html#visualize-data` | The available chart types are as follows: bar, pie, area, line, scatter, bubble, stock, area range, and histogram. … To delete a series, click Remove in the upper-right corner. | 部分 | `Console.TableResult.ShowChart` / `SwitchTo.ChartView` / `CloseChart`（台账已收口）；`src/DataSurf.Desktop/Grid/Actions/GridChartWindow.cs`；缺：多系列配置面板、系列设置（Add Column / Modifier）、导出 PNG |
| 地理数据查看器（Geo viewer，PostGIS / DSV，WKT / WKB / 4326） | `tables-view-data.html#view-geographical-data` | Geo viewer works with data from your PostgreSQL database tables and tabular data files … DataGrip supports coordinates in the following formats: WKT, WKB, and PostGIS geometry 4326. | 不在范围 | 依赖 JCEF 地图组件，DataSurf 当前定位不做；无台账 action |
| 排序触发：点击列名旁排序图标，默认发新 ORDER BY | `tables-sort.html` | To sort column data, click a sorting icon near the column name. By default, a new ORDER BY query is sent to the database each time you click a column name. | 部分 | 见 `datagrip-doc-deltas.md` D1；入口为 Alt+单击 / Alt+双击 / 右键 ORDER BY，非列名旁图标裸点；服务端下推 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:64` `PushOrderingAsync` |
| 客户端排序开关（Sort via ORDER BY） | `tables-sort.html` | You can also sort the data on the client side. To do that, click Show Options Menu and deselect the Sort via ORDER BY option. | 未做 | 台账无映射；无该开关，仅在下推抛异常时退回本地排序 |
| 叠加排序（Stacked sorting，Alt 追加列） | `tables-sort.html` | The column sorting is not stacked by default. … If you prefer to use the stacked sorting, click the sorting icon while pressing Alt. | 已实现 | `Console.TableResult.ColumnSortAddAsc` / `ColumnSortAddDesc`（台账已收口）；`src/DataSurf.Desktop/Grid/View/ResultGridView.HeaderGesture.cs:24-29`；翻转规则 `src/DataSurf.Core/Results/GridParity/SortToggle.cs`；规则测试 `GridHeaderOrderRuleTests.cs` |
| 排序级别序号（marker 右侧 1/2/3） | `tables-sort.html` | The number to the right of the marker (1 on the picture) is the sorting level. You can sort by more than one column. | 部分 | 见 `datagrip-doc-deltas.md` D2；`src/DataSurf.Desktop/Grid/View/ResultGridView.Rendering.cs:217` `SortIndicator`；首列（优先级 1）未画级别号 |
| ORDER BY 字段手写查询 | `tables-sort.html#sort-table-data-with-a-query` | In the ORDER BY field, type your query. The query syntax is the same as in the ORDER BY clause but without the keyword. | 已实现 | `Console.TableResult.EditOrdering`（台账已收口）；`src/DataSurf.Desktop/Grid/Filtering/GridOrderingDialog.cs:89`；`src/DataSurf.Core/Sql/GridQueryBuilder.cs:40` |
| 主键默认排序（Sort tables by numeric primary key） | `tables-sort.html#set-default-sorting-by-a-primary-key` | For the tables that have a numeric primary key, DataGrip can sort the data by that key. … Select Ascending or Descending to set the sorting order. | 未做 | 台账无映射；主键默认排序规则与设置项未落地 |
| 本地筛选（列头漏斗取值列表，记住条件） | `tables-filter.html#use-the-local-filter` | In the header of the column, click the filter icon that appears. To filter the rows by values, either select the values from the list or enter them into the text field. | 已实现 | `Console.TableResult.ColumnLocalFilterWithCell` / `ColumnLocalFilterClearAll`（台账已收口）；`src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs` 取值筛选浮层 |
| 快速筛选 Filter by（右键单元格按值条件） | `tables-filter.html#use-quick-filtering-options` | Right-click a cell or multiple cells and navigate to Filter by. Select an option that you want to apply. | 部分 | 只保留 / 排除当前值 `ResultGridView.Interaction.cs:384-390`；缺：按单元格值的多算子（大于 / 小于 / 包含等）服务端条件 |
| 表内搜索（Ctrl+F Filter Rows 即筛行） | `tables-filter.html#filter-rows-when-you-run-a-search` | Press Ctrl+F and select Filter Rows. Start typing your search query. Filter rows. | 部分 | `Console.TableResult.Find` / `FindInGrid`（台账已收口）；缺：Ctrl+F 搜索即筛行的模式切换 |
| WHERE 字段手写查询（WHERE 子句语法，LIKE 通配符） | `tables-filter.html#filter-table-data-with-a-query` | In the WHERE field, type your query. The query syntax is the same as in the WHERE clause but without the keyword. … you can use SQL wildcards within the LIKE expressions. | 已实现 | `Console.TableResult.EditFilterCriteria`（台账已收口）；`src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs:82`；`src/DataSurf.Core/Sql/GridQueryBuilder.cs:32` |
| 筛选历史（WHERE / ORDER BY 字段 Alt+↓ 打开历史） | `settings-tools-database-data-views.html` | Filter history size: Number of recently-used filtering conditions that are saved for a table in a data editor. … click the WHERE or ORDER BY field and press Alt+Down. | 未做 | 台账无映射；条件历史保存与下拉未落地 |
| 添加行（Add Row / Alt+Insert） | `rows.html#add-a-row` | Click Add Row on the toolbar. Alternatively, right-click the table and select Add Row from the context menu. Press Alt+Insert. | 已实现 | `Console.TableResult.AddRow`（台账已收口）；`src/DataSurf.Desktop/Grid/Editing/InsertRowWindow.cs:26` |
| 删除行（Delete Row / Ctrl+Y / Delete） | `rows.html#delete-a-row` | Select a row or rows. … Click Delete Row on the toolbar. Alternatively, press Ctrl+Y or Delete. | 部分 | `Console.TableResult.DeleteRows`（台账未实现清单列名）；菜单「删除选中行…」`ResultGridView.Interaction.cs:275`；按主键 DELETE 链路与确认口径待静态复核 |
| 清空整表（Truncate…） | `rows.html#remove-all-rows-in-a-table` | Right-click a table and navigate to Object Actions ｜ Truncate…. | 已实现 | `DatabaseView.Alterations.TruncateTableAction`（台账已收口）；`Struct2SelfCheck.cs:228` `TruncateBeatAsync`；`src/DataSurf.Abstractions/SqlDialect.cs:23` |
| 克隆行（Clone Row / Ctrl+D） | `rows.html#clone-rows` | To clone a row, right-click the row and select Clone Row. Alternatively, select the row and press Ctrl+D. | 已实现 | `Console.TableResult.CloneRow`（台账已收口）；菜单「复制行…」`ResultGridView.Interaction.cs:499`；`InsertRowWindow.cs` 预填 |
| 粘贴 CSV 多行（Ctrl+V 按逗号拆列） | `rows.html#paste-csv-lines` | You can directly paste multiple CSV lines into a table. The original lines will be split into columns in accordance with the commas. | 未做 | 台账无映射；CSV 行批量粘贴拆列未落地 |
| 提交 / 撤销改动（Tx:Auto 提交；Tx:Manual Submit + Submit and Commit；Revert Selected） | `submitting-and-reverting-changes.html#submit-changes-manually` | Tx:Auto mode: click Submit … Tx:Manual mode: click Submit to submit your changes and Submit and Commit to commit. | 已实现 | `Console.TableResult.Submit` / `SubmitAndCommit` / `RevertSelected`；`Console.Transaction.Commit` / `Rollback`（台账已收口）；`src/DataSurf.Desktop/Shell/Grid/ShellWindow.ResultEdit.cs:634` `CommitEditsAsync` |
| 分页导航（First / Previous / Next / Last，Change page size） | `rows.html#navigate-between-subsets-of-rows` | First Page … Previous Page … Next Page … Last Page … Alternatively, press Ctrl+Alt+Up / Down. | 已实现 | `Console.TableResult.FirstPage` / `PreviousPage` / `NextPage` / `LastPage`（台账已收口）；`src/DataSurf.Desktop/Grid/` 分页栏 `ResultGridView.Paging.cs` |
| 跳转指定行（Go To ｜ Row… Ctrl+G） | `rows.html#go-to-a-specified-row` | To navigate to a row with a specified number, right-click the table and select Go To ｜ Row… Ctrl+G. | 未做 | 台账无映射；Go To Row 对话框未落地 |
| 相关行导航（Go To ｜ Related Rows，外键双向） | `rows.html#navigate-between-related-rows` | Right-click a row or cell in a table and select Go To ｜ Related Rows. … Records that the current record references. Records that reference the current record. | 部分 | `Console.TableResult.GotoReferencedResult` / `GotoReferencingResult`（台账已收口）；`src/DataSurf.Desktop/Grid/Actions/ReferencingWindow.cs:19`；被引用行跳转路径待静态复核 |
| 单元格 SQL 表达式模式（Edit / Set SQL Expression，Convert to Literal） | `cells.html#sql-expressions` | You can use raw SQL in grid cells by switching a cell value to SQL expression mode. … To convert an SQL expression grid cell back to literal, right-click it and select Convert to Literal. | 部分 | `Console.TableResult.ToggleSqlExpressionMode`（台账未实现清单列名）；`src/DataSurf.Desktop/Grid/Editing/SqlExpressionEditorWindow.cs`；表达式模式切换入口与回转字面量待静态复核 |
| 单元格默认值 / NULL（Set DEFAULT / NULL） | `cells.html#manage-default-and-null-values-for-a-cell` | When a new row is created and no values are specified for some cells, those cells are filled with their respective default … or NULL values. | 已实现 | `Console.TableResult.SetDefault` / `SetNull`（台账已收口）；菜单 `ResultGridView.Interaction.cs:473`「设为 NULL」、`:489`「设为 DEFAULT」 |
| 多格批量编辑（选区间统一键入，Enter 确认） | `cells.html#edit-multiple-cell-values-simultaneously` | Select a range of cells that you want to edit. Start typing a new value. The changes are applied to all the selected cells. | 未做 | 台账无映射；区间批量赋值未落地 |
| LOB 另存文件（Save LOB） | `cells.html#saving-an-lob-into-a-file` | You can save a binary large object (BLOB or LOB) from a cell into a file. Right-click the cell that contains the LOB and select Save LOB. | 已实现 | `Console.TableResult.SaveLobAs`（台账已收口）；`src/DataSurf.Desktop/Schema/Windows/LargeObjectWindow.cs:30` |
| 跨表复制粘贴单元格（类型自动转换） | `cells.html#copy-and-paste-cells-between-tables` | You can copy and paste selected cells and ranges of cells – within the same table or from one table to another one. … DataGrip converts data types automatically if and as necessary. | 未做 | 台账无映射；跨表单元格粘贴未落地 |
| 值补全（本地列值 Ctrl+Space） | `cells.html#use-value-completion` | The completion is local, so its options are based on other values in the current column which are already loaded. | 部分 | 编辑器补全 `src/DataSurf.Core/Editor/` `SqlCompletionProvider.cs:9`；网格单元格内本地值补全待静态复核 |
| 单元格快速操作浮层（quick actions popup toolbar，可自定义） | `cells.html#quick-actions-popup-toolbar` | When you select a grid cell, depending on the data type and contents, DataGrip shows a popup toolbar with quick actions for working with cell contents. | 未做 | 台账无映射；单元格快捷操作浮层未落地 |
| 数据比对（Compare Data：Tolerance / Detect column insertion） | `compare-data.html` | The Tolerance parameter defines how many columns might differ to consider two rows equal. … If the Detect column insertion option is on, the most different columns are ignored. | 部分 | `DatabaseView.ShowContentDiff` / `Console.TableResult.CompareCells`（台账已收口）；`src/DataSurf.Desktop/Grid/Export/ResultCompareWindow.cs`、`CellCompareWindow.cs`；缺：Detect column insertion 开关、Tolerance 参数输入框 |
| 数据提取器（内置格式 / 自定义脚本 / CSV Formats 对话框） | `data-extractors.html` | Predefined scripts … SQL Inserts, SQL Updates, Where Clause, CSV, TSV, Pipe-separated, Excel, HTML, JSON, Markdown, XML … Create them using Groovy or JavaScript. | 部分 | `Console.TableResult.ExportToClipboard` / `CopyColumnName` 等（台账已收口）；`src/DataSurf.Desktop/Grid/Export/CsvExportOptionsWindow.cs`；缺：XLSX / HTML / Markdown / XML 提取器、脚本自定义提取器 API、CSV Formats 对话框全套配置 |
| 整表复制到剪贴板（不受页大小限制） | `cells.html#context-menu` | Export Table to Clipboard: Copy the whole table to the clipboard. This action does not depend on Limit page size to setting. | 未做 | 台账无映射；整表（跨页）复制到剪贴板未落地 |
| 比较两个结果集（Compare Data 选第二个结果集） | `viewing-query-results.html#compare-two-result-sets` | In the Database Output tool window, click Compare Data, and select the result set that you want to add to diff. | 部分 | `src/DataSurf.Desktop/Grid/Export/ResultCompareWindow.cs`；结果集间 diff 入口与 Tolerance 待静态复核 |

---

## 2. Run queries

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/run-a-query.html`（Last modified 30 October 2026，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/run-a-query.md`。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| F4 从数据源打开查询控制台 | `run-a-query.html#run-statements-in-a-query-console` | In the Database Explorer, click the data source. Press F4 to open a query console. | 已实现 | `Console.Open` / `Jdbc.OpenConsole.New`（台账已收口）；`src/DataSurf.Desktop/Shell/` `ConsoleActions.cs:16` `OpenConsole`、`:28` `OpenConsoleNew` |
| Execute / Ctrl+Enter 执行语句 | `run-a-query.html#run-statements-in-a-query-console` | Click Execute on the toolbar. Alternatively, press Ctrl+Enter. | 已实现 | `Console.Jdbc.Execute`（台账已收口）；`ShellWindow.cs:1918` 菜单「执行光标处语句 F5」 |
| 执行整个脚本（all statements） | `run-a-query.html#run-statements-in-a-query-console` | If you have several statements, select whether you want to execute all statements or a single statement. | 已实现 | `Console.Execute`（台账已收口）；`ShellWindow.cs:1919` 菜单「执行整个脚本」 |
| 执行光标处语句 / 选中内容 / 片段 | `run-a-query.html#run-statements-in-a-query-console` | You can select (highlight) the fragment of code that you want to execute. It can be a subquery or a group of statements. DataGrip executes only the selection. | 已实现 | `Console.Jdbc.Execute.Selection` / `Console.Execute.Multiline` / `Console.Jdbc.Execute.3` / `Execute.Snippet`（台账已收口）；`ConsoleActions.cs:114/122/172/185` |
| 语句选择器（Statements window：逐条切换 / Customize 总是跑光标语句） | `run-a-query.html#run-statements-from-an-open-file` | In the Statements window, press Enter to run the selected statement. You can switch between other entries to run another set of statements. … click Customize to define whether you want to see the chooser or always run the statement under the caret. | 未做 | 台账无映射；语句选择浮层与 Customize 选项未落地 |
| 长查询完成通知（>20s，Notifications） | `run-a-query.html#run-statements-in-a-query-console` | DataGrip can notify you when a query finishes after running for more than 20 seconds. … select Database queries that took much time and enable the notification type. | 未做 | 台账无映射；长查询完成通知未落地 |
| 打开并运行 SQL 文件（20MB 上限，超出仅前 2.5MB；文件类型关联） | `run-a-query.html#run-statements-from-an-open-file` | The limitation for the file size is 20 MB. When you open a file that is larger than 20 MB, you see only first 2.5 MB of the file. The file should be associated with the SQL file type. | 部分 | `Jdbc.OpenConsole.New.InPath`（台账已收口）；`ConsoleActions.cs:44` `OpenConsoleInPath`；缺：文件大小截断、SQL 文件类型关联 |
| 未挂数据源文件选择数据源附着 | `run-a-query.html#run-statements-from-an-open-file` | If the SQL file is not attached to a data source, select the data source that you want to attach it to in the `<data source>` list. | 部分 | 会话切换有既有链路；文件附着数据源的下拉入口待静态复核；台账无独立映射 action |
| 运行存储过程 / 函数（Run Function，Execute Routine 参数窗，Run from 勾选） | `run-a-query.html#run-stored-procedures` | Right-click a stored function that you want to execute and select Run Function. In the Execute Routine window, type all the necessary parameter values, and click OK. | 部分 | `DatabaseView.ExecuteRoutine`（台账已收口）；`SchemaTree.cs:1937`、`SchemaActions.RoutineCall`；缺：Execute Routine 参数填入并执行的对话框 |
| SELECT 结果导出到文件（Execute to File，选格式与提取器） | `run-a-query.html#run-select-statements-and-save-results-into-files` | Right-click a SELECT statement. Select Execute to File and select the output format. In the Export Data dialog, specify the extractor. | 已实现 | `Console.TableResult.ExportToClipboard`（台账已收口）；`ShellWindow.cs:1504`「导出结果」、`ResultGridView.cs:994`「导出为…」 |
| Structure 工具窗（Alt+7）选语句右键 Execute | `run-a-query.html#run-statements-from-structure-tool-window` | In the Structure tool window Alt+7, select one or several statements, right-click them, then select Execute. | 未做 | `ActivateStructureToolWindow` 已实现（结构大纲面板）；从大纲选语句执行的动作未落地 |
| 跨数据库查询（Workspace Data Source，`#Vendor.schema.table` 限定语法，跨源 JOIN） | `run-a-query.html#run-cross-database-queries` | On the Database Explorer toolbar, click Add and select Workspace Data Source. … JOIN #PostgreSQL.guest.public.customer c JOIN #MySQL.sakila.payment p … | 部分 | `Database.JoinAcrossDataSources`（台账已收口）；`SchemaTree.cs:1867`「跨数据源联表…」；单源提示、多源仅提示限定口径；跨源 JOIN 执行与限定语法补全未落地 |
| 查询执行设置入口（Open Query Execution Settings → Database ｜ Query Execution） | `run-a-query.html#view-query-execution-settings` | Open a query console and click Open Query Execution Settings on its toolbar. Open settings … navigate to Database ｜ Query Execution. | 部分 | `src/DataSurf.Desktop/Shell/Settings/SettingsWindow.SqlExecution.cs`（事务模式、执行前确认、命令 / 连接超时）；缺：结果输出位置、新页签、页签名等 Query Execution 设置项 |
| 取消运行语句（Cancel Running Statements；进度条悬停；双击警告终止远程进程；10s 空闲警告） | `run-a-query.html#cancel-running-statements` | To cancel running statements, click Cancel Running Statements on the toolbar. … If you click the Cancel Running Statements button two times, DataGrip displays a warning where you can terminate the remote process or wait a bit longer. … warning after 10 seconds of idle canceling. | 部分 | `Console.Jdbc.Cancel`（台账已收口）；`ShellWindow.cs:1922`「停止执行」；缺：双击二次确认警告、远程进程终止确认、空闲 10s 警告 |
| 取消连接创建（Connection canceled 提示） | `run-a-query.html#cancel-connections` | You can stop the process of creating a connection. … The connection will be stopped, and you will see the Connection canceled message. | 未做 | 台账无映射；建连过程取消与提示未落地 |
| Deactivate 仅停本地、服务端继续执行（口径） | `run-a-query.html#cancel-running-statements` | If you click Deactivate on the toolbar of Database Explorer, it will stop the query in DataGrip, but the query will continue its execution in the database. | 部分 | 停用连接 `UiSettings.DeactivatedConnections`；服务端继续执行的口径未在界面显式提示 |
| 解析模式 Playground / Script（USE / SET search_path 覆盖上下文；本地文件附着会话后才有 schema 选择器） | `run-a-query.html#resolve-modes` | Playground: default mode for query consoles. … Script: default mode for local SQL files. The USE SQL statement (SET search_path TO for PostgreSQL) overrides the default context. | 未做 | `UiSettings.ResolveUseFileScope` 字段存在；Playground / Script 模式切换 UI 与上下文覆盖口径未落地 |
| 用户参数（? 占位；正则自定义参数模式；位置 / 命名参数） | `run-a-query.html#user-parameters` | The patterns for SQL parameters are specified by using regular expressions. … For positional user parameters, each occurrence is treated separately … For named user parameters, all occurrences with the same name are treated as the same parameter. | 部分 | `Console.Jdbc.ToggleParameters`、`Sql.EditParameter`（台账已收口）；`src/DataSurf.Desktop/Editors/ParameterDialog.cs:20`；识别 `$1` / `?` / `@p0`；缺：命名参数正则配置、同名参数合并取值 |
| 参数化语句执行前填值（第二列输入 / View Parameters） | `run-a-query.html#run-parameterized-statements` | If you have parameters in your statement, DataGrip will prompt you to specify the values of the parameters before you execute the statement. | 已实现 | `Console.Jdbc.ToggleParameters`（台账已收口）；`ParameterDialog.cs` 逐项填值、NULL 勾选 |
| 数组作为参数值 | `run-a-query.html#array-as-a-parameter` | In the following example, the ? parameter can be replaced with 206, 'John', 'Smith' value. | 未做 | 台账无映射；数组参数绑定未落地 |
| 预览表结构（Ctrl+Q Quick Documentation，含 CREATE DDL） | `run-a-query.html#preview-table-structure` | To preview a table structure in an SQL statement, select the table and press Ctrl+Q. The Quick Documentation popup that appears contains the CREATE DDL script. | 已实现 | `DatabaseView.PropertiesAction`（台账已收口）；`SchemaTree.cs:1742`「快速文档」；`QuickDocPanel.cs:10` |
| 查询历史对话框（筛选 / 双击粘贴 / Delete 删单条） | `run-a-query.html#view-history-of-executed-statements` | To filter information, start typing your search query. … double-click the query … To delete a record from history, select the record and press Delete. | 部分 | `Console.History.Browse` / `Next` / `Previous`、`Console.Jdbc.BrowseHistory`（台账已收口）；`src/DataSurf.Desktop/Workspace/History/HistoryPanel.cs:34`；缺：单条历史 Delete 删除（现仅整段清空 `ClearAllAsync`） |
| 结果在 Result 标签页查看 | `run-a-query.html#view-results` | The data editor with query results appears in the Result tab of the Database Output tool window. | 已实现 | 结果区 Result 页签 `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Results.cs` |
| 新查询开新页签 / 自定义页签名（注释后文本）/ 固定结果页签 | `viewing-query-results.html` | Open a new tab for each new query. … You can define a tab title in the comment section before the query. … Right-click the tab header and select Pin Tab. | 未做 | 台账无映射；页签固定、注释取标题、每次新查询开新页签未落地 |
| 结果集在编辑器标签页打开（Open in Editor Tab） | `viewing-query-results.html#open-result-sets-in-editor-tabs` | On the result toolbar, click Open in Editor Tab. The result set opens in an editor tab, like a database table. | 未做 | 台账无映射 |
| Output 标签页查看查询日志（用户与内部查询） | `viewing-query-results.html#view-query-log` | On the Output tab of the Database Output tool window, you can see a log of user and internal queries. | 部分 | `Console.DbmsOutput` / `ConsoleView.ClearAll`（台账已收口）；输出面板存在；内部查询日志未与用户查询区分 |

---

## 3. Database Explorer

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/database-explorer.html`（Last modified 17 August 2026，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/database-explorer.md`。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 数据源 / schema / 表 / 视图层级树展示 | `database-explorer.html#overview` | The available data sources are shown as a tree of data sources, schemas, tables, and so on. | 已实现 | `Schema/Tree/SchemaTree.cs`；分组节点 `SchemaTree.Nodes.cs:417`；对象引用 `SchemaTree.Nodes.cs:425` |
| 无数据源时的快速动作（建数据源 / demo 数据源） | `database-explorer.html#overview` | If no data sources are currently defined, Database Explorer displays the quick actions that help you start creating a data source or use the demo data sources. | 部分 | 空态链接 `Connections/Profiles/EmptyStateLinks.cs`；空态面板 `Connections/Profiles/EmptyStatePanel.cs`；演示库种子 `Connections/Testing/DemoSeeder.cs`；新建向导 `Connections/Wizard/NewDataSourceWizard.cs:10` |
| 树内快速搜索（起名字高亮命中，Speed Search Filter，↑↓ 切换） | `database-explorer.html#find-database-objects` | To search for a database object in Database Explorer, start typing the object's name. Matching database objects will be highlighted. To move between several highlighted items, press ↑ and ↓. | 未做 | 无树内 speed search 命中高亮；仅有独立全局搜索窗 `Schema/Windows/ObjectSearchWindow.cs:55`，入口 `Shell/Chrome/ShellWindow.Menus.cs:310`（Find Object… Ctrl+Alt+O） |
| 对象筛选：数据源设置内 Object filter（`<type>:[-]<pattern>` 正则，Ctrl+Q 语法提示） | `database-explorer.html#filter-database-objects` | In the Schemas tab, navigate to Object filter and enter the pattern. In the Object filter field, press Ctrl+Q for the information about syntax. | 未做 | 无对应实现；无 Object filter 正则模式输入与语法提示 |
| 对象筛选：工具窗 View Options → Filter 按对象类型勾选（All / None / Invert） | `database-explorer.html#filter-database-objects` | In the toolbar, click View Options and select Filter. Select or deselect the items that you want to see or hide. | 未做 | 无对应实现；无对象类型勾选面板 |
| Schema 选择器（N of M 按钮，勾选要显示的 schema，内省后显示） | `database-explorer.html#show-more-schemas` | To see more schemas under your new data source node, click the N of M button and select the ones you need. DataGrip will introspect and show them. | 已实现 | `Schema/Windows/SchemaPickerWindow.cs:132`；隐藏模式菜单 `Schema/Tree/SchemaTree.Menus.cs:313-329`；隐藏清单 `SchemaTree.cs:238` |
| 分组节点 F4 以表格视图查看对象清单 | `database-explorer.html#view-a-group-in-a-table` | In the Database Explorer, click a node that groups database objects, and press F4. | 部分 | 表 / 视图双击 / F4 打开数据页 `SchemaTree.Menus.cs:660-661`；分组节点（tables / views 文件夹）F4 清单视图待静态复核 |
| 快速文档 Ctrl+Q（对象信息 + CREATE DDL） | `database-explorer.html#view-quick-documentation` | Quick documentation displays information about the item. To view the information, select the item and press Ctrl+Q. | 已实现 | `Schema/Editor/Panels/QuickDocPanel.cs:10`；树菜单 `SchemaTree.Menus.cs:734` |
| Scroll from Editor：编辑器光标定位对象 → 树滚动并高亮对应节点 | `database-explorer.html#scroll-to-the-object-opened-in-editor` | Place the caret over the object's name in code editor. Then, in Database Explorer tool window toolbar, click Scroll from Editor. The corresponding nodes will open and the object will be highlighted in the database tree. | 已实现 | `Shell/Navigation/ShellWindow.Tree5b.cs:37` `ScrollFromEditorAsync`；入口 `ShellWindow.Menus.cs:312`；AutoscrollFromSource 开关 `Workspace/Bookmarks/BookmarksListView.cs:119` |
| 文件夹分组数据源（Move To Folder / 新建文件夹 / 子文件夹 / 拖拽归组） | `database-explorer.html#use-folders-in-the-tree` | Database Explorer allows creating folders and grouping data sources in them. You can also move one folder to another and create subfolders. | 部分 | 分组模型 `Schema/Tree/TreeGroupingModel.cs:38`（`AddFolder`/`MoveToGroup`/`MoveToTopLevel`）；分组面板 `TreeGroupingPanel.cs:46`；拖拽 `SchemaTree.DragDrop.cs`；**仅会话内存，重启不保留**，不回写配置文件 |
| 文件夹 / 数据源排序：Move Up / Down（Alt+Shift↑↓）、Move To Top Level | `database-explorer.html#reorder-folders-and-data-sources` | To move an item up and down the list, select Move \| Up and Move \| Down. Alternatively, press Alt+Shift+↑ and Alt+Shift+↓. To move an item to the highest level of the tree, select Move \| To Top Level. | 部分 | 模型 `TreeGroupingModel.cs:86-89`（`ShiftUp`/`ShiftDown`）、`:79`（`MoveToTopLevel`）；上移 / 下移 / 置顶菜单入口与快捷键待静态复核 |
| 树视图选项：分组（Data Sources / Databases and Schemas / Server and Database Objects / Object Elements / Schema Objects） | `database-explorer.html#customize-the-view-of-objects` | To group, enable, or sort data sources, click View Options on the Database Explorer toolbar and select the necessary options. | 部分 | `TreeGroupingModel.cs:32`（`SortByName`/`SortByType`/`FoldersFirst`）、`TreeGroupingPanel.cs:15-17`；DG 细粒度分组开关（元素 / 模式对象 / 服务器与库对象分组）未落地 |
| 非主要对象分组开关（Database Objects / Server Objects 节点） | `database-explorer.html#toggle-groups-for-non-major-objects` | By default, non-major objects are grouped in the Database Objects and Server Objects nodes. To toggle this grouping, click View Options… View in Groups and click Database and Server Objects. | 部分 | 树有 Database Objects / Server Objects 节点（角色节点 `SchemaTree.Nodes.cs:160`）；分组开关未落地 |
| 数据源 / 对象配色：Set Color（Auto / No Color / 预设色 / Custom / Apply to Children），颜色多区域显示 | `database-explorer.html#assign-colors-to-folders-and-database-objects` | Right-click the tree item and navigate to Set Color. Select either: Auto; No Color; `<color_name>`; Custom; Apply to Children. The color can be enabled in Database Explorer, code editor and data editor tab headers, code editors and grids, and in toolbars. | 部分 | 渲染 `SchemaTree.ColorTags.cs:19`；菜单 `SchemaTree.AlterMenus.cs:40`；面板 `Schema/Windows/ObjectColorTagPanel.cs`；配色规则 `Windows/ColorRuleSettingsPanel.cs`；缺 Auto 继承 / No Color 重置 / Custom 色相对话框与多区域显示口径待核 |
| 树缩进引导线（Appearance \| Tree Views \| Show indent guides） | `database-explorer.html#show-tree-indent-guides` | In the Database Explorer, you can display vertical lines that mark indent levels. In the Tree Views section, enable the Show indent guides option. | 未做 | 无对应实现 |
| 节点详情：对象注释、最近刷新时间（View Options → Node Details） | `database-explorer.html#show-comments-and-last-refresh-date` | You can view comments and last refresh timestamps for the objects in the database tree. In the toolbar, click View Options, navigate to Node Details and select Comments and Schema Refresh Time. | 未做 | 无对应实现；树节点不显示注释与刷新时间 |
| 按名称前缀分组（Schema Objects by Prefix，分隔符 `_` `-` `$`） | `database-explorer.html#group-object-by-prefix` | To group objects by prefix, click View Options… Schema Objects by Prefix. The following characters are treated as prefix delimiters: `_`, `-`, and `$`. | 未做 | 无对应实现 |
| 工具栏 New（数据源 / 控制台 / 驱动） | `database-explorer.html#toolbar` | New — Create a new data source, query console, or a driver. | 已实现 | 新建数据源向导 `Shell/Navigation/ShellWindow.NewDataSource.cs:10`；新建查询菜单 `SchemaTree.Menus.cs:222`；驱动配置 `Connections/Dialog/CustomDriverDialog.cs` |
| 工具栏 Data Source Properties（Ctrl+Alt+Shift+S） | `database-explorer.html#toolbar` | Data Source Properties Ctrl+Alt+Shift+S — Open the Data Sources and Drivers dialog to manage your data sources and their settings. | 已实现 | 连接对话框 `Connections/Dialog/ConnectDialog.cs`；数据源设置页 `Connections/Profiles/DataSourceSettingsPage.cs` |
| 工具栏 Refresh（Ctrl+F5，同步元素与数据库实际状态） | `database-explorer.html#toolbar` | Refresh Ctrl+F5 — Update the view of the selected element (that is to synchronize the view of the element with its actual state in the database). | 已实现 | 刷新菜单 `SchemaTree.Menus.cs:17/158/288/671`；强制刷新 `SchemaTree.Menus.cs:682` `ForceRefreshAsync`；分片刷新 `SchemaTree.Menus.cs:685` |
| 工具栏 Deactivate（Ctrl+F2，关闭选中数据源连接） | `database-explorer.html#toolbar` | Deactivate Ctrl+F2 — Close the database connection for the selected data source or data sources. | 已实现 | `Shell/Navigation/ShellWindow.Tree5b.cs:91` `DeactivateConnectionAsync`；菜单 `SchemaTree.Menus.cs:203`；停用状态回写 `SchemaTree.cs:305` |
| 工具栏 Jump to Query Console（Ctrl+Shift+F10，列出数据源下所有控制台） | `database-explorer.html#toolbar` | Jump to Query Console Ctrl+Shift+F10 — Open the list of query consoles for the selected data source. | 未做 | 无对应实现；无控制台列表跳转动作 |
| 工具栏 Edit Data（F4，表 / 视图 / 物化视图打开数据编辑器） | `database-explorer.html#toolbar` | Edit Data F4 — Open a table view of the object in the data editor. This option works for tables, views, and materialized views. | 已实现 | `SchemaTree.Menus.cs:660-661` `_openTable`；首轮矩阵第 1 节已记 |
| 工具栏 Go to DDL（Ctrl+B，打开对象 DDL 脚本） | `database-explorer.html#toolbar` | Go to DDL Ctrl+B — Open the DDL script of the selected object. | 已实现 | `Schema/Tree/SchemaTree.Actions.cs:43` `OpenDdlInConsoleAsync`；菜单 `SchemaTree.Menus.cs:743` |
| 工具栏 Compare Schema Structure（Ctrl+D，两同类对象结构比较，Diff Viewer 显示） | `database-explorer.html#toolbar` | Compare Schema Structure Ctrl+D — Compare the structure of two database objects in the Migration dialog. The comparison results are shown in the Diff Viewer. | 部分 | 比较窗 `Schema/Sync/SchemaCompareWindow.cs:15`；入口 `ShellWindow.Menus.cs:649`；缺树内多选对象 Ctrl+D 直入（见 delta D11） |
| 头部上下文菜单：Autoscroll from Editor / Show Toolbar / View Mode / Move to / Resize / Remove from Sidebar | `database-explorer.html#header-context-menu` | Autoscroll from Editor; Show Toolbar; View Mode; Move to; Resize; Remove from Sidebar. | 未做 | 无对应实现；工具窗停靠 / 浮动 / 移出侧栏 / 移除侧栏等 shell 布局动作未落地 |

## 4. User interface

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/guided-tour-around-the-user-interface.html`（Last modified 05 November 2026，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/guided-tour-around-the-user-interface.md`。注：`user-interface.html` 与 `/2026.3/user-interface.html` 均为死链，目录页实测条目为本页。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 主窗口分区：工具栏 / Database Explorer / Files / Query console / Data editor / 上下文菜单 / 弹出菜单 / Database Output / 结果页签 / 导航栏 / 状态栏 | `guided-tour-around-the-user-interface.html#main-ui-elements` | Toolbar; Database Explorer; Files tool window; Query console; Data editor and viewer; Popup menu; Context menu; Database Output tool window; Query result tab; Navigation bar; Status bar. | 部分 | 外壳分区 `Shell/Chrome/ShellWindow.cs:20`（左结构树、中编辑器、下结果网格、底状态栏）；Files 工具窗、Navigation bar 未落地（见本节对应行） |
| Navigation bar（Alt+Home，项目 / 库结构快捷导航，可置顶 / 状态栏 / 隐藏） | `guided-tour-around-the-user-interface.html#navigation-bar` | Focus: Alt+Home. The navigation bar is a quick alternative to the Project view. You can change its location: Top, In Status Bar, Don't show. | 未做 | 无对应实现；无导航条控件 |
| Action indicators / action list（Alt+Enter 快速修复与动作列表） | `guided-tour-around-the-user-interface.html#action-indicators` | Various icons that appear in the gutter help you notice quick-fixes and other actions. Clicking such action indicator or pressing Alt+Enter opens an action list with all other actions. | 未做 | 无对应实现；无 Alt+Enter 动作列表与 gutter 修复指示 |
| Query console（Esc 聚焦，读写跑 SQL） | `guided-tour-around-the-user-interface.html#query-console` | Focus: Esc. Use the query console to read, write, and run your SQL code. | 已实现 | 控制台编辑器 `Editor/Console`；首轮矩阵第 2 节已记 |
| Data editor viewer（表对象 / CSV / 查询结果排序筛选增删改） | `guided-tour-around-the-user-interface.html#data-editor-and-viewer` | Use the data editor to sort, filter, add, edit, and remove the data of database objects, CSV files, and query results. | 已实现 | 首轮矩阵第 1 节；网格 `Grid/View/ResultGridView.cs` |
| Query result tabs（Database Output 结果页签查看结果集） | `guided-tour-around-the-user-interface.html#query-result-tabs` | View result sets of your queries in the Database Output tool window result tabs. | 已实现 | 结果区 `Shell/Grid/ShellWindow.Results.cs:138`；页签 `Connections/Profiles/PageTabStrip.cs` |
| 状态栏事件消息（点击打开 Notifications 工具窗；右键 Copy） | `guided-tour-around-the-user-interface.html#status-bar` | The navigation bar / status bar shows the most recent event messages. Click a message to open it in the Notifications tool window. Right-click the message and select Copy. | 部分 | 瞬时消息 `SetStatus`（如 `ShellWindow.Results.cs:657`）；Notifications 工具窗与消息复制动作未落地 |
| 状态栏进程进度 / Processes manager | `guided-tour-around-the-user-interface.html#status-bar` | The status bar also shows the progress of processes. You can click to show the Processes manager. | 未做 | 无对应实现；无进程管理器 |
| 状态栏控件：Line:Column Number（点击定位，选段字符 / 换行统计） | `guided-tour-around-the-user-interface.html#status-bar` | Shows the line and column number of the current caret position. Click the numbers to move the caret to a specific line and column. If you select a code fragment, DataGrip also shows the number of characters and line breaks. | 部分 | 网格行定位 `ShellWindow.Results.cs:634`（Ctrl+G）；编辑器行列号控件待静态复核 |
| 状态栏控件：Line Separator（换行符查看 / 切换） | `guided-tour-around-the-user-interface.html#status-bar` | Shows the line endings used to break lines in the current file. Click this widget to change the line separators. | 未做 | 无对应实现 |
| 状态栏控件：File Encoding（编码查看 / 切换） | `guided-tour-around-the-user-interface.html#status-bar` | Shows the encoding used to view the current file. Click the widget to use another encoding. | 未做 | 无对应实现；列级编码标记 `Grid/Columns/ResultGridView.ColumnMarkers.cs:14` 非文件编码控件 |
| 状态栏控件：Column 列选择模式（Alt+Shift+Insert 切换） | `guided-tour-around-the-user-interface.html#status-bar` | Indicates that the column selection mode is enabled. You can press Alt+Shift+Insert to toggle it. | 未做 | 无对应实现 |
| 状态栏控件：Read-Only Attribute（文件只读锁） | `guided-tour-around-the-user-interface.html#status-bar` | Click to lock the file from editing (set it to read-only) or unlock it if the file is editable. | 部分 | 只读锁形 ToggleButton `ShellWindow.cs:251`；文件级只读属性口径待核 |
| 状态栏控件：Git Branch（VCS 分支查看 / 切换） | `guided-tour-around-the-user-interface.html#status-bar` | If version control integration is enabled, this widget shows the current VCS branch. | 不在范围 | VCS 集成整体不在 DataSurf 当前定位；无对应实现 |
| 状态栏控件：Indentation（缩进风格查看 / 配置） | `guided-tour-around-the-user-interface.html#status-bar` | Shows the indent style used in the current file. Click to configure the tab and indent settings. | 未做 | 无对应实现 |
| 状态栏控件：Memory Indicator（堆内存占用） | `guided-tour-around-the-user-interface.html#status-bar` | Shows the amount of memory that DataGrip consumes out of the total amount of heap memory. | 未做 | 无对应实现 |
| 状态栏控件：Notifications（蓝点 / 红点重要性标记） | `guided-tour-around-the-user-interface.html#status-bar` | Opens the Notifications tool window. A blue dot marks regular events; a red dot marks errors and important suggestions. | 未做 | 无对应实现 |
| 工具窗停靠侧边 / 底部，可取消停靠 / 调整大小 / 隐藏；快捷键；F12 跳回上一活动工具窗 | `guided-tour-around-the-user-interface.html#tool-windows` | By default, tool windows are docked to the sides and bottom. You can undock, resize, hide, and so on. To jump from the editor to the last active tool window, press F12. | 部分 | 工具窗面板存在（树 / 结果 / 服务 / 书签 / 历史等）；停靠拖拽 / 浮动 / F12 上一工具窗切换未落地 |
| 上下文菜单（右键元素看当前上下文动作；动作可走主菜单；快捷键显示在条目旁） | `guided-tour-around-the-user-interface.html#context-menus` | You can right-click various elements of the interface to see the actions available in the current context. Actions with shortcuts show the shortcut next to the action name. | 已实现 | 树右键菜单 `Schema/Tree/SchemaTree.Menus.cs`；网格 / 编辑器右键菜单；菜单条目快捷键标注待静态复核 |
| 弹出菜单：Alt+Insert Generate；Ctrl+Alt+Shift+T Refactor This；Alt+` VCS Operations；自定义 quick lists | `guided-tour-around-the-user-interface.html#popup-menus` | Alt+Insert opens the Generate popup; Ctrl+Alt+Shift+T opens the Refactor This popup; Alt+` opens the VCS Operations popup. You can create custom popup menus using quick lists. | 未做 | 无对应实现；VCS 弹出菜单随 VCS 整体不在范围 |
| 工具窗条（头部图标，点击显隐，右键隐藏 / 移动，拖拽重排；默认 Explorer / Output / Files / Agent Sessions） | `guided-tour-around-the-user-interface.html#tool-window-bar` | Tool window bar is located in the main window header and contains the icons of tool windows. Click an icon to show or hide the tool window. You can also drag tool window icons to rearrange tool windows. | 未做 | 无对应实现；无头部工具窗条控件 |
| 主菜单显示方式（Merge with Main Toolbar / Hide under Hamburger / Show above Main Toolbar） | `guided-tour-around-the-user-interface.html#toolbar` | Main menu display options: Merge with Main Toolbar; Hide under Hamburger Button; Show above Main Toolbar. | 未做 | 无对应实现 |
| Project widget（项目名、切换最近项目 / 新建 / 打开） | `guided-tour-around-the-user-interface.html#toolbar` | The widget shows the name of the current project, allows switching between recent projects, creating new projects, and opening existing ones. | 未做 | 无对应实现；当前为单项目定位 |
| VCS widget（当前分支、更新 / 提交 / 推送） | `guided-tour-around-the-user-interface.html#toolbar` | The widget shows the current branch, allows switching branches, and provides the most popular VCS actions. | 不在范围 | VCS 集成整体不在 DataSurf 当前定位；无对应实现 |
| Gutter：动作图标、行号、断点、书签、代码折叠、改动标记、代码覆盖率 | `guided-tour-around-the-user-interface.html#gutter` | The gutter contains action icons. Line numbers, breakpoints, and bookmarks are also shown in the gutter. The gutter also allows you to fold code, marks modified lines, and shows code coverage results. | 部分 | 书签 `ShellWindow.cs:37/404`、书签 Margin `ShellWindow.cs:37`；代码折叠 `ShellWindow.cs:169` `ClosedFoldLines`；行号；断点 / 改动标记 / 代码覆盖率未落地 |
| Settings window（Ctrl+Alt+S；默认非模态；可设模态；Pin Window；项目级；标题显项目名） | `guided-tour-around-the-user-interface.html#settings-window` | By default, the window is non-modal. To make it modal, clear the Show settings in a non-modal dialog option. Click Pin Window in the top-right corner. The Settings window title shows the name of the current project. | 部分 | 设置窗 `Shell/Settings/SettingsWindow.cs:138` `ShowDialog`（模态）；非模态 / Pin Window / 项目级标题口径未落地 |

## 5. Connection to a database

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/connecting-to-a-database.html`（Last modified 28 May 2026，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/connecting-to-a-database.md`。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 数据源连接配置：host / port / user / password / database / URL / 认证方式，存为独立连接配置 | `connecting-to-a-database.html#data-source` | DataGrip requires connection details (host, port, password, SSH configuration...). For every database, the connection details are stored in a dedicated connection configuration — data source. | 已实现 | `Connections/Dialog/ConnectDialog.cs:45-49`（`_host`/`_port`/`_database`/`_user`/`_password`）；`ConnectDialog.General.cs:18-34`；JDBC URL `ConnectDialog.General.cs:13`；落库 `Connections/SavedConnection.cs` |
| 认证方式下拉（User & Password / Kerberos / IAM） | `connecting-to-a-database.html#data-source` | Authentication: User & Password. | 部分 | 认证下拉 `ConnectDialog.General.cs:11`（三项）；Kerberos / IAM 实际链路待静态复核 |
| 口令保存策略 Save: Forever / 不保存 / 会话内 | `connecting-to-a-database.html#data-source` | Password; Save: Forever. | 未做 | 无对应实现；口令随配置持久化，无保存策略下拉（见 delta D17） |
| SSH 跳板机 / TLS 证书 / 代理配置 | `connecting-to-a-database.html#data-source` | SSH configuration settings; URL: `jdbc:...` Overrides settings above. | 已实现 | SSH 字段 `ConnectDialog.cs:59-71`；TLS `ConnectDialog.cs:77-84`；代理 `ConnectDialog.cs:88-96`；安全页 `ConnectDialog.Security.cs:10-22`；传输页 `ConnectDialog.Transport.cs` |
| Test Connection（回显版本 / 当前用户 / 可写性；失败原样显示错误） | `connecting-to-a-database.html#data-source` | Test Connection. | 已实现 | 探针 `ConnectDialog.TestConnection.cs:21`；自检探针 `:162-177`；回显版本 / 用户 / 可写性 `:105-130` |
| Session 概念：单连接包装，存活动状态 / 事务控制模式等 | `connecting-to-a-database.html#session` | Each session is a wrapper over a single connection, and it stores the connection's information (for example, whether it is active or not, transaction control mode, and other settings). | 部分 | `Core/Abstractions/IDbSession.cs` 会话抽象；事务模式 Tx:Auto/Manual 首轮矩阵第 2 节已记；会话状态与客户端归属未落地 |
| 启动时不建连、加载缓存数据 | `connecting-to-a-database.html#session` | On startup, DataGrip does not establish connections to databases but loads the cached data. | 部分 | 内省 / 缓存已有（清缓存重拉 `Schema/Editor/Panels/ObjectPanel.cs:384`）；启动延迟建连口径待静态复核 |
| 会话客户端：文件、数据编辑器挂在 session 下；服务工具窗显示 session 节点 + 客户端节点 | `connecting-to-a-database.html#session` | Sessions can have clients – files, whose queries are sent by using the connection that the session holds. Data editor can also be a client for a session. | 未做 | 无对应实现；无 session 节点与客户端归属树 |
| 新建会话时机：开控制台（动作触发连）/ 开表（自动连）/ 附着 SQL 文件（自动连） | `connecting-to-a-database.html#create-a-new-session` | For a query console, the session will be connected once you perform an action that requires interaction with the database. For a table, the session is connected automatically. For an SQL file, the session is connected automatically. | 部分 | 控制台执行触发连接、打开表自动取数（首轮矩阵）；SQL 文件附着自动连未落地 |
| 绿点表示连接状态 | `connecting-to-a-database.html#session` | The green dot in the corner of a session's icon indicates the connected status. | 已实现 | 连接状态点 `Schema/Tree/SchemaTree.Nodes.cs:333`（绿=已连接 / 黄=连接中 / 红=失败 / 灰=未连接） |
| 服务工具窗（Services tool window）查看数据源下会话 | `connecting-to-a-database.html#see-also` | In the Services tool window, the new session node appears under the data source node with a client node under it. | 部分 | 服务面板 `Shell/Chrome/ShellWindow.ToolWindows.B8.cs:33-34`；会话节点树未落地 |

## 6. Database objects

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/database-objects.html`（目录聚合页，无独立正文功能点；抓取 2026-12-07）；归档 `artifacts/datagrip-docs/database-objects.md`。本节按「对象类型覆盖」粒度核对，子页未逐一抓取。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 树对象类型覆盖：表 / 视图 / 序列 / 触发器 / 角色（用户）/ 列 / 主键 / 外键 / 索引 / 例程（函数 / 过程）/ 类型 / 域 | `database-objects.html` | Schemas; Tables; Views; Columns; Primary keys; Foreign keys; Indexes; Users and roles. | 已实现 | Kind 归类 `Schema/Tree/SchemaTree.Nodes.cs:561-605`；表编辑器 `Editor/Table/TableEditorWindow.cs`；例程 `Editor/Routine/RoutineEditorWindow.cs`；视图 `Editor/Routine/ViewEditorWindow.cs`；序列 `SequenceEditorWindow.cs`；触发器 `TriggerEditorWindow.cs`；类型 `TypeEditorWindow.cs`；角色 `Schema/Windows/RoleManagerWindow.cs` |
| 列：添加 / 修改列、编辑库特定参数、注入语言 | `database-objects.html#columns` | Add and modify columns, edit their database-specific parameters, inject a language, and more. | 部分 | 列页 `Editor/Table/TableEditorWindow.Columns.cs`；库特定参数 / 语言注入待静态复核 |
| 主键：创建主键、把列设为主键 | `database-objects.html#primary-keys` | Create new primary keys and make columns a primary key. | 部分 | 键页 `Editor/Table/TableEditorWindow.Keys.cs`；主键创建链路待静态复核 |
| 外键：创建外键、虚拟外键、相关行导航 | `database-objects.html#foreign-keys` | Create foreign keys, use virtual foreign keys, navigate between related rows, and more. | 部分 | 相关行导航首轮矩阵第 1 节已记（`Editor/Panels/ReferencingWindow.cs`）；外键创建链路、虚拟外键未落地 |
| 索引：创建与索引生成模板 | `database-objects.html#indexes` | Create and work with templates for generated indexes. | 未做 | 无对应实现；树仅展示索引节点 `SchemaTree.Nodes.cs:546`，无索引创建 / 模板 |
| 用户与角色：创建用户 / 角色，配置特权与权限 | `database-objects.html#users-and-roles` | Create users and roles and configure privileges and permissions. | 部分 | 角色管理器 `Schema/Windows/RoleManagerWindow.cs`；授权页 `Editor/Database/DatabaseEditorWindow.Grants.cs`；用户创建链路待静态复核 |
| 虚拟外键（virtual foreign keys） | `database-objects.html#virtual-objects` | Learn how to use virtual foreign keys. | 未做 | 无对应实现；仓库无 VirtualForeign 相关代码 |
| 虚拟视图（virtual views） | `database-objects.html#virtual-objects` | Create virtual views. | 未做 | 无对应实现；仓库无 VirtualView 相关代码 |
| 虚拟列（virtual columns） | `database-objects.html#virtual-objects` | Create virtual columns. | 未做 | 无对应实现；仓库无 VirtualColumn 相关代码 |
| Create and Modify 对话框（对象创建 / 修改向导表单） | `database-objects.html#editors-and-dialogs` | Create and Modify dialogs. | 部分 | 各类编辑器窗口即表单（见本节首行）；统一 Create / Modify 对话框框架待静态复核 |

## 7. Export and import

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/exporting-and-importing-data.html`（目录聚合页，无独立正文功能点；抓取 2026-12-07）；归档 `artifacts/datagrip-docs/exporting-and-importing-data.md`。本节按「导出 / 导入 / 全量 dump / 提取器」粒度核对，子页未逐一抓取。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 生成对象 DDL（SQL Generator：CREATE OR REPLACE、限定引用等可运行脚本） | `exporting-and-importing-data.html#export` | See how to generate DDL for objects. | 部分 | `Core/Schema/Ddl/ObjectDdlExporter.cs:102`；表 DDL 生成 `Core/Schema/Ddl/TableDdlGenerator.cs:8`；树菜单复制 DDL `Schema/Tree/SchemaTree.Menus.cs:636`；缺 CREATE OR REPLACE / 限定引用选项口径 |
| 数据导出多格式（提取器：SQL Inserts / Updates / Where / CSV / TSV / Excel / HTML / JSON / Markdown / XML 等） | `exporting-and-importing-data.html#format-of-exported-and-imported-data` | Export data in different formats; Data extractors: built-in extractors and custom extractors. | 部分 | 首轮矩阵第 1 节已记；追加格式 `Grid/Export/ResultGridViewExtraFormatsMore.cs:16`；缺 XLSX / HTML / Markdown / XML 与脚本自定义提取器 |
| 导入 CSV / TSV / 其他分隔符文本文件（对列、预览、错误策略，分批写） | `exporting-and-importing-data.html#import` | Import CSV, TSV, or any other text files that contain delimiter-separated values. | 已实现 | 数据导入窗 `Schema/Ddl/ImportWindow.cs:15`（CSV / TSV / JSON Lines 对列预览分批写）；树菜单 `SchemaTree.Menus.cs:876` |
| 结构导入：粘贴 DDL 脚本切分预览、逐条建对象、单条失败记清单继续 | `exporting-and-importing-data.html#import` | （结构导入链路，子页 `import-data.html`） | 已实现 | 结构导入窗 `Schema/Ddl/SchemaImportWindow.cs:13`（脚本预览 + 逐条执行 + 失败清单） |
| 全量数据备份：MySQL / PostgreSQL full dump（创建全库 dump） | `exporting-and-importing-data.html#full-dumps` | Create a full data dump for MySQL and PostgreSQL. | 未做 | 无对应实现；仅有行级 INSERT 导出 `Grid/Actions/GridDumpDialog.cs:15`（不调用 pg_dump / mysqldump） |
| 全量 dump 恢复：MySQL / PostgreSQL full dump 还原 | `exporting-and-importing-data.html#full-dumps` | Restore a full dump for MySQL and PostgreSQL. | 未做 | 无对应实现；无全量备份还原链路 |
| 导入对话框参考（分隔符、编码、首行表头、类型推断等选项） | `exporting-and-importing-data.html#import_dialogs` | Import dialog; dialog reference. | 部分 | `ImportWindow.cs` 有对列 / 预览 / 错误策略；完整导入选项对话框（分隔符 / 编码 / 首行表头 / 类型推断）待静态复核 |

## 8. Schema comparison and migration

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/schema-comparison-and-migration.html`（Last modified 25 September 2026，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/schema-comparison-and-migration.md`。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 选两个同类型对象（schema / 表 / 例程）结构比较，可跨服务器 | `schema-comparison-and-migration.html#show-differences-between-objects` | Select two objects of the same type. For example, two schemas. Right-click Compare Structure With. Alternatively, press Ctrl+D. Databases with objects can be hosted on different servers. | 部分 | 比较窗 `Schema/Sync/SchemaCompareWindow.cs:15`；两侧选已保存连接 `:19-20`；限同 provider `:134`；缺树内选两个对象直入、跨 provider 比较（见 delta D11） |
| Migration 对话框 Origin / Target 双栏树，差异颜色编码（绿新增 / 蓝修改 / 红删除） | `schema-comparison-and-migration.html#color-coding` | Migration dialog: Origin and Target. Green: added in Origin; Blue: modified; Red: deleted in Origin. | 未做 | 现状为单列表格 `SchemaCompareWindow.cs:23` + 只读脚本 `:24-32`；无双栏树与三色编码（见 delta D12） |
| Script Preview 页签：迁移脚本预览 | `schema-comparison-and-migration.html#migrate-changes-between-objects` | A set of statements that you can use for writing migration scripts is generated in the Script Preview tab. Verify that the migration scripts are correct. | 已实现 | 只读脚本区 `SchemaCompareWindow.cs:24` `_script`；导出 SQL `:57` `ExportAsync`；送入编辑器 `:59-67` |
| Object Properties Diff 页签（表形式看属性差异） | `schema-comparison-and-migration.html#show-differences-between-changes-in-a-table-form` | Click the Object Properties Diff tab. | 未做 | 无对应实现；结果列表 `_list` 未按属性表组织 |
| DDL Diff 页签（两侧 DDL 文本 diff） | `schema-comparison-and-migration.html#show-differences-between-changes-in-ddl` | Click the DDL Diff tab. | 未做 | 无对应实现；`Schema/Ddl/DiffView.cs` 与结果集 diff 不用于对象结构 DDL 比对 |
| Show identical 勾选（显示两侧相同项） | `schema-comparison-and-migration.html#show-identical-items` | To display all items that are identical in Origin and Target objects, select the Show identical checkbox. | 未做 | 无对应实现 |
| 勾选排除单条变更 / 排除全部 / 恢复全部（Target 标签勾选） | `schema-comparison-and-migration.html#select-changes-to-migrate` | To exclude a change, click the checkbox near the change. To exclude all the changes, click the checkbox near the Target label. | 未做 | 无对应实现；差异行无勾选框 |
| 执行迁移 Execute（在目标库执行迁移脚本） | `schema-comparison-and-migration.html#migrate-changes-between-objects` | Click Execute. | 未做 | 窗口明示「迁移脚本（左 → 右，只展示不执行）」`SchemaCompareWindow.cs:98`；无 Execute 按钮（见 delta D13） |
| Open Query in Console（脚本打开到查询控制台） | `schema-comparison-and-migration.html#migrate-changes-between-objects` | Alternatively, click Open Query in Console to open all the scripts in a query console. | 部分 | 有「送入编辑器」`SchemaCompareWindow.cs:59`；控制台页签打开口径待核 |
| Swap 交换 Origin / Target | `schema-comparison-and-migration.html#controls-of-the-migration-dialog` | Swap — Swap the Origin and Target panels. | 未做 | 无对应实现；左右下拉无交换按钮 |
| 比较 Options：限定 schema 名、约束位置、允许重建、代理名、忽略大小写、禁用子句、忽略 owner、跳过 grants、忽略列序、重生成库提供代码、重格式化、忽略扩展成员 / 隐式对象 / 源码体 | `schema-comparison-and-migration.html#controls-of-the-migration-dialog` | Qualify objects with schema names; Place constraints; Allow object recreation; Use surrogate names; Ignore modification of the identifier case; Generate disabling clauses; Ignore owner; Skip grants; Ignore order; Regenerate database-provided code; Reformat generated code; Ignore extension members; Ignore Implicit Objects; Ignore Source Code. | 未做 | 无对应实现；比较窗无选项区 |
| DDL Diff 导航：上一 / 下一差异 Shift+F7 / F7；Jump to Source F4 | `schema-comparison-and-migration.html#controls-of-ddl-diff` | Previous / Next Difference: Shift+F7 / F7. Jump to Source: F4. | 未做 | 无对应实现 |
| DDL Diff 视图：Side-by-side / Unified；空白处理；高亮模式 Words / Lines / Split / Symbols / None；同步滚动 | `schema-comparison-and-migration.html#controls-of-ddl-diff` | Side-by-side viewer / Unified viewer; Whitespaces: None / Trim / Ignore / Ignore whitespaces and empty lines; Highlighting mode: Words / Lines / Split changes / Highlight Symbols / None; Synchronize Scrolling. | 未做 | 无对应实现 |
| DDL Diff 设置：显示空白 / 行号 / 缩进引导 / 软换行 / 高亮级别 / Annotate | `schema-comparison-and-migration.html#controls-of-ddl-diff` | Settings: Show Whitespaces; Show Line Numbers; Show Indent Guides; Soft-Wrap; Highlighting Level; Annotate. | 未做 | 无对应实现 |

## 9. Database diagrams

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/creating-diagrams.html`（Last modified 29 September 2026，抓取 2026-12-07；正文超长按 snippet 分段归档）；归档 `artifacts/datagrip-docs/creating-diagrams.md`。按台账边界，图为简化 ER 图，非 DG 完整 Diagrams 插件；下表据实判定。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 右键对象 Diagrams \| Show Diagram 生成数据源 / schema / 表 ER 图 | `creating-diagrams.html#generate-a-diagram-for-a-database-object` | In the Database Explorer, right-click a database object and select Diagrams \| Show Diagram. | 部分 | 图窗 `Schema/Diagram/DiagramWindow.cs:18`；入口主菜单 `Shell/Chrome/ShellWindow.Menus.cs:594`「Database Diagram…」→ `Shell/Navigation/ShellWindow.Tree.cs:92` `ShowDiagramAsync`；网格摆表 + 外键连线 `DiagramWindow.cs:141/153`；缺树内右键 Diagrams 子菜单 |
| Show Diagram Popup 弹窗图 | `creating-diagrams.html#generate-a-diagram-for-a-database-object` | Show Diagram Popup… | 未做 | 无对应实现；无弹窗式图 |
| 拖拽表到图区添加表 | `creating-diagrams.html#add-tables-to-a-diagram` | In the Database Explorer, drag the table you want to add to your diagram to the diagram area. | 未做 | 无对应实现；图内不支持拖拽加表 |
| 平移 / 缩放（滚轮纵向、Shift+滚轮横向、Shift+滚轮缩放、Alt 放大镜） | `creating-diagrams.html#pan-and-zoom` | Use the mouse wheel for vertical scrolling and Shift + mouse wheel for horizontal scrolling. You can also use Shift + mouse wheel for zooming. To use the magnifier tool, keep the Alt key pressed. | 部分 | 缩放 100 / 150 / 200% `DiagramWindow.cs:81-89`；滚动条 `:104`；平移拖拽、Shift 横向、Alt 放大镜未落地 |
| 列注释显示开关（Comments 按钮） | `creating-diagrams.html#enable-column-comments` | Generate a diagram. Click the Comments button. | 未做 | 无对应实现；无注释显隐 |
| 图对象配色（树 Set Color 后刷新图） | `creating-diagrams.html#apply-colors-to-diagram-objects` | Right-click an object and select Set Color…. Refresh the diagram to apply the color. | 未做 | 无对应实现；图内不读取配色 |
| 连线颜色配置（Color Scheme \| Diagrams \| Edges） | `creating-diagrams.html#change-the-color-of-a-link` | Open settings and navigate to Editor \| Color Scheme \| Diagrams. Click Edges \| Generalization edge. | 未做 | 无对应实现 |
| Diagram Elements 查找（Ctrl+F 弹窗定位元素） | `creating-diagrams.html#find-diagram-elements` | Press Ctrl+F to open the Diagram Elements popup window. Start typing the name of the element, select it, and press Enter. | 未做 | 无对应实现 |
| 撤销图外观改动（Ctrl+Z） | `creating-diagrams.html#undo-changes-to-a-diagram` | To undo a change, click in the diagram editor and press Ctrl+Z, or select Edit \| Undo from the main menu. | 未做 | 无对应实现；无图内撤销栈 |
| 导出 Web 编辑器（yEd / diagrams.net / Graphviz / Mermaid / PlantUML） | `creating-diagrams.html#open-diagrams-in-web-editors` | Export Diagram \| Open in Web Editor: yEd Live; diagrams.net; Graphviz Online; Graphviz Online with Positions; Mermaid Live; PlantUML Web Server. | 未做 | 无对应实现 |
| 复制图到剪贴板（Mermaid / PlantUML / DOT / DOT+Positions） | `creating-diagrams.html#copy-diagrams-to-clipboard` | Copy to Clipboard: Mermaid; PlantUML; Graphviz DOT; Graphviz DOT with Positions. | 未做 | 无对应实现 |
| 导出文件（graphml / drawio / dot / dot+pos / md / PlantUML / uml） | `creating-diagrams.html#export-diagrams-to-files` | Export to File: YEd `.graphml`; JGraph `.drawio`; Graphviz `.dot`; `.dot` with Positions; Mermaid `.md`; PlantUML; IDEA `.uml`. | 未做 | 无对应实现 |
| 导出 PNG 图片 / 打印 | `creating-diagrams.html#export-diagrams-as-images-in-png-format` | Export Diagram \| Export to Image…; Print. | 部分 | 截图导出 `DiagramWindow.cs:373` `CaptureDiagramAsync`；打印未落地 |
| Analyze Graph：两节点间路径 / 节点邻域聚焦；中心度度量（连接度 / 图中心 / 介数 / 接近中心） | `creating-diagrams.html#analyze-graph` | Focus On Paths Between Two Nodes; Focus on Node Neighborhood; Measure Centrality: Number of connected edges; Graph centrality; Node betweenness centrality; Closeness centrality. | 未做 | 无对应实现 |
| 图配置默认项（关键列 / 列 / 虚拟外键 / 注释可见性；默认范围；节点样式；网格 / 动画 / 语法高亮；默认布局 / 切换布局 / 动画时长 / 布局后适配） | `creating-diagrams.html#diagram-configuration-settings` | Tools \| Diagrams: Key columns; Columns; Virtual foreign keys; Comments; Default Scope; Node item style; Show grid by default; Enable animations; Enable node items syntax highlighting; Default Layout; Layout on category switch; Fit content after layout. | 部分 | 仅显示列开关 `DiagramWindow.cs:52-60`（`UiSettings.DiagramShowsColumns`）；其余配置项未落地 |
| 图工具条 / 上下文菜单：主键列 / 其他列 / 虚拟 FK / 注释显隐；实际大小 / 适配窗口 / 应用布局 / 边自动路由；节点动作；注释；布局方向；外观；行为 | `creating-diagrams.html#toolbar-and-context-menu` | Toggle primary key columns; toggle other columns; virtual foreign keys; comments; actual size; fit to window; apply current layout; scale diagram to edges; Selected Element Actions; New note; Layout; Orientation; Appearance; Behaviour. | 未做 | 无对应实现；图窗工具条仅缩放 / 显示列 / 刷新 / 截图 |

## 10. Modify source code

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/modifying-source-code-of-database-objects.html`（页脚标注 28 October 2025，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/modifying-source-code-of-database-objects.md`。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| 跟踪存源码对象（触发器 / 过程 / 函数 / 视图等）改动，每次改动存为本地版本 | `modifying-source-code-of-database-objects.html#overview` | DataGrip tracks changes that you make to objects that store their source code in the database. Every modification that you make to these objects in the editor is saved as a local version of the object source code. | 未做 | 无对应实现；无本地版本 / 改动历史快照 |
| Load Sources 数据源源码加载范围：None / Except System Schemas / All Schemas | `modifying-source-code-of-database-objects.html#load-source-code-for-a-data-source` | Right-click the selection and navigate to Load Sources: None; Except System Schemas; All Schemas. | 部分 | 连接选项内省范围 `Connections/Dialog/ConnectDialog.Options.cs:9-13`（默认 / 当前 Schema / 全部）；None 口径与 Load Sources 右键菜单未落地 |
| Go to DDL（Ctrl+B）打开对象 CREATE 脚本，可查看 / 编辑 / 提交 | `modifying-source-code-of-database-objects.html#edit-source-code-of-an-object` | Right-click an object and select Navigation \| Go to DDL. Alternatively, press Ctrl+B. You can view this script, edit it, and submit your changes to the database. | 已实现 | `Schema/Tree/SchemaTree.Actions.cs:43`；`Schema/Editor/Panels/ObjectPanel.cs:112`；例程 `Editor/Routine/RoutineEditorWindow.cs`；视图 `ViewEditorWindow.cs`；触发器 `TriggerEditorWindow.cs`；序列 `SequenceEditorWindow.cs`；类型 `TypeEditorWindow.cs` |
| 提交前生成迁移脚本、提示核对、再在库执行 | `modifying-source-code-of-database-objects.html#edit-source-code-of-an-object` | The IDE will generate a migration script with your changes, prompt you to verify it, and then execute it in the database. | 部分 | 提交链路 `Editor/Database/DatabaseEditorWindow.Submit.cs:31`；表编辑器提交 `Editor/Table/TableEditorWindow.Submit.cs:232`；迁移脚本核对对话框口径待核 |
| Database Changes 工具窗汇总所有改动（仅修改源码后可用） | `modifying-source-code-of-database-objects.html#see-all-the-changes-in-source-code` | Select View \| Tool Windows \| Database Changes. The Database Changes tool window is available only after you modify the source code of a database object. | 未做 | 无对应实现；无改动汇总工具窗 |
| 行内改动 gutter 高亮；点高亮行 Show Diff for Lines 看本地与源码差异 | `modifying-source-code-of-database-objects.html#see-the-difference-between-modified-and-stored-versions` | DataGrip tracks changes and highlights them in the gutter. If you click the highlighted line in the gutter, a small toolbar is displayed with the Show Diff for Lines button. | 未做 | 无对应实现；无行级改动 gutter 标记 |
| Database Changes 双击对象打开 Diff Viewer 核对改动 | `modifying-source-code-of-database-objects.html#see-the-difference-between-modified-and-stored-versions` | In the Database Changes tool window, double-click the modified object to open the Diff Viewer and verify your changes. | 未做 | 无对应实现 |
| 缓存对象过期检测通知（cached object differs from source）：Synchronize / Disable check | `modifying-source-code-of-database-objects.html#outdated-cached-objects` | A notification that the cached object differs from the source code. Actions: Synchronize; Disable check. | 未做 | 无对应实现；无缓存过期检测与通知 |
| 提交冲突处理：Possible Loss of Changes（Cancel / Abort Refactoring and Synchronize / Force Refactoring） | `modifying-source-code-of-database-objects.html#outdated-cached-objects` | Possible Loss of Changes: Cancel; Abort Refactoring and Synchronize; Force Refactoring. | 未做 | 无对应实现；提交前无冲突检测分支 |
| 冲突持续：Revert local / Keep local / Merge 三方合并 diff（Accept Left / Right / Cancel / Apply） | `modifying-source-code-of-database-objects.html#outdated-cached-objects` | Revert local changes; Keep local changes; Merge: display the diff dialog to merge two versions of the object source code. | 未做 | 无对应实现；无三方合并对话框 |
| 对象状态着色：黑=无改 / 蓝=已改无冲突 / 红=冲突 | `modifying-source-code-of-database-objects.html#colors-of-the-object-state` | By default, all the objects are displayed in black. Changed but no conflicts: blue. Conflicts: red. | 未做 | 无对应实现；树节点无状态着色 |

## 11. User files

文档页：`https://www.jetbrains.com/help/datagrip/2026.3/working-with-user-files.html`（Last modified 08 September 2026，抓取 2026-12-07）；归档 `artifacts/datagrip-docs/working-with-user-files.md`。

| 功能点 | 文档 URL（2026.3 固定版） | 文档原文要点（保留英文原词） | 我们的状态 | 对应 action id 或代码位置 |
| --- | --- | --- | --- | --- |
| Files 工具窗附着目录，查看 / 编辑 / 创建 / 删除 SQL 文件 | `working-with-user-files.html#overview` | To work with them in DataGrip, attach the directory that contains them in the Files tool window. You can view, edit, create, and delete the SQL files. | 未做 | 无对应实现；仅有打开单个 SQL 文件 `Shell/Documents/ShellWindow.DocumentFiles.cs:17`；`Shell/Editor/ConsoleActions.cs:70`；无文件系统目录树工具窗 |
| New \| SQL File 新建 SQL 文件（New File 对话框命名） | `working-with-user-files.html#create-an-sql-file` | In the Files tool window, right-click the directory and select New \| SQL File. In the New File dialog, specify the filename. | 未做 | 无对应实现；无新建 SQL 文件入口 |
| Detach Directory from Project（解除目录关联，磁盘保留） | `working-with-user-files.html#managing-files-and-directories` | Remove the association of the directory with the project. Directory will be removed from Files tool window, but it will remain intact physically on disk. | 未做 | 无对应实现 |
| Exclude from Project / Include to Project（排除出分析，inspections / 补全 / 导航忽略；排除项高亮） | `working-with-user-files.html#exclude-files-and-directories-from-project` | Exclude the directory or file from project analysis and make them ignored by inspections, code completion, navigation. The item will remain in Files tool window highlighted. | 未做 | 无对应实现 |
| Delete（物理删除目录 / 文件） | `working-with-user-files.html#managing-files-and-directories` | Physically delete the directory or file from disk. | 未做 | 无对应实现 |
| Attach Directory to Project（File \| Open… / 右键 / 工具条按钮，文件浏览器选目录） | `working-with-user-files.html#attach-a-directory-with-sql-files` | File \| Open…; Attach Directory to Project…; Attach button in the toolbar; file browser navigate; Open. | 未做 | 无对应实现；无目录附着链路 |
| Run configurations 运行 SQL 文件（新建 / 编辑运行配置，对选库 / schema 跑） | `working-with-user-files.html#run-sql-files` | SQL files are run against the selected databases or schemas using run configurations. | 未做 | 无对应实现；无运行配置体系 |
| 单文件 SQL 方言选择（右上角方言列表） | `working-with-user-files.html#specify-a-dialect-for-a-single-sql-file` | Click the dialect list, which is in the upper-right corner of the window. Select a dialect from the dialect list. | 未做 | 无对应实现；`Schema/Windows/SqlDialectsWindow.cs:15` 为方言档案浏览页，非文件方言绑定 |
| 多文件 SQL Dialects 设置（Global / Project 方言；按目录 / 文件映射方言） | `working-with-user-files.html#specify-a-dialect-for-multiple-sql-files` | Database \| SQL Dialects. Add directories or files; SQL Dialect cell select the necessary dialect. | 未做 | 无对应实现；无目录 / 文件到方言的映射表 |
| AI agents / MCP Server 操作目录文件 | `working-with-user-files.html#use-ai-agents` | You can also use AI agents to work with files in your directories. For more information about setting up MCP Server, refer to MCP Server. | 不在范围 | MCP / AI 代理不在 DataSurf 当前定位；无对应实现 |
| 图片弹窗预览（Ctrl+Shift+I） | `working-with-user-files.html#view-images-in-datagrip` | To preview an image in a popup instead of in a separate tab, select the image file and press Ctrl+Shift+I. | 未做 | 无对应实现 |
| 外部编辑器打开图片（Ctrl+Alt+F4）；默认外部编辑器路径配置（Edit Path to External Editor） | `working-with-user-files.html#view-images-in-an-external-editor` | Right-click the image file and select Jump to external editor. Alternatively, press Ctrl+Alt+F4. Edit Path to External Editor…; Path to External Editor dialog. | 未做 | 无对应实现 |
| 图片查看工具条：棋盘格 / 网格 / 放大 / 缩小 / 实际大小 / 适配窗口 / 取色器 | `working-with-user-files.html#toolbar-and-context-menu-actions` | Show Chessboard; Show Grid; Zoom In; Zoom Out; Actual Size; Fit Zoom To Window; Show Color Picker. | 未做 | 无对应实现 |

---

## 台账遗漏（首轮）

> 下列文档功能点在 539 条 action 台账中无映射；按缺口类型汇总，第二轮逐条复核后并入 backlog。缺口类型：`入口缺` / `参数缺` / `回显缺` / `持久化缺` / `整项未做`。

| # | 文档功能点 | 所属主题 | 缺口类型 | 备注 |
| --- | --- | --- | --- | --- |
| 1 | In-Editor Results 内联结果开关与窗格 | Data editor and viewer | 整项未做 | 结果统一落外壳结果区 |
| 2 | 用户文件 DSV / CSV 只读表格视图 | Data editor and viewer | 整项未做 | Edit as Table 流程未落地 |
| 3 | 热力图 / 条件着色（Sequential / Diverging） | Data editor and viewer | 整项未做 | |
| 4 | 单元格图片预览（LOB 图片渲染） | Data editor and viewer | 整项未做 | 大对象查看窗存在，图片渲染缺 |
| 5 | 粘贴 CSV 多行按逗号拆列 | Data editor and viewer | 整项未做 | |
| 6 | 跳转指定行（Go To Row… Ctrl+G） | Data editor and viewer | 整项未做 | |
| 7 | 多格批量编辑（选区间统一赋值） | Data editor and viewer | 整项未做 | |
| 8 | 跨表单元格复制粘贴与类型转换 | Data editor and viewer | 整项未做 | |
| 9 | 单元格快速操作浮层及自定义 | Data editor and viewer | 整项未做 | |
| 10 | 整表（跨页）复制到剪贴板 | Data editor and viewer | 整项未做 | 不受页大小限制 |
| 11 | 语句选择器 Statements window 与 Customize | Run queries | 整项未做 | |
| 12 | 长查询 >20s 完成通知 | Run queries | 整项未做 | |
| 13 | SQL 文件 20MB / 2.5MB 截断与类型关联 | Run queries | 参数缺 | 打开控制台链路已有 |
| 14 | 文件附着数据源下拉入口 | Run queries | 入口缺 | |
| 15 | 建连过程取消与 Connection canceled 提示 | Run queries | 整项未做 | |
| 16 | Playground / Script 解析模式切换 UI | Run queries | 整项未做 | 字段存在，UI 缺 |
| 17 | 命名参数正则配置与同名参数合并取值 | Run queries | 参数缺 | 位置参数已支持 |
| 18 | 数组参数绑定 | Run queries | 整项未做 | |
| 19 | 单条查询历史删除（仅整段清空） | Run queries | 回显缺 | |
| 20 | 新页签 / 注释取页签名 / 固定结果页签 | Run queries | 整项未做 | |
| 21 | 结果集在编辑器标签页打开 | Run queries | 整项未做 | |
| 22 | Sort via ORDER BY 服务端 / 客户端排序开关 | Data editor and viewer | 整项未做 | 见 delta D3 |
| 23 | 主键默认排序规则与设置项 | Data editor and viewer | 整项未做 | |
| 24 | 筛选历史保存与 Alt+↓ 下拉 | Data editor and viewer | 持久化缺 | |
| 25 | 图表多系列配置 / 系列设置 / 导出 PNG | Data editor and viewer | 参数缺 | 单图型图表窗已有 |
| 26 | XLSX / HTML / Markdown / XML 提取器与脚本自定义提取器 | Data editor and viewer | 整项未做 | CSV 系已有 |
| 27 | 快速筛选多算子服务端条件 | Data editor and viewer | 参数缺 | 仅保留 / 排除当前值 |
| 28 | 从 Structure 大纲选语句执行 | Run queries | 入口缺 | 大纲面板已有 |
| 29 | 跨源 JOIN 执行与 `#Vendor.…` 限定语法补全 | Run queries | 整项未做 | 联表入口提示已有 |
| 30 | 结果输出位置 / Query Execution 结果相关设置项 | Run queries | 参数缺 | 事务 / 超时已有 |
| 31 | 取消二次确认 / 远程进程终止 / 空闲 10s 警告 | Run queries | 回显缺 | 停止执行已有 |
| 32 | 结果集间 Compare Data diff 入口 | Data editor and viewer | 入口缺 | Diff 窗已有 |
