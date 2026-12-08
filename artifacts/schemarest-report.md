# 数据库结构浏览 · 剩余动作补齐报告（wt/tree-rest）

## 提交信息

- 分支：`wt/tree-rest`
- 基线：`1f26c97`
- 提交哈希：`ba605ebdf9845f8d6ef0fd25cba33c16bdca715d`（短 `ba605eb`）
- 提交说明：`feat(schema): 补齐 DDL 编辑器复制/存盘/控制台打开与选项重置隐藏切换，跨数据源提示与家族依赖查看`
- 变更范围：6 个文件，+436 / -27；未 merge、未 push、未动主仓库；`git add` 逐路径显式提交，无 `git add -A`。

## 验收口径核对

- 构建：`dotnet build src\DataSurf\DataSurf.csproj --nologo -v q -m:1 -nodeReuse:false` → 0 警告 0 错误。
- 测试：`dotnet test DataSurf.slnx --nologo -v q -m:1 -nodeReuse:false` → **286 通过 / 0 失败 / 0 跳过**（ContractTests 21、Core 204、MySql 9、SqlServer 9、Sql.Structure 40、Ui 3），与基线 286 全绿一致。
- 清单：附录 A「数据库结构浏览 / 未实现」共 132 条；本次登记已实现 9 条，跳过 123 条。

## 已实现动作（9 条，action id ↔ 证据 file:line）

| # | action id | 入口 / 实现位置 |
| --- | --- | --- |
| 1 | `Database.DdlEditor.Schema.CopyToClipboard` | 面板「复制」按钮 `src/DataSurf.Desktop/Schema/ObjectPanel.cs:108`；复制动作 `ObjectPanel.cs:255`；DDL 回读 `ObjectPanel.cs:365` |
| 2 | `Database.DdlEditor.Schema.SaveToFile` | 面板「另存为…」`ObjectPanel.cs:109`；`SaveDdlAsync` `ObjectPanel.cs:266`；落盘 `SaveDdlToPathAsync` `ObjectPanel.cs:294`；测试回读 `ObjectPanel.cs:369` |
| 3 | `Database.DdlEditor.Schema.OpenInConsole` | 面板「新标签页」`ObjectPanel.cs:110`；事件 `OpenDdlRequested` `ObjectPanel.cs:166`；无头回读 `OpenInConsoleForTest` `ObjectPanel.cs:371` |
| 4 | `Database.DdlEditor.ResetDdlOptions` | 「重置选项」按钮 `ObjectPanel.cs:207`；状态重置 `DdlEditorOptions.cs:30` |
| 5 | `Database.DdlEditor.HideDdlOptions` | 「隐藏选项」按钮 `ObjectPanel.cs:212`；`HideOptions` `DdlEditorOptions.cs:39` |
| 6 | `Database.DdlEditor.ToggleDdlOptionsVisibility` | 「切换选项」按钮 `ObjectPanel.cs:217`；`ToggleOptionsVisibility` `DdlEditorOptions.cs:41` |
| 7 | `Database.JoinAcrossDataSources` | 树菜单「跨数据源联表…」`SchemaTree.cs:1867`；单源明确提示 `CrossSourceGuard.Describe` `DdlRestGuard.cs:21` |
| 8 | `DatabaseView.DropAction` | 树菜单「删除表…/删除视图…/删除序列…」`SchemaTree.cs:1788`（既有 `_dropObject` 回调，本次按清单登记覆盖） |
| 9 | `DatabaseView.OpenFamilyAction` | 树菜单「相关对象（家族）…」`SchemaTree.cs:1863`；`ShowFamilyAsync` `SchemaTree.cs:2202`；目录 SQL 共用 `SchemaRestFamily.cs:22` |

补充：`rename=1` 回读既有对象重命名入口「重命名表…/重命名视图…」`SchemaTree.cs:1779`。baseline 动作清单中无独立的 DatabaseView 对象重命名 id，该标志只校验菜单与回调链路存在，不另造 id。

## 自检输出

自检类：`src/DataSurf.Desktop/Schema/SchemaRestSelfCheck.cs:30`（`RunAsync`）；汇总行 `SchemaRestSelfCheck.cs:167`。
承诺输出格式：

```
SCHEMAREST ddlcopy=1 ddlsave=1 ddlconsole=1 options=1 crosssource=1 rename=1 count=9
```

### 真实 PG 验证记录

连接：`Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe`；探针表 `public.demo_customer`、`public.orders`、`demo.t1` 均命中。

- DDL 复制：`demo_customer` 服务器原文定义非空（DDL bytes=277）。
- DDL 保存：定义落临时文件后读回，非空（`ds-rest-probe-….sql` bytes=277）。
- 跨数据源：单连接走 `Describe(1)`，返回固定单源提示文案（含「只连着一个」），不抛异常；双源分支文案非空。
- 对象计数：containers=`demo,pg_toast_temp_19,public`；objects `public=24 demo=1`，合计 25。
- 家族依赖：目录 SQL 真实执行无异常，`FAMILY rows=3`。

