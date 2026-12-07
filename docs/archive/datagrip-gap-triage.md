# DataGrip 功能缺口分诊（A/B/C）

> **归档于 2026-12-07，替代文档：`docs/datagrip-coverage.md`（539 条 action 台账主口径）。** 本文分诊基数（未实现 230 / 部分 89）以台账现行口径为准，本文为历史记录，不参与现行开发依据；正文未回改。

- 基底：`try/fluentavalonia` @ `e3f8c49`；对照台账 `docs/datagrip-coverage.md`（全量 2866 条，未实现 230、部分 89）。
- 覆盖率口径：数据库域 539 / 全量 2866；复算脚本 `%TEMP%\ds-coverage\recompute-coverage.ps1 -RepoPath .`；'不做（边界）'不进分子。
- 分诊范围：230 条'未实现'逐条定类；89 条'部分'另列附录 A，写清尚缺分支。

## 判定规则

- **A 类**：仓库里已有对应面板类 / 模型类 / 命令实现，只是没接到菜单或没做 UI 接线；证据列给出 `file:line`。
- **B 类**：缺面板或缺数据模型，需要新建；证据列写明已 grep 的关键词与无命中结论，建议落点给面板名、目录与依赖的现有类（含 `file:line`）。
- **C 类**：平台能力缺失（终端、调试器、VCS、AI 会话、文件类型层、外部包管理器等）或与产品边界冲突（语言级源码重构、笔记本范式、云厂商插件等）。
- 找不到代码证据的一律归 B，不凭 DataGrip 语义猜测；宁 B 勿 A，不凑 A 类条数。

## 1. 概览

### 1.1 按类别总计（未实现 230 条）

| 类别 | 条数 | 占未实现比例 |
| --- | ---: | ---: |
| A（已有实现待接线） | 5 | 2.2% |
| B（需新建面板/模型） | 180 | 78.3% |
| C（平台缺失 / 边界冲突） | 45 | 19.6% |
| **合计** | **230** | **100.0%** |

### 1.2 按模块 × 类别

| 模块 | 未实现 | A | B | C |
| --- | ---: | ---: | ---: | ---: |
| 结果网格 | 26 | 1 | 25 | 0 |
| 控制台与 SQL 执行 | 5 | 0 | 2 | 3 |
| 数据库结构浏览 | 98 | 4 | 76 | 18 |
| 搜索与导航 | 101 | 0 | 77 | 24 |
| **合计** | **230** | **5** | **180** | **45** |

## 2. 分诊主表

### 2.1 A 类：已有实现，待接线（5 条）

| action id | 模块 | 类别 | 现有证据 | 缺口说明 | 建议落点 |
| --- | --- | --- | --- | --- | --- |
| Console.TableResult.DeleteRows | 结果网格 | A | Core/Editing/DeletePlanner.cs:11（删除行规划器）；结构数据页已接线 Schema/TableDocument.Editing.cs:179 | 结果网格右键'删除选中行'入口未挂；规划器目前只在表数据页使用 | 接线：ResultGridView 右键菜单 -> DeletePlanner.Plan，复用 TableDocument.Editing.cs:179 链路 |
| DatabaseView.Alterations.ModifyGrants | 数据库结构浏览 | A | Schema/DatabaseEditorWindow.cs:38（GrantDraft/Grants 列表；:301 添加授权、:302 删除授权） | 数据库级授权编辑面板已存在；对象级'修改授权'菜单入口未挂 | 接线：SchemaTree 对象右键菜单 -> DatabaseEditorWindow 授权页（DatabaseEditorWindow.cs:38） |
| Jdbc.OpenEditor.Files | 数据库结构浏览 | A | Shell/ShellWindow.DocumentFiles.cs:17 OpenFileAsync；:40 LoadFileAsync | 打开本地文件到编辑器的链路已存在；对应 action id 未注册到菜单/命令面板 | 接线：菜单/命令注册到既有 OpenFileAsync（ShellWindow.DocumentFiles.cs:17） |
| Jdbc.OpenEditor.Grid.DDL | 数据库结构浏览 | A | Schema/DdlPreviewWindow.cs:14（表 DDL 预览窗） | 表 DDL 预览窗已存在；从结果网格/结构树打开 DDL 的 action id 未挂 | 接线：树对象菜单/网格菜单 -> DdlPreviewWindow（DdlPreviewWindow.cs:14） |
| table.structure.editor.apply | 数据库结构浏览 | A | Schema/TableEditorWindow.Submit.cs:105 ConfirmAsync（校验 -> 事务 -> 提交 -> 回滚） | 结构编辑器提交链路已存在；apply 动作 id 未独立注册 | 接线：TableEditorWindow 提交按钮注册 apply 动作（TableEditorWindow.Submit.cs:105） |

### 2.2 B 类：缺面板 / 模型，需新建（180 条）

