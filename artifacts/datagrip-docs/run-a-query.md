# 归档：Run queries

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/run-a-query.html |
| 备用镜像 | https://www.jetbrains.com.cn/help/datagrip/2026.3/run-a-query.html |
| 页面 Last modified | 30 October 2026 |
| 抓取日期 | 2026-12-07 |
| 取证渠道 | 仅 JetBrains 官方；从 `getting-started.html` 目录页逐层进入 |

> 摘录保留英文原词，不翻译。

## 入口与通用口径

> To run SQL code, press Ctrl+Enter. To cancel a running statement, press Ctrl+F2.

> You can run your queries by using shortcuts, toolbar buttons, a context menu, and run/debug configurations. You can do this from query consoles, scratch files, and user files.

> A query console does not differ from other SQL files like user files and scratches. The only difference is that the query console is already connected to a data source, so you can type and run your code right away.

## Run statements in a query console

> In the Database Explorer, click the data source. Press F4 to open a query console. Type or paste the statement that you want to execute. Click Execute on the toolbar. Alternatively, press Ctrl+Enter.

> If you have several statements, select whether you want to execute all statements or a single statement. The suggestion list always contains an item for running all the statements.

> DataGrip can notify you when a query finishes after running for more than 20 seconds. To enable this notification, press Ctrl+Alt+S to open settings and select Appearance & Behavior | Notifications. From the event group list, select Database queries that took much time and enable the notification type.

## Run statements from an open file

> In DataGrip, you can open and run a file. The limitation for the file size is 20 MB. When you open a file that is larger than 20 MB, you see only first 2.5 MB of the file. The file should be associated with the SQL file type.

> You can select (highlight) the fragment of code that you want to execute. It can be a subquery or a group of statements. DataGrip executes only the selection.

> In the Statements window, press Enter to run the selected statement. You can switch between other entries to run another set of statements. Statements that you are going to execute are highlighted in a query editor.

> In the Statements window, you can click Customize to define whether you want to see the chooser or always run the statement under the caret.

## Run stored procedures

> A stored procedure is a set of SQL statements with an assigned name. You can execute stored procedures in PostgreSQL, Microsoft SQL Server, Oracle, and MySQL.

> Right-click a stored function that you want to execute and select Run Function. In the Execute Routine window, type all the necessary parameter values, and click OK. If necessary, select the Run from checkbox and select the file or console to run the stored function from.

## Run SELECT statements and save results into files

> Right-click a SELECT statement. Select Execute to File and select the output format. In the Export Data dialog, specify the extractor that you want to use and other settings.

## Run statements from Structure tool window

> In the Structure tool window Alt+7, select one or several statements, right-click them, then select Execute.

## Run cross-database queries

> In DataGrip, you can query data across different databases and view results directly without copying the data beforehand. On the Database Explorer toolbar, click Add and select Workspace Data Source. DataGrip creates the Workspace data source and opens its default query console automatically.

> In the query console, write the SELECT ... FROM query. Use Ctrl+Space code completion to select data sources and database objects.

> Example: join data from PostgreSQL and MySQL data sources:
> `SELECT c.first_name, c.last_name, p.amount FROM #PostgreSQL.guest.public.customer c JOIN #MySQL.sakila.payment p ON c.customer_id = p.customer_id;`

## View query execution settings

> Open a query console and click Open Query Execution Settings on its toolbar. Open settings by pressing Ctrl+Alt+S, navigate to Database | Query Execution.

## Cancel running statements

> To cancel running statements, click Cancel Running Statements on the toolbar. Alternatively, hover over the progress indicator on the gutter and click Cancel Running Statements that replaces the progress icon.

> If you click Deactivate on the toolbar of Database Explorer, it will stop the query in DataGrip, but the query will continue its execution in the database.

> If you click the Cancel Running Statements button two times, DataGrip displays a warning where you can terminate the remote process or wait a bit longer. ... Also, the IDE displays a warning after 10 seconds of idle canceling.

## Cancel connections

> You can interrupt not only the execution of a request, but also the creation of a connection. ... To stop the process of creating a connection, click Cancel Running Statements on the toolbar while the connection is being created. The connection will be stopped, and you will see the Connection canceled message.

## Resolve modes

> Playground: default mode for query consoles. All the database objects are resolved to the same context. Use this mode if your code is a set of unconnected SQL statements which are not meant to be run as a single script.

> Script: default mode for local SQL files. The USE SQL statement (SET search_path TO for PostgreSQL) overrides the default context that the database objects are resolved to. Use this mode if your code is meant to be run as a single script.

> By default, the `<schema>` selector is not available for local SQL files. To appear, attach a session to your SQL file.

## User parameters

> Depending on the database vendor, the question mark `?` is treated as a parameter in SQL statements. You can specify what other characters and their sequences should be treated as parameters, and in which places, in the Database | Query Execution | User Parameters settings page Ctrl+Alt+S. The patterns for SQL parameters are specified by using regular expressions.

### Run parameterized statements

> If you have parameters in your statement, DataGrip will prompt you to specify the values of the parameters before you execute the statement. To execute a parameterized statement, click Execute on the toolbar and enter values in the second column. Alternatively, to open the Parameters dialog, click View Parameters.

### Naming behavior

> For positional user parameters, each occurrence is treated separately depending on its order. For named user parameters, all occurrences with the same name are treated as the same parameter.

> `\?\w+`: positional user parameter pattern. The `?x` parameters are considered as two different user parameters.
> `\?(\w+)`: named user parameter pattern. Both `?x` are considered as the same user parameter, where `x` is the parameter name.

### Preview table structure

> In the IDE code editor, you can preview the structure of tables you have in your SQL statements by using the Quick Documentation feature. To preview a table structure in an SQL statement, select the table and press Ctrl+Q. The Quick Documentation popup that appears contains the CREATE DDL script among other information about the table.

## View history of executed statements

> DataGrip stores history of all statements that you have run in a query console. To open the Query History dialog, the Browse Query History button on the toolbar, or press Ctrl+Alt+E.

> In the Query History dialog, you can perform the following operations: To filter information, start typing your search query. To paste the query from the Query History dialog to the query console, double-click the query in the left pane. To delete a record from history, select the record and press Delete.

## View results

> Usually, when you run a query, you receive results in a table format. DataGrip displays the results in a data editor. The data editor with query results appears in the Result tab of the Database Output tool window.
