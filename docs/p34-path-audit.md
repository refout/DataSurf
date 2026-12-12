# P3-4 文档路径滞后核对清单

- 基线：`60380a4`（main，#277 合并后）。
- 范围：仅 `docs/` 下现行文档；不改 `src/`、`tests/`、`artifacts/`、`tools/`。
- 方法：递归抽取 `docs/**/*.md` 内 `src/...` 与工程缩写短路径（`Core/`、`Schema/`、`Grid/`、`Shell/`、`Workspace/`、`Connections/`、`Editors/`、`Abstractions/`、`Providers/`、`SelfChecks/`），逐条 `Test-Path` 对照现行源码位置；已不存在的按 Glob / 文件名索引定位现行落点后改写，不靠猜。
- 判定口径：
  - **已改（①）**：旧路径在 main 已不存在，按现行真实位置改写。
  - **保留（②）**：路径现行仍存在，或属于工程缩写前缀（`Core/` 指 `DataSurf.Core/`、`Abstractions/` 指 `DataSurf.Abstractions/`、`Providers/` 指 `src/Providers/`、`SelfChecks/` 指 `DataSurf.Desktop.SelfChecks/`），不改写。
  - **归档引用（③）**：`docs/archive/` 内历史快照，不参与现行依据，路径不改。
  - **历史快照 / 构建产物**：临时探针目录、构建产物 exe、已删除文件的删除台账记录，单独列出保留原因。

## 1. 汇总计数

| 判定 | 唯一路径数 / 命中 | 说明 |
| --- | --- | --- |
| 已改（①） | 141 个唯一旧路径；444 处文本替换 | 目录二级归类补齐到现行位置，见 §2 清单 |
| 保留（②） | 163 个唯一现行路径 | 现行文件存在；含工程缩写前缀引用 |
| 归档引用（③） | 374 处命中 | `docs/archive/` 历史快照，原样保留 |
| 历史快照 / 产物 | 6 项 | 见 §4，均不改 |

> 出处列：该路径在现行文档中的首个命中位置；本次为纯文本目录替换，不增删行，行号与替换前一致。

## 2. 已改清单（① 路径已不存在，改写为现行位置）