| action id | 模块 | 类别 | 现有证据 | 缺口说明 | 建议落点 |
| --- | --- | --- | --- | --- | --- |
| Console.TableResult.AddColumn | 结果网格 | B | 需新建，仓库无对应实现（已 grep：AddColumn, 添加列 无命中） | 结果网格侧缺 DDL 加列命令与确认对话框；现有添加列只在结构编辑器内可用；grep：AddColumn、添加列 无命中（结构编辑器内除外） | 建议面板：GridAddColumnDialog（结果网格加列 DDL 确认框）；目录：src/DataSurf.Desktop/Grid/；依赖：Schema/TableEditorWindow.Keys.cs:163（结构编辑器已有添加列）；Schema/TableDdl.cs:54 |
| Console.TableResult.Copy.Csv.Settings.ForImport | 结果网格 | B | 需新建，仓库无对应实现（已 grep：SkipComputedColumns, SkipGeneratedColumns, CsvImport, 计算列, 生成列 无命中） | 跳过计算列/生成列的策略缺；导入侧 CSV 分隔符/引号/编码选项面板缺（现有 CsvExportOptionsWindow.cs:11 仅导出）；grep：ComputedColumn、GeneratedColumn、CsvImport、导入设置 无命中 | 建议面板：ResultColumnOptionsPanel（列跳过策略）+ CsvImportOptionsWindow（导入选项）；目录：src/DataSurf.Desktop/Grid/；依赖：Schema/TableDdl.cs:54；Grid/CsvExportOptionsWindow.cs:11；Schema/ImportWindow.cs:15 |
| Console.TableResult.CustomizeGridFloatingToolbar | 结果网格 | B | 需新建，仓库无对应实现（已 grep：FloatingToolbar, DisableGridFloatingToolbar, FloatingPaging, 工具栏位置 无命中） | 浮动工具栏禁用/定制与分页工具栏停靠位置（工具条/左/中/右）设置缺；grep：FloatingToolbar、浮动工具栏、FloatingPaging、PagingLocation 无命中 | 建议面板：GridToolbarPlacementPanel（工具栏/分页停靠设置）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/ResultGridView.cs:9；Grid/ResultGridView.Paging.cs |
| Console.TableResult.DisableGridFloatingToolbar | 结果网格 | B | 需新建，仓库无对应实现（已 grep：FloatingToolbar, DisableGridFloatingToolbar, FloatingPaging, 工具栏位置 无命中） | 浮动工具栏禁用/定制与分页工具栏停靠位置（工具条/左/中/右）设置缺；grep：FloatingToolbar、浮动工具栏、FloatingPaging、PagingLocation 无命中 | 建议面板：GridToolbarPlacementPanel（工具栏/分页停靠设置）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/ResultGridView.cs:9；Grid/ResultGridView.Paging.cs |
| Console.TableResult.EditCellAsSqlExpression | 结果网格 | B | 需新建，仓库无对应实现（已 grep：SqlExpression, ExpressionMode, 表达式模式 无命中） | 单元格按 SQL 表达式求值的编辑模式、最大化编辑器内表达式开关、NOW() 快捷表达式缺；grep：SqlExpression、表达式模式 无命中 | 建议面板：SqlExpressionEditor（单元格表达式编辑模式）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Schema/TableDdl.cs:156（约束表达式模型可参照） |
| Console.TableResult.EditMaximized.ArrayGrid.ToggleHideDeleted | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ToggleHideDeleted, MoveToBottom, MoveToRight, Record.ToggleLayout, HideEditMaximized 无命中） | 数组网格隐藏已删行、条目到底部/右侧定位、记录视图布局切换、隐藏最大化编辑器等交互缺；grep：HideDeleted、ArrayGrid、MoveToBottom、MoveToRight、RecordLayout 无命中 | 建议面板：CellMaximizedLayoutBar（最大化编辑器布局状态条）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Grid/GridRecordWindow.cs:9 |
| Console.TableResult.EditMaximized.MoveToBottom | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ToggleHideDeleted, MoveToBottom, MoveToRight, Record.ToggleLayout, HideEditMaximized 无命中） | 数组网格隐藏已删行、条目到底部/右侧定位、记录视图布局切换、隐藏最大化编辑器等交互缺；grep：HideDeleted、ArrayGrid、MoveToBottom、MoveToRight、RecordLayout 无命中 | 建议面板：CellMaximizedLayoutBar（最大化编辑器布局状态条）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Grid/GridRecordWindow.cs:9 |
| Console.TableResult.EditMaximized.MoveToRight | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ToggleHideDeleted, MoveToBottom, MoveToRight, Record.ToggleLayout, HideEditMaximized 无命中） | 数组网格隐藏已删行、条目到底部/右侧定位、记录视图布局切换、隐藏最大化编辑器等交互缺；grep：HideDeleted、ArrayGrid、MoveToBottom、MoveToRight、RecordLayout 无命中 | 建议面板：CellMaximizedLayoutBar（最大化编辑器布局状态条）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Grid/GridRecordWindow.cs:9 |
| Console.TableResult.EditMaximized.Record.ToggleLayout | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ToggleHideDeleted, MoveToBottom, MoveToRight, Record.ToggleLayout, HideEditMaximized 无命中） | 数组网格隐藏已删行、条目到底部/右侧定位、记录视图布局切换、隐藏最大化编辑器等交互缺；grep：HideDeleted、ArrayGrid、MoveToBottom、MoveToRight、RecordLayout 无命中 | 建议面板：CellMaximizedLayoutBar（最大化编辑器布局状态条）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Grid/GridRecordWindow.cs:9 |
| Console.TableResult.EditMaximized.ToggleSqlExpressionMode | 结果网格 | B | 需新建，仓库无对应实现（已 grep：SqlExpression, ExpressionMode, 表达式模式 无命中） | 单元格按 SQL 表达式求值的编辑模式、最大化编辑器内表达式开关、NOW() 快捷表达式缺；grep：SqlExpression、表达式模式 无命中 | 建议面板：SqlExpressionEditor（单元格表达式编辑模式）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Schema/TableDdl.cs:156（约束表达式模型可参照） |
| Console.TableResult.GoToAggregatorsScriptsDirectory | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ScriptsDirectory, 脚本目录, AggregatorsScript, ExtractorsScript 无命中） | 聚合器/提取器/通用脚本所在目录的定位入口缺；grep：ScriptsDirectory、脚本目录、ExtractorsScript 无命中 | 建议面板：ScriptDirectoryNavigator（脚本目录定位服务）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/HistoryPanel.cs:11；Core/Actions/CustomActionStore.cs:18 |
| Console.TableResult.GoToExtractorsScriptsDirectory | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ScriptsDirectory, 脚本目录, AggregatorsScript, ExtractorsScript 无命中） | 聚合器/提取器/通用脚本所在目录的定位入口缺；grep：ScriptsDirectory、脚本目录、ExtractorsScript 无命中 | 建议面板：ScriptDirectoryNavigator（脚本目录定位服务）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/HistoryPanel.cs:11；Core/Actions/CustomActionStore.cs:18 |
| Console.TableResult.HideEditMaximized | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ToggleHideDeleted, MoveToBottom, MoveToRight, Record.ToggleLayout, HideEditMaximized 无命中） | 数组网格隐藏已删行、条目到底部/右侧定位、记录视图布局切换、隐藏最大化编辑器等交互缺；grep：HideDeleted、ArrayGrid、MoveToBottom、MoveToRight、RecordLayout 无命中 | 建议面板：CellMaximizedLayoutBar（最大化编辑器布局状态条）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Grid/GridRecordWindow.cs:9 |
| Console.TableResult.LoadFile | 结果网格 | B | 需新建，仓库无对应实现（已 grep：LoadFile, OpenLocalFileAction, OpenWebUrlAction, 单元格文件 无命中） | 把本地文件内容或 URL 载入单元格的入口缺；grep：LoadFile、OpenLocalFile、WebUrl、OpenUrl 无命中（ShellWindow.DocumentFiles.cs:40 为打开脚本文件，非单元格载入） | 建议面板：CellFileLoader（单元格文件/URL 载入器）；目录：src/DataSurf.Desktop/Grid/；依赖：Schema/LargeObjectWindow.cs:13；Grid/CellTextWindow.cs:12 |
| Console.TableResult.MoveGridFloatingPaging.EditorToolbar | 结果网格 | B | 需新建，仓库无对应实现（已 grep：FloatingToolbar, DisableGridFloatingToolbar, FloatingPaging, 工具栏位置 无命中） | 浮动工具栏禁用/定制与分页工具栏停靠位置（工具条/左/中/右）设置缺；grep：FloatingToolbar、浮动工具栏、FloatingPaging、PagingLocation 无命中 | 建议面板：GridToolbarPlacementPanel（工具栏/分页停靠设置）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/ResultGridView.cs:9；Grid/ResultGridView.Paging.cs |
| Console.TableResult.MoveGridFloatingPaging.GridCenter | 结果网格 | B | 需新建，仓库无对应实现（已 grep：FloatingToolbar, DisableGridFloatingToolbar, FloatingPaging, 工具栏位置 无命中） | 浮动工具栏禁用/定制与分页工具栏停靠位置（工具条/左/中/右）设置缺；grep：FloatingToolbar、浮动工具栏、FloatingPaging、PagingLocation 无命中 | 建议面板：GridToolbarPlacementPanel（工具栏/分页停靠设置）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/ResultGridView.cs:9；Grid/ResultGridView.Paging.cs |
| Console.TableResult.MoveGridFloatingPaging.GridLeft | 结果网格 | B | 需新建，仓库无对应实现（已 grep：FloatingToolbar, DisableGridFloatingToolbar, FloatingPaging, 工具栏位置 无命中） | 浮动工具栏禁用/定制与分页工具栏停靠位置（工具条/左/中/右）设置缺；grep：FloatingToolbar、浮动工具栏、FloatingPaging、PagingLocation 无命中 | 建议面板：GridToolbarPlacementPanel（工具栏/分页停靠设置）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/ResultGridView.cs:9；Grid/ResultGridView.Paging.cs |
| Console.TableResult.MoveGridFloatingPaging.GridRight | 结果网格 | B | 需新建，仓库无对应实现（已 grep：FloatingToolbar, DisableGridFloatingToolbar, FloatingPaging, 工具栏位置 无命中） | 浮动工具栏禁用/定制与分页工具栏停靠位置（工具条/左/中/右）设置缺；grep：FloatingToolbar、浮动工具栏、FloatingPaging、PagingLocation 无命中 | 建议面板：GridToolbarPlacementPanel（工具栏/分页停靠设置）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/ResultGridView.cs:9；Grid/ResultGridView.Paging.cs |
| Console.TableResult.OpenLocalFileAction | 结果网格 | B | 需新建，仓库无对应实现（已 grep：LoadFile, OpenLocalFileAction, OpenWebUrlAction, 单元格文件 无命中） | 把本地文件内容或 URL 载入单元格的入口缺；grep：LoadFile、OpenLocalFile、WebUrl、OpenUrl 无命中（ShellWindow.DocumentFiles.cs:40 为打开脚本文件，非单元格载入） | 建议面板：CellFileLoader（单元格文件/URL 载入器）；目录：src/DataSurf.Desktop/Grid/；依赖：Schema/LargeObjectWindow.cs:13；Grid/CellTextWindow.cs:12 |
| Console.TableResult.OpenWebUrlAction | 结果网格 | B | 需新建，仓库无对应实现（已 grep：LoadFile, OpenLocalFileAction, OpenWebUrlAction, 单元格文件 无命中） | 把本地文件内容或 URL 载入单元格的入口缺；grep：LoadFile、OpenLocalFile、WebUrl、OpenUrl 无命中（ShellWindow.DocumentFiles.cs:40 为打开脚本文件，非单元格载入） | 建议面板：CellFileLoader（单元格文件/URL 载入器）；目录：src/DataSurf.Desktop/Grid/；依赖：Schema/LargeObjectWindow.cs:13；Grid/CellTextWindow.cs:12 |
| Console.TableResult.SetSqlExpression.NOW | 结果网格 | B | 需新建，仓库无对应实现（已 grep：SqlExpression, ExpressionMode, 表达式模式 无命中） | 单元格按 SQL 表达式求值的编辑模式、最大化编辑器内表达式开关、NOW() 快捷表达式缺；grep：SqlExpression、表达式模式 无命中 | 建议面板：SqlExpressionEditor（单元格表达式编辑模式）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Schema/TableDdl.cs:156（约束表达式模型可参照） |
| Console.TableResult.ShowDumpDialogGrid | 结果网格 | B | 需新建，仓库无对应实现（已 grep：ShowDumpDialogGrid, DumpDialog, 导出插入语句 无命中） | 网格侧独立 dump 对话框缺；部分条目 ShowDumpDialogAction 复用插入行链路，无独立导出语句对话框；grep：DumpDialog 无命中 | 建议面板：GridDumpDialog（网格 dump 对话框）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/InsertRowWindow.cs:14；Core/Sql/CopyAsSql.cs:18 |
| Console.TableResult.SkipComputedColumns | 结果网格 | B | 需新建，仓库无对应实现（已 grep：SkipComputedColumns, SkipGeneratedColumns, CsvImport, 计算列, 生成列 无命中） | 跳过计算列/生成列的策略缺；导入侧 CSV 分隔符/引号/编码选项面板缺（现有 CsvExportOptionsWindow.cs:11 仅导出）；grep：ComputedColumn、GeneratedColumn、CsvImport、导入设置 无命中 | 建议面板：ResultColumnOptionsPanel（列跳过策略）+ CsvImportOptionsWindow（导入选项）；目录：src/DataSurf.Desktop/Grid/；依赖：Schema/TableDdl.cs:54；Grid/CsvExportOptionsWindow.cs:11；Schema/ImportWindow.cs:15 |
| Console.TableResult.SkipGeneratedColumns | 结果网格 | B | 需新建，仓库无对应实现（已 grep：SkipComputedColumns, SkipGeneratedColumns, CsvImport, 计算列, 生成列 无命中） | 跳过计算列/生成列的策略缺；导入侧 CSV 分隔符/引号/编码选项面板缺（现有 CsvExportOptionsWindow.cs:11 仅导出）；grep：ComputedColumn、GeneratedColumn、CsvImport、导入设置 无命中 | 建议面板：ResultColumnOptionsPanel（列跳过策略）+ CsvImportOptionsWindow（导入选项）；目录：src/DataSurf.Desktop/Grid/；依赖：Schema/TableDdl.cs:54；Grid/CsvExportOptionsWindow.cs:11；Schema/ImportWindow.cs:15 |
| Console.TableResult.ToggleSqlExpressionMode | 结果网格 | B | 需新建，仓库无对应实现（已 grep：SqlExpression, ExpressionMode, 表达式模式 无命中） | 单元格按 SQL 表达式求值的编辑模式、最大化编辑器内表达式开关、NOW() 快捷表达式缺；grep：SqlExpression、表达式模式 无命中 | 建议面板：SqlExpressionEditor（单元格表达式编辑模式）；目录：src/DataSurf.Desktop/Grid/；依赖：Grid/CellTextWindow.cs:12；Schema/TableDdl.cs:156（约束表达式模型可参照） |
| Console.Jdbc.RoleAndWarehouseChooser | 控制台与 SQL 执行 | B | 需新建，仓库无对应实现（已 grep：RoleAndWarehouseChooser, Warehouse, OpenConsole.Any, ChooseDataSource 无命中） | 执行前角色/仓库选择器缺；'任选数据源打开控制台'选择器缺（现有 OpenConsole 仅开当前会话）；grep：Warehouse、RoleChooser、OpenConsoleAny 无命中 | 建议面板：RoleWarehouseChooserDialog（角色仓库选择）+ 控制台数据源选择分支；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/RoleManagerWindow.cs:9；Schema/RoleEditorWindow.cs:14；Shell/ConsoleActions.cs:14；Connections/ConnectDialog.cs:13 |
| Jdbc.OpenConsole.Any | 控制台与 SQL 执行 | B | 需新建，仓库无对应实现（已 grep：RoleAndWarehouseChooser, Warehouse, OpenConsole.Any, ChooseDataSource 无命中） | 执行前角色/仓库选择器缺；'任选数据源打开控制台'选择器缺（现有 OpenConsole 仅开当前会话）；grep：Warehouse、RoleChooser、OpenConsoleAny 无命中 | 建议面板：RoleWarehouseChooserDialog（角色仓库选择）+ 控制台数据源选择分支；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/RoleManagerWindow.cs:9；Schema/RoleEditorWindow.cs:14；Shell/ConsoleActions.cs:14；Connections/ConnectDialog.cs:13 |
| Database.Output.ChooseClient | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Output.ChooseClient, OpenClientInEditor, SendQueryToWorkspaceConsole, 输出客户端 无命中） | 查询结果输出到外部客户端的选择、在编辑器打开、输出页签重命名，以及把查询发到工作区控制台的转发链路缺；grep：OutputClient、ChooseClient、SendQueryToWorkspaceConsole 无命中 | 建议面板：OutputClientPanel（输出客户端选择/编辑/重命名）；目录：src/DataSurf.Desktop/Shell/；依赖：Shell/ConsoleActions.cs:14；Shell/ShellWindow.Documents.cs:454（重命名页签链路） |
| Database.Output.OpenClientInEditor | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Output.ChooseClient, OpenClientInEditor, SendQueryToWorkspaceConsole, 输出客户端 无命中） | 查询结果输出到外部客户端的选择、在编辑器打开、输出页签重命名，以及把查询发到工作区控制台的转发链路缺；grep：OutputClient、ChooseClient、SendQueryToWorkspaceConsole 无命中 | 建议面板：OutputClientPanel（输出客户端选择/编辑/重命名）；目录：src/DataSurf.Desktop/Shell/；依赖：Shell/ConsoleActions.cs:14；Shell/ShellWindow.Documents.cs:454（重命名页签链路） |
| Database.Output.RenameTab | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Output.ChooseClient, OpenClientInEditor, SendQueryToWorkspaceConsole, 输出客户端 无命中） | 查询结果输出到外部客户端的选择、在编辑器打开、输出页签重命名，以及把查询发到工作区控制台的转发链路缺；grep：OutputClient、ChooseClient、SendQueryToWorkspaceConsole 无命中 | 建议面板：OutputClientPanel（输出客户端选择/编辑/重命名）；目录：src/DataSurf.Desktop/Shell/；依赖：Shell/ConsoleActions.cs:14；Shell/ShellWindow.Documents.cs:454（重命名页签链路） |
| Database.SendQueryToWorkspaceConsole | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Output.ChooseClient, OpenClientInEditor, SendQueryToWorkspaceConsole, 输出客户端 无命中） | 查询结果输出到外部客户端的选择、在编辑器打开、输出页签重命名，以及把查询发到工作区控制台的转发链路缺；grep：OutputClient、ChooseClient、SendQueryToWorkspaceConsole 无命中 | 建议面板：OutputClientPanel（输出客户端选择/编辑/重命名）；目录：src/DataSurf.Desktop/Shell/；依赖：Shell/ConsoleActions.cs:14；Shell/ShellWindow.Documents.cs:454（重命名页签链路） |
| DatabaseView.AddDataSourceFromPath | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.AddDataSourceFromTemplate | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.AddDataSourceFromThat | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.AddDataSourceFromUrl | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.AddDataSourceHere | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.AddDriver | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.AddWorkspaceDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.Alterations.CommentOnObject | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CommentOnObject, DisableConstraints, DropForeignKey, DropPrimaryKey, 约束变更 无命中） | 对象注释写回、约束启用/禁用、外键与主键删除的 DDL 操作入口未开放；现有结构编辑器只覆盖列/键编辑，约束与注释变更缺命令与确认链路；grep：CommentOn, DisableConstraint, DropForeignKey, DropPrimaryKey 无命中 | 建议面板：ObjectAlterationPanel（对象变更操作面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/TableEditorWindow.Keys.cs:163；Schema/DropConfirmWindow.cs:8；Core/Schema/ReferencingRows.cs:15；Schema/DdlRestGuard.cs |
| DatabaseView.Alterations.DisableConstraintsAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CommentOnObject, DisableConstraints, DropForeignKey, DropPrimaryKey, 约束变更 无命中） | 对象注释写回、约束启用/禁用、外键与主键删除的 DDL 操作入口未开放；现有结构编辑器只覆盖列/键编辑，约束与注释变更缺命令与确认链路；grep：CommentOn, DisableConstraint, DropForeignKey, DropPrimaryKey 无命中 | 建议面板：ObjectAlterationPanel（对象变更操作面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/TableEditorWindow.Keys.cs:163；Schema/DropConfirmWindow.cs:8；Core/Schema/ReferencingRows.cs:15；Schema/DdlRestGuard.cs |
| DatabaseView.Alterations.DropForeignKey | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CommentOnObject, DisableConstraints, DropForeignKey, DropPrimaryKey, 约束变更 无命中） | 对象注释写回、约束启用/禁用、外键与主键删除的 DDL 操作入口未开放；现有结构编辑器只覆盖列/键编辑，约束与注释变更缺命令与确认链路；grep：CommentOn, DisableConstraint, DropForeignKey, DropPrimaryKey 无命中 | 建议面板：ObjectAlterationPanel（对象变更操作面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/TableEditorWindow.Keys.cs:163；Schema/DropConfirmWindow.cs:8；Core/Schema/ReferencingRows.cs:15；Schema/DdlRestGuard.cs |
| DatabaseView.Alterations.DropPrimaryKey | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CommentOnObject, DisableConstraints, DropForeignKey, DropPrimaryKey, 约束变更 无命中） | 对象注释写回、约束启用/禁用、外键与主键删除的 DDL 操作入口未开放；现有结构编辑器只覆盖列/键编辑，约束与注释变更缺命令与确认链路；grep：CommentOn, DisableConstraint, DropForeignKey, DropPrimaryKey 无命中 | 建议面板：ObjectAlterationPanel（对象变更操作面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/TableEditorWindow.Keys.cs:163；Schema/DropConfirmWindow.cs:8；Core/Schema/ReferencingRows.cs:15；Schema/DdlRestGuard.cs |
| DatabaseView.Alterations.EnableConstraintsAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CommentOnObject, DisableConstraints, DropForeignKey, DropPrimaryKey, 约束变更 无命中） | 对象注释写回、约束启用/禁用、外键与主键删除的 DDL 操作入口未开放；现有结构编辑器只覆盖列/键编辑，约束与注释变更缺命令与确认链路；grep：CommentOn, DisableConstraint, DropForeignKey, DropPrimaryKey 无命中 | 建议面板：ObjectAlterationPanel（对象变更操作面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/TableEditorWindow.Keys.cs:163；Schema/DropConfirmWindow.cs:8；Core/Schema/ReferencingRows.cs:15；Schema/DdlRestGuard.cs |
| DatabaseView.AssignColor | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AssignColor, SetColor, ColorTag, 对象颜色 无命中） | 数据源/对象标记色模型缺失；grep：AssignColor、对象颜色、ColorTag 无命中（现有 BookmarkLineColorizer.cs:9、SqlLineColorizer.cs:11 为编辑器行着色，非对象标记） | 建议面板：ObjectColorTagPanel（标记色选择与传播设置）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Core/Settings/UiSettings.cs |
| DatabaseView.ConfigureLayout | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.ConvertToSubqueryAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：InjectLanguage, UnInjectLanguage, ConvertToSubquery, FlipExpression, 语言注入 无命中） | SQL 之外语言（JSON/XML/XPath 等）注入与取消注入、子查询转换、表达式翻转缺命令；grep：InjectLanguage、UnInject、ConvertToSubquery、FlipExpression 无命中 | 建议面板：LanguageInjectionPanel（注入语言标记与转换操作）；目录：src/DataSurf.Desktop/Editors/；依赖：Grid/ResultGridView.ColumnMarkers.cs:17 SetColumnLanguage；Core/Schema/SchemaActions.cs:11 |
| DatabaseView.CreateDdlMapping | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateDdlMapping, LinkedDataSource, DdlMapping, 链接数据源 无命中） | DDL 映射创建、链接数据源清除映射/创建/导航均缺；grep：DdlMapping、LinkedDataSource、映射数据源 无命中 | 建议面板：LinkedDataSourcePanel（链接数据源与映射管理）；目录：src/DataSurf.Desktop/Connections/；依赖：Core/Connections/ConnectionStore.cs:10；Schema/SchemaTree.cs:27 |
| DatabaseView.CreateNewFolder | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.DataSourceCutAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.DataSourceFromModel | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.DataSourcePasteAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.Dump.Native | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Dump.Native, DumpToSqlDataSource, Restore.Native, pg_dump, 原生转储 无命中） | pg_dump / 原生备份还原链路缺：外部进程执行器、目标数据源选择与进度编排均无；grep：pg_dump、NativeDump、DumpToSqlDataSource 无命中。注意：依赖外部进程，若定位内不做可降级为 C 边界 | 建议面板：NativeDumpRestoreDialog（转储还原向导）；目录：src/DataSurf.Core/Export/ 与 src/DataSurf.Desktop/Schema/；依赖：Core/ExecutionPipeline.cs；Core/Tunneling/SshTunnel.cs；Schema/ImportWindow.cs:15 |
| DatabaseView.DumpToConfiguredSqlDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Dump.Native, DumpToSqlDataSource, Restore.Native, pg_dump, 原生转储 无命中） | pg_dump / 原生备份还原链路缺：外部进程执行器、目标数据源选择与进度编排均无；grep：pg_dump、NativeDump、DumpToSqlDataSource 无命中。注意：依赖外部进程，若定位内不做可降级为 C 边界 | 建议面板：NativeDumpRestoreDialog（转储还原向导）；目录：src/DataSurf.Core/Export/ 与 src/DataSurf.Desktop/Schema/；依赖：Core/ExecutionPipeline.cs；Core/Tunneling/SshTunnel.cs；Schema/ImportWindow.cs:15 |
| DatabaseView.DumpToSqlDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Dump.Native, DumpToSqlDataSource, Restore.Native, pg_dump, 原生转储 无命中） | pg_dump / 原生备份还原链路缺：外部进程执行器、目标数据源选择与进度编排均无；grep：pg_dump、NativeDump、DumpToSqlDataSource 无命中。注意：依赖外部进程，若定位内不做可降级为 C 边界 | 建议面板：NativeDumpRestoreDialog（转储还原向导）；目录：src/DataSurf.Core/Export/ 与 src/DataSurf.Desktop/Schema/；依赖：Core/ExecutionPipeline.cs；Core/Tunneling/SshTunnel.cs；Schema/ImportWindow.cs:15 |
| DatabaseView.EditExternalDataAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：EditExternalDataAction, ExternalData, 外部数据 无命中） | 外部数据（文件/外部源）就地编辑动作缺；grep：ExternalData、EditExternalData 无命中 | 建议面板：ExternalDataEditor（外部数据编辑入口）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Import/DataImporter.cs；Schema/ImportWindow.cs:15 |
| DatabaseView.EmptyState.CreateDataSource.CreateMSSqlDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateMSSqlDataSource, CreatePostgresDataSource, DemoDataSource, 演示库, EmptyState 无命中） | 空状态缺一键新建 MSSQL/Postgres 入口与内置 MySQL/Postgres/SQLite 演示库；grep：EmptyState、DemoDataSource、演示库 无命中 | 建议面板：EmptyStateDataSourceLinks（空状态一键入口）+ DemoSeeder（演示库装配）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Providers/Sqlite/SqliteProviderFactory.cs；Providers/Postgres/PostgresProviderFactory.cs |
| DatabaseView.EmptyState.CreateDataSource.CreatePostgresDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateMSSqlDataSource, CreatePostgresDataSource, DemoDataSource, 演示库, EmptyState 无命中） | 空状态缺一键新建 MSSQL/Postgres 入口与内置 MySQL/Postgres/SQLite 演示库；grep：EmptyState、DemoDataSource、演示库 无命中 | 建议面板：EmptyStateDataSourceLinks（空状态一键入口）+ DemoSeeder（演示库装配）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Providers/Sqlite/SqliteProviderFactory.cs；Providers/Postgres/PostgresProviderFactory.cs |
| DatabaseView.EmptyState.CreateMySqlDemoDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateMSSqlDataSource, CreatePostgresDataSource, DemoDataSource, 演示库, EmptyState 无命中） | 空状态缺一键新建 MSSQL/Postgres 入口与内置 MySQL/Postgres/SQLite 演示库；grep：EmptyState、DemoDataSource、演示库 无命中 | 建议面板：EmptyStateDataSourceLinks（空状态一键入口）+ DemoSeeder（演示库装配）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Providers/Sqlite/SqliteProviderFactory.cs；Providers/Postgres/PostgresProviderFactory.cs |
| DatabaseView.EmptyState.CreatePostgresDemoDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateMSSqlDataSource, CreatePostgresDataSource, DemoDataSource, 演示库, EmptyState 无命中） | 空状态缺一键新建 MSSQL/Postgres 入口与内置 MySQL/Postgres/SQLite 演示库；grep：EmptyState、DemoDataSource、演示库 无命中 | 建议面板：EmptyStateDataSourceLinks（空状态一键入口）+ DemoSeeder（演示库装配）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Providers/Sqlite/SqliteProviderFactory.cs；Providers/Postgres/PostgresProviderFactory.cs |
| DatabaseView.EmptyState.CreateSqliteDemoDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateMSSqlDataSource, CreatePostgresDataSource, DemoDataSource, 演示库, EmptyState 无命中） | 空状态缺一键新建 MSSQL/Postgres 入口与内置 MySQL/Postgres/SQLite 演示库；grep：EmptyState、DemoDataSource、演示库 无命中 | 建议面板：EmptyStateDataSourceLinks（空状态一键入口）+ DemoSeeder（演示库装配）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Providers/Sqlite/SqliteProviderFactory.cs；Providers/Postgres/PostgresProviderFactory.cs |
| DatabaseView.FlipExpressionAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：InjectLanguage, UnInjectLanguage, ConvertToSubquery, FlipExpression, 语言注入 无命中） | SQL 之外语言（JSON/XML/XPath 等）注入与取消注入、子查询转换、表达式翻转缺命令；grep：InjectLanguage、UnInject、ConvertToSubquery、FlipExpression 无命中 | 建议面板：LanguageInjectionPanel（注入语言标记与转换操作）；目录：src/DataSurf.Desktop/Editors/；依赖：Grid/ResultGridView.ColumnMarkers.cs:17 SetColumnLanguage；Core/Schema/SchemaActions.cs:11 |
| DatabaseView.ForceLoadModel | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载 无命中） | 内省级别（自动/继承/1/2/3 级）模型与强制重载、遗忘模型命令缺失；grep：IntrospectionLevel、内省级别、ForceLoad、ForgetModel 无命中 | 建议面板：IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 |
| DatabaseView.ForestNodeMoveToTheTopLevelAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.ForestNodeShiftDownAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.ForestNodeShiftLeftAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.ForestNodeShiftRightAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.ForestNodeShiftUpAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.ForgetModelAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载 无命中） | 内省级别（自动/继承/1/2/3 级）模型与强制重载、遗忘模型命令缺失；grep：IntrospectionLevel、内省级别、ForceLoad、ForgetModel 无命中 | 建议面板：IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 |
| DatabaseView.GoToScriptsDirectory | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ScriptsDirectory, 脚本目录, AggregatorsScript, ExtractorsScript 无命中） | 聚合器/提取器/通用脚本所在目录的定位入口缺；grep：ScriptsDirectory、脚本目录、ExtractorsScript 无命中 | 建议面板：ScriptDirectoryNavigator（脚本目录定位服务）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/HistoryPanel.cs:11；Core/Actions/CustomActionStore.cs:18 |
| DatabaseView.ImportDataSources | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.ImportFromSql | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.ImportNew | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.InjectLanguage | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：InjectLanguage, UnInjectLanguage, ConvertToSubquery, FlipExpression, 语言注入 无命中） | SQL 之外语言（JSON/XML/XPath 等）注入与取消注入、子查询转换、表达式翻转缺命令；grep：InjectLanguage、UnInject、ConvertToSubquery、FlipExpression 无命中 | 建议面板：LanguageInjectionPanel（注入语言标记与转换操作）；目录：src/DataSurf.Desktop/Editors/；依赖：Grid/ResultGridView.ColumnMarkers.cs:17 SetColumnLanguage；Core/Schema/SchemaActions.cs:11 |
| DatabaseView.LayoutSqlDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导 无命中） | 连接对话框只落既有 Provider 配置；按路径/模板/URL/当前位置新建、驱动下载登记、工作区数据源、从模型生成、数据源批量导入与剪切粘贴均缺；grep：AddDataSource, AddDriver, ImportDataSources, DriverRegistry 无命中 | 建议面板：DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型）；目录：src/DataSurf.Desktop/Connections/；依赖：Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 |
| DatabaseView.LinkedDataSource.ClearMapping | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateDdlMapping, LinkedDataSource, DdlMapping, 链接数据源 无命中） | DDL 映射创建、链接数据源清除映射/创建/导航均缺；grep：DdlMapping、LinkedDataSource、映射数据源 无命中 | 建议面板：LinkedDataSourcePanel（链接数据源与映射管理）；目录：src/DataSurf.Desktop/Connections/；依赖：Core/Connections/ConnectionStore.cs:10；Schema/SchemaTree.cs:27 |
| DatabaseView.LinkedDataSource.CreateDataSource | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateDdlMapping, LinkedDataSource, DdlMapping, 链接数据源 无命中） | DDL 映射创建、链接数据源清除映射/创建/导航均缺；grep：DdlMapping、LinkedDataSource、映射数据源 无命中 | 建议面板：LinkedDataSourcePanel（链接数据源与映射管理）；目录：src/DataSurf.Desktop/Connections/；依赖：Core/Connections/ConnectionStore.cs:10；Schema/SchemaTree.cs:27 |
| DatabaseView.LinkedDataSource.Navigate | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateDdlMapping, LinkedDataSource, DdlMapping, 链接数据源 无命中） | DDL 映射创建、链接数据源清除映射/创建/导航均缺；grep：DdlMapping、LinkedDataSource、映射数据源 无命中 | 建议面板：LinkedDataSourcePanel（链接数据源与映射管理）；目录：src/DataSurf.Desktop/Connections/；依赖：Core/Connections/ConnectionStore.cs:10；Schema/SchemaTree.cs:27 |
| DatabaseView.MoveToGroup | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹 无命中） | 树内文件夹新建、移入分组、节点层级左右/上下移动与顶层归位均无模型；grep：CreateFolder、MoveToGroup、ForestNode、树分组 无命中 | 建议面板：TreeGroupingPanel（树分组与节点排序面板）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs |
| DatabaseView.OpenSqlDialects | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| DatabaseView.OpenSqlResolutionScopes | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| DatabaseView.Restore.Native | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：Dump.Native, DumpToSqlDataSource, Restore.Native, pg_dump, 原生转储 无命中） | pg_dump / 原生备份还原链路缺：外部进程执行器、目标数据源选择与进度编排均无；grep：pg_dump、NativeDump、DumpToSqlDataSource 无命中。注意：依赖外部进程，若定位内不做可降级为 C 边界 | 建议面板：NativeDumpRestoreDialog（转储还原向导）；目录：src/DataSurf.Core/Export/ 与 src/DataSurf.Desktop/Schema/；依赖：Core/ExecutionPipeline.cs；Core/Tunneling/SshTunnel.cs；Schema/ImportWindow.cs:15 |
| DatabaseView.SetAutoIntrospectionLevelAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载 无命中） | 内省级别（自动/继承/1/2/3 级）模型与强制重载、遗忘模型命令缺失；grep：IntrospectionLevel、内省级别、ForceLoad、ForgetModel 无命中 | 建议面板：IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 |
| DatabaseView.SetColor.Propagate | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AssignColor, SetColor, ColorTag, 对象颜色 无命中） | 数据源/对象标记色模型缺失；grep：AssignColor、对象颜色、ColorTag 无命中（现有 BookmarkLineColorizer.cs:9、SqlLineColorizer.cs:11 为编辑器行着色，非对象标记） | 建议面板：ObjectColorTagPanel（标记色选择与传播设置）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Core/Settings/UiSettings.cs |
| DatabaseView.SetColor.Settings | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AssignColor, SetColor, ColorTag, 对象颜色 无命中） | 数据源/对象标记色模型缺失；grep：AssignColor、对象颜色、ColorTag 无命中（现有 BookmarkLineColorizer.cs:9、SqlLineColorizer.cs:11 为编辑器行着色，非对象标记） | 建议面板：ObjectColorTagPanel（标记色选择与传播设置）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Core/Settings/UiSettings.cs |
| DatabaseView.SetColor.Share | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：AssignColor, SetColor, ColorTag, 对象颜色 无命中） | 数据源/对象标记色模型缺失；grep：AssignColor、对象颜色、ColorTag 无命中（现有 BookmarkLineColorizer.cs:9、SqlLineColorizer.cs:11 为编辑器行着色，非对象标记） | 建议面板：ObjectColorTagPanel（标记色选择与传播设置）；目录：src/DataSurf.Desktop/Schema/；依赖：Schema/SchemaTree.cs:27；Core/Settings/UiSettings.cs |
| DatabaseView.SetInheritedIntrospectionLevelAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载 无命中） | 内省级别（自动/继承/1/2/3 级）模型与强制重载、遗忘模型命令缺失；grep：IntrospectionLevel、内省级别、ForceLoad、ForgetModel 无命中 | 建议面板：IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 |
| DatabaseView.SetIntrospectionLevel1Action | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载 无命中） | 内省级别（自动/继承/1/2/3 级）模型与强制重载、遗忘模型命令缺失；grep：IntrospectionLevel、内省级别、ForceLoad、ForgetModel 无命中 | 建议面板：IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 |
| DatabaseView.SetIntrospectionLevel2Action | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载 无命中） | 内省级别（自动/继承/1/2/3 级）模型与强制重载、遗忘模型命令缺失；grep：IntrospectionLevel、内省级别、ForceLoad、ForgetModel 无命中 | 建议面板：IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 |
| DatabaseView.SetIntrospectionLevel3Action | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载 无命中） | 内省级别（自动/继承/1/2/3 级）模型与强制重载、遗忘模型命令缺失；grep：IntrospectionLevel、内省级别、ForceLoad、ForgetModel 无命中 | 建议面板：IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 |
| DatabaseView.Tools.RevertChanges | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ShowChanges, SubmitChanges, RevertChanges, DataSource.History, 变更集 无命中） | 结构变更集的显示/提交/撤销未建；数据源历史清除与缺失/已删对象还原缺链路；grep：SubmitChanges、RevertChanges、变更集、DataSourceHistory 无命中。现有 AuditPanel 只列写操作留痕，不支持变更集回放 | 建议面板：ChangesetPanel（变更集查看提交）+ DataSourceHistoryPanel（数据源历史还原）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/AuditPanel.cs:12（仅追加留痕）；Core/History/FileHistoryStore.cs；Core/History/QueryHistoryStore.cs |
| DatabaseView.Tools.ShowChanges | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ShowChanges, SubmitChanges, RevertChanges, DataSource.History, 变更集 无命中） | 结构变更集的显示/提交/撤销未建；数据源历史清除与缺失/已删对象还原缺链路；grep：SubmitChanges、RevertChanges、变更集、DataSourceHistory 无命中。现有 AuditPanel 只列写操作留痕，不支持变更集回放 | 建议面板：ChangesetPanel（变更集查看提交）+ DataSourceHistoryPanel（数据源历史还原）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/AuditPanel.cs:12（仅追加留痕）；Core/History/FileHistoryStore.cs；Core/History/QueryHistoryStore.cs |
| DatabaseView.Tools.SubmitChanges | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ShowChanges, SubmitChanges, RevertChanges, DataSource.History, 变更集 无命中） | 结构变更集的显示/提交/撤销未建；数据源历史清除与缺失/已删对象还原缺链路；grep：SubmitChanges、RevertChanges、变更集、DataSourceHistory 无命中。现有 AuditPanel 只列写操作留痕，不支持变更集回放 | 建议面板：ChangesetPanel（变更集查看提交）+ DataSourceHistoryPanel（数据源历史还原）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/AuditPanel.cs:12（仅追加留痕）；Core/History/FileHistoryStore.cs；Core/History/QueryHistoryStore.cs |
| DatabaseView.UnInjectLanguage | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：InjectLanguage, UnInjectLanguage, ConvertToSubquery, FlipExpression, 语言注入 无命中） | SQL 之外语言（JSON/XML/XPath 等）注入与取消注入、子查询转换、表达式翻转缺命令；grep：InjectLanguage、UnInject、ConvertToSubquery、FlipExpression 无命中 | 建议面板：LanguageInjectionPanel（注入语言标记与转换操作）；目录：src/DataSurf.Desktop/Editors/；依赖：Grid/ResultGridView.ColumnMarkers.cs:17 SetColumnLanguage；Core/Schema/SchemaActions.cs:11 |
| DataSource.History.Clear | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ShowChanges, SubmitChanges, RevertChanges, DataSource.History, 变更集 无命中） | 结构变更集的显示/提交/撤销未建；数据源历史清除与缺失/已删对象还原缺链路；grep：SubmitChanges、RevertChanges、变更集、DataSourceHistory 无命中。现有 AuditPanel 只列写操作留痕，不支持变更集回放 | 建议面板：ChangesetPanel（变更集查看提交）+ DataSourceHistoryPanel（数据源历史还原）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/AuditPanel.cs:12（仅追加留痕）；Core/History/FileHistoryStore.cs；Core/History/QueryHistoryStore.cs |
| DataSource.History.Restore.Missing | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ShowChanges, SubmitChanges, RevertChanges, DataSource.History, 变更集 无命中） | 结构变更集的显示/提交/撤销未建；数据源历史清除与缺失/已删对象还原缺链路；grep：SubmitChanges、RevertChanges、变更集、DataSourceHistory 无命中。现有 AuditPanel 只列写操作留痕，不支持变更集回放 | 建议面板：ChangesetPanel（变更集查看提交）+ DataSourceHistoryPanel（数据源历史还原）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/AuditPanel.cs:12（仅追加留痕）；Core/History/FileHistoryStore.cs；Core/History/QueryHistoryStore.cs |
| DataSource.History.Restore.Removed | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ShowChanges, SubmitChanges, RevertChanges, DataSource.History, 变更集 无命中） | 结构变更集的显示/提交/撤销未建；数据源历史清除与缺失/已删对象还原缺链路；grep：SubmitChanges、RevertChanges、变更集、DataSourceHistory 无命中。现有 AuditPanel 只列写操作留痕，不支持变更集回放 | 建议面板：ChangesetPanel（变更集查看提交）+ DataSourceHistoryPanel（数据源历史还原）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/AuditPanel.cs:12（仅追加留痕）；Core/History/FileHistoryStore.cs；Core/History/QueryHistoryStore.cs |
| sql.ChangeDialect | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| Sql.EditParameter | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| sql.ExtractFunctionAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| sql.ExtractNamedQueryAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| sql.IntroduceAliasAction | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| table.structure.editor.revert | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| table.structure.editor.update | 数据库结构浏览 | B | 需新建，仓库无对应实现（已 grep：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构 无命中） | 连接级方言切换、例程参数声明编辑、提取函数/命名查询/引入别名等 SQL 重构命令缺；结构编辑器放弃草稿与独立更新入口未注册；grep：ChangeDialect、EditParameter、ExtractFunction、IntroduceAlias 无命中 | 建议面板：SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路；目录：src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/；依赖：Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 |
| ActivateFavoritesToolWindow | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ActivateFavoritesToolWindow, Favorites, 收藏夹 无命中） | 收藏对象工具窗缺；现有书签列表只覆盖文档/行书签，对象收藏分组无载体；grep：Favorites、收藏夹 无命中 | 建议面板：FavoritesToolWindow（收藏对象面板）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/BookmarksListView.cs:39；Schema/SchemaTree.cs:27 |
| ActivateHierarchyToolWindow | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| BookmarksView.ChooseType | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：BookmarksView, BookmarkType, 书签分组, 书签类型 无命中） | 书签类型选择/默认分组/类型删除/类型重写模型未落地；BookmarksListView.cs:37 注释明确'分组/类型管理模型暂未落地，类型子动作不在此窗内提供'；grep：BookmarksView.ChooseType、BookmarkType 无命中 | 建议面板：BookmarkTypeManagerPanel（书签类型与分组管理）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/BookmarksListView.cs:39；Workspace/BookmarkViewOptions.cs:16 |
| BookmarksView.DefaultGroup | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：BookmarksView, BookmarkType, 书签分组, 书签类型 无命中） | 书签类型选择/默认分组/类型删除/类型重写模型未落地；BookmarksListView.cs:37 注释明确'分组/类型管理模型暂未落地，类型子动作不在此窗内提供'；grep：BookmarksView.ChooseType、BookmarkType 无命中 | 建议面板：BookmarkTypeManagerPanel（书签类型与分组管理）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/BookmarksListView.cs:39；Workspace/BookmarkViewOptions.cs:16 |
| BookmarksView.DeleteType | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：BookmarksView, BookmarkType, 书签分组, 书签类型 无命中） | 书签类型选择/默认分组/类型删除/类型重写模型未落地；BookmarksListView.cs:37 注释明确'分组/类型管理模型暂未落地，类型子动作不在此窗内提供'；grep：BookmarksView.ChooseType、BookmarkType 无命中 | 建议面板：BookmarkTypeManagerPanel（书签类型与分组管理）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/BookmarksListView.cs:39；Workspace/BookmarkViewOptions.cs:16 |
| BookmarksView.RewriteBookmarkType | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：BookmarksView, BookmarkType, 书签分组, 书签类型 无命中） | 书签类型选择/默认分组/类型删除/类型重写模型未落地；BookmarksListView.cs:37 注释明确'分组/类型管理模型暂未落地，类型子动作不在此窗内提供'；grep：BookmarksView.ChooseType、BookmarkType 无命中 | 建议面板：BookmarkTypeManagerPanel（书签类型与分组管理）；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/BookmarksListView.cs:39；Workspace/BookmarkViewOptions.cs:16 |
| CallHierarchy | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| CallHierarchy.BaseOnThisMethod | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| GotoNextError | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：GotoNextError, GotoPreviousError, 问题导航 无命中） | 编辑器内诊断问题的下一条/上一条跳转命令缺；现有诊断覆盖层只标注不提供问题列表导航；grep：GotoNextError、GotoPreviousError、问题导航 无命中 | 建议面板：ProblemNavigationCommands（诊断问题前后跳转）；目录：src/DataSurf.Desktop/Shell/；依赖：Sql.Structure/SqlDiagnostics.cs:37；Editors/SqlDiagnosticOverlay.cs |
| GotoPreviousError | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：GotoNextError, GotoPreviousError, 问题导航 无命中） | 编辑器内诊断问题的下一条/上一条跳转命令缺；现有诊断覆盖层只标注不提供问题列表导航；grep：GotoNextError、GotoPreviousError、问题导航 无命中 | 建议面板：ProblemNavigationCommands（诊断问题前后跳转）；目录：src/DataSurf.Desktop/Shell/；依赖：Sql.Structure/SqlDiagnostics.cs:37；Editors/SqlDiagnosticOverlay.cs |
| HighlightUsagesInFile | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文 无命中） | 按注释/字符串字面量/全量等上下文范围过滤搜索的模型缺；编辑器内用法高亮回写链路缺；grep：SearchContext、ExceptComments、InStringLiterals、HighlightUsages 无命中 | 建议面板：SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 |
| MethodHierarchy | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| MethodHierarchy.BaseOnThisMethod | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| ProjectView.AbbreviatePackageNames | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.AutoscrollFromSource | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.AutoscrollToSource | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.CompactDirectories | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.CustomizeTrees | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.FileNesting | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.FlattenModules | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.FlattenPackages | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.FoldersAlwaysOnTop | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.HideEmptyMiddlePackages | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.ManualOrder | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.OpenDirectoriesWithSingleClick | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.OpenInPreviewTab | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.ShowExcludedFiles | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.ShowLibraryContents | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.ShowMembers | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.ShowModules | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.ShowScratchesAndConsoles | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.ShowVisibilityIcons | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.SortByName | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.SortByTimeAscending | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.SortByTimeDescending | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectView.SortByType | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectViewEditSource | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| ProjectViewExpandAll | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：ProjectView, Scratches, FileNesting, 工程目录, 文件树 无命中） | 工程目录视图整体缺失：包/目录折叠、成员可见性、排除文件、库内容、划痕与控制台、排序与手动序、预览页签等树选项均无载体；grep：ProjectView、文件树、工程目录 无命中 | 建议面板：ProjectViewToolWindow（工程目录树面板）；目录：src/DataSurf.Desktop/Shell/；依赖：Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 |
| SearchContext.Anywhere | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文 无命中） | 按注释/字符串字面量/全量等上下文范围过滤搜索的模型缺；编辑器内用法高亮回写链路缺；grep：SearchContext、ExceptComments、InStringLiterals、HighlightUsages 无命中 | 建议面板：SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 |
| SearchContext.ExceptComments | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文 无命中） | 按注释/字符串字面量/全量等上下文范围过滤搜索的模型缺；编辑器内用法高亮回写链路缺；grep：SearchContext、ExceptComments、InStringLiterals、HighlightUsages 无命中 | 建议面板：SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 |
| SearchContext.ExceptCommentsAndStringLiterals | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文 无命中） | 按注释/字符串字面量/全量等上下文范围过滤搜索的模型缺；编辑器内用法高亮回写链路缺；grep：SearchContext、ExceptComments、InStringLiterals、HighlightUsages 无命中 | 建议面板：SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 |
| SearchContext.ExceptStringLiterals | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文 无命中） | 按注释/字符串字面量/全量等上下文范围过滤搜索的模型缺；编辑器内用法高亮回写链路缺；grep：SearchContext、ExceptComments、InStringLiterals、HighlightUsages 无命中 | 建议面板：SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 |
| SearchContext.InComments | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文 无命中） | 按注释/字符串字面量/全量等上下文范围过滤搜索的模型缺；编辑器内用法高亮回写链路缺；grep：SearchContext、ExceptComments、InStringLiterals、HighlightUsages 无命中 | 建议面板：SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 |
| SearchContext.InStringLiterals | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文 无命中） | 按注释/字符串字面量/全量等上下文范围过滤搜索的模型缺；编辑器内用法高亮回写链路缺；grep：SearchContext、ExceptComments、InStringLiterals、HighlightUsages 无命中 | 建议面板：SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写；目录：src/DataSurf.Desktop/Workspace/；依赖：Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 |
| ShowUsages | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| SwitcherBackwardFallback | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherFallback | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherForwardFallback | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherIterateItemsFallback | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherNextProblem | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherNextProblemFallback | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherPreviousProblem | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherPreviousProblemFallback | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| SwitcherRecentEditedChangedToggleCheckBoxFallback | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退 无命中） | 切换器关闭后经最近文档回退遍历、条目迭代、问题项前后切换与'最近编辑/已改'筛选的回退命令集缺；现有 SwitcherOverlay 只处理浮层内移动；grep：SwitcherFallback、IterateItemsFallback、ProblemFallback 无命中 | 建议面板：SwitcherFallbackCommands（切换器回退遍历命令集）；目录：src/DataSurf.Desktop/Shell/；依赖：Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 |
| TypeHierarchy | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| TypeHierarchy.Class | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| TypeHierarchy.Subtypes | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| TypeHierarchy.Supertypes | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| TypeHierarchyBase.BaseOnThisType | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图 无命中） | 类型/方法/调用层次弹窗未落地；grep：Hierarchy、层次、继承树、调用层次 无命中。现有依赖弹窗 DefinitionDependencyPopup 为只读引用列表，非层次展开树 | 建议面板：HierarchyViewWindow（层次弹窗）；目录：src/DataSurf.Desktop/Schema/；依赖：Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 |
| UsageFiltering.Comments | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageFiltering.GeneratedCode | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageFiltering.Imports | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageFiltering.ReadAccess | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageFiltering.WriteAccess | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.Directory | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.DirectoryStructure | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.FileStructure | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.FlattenModules | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.Module | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.Scope | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.ShortFilePath | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageGrouping.UsageType | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageView.Exclude | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageView.Include | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageView.Remove | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageView.Rerun | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |
| UsageView.ShowRecentFindUsages | 搜索与导航 | B | 需新建，仓库无对应实现（已 grep：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图 无命中） | 缺跨对象用法聚合面板：分组（目录/模块/类型/作用域）、过滤（读写/导入/生成码/注释）、重跑与包含排除操作均无载体；现有仅文件内匹配（OccurrenceListWindow.cs:8）与单行外键引用弹窗（ReferencingWindow.cs:16） | 建议面板：UsageViewWindow（用法结果工具窗）；目录：src/DataSurf.Desktop/Workspace/；依赖：Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 |

