# 代码布局与风格基线

这份文件记录 DataSurf 各工程的文件摆放规则，以及编码时按什么标准检查。风格条款以仓库根 `.editorconfig` 为准，那里已经对应到 Microsoft Learn 的《Common C# code conventions》和命名规则；本文件只补“东西放哪里”。

## 1. 桌面层按功能分目录

`src/DataSurf.Desktop` 原来 92 个 `.cs` 平铺在一个目录，检索和评审都要靠文件名猜。现在按功能拆成六个目录，新增文件放进对应目录，不要再往工程根目录丢：

| 目录 | 放什么 |
| --- | --- |
| `Grid/` | 结果网格及其附属窗口：`ResultGridView*`、`Grid*Window`、单元格对比、记录/转置/树形视图、行复制、引用窗口 |
| `Schema/` | 数据库对象浏览与编辑：结构树、表/库/视图/触发器/例程/序列/类型/角色编辑窗、DDL、执行计划、ER 图、导入与目录窗 |
| `Shell/` | 外壳与公共外观：`ShellWindow`、停靠页签、会话恢复、主题、配色、图标、设置、状态/提示/确认类小窗 |
| `Editors/` | SQL 编辑与文本加工：编辑器、着色器、补全、诊断浮层、模板、书签边栏、文本变换目录、时区表 |
| `Connections/` | 连接与品牌：连接对话框、Provider 品牌色、配置包窗口 |
| `Workspace/` | 跨模块的辅助视图：审计、历史、文件历史、命令面板、剪贴板封装 |

`App.axaml.cs` 留在工程根，它是 Avalonia 的入口，跟着 `App.axaml` 走。

命名空间跟随目录：`Grid/` 下的文件写 `DataSurf.Desktop.Grid`，其余目录同理；`App.axaml.cs` 留在根命名空间 `DataSurf.Desktop`。跨目录引用由工程根的 `GlobalUsings.cs` 统一 `global using`，不在每个文件里重复补。`.editorconfig` 把 `dotnet_style_namespace_match_folder` 定为 warning，`dotnet format --verify-no-changes` 会拦住写错命名空间的新文件，新增文件按所在目录写即可。

## 2. 分层边界

`Abstractions` 放契约，`Providers` 放各数据库实现，`Core` 放与界面无关的服务，`Desktop` 只认 `QueryResult`、`ColumnInfo`、`ISqlDialect`。桌面层不写某一家的专有 SQL，方言差异走 `ISqlDialect`。

### 2.1 自检程序集 `DataSurf.Desktop.SelfChecks`

无人值守自检代码从 `DataSurf.Desktop` 外置到独立类库 `src/DataSurf.Desktop.SelfChecks`。依赖方向固定为 `DataSurf`（宿主）→ `DataSurf.Desktop.SelfChecks` → `DataSurf.Desktop`，反向引用一律禁止；自检程序集不得被 Desktop 生产代码引用。

- 宿主只在 Debug 配置或显式开关 `EnableSelfChecks=true` 下条件引用该程序集，并注入 `ENABLE_SELF_CHECKS` 编译常量；Release 产物不打包自检 dll。
- 自检类经 `InternalsVisibleTo` 访问 Desktop 内部成员，成员保持 `internal`，不为自检把生产 API 改成 `public`。
- 截图接触面反转为接口：Desktop 在 `Diagnostics/IUiSnapshotSink.cs` 只暴露注入点 `App.SnapshotSink`；渲染落盘实现（`UiSmokeCapture`、`Tree5bSnapshot`）留在自检程序集 `Shell/Capture/`，经注入接口供 Desktop 钩子调用，Desktop 不直接引用自检侧类型。
- 目录与命名空间对齐：`App/` 用 `DataSurf.Desktop.SelfChecks.App`，`Shell/` 用 `...SelfChecks.Shell`，`Shell/Finish/` 用 `...SelfChecks.Shell.Finish`。

