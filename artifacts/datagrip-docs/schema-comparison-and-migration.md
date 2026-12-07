# 归档：Schema comparison and migration

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/schema-comparison-and-migration.html |
| 备用镜像 | https://www.jetbrains.com.cn/help/datagrip/2026.3/schema-comparison-and-migration.html |
| 页面 Last modified | 25 September 2026 |
| 抓取日期 | 2026-12-07 |
| 取证渠道 | 仅 JetBrains 官方 `jetbrains.com/help/datagrip`；从 `getting-started.html` 目录页逐层进入，未猜 URL |

> 摘录保留英文原词，不翻译；中文为本矩阵的归纳标注，不计入原文。

## 概述

> In the Database Explorer, select two database objects and press Ctrl+D.

> In DataGrip, you can compare two database objects of the same type. For example, you can compare two schemas, two tables, or two routines. Databases with objects can be hosted on different servers. DataGrip shows you the differences in the structures of these two objects in the Migration dialog.

> Migration is a process of transferring structure and changes from one object to another (for example, from one schema to another). In DataGrip, these objects are called Origin and Target. The migration script is generated to make Target equal to Origin. But you can modify the script to satisfy your requirements.

### Color coding

| Color | Description |
| --- | --- |
| Green | Objects added in Origin, which will be created in Target in case of a successful migration. |
| Blue | Modified objects, which will be altered in Target. |
| Red | Objects deleted in Origin, which will be dropped in Target in case of a successful migration. |

## Schema comparison

### Show differences between objects

> In the Database Explorer, select two objects of the same type. For example, two schemas. Right-click the selection and select Compare Structure With. Alternatively, press Ctrl+D.

### Show differences between changes in a table form

> In the Migration dialog, click an item in Origin or Target fields. Click the Object Properties Diff tab.

### Show differences between changes in DDL

> In the Migration dialog, click an item in Origin or Target fields. Click the DDL Diff tab.

### Show identical items

> To display all items that are identical in Origin and Target objects, select the Show identical checkbox.

## Schema migration

### Migrate changes between objects

> In the Database Explorer, select two objects of the same type. Right-click the selection and select Compare Structure With in the context menu. Alternatively, press Ctrl+D. A set of statements that you can use for writing migration scripts is generated in the Script Preview tab. In the Script Preview tab, verify that the migration scripts are correct. Click Execute. Alternatively, click Open Query in Console to open all the scripts in a query console.

### Select changes to migrate

> To exclude a change, click the checkbox near the change. To exclude all the changes, click the checkbox near the Target label. To include all the changes that were excluded, click the checkbox near the Target label.

## Controls of the Migration dialog

> **Expand All** — Expands all the collapsed nodes.
> **Collapse All** — Collapses all the expanded nodes.
> **Swap** — Swap the Origin and Target panels.
> **Options**:
> - Qualify objects with schema names: Never (do not add a schema name) / Always (add a schema name to all the object names) / Auto (omit a schema name when all the objects belong to one schema or the schema is current). This option affects the generated code and does not affect the code received directly from the server.
> - Place constraints: Sets where to place constraints.
> - Allow object recreation: Recreate object if alteration is not possible.
> - Use surrogate (auto-generated) names: Use the names that were omitted by the author and generated automatically on the server side.
> - Ignore modification of the identifier case: Ignore identifier case modification.
> - Generate disabling clauses or statements: Generate code for disabling elements that are currently disabled.
> - Ignore owner: Ignore the object owner in the generated script.
> - Skip grants: Do not generate grant code for privileges.
> - Show grants in user definition: Generate grants on all accessible objects.
> - Ignore order: ignore column order.
> - Regenerate database-provided code: Regenerate property definitions that are provided as a part of source code by the database.
> - Reformat generated code: Reformat generated code using the current code style profile.
> - Ignore extension members: Ignore the objects originated from extensions.
> - Ignore Implicit Objects: Ignore objects that are generated automatically. For example, indexes for foreign keys, `DEFAULT CONSTRAINT` for a column default in Microsoft SQL Server.
> - Ignore Source Code: Ignore the body in functions or procedures. Objects are matched according to their kind and identity.
> **Include change** — Apply the selected change.
> **Show identical** — Show all items that are identical.

## Controls of DDL Diff

| Item | Tooltip and Shortcut | Description |
| --- | --- | --- |
| Previous / Next Difference | Shift+F7 / F7 | Jump to the next or previous difference. |
| Jump to Source | F4 | Open a definition of the selected object in the active pane in the editor. |
| Side-by-side viewer | — | Select a viewer mode: Side-by-side viewer or Unified viewer. The side-by-side mode has two panels, and the unified mode has one panel. |
| Whitespaces | — | None: white spaces are important, and all the differences are highlighted. Trim whitespaces: trim whitespaces if they appear in the end and at the beginning of a line. Ignore whitespaces: white spaces are not important, regardless of their location in the source code. Ignore whitespaces and empty lines: ignores whitespaces and empty lines. |
| Highlighting mode | — | Words: modified words are highlighted. Lines: modified lines are highlighted. Split changes: large changes are split into smaller changes. Highlight Symbols: modified symbols are highlighted. None: differences are not highlighted at all. |
| Synchronize Scrolling | — | Synchronize scrolling in the left and right panes. |
| Settings | — | Show Whitespaces; Show Line Numbers; Show Indent Guides; Soft-Wrap; Highlighting Level; Annotate. |
| Help | F1 | Open a browser and show the corresponding help page. |
