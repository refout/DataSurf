# 归档：Database diagrams

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/creating-diagrams.html |
| 备用镜像 | https://www.jetbrains.com.cn/help/datagrip/2026.3/creating-diagrams.html |
| 页面 Last modified | 29 September 2026 |
| 抓取日期 | 2026-12-07 |
| 取证渠道 | 仅 JetBrains 官方 `jetbrains.com/help/datagrip`；正文超长，按 snippet 模式分段抓取归档 |

> 摘录保留英文原词，不翻译；中文为本矩阵的归纳标注，不计入原文。

## 概述

> In the Database Explorer, right-click a database object and select Diagrams | Show Diagram.

> This functionality relies on the Diagrams plugin, which is bundled and enabled in DataGrip by default. If the relevant features are not available, make sure that you did not disable the plugin. Press Ctrl+Alt+S to open settings and then select Plugins. Find the Diagrams plugin and click Enable.

> Database diagrams graphically show the structure of the database and relations between database objects. You can generate a diagram for a data source, a schema, or a table. To create relations between database objects, consider using primary and foreign keys.

> You can save the generated diagrams in two formats: UML and PNG. The UML format is an internal format developed specifically for DataGrip. It is not supported by other products. If you want to share the created diagram, consider using PNG.

## Generate a diagram for a database object

> In the Database Explorer, right-click a database object and select Diagrams | Show Diagram. 菜单项另有 **Show Diagram Popup…**。

### Add tables to a diagram

> You can add tables to a generated database diagram. In the Database Explorer, drag the table you want to add to your diagram to the diagram area.

## View and manage diagrams

### Pan and zoom

> To pan and zoom the diagram, use your touchpad, scroll bars or the mouse wheel for vertical scrolling and Shift + mouse wheel for horizontal scrolling. You can also use Shift + mouse wheel for zooming. To use the magnifier tool, keep the Alt key pressed and hover over the desired areas of the diagram.

### Enable column comments

> Generate a diagram. Click the Comments button.

### Apply colors to diagram objects

> In the Database Explorer, right-click an object and select Set Color…. Select a color and click OK. Refresh the diagram to apply the color by clicking the Refresh button.

### Change the color of a link

> Open settings by pressing Ctrl+Alt+S and navigate to Editor | Color Scheme | Diagrams. Click Edges | Generalization edge. Click the color picker near the Foreground checkbox.

### Find diagram elements

> To locate your element on the diagram: press Ctrl+F to open the Diagram Elements popup window. Start typing the name of the element, select it, and press Enter.

### Undo changes to a diagram

> You can undo some changes to the diagram's appearance. To undo a change, click in the diagram editor and press Ctrl+Z, or select Edit | Undo from the main menu. Undoing changes to the diagram does not revert changes already applied to the database through the Modify dialog.

## Export diagrams

> In DataGrip, you can export a diagram in various formats to a file, to clipboard, and open it in a web editor. You can also print a diagram and save it as an image. To do that, use the corresponding actions in the context menu of your diagram.

### Open diagrams in web editors

> To export your diagram to a third-party editor in web browser, right-click the diagram, navigate to Export Diagram | Open in Web Editor, and select the editor. Supported editors: yEd Live; diagrams.net; Graphviz Online; Graphviz Online with Positions; Mermaid Live; PlantUML Web Server.

### Copy diagrams to clipboard

> To copy your diagram to clipboard, right-click the diagram, navigate to Export Diagram | Copy to Clipboard, and select the format. Supported formats: Mermaid; PlantUML; Graphviz DOT; Graphviz DOT with Positions.

### Export diagrams to files

> To export your diagram to a file, right-click the diagram, navigate to Export Diagram | Export to File, and select the format. Supported formats: YEd `.graphml`; JGraph `.drawio`; Graphviz `.dot`; Graphviz `.dot` with Positions; Mermaid `.md`; PlantUML; IDEA `.uml` (The UML format is an internal format supported only by DataGrip).

### Export diagrams as images in PNG format

> To export your diagram as an image in PNG format, right-click the diagram and select Export Diagram | Export to Image….

## Analyze graph

> The Analyze Graph action group lets you analyze the graph in various ways such as perform auto clusterization, measure the node centrality, search cycles, filter path between two nodes, and so on.

### Filter paths between two nodes

> Select two nodes on which you want to focus and right-click one of them to open the context menu. From the context menu, select Analyze Graph | Focus On Paths Between Two Nodes. If you want to focus not only on just two nodes, but on how the selected node is connected with its neighbors, select the Focus on Node Neighborhood option. In the dialog that opens, select additional options if needed and click Find.

### Measure diagram centrality

> In the diagram editor, right-click anywhere in the editor to open the context menu. From the context menu, select Analyze Graph | Measure Centrality. In the dialog that opens, select additional options if needed and click Measure. Options: Number of connected edges; Graph centrality; Node betweenness centrality; Closeness centrality; Incoming / Outgoing edges; Consider edge directions. The node "importance" is expressed via fractional value from 0.0 to 1.0 measurement.

## Diagram configuration settings

> To configure the default visibility settings and layout for diagrams, open settings by pressing Ctrl+Alt+S and navigate to Tools | Diagrams.
> - Database Schema Diagram: Key columns; Columns; Virtual foreign keys; Comments.
> - Graphical Explain Plan: Attributes.
> - Show Difference: Details.
> - Default Scope; Node item style; Shorten node items on length; Show grid by default; Enable animations; Enable node items syntax highlighting.
> - Default Layout; Layout on category switch; Layout animation duration; Fit content after layout; Do relayout when new elements were added.

## Toolbar and context menu

### Toolbar

> Toggle show primary key columns; toggle other columns; hide/show virtual foreign keys; hide/show comments; zoom in (NumPad +) / zoom out (NumPad -); actual size; fit to window; apply current layout; scale diagram to edges; copy diagram into clipboard; copy selection to clipboard; export diagram (Open in Web Editor / Copy to Clipboard / Export to File / Export to Image… / Print…); refresh whole diagram; open Diagram settings.

### Context menu

> **Selected Element Actions** — Open a list of actions that is applied to a selected element in the diagram.
> **Content** — Add new notes, show and hide attributes. New (Alt+Insert): create a new note. Show Categories: show and hide categories like attributes.
> **Delete** — Deletes the selected diagram.
> **Analyze Graph** — Analyze a diagram: check the graph characteristics, change the focus of the graph, measure graph centrality.
> **Layout** — Select the desired diagram layout from the submenu.
> **Orientation** — Bottom to Top, Top to Bottom, and so on.
> **Apply Current Layout** F5 — Applies the current layout, selected from the Layout node of the diagram context menu.
> **Auto Route Edges** F5 — Scales the diagram content to the edges of the diagram window.
> **Appearance** — Manage the way the diagram is presented by showing the grid, edge labels, bridges. Merge edges and select edge shapes.
> **Behaviour** — Align elements against the grid, showing structure view for the selected node, fitting the content after the layout.
> **Copy Diagram to Clipboard**; **Copy Selection to Clipboard**; **Export Diagram**.