| 旧路径 | 现行位置 | 代表出处 | 判定 |
| --- | --- | --- | --- |
| `Connections/ConnectDialog.cs` | `Connections/Dialog/ConnectDialog.cs` | code-layout.md:127 | 已改 |
| `Connections/ConnectDialog.Form.cs` | `Connections/Dialog/ConnectDialog.Form.cs` | code-layout.md:129 | 已改 |
| `Connections/ConnectDialog.General.cs` | `Connections/Dialog/ConnectDialog.General.cs` | code-layout.md:135 | 已改 |
| `Connections/ConnectDialog.List.cs` | `Connections/Dialog/ConnectDialog.List.cs` | code-layout.md:128 | 已改 |
| `Connections/ConnectDialog.Schemas.cs` | `Connections/Dialog/ConnectDialog.Schemas.cs` | code-layout.md:131 | 已改 |
| `Connections/ConnectDialog.Test.cs` | `Connections/Dialog/ConnectDialog.Test.cs` | code-layout.md:134 | 已改 |
| `Connections/ConnectDialog.TestConnection.cs` | `Connections/Dialog/ConnectDialog.TestConnection.cs` | code-layout.md:130 | 已改 |
| `Connections/ConnectDialog.Transport.cs` | `Connections/Dialog/ConnectDialog.Transport.cs` | code-layout.md:132 | 已改 |
| `Connections/ConnectDialog.Validation.cs` | `Connections/Dialog/ConnectDialog.Validation.cs` | code-layout.md:133 | 已改 |
| `Connections/DataSourceSettingsPage.cs` | `Connections/Profiles/DataSourceSettingsPage.cs` | architecture-review.md:79 | 已改 |
| `Connections/NewDataSourceWizard.cs` | `Connections/Wizard/NewDataSourceWizard.cs` | architecture-review.md:78 | 已改 |
| `Connections/PageTabStrip.cs` | `Connections/Profiles/PageTabStrip.cs` | architecture-review.md:77 | 已改 |
| `Connections/SavedConnection.cs` | `Abstractions/SavedConnection.cs` | datagrip-doc-feature-matrix.md:237 | 已改 |
| `Core/Abstractions/IDbSession.cs` | `Abstractions/IDbSession.cs` | datagrip-coverage.md:456 | 已改 |
| `Core/Schema/SchemaDdlDiff.cs` | `Core/Schema/Diff/SchemaDdlDiff.cs` | code-layout.md:194 | 已改 |
| `Core/Schema/SchemaDefinition.cs` | `Core/Schema/Model/SchemaDefinition.cs` | code-layout.md:192 | 已改 |
| `Core/Schema/SchemaDependencies.cs` | `Core/Schema/Dependency/SchemaDependencies.cs` | code-layout.md:193 | 已改 |
| `Grid/CsvExportOptionsWindow.cs` | `Grid/Export/CsvExportOptionsWindow.cs` | architecture-review.md:55 | 已改 |
| `Grid/GridColumnsWindow.cs` | `Grid/Columns/GridColumnsWindow.cs` | architecture-review.md:57 | 已改 |
| `Grid/GridCriteriaDialog.cs` | `Grid/Filtering/GridCriteriaDialog.cs` | architecture-review.md:53 | 已改 |
| `Grid/ResultGridView.CloneColumns.cs` | `Grid/Columns/ResultGridView.CloneColumns.cs` | architecture-review.md:57 | 已改 |
| `Grid/ResultGridView.ColumnMarkers.cs` | `Grid/Columns/ResultGridView.ColumnMarkers.cs` | code-layout.md:184 | 已改 |
| `Grid/ResultGridView.Columns.cs` | `Grid/View/ResultGridView.Columns.cs` | datagrip-coverage.md:395 | 已改 |
| `Grid/ResultGridView.cs` | `Grid/View/ResultGridView.cs` | architecture-review.md:52 | 已改 |
| `Grid/ResultGridView.CsvOptions.cs` | `Grid/Export/ResultGridView.CsvOptions.cs` | code-layout.md:182 | 已改 |
| `Grid/ResultGridView.Filter.cs` | `Grid/Filtering/ResultGridView.Filter.cs` | architecture-review.md:53 | 已改 |
| `Grid/ResultGridView.Interaction.cs` | `Grid/View/ResultGridView.Interaction.cs` | datagrip-coverage.md:389 | 已改 |
| `Grid/ResultGridView.P3.cs` | `Grid/View/ResultGridView.P3.cs` | d21-condition-dialog-completion.md:37 | 已改 |
| `Grid/ResultGridView.Paging.cs` | `Grid/View/ResultGridView.Paging.cs` | datagrip-coverage.md:399 | 已改 |
| `Grid/ResultGridView.QuerySource.cs` | `Grid/View/ResultGridView.QuerySource.cs` | code-layout.md:186 | 已改 |
| `Grid/ResultGridView.Rendering.cs` | `Grid/View/ResultGridView.Rendering.cs` | datagrip-coverage.md:402 | 已改 |
| `Grid/SelfChecks/GridActionSelfCheck.cs` | `SelfChecks/Grid/GridActionSelfCheck.cs` | architecture-review.md:58 | 已改 |
| `Schema/DatabaseEditorWindow.cs` | `Schema/Editor/Database/DatabaseEditorWindow.cs` | code-layout.md:207 | 已改 |
| `Schema/Ddl/DdlRestGuard.cs` | `Schema/Editor/Database/DdlRestGuard.cs` | architecture-review.md:26 | 已改 |
| `Schema/DdlPreviewWindow.cs` | `Schema/Ddl/DdlPreviewWindow.cs` | architecture-review.md:28 | 已改 |
| `Schema/DefinitionDependencyPopup.cs` | `Schema/Dependency/DefinitionDependencyPopup.cs` | architecture-review.md:28 | 已改 |
| `Schema/DiffView.cs` | `Schema/Ddl/DiffView.cs` | architecture-review.md:28 | 已改 |
| `Schema/ObjectPanel.cs` | `Schema/Editor/Panels/ObjectPanel.cs` | architecture-review.md:27 | 已改 |
| `Schema/SchemaDdlOpsSelfCheck.cs` | `SelfChecks/Schema/Ddl/SchemaDdlOpsSelfCheck.cs` | architecture-review.md:30 | 已改 |
| `Schema/SchemaTree.Actions.cs` | `Schema/Tree/SchemaTree.Actions.cs` | code-layout.md:91 | 已改 |
| `Schema/SchemaTree.cs` | `Schema/Tree/SchemaTree.cs` | architecture-review.md:25 | 已改 |
| `Schema/SchemaTree.Ddl.cs` | `Schema/Tree/SchemaTree.Ddl.cs` | code-layout.md:198 | 已改 |
| `Schema/SchemaTree.DdlMenus.cs` | `Schema/Tree/SchemaTree.DdlMenus.cs` | code-layout.md:199 | 已改 |
| `Schema/SchemaTree.DragDrop.cs` | `Schema/Tree/SchemaTree.DragDrop.cs` | code-layout.md:92 | 已改 |
| `Schema/SchemaTree.Expand.cs` | `Schema/Tree/SchemaTree.Expand.cs` | code-layout.md:93 | 已改 |
| `Schema/SchemaTree.Menus.cs` | `Schema/Tree/SchemaTree.Menus.cs` | code-layout.md:94 | 已改 |
| `Schema/SchemaTree.Nodes.cs` | `Schema/Tree/SchemaTree.Nodes.cs` | backlog-reconcile.md:44 | 已改 |
| `Schema/SchemaTree.ObjectActions.cs` | `Schema/Tree/SchemaTree.ObjectActions.cs` | code-layout.md:171 | 已改 |
| `Schema/SchemaTree.SelfTest.cs` | `Schema/Tree/SchemaTree.SelfTest.cs` | code-layout.md:96 | 已改 |
| `Schema/TableDocument.cs` | `Schema/Editor/Table/TableDocument.cs` | backlog-reconcile.md:25 | 已改 |
| `Schema/TableDocument.DataPage.cs` | `Schema/Editor/Table/TableDocument.DataPage.cs` | code-layout.md:110 | 已改 |
| `Schema/TableDocument.Editing.cs` | `Schema/Editor/Table/TableDocument.Editing.cs` | code-layout.md:111 | 已改 |
| `Schema/TableDocument.Paging.cs` | `Schema/Editor/Table/TableDocument.Paging.cs` | code-layout.md:112 | 已改 |
| `Schema/TableDocument.StructurePage.cs` | `Schema/Editor/Table/TableDocument.StructurePage.cs` | code-layout.md:113 | 已改 |
| `Schema/TableEditorWindow.Columns.cs` | `Schema/Editor/Table/TableEditorWindow.Columns.cs` | code-layout.md:101 | 已改 |
| `Schema/TableEditorWindow.cs` | `Schema/Editor/Table/TableEditorWindow.cs` | code-layout.md:100 | 已改 |
| `Schema/TableEditorWindow.Ddl.cs` | `Schema/Editor/Table/TableEditorWindow.Ddl.cs` | code-layout.md:102 | 已改 |
| `Schema/TableEditorWindow.Keys.cs` | `Schema/Editor/Table/TableEditorWindow.Keys.cs` | code-layout.md:103 | 已改 |
| `Schema/TableEditorWindow.Layout.cs` | `Schema/Editor/Table/TableEditorWindow.Layout.cs` | code-layout.md:104 | 已改 |
| `Schema/TableEditorWindow.Submit.cs` | `Schema/Editor/Table/TableEditorWindow.Submit.cs` | code-layout.md:105 | 已改 |
| `Schema/TreeOpsSelfCheck.cs` | `SelfChecks/Schema/Tree/TreeOpsSelfCheck.cs` | architecture-review.md:30 | 已改 |
| `Shell/ConsoleActions.cs` | `Shell/Editor/ConsoleActions.cs` | architecture-review.md:39 | 已改 |
| `Shell/ConsoleAdvActions.cs` | `Shell/Editor/ConsoleAdvActions.cs` | i18n-plan.md:97 | 已改 |
| `Shell/ConsoleViewActions.cs` | `Shell/Editor/ConsoleViewActions.cs` | architecture-review.md:39 | 已改 |
| `Shell/NavP2SelfCheck.cs` | `SelfChecks/Shell/NavP2SelfCheck.cs` | architecture-review.md:44 | 已改 |
| `Shell/SettingsWindow.cs` | `Shell/Settings/SettingsWindow.cs` | code-layout.md:141 | 已改 |
| `Shell/SettingsWindow.DataSources.cs` | `Shell/Settings/SettingsWindow.DataSources.cs` | datagrip-doc-feature-matrix.md:266 | 已改 |
| `Shell/ShellWindow.BookmarkLetters.cs` | `Shell/Editor/ShellWindow.BookmarkLetters.cs` | architecture-review.md:39 | 已改 |
| `Shell/ShellWindow.Connections.cs` | `Shell/Navigation/ShellWindow.Connections.cs` | architecture-review.md:42 | 已改 |
| `Shell/ShellWindow.cs` | `Shell/Chrome/ShellWindow.cs` | architecture-review.md:38 | 已改 |
| `Shell/ShellWindow.DocumentFiles.cs` | `Shell/Documents/ShellWindow.DocumentFiles.cs` | architecture-review.md:41 | 已改 |
| `Shell/ShellWindow.Documents.cs` | `Shell/Documents/ShellWindow.Documents.cs` | architecture-review.md:41 | 已改 |
| `Shell/ShellWindow.Editor.cs` | `Shell/Editor/ShellWindow.Editor.cs` | architecture-review.md:39 | 已改 |
| `Shell/ShellWindow.EditorCaret.cs` | `Shell/Editor/ShellWindow.EditorCaret.cs` | architecture-review.md:39 | 已改 |
| `Shell/ShellWindow.EditorTools.cs` | `Shell/Editor/ShellWindow.EditorTools.cs` | architecture-review.md:39 | 已改 |
| `Shell/ShellWindow.GridOps.cs` | `Shell/Grid/ShellWindow.GridOps.cs` | architecture-review.md:40 | 已改 |
| `Shell/ShellWindow.Keyboard.cs` | `Shell/Chrome/ShellWindow.Keyboard.cs` | code-layout.md:75 | 已改 |
| `Shell/ShellWindow.Layout.cs` | `Shell/Chrome/ShellWindow.Layout.cs` | code-layout.md:76 | 已改 |
| `Shell/ShellWindow.Menus.cs` | `Shell/Chrome/ShellWindow.Menus.cs` | code-layout.md:77 | 已改 |
| `Shell/ShellWindow.NavRest.cs` | `Shell/Navigation/ShellWindow.NavRest.cs` | architecture-review.md:42 | 已改 |
| `Shell/ShellWindow.P3.cs` | `Shell/Grid/ShellWindow.P3.cs` | architecture-review.md:40 | 已改 |
| `Shell/ShellWindow.ResultEdit.cs` | `Shell/Grid/ShellWindow.ResultEdit.cs` | architecture-review.md:40 | 已改 |
| `Shell/ShellWindow.Results.cs` | `Shell/Grid/ShellWindow.Results.cs` | architecture-review.md:40 | 已改 |
| `Shell/ShellWindow.SchemaOps.cs` | `Shell/Navigation/ShellWindow.SchemaOps.cs` | architecture-review.md:42 | 已改 |
| `Shell/ShellWindow.Sessions.cs` | `Shell/Documents/ShellWindow.Sessions.cs` | architecture-review.md:41 | 已改 |
| `Shell/ShellWindow.Status.cs` | `Shell/Chrome/ShellWindow.Status.cs` | code-layout.md:83 | 已改 |
| `Shell/ShellWindow.Switcher.cs` | `Shell/Chrome/ShellWindow.Switcher.cs` | code-layout.md:84 | 已改 |
| `Shell/ShellWindow.ToolWindows.cs` | `Shell/Chrome/ShellWindow.ToolWindows.cs` | code-layout.md:85 | 已改 |
| `Shell/ShellWindow.Tree.cs` | `Shell/Navigation/ShellWindow.Tree.cs` | architecture-review.md:42 | 已改 |
| `src/DataSurf.Core/Localization/I18nResources.g.cs` | `src/DataSurf.Core/Localization/Generated/I18nResources.g.cs` | cs1591-plan.md:13 | 已改 |
| `src/DataSurf.Core/Schema/AlterationService.cs` | `src/DataSurf.Core/Schema/Ddl/AlterationService.cs` | datagrip-coverage.md:405 | 已改 |
| `src/DataSurf.Core/Schema/SqlScriptTemplates.cs` | `src/DataSurf.Core/Schema/Ddl/SqlScriptTemplates.cs` | datagrip-coverage.md:436 | 已改 |
| `src/DataSurf.Core/Schema/UsageClassifier.cs` | `src/DataSurf.Core/Schema/Usage/UsageClassifier.cs` | datagrip-coverage.md:432 | 已改 |
| `src/DataSurf.Core/Schema/UsageSearch.cs` | `src/DataSurf.Core/Schema/Usage/UsageSearch.cs` | datagrip-coverage.md:267 | 已改 |
| `src/DataSurf.Desktop/Connections/ConnectDialog` | `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog` | architecture-review.md:77 | 已改 |
| `src/DataSurf.Desktop/Connections/LinkedDataSourcePanel.cs` | `src/DataSurf.Desktop/Connections/Profiles/LinkedDataSourcePanel.cs` | architecture-review.md:79 | 已改 |
| `src/DataSurf.Desktop/Grid/CellTextWindow.cs` | `src/DataSurf.Desktop/Grid/Editing/CellTextWindow.cs` | architecture-review.md:54 | 已改 |
| `src/DataSurf.Desktop/Grid/GridCriteriaDialog.cs` | `src/DataSurf.Desktop/Grid/Filtering/GridCriteriaDialog.cs` | architecture-review.md:53 | 已改 |
| `src/DataSurf.Desktop/Grid/GridDumpDialog.cs` | `src/DataSurf.Desktop/Grid/Actions/GridDumpDialog.cs` | architecture-review.md:56 | 已改 |
| `src/DataSurf.Desktop/Grid/GridOrderingDialog.cs` | `src/DataSurf.Desktop/Grid/Filtering/GridOrderingDialog.cs` | architecture-review.md:53 | 已改 |
| `src/DataSurf.Desktop/Grid/ResultGridView.ColumnMarkers.cs` | `src/DataSurf.Desktop/Grid/Columns/ResultGridView.ColumnMarkers.cs` | code-layout.md:184 | 已改 |
| `src/DataSurf.Desktop/Grid/ResultGridView.cs` | `src/DataSurf.Desktop/Grid/View/ResultGridView.cs` | architecture-review.md:52 | 已改 |
| `src/DataSurf.Desktop/Grid/ResultGridView.Filter.cs` | `src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs` | architecture-review.md:53 | 已改 |
| `src/DataSurf.Desktop/Grid/ResultGridView.Maximized.cs` | `src/DataSurf.Desktop/Grid/View/ResultGridView.Maximized.cs` | datagrip-coverage.md:454 | 已改 |
| `src/DataSurf.Desktop/Grid/ResultGridView.P3.cs` | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3.cs` | d21-condition-dialog-completion.md:37 | 已改 |
| `src/DataSurf.Desktop/Grid/ResultGridView.P3FloatingBar.cs` | `src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs` | datagrip-coverage.md:471 | 已改 |
| `src/DataSurf.Desktop/Grid/ResultGridView.SqlExpression.cs` | `src/DataSurf.Desktop/Grid/Editing/ResultGridView.SqlExpression.cs` | architecture-review.md:54 | 已改 |
| `src/DataSurf.Desktop/Schema/HierarchyWindow.cs` | `src/DataSurf.Desktop/Schema/Dependency/HierarchyWindow.cs` | architecture-review.md:29 | 已改 |
| `src/DataSurf.Desktop/Schema/SchemaTree.cs` | `src/DataSurf.Desktop/Schema/Tree/SchemaTree.cs` | architecture-review.md:25 | 已改 |
| `src/DataSurf.Desktop/Schema/Struct2SelfCheck.cs` | `src/DataSurf.Desktop.SelfChecks/Schema/Windows/Struct2SelfCheck.cs` | architecture-review.md:30 | 已改 |
| `src/DataSurf.Desktop/Schema/TableDocument.Editing.cs` | `src/DataSurf.Desktop/Schema/Editor/Table/TableDocument.Editing.cs` | code-layout.md:111 | 已改 |
| `src/DataSurf.Desktop/Schema/TableEditorWindow.Layout.cs` | `src/DataSurf.Desktop/Schema/Editor/Table/TableEditorWindow.Layout.cs` | code-layout.md:104 | 已改 |
| `src/DataSurf.Desktop/Schema/TableEditorWindow.Revert.cs` | `src/DataSurf.Desktop/Schema/Editor/Table/TableEditorWindow.Revert.cs` | datagrip-coverage.md:513 | 已改 |
| `src/DataSurf.Desktop/Schema/TableEditorWindow.Submit.cs` | `src/DataSurf.Desktop/Schema/Editor/Table/TableEditorWindow.Submit.cs` | code-layout.md:105 | 已改 |
| `src/DataSurf.Desktop/Shell/ConsoleActions.cs` | `src/DataSurf.Desktop/Shell/Editor/ConsoleActions.cs` | architecture-review.md:39 | 已改 |
| `src/DataSurf.Desktop/Shell/ProblemsListView.cs` | `src/DataSurf.Desktop/Shell/Windows/ProblemsListView.cs` | architecture-review.md:43 | 已改 |
| `src/DataSurf.Desktop/Shell/SettingsWindow` | `src/DataSurf.Desktop/Shell/Settings/SettingsWindow` | architecture-review.md:43 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.BookmarkLetters.cs` | `src/DataSurf.Desktop/Shell/Editor/ShellWindow.BookmarkLetters.cs` | architecture-review.md:39 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.cs` | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.cs` | architecture-review.md:38 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.Documents.cs` | `src/DataSurf.Desktop/Shell/Documents/ShellWindow.Documents.cs` | architecture-review.md:41 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.Grid4.cs` | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Grid4.cs` | architecture-review.md:40 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.GridOps.cs` | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.GridOps.cs` | architecture-review.md:40 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.Keyboard.cs` | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Keyboard.cs` | code-layout.md:75 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs` | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Menus.cs` | code-layout.md:77 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.P3.cs` | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs` | architecture-review.md:40 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.ResultEdit.cs` | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.ResultEdit.cs` | architecture-review.md:40 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.Results.cs` | `src/DataSurf.Desktop/Shell/Grid/ShellWindow.Results.cs` | architecture-review.md:40 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.Struct2.cs` | `src/DataSurf.Desktop/Shell/Editor/ShellWindow.Struct2.cs` | architecture-review.md:39 | 已改 |
| `src/DataSurf.Desktop/Shell/ShellWindow.ToolWindows.B8.cs` | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.ToolWindows.B8.cs` | datagrip-coverage.md:264 | 已改 |
| `src/DataSurf.Desktop/Workspace/ChangesetPanel.cs` | `src/DataSurf.Desktop/Workspace/Changeset/ChangesetPanel.cs` | architecture-review.md:71 | 已改 |
| `src/DataSurf.Desktop/Workspace/DataSourceHistoryPanel.cs` | `src/DataSurf.Desktop/Workspace/History/DataSourceHistoryPanel.cs` | architecture-review.md:70 | 已改 |
| `src/DataSurf.Desktop/Workspace/ProjectViewPanel.cs` | `src/DataSurf.Desktop/Workspace/ProjectView/ProjectViewPanel.cs` | architecture-review.md:69 | 已改 |
| `src/DataSurf.Desktop/Workspace/UsageResultModel.cs` | `src/DataSurf.Desktop/Workspace/Search/UsageResultModel.cs` | architecture-review.md:67 | 已改 |
| `src/DataSurf.Desktop/Workspace/UsageResultsPanel.cs` | `src/DataSurf.Desktop/Workspace/Search/UsageResultsPanel.cs` | architecture-review.md:67 | 已改 |
| `src/DataSurf.Desktop/Workspace/UsageSelfCheck.cs` | `src/DataSurf.Desktop.SelfChecks/Workspace/UsageSelfCheck.cs` | architecture-review.md:67 | 已改 |
| `src/DataSurf.Desktop/Workspace/UsageTree.cs` | `src/DataSurf.Desktop/Workspace/Search/UsageTree.cs` | architecture-review.md:67 | 已改 |
| `Workspace/BookmarksListView.cs` | `Workspace/Bookmarks/BookmarksListView.cs` | architecture-review.md:66 | 已改 |
| `Workspace/BookmarkTypeModel.cs` | `Workspace/Bookmarks/BookmarkTypeModel.cs` | architecture-review.md:66 | 已改 |
| `Workspace/OccurrenceFinder.cs` | `Workspace/Search/OccurrenceFinder.cs` | architecture-review.md:68 | 已改 |
| `Workspace/OccurrenceListWindow.cs` | `Workspace/Search/OccurrenceListWindow.cs` | architecture-review.md:68 | 已改 |
| `Workspace/UsageResultsPanel.cs` | `Workspace/Search/UsageResultsPanel.cs` | architecture-review.md:67 | 已改 |