### 2.3 C 类：平台能力缺失 / 边界冲突（45 条）

| action id | 模块 | 类别 | 现有证据 | 缺口说明 | 建议落点 |
| --- | --- | --- | --- | --- | --- |
| Console.Jdbc.Debug | 控制台与 SQL 执行 | C | — | 调试器会话与断点链；DataSurf 定位不含调试器与运行配置 | 不做：平台能力缺失 |
| Console.Toggle.Notebook.Mode | 控制台与 SQL 执行 | C | — | 笔记本单元编辑范式；DataSurf 以查询页签为中心，无笔记本单元模型 | 不做：边界冲突 |
| Console.Transaction.Debug.LogTxState | 控制台与 SQL 执行 | C | — | 事务调试状态日志；属调试器诊断链，无调试会话载体 | 不做：平台能力缺失 |
| DatabaseView.AddSrcToFiles | 数据库结构浏览 | C | — | IDE 源文件归集；产品内没有工程源文件树模型 | 不做：平台能力缺失 |
| DatabaseView.ClearSrcStorage | 数据库结构浏览 | C | — | IDE 源存储清理；同上，无源文件存储层 | 不做：平台能力缺失 |
| DatabaseView.DebugRemoteProcess | 数据库结构浏览 | C | — | 调试器附加远程进程；需调试后端进程附着协议 | 不做：平台能力缺失 |
| DatabaseView.DebugRoutine | 数据库结构浏览 | C | — | 例程调试；需调试器会话与断点支持 | 不做：平台能力缺失 |
| DatabaseView.Diagnostic.Node | 数据库结构浏览 | C | — | 开发期树节点诊断；无用户界面载体，属平台内部调试钩子 | 不做：平台能力缺失 |
| DatabaseView.Diagnostic.Recorder | 数据库结构浏览 | C | — | 诊断录制器；平台内部录制回放，无对应产品界面 | 不做：平台能力缺失 |
| DatabaseView.Diagnostic.TweakTheTree | 数据库结构浏览 | C | — | 树调试调参；平台内部视图调试能力 | 不做：平台能力缺失 |
| DatabaseView.Diagnostics.DiagnosticRefresh | 数据库结构浏览 | C | — | 内省诊断刷新；现有 DiagnosticsWindow.cs:12 仅导出诊断包，树内省诊断链未建 | 不做：平台能力缺失 |
| DatabaseView.Diagnostics.DropDetailsLevel | 数据库结构浏览 | C | — | 诊断详情级别卸载；平台内部诊断模型 | 不做：平台能力缺失 |
| DatabaseView.Diagnostics.DumpJdbcColumnMetadata | 数据库结构浏览 | C | — | JDBC 列元数据 dump；平台内部调试输出 | 不做：平台能力缺失 |
| DatabaseView.Diagnostics.DumpModel | 数据库结构浏览 | C | — | 模型 dump；平台内部调试输出 | 不做：平台能力缺失 |
| DatabaseView.Diagnostics.JdbcLog | 数据库结构浏览 | C | — | JDBC 日志窗；平台内部诊断日志流 | 不做：平台能力缺失 |
| DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic | 数据库结构浏览 | C | — | 内省诊断准备；平台内部诊断钩子 | 不做：平台能力缺失 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin | 数据库结构浏览 | C | — | AWS 数据源插件链；本机无对应插件与凭证编排，属云厂商集成边界 | 不做：边界冲突 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin | 数据库结构浏览 | C | — | Azure 数据源插件链；同上 | 不做：边界冲突 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin | 数据库结构浏览 | C | — | GCP 数据源插件链；同上 | 不做：边界冲突 |
| DatabaseView.OpenDataSourcesXml | 数据库结构浏览 | C | — | 数据源 XML 配置文件；DataSurf 连接持久化走 Core/Connections/ConnectionStore.cs:10（JSON），无 XML 配置层 | 不做：平台能力缺失 |
| DatabaseView.ShowScriptDiagnosticTool | 数据库结构浏览 | C | — | 脚本诊断工具窗；平台内部调试工具 | 不做：平台能力缺失 |
| ActivateAIAssistantToolWindow | 搜索与导航 | C | — | AI 助手会话面板；台账第 0 节明确 AI 会话不做 | 不做：边界冲突 |
| ActivateCommitToolWindow | 搜索与导航 | C | — | VCS 提交工具窗；版本控制不在产品定位内 | 不做：边界冲突 |
| ActivateDebugToolWindow | 搜索与导航 | C | — | 调试器工具窗；无调试会话模型 | 不做：平台能力缺失 |
| ActivateNuGetToolWindow | 搜索与导航 | C | — | 外部包管理器工具窗；属外部系统集成，不在数据库工具域 | 不做：平台能力缺失 |
| ActivateTerminalToolWindow | 搜索与导航 | C | — | 终端会话；终端仿真层不在产品内（台账第 0 节边界） | 不做：平台能力缺失 |
| ActivateUnitTestsToolWindow | 搜索与导航 | C | — | 测试运行器工具窗；产品定位不含测试执行 | 不做：平台能力缺失 |
| ActivateVersionControlToolWindow | 搜索与导航 | C | — | VCS 工具窗；版本控制不在产品定位内 | 不做：边界冲突 |
| AssociateWithFileType | 搜索与导航 | C | — | 文件类型关联注册层；DataSurf 无 IDE 文件类型注册表与图标映射 | 不做：平台能力缺失 |
| BackendBeControlsDSLShowCase | 搜索与导航 | C | — | 平台内部 DSL 演示窗；非产品功能 | 不做：平台能力缺失 |
| ConvertSchemaAction | 搜索与导航 | C | — | 按文件类型转换；属 IDE 文件类型层动作 | 不做：平台能力缺失 |
| ExtractInterface | 搜索与导航 | C | — | 语言级源码重构（提取接口）；DataSurf 无源码重构模型，目标语言对象不存在 | 不做：边界冲突 |
| ExtractSuperclass | 搜索与导航 | C | — | 语言级重构（提取父类）；同上 | 不做：边界冲突 |
| ForwardPortAction | 搜索与导航 | C | — | 外部发布/转发端口；属外部系统与浏览器导航链 | 不做：平台能力缺失 |
| ForwardPortAndNavigateInBrowser | 搜索与导航 | C | — | 同上，含浏览器跳转 | 不做：平台能力缺失 |
| GotoSuperMethod | 搜索与导航 | C | — | 语言级上跳父类方法；同上，无继承层次模型 | 不做：边界冲突 |
| IntroduceParameter | 搜索与导航 | C | — | 语言级重构（引入参数）；同上 | 不做：边界冲突 |
| IntroduceParameterObject | 搜索与导航 | C | — | 语言级重构（引入参数对象）；同上 | 不做：边界冲突 |
| MemberPushDown | 搜索与导航 | C | — | 语言级重构（成员下推）；同上 | 不做：边界冲突 |
| MembersPullUp | 搜索与导航 | C | — | 语言级重构（成员上拉）；同上 | 不做：边界冲突 |
| NavigateInBrowser | 搜索与导航 | C | — | 系统浏览器跳转动作；平台通用导航，不在数据库工具域 | 不做：平台能力缺失 |
| OverrideFileTypeAction | 搜索与导航 | C | — | 覆盖文件类型；同上，缺文件类型注册模型 | 不做：平台能力缺失 |
| OverrideMethods | 搜索与导航 | C | — | 语言级重构（重写方法）；同上 | 不做：边界冲突 |
| ReverteOverrideFileTypeAction | 搜索与导航 | C | — | 还原文件类型覆盖；同上 | 不做：平台能力缺失 |
| ScopeView.EditScopes | 搜索与导航 | C | — | IDE 命名范围（Scope）定义模型；DataSurf 搜索无范围实体层 | 不做：平台能力缺失 |

