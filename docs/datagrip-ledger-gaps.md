# DataGrip 台账遗漏清单（第三轮 · 文档驱动）

| 项 | 值 |
| --- | --- |
| 配套矩阵 | `docs/datagrip-doc-feature-matrix.md` |
| 主口径台账 | `docs/datagrip-coverage.md`（数据库核心域 539 条 action；附录 A 全量 2866 条） |
| 基线版本 | DataGrip 2026.3 |
| 抓取 / 复核日期 | 2026-12-07 |
| 轮次 | 第三轮（首轮 32 条见矩阵文末「台账遗漏（首轮）」表，本清单不重复列出） |

## 1. 口径与判定

1. **遗漏定义**：官方文档明确列出、但在 `docs/datagrip-coverage.md` 539 条核心台账（含附录 A 对应条目）中找不到可映射 action id 的功能点；设置项、菜单项、快捷键这类非 action 形态条目，台账本就不收，一并在此登记建议形态。
2. **是否需要**：`需要`（对齐 DataSurf 定位且用户价值明确）/ `部分需要`（核心路径已有，仅分支或参数缺一半）/ `暂不需要`（价值弱或依赖平台壳能力）/ `不在范围`（按当前定位主动不做）。
3. **建议登记形态**：`action` / `菜单项` / `快捷键` / `设置项`，可组合；落地后须回填台账 `file:line` 与菜单文案。
4. **证据纪律**：每条对应矩阵一行或一篇归档原文；无代码证据的不臆断状态，备注里写明已落地的一半与缺口一半。

## 2. 遗漏条目

### 2.1 Data editor and viewer

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 1 | Use custom font（数据区专用字体，不含控制台与 SQL 文件） | `settings-tools-database-data-views.html#data-presentation` | 需要 | 设置项；网格字号与编辑器字体族已有，缺数据区专用字体族 |
| 2 | Alternate row colors（隔行交替底色） | `settings-tools-database-data-views.html#data-presentation` | 需要 | 设置项；渲染无隔行底色分支 |
| 3 | Automatically detect binary values（二进制默认显示类型探测） | `settings-tools-database-data-views.html#data-presentation` | 部分需要 | 设置项；`BinaryDisplay` 已有 hex/base64/decimal 选择，缺按值自动探测口径 |
| 4 | Show geometry values as hex strings（几何值 WKT / 十六进制切换） | `settings-tools-database-data-views.html#data-presentation` | 暂不需要 | 设置项；Geo viewer 整体属 JCEF 边界 |
| 5 | Edit array values as text（数组按纯文本编辑，替代专用网格） | `settings-tools-database-data-views.html#data-presentation` | 需要 | 设置项；值编辑器无数组分支 |
| 6 | Display temporal data in time zone（日期时间按指定时区显示） | `settings-tools-database-data-views.html#data-presentation` | 需要 | 设置项；`UiSettings.TimeZone` 与网格换算已落地，台账未登记对应设置项，建议补登 |
| 7 | Show first N data rows in preview（Quick Documentation 预览行数上限） | `settings-tools-database-data-views.html#limitations` | 需要 | 设置项；快速文档面板无预览行数上限 |
| 8 | Submit changes immediately（改动即时提交） | `settings-tools-database-data-views.html#data-modification` | 需要 | 设置项；提交目前走手动 Submit / Submit and Commit 链路 |
| 9 | Enable immediate completion in grid text cells（网格单元格本地值补全开关） | `settings-tools-database-data-views.html#data-presentation` | 需要 | 设置项；编辑器补全已有，网格单元格内本地值补全与开关未落地 |
| 10 | Update Interval（当前表定时刷新：选择 / 暂停 / 禁用 / 自定义间隔） | `data-editor-and-viewer.html#reference-toolbar-controls` | 需要 | action；仅手动 Reload Page |
| 11 | Configure CSV Format 对话框（CSV / TSV / Pipe 三预设 + 自定义格式） | `data-editor-and-viewer.html#view-user-files-data-as-a-table` | 需要 | 菜单项 / 对话框；DSV Edit as Table 配套格式配置弹窗 |
| 12 | 提取器默认持久化（上次选中提取器成为新页签默认；MongoDB 固定 JSON） | `data-editor-and-viewer.html#export-data` | 部分需要 | 设置项；仅持久化默认导出格式，缺按提取器粒度记忆 |
| 13 | 基于 CSV / DSV 格式的自定义提取器 | `data-editor-and-viewer.html#export-data` | 部分需要 | action；CSV 导出选项已有，无可配置提取器骨架 |
| 14 | 多行选中（行号槽点击 + Ctrl 点选多行） | `rows.html#delete-a-row` | 需要 | action；网格当前为单选行 |
| 15 | Change Display Type（单元格按值类型切换显示格式） | `rows.html#manipulating-rows` | 部分需要 | 菜单项 |
| 16 | 单元格级 Change Data Extractor / 按提取器复制单项值 | `rows.html#manipulating-rows` | 部分需要 | action；提取器视图已有，单元格级切换缺 |
| 17 | 分页页大小选择列表（10 / 100 / 250 / 500 / 1000 / All / Custom / Change Default） | `rows.html#set-the-number-of-rows-in-the-data-editor` | 需要 | action；`PageSize` 字段与状态回显已有，档位下拉与 Change Default 缺 |