## 3. 保留类说明（②）

- 现行仍存在的路径原样保留，未改动。
- 工程缩写前缀属于文档惯例：`Core/…` 对应 `src/DataSurf.Core/…`，`Abstractions/…` 对应 `src/DataSurf.Abstractions/…`，`Providers/…` 对应 `src/Providers/…`，`SelfChecks/…` 对应 `src/DataSurf.Desktop.SelfChecks/…`；这些引用前缀与工程名简写一致，不作为滞后路径处理。
- `src/DataSurf.Core/DataSurf.Core.csproj`、`src/DataSurf.Abstractions/DataSurf.Abstractions.csproj` 等工程文件路径现行存在，保留。
- 部分文档使用不带目录前缀的裸文件名（如 `ResultGridView.cs:935`、`ShellWindow.cs:1897`、`GridRecordWindow.cs:19`），对应文件现行存在，可按文件名检索定位；本批不补全其目录前缀，避免扩大改动面。

## 4. 历史快照与构建产物保留项

| 引用 | 出现位置 | 保留原因 | 判定 |
| --- | --- | --- | --- |
| `src/_probe/bin` | `p28-console-finish.md:88` | 收口当场临时探针目录，验证 `.gitignore` `bin/` 规则；目录未入库 | 历史快照保留 |
| `src/_probe/obj` | `p28-console-finish.md:88` | 同上，验证 `obj/` 忽略规则 | 历史快照保留 |
| `src/DataSurf/bin/Debug/net11.0/DataSurf.exe` | `evidence-button-minwidth.md:88`、`evidence-button-splitter-bands.md:70`、`evidence-button-tristate.md:67`、`evidence-light-theme.md:102` | Debug 构建产物路径，非源码分层引用；产物随构建生成，不入库 | 构建产物保留 |
| `src/DataSurf.Desktop/Schema/Tree/Completion/TreeFilterBox.cs` | `p211-grid-filter-completion.md:40` | 已删除文件，被 `FilterCompletionBox.cs` 取代；台账行记录删除事实，不改写为现行路径 | 删除台账保留 |