## 3. 代码风格检查点

按 `.editorconfig` 执行，提交前至少过一遍这几条：

- 4 空格缩进、`crlf`、文件末尾换行、UTF-8；`.csproj`/`.json`/`.yml` 用 2 空格。
- Allman 花括号，`else`/`catch`/`finally` 另起一行；单语句也保留花括号（建议级）。
- 文件作用域命名空间，`using` 写在命名空间外面（warning 级）。
- 私有字段 `_camelCase`；常量 Pascal；接口 `I` 前缀；异步方法 `Async` 结尾。静态字段按 Learn 约定用 `s_`，本仓库历史代码没有统一，新代码按 `s_` 写。
- `var` 只在右侧能看出类型时用（`new`、强转、字面量）；`foreach` 的循环变量写显式类型，`for` 的计数器可以用 `var`。
- 类型名用关键字（`string`/`int`/`object`），不写 `System.String`。
- 静态成员以 `类名.成员` 调用；实例成员不加 `this.`。
- 行宽按 120 控制；表达式体只用于单行成员，多行写块。
- 可空引用已开启，公共 API 的参数与返回值标 `?` 或给默认值，不靠 `!` 压警告；`TreatWarningsAsErrors=true`，警告当错误处理。

## 4. 文件规模

文件行数分两档口径，不并存：

- **新文件硬限 600 行**：新增文件超过 600 行不许合并，按职责拆。
- **存量文件宽限 1000 行**：已有文件超过 1000 行必须拆。
- 单类型 1500 行、单方法 60 行（`Build*` 前缀构造方法放宽到 100 行）照旧；参数超过 5 个要求聚成参数对象（`Choice`/`Check` 这类构造助手豁免）。
- 分部数 > 8 只是审计信号，不设门槛；拆分判据见 §6。

本轮完成的拆分如下，行数为当前工作树实测。

### 4.1 ShellWindow（原 12746 行；主文件 571 行 + 22 个分部，共 23 个文件）

按职责拆为以下分部，行数为当前 HEAD 实测：

- `Shell/Chrome/ShellWindow.cs`：主类字段、构造与跨分部共享状态（571 行）。
- `Shell/Editor/ShellWindow.BookmarkLetters.cs`：A–Z 字母书签设置/跳转与助记符入口（99 行）。
- `Shell/Navigation/ShellWindow.Connections.cs`：连接列表、断开与连接对话框入口（595 行）。
- `Shell/Editor/ConsoleActions.cs`：控制台打开、语句执行变体、历史与工作区提示动作（422 行）。
- `Shell/Editor/ConsoleViewActions.cs`：控制台视图动作：DBMS 输出、清空输出、转 JSON、折叠同类行、页签标题缩短（198 行）。
- `Shell/Documents/ShellWindow.DocumentFiles.cs`：外部 SQL 文件落盘与打开（590 行）。
- `Shell/Documents/ShellWindow.Documents.cs`：查询页签、草稿与页签操作（962 行）。
- `Shell/Editor/ShellWindow.Editor.cs`：编辑器装配、文本获取与占位提示（855 行）。
- `Shell/Editor/ShellWindow.EditorCaret.cs`：光标定位与选区提取（742 行）。
- `Shell/Editor/ShellWindow.EditorTools.cs`：编辑器行号、折叠与工具栏（755 行）。
- `Shell/Grid/ShellWindow.GridOps.cs`：结果网格命令与行列操作（740 行）。
- `Shell/Chrome/ShellWindow.Keyboard.cs`：快捷键绑定与命令分发（349 行）。
- `Shell/Chrome/ShellWindow.Layout.cs`：分栏、停靠与工作区布局装配（910 行）。
- `Shell/Chrome/ShellWindow.Menus.cs`：顶层菜单与右键菜单组装（918 行）。
- `Shell/Navigation/ShellWindow.NavRest.cs`：导航/书签/切换器/命令面板动作与自检桥接（95 行）。
- `Shell/Grid/ShellWindow.ResultEdit.cs`：结果单元格编辑与提交（954 行）。
- `Shell/Grid/ShellWindow.Results.cs`：结果区、消息面板与图表窗引用（969 行）。
- `Shell/Navigation/ShellWindow.SchemaOps.cs`：结构树动作与对象操作桥接（965 行）。
- `Shell/Documents/ShellWindow.Sessions.cs`：会话标签与会话列表窗（948 行）。
- `Shell/Chrome/ShellWindow.Status.cs`：状态栏更新与连接状态（434 行）。
- `Shell/Chrome/ShellWindow.Switcher.cs`：切换器浮层打开与步进（65 行）。
- `Shell/Chrome/ShellWindow.ToolWindows.cs`：工具窗激活封装与自检读属性（70 行）。
- `Shell/Navigation/ShellWindow.Tree.cs`：结构树装配、选中项与滚动定位（851 行）。

