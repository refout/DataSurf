# 归档：User interface（guided-tour-around-the-user-interface）

| 项 | 值 |
| --- | --- |
| 官方文档 URL（2026.3 版本化） | https://www.jetbrains.com/help/datagrip/2026.3/guided-tour-around-the-user-interface.html |
| 备用镜像 | https://www.jetbrains.com.cn/help/datagrip/2026.3/guided-tour-around-the-user-interface.html |
| 页面 Last modified | 05 November 2026 |
| 抓取日期 | 2026-12-07 |
| 取证渠道 | 仅 JetBrains 官方 `jetbrains.com/help/datagrip`；`user-interface.html` 与 `/2026.3/user-interface.html` 均为死链，目录实测条目为本页 |

> 摘录保留英文原词，不翻译；中文为本矩阵的归纳标注，不计入原文。

## 主要界面元素

> Some of the main user interface elements of DataGrip are as follows: **Toolbar**; **Database Explorer** (tool window); **Files** tool window; **Query console**; **Data editor and viewer**; **Popup menu**; **Context menu**; **Database Output** tool window; **Query result tab**; **Navigation bar**; **Status bar**.

## Navigation bar

> Focus: Alt+Home. Show/hide: View | Appearance | Navigation Bar.

> The navigation bar is a quick alternative to the Project view, where you can go through the structure of your project and databases, open specific files and database objects, and jump to specific code elements and queries in the current file or database object.

> It is located in the status bar at the bottom of the main window. You can change its location: in the main menu, go to View | Appearance | Navigation Bar and select Top to display the navigation bar in the top part of the IDE window or Don't show to disable it.

## Action indicators and action list

> Open the list of available actions: Alt+Enter.

> Various icons that appear in the gutter help you notice quick-fixes and other actions. Clicking such action indicator or pressing Alt+Enter opens an action list with all other actions that are available at the current caret position.

## Query console

> Focus: Esc. Use the query console to read, write, and run your SQL code.

## Data editor and viewer

> Use the data editor to sort, filter, add, edit, and remove the data of database objects, CSV files, and query results.

## Query result tabs

> View result sets of your queries in the Database Output tool window result tabs.

## Status bar

> Show/hide: View | Appearance | Status Bar.

> If you do not use the left part of the status bar as the navigation bar, it shows the most recent event messages. Click a message in the status bar to open it in the Notifications tool window. Right-click the message in the status bar and select Copy to paste the message text.

> The status bar also shows the progress of processes. You can click to show the Processes manager. The right part of the status bar contains widgets that indicate the overall project and IDE status and provide access to various settings. To change the order of widgets, drag them to the required positions in the status bar. DataGrip saves the widget layout between sessions. Right-click the status bar to select the widgets that you want to show or hide.

| Widget | Description |
| --- | --- |
| Status Text | Shows the most recent event messages and descriptions of actions when you hover over them with the mouse pointer. Click a message in the status bar to open it in the Notifications tool window. |
| Line:Column Number | Shows the line and column number of the current caret position in the editor. Click the numbers to move the caret to a specific line and column. If you select a code fragment, DataGrip also shows the number of characters and line breaks in the selected fragment. |
| Line Separator | Shows the line endings used to break lines in the current file. Click this widget to change the line separators. |
| File Encoding | Shows the encoding used to view the current file. Click the widget to use another encoding. |
| Column | Indicates that the column selection mode is enabled for the current editor tab. You can press Alt+Shift+Insert to toggle it. |
| Read-Only Attribute | Click to lock the file from editing (set it to read-only) or unlock it if the file is editable. |
| Git Branch | If version control integration is enabled, this widget shows the current VCS branch. |
| Indentation | Shows the indent style used in the current file. Click to configure the tab and indent settings for the current file type or disable indent detection. |
| Memory Indicator | Shows the amount of memory that DataGrip consumes out of the total amount of heap memory. |
| Notifications | Opens the Notifications tool window. The indicator next to the icon marks new notifications and their importance: a blue dot marks regular events and unimportant suggestions. A red dot marks errors and important suggestions. |

## Tool windows

> Show/hide: View | Tool Windows. Tool windows provide functionality that supplements editing code. For example, the Database Explorer shows you the structure of your database, and the Database Output tool window displays the output of your SQL code when you run it.

> By default, tool windows are docked to the sides and bottom of the main window. You can arrange them as necessary, undock, resize, hide, and so on. Right-click the title of the tool window or click in the title for its arrangement options.

> To open the tool window Database Explorer, press the corresponding shortcut, and to open the Database Output tool window, press Alt+8. To jump from the editor to the last active tool window, press F12.

## Context menus

> You can right-click various elements of the interface to see the actions available in the current context of this element. Most of these actions can also be performed from the main menu at the top of the screen or the main window. Actions with shortcuts show the shortcut next to the action name.

## Popup menus

> Popup menus provide quick access for actions related to the current IDE and project context:
> - Alt+Insert opens the Generate popup for generating boilerplate code based on the context.
> - Ctrl+Alt+Shift+T opens the Refactor This popup with a list of contextually available refactorings.
> - Alt+` opens the VCS Operations popup with contextually available actions for your version control system.
> You can create custom popup menus using quick lists of actions that you often use.

## Tool window bar

> Tool window bar is located in the main window header and contains the icons of tool windows. Click an icon to show or hide the tool window. A right-click on an icon will open the context menu, where you can hide or move the tool window. You can also drag tool window icons to rearrange tool windows.

> By default, the toolbar has icons of the following tool windows: Database Explorer, Database Output, Files and Agent Sessions.

## Toolbar

> Several widgets are located in the toolbar in the window header. From left to right: **Main menu** (Windows and Linux only); **Project widget**; **VCS widget**; **Tool window bar**.

> Main menu display options: **Merge with Main Toolbar**; **Hide under Hamburger Button** (access menu categories by clicking the icon or pressing Alt+`); **Show above Main Toolbar**. Configure in Settings | Appearance & Behavior | Appearance and select an option from the Main menu dropdown.

> Project widget: The widget shows the name of the current project, allows switching between recent projects, creating new projects, and opening existing ones.

> VCS widget: The widget shows the current branch, allows switching branches, and provides the most popular VCS actions like update project, commit and push changes.

## Gutter

> The gutter is the panel located in the editor on the left. It contains action icons that allow you to fix code issues, run or debug your code, and use other features. Line numbers, breakpoints, and bookmarks are also shown in the gutter.

> The gutter also allows you to fold code, marks modified lines for projects under version control, and shows code coverage results.

## Settings window

> The Settings window lets you configure DataGrip behavior, appearance, and tools. Open it with Ctrl+Alt+S or from the main menu.

> By default, the window is non-modal: you can interact with the IDE while it remains open. To make the window modal and block IDE interaction until it is closed, go to Settings | Advanced Settings and clear the Show settings in a non-modal dialog option.

> When the Settings window is non-modal, it stays on top of the project window you opened it from by default, even when focus returns to the IDE. To allow the window to move to the background when you focus the IDE, click Pin Pin Window in the top-right corner.

> The Settings window is project-specific. If you open settings in one project and then switch to another project, you need to open settings again in the new project. The Settings window title shows the name of the current project.