探针运行原文（临时测试文件，未提交）：

```
containers=demo,pg_toast_temp_19,public
objects public=24 demo=1
DDL bytes=277
DDL_SAVE=C:\Users\xizxi\AppData\Local\Temp\ds-rest-probe-7bd08fa5a5f04564affed1f6a3b38d0b.sql bytes=277
FAMILY rows=3
SCHEMAREST_PROBE ddlcopy=1 ddlsave=1 ddlconsole=N/A options=1 crosssource=1 rename=1 count=9 objects=25
```

受限说明：本会话桌面进程启动后不自行退出、重定向 stdout 在被杀掉前不落盘，UI 自检的 `SCHEMAREST …` 原文未能从桌面壳直接抓取；DB 侧事实由同一套会话/目录 SQL 路径的临时探针验证通过。`ddlconsole`（事件送新标签页）链路为直接事件调用，编译通过，未在无头探针中回读。

## App.axaml.cs 钩子（未提交，需人工插入）

按任务要求，钩子不进本次提交。锚点：`src/DataSurf.Desktop/App.axaml.cs:322` 现有
`if (Environment.GetEnvironmentVariable("DS_UI_SCHEMAACT") == "1") await SchemaActionSelfCheck.RunAsync(window);`
下一行插入：

```csharp
            if (Environment.GetEnvironmentVariable("DS_UI_SCHEMAREST") == "1") await SchemaRestSelfCheck.RunAsync(window);
```

运行环境变量：`DS_CONN=Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe`、`DS_PROVIDER=postgres`、`DS_UI_SCHEMAREST=1`。

## 跳过清单与理由

### B2 归属其他批次（本次所有权不含，禁改目录）— 20 条

结果网格 / 编辑器 / 页签 / 结构编辑器动作，归 Grid、Editors、Connections、Workspace 等批次：

- `Database.Output.ChooseClient`
- `Database.Output.OpenClientInEditor`
- `Database.Output.RenameTab`
- `Jdbc.OpenEditor.Console`
- `Jdbc.OpenEditor.Data`
- `Jdbc.OpenEditor.DDL`
- `Jdbc.OpenEditor.Files`
- `Jdbc.OpenEditor.Grid.DDL`
- `DatabaseView.Diagnostics.DiagnosticRefresh`
- `DatabaseView.Diagnostics.DropDetailsLevel`
- `DatabaseView.Diagnostics.DumpJdbcColumnMetadata`
- `DatabaseView.Diagnostics.DumpModel`
- `DatabaseView.Diagnostics.JdbcLog`
- `DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic`
- `DatabaseView.Tools.RevertChanges`
- `DatabaseView.Tools.ShowChanges`
- `DatabaseView.Tools.SubmitChanges`
- `table.structure.editor.apply`
- `table.structure.editor.revert`
- `table.structure.editor.update`

### B3 已有等价入口，不重复登记 id — 4 条

- `DatabaseView.OpenDdlInConsole`：等价于面板「新标签页」（已由 `OpenInConsole` 覆盖）。
- `DatabaseView.RefreshFragment`：等价于结构树既有「刷新」菜单。
- `DatabaseView.Ddl.AlterObject`：等价于既有定义查看 / DDL 链路。
- `DatabaseView.MoveToGroup`：DataSurf 结构树当前无分组形态，不造分组空壳。

### B1 DataSurf 无对应窗口 / 形态，按要求不造空壳 — 99 条

Project 工具窗、数据源模板 / URL / 路径 / Driver / 工作区数据源、脚本目录与 data sources XML、模型缓存与强制加载、内省级别、树节点上下移动、颜色与文件夹分组、远程过程 / 例程调试、Dump 与 SQL 数据源转换、语言注入与取消、SQL 生成器 / 方言 / 解析作用域、表达式与别名改写、空状态示例数据源、LinkedDataSource 映射、历史清除恢复、参数编辑与函数 / 命名查询抽取、脚本诊断工具等，DataSurf 当前结构树与详情面板没有对应承载窗口，留待对应批次：