### 4.2 SchemaTree（原 2654 行；7 个文件）

- `Schema/Tree/SchemaTree.cs`：主类、字段与构造（261 行）。
- `Schema/Tree/SchemaTree.Actions.cs`：对象动作派发，含内容比较、建表脚本、家族引用、模型统计、DDL 入控制台（224 行）。
- `Schema/Tree/SchemaTree.DragDrop.cs`：树交互输入，含右键唤起、双击打开、按压与就地类型搜索（219 行）。
- `Schema/Tree/SchemaTree.Expand.cs`：展开/收起与重读元数据，含定位展开、全展全收、缓存丢弃、对象列刷新（262 行）。
- `Schema/Tree/SchemaTree.Menus.cs`：对象/容器右键菜单装配与回调派发（921 行）。
- `Schema/Tree/SchemaTree.Nodes.cs`：节点构建与按需加载，含根层连接节点、容器/对象/子节点异步装配与重试占位（730 行）。
- `Schema/Tree/SchemaTree.SelfTest.cs`：自检与无人值守校验入口，正式运行路径不直接调用（97 行）。

### 4.3 TableEditorWindow（原 2237 行；6 个文件）

- `Schema/Editor/Table/TableEditorWindow.cs`：主类与对象模型，新建/修改共用（936 行）。
- `Schema/Editor/Table/TableEditorWindow.Columns.cs`：列配置面板（186 行）。
- `Schema/Editor/Table/TableEditorWindow.Ddl.cs`：DDL 预览选项与预览刷新（78 行）。
- `Schema/Editor/Table/TableEditorWindow.Keys.cs`：主键、外键与唯一约束编辑（379 行）。
- `Schema/Editor/Table/TableEditorWindow.Layout.cs`：结构树、对象编辑器与 Preview 三栏布局装配（695 行）。
- `Schema/Editor/Table/TableEditorWindow.Submit.cs`：提交前校验与语句执行（240 行）。

### 4.4 TableDocument（原 1810 行；5 个文件）

- `Schema/Editor/Table/TableDocument.cs`：主类与共享状态（699 行）。
- `Schema/Editor/Table/TableDocument.DataPage.cs`：表数据页取值与渲染（389 行）。
- `Schema/Editor/Table/TableDocument.Editing.cs`：行编辑、改动跟踪与提交（351 行）。
- `Schema/Editor/Table/TableDocument.Paging.cs`：limit/offset 翻页（187 行）。
- `Schema/Editor/Table/TableDocument.StructurePage.cs`：列管理入口按钮与列显示结构（206 行）。

### 4.5 App（原 1585 行；6 个文件）

- `App.axaml.cs`：Application 入口与生命周期接线（87 行）。
- `App.Startup.cs`：组合根与会话宿主装配（34 行）。
- `App.Theme.cs`：主题变体、界面偏好与日志级别（21 行）。

