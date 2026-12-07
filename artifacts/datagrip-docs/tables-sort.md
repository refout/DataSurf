# 归档：Sort data（tables-sort）

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/tables-sort.html |
| 页面 Last modified | 29 October 2026 |
| 抓取日期 | 2026-12-07 |

## 原文摘录（英文原词）

> To sort column data, **click a sorting icon near the column name**. By default, a new ORDER BY query is sent to the database each time you click a column name. You can see all the corresponding sorting operations on the Output tab of the Database Output tool window.

> **Server side sorting is only available for the database objects data, not for the query results set.**

> You can also sort the data on the client side. To do that, click Show Options Menu and deselect the **Sort via ORDER BY** option.

> The column sorting is **not stacked by default**. It means that if you click a sorting icon near the column name to sort data by, the sorting based on other columns will be cleared. If you prefer to use the stacked sorting, click the sorting icon while pressing Alt.

> **The number to the right of the marker (1 on the picture) is the sorting level.** You can sort by more than one column. In such cases, different columns will have different sorting levels.

> To change the default option for stacked sorting, open settings by pressing Ctrl+Alt+S and navigate to Database | Data Editor and Viewer | Data Sorting. Change the value for the **Add columns to sorting** option.

> Also, you can use the ORDER BY filter and sort data in a table by writing a query in the ORDER BY field.

### Sort table data with a query

> In the ORDER BY field, type your query. The query syntax is the same as in the ORDER BY clause but without the keyword. Press Enter.

> To open the filter history, click the arrow icon near the ORDER BY keyword.

### Set default sorting by a primary key

> For the tables that have a numeric primary key, DataGrip can sort the data by that key. IDE will send a new ORDER BY query to the database each time you view the table data in data editor.

> Under Data Sorting, select **Sort tables by numeric primary key**. Select Ascending or Descending to set the sorting order.
