# DataGrip 官方文档功能点 ↔ DataSurf 本地实现矩阵

- 取证渠道：仅 JetBrains 官方 `jetbrains.com/help/datagrip` 与 `jetbrains.com.cn/help/datagrip`；优先 `/2026.3/` 版本化 URL；取不到版本化页时记「版本无关页 + 抓取日期」。
- 目录入口：一律从 `https://www.jetbrains.com/help/datagrip/2026.3/getting-started.html` 逐层进入，不猜 URL；目录有条目但页面取不到的，在状态列注明。
- 对齐台账：`docs/datagrip-coverage.md`（539 条数据库核心域 action）。能映射的填 action id 并标「台账已收口」；映射不上的汇总到本文末「台账遗漏」一节。
- 原文归档：关键段落英文原词落 `artifacts/datagrip-docs/<topic>.md`，本矩阵「文档原文要点」列保留英文原词，不翻译。
- 基线：worktree `C:\ds-wt-docmatrix`，分支 `docs/datagrip-feature-matrix`，基线 commit `e6c590a`。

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

> 首轮交付：第 1、2 节完整行；第 3–11 节为骨架占位，待确认首轮口径后补全。全量总行数目标 200–300。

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

> 骨架占位，第二轮补全。文档入口：`https://www.jetbrains.com/help/datagrip/2026.3/database-explorer.html`（目录页实测条目，待抓取归档）。

## 4. User interface

> 骨架占位，第二轮补全。注意：`user-interface.html` 与 `/2026.3/user-interface.html` 均为死链；目录页实测条目名为 `guided-tour-around-the-user-interface.html`，须从目录进入，不猜 URL。

## 5. Connection to a database

> 骨架占位，第二轮补全。文档入口：`connecting-to-a-database.html`。

## 6. Database objects

> 骨架占位，第二轮补全。文档入口：`database-objects.html`。

## 7. Export and import

> 骨架占位，第二轮补全。文档入口：`exporting-and-importing-data.html`。

## 8. Schema comparison and migration

> 骨架占位，第二轮补全。文档入口：`schema-comparison-and-migration.html`。

## 9. Database diagrams

> 骨架占位，第二轮补全。文档入口：`creating-diagrams.html`。按台账边界，图表 / 图示整体计入「不做（边界）」，本节只记录文档说法与收窄理由。

## 10. Modify source code

> 骨架占位，第二轮补全。文档入口：`modifying-source-code-of-database-objects.html`。

## 11. User files

> 骨架占位，第二轮补全。文档入口：`working-with-user-files.html`。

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