原 `App.SelfChecks.Console.cs` / `App.SelfChecks.Grid.cs` / `App.SelfChecks.Schema.cs`（及 B1、DialectParam、GridFix 等分部）已迁至自检程序集 `DataSurf.Desktop.SelfChecks/App/`，见 §2.1。

### 4.6 连接对话框与设置窗（P1 入口批次）

连接对话框（`Connections/`，原 1156 行；拆为 10 个分部 + 2 个配套控件）：

- `Connections/Dialog/ConnectDialog.cs`：主类、草稿装配、保存结果与连接串拼装（682 行）。
- `Connections/Dialog/ConnectDialog.List.cs`：左侧连接列表、分组、颜色点与上下移（292 行）。
- `Connections/Dialog/ConnectDialog.Form.cs`：右侧分页宿主与排版构件（160 行）。
- `Connections/Dialog/ConnectDialog.TestConnection.cs`：Test Connection 结果区（版本/当前用户/可写性）（160 行）。
- `Connections/Dialog/ConnectDialog.Schemas.cs`：Schemas 页的模式清单与全选（113 行）。
- `Connections/Dialog/ConnectDialog.Transport.cs`：SSH 跳板机、TLS 证书与代理配置读取（89 行）。
- `Connections/Dialog/ConnectDialog.Validation.cs`：校验与默认端口/库/用户推导（81 行）。
- `Connections/Dialog/ConnectDialog.Test.cs`：自检/调试钩子与失败信息回显（47 行）。
- `Connections/Dialog/ConnectDialog.General.cs` / `Options.cs` / `Security.cs` / `Advanced.cs`：四个分页内容（36 / 17 / 19 / 28 行）。
- `Connections/Profiles/DataSourceSettingsPage.cs`：可被设置窗嵌入的数据源页控件（133 行）。
- `Connections/Profiles/PageTabStrip.cs`：横向分页条控件（58 行）。

设置窗（`Shell/Settings/`，外壳主类 + 宿主/契约 + 页面目录）：

- `Shell/Settings/SettingsWindow.cs`：左树右页骨架、待应用模型与 Apply/OK/Cancel（352 行）。
- `Shell/Settings/SettingsWindowHost.cs`：页面宿主/装配层：条目表、当前页、构建中标记、脏标记与共享构件工厂（359 行）。
- `Shell/Settings/SettingsPageContext.cs`：页面上下文门面，页面经它读写草稿/策略、登记行、取构件与脏标记（58 行）。
- `Shell/Settings/ISettingsPage.cs`：页面契约：标题/图标/关键词/说明/内容构建（29 行）。
- `Shell/Settings/Pages/DiagnosticsPage.cs`：诊断页，N2-1 迁出（184 行）。
- `Shell/Settings/Pages/AppearancePage.cs`：外观页，N2-2 迁出（248 行）。
- `Shell/SettingsWindow.{Controls,Tree,Search,TestHooks,DataSources,Editor,EditorFont,SqlExecution,GridExport,Keymap}.cs`：旧路径页面装配与外壳转发门面；未迁出页继续经 `BuildLegacyPage` 回调接入。
- `Shell/Settings/Models/`：草稿、策略锁定、搜索命中与键位目录等模型类型。

### 4.6.1 设置页拆分记录（N2 批次）

页面按 `ISettingsPage` 契约分批从 `SettingsWindow` 分部迁出到 `Pages/`，行数为当前工作树实测：

| 批次 | 页面 | 新文件 | 迁出的旧分部 |
| --- | --- | --- | --- |
| N2-1 | Diagnostics | `Pages/DiagnosticsPage.cs`（184 行） | `SettingsWindow.Diagnostics.cs`（已删除） |
| N2-2 | Appearance | `Pages/AppearancePage.cs`（248 行） | `SettingsWindow.Appearance.cs`（已删除） |

