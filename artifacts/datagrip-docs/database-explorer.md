# 归档：Database Explorer

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/database-explorer.html |
| 备用镜像 | https://www.jetbrains.com.cn/help/datagrip/2026.3/database-explorer.html |
| 页面 Last modified | 17 August 2026 |
| 抓取日期 | 2026-12-07 |
| 取证渠道 | 仅 JetBrains 官方 `jetbrains.com/help/datagrip` / `jetbrains.com.cn/help/datagrip`；从 `getting-started.html` 目录页逐层进入，未猜 URL |

> 摘录保留英文原词，不翻译；中文为本矩阵的归纳标注，不计入原文。

## Overview

> In the Database Explorer, you can work with databases and DDL data sources. You can view and modify data structures in your databases and perform other associated tasks.

> The available data sources are shown as a tree of data sources, schemas, tables, and so on.

> If no data sources are currently defined, Database Explorer displays the quick actions that help you start creating a data source or use the demo data sources. You can also use the **New** command Alt+Insert to create a data source and connect to a database.

> Once DataGrip is connected to a database, Database Explorer will display the introspected database objects.

## Browse your databases

### Find database objects

> To search for a database object in Database Explorer, start typing the object's name. Matching database objects will be highlighted. To toggle the speed search filter, click Speed Search Filter. To move between several highlighted items, press ↑ and ↓.

### Filter database objects

> You can filter database objects and hide the objects you do not need to see. To do this, use either the object filter in data source settings or the tool window item filter.

> Object filter in data source settings: On the left pane of the dialog, select the data source. In the Schemas tab, navigate to Object filter and enter the pattern. In the Object filter field, press Ctrl+Q for the information about syntax. A `<pattern>` or a list of `<type>:[-]<pattern>` separated by `||`. `<type>` is aggregate, collation, event, fdw, ftable, mview, operator, package, role, routine, sequence, synonym, table, user, view, vtable. `<pattern>` is a regular expression; prepend with `-` (minus) for exclusion.

> Item filter in the tool window view options: In the toolbar, click View Options and select Filter. Select or deselect the items that you want to see or hide. To confirm the selection, click any area in the Database Explorer.

### Show more schemas

> Database Explorer displays introspected databases and schemas of your data sources. For a database or schema to be shown in the tree, select it in the schema selector of a data source.

> To see more schemas under your new data source node, click the N of M button and select the ones you need. DataGrip will introspect and show them.

### View a group in a table

> In the Database Explorer, click a node that groups database objects, and press F4.

### View quick documentation

> Quick documentation displays information about the item. To view the information, select the item and press Ctrl+Q.

### Scroll to the object opened in editor

> To scroll to a database object in the database tree, place the caret over the object's name in code editor. Then, in Database Explorer tool window toolbar, click Scroll from Editor. The corresponding nodes will open and the object will be highlighted in the database tree.

## Use folders in the tree

> Database Explorer allows creating folders and grouping data sources in them. You can also move one folder to another and create subfolders. Folders configuration is stored in `.idea/db-forest-config.xml`. You can add this configuration file to the VCS to share it with your colleagues, or you can also ignore it in the VCS.

### Move tree items to folders

> To group data sources in a folder or move one folder to another, right-click the item and select Move | To Folder. In the Move to Folder popup, select the folder you want to move the item to. You can move the item to an existing folder, create a new folder and move the item in it, or move the item to the top level.

> If you already have folders, drag a data source to add it to a folder.

### Reorder folders and data sources

> To move an item up and down the list, select Move | Up and Move | Down. Alternatively, press Alt+Shift+↑ and Alt+Shift+↓. To move an item to the highest level of the tree, select Move | To Top Level.

## Configure the tree view

### Customize the view of objects

> To group, enable, or sort data sources, click View Options on the Database Explorer toolbar and select the necessary options. In the Database Explorer, the view of database objects tree changes instantly.

### Toggle groups for non-major objects

> By default, non-major objects are grouped in the Database Objects and Server Objects nodes. To toggle this grouping, click View Options in the toolbar, navigate to View in Groups and click Database and Server Objects.

### Assign colors to folders and database objects

> To have better differentiation between databases, you can assign a color to a data source. The color can be enabled in Database Explorer, code editor and data editor tab headers, code editors and grids, and in toolbars.

> Right-click the tree item and navigate to Set Color. From the submenu, select either: **Auto** (for the data sources located in a folder) — The color is either inherited from a parent node or assigned using a global setting; **No Color** — Resets all color settings for the selected item; `<color_name>`; **Custom** — Opens the Set Custom Hue dialog; **Apply to Children** (for folders) — Overrides colors assigned to children of the selected folder with the folder's color.

> To specify the areas where DataGrip displays database colors, open the IDE Settings dialog by pressing Ctrl+Alt+S and go to Database | Database Explorer. Then select Show database colors and select the areas.

### Show tree indent guides

> In the Database Explorer, you can display vertical lines that mark indent levels and help you better understand the hierarchy of the objects in your databases. Press Ctrl+Alt+S to open settings and then select Appearance & Behavior | Appearance. In the Tree Views section, enable the Show indent guides option.

### Show comments and last refresh date

> You can view comments and last refresh timestamps for the objects in the database tree. In the toolbar, click View Options, navigate to Node Details and select Comments and Schema Refresh Time.

### Group object by prefix

> To group objects by prefix, click View Options on the Database Explorer toolbar and select Schema Objects by Prefix. The following characters are treated as prefix delimiters: `_`, `-`, and `$`.

## Toolbar reference

> **New** — Create a new data source, query console, or a driver.
> **Data Source Properties** Ctrl+Alt+Shift+S — Open the Data Sources and Drivers dialog to manage your data sources and their settings.
> **Refresh** Ctrl+F5 — Update the view of the selected element (synchronize the view with its actual state in the database).
> **Deactivate** Ctrl+F2 — Close the database connection for the selected data source or data sources.
> **Jump to Query Console** Ctrl+Shift+F10 — Open the list of query consoles for the selected data source.
> **Edit Data** F4 — Open a table view of the object in the data editor. This option works for tables, views, and materialized views.
> **Go to DDL** Ctrl+B — Open the DDL script of the selected object.
> **Compare Schema Structure** Ctrl+D — Compare the structure of two database objects in the Migration dialog. The comparison results are shown in the Diff Viewer.
> **View Options** — Open the list of database object tree viewing options, including the item filter.

### Header context menu

> **Autoscroll from Editor** — Makes the database object that is opened in the editor automatically selected in the Database Explorer.
> **Show Query Console Toolbar** — Display the toolbar in the query console tabs.
> **Speed search** — Opens the input field of the Speed Search in tool windows feature.
> **Show Toolbar** — Display the toolbar in the Database Explorer.
> **View Mode** — Control general appearance and behavior of the tool window.
> **Move to** — Associate the tool window with a different tool window bar (Top, Left, Bottom or Right).
> **Resize** — Resize the tool window by moving one of its borders.
> **Remove from Sidebar** — Hide the tool window, remove the button, and remove the tool window from the quick access menu.
