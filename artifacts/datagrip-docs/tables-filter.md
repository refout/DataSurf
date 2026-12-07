# 归档：Filter data（tables-filter）

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/tables-filter.html |
| 页面 Last modified | 29 October 2026 |
| 抓取日期 | 2026-12-07 |

## 原文摘录（英文原词）

> In the data editor, you can filter data by using the following approaches:
>
> - You can use the **local filter** to filter rows by values in columns.
> - You can specify filtering conditions manually or use quick filtering options. Quick options are filtering conditions for the current column name. The conditions depend on the value in the current cell.
> - You can filter rows by pressing Ctrl+F and running a search on the table.
> - You can use the WHERE filter and filter data in a table by writing a query in the WHERE field.

### Use the local filter

> Click Enable Local Filter on the toolbar to toggle the filters. In the header of the column, click the filter icon that appears. To filter the rows by values, either select the values from the list or enter them into the text field.

> You can toggle the local filter on and off, DataGrip remembers the filtering conditions.

> To clear local filters for all columns in your grid, invoke the Find Action popup by pressing Ctrl+Shift+A, start typing Clear Local Filter For All Columns, then select the action from the list.

### Use quick filtering options

> **Server side filtering is only available for the database objects data, not for the query results set.**

> Right-click a cell or multiple cells and navigate to Filter by. Select an option that you want to apply.

### Filter table data with a query

> In the WHERE field, type your query. The query syntax is the same as in the WHERE clause but without the keyword. Press Enter.

> To open the filter history, click the arrow icon near the WHERE keyword.

> In the WHERE filter, you can use SQL wildcards within the LIKE expressions. For example, the percent sign `%` for zero or more characters and underscore `_` for a single character.