### 2.2 Run queries

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 18 | Export Data 对话框提取器与格式参数闭环 | `run-a-query.html#run-select-statements-and-save-results-into-files` | 需要 | action；导出菜单已有，对话框内提取器切换与格式参数配置缺 |
| 19 | Scratch 文件作为查询执行入口（scratch files） | `run-a-query.html` | 不在范围 | action；附录 `NewScratchFile` 已记边界不做，此处仅作文档追溯 |
| 20 | 控制台与 SQL 文件同构（文件附着会话归属） | `run-a-query.html` | 需要 | action；本地 SQL 文件附着与会话归属链路未落地 |

### 2.3 Database Explorer

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 21 | Move \| To Folder 弹窗（既有文件夹 / 新建文件夹并入 / 回到顶层） | `database-explorer.html#move-tree-items-to-folders` | 部分需要 | 菜单项；分组模型已有，弹窗与新建文件夹并入入口缺 |
| 22 | Show Query Console Toolbar（头部菜单，控制台页签工具条显隐） | `database-explorer.html#header-context-menu` | 部分需要 | 菜单项 |
| 23 | Speed search（头部菜单打开工具窗速查输入框） | `database-explorer.html#header-context-menu` | 部分需要 | 菜单项 |
| 24 | 配色分区域显示设置（树 / 编辑器 / 页签 / 网格 / 工具条勾选） | `database-explorer.html#assign-colors-to-folders-and-database-objects` | 需要 | 设置项；树配色已有，分区域开关缺 |

### 2.4 User interface

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 25 | 状态栏控件顺序拖拽持久化；右键勾选显隐控件 | `guided-tour-around-the-user-interface.html#status-bar` | 暂不需要 | 设置项；平台壳能力，控件布局跨会话保存 |
| 26 | 工具窗标题右键排列菜单（停靠 / 浮动 / 调整 / 隐藏） | `guided-tour-around-the-user-interface.html#tool-windows` | 部分需要 | 菜单项；工具窗面板存在，标题右键排列菜单缺 |
| 27 | Navigation Bar 显隐与位置（Top / In Status Bar / Don't show） | `guided-tour-around-the-user-interface.html#navigation-bar` | 暂不需要 | 菜单项 |
| 28 | 主菜单 Hide under Hamburger Button（Alt+` 访问分类） | `guided-tour-around-the-user-interface.html#toolbar` | 暂不需要 | 菜单项 |

### 2.5 Connection to a database

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 29 | Provider / Driver 选择与驱动登记（Connection type; Driver 下拉） | `connecting-to-a-database.html#data-source` | 部分需要 | 设置项 / 菜单项；Provider 下拉已有，驱动行为只读；`DatabaseView.AddDriver` 台账已登记待复核 |

### 2.6 Database objects

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 30 | 默认 schema 选择（select the default one） | `database-objects.html#schemas` | 部分需要 | 设置项；`UiSettings.DefaultSchema` 字段与设置页已有，树内默认 schema 标记与切换入口缺 |
| 31 | Schema 搜索路径（change the search_path） | `database-objects.html#schemas` | 部分需要 | 设置项；`UiSettings.SchemaSearchPath` 已有，解析作用域消费口径待复核 |
| 32 | 列添加对话框（名称 / 类型 / 非空 / 默认表达式 → DDL） | `database-objects.html#columns` | 部分需要 | action；`GridAddColumnDialog` 已有，写入门控与树内建列链路待复核；`Console.TableResult.AddColumn` 台账已登记 |

### 2.7 Schema comparison and migration

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 33 | Expand All / Collapse All 节点展开收起 | `schema-comparison-and-migration.html#controls-of-the-migration-dialog` | 需要 | action；比较窗为单列表，无节点树 |
| 34 | Show grants in user definition（生成全部可访问对象 grant） | `schema-comparison-and-migration.html#controls-of-the-migration-dialog` | 部分需要 | action |

### 2.8 Database diagrams

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 35 | Copy Selection to Clipboard（复制图选中元素） | `creating-diagrams.html#toolbar-and-context-menu` | 暂不需要 | action；图为简化 ER，整图截图已有 |
| 36 | Diagrams 插件启用开关（Settings \| Plugins 启用 Diagrams） | `creating-diagrams.html#overview` | 不在范围 | 设置项；我方为内置图，无插件体系 |

### 2.9 Modify source code

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 37 | Object Migration 对话框（提交前核对迁移脚本，OK 后在库执行） | `modifying-source-code-of-database-objects.html#edit-source-code-of-an-object` | 需要 | action；提交链路已有，迁移脚本核对对话框口径待复核 |

### 2.10 User files

| # | 官方名称 | 文档链接 / 章节 | 我们是否需要 | 建议登记形态（备注） |
| --- | --- | --- | --- | --- |
| 38 | 附着目录纳入项目索引（搜索 / 导航 / 高亮均包含） | `working-with-user-files.html#managing-files-and-directories` | 暂不需要 | action；Files 工具窗整体未落地 |
| 39 | 目录 / 文件到方言映射表（Global / Project 默认方言） | `working-with-user-files.html#specify-a-dialect-for-multiple-sql-files` | 部分需要 | 设置项；默认方言已有，映射表缺；`DatabaseView.OpenSqlDialects` 台账已登记 |

## 3. 统计

- 遗漏条目合计：**39** 条（需要 16，部分需要 15，暂不需要 6，不在范围 2）。
- 按形态：action 12，设置项 16，菜单项 8，组合登记 3（#11 菜单项 / 对话框、#29 设置项 / 菜单项、#32 action）；无独立快捷键条目（快捷键口径差异已在矩阵备注与 delta 表登记）。
- 已在附录 A 登记为边界不做的条目（如 scratch 文件、Show Excluded Files）不重复计入未实现分母，仅在本表追溯文档出处。
