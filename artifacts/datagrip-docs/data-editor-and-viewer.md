# 归档：Data editor and viewer

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/data-editor-and-viewer.html |
| 备用镜像 | https://www.jetbrains.com.cn/help/datagrip/2026.3/data-editor-and-viewer.html |
| 页面 Last modified | 04 November 2026 |
| 抓取日期 | 2026-12-07 |
| 取证渠道 | 仅 JetBrains 官方 `jetbrains.com/help/datagrip` / `jetbrains.com.cn/help/datagrip`；从 `getting-started.html` 目录页逐层进入，未猜 URL |

> 摘录保留英文原词，不翻译；中文为本矩阵的归纳标注，不计入原文。

## Overview

> The data editor and viewer, or data editor, provides a user interface for working with data. In the data editor, you can sort, filter, add, edit, and remove the data as well as perform other associated tasks.

> In DataGrip, the data editor and viewer lets you work with **database object data**, **query result sets**, and also **User files data**.

三类数据入口形态：

- **Database object data**：在 data editor 标签页打开（Database Explorer 双击 / F4 / Edit Data / 右键 Edit Data）。
- **Query result set: Database Output**：查询在 Database Output 工具窗口的 Result 标签页打开。
- **Query result set: In-Editor Results**：在查询控制台内联结果窗格打开。
- **User files data**：DSV / 表格型用户文件以只读表格视图打开。

> The default **view mode** is Table. In this mode, you can **filter** and **sort** data, edit value of the **cells** directly, and work with **rows** of the data table.

## Open database object data

> To open database object data in data editor, in the Database Explorer, do one of the following:
>
> - Double-click a database object.
> - Select a database object and press F4.
> - Select a database object and click Edit Data on the toolbar.
> - Right-click an object and select Edit Data.

## View query result set

> To view a query result set in data editor, in a query console, do one of the following:
>
> - Run an SQL query. The data editor opens in the Result tab of the Database Output tool window.
> - Click In-Editor Results on the toolbar and run a query. The data editor opens in the query console in-editor results pane.

## View user files data as a table

> For tabular data user files of supported formats: in the Files tool window, click the tabular data file that you want to view as a table. For such files, the table view is read-only.

> For DSV user files: Right-click inside a delimited text file and then click Edit as Table. Alternatively, you can click the Edit as Table icon in the editor. In the Configure CSV Format for `<file_name>` dialog that opens, specify format settings and click OK.

> The dialog has three predefined formats (CSV, TSV, and Pipe-separated) and lets you create a custom format.

## Work with data

### View data

> You can browse and edit data in three modes: Table, Tree, Text, and Transpose. In the Table mode, you can also transpose the view. Use the value editor to view and edit the contents of a separate cell.

### Compare data

> Compare the data of two database objects. For comparison, you can define how many columns should differ to consider two columns equal. You can also select to ignore the extra column in either one of the objects.

### Sort data

> You can sort data by clicking a column's header, or by entering a sorting query into the corresponding field. By default, each time you sort data, DataGrip sends a new `ORDER BY` query to the database. You can also change the setting and sort data on the client side.

### Filter data

> Use one of the following ways to filter data: Specify filtering conditions. Run a search on the table. Enter a filtering query into the corresponding field.

### Export data

> DataGrip uses data extractors to export data in various formats to a file or the clipboard. Each time you export or copy data, the copied data format is defined by the selected data extractor.

> You can use a built-in data extractor, configure a custom extractor based on CSV or DSV format, and create a custom data extractor using a provided API.

> The last selected extractor becomes the default one for newly opened editor tabs. For MongoDB, the default extractor is always JSON.

### Rows

> Manipulate the rows by adding, deleting, cloning them, and so on. You can also navigate between related rows, between subsets of rows, or go to a specified row.

## Reference: Toolbar controls（摘录）

> First Page / Previous Page (Ctrl+Alt+↑) / Change page size / Next Page (Ctrl+Alt+↓) / Last Page: Available on the toolbar if the position is selected in the IDE settings (Ctrl+Alt+S) under Database | Data editor and viewer | Controls Customization | Position of the grid pagination toolbar.

> Reload Page (Ctrl+F5): Reload data for the table view to synchronize the data that you see in the editor with the contents of the database.

> Update Interval: Select, pause, or disable update interval for the current table. You can also set a custom one.

## 子主题链接（从本页 HTML 实测提取）

- 视图模式：`tables-view-data.html`
- 排序：`tables-sort.html`
- 筛选：`tables-filter.html`
- 行：`rows.html`
- 单元格：`cells.html`
- 数据比对：`compare-data.html`
- 提取器：`data-extractors.html`
- 提交/撤销：`submitting-and-reverting-changes.html`
- 查询结果：`viewing-query-results.html`
- 数据编辑器设置：`settings-tools-database-data-views.html`