## 3. B 类批次汇总

按'需要的面板 / 模型'把 180 条 B 类聚合成候选批次；'高性价比'指一个新面板可一次覆盖 20 条以上。

| 批次 | 标题 | 建议面板 | 目录 | 依赖现有类 | 条数 | 高性价比(≥20) |
| --- | --- | --- | --- | --- | ---: | --- |
| B-PROJECTVIEW | 工程目录 / 文件树视图 | ProjectViewToolWindow（工程目录树面板） | src/DataSurf.Desktop/Shell/ | Schema/SchemaTree.cs:27（树节点与加载链路可复用）；Workspace/NavigationHistory.cs:13 | 25 | 是 |
| B-USAGE | 用法聚合视图（跨对象/跨文件用法） | UsageViewWindow（用法结果工具窗） | src/DataSurf.Desktop/Workspace/ | Core/Schema/SchemaUsage.cs:8；Core/Schema/ReferencingRows.cs:15；Workspace/OccurrenceFinder.cs:4；Schema/ObjectSearchWindow.cs:14 | 19 | — |
| B-DS-WIZARD | 数据源 / 驱动向导与批量导入 | DataSourceWizardDialog（数据源向导）+ DriverRegistry（驱动登记模型） | src/DataSurf.Desktop/Connections/ | Connections/ConnectDialog.cs:13；Core/Connections/ConnectionStore.cs:10；Connections/ConfigPackWindow.cs:16 | 14 | — |
| B-HIERARCHY | 层次视图（类型 / 方法 / 调用层次） | HierarchyViewWindow（层次弹窗） | src/DataSurf.Desktop/Schema/ | Core/Schema/SchemaDependencies.cs:6；Schema/DefinitionDependencyPopup.cs:7；Core/Schema/SchemaUsage.cs:8 | 10 | — |
| B-SWITCHER | 切换器回退遍历与问题项切换 | SwitcherFallbackCommands（切换器回退遍历命令集） | src/DataSurf.Desktop/Shell/ | Workspace/SwitcherOverlay.cs:16；Shell/ShellWindow.Switcher.cs:9；Sql.Structure/SqlDiagnostics.cs:37 | 9 | — |
| B-DIALECT-PARAM | 方言 / 参数 / SQL 重构入口与结构编辑器回退 | SqlRefactorPanel（SQL 重构命令集）+ 结构编辑器回退链路 | src/DataSurf.Desktop/Editors/ 与 src/DataSurf.Desktop/Schema/ | Abstractions/IDbSession.cs:13 Dialect；Editors/ParameterDialog.cs:12；Schema/TableEditorWindow.Submit.cs:105 | 9 | — |
| B-TREE-GROUP | 树布局 / 文件夹分组 / 节点移动 | TreeGroupingPanel（树分组与节点排序面板） | src/DataSurf.Desktop/Schema/ | Schema/SchemaTree.cs:27；Schema/SchemaTree.DragDrop.cs；Schema/SchemaTree.Expand.cs | 8 | — |
| B-INTROSPECT | 内省级别与模型生命周期 | IntrospectionLevelPanel（内省级别设置）+ ModelLifecycleCommands（模型重载/遗忘） | src/DataSurf.Desktop/Schema/ | Core/SchemaSnapshot.cs:10；Core/Catalog/DatabaseCatalog.cs；Schema/SchemaTree.cs:27 | 7 | — |
| B-SEARCHCTX | 搜索上下文范围与文件内用法高亮 | SearchContextSelector（搜索上下文范围）+ 编辑器用法高亮回写 | src/DataSurf.Desktop/Workspace/ | Workspace/SearchPalette.cs:15；Workspace/OccurrenceFinder.cs:4；Sql.Structure/SqlDiagnostics.cs:37 | 7 | — |
| B-GRID-TOOLBAR | 浮动工具栏定制与分页停靠位置 | GridToolbarPlacementPanel（工具栏/分页停靠设置） | src/DataSurf.Desktop/Grid/ | Grid/ResultGridView.cs:9；Grid/ResultGridView.Paging.cs | 6 | — |
| B-CHANGES | 变更集提交/撤销与数据源历史 | ChangesetPanel（变更集查看提交）+ DataSourceHistoryPanel（数据源历史还原） | src/DataSurf.Desktop/Workspace/ | Workspace/AuditPanel.cs:12（仅追加留痕）；Core/History/FileHistoryStore.cs；Core/History/QueryHistoryStore.cs | 6 | — |
| B-ALTER | 结构变更写接口（注释 / 约束 / 外键主键） | ObjectAlterationPanel（对象变更操作面板） | src/DataSurf.Desktop/Schema/ | Schema/TableEditorWindow.Keys.cs:163；Schema/DropConfirmWindow.cs:8；Core/Schema/ReferencingRows.cs:15；Schema/DdlRestGuard.cs | 5 | — |
| B-EMPTY-DEMO | 空状态本地数据源入口与内置演示库 | EmptyStateDataSourceLinks（空状态一键入口）+ DemoSeeder（演示库装配） | src/DataSurf.Desktop/Connections/ | Connections/ConnectDialog.cs:13；Providers/Sqlite/SqliteProviderFactory.cs；Providers/Postgres/PostgresProviderFactory.cs | 5 | — |
| B-GRID-MAX | 最大化编辑器布局与定位 | CellMaximizedLayoutBar（最大化编辑器布局状态条） | src/DataSurf.Desktop/Grid/ | Grid/CellTextWindow.cs:12；Grid/GridRecordWindow.cs:9 | 5 | — |
| B-LINKED | 链接数据源 / DDL 映射 | LinkedDataSourcePanel（链接数据源与映射管理） | src/DataSurf.Desktop/Connections/ | Core/Connections/ConnectionStore.cs:10；Schema/SchemaTree.cs:27 | 4 | — |
| B-DUMP-NATIVE | 原生转储 / 还原（外部进程编排） | NativeDumpRestoreDialog（转储还原向导） | src/DataSurf.Core/Export/ 与 src/DataSurf.Desktop/Schema/ | Core/ExecutionPipeline.cs；Core/Tunneling/SshTunnel.cs；Schema/ImportWindow.cs:15 | 4 | — |
| B-COLOR | 对象标记色与颜色传播 | ObjectColorTagPanel（标记色选择与传播设置） | src/DataSurf.Desktop/Schema/ | Schema/SchemaTree.cs:27；Core/Settings/UiSettings.cs | 4 | — |
| B-OUTPUT | 输出客户端与查询转发 | OutputClientPanel（输出客户端选择/编辑/重命名） | src/DataSurf.Desktop/Shell/ | Shell/ConsoleActions.cs:14；Shell/ShellWindow.Documents.cs:454（重命名页签链路） | 4 | — |
| B-GRID-EXPR | 结果网格 SQL 表达式编辑模式 | SqlExpressionEditor（单元格表达式编辑模式） | src/DataSurf.Desktop/Grid/ | Grid/CellTextWindow.cs:12；Schema/TableDdl.cs:156（约束表达式模型可参照） | 4 | — |
| B-BOOKMARK-TYPE | 书签类型 / 分组管理模型 | BookmarkTypeManagerPanel（书签类型与分组管理） | src/DataSurf.Desktop/Workspace/ | Workspace/BookmarksListView.cs:39；Workspace/BookmarkViewOptions.cs:16 | 4 | — |
| B-INJECT | 语言注入与表达式转换 | LanguageInjectionPanel（注入语言标记与转换操作） | src/DataSurf.Desktop/Editors/ | Grid/ResultGridView.ColumnMarkers.cs:17 SetColumnLanguage；Core/Schema/SchemaActions.cs:11 | 4 | — |
| B-SCRIPTDIR | 脚本目录跳转（聚合器 / 提取器 / 通用脚本） | ScriptDirectoryNavigator（脚本目录定位服务） | src/DataSurf.Desktop/Shell/ | Workspace/HistoryPanel.cs:11；Core/Actions/CustomActionStore.cs:18 | 3 | — |
| B-GRID-COL | 列选项（计算/生成列跳过）与导入 CSV 设置 | ResultColumnOptionsPanel（列跳过策略）+ CsvImportOptionsWindow（导入选项） | src/DataSurf.Desktop/Grid/ | Schema/TableDdl.cs:54；Grid/CsvExportOptionsWindow.cs:11；Schema/ImportWindow.cs:15 | 3 | — |
| B-GRID-CELL | 单元格文件 / URL 载入 | CellFileLoader（单元格文件/URL 载入器） | src/DataSurf.Desktop/Grid/ | Schema/LargeObjectWindow.cs:13；Grid/CellTextWindow.cs:12 | 3 | — |
| B-CONSOLE | 控制台角色/仓库选择器与任选数据源打开 | RoleWarehouseChooserDialog（角色仓库选择）+ 控制台数据源选择分支 | src/DataSurf.Desktop/Shell/ | Schema/RoleManagerWindow.cs:9；Schema/RoleEditorWindow.cs:14；Shell/ConsoleActions.cs:14；Connections/ConnectDialog.cs:13 | 2 | — |
| B-ERROR-NAV | 问题项前后导航 | ProblemNavigationCommands（诊断问题前后跳转） | src/DataSurf.Desktop/Shell/ | Sql.Structure/SqlDiagnostics.cs:37；Editors/SqlDiagnosticOverlay.cs | 2 | — |
| B-GRID-ADDCOL | 结果网格加列命令 | GridAddColumnDialog（结果网格加列 DDL 确认框） | src/DataSurf.Desktop/Grid/ | Schema/TableEditorWindow.Keys.cs:163（结构编辑器已有添加列）；Schema/TableDdl.cs:54 | 1 | — |
| B-FAVORITES | 收藏夹工具窗 | FavoritesToolWindow（收藏对象面板） | src/DataSurf.Desktop/Workspace/ | Workspace/BookmarksListView.cs:39；Schema/SchemaTree.cs:27 | 1 | — |
| B-GRID-DUMP | 网格 dump（导出插入语句）对话框 | GridDumpDialog（网格 dump 对话框） | src/DataSurf.Desktop/Grid/ | Grid/InsertRowWindow.cs:14；Core/Sql/CopyAsSql.cs:18 | 1 | — |
| B-EXTERNAL | 外部数据编辑 | ExternalDataEditor（外部数据编辑入口） | src/DataSurf.Desktop/Schema/ | Core/Import/DataImporter.cs；Schema/ImportWindow.cs:15 | 1 | — |