仍走旧路径，留待后续批次：Editor（`Editor.cs` + `EditorFont.cs` 同页两卡）、DataSources、SqlExecution、GridExport、Keymap。

外观密度与网格行高的双向桥接引用暂挂在 `SettingsWindowHost` 的 `DensityField` / `GridRowHeightField`，待 GridExport 迁出后再收口到页面间上下文。

### 4.7 结果网格（待拆）

`ResultGridView` 已拆：主文件 951 行，分部 Interaction 954、Export 813、Filter 749、Aggregate 520、Columns 389、Rendering 351、Test 179、Paging 126、CsvOptions 63、ColumnMarkers 82、CloneColumns 151、QuerySource 72；原有 ExtraFormats 667、ExtraFormatsMore 349、BulkActions 255、BulkActionsMore 82，合计仍在 `Grid/` 下。新增网格能力优先落到对应分部或独立窗口；单文件超过一千行时按“渲染 / 交互 / 数据动作”继续拆。

### 4.8 P2 前三批新增文件（当前 HEAD 实测）

结构浏览（`Schema/`）：

- `Schema/Tree/SchemaTree.ObjectActions.cs`：对象/容器节点本地动作——连接摘要复制（口令段脱敏）、元数据预取、本地缓存丢弃、对象查询入控制台；不改库结构（90 行）。
- `SelfChecks/Schema/Tree/TreeOpsSelfCheck.cs`：结构树对象/容器动作无人值守自检，输出 `TREEOPS copyconn=…` 一行 flag（139 行）。

搜索与导航（`Shell/`、`Workspace/`）：

- `SelfChecks/Shell/NavP2SelfCheck.cs`：书签列表增强、切换器迭代与过滤、全局搜索工具条入口、文件内用法列表的无人值守自检，输出 `NAVP2 bmvCreate=…` 一行 flag（97 行）。
- `Workspace/Search/OccurrenceFinder.cs`：文件内匹配偏移的纯文本扫描，行号由外壳按文档偏移回填（35 行）。
- `Workspace/Search/OccurrenceListWindow.cs`：文件内用法列表窗，双击/回车定位到对应偏移；不做跨文件检索（110 行）。

结果网格（`Grid/`）：

- `Grid/Export/ResultGridView.CsvOptions.cs`：CSV 选项静态缓存，首次从既有 `UiSettings` 读出，面板确认后落盘并刷新缓存，附自检回读钩子（63 行）。
- `Grid/Export/CsvExportOptionsWindow.cs`：CSV 导出设置面板——分隔符、引号、表头、编码、换行符与 NULL 占位，确认后写回 `UiSettings`（145 行）。
- `Grid/Columns/ResultGridView.ColumnMarkers.cs`：列语言/编码标记读写，表头按标记拼后缀（82 行）。
- `Grid/Columns/ResultGridView.CloneColumns.cs`：克隆列快照定格、列头标注来源、副本删除与原始列顺序保持（151 行）。
- `Grid/View/ResultGridView.QuerySource.cs`：结果集来源 SQL 取回写覆盖语句、按目标表重建 SELECT 或回落控制台当前语句；查询回送控制台（72 行）。

### 4.9 DDL 批次新增文件（当前 HEAD 实测）

Core 服务（`src/DataSurf.Core/Schema/`）：

- `Core/Schema/Model/SchemaDefinition.cs`：对象服务器定义（DDL）补充目录查询；会话契约先取视图/触发器/类型原文，这里按方言补齐例程与索引目录 SQL，PG 走 `pg_get_functiondef` / `pg_get_indexdef`，MySQL 走 `show create function|procedure`，SQL Server 走 `syscomments` 拼回（215 行）。
- `Core/Schema/Dependency/SchemaDependencies.cs`：对象依赖与引用关系查询，引用者/被引用双向条目；PG 走 `pg_depend` / `pg_rewrite` / `pg_proc`，SQL Server 走 `sys.sql_expression_dependencies`，MySQL 走 `information_schema.key_column_usage` 外键；目录不覆盖或查不到返回空集，不编造（211 行）。
- `Core/Schema/Diff/SchemaDdlDiff.cs`：两段 DDL 文本行级 LCS 比较，输出 equal / left / right 差异行；只算结果，不做界面渲染（78 行）。

