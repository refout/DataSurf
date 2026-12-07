# 归档：Settings | Database | Data Editor and Viewer

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/settings-tools-database-data-views.html |
| 页面 Last modified | 10 August 2026 |
| 抓取日期 | 2026-12-07 |

## Limitations

| Option | Description（原文） |
| --- | --- |
| Limit page size to | Number of table rows that are shown on one page. If you do not want to limit the number of rows displayed simultaneously, clear the checkbox. |
| Result set prefetch size | Number of rows from a database that is retrieved in one chunk. A bigger number means less round trips between IDE and a database but more memory for storing a chunk. |
| Filter history size | Number of recently-used filtering conditions that are saved for a table in a data editor. To open the filter history in the editor, click the WHERE or ORDER BY field and press Alt+Down. |
| Maximum number of bytes loaded per value | Maximum size of a binary large object to be loaded in bytes. |
| Show first N data rows in preview | Limit number of rows for a quick documentation popup. To see quick documentation, press Ctrl+Q. |

## Data Presentation

| Option | Description（原文） |
| --- | --- |
| Use custom font | Set the dedicated font for your data. The font is applied for query results and data editor, not for query consoles and your SQL files. |
| Alternate row colors | Select this checkbox to make the table row colors alternate between two kinds of colors. |
| Show boolean values as | Text: boolean values are shown as text. Checkboxes: boolean values are shown as checkboxes. |
| Automatically transpose tables | Configure when you want to transpose tables and views when you open them in the data editor. Note that this setting does not transpose query results. Never / If a table has one record / Always. |
| Automatically detect binary values | Enables the default display type for binary values. |
| Enable local filter by default | Enables the locally run data filter that runs locally for each newly opened grid. |
| Enable immediate completion in grid text cells | Enables the local automatic value completion. The completion variants are based on the current column's other values. |
| Show geometry values as hex strings | Enables displaying geometry data as WKT or hexadecimal strings. |
| Edit array values as text | Enables editing array values as plain text instead of using the dedicated grid in the Value editor. |
| Display temporal data in time zone | Set the time zone to display the date and time data in. |

## Controls Customization

| Option | Description（原文） |
| --- | --- |
| Enable paging in in-editor results by default | Enables the pagination control for each newly opened in-editor results grid. |
| Position of the grid pagination control | Defines the location of grid pagination control for database objects data and query result sets. Grid bottom (floating) / Grid bottom left (floating) / Grid bottom right (floating) / Data editor toolbar. |
| Show quick actions popup toolbar for grid cells | Toggles the quick actions popup toolbar of a grid cell. |
| Enable customization of the quick actions popup toolbar | Enables an option of customizing the set of actions displayed on the quick actions popup toolbar of a grid cell. |

## Data Sorting

| Option | Description（原文） |
| --- | --- |
| Sort via ORDER BY | Enables the default sorting method as sorting by sending the ORDER BY query each time you reopen the table. |
| Sort tables by numeric primary key | Configures how to sort table records by the numeric primary key. Two options are available: Ascending or Descending. |
| Add columns to sorting | Select what action to use when you want to add columns to stacked sorting. The default is Alt and a click. |

## Data Modification

| Option | Description（原文） |
| --- | --- |
| Submit changes immediately | Submit changes instantly. |

## 备注

- 文档正文未列各数值默认值；任务基线记录的默认值（页面大小 500、预取 100、筛选历史 10、单值字节上限 20480）来自 2026.3 实拍配置，矩阵中引用时标注「默认值见实拍，文档正文未列」。