### 3.1 高性价比批次（一个新面板覆盖 20 条以上）

- **B-PROJECTVIEW 工程目录 / 文件树视图**：覆盖 25 条；面板 `ProjectViewToolWindow（工程目录树面板）`，目录 `src/DataSurf.Desktop/Shell/`。

其余批次单批覆盖 1–19 条（B-USAGE 用法聚合视图 19 条，最接近 20 条阈值），适合随对应模块迭代顺带落地，不建议单独立项。

## 4. C 类汇总

### 4.1 平台能力缺失（30 条）

DataSurf 是数据库工具桌面端，以下能力依赖完整 IDE 平台层或外部运行时，当前定位内不提供：

| action id | 模块 | 不做原因 |
| --- | --- | --- |
| Console.Jdbc.Debug | 控制台与 SQL 执行 | 调试器会话与断点链；DataSurf 定位不含调试器与运行配置 |
| Console.Transaction.Debug.LogTxState | 控制台与 SQL 执行 | 事务调试状态日志；属调试器诊断链，无调试会话载体 |
| DatabaseView.AddSrcToFiles | 数据库结构浏览 | IDE 源文件归集；产品内没有工程源文件树模型 |
| DatabaseView.ClearSrcStorage | 数据库结构浏览 | IDE 源存储清理；同上，无源文件存储层 |
| DatabaseView.DebugRemoteProcess | 数据库结构浏览 | 调试器附加远程进程；需调试后端进程附着协议 |
| DatabaseView.DebugRoutine | 数据库结构浏览 | 例程调试；需调试器会话与断点支持 |
| DatabaseView.Diagnostic.Node | 数据库结构浏览 | 开发期树节点诊断；无用户界面载体，属平台内部调试钩子 |
| DatabaseView.Diagnostic.Recorder | 数据库结构浏览 | 诊断录制器；平台内部录制回放，无对应产品界面 |
| DatabaseView.Diagnostic.TweakTheTree | 数据库结构浏览 | 树调试调参；平台内部视图调试能力 |
| DatabaseView.Diagnostics.DiagnosticRefresh | 数据库结构浏览 | 内省诊断刷新；现有 DiagnosticsWindow.cs:12 仅导出诊断包，树内省诊断链未建 |
| DatabaseView.Diagnostics.DropDetailsLevel | 数据库结构浏览 | 诊断详情级别卸载；平台内部诊断模型 |
| DatabaseView.Diagnostics.DumpJdbcColumnMetadata | 数据库结构浏览 | JDBC 列元数据 dump；平台内部调试输出 |
| DatabaseView.Diagnostics.DumpModel | 数据库结构浏览 | 模型 dump；平台内部调试输出 |
| DatabaseView.Diagnostics.JdbcLog | 数据库结构浏览 | JDBC 日志窗；平台内部诊断日志流 |
| DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic | 数据库结构浏览 | 内省诊断准备；平台内部诊断钩子 |
| DatabaseView.OpenDataSourcesXml | 数据库结构浏览 | 数据源 XML 配置文件；DataSurf 连接持久化走 Core/Connections/ConnectionStore.cs:10（JSON），无 XML 配置层 |
| DatabaseView.ShowScriptDiagnosticTool | 数据库结构浏览 | 脚本诊断工具窗；平台内部调试工具 |
| ActivateDebugToolWindow | 搜索与导航 | 调试器工具窗；无调试会话模型 |
| ActivateNuGetToolWindow | 搜索与导航 | 外部包管理器工具窗；属外部系统集成，不在数据库工具域 |
| ActivateTerminalToolWindow | 搜索与导航 | 终端会话；终端仿真层不在产品内（台账第 0 节边界） |
| ActivateUnitTestsToolWindow | 搜索与导航 | 测试运行器工具窗；产品定位不含测试执行 |
| AssociateWithFileType | 搜索与导航 | 文件类型关联注册层；DataSurf 无 IDE 文件类型注册表与图标映射 |
| BackendBeControlsDSLShowCase | 搜索与导航 | 平台内部 DSL 演示窗；非产品功能 |
| ConvertSchemaAction | 搜索与导航 | 按文件类型转换；属 IDE 文件类型层动作 |
| ForwardPortAction | 搜索与导航 | 外部发布/转发端口；属外部系统与浏览器导航链 |
| ForwardPortAndNavigateInBrowser | 搜索与导航 | 同上，含浏览器跳转 |
| NavigateInBrowser | 搜索与导航 | 系统浏览器跳转动作；平台通用导航，不在数据库工具域 |
| OverrideFileTypeAction | 搜索与导航 | 覆盖文件类型；同上，缺文件类型注册模型 |
| ReverteOverrideFileTypeAction | 搜索与导航 | 还原文件类型覆盖；同上 |
| ScopeView.EditScopes | 搜索与导航 | IDE 命名范围（Scope）定义模型；DataSurf 搜索无范围实体层 |

