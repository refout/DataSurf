# 归档：Modify source code of database objects

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/modifying-source-code-of-database-objects.html |
| 备用镜像 | https://www.jetbrains.com.cn/help/datagrip/2026.3/modifying-source-code-of-database-objects.html |
| 页面 Last modified | 28 October 2025（页脚标注） |
| 抓取日期 | 2026-12-07 |
| 取证渠道 | 仅 JetBrains 官方 `jetbrains.com/help/datagrip`；从 `getting-started.html` 目录页逐层进入，未猜 URL |

> 摘录保留英文原词，不翻译；中文为本矩阵的归纳标注，不计入原文。

## 概述

> DataGrip tracks changes that you make to objects that store their source code in the database. These objects might be triggers, procedures, functions, views, or other objects. Every modification that you make to these objects in the editor is saved as a local version of the object source code.

## Updating source code

> DataGrip retrieves the information about a database during the introspection process. This information is used to show the objects in the Database Explorer, display their DDL, suggest them during completion, and in other features for coding assistance.

> You can update the source code of database objects directly by editing their DDL and submitting your changes. The IDE will generate a migration script and execute it in the database.

> The Database Changes tool window displays a summary of all your changes.

### Load source code for a data source

> DataGrip retrieves the source code for a data source during the introspection. You can manage this process in the data source properties.
> 1. Open data source properties: Navigate to File | Data Sources; on the Database Explorer toolbar, click Data Sources; or press Ctrl+Alt+Shift+S.
> 2. Select one or more data sources for which you want to download source code.
> 3. Right-click the selection and navigate to Load Sources. You can select between:
>    - **None**: do not download source code.
>    - **Except System Schemas**: download source code for all the objects except for system schemas.
>    - **All Schemas**: download all the available source code.

### Edit source code of an object

> You can update the source code of database objects by directly editing their DDL `CREATE` scripts and submitting your changes in the editor. The IDE will generate a migration script with your changes, prompt you to verify it, and then execute it in the database.
> 1. Right-click an object and select Navigation | Go to DDL. Alternatively, press Ctrl+B. The object references in the generated script are not qualified (for example, `<view_name>` instead of `<schema_name>.<view_name>`). You can view this script, edit it, and submit your changes to the database. For a runnable DDL script that includes `CREATE OR REPLACE`, qualified references, and so on, use the SQL Generator.
> 2. Make changes to source code.
> 3. (Optional) In the Database Changes tool window (View | Tool Windows | Database Changes), double-click the modified object to open the Diff Viewer and verify your changes.
> 4. Click the Submit button. When you click the Submit button in the Database Changes tool window, you see the Migration dialog. The Migration dialog displays a migration script for the object.
> 5. In the Object Migration dialog, verify that the migration script is correct and click OK.

> A migration script is code that changes the entire database or a part of it. You can use migration scripts to add or remove a column, upgrade the database version, or change column properties. DataGrip can automatically generate a migration script, but you have to check it before running.

### See all the changes in source code

> Select View | Tool Windows | Database Changes from the main menu. The Database Changes tool window is available only after you modify the source code of a database object.

### See the difference between modified and stored versions

> When you edit the source code of any object, DataGrip tracks changes and highlights them in the gutter. For example, add a comment line to a routine or a trigger function. The added line becomes highlighted. If you click the highlighted line in the gutter, a small toolbar is displayed with the Show Diff for Lines button. You can click the Show Diff for Lines button to see the difference between the code that you added and the one from source code.

> In the Database Changes tool window, double-click the modified object to open the Diff Viewer and verify your changes.

## Outdated cached objects

> DataGrip caches the source code of all the objects from the database to provide fast coding assistance and navigation. If an object that you opened was updated from a third-party location, you will see a notification that the cached object differs from the source code of the same object in the database.

> If you see this warning in the IDE, you can select between the following actions:
> - **Synchronize**: fetch changes from the database and update the cached local object.
> - **Disable check**: disable this notification.

> Also, there might be a conflict between your version of the object source code and the one in the database. For example, when you have modified the same source code as someone else and pressed Submit (Ctrl+K).

> You can forcefully replace the source code of the object in the database (**Force Refactoring**) or synchronize the object state and then proceed with changes (**Abort Refactoring and Synchronize**).

> If you selected Abort Refactoring and Synchronize, DataGrip stops the submit operation and fetches changes from the database (similar to pressing Synchronize Ctrl+F5). If the conflict still exists, you will see the following notification:
> - **Revert local changes**: roll back all your changes and replace them with the version from the database.
> - **Keep local changes**: use your changes and overwrite changes in the database.
> - **Merge**: display the diff dialog to merge two versions of the object source code.

## Colors of the object state

> By default, all the objects are displayed in black. It means that the current state of an object source code does not differ from the source code of the same object on a server.
> If the source code of the object has been changed but there are no conflicts with the object source code on a server, the object is displayed in blue.
> If there are conflicts in the source code of a local object and the same object on a server, the object is displayed in red. If you open such an object in the editor, you will see a notification about conflicts.