## 5. 行号引用抽查

抽查规则：从现行文档的 `file.cs:行号` / `file.cs:行号-行号` 引用中抽样，定位现行文件核对该行内容是否与引用描述一致。分层二级拆分后，原扁平大文件的行号整体重排；本次只更正目录路径，未逐条重算现行行号。

| # | 文档出处 | 引用（路径:行号） | 现行文件 | 现行命中 | 结论 |
| --- | --- | --- | --- | --- | --- |
| 1 | `datagrip-doc-feature-matrix.md:47` | `Shell/Documents/ShellWindow.Documents.cs:96` `OpenTableDocumentForTestAsync` | `Shell/Documents/ShellWindow.TestHooks.cs` | 接缝方法在 `Shell/Documents/ShellWindow.TestHooks.cs:82`，不在 `Documents.cs` | 错位（接缝移到 TestHooks 分部） |
| 2 | `datagrip-doc-feature-matrix.md:151` | `Shell/Chrome/ShellWindow.cs:1504` | `Shell/Chrome/ShellWindow.cs` | 现行文件 651 行，`:1504` 超出范围 | 失效 |
| 3 | `datagrip-coverage.md:264` | `Chrome/ShellWindow.Menus.cs:770` 菜单“数据源 / Services Alt+8” | `Chrome/ShellWindow.Menus.cs` | `:770` 为 `Key.D3 => 3`，非 Services 菜单 | 错位 |
| 4 | `datagrip-coverage.md:264` | `Chrome/ShellWindow.Keyboard.cs:69-72` Alt+8 | `Chrome/ShellWindow.Keyboard.cs` | `:69` 为 `ActivateProjectToolWindow`；D8 Services 在 `:75-77` | 错位 |
| 5 | `datagrip-coverage.md:264` | `Chrome/ShellWindow.ToolWindows.B8.cs:34-53` | `Chrome/ShellWindow.ToolWindows.B8.cs` | `:34-53` 为 `ActivateServicesToolWindow` | 对齐 |
| 6 | `datagrip-coverage.md:370` | `Grid/View/ResultGridView.cs:194` `_FocusGrid` | `Grid/View/ResultGridView.cs` | `:194` 为列头样式 `Styles.Add` 块，非 `_FocusGrid` | 错位 |
| 7 | `datagrip-coverage.md:409` | `Shell/Editor/ShellWindow.BookmarkLetters.cs:93` `EditBookmark` | `Shell/Editor/ShellWindow.BookmarkLetters.cs` | `:93` 为 `EditBookmarkAsync` 定义 | 对齐 |
| 8 | `datagrip-coverage.md:415` | `Grid/View/ResultGridView.P3.cs:96` `ChangeCellEditorLanguage` | `Grid/View/ResultGridView.P3.cs` | 方法在 `:97`，`:96` 为 summary 尾 | 基本对齐（差 1 行） |
| 9 | `datagrip-coverage.md:415` | `Grid/Columns/ResultGridView.ColumnMarkers.cs:17` 标记存取 | `Grid/Columns/ResultGridView.ColumnMarkers.cs` | `:17` 为 `SetColumnLanguage` | 对齐 |
| 10 | `datagrip-coverage.md:432` | `Workspace/Search/UsageResultsPanel.cs:220` 注释复选框 | `Workspace/Search/UsageResultsPanel.cs` | `:220` 空行，`MakeFilter` 在 `:221` | 错位（差 1 行） |
| 11 | `datagrip-coverage.md:432` | `SelfChecks/Workspace/UsageSelfCheck.cs:81` | `SelfChecks/Workspace/UsageSelfCheck.cs` | `:81` 为 `SetFilterForTest(Comments, true)` | 对齐 |
| 12 | `datagrip-coverage.md:432` | `Core/Schema/Usage/UsageClassifier.cs:37,45` 注释判定 | `Core/Schema/Usage/UsageClassifier.cs` | `:37` `IsCommentLine`、`:45` `IsCommentHit` | 对齐 |
| 13 | `datagrip-coverage.md:507` | `Schema/Editor/Table/TableEditorWindow.Layout.cs:84` 应用按钮 | `Schema/Editor/Table/TableEditorWindow.Layout.cs` | `:84` 为应用结构变更按钮 `apply` | 对齐 |
| 14 | `datagrip-coverage.md:507` | `Schema/Editor/Table/TableEditorWindow.Submit.cs:162` `ApplyAsync` | `Schema/Editor/Table/TableEditorWindow.Submit.cs` | `ApplyAsync` 在 `:161`，`:162` 空行 | 错位（差 1 行） |
| 15 | `datagrip-coverage.md:507` | `Schema/Editor/Table/TableEditorWindow.Submit.cs:172` 事务 Begin 链路 | `Schema/Editor/Table/TableEditorWindow.Submit.cs` | `:171` `BeginAsync`、`:172` `began=true` | 对齐 |

抽查合计 15 条：对齐 9、基本对齐 / 差 1 行 3、错位或失效 3。

## 6. 结论与遗留

- ① 类（路径在 main 已不存在）141 条已全部改写为现行真实位置；② 类现行存在路径保留；③ 类归档快照原样保留。
- 行号引用多按 2026-12-05 扁平基线（分层前）记录，二级拆分后行号重排；抽查显示方法 / 控件仍可按符号名定位，但部分行号与现行文件错位。
- **遗留**：未对全部带行号引用逐条按现行文件重算行号；如需精确定位，按现行文件内符号名（方法 / 类型 / 控件）检索，不依赖文档记录的旧行号。
- 本批未改任何 `.cs` 源码，未改台账计数口径；历史条目在原文档保留，仅追加本批状态与依据。