### 4.2 与产品边界冲突（15 条）

以下能力属于通用 IDE 范式或外部生态，DataSurf 目标是 1:1 复刻数据库工具能力，不进入 1:1 目标：

| action id | 模块 | 不做原因 |
| --- | --- | --- |
| Console.Toggle.Notebook.Mode | 控制台与 SQL 执行 | 笔记本单元编辑范式；DataSurf 以查询页签为中心，无笔记本单元模型 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin | 数据库结构浏览 | AWS 数据源插件链；本机无对应插件与凭证编排，属云厂商集成边界 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin | 数据库结构浏览 | Azure 数据源插件链；同上 |
| DatabaseView.EmptyState.CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin | 数据库结构浏览 | GCP 数据源插件链；同上 |
| ActivateAIAssistantToolWindow | 搜索与导航 | AI 助手会话面板；台账第 0 节明确 AI 会话不做 |
| ActivateCommitToolWindow | 搜索与导航 | VCS 提交工具窗；版本控制不在产品定位内 |
| ActivateVersionControlToolWindow | 搜索与导航 | VCS 工具窗；版本控制不在产品定位内 |
| ExtractInterface | 搜索与导航 | 语言级源码重构（提取接口）；DataSurf 无源码重构模型，目标语言对象不存在 |
| ExtractSuperclass | 搜索与导航 | 语言级重构（提取父类）；同上 |
| GotoSuperMethod | 搜索与导航 | 语言级上跳父类方法；同上，无继承层次模型 |
| IntroduceParameter | 搜索与导航 | 语言级重构（引入参数）；同上 |
| IntroduceParameterObject | 搜索与导航 | 语言级重构（引入参数对象）；同上 |
| MemberPushDown | 搜索与导航 | 语言级重构（成员下推）；同上 |
| MembersPullUp | 搜索与导航 | 语言级重构（成员上拉）；同上 |
| OverrideMethods | 搜索与导航 | 语言级重构（重写方法）；同上 |