桌面界面（`Schema/`）：

- `Schema/Tree/SchemaTree.Ddl.cs`：DDL 预览、依赖弹窗、同库同类型对象比较、例程重编译、物化视图刷新的界面编排与失败提示；方言 SQL 与目录查询在 Core 层装配（197 行）。
- `Schema/Tree/SchemaTree.DdlMenus.cs`：DDL 与依赖分组菜单装配，菜单项只挂回调，动作本体在 `SchemaTree.Ddl`（57 行）。
- `Schema/Ddl/DdlPreviewWindow.cs`：DDL 预览窗，普通定义预览与两段 DDL 比较复用同一窗口，复制、另存为、在控制台打开三个入口只挂一处；只读展示，不在窗内执行 DDL（167 行）。
- `Schema/Dependency/DefinitionDependencyPopup.cs`：依赖关系弹窗，列出引用者与被引用对象；目录不覆盖或查不到给一句如实说明（41 行）。
- `Schema/Ddl/DiffView.cs`：DDL 行级差异展示，相同行走正文、左侧独有标红、右侧独有标绿；只渲染 `SchemaDdlDiff` 算出的行，不自己做比较（50 行）。
- `SelfChecks/Schema/Ddl/SchemaDdlOpsSelfCheck.cs`：DDL 与依赖动作无人值守自检，输出一行 `DDLOPS menu_preview=… menu_deps=… menu_diff=… ddl_view=… ddl_routine=… ddl_index=… ddl_table=… deps=…` flag（233 行）。

### 4.10 待拆超限文件

- `Schema/Editor/Database/DatabaseEditorWindow.cs`：实测 1010 行，超过存量宽限 1000 行，待按职责拆为 partial 分部；本轮只记超限，不动源码。

## 5. 文件名规则

- 文件名 = 主类型名；`partial` 分部用 `类型名.关注点.cs`，关注点用页面/领域语义（如 `DiagnosticsPage`），不用 `Part2`/`Misc`/`Helpers`/`Utils`/`Rest`/`Temp`。
- 一个文件只应有一个主类型；非主类型拉到独立文件。
- 改名不改历史：存量文件名不动，只有新增文件按本节规则走。

## 6. 拆分判据

### 6.1 硬门槛

只有三条硬门槛，对应扫描器 `tools/scan-size-limits.ps1`：

- 单类型 > 1500 行；
- 单文件 > 600 行（新文件）/ > 1000 行（存量必拆）；
- 单方法 > 60 行（`Build*` 前缀构造方法放宽到 100 行）。

参数超过 5 个要求聚成参数对象；`Choice`/`Check` 这类构造助手豁免。

### 6.2 审计信号，不设门槛

分部数 > 8 只是审计信号，不设硬门槛。硬卡分部数只会逼出两种反向操作：把不相干代码塞回一个文件，或为凑数硬合并。

### 6.3 判据是职责重叠，不是文件数

是否该拆，看职责是否重叠：例如一个类型同时管 20 个页面 UI 构造、搜索、脏标记、保存编排、配置锁状态，即使它只跨两三个文件，也该按职责拆；反过来，代码分散在多个分部但各自职责单一，不需要为减少分部数而合并。

## 7. 注释与 region

注释规范单独记在 `docs/comment-conventions.md`：单行注释只写原因和约束，公开成员用 XML 文档注释，`#region` 只用于 300 行以上、3 组以上成员的折叠，装饰横幅（`// --- xxx ---`）一律清掉或升级为 region。新增文件按该文件执行。