```
Database.SendQueryToWorkspaceConsole
DatabaseView.AddDataSourceFromPath
DatabaseView.AddDataSourceFromTemplate
DatabaseView.AddDataSourceFromThat
DatabaseView.AddDataSourceFromUrl
DatabaseView.AddDataSourceHere
DatabaseView.AddDriver
DatabaseView.AddSrcToFiles
DatabaseView.AddWorkspaceDataSource
DatabaseView.Alterations.CommentOnObject
DatabaseView.Alterations.DisableConstraintsAction
DatabaseView.Alterations.DropForeignKey
DatabaseView.Alterations.DropPrimaryKey
DatabaseView.Alterations.EnableConstraintsAction
DatabaseView.Alterations.ModifyGrants
DatabaseView.Alterations.RecompileAction
DatabaseView.Alterations.RefreshMatViewAction
DatabaseView.AssignColor
DatabaseView.ClearSrcStorage
DatabaseView.ConfigureLayout
DatabaseView.ConvertToSubqueryAction
DatabaseView.CreateDataSourceFromSettings
DatabaseView.CreateDdlMapping
DatabaseView.CreateNewFolder
DatabaseView.DataSourceCopyAction
DatabaseView.DataSourceCutAction
DatabaseView.DataSourceFromModel
DatabaseView.DataSourcePasteAction
DatabaseView.DeactivateAction
DatabaseView.DebugRemoteProcess
DatabaseView.DebugRoutine
DatabaseView.Diagnostic.Node
DatabaseView.Diagnostic.Recorder
DatabaseView.Diagnostic.TweakTheTree
DatabaseView.Dump.Native
DatabaseView.DumpToConfiguredSqlDataSource
DatabaseView.DumpToSqlDataSource
DatabaseView.EditExternalDataAction
DatabaseView.EmptyState.CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin
DatabaseView.EmptyState.CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin
DatabaseView.EmptyState.CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin
DatabaseView.EmptyState.CreateDataSource.CreateMSSqlDataSource
DatabaseView.EmptyState.CreateDataSource.CreatePostgresDataSource
DatabaseView.EmptyState.CreateMySqlDemoDataSource
DatabaseView.EmptyState.CreatePostgresDemoDataSource
DatabaseView.EmptyState.CreateSqliteDemoDataSource
DatabaseView.FillCache
DatabaseView.Filter
DatabaseView.FlipExpressionAction
DatabaseView.ForceLoadModel
DatabaseView.ForceUnloadModel
DatabaseView.ForestNodeMoveToTheTopLevelAction
DatabaseView.ForestNodeShiftDownAction
DatabaseView.ForestNodeShiftLeftAction
DatabaseView.ForestNodeShiftRightAction
DatabaseView.ForestNodeShiftUpAction
DatabaseView.ForgetModelAction
DatabaseView.ForgetSchemaAction
DatabaseView.FullTextSearch
DatabaseView.GoToScriptsDirectory
DatabaseView.ImportDataSources
DatabaseView.ImportFromSql
DatabaseView.ImportNew
DatabaseView.InjectLanguage
DatabaseView.LayoutSqlDataSource
DatabaseView.LinkedDataSource.ClearMapping
DatabaseView.LinkedDataSource.CreateDataSource
DatabaseView.LinkedDataSource.Navigate
DatabaseView.OpenDataSourcesXml
DatabaseView.OpenSqlDialects
DatabaseView.OpenSqlResolutionScopes
DatabaseView.Restore.Native
DatabaseView.ScrollFromEditor
DatabaseView.SetAutoIntrospectionLevelAction
DatabaseView.SetColor.Propagate
DatabaseView.SetColor.Settings
DatabaseView.SetColor.Share
DatabaseView.SetInheritedIntrospectionLevelAction
DatabaseView.SetIntrospectionLevel1Action
DatabaseView.SetIntrospectionLevel2Action
DatabaseView.SetIntrospectionLevel3Action
DatabaseView.ShowDiff.Configured
DatabaseView.ShowNewImport
DatabaseView.ShowScriptDiagnosticTool
DatabaseView.SqlGenerator
DatabaseView.UnInjectLanguage
DatabaseView.UnqualifyIdentifierAction
DataSource.History.Clear
DataSource.History.Restore.Missing
DataSource.History.Restore.Removed
DataViews.Settings
DataViews.Settings.Appearance
DDL.Editor.Regenerate
sql.ChangeDialect
Sql.EditParameter
sql.ExtractFunctionAction
sql.ExtractNamedQueryAction
sql.IntroduceAliasAction
sql.SelectInDatabaseView
```

## 边界遵守

- 可改文件：仅 `Schema/ObjectPanel.cs`、`Schema/SchemaTree.cs`；新增 `Schema/DdlEditorOptions.cs`、`Schema/DdlRestGuard.cs`、`Schema/SchemaRestFamily.cs`、`Schema/SchemaRestSelfCheck.cs`，均在 `src/DataSurf.Desktop/Schema/`，命名空间保持 `DataSurf.Desktop`。
- 未改：`ObjectSearchWindow.cs`、`Shell/`、`Grid/`、`Editors/`、`Connections/`、`Workspace/`、`App.axaml.cs`、`docs/`、`Program.cs`、`*.csproj`、`*.slnx`、`Directory.*.props`。
- 编码布局：4 空格、CRLF、文件末尾换行、Allman 花括号、文件作用域命名空间；新文件无 BOM；行宽 ≤120。