## 附录 A. 部分（89 条）缺口对照

核心路径已有实现，下表写清尚缺的分支 / 收窄口径；证据列沿用台账 §3 的 file:line。

| action id | 模块 | 现有证据（台账 §3） | 尚缺什么 |
| --- | --- | --- | --- |
| LocalHistory.ShowHistory | 版本控制与本地历史 | FileHistoryWindow.cs:37 标题“本地历史” | 本地历史窗可用（FileHistoryWindow.cs:13），版本对比与还原分支收窄 |
| Console.TableResult.ChangeCellEditorLanguage | 结果网格 | Grid/ResultGridView.ColumnMarkers.cs:17 SetColumnLanguage | 列语言标记可设（ColumnMarkers.cs:17），单元格编辑器内无独立语言选择 |
| Console.TableResult.Copy.Csv.Settings.ForExport | 结果网格 | Grid/CsvExportOptionsWindow.cs:11 | 复制/导出共用 CSV 设置面板，无独立导出设置面板 |
| Console.TableResult.EditFilterCriteria | 结果网格 | ResultGridView.cs:777 菜单“筛选”组 | 本页筛选行可用，缺独立筛选条件构建器 |
| Console.TableResult.EditOrdering | 结果网格 | ResultGridView.cs:1032 本页排序 | 本页排序可用，缺多列自定义排序规则面板 |
| Console.TableResult.EditValueMaximized | 结果网格 | Grid/CellTextWindow.cs:20 | 最大化编辑窗复用，无独立最大化入口动作 |
| Console.TableResult.NavigateAction | 结果网格 | Grid/ResultGridView.Interaction.cs:425 转到首行、:428 转到末行 | 首末行导航复用，无独立导航动作 |
| Console.TableResult.SetNull.Fallback | 结果网格 | Grid/ResultGridView.Interaction.cs:472 SetCurrentCellValue(null) | 设 NULL 交互复用，便携结果集无主键时回退口径未独立 |
| Console.TableResult.ShowDumpDialogAction | 结果网格 | Grid/InsertRowWindow.cs:25 标题“插入行” | 复用插入行/复制行链路，无独立 dump（导出插入语句）对话框 |
| Console.TableResult.Submit | 结果网格 | ResultGridView.cs:1211 提交/撤销记账；ShellWindow.cs:1316 提交事务 | 提交记账与事务提交可用，批量提交分支收窄 |
| Console.TableResult.SwitchTo.TableView | 结果网格 | Grid/ResultGridView.cs 主结果视图 | 主结果表即表格视图，无独立视图切换入口 |
| Console.TableResult.ToggleFilterComponent | 结果网格 | Grid/ResultGridView.Filter.cs:39 FilterRowVisible；Grid/ResultGridView.Interaction.cs:406 | 筛选行显隐复用，无独立筛选组件开关面板 |
| Console.TableResult.ToggleFilters | 结果网格 | ShellWindow.cs:1910；ResultGridView.cs:131（仅表头漏斗入口显隐） | 筛选开关复用筛选行链路，缺独立过滤器面板 |
| Console.File.Duplicate | 控制台与 SQL 执行 | ConsoleActions.cs:86 DuplicateQueryDocument；ShellWindow.cs:1538 菜单“复制当前查询页” | 文档复制链路已有，缺独立'重复文件'动作入口 |
| Console.Jdbc.Execute.Selection | 控制台与 SQL 执行 | ShellWindow.cs:3680 提示“执行光标处语句或选中内容” | 选中内容执行复用光标语句链路，无独立选中执行分支 |
| Console.Jdbc.ExplainAnalyse | 控制台与 SQL 执行 | ShellWindow.cs:1921 菜单“执行计划（Analyze + Buffers）…” | Analyze 计划可用，Buffers/计划文本等分支收窄 |
| Console.Jdbc.ExplainPlan.Raw | 控制台与 SQL 执行 | PlanView.cs:56 “原始”页按钮 | 原始文本页可用，计划树与计划对比分支收窄 |
| Console.SplitLine | 控制台与 SQL 执行 | ConsoleActions.cs:89 ConsoleSplitLine；ShellWindow.cs:1720 菜单“在光标处断行” | 断行复用文本变换目录，缺独立编辑器断行动作 |
| CodeCompletion | 平台通用编辑器动作 | SqlCompletionProvider.cs:9 补全候选（表列/表名/关键字/函数），无类型推导 | 补全候选可用，缺类型推导与成员签名解析 |
| DatabaseView.Alterations.TruncateTableAction | 数据库结构浏览 | SchemaTree.cs:1821 菜单“生成 TRUNCATE”（仅生成脚本不执行） | 清空表动作有受防护回调，缺独立截断确认与 DDL 预览分支 |
| DatabaseView.Ddl.AlterObject | 数据库结构浏览 | Schema/SchemaTree.DdlMenus.cs:26 菜单“查看 DDL…”；Schema/SchemaTree.Ddl.cs:14 ShowDdlPreviewAsync；Schema/DdlPreviewWindow.cs:14；Core/Schema/SchemaDefinition.cs:65 GetAsync | 对象 DDL 预览可用，改对象写入口未开放 |
| DatabaseView.DeactivateAction | 数据库结构浏览 | — | 停用动作复用写防护回调，缺独立停用命令 |
| DatabaseView.EmptyState.CreateDataSource.CreateMySQLDataSource | 数据库结构浏览 | — | Provider 与连接对话框可用，空状态缺一键 MySQL 入口 |
| DatabaseView.Filter | 数据库结构浏览 | — | 结构树过滤可用，缺过滤器条件面板 |
| DatabaseView.ForgetSchemaAction | 数据库结构浏览 | — | 快照遗忘复用历史链路，缺独立 schema 模型遗忘命令 |
| DatabaseView.FullTextSearch | 数据库结构浏览 | ObjectSearchWindow.cs:48；SearchPalette.cs:16 | 对象检索可用（ObjectSearchWindow.cs:14），全文索引/分词分支未做 |
| DatabaseView.ScrollFromEditor | 数据库结构浏览 | — | 编辑器选中对象可回树定位，反向双向联动滚动未做 |
| DatabaseView.ShowDiff.Configured | 数据库结构浏览 | — | 已配置项 Diff 可用，跨库对象 Diff 分支收窄 |
| DatabaseView.ShowNewImport | 数据库结构浏览 | — | 数据导入窗可用，缺新建导入向导与建表推导 |
| DatabaseView.SqlGenerator | 数据库结构浏览 | — | 建表/调用语句装配可用，完整 SQL 生成器（类型映射/默认值）收窄 |
| Jdbc.OpenEditor.Data | 数据库结构浏览 | — | 数据页打开可用，缺独立数据编辑器动作注册 |
| Jdbc.OpenEditor.DDL | 数据库结构浏览 | — | DDL 预览可用，缺独立 DDL 编辑器动作注册 |
| sql.SelectInDatabaseView | 数据库结构浏览 | — | 选中对象可定位到结构树，反向选中定位收窄 |
| ActivateProblemsViewToolWindow | 搜索与导航 | Shell/ShellWindow.Menus.cs:716 菜单“审计”；Shell/ShellWindow.ToolWindows.cs:27 ActivateAuditPanel；自检 NAVREST toolAudit=1 | 问题列表工具窗未独立；现有 SqlDiagnostics 仅在编辑器覆盖层标注，无问题汇总列表与跳转 |
| ActivateProjectToolWindow | 搜索与导航 | Shell/ShellWindow.Menus.cs:713 菜单“对象详情”；Shell/ShellWindow.ToolWindows.cs:9 ActivateObjectDetail；自检 NAVREST toolObject=1 | 工程工具窗未独立；无工程目录树载体 |
| ActivateRunToolWindow | 搜索与导航 | Shell/ShellWindow.Menus.cs:715 菜单“执行历史”；Shell/ShellWindow.ToolWindows.cs:21 ActivateHistoryPanel；自检 NAVREST toolHistory=1 | 运行工具窗未独立；运行配置不在产品定位内 |
| ActivateServicesToolWindow | 搜索与导航 | ShellWindow.cs:7915 命令“会话与锁”；SessionsWindow.cs:35 | 服务工具窗未独立；无服务注册/进程模型 |
| ActivateStructureToolWindow | 搜索与导航 | Shell/ShellWindow.Menus.cs:714 菜单“文件大纲”；Shell/ShellWindow.ToolWindows.cs:15 ActivateOutlinePanel；自检 NAVREST toolOutline=1 | 文件大纲已并入侧栏（OutlinePanel），缺独立结构工具窗与编辑器-大纲双栏联动 |
| EditBookmark | 搜索与导航 | Workspace/BookmarksListView.cs:215 RenameSelected、:226 ApplyRename | 复用书签列表重命名链路，无独立编辑书签面板 |
| GotoBookmark0 | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkC | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkD | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkE | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkF | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkG | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkH | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkI | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkJ | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkK | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkL | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkM | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkN | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkO | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkP | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkQ | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkR | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkS | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkT | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkU | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkV | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkW | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkX | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkY | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| GotoBookmarkZ | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmark0 | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkC | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkD | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkE | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkF | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkG | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkH | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkI | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkJ | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkK | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkL | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkM | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkN | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkO | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkP | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkQ | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkR | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkS | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkT | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkU | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkV | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkW | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkX | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkY | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |
| ToggleBookmarkZ | 搜索与导航 | — | 核心动作可用，分支 / 参数口径按产品定位收窄，详见台账 §3 |

## 附录 B. 本轮 grep 关键词清单

B 类各行证据列已标注对应关键词的无命中结论；按批次汇总关键词如下（在 `src/` 全量 `.cs` 内检索）：

- `B-ALTER`：CommentOnObject, DisableConstraints, DropForeignKey, DropPrimaryKey, 约束变更
- `B-BOOKMARK-TYPE`：BookmarksView, BookmarkType, 书签分组, 书签类型
- `B-CHANGES`：ShowChanges, SubmitChanges, RevertChanges, DataSource.History, 变更集
- `B-COLOR`：AssignColor, SetColor, ColorTag, 对象颜色
- `B-CONSOLE`：RoleAndWarehouseChooser, Warehouse, OpenConsole.Any, ChooseDataSource
- `B-DIALECT-PARAM`：ChangeDialect, EditParameter, ExtractFunction, ExtractNamedQuery, IntroduceAlias, 重构
- `B-DS-WIZARD`：AddDataSource, AddDriver, ImportDataSources, DriverRegistry, 数据源向导
- `B-DUMP-NATIVE`：Dump.Native, DumpToSqlDataSource, Restore.Native, pg_dump, 原生转储
- `B-EMPTY-DEMO`：CreateMSSqlDataSource, CreatePostgresDataSource, DemoDataSource, 演示库, EmptyState
- `B-ERROR-NAV`：GotoNextError, GotoPreviousError, 问题导航
- `B-EXTERNAL`：EditExternalDataAction, ExternalData, 外部数据
- `B-FAVORITES`：ActivateFavoritesToolWindow, Favorites, 收藏夹
- `B-GRID-ADDCOL`：AddColumn, 添加列
- `B-GRID-CELL`：LoadFile, OpenLocalFileAction, OpenWebUrlAction, 单元格文件
- `B-GRID-COL`：SkipComputedColumns, SkipGeneratedColumns, CsvImport, 计算列, 生成列
- `B-GRID-DUMP`：ShowDumpDialogGrid, DumpDialog, 导出插入语句
- `B-GRID-EXPR`：SqlExpression, ExpressionMode, 表达式模式
- `B-GRID-MAX`：ToggleHideDeleted, MoveToBottom, MoveToRight, Record.ToggleLayout, HideEditMaximized
- `B-GRID-TOOLBAR`：FloatingToolbar, DisableGridFloatingToolbar, FloatingPaging, 工具栏位置
- `B-HIERARCHY`：Hierarchy, TypeHierarchy, MethodHierarchy, CallHierarchy, 层次视图
- `B-INJECT`：InjectLanguage, UnInjectLanguage, ConvertToSubquery, FlipExpression, 语言注入
- `B-INTROSPECT`：IntrospectionLevel, ForceLoadModel, ForgetModelAction, 内省级别, 模型重载
- `B-LINKED`：CreateDdlMapping, LinkedDataSource, DdlMapping, 链接数据源
- `B-OUTPUT`：Output.ChooseClient, OpenClientInEditor, SendQueryToWorkspaceConsole, 输出客户端
- `B-PROJECTVIEW`：ProjectView, Scratches, FileNesting, 工程目录, 文件树
- `B-SCRIPTDIR`：ScriptsDirectory, 脚本目录, AggregatorsScript, ExtractorsScript
- `B-SEARCHCTX`：SearchContext, ExceptComments, InStringLiterals, HighlightUsagesInFile, 搜索上下文
- `B-SWITCHER`：SwitcherFallback, SwitcherNextProblem, IterateItemsFallback, 切换器回退
- `B-TREE-GROUP`：CreateNewFolder, MoveToGroup, ForestNode, 树分组, 文件夹
- `B-USAGE`：UsageView, FindUsages, ShowUsages, UsageGrouping, UsageFiltering, 用法视图

另外核对过的现有实现锚点（A 类与 B 类依赖项）：`Core/Editing/DeletePlanner.cs:11`、`Schema/TableDocument.Editing.cs:179`、`Schema/DatabaseEditorWindow.cs:38`、`Shell/ShellWindow.DocumentFiles.cs:17`、`Schema/DdlPreviewWindow.cs:14`、`Schema/TableEditorWindow.Submit.cs:105`、`Connections/ConnectDialog.cs:13`、`Core/Connections/ConnectionStore.cs:10`、`Schema/SchemaTree.cs:27`、`Core/SchemaSnapshot.cs:10`、`Workspace/BookmarksListView.cs:39`、`Workspace/SwitcherOverlay.cs:16`、`Workspace/OccurrenceFinder.cs:4`、`Core/Schema/SchemaUsage.cs:8`、`Core/Schema/ReferencingRows.cs:15`、`Sql.Structure/SqlDiagnostics.cs:37`。

## 附录 C. 门禁与复算记录

- 本次分诊只新增本文档，未修改 `src/` 下任何 `.cs` 文件。
- 文档编码：UTF-8 无 BOM；换行：CRLF（bare LF = 0）；末尾保留换行。
- `dotnet format DataSurf.slnx --verify-no-changes` 退出码：0（未改动任何 .cs，格式校验通过）。
- 台账复算：未实现 230 / 部分 89 / 已实现 242 / 不做 2305，合计 2866；数据库域 539。

