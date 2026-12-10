# 架构盘点与目录收紧方案

盘点时间：2026-12-07
范围：`src/**` 410 个 `.cs`，10 个项目；`tests/**` 77 个 `.cs`。
判定口径：用户 2026-12-07 裁决——按功能/领域分目录、单目录软上限 20 个 `.cs`、禁 `Utils/Helpers/Common`、一文件一主类型、行数与方法门槛以 `docs/code-layout.md` 为准、嵌套 ≤4 层、`Abstractions` 不引用 Avalonia 与驱动、`Providers` 不引用 Desktop、`Core` 不出现单库专属分支、方言差异走能力描述/策略对象、组合根统一注册、架构测试锁依赖方向。

## 1. 超标目录（软上限 20）

| 目录 | `.cs` 数 | 主要构成 | 结论 |
| --- | ---: | --- | --- |
| `src/DataSurf.Desktop/Schema` | 80 | 结构树 14、表/视图/例程编辑器 28、对象面板 10、DDL/比较 10、自检 10 | 拆 6 个子目录 |
| `src/DataSurf.Desktop/Shell` | 72 | 外壳分部 40、设置窗 10、自检 7、窗口 10 | 拆 7 个子目录 |
| `src/DataSurf.Desktop/Grid` | 58 | ResultGridView 分部 22、窗口/对话框 30、自检 5 | 拆 6 个子目录 |
| `src/DataSurf.Desktop/Workspace` | 34 | 书签 6、用法 6、搜索 5、项目视图 4、历史 5、变更集 3 | 拆 6 个子目录 |
| `src/DataSurf.Desktop/Connections` | 25 | 连接弹窗 12、向导 5、列表 4、自检 2 | 拆 4 个子目录 |
| `src/DataSurf.Desktop/Editors` | 18 | 未超标 | 保持 |
| `src/DataSurf.Core/Schema` | 17 | 未超标 | 保持 |

## 2. 拆分方案（纯移动，不改行为）

### 2.1 `Desktop/Schema` → 6 个子目录

| 子目录 | 迁移文件 |
| --- | --- |
| `Schema/Tree/`（14） | `SchemaTree.cs`、`SchemaTree.Actions/AlterMenus/ColorTags/Ddl/DdlMenus/DragDrop/Expand/Hierarchy/Menus/Nodes/ObjectActions/SelfTest.cs`、`HierarchyModel.cs`、`TreeGroupingModel.cs` |
| `Schema/Editors/`（28→再分 3） | 表：`TableEditorWindow*.cs`(7)、`TableDocument*.cs`(6)、`TableDdl.cs`；例程：`RoutineEditorWindow.cs`、`TriggerEditorWindow.cs`、`ViewEditorWindow.cs`、`SequenceEditorWindow.cs`、`TypeEditorWindow.cs`；库级：`SchemaEditorWindow.cs`、`DatabaseEditorWindow*.cs`(5)、`DdlEditorOptions.cs`、`DdlRestGuard.cs` |
| `Schema/Objects/`（10） | `ObjectPanel.cs`、`ObjectAlterationPanel.cs`、`ObjectColorTagPanel.cs`、`ObjectSearchCatalog/Window/SelfCheck.cs`、`DropConfirmWindow.cs`、`LargeObjectWindow.cs`、`IntrospectionLevelPanel.cs`、`TagSettingsBridge.cs` |
| `Schema/Ddl/`（9） | `DdlPreviewWindow.cs`、`DiffView.cs`、`PlanView.cs`、`PlanCompareWindow.cs`、`AlterationRunner.cs`、`SchemaCompareWindow.cs`、`SchemaRestFamily.cs`、`DefinitionDependencyPopup.cs`、`ModelLifecycleCommands.cs` |
| `Schema/Admin/`（5） | `RoleEditorWindow.cs`、`RoleManagerWindow.cs`、`SchemaPickerWindow.cs`、`CatalogWindow.cs`、`ImportWindow.cs`、`HierarchyWindow.cs` |
| `Schema/SelfChecks/`（9） | `AlterationSelfCheck.cs`、`SchemaActionSelfCheck.cs`、`SchemaDdlOpsSelfCheck.cs`、`SchemaHierarchySelfCheck.cs`、`SchemaRestSelfCheck.cs`、`Struct2SelfCheck.cs`、`TreeOpsSelfCheck.cs`、`TreeRestSelfCheck.cs`、`TreeGroupingPanel.cs` 归 `Tree/` |

拆分后单目录最大 28（`Editors`）仍超 20 → 按注释再分 `Schema/Editors/Table/`（13）、`Schema/Editors/Routine/`（5）、`Schema/Editors/Database/`（7）。

### 2.2 `Desktop/Shell` → 7 个子目录

| 子目录 | 迁移文件 |
| --- | --- |
| `Shell/Chrome/` | `ShellWindow.cs`、`ShellWindow.Layout/Menus/Keyboard/Status/ToolWindows/ToolWindows.B8/Switcher.cs`、`Icons.cs`、`Tokens.cs`、`Palette.cs`、`ThemeManager.cs`、`DockTabStrip.cs` |
| `Shell/Editor/` | `ShellWindow.Editor.cs`、`ShellWindow.EditorCaret.cs`、`ShellWindow.EditorTools.cs`、`ShellWindow.BookmarkLetters.cs`、`ShellWindow.Struct2.cs`、`ConsoleActions.cs`、`ConsoleViewActions.cs`、`DialectParamActions.cs`、`OutputClientActions.cs`、`OutputClientPanel.cs`、`OutputClients.cs` |
| `Shell/Grid/` | `ShellWindow.Grid4.cs`、`ShellWindow.GridOps.cs`、`ShellWindow.ResultEdit.cs`、`ShellWindow.ResultEdit.Dml.cs`、`ShellWindow.Results.cs`、`ShellWindow.P3.cs` |
| `Shell/Documents/` | `ShellWindow.Documents.cs`、`ShellWindow.DocumentFiles.cs`、`ShellWindow.Sessions.cs`、`SessionsWindow.cs`、`SessionRecovery.cs`、`RecoveryWindow.cs`、`ScriptDirectoryNavigator.cs` |
| `Shell/Navigation/` | `ShellWindow.Tree.cs`、`ShellWindow.SchemaOps.cs`、`ShellWindow.Introspect.cs`、`ShellWindow.NavRest.cs`、`ShellWindow.Connections.cs`、`ShellWindow.Conn3.cs`、`ShellWindow.NewDataSource.cs`、`ShellWindow.ProjectView.cs`、`SwitcherFallbackCommands.cs` |
| `Shell/Settings/` | `SettingsWindow*.cs`（10）、`ActionsWindow.cs`、`StatusWindow.cs`、`DiagnosticsWindow.cs`、`InfoWindow.cs`、`ConfirmWindow.cs`、`PromptWindow.cs`、`ApprovalWindow.cs`、`ProblemsListView.cs` |
| `Shell/SelfChecks/` | `BookmarksSelfCheck.cs`、`ConsoleRestSelfCheck.cs`、`NavP2SelfCheck.cs`、`NavRestSelfCheck.cs`、`ToolWindowSelfCheck.cs`、`TreeP2SelfCheck.cs` |

`Shell/Settings/` 拆后 18 个，`Shell/Navigation/` 9 个，`Shell/Chrome/` 12 个，均在限内。

### 2.3 `Desktop/Grid` → 6 个子目录

| 子目录 | 迁移文件 |
| --- | --- |
| `Grid/View/`（9） | `ResultGridView.cs`、`.Columns`、`.Rendering`、`.Interaction`、`.Paging`、`.Maximized`、`.QuerySource`、`.Grid4`、`.Test` |
| `Grid/Filtering/`（5） | `ResultGridView.Filter.cs`、`GridCriteriaDialog.cs`、`GridOrderingDialog.cs`、`GridGroupWindow.cs`、`ResultColumnOptionsWindow.cs` |
| `Grid/Editing/`（7） | `InsertRowWindow.cs`、`CellTextWindow.cs`、`CellMaximizedBar.cs`、`CellFileLoader.cs`、`SqlExpressionEditorWindow.cs`、`ResultGridView.SqlExpression.cs`、`ResultGridView.Aggregate.cs` |
| `Grid/Export/`（8） | `ResultGridView.Export.cs`、`ResultGridView.ExtraFormats.cs`、`ResultGridView.ExtraFormatsMore.cs`、`CsvExportOptions.cs`、`CsvExportOptionsWindow.cs`、`CsvImportOptions.cs`、`CsvImportOptionsWindow.cs`、`CopyPreviewWindow.cs` |
| `Grid/Actions/`（12） | `ResultGridViewBulkActions.cs`、`ResultGridViewBulkActionsMore.cs`、`RowCopy.cs`、`GridLinkMatcher.cs`、`GridRecordWindow.cs`、`ReferencingWindow.cs`、`GridExtractorWindow.cs`、`GridTransposeWindow.cs`、`GridChartWindow.cs`、`GridTreeWindow.cs`、`GridDumpDialog.cs`、`GridCsvImporter.cs` |
| `Grid/Columns/`（7） | `ResultGridView.CloneColumns.cs`、`.ColumnMarkers.cs`、`CloneColumnModel.cs`、`ColumnMarkerMap.cs`、`GridColumnsWindow.cs`、`GridAddColumnDialog.cs`、`TableColumnStates.cs` |
| `Grid/SelfChecks/`（5） | `Grid4SelfCheck.cs`、`Grid5SelfCheck.cs`、`GridActionSelfCheck.cs`、`GridP2SelfCheck.cs`、`CellCompareWindow.cs` 归 `Export/` |

`Grid/View/` 9、`Filtering/` 5、`Editing/` 7、`Export/` 9、`Actions/` 12、`Columns/` 7、`SelfChecks/` 4。

### 2.4 `Desktop/Workspace` → 6 个子目录

| 子目录 | 迁移文件 |
| --- | --- |
| `Workspace/Bookmarks/` | `BookmarksListView.cs`、`BookmarkTypeManagerPanel.cs`、`BookmarkTypeModel.cs`、`BookmarkMnemonic.cs`、`MnemonicBookmarkWindow.cs`、`FavoritesModel.cs`、`FavoritesToolWindow.cs` |
| `Workspace/Usage/` | `UsageResultModel.cs`、`UsageResultsPanel.cs`、`UsageTree.cs`、`UsageHighlight.cs`、`UsageSelfCheck.cs` |
| `Workspace/Search/` | `SearchPalette.cs`、`SearchContextModel.cs`、`OccurrenceFinder.cs`、`OccurrenceListWindow.cs`、`PaletteGroupNavigator.cs`、`SwitcherOverlay.cs`、`SwitcherSelection.cs` |
| `Workspace/Project/` | `ProjectViewModel.cs`、`ProjectViewPanel.cs`、`ProjectViewSelfCheck.cs`、`ShellWindow.Ws4.cs`、`WorkspaceWs4SelfCheck.cs` |
| `Workspace/History/` | `HistoryPanel.cs`、`FileHistoryWindow.cs`、`DataSourceHistoryPanel.cs`、`NavigationHistory.cs`、`SharedObjectHistory.cs`、`AuditPanel.cs` |
| `Workspace/Changesets/` | `ChangesetModel.cs`、`ChangesetPanel.cs`、`ClipboardText.cs`、`B1SelfCheck.cs` |

### 2.5 `Desktop/Connections` → 4 个子目录

| 子目录 | 迁移文件 |
| --- | --- |
| `Connections/Dialog/` | `ConnectDialog*.cs`（12）、`PageTabStrip.cs` |
| `Connections/Wizard/` | `NewDataSourceWizard.cs`、`NewDataSourceWizardModel.cs`、`DataSourceWizardPersistence.cs`、`ProviderBrand.cs`、`DemoSeeder.cs` |
| `Connections/List/` | `DataSourceSettingsPage.cs`、`LinkedDataSourcePanel.cs`、`EmptyStatePanel.cs`、`EmptyStateLinks.cs`、`ConfigPackWindow.cs` |
| `Connections/SelfChecks/` | `Conn3SelfCheck.cs`、`DataSourceWizardSelfCheck.cs` |

## 3. 分层与扩展规则（落地检查项）

1. `DataSurf.Abstractions` 只放契约、方言元数据、结果类型；不得 `using Avalonia.*`，不得引用任何 `Providers.*`。
2. `Providers/*` 不得引用 `DataSurf.Desktop`；`Core` 不得出现 `if (provider == "postgres")` 这类单库分支，方言差异一律走能力描述对象（`SqlCapabilities` 或同等）与策略接口。
3. 新增数据库只允许「实现契约 + 组合根注册」，UI 层禁止新增 `switch (provider)`。
4. 连接 / 执行 / 元数据 / 导出各自独立接口；DI 统一在组合根，禁止 service locator 与静态可变全局状态。
5. 架构测试（`tests/DataSurf.Architecture.Tests`，用 NetArchTest 或基于 `MetadataLoadContext` 的等效实现）锁四条：Abstractions 不依赖 Avalonia/Providers；Providers 不依赖 Desktop；Core 不依赖 Providers；Desktop 不得被任何下层引用。
6. 目录规模测试：扫描 `src/**`，任一目录 `.cs` > 20 即失败，输出违规目录清单（防回涨）。
7. 文件行数与方法长度门槛以 `docs/code-layout.md` 为准；嵌套 > 4 层：以 Roslyn 分析器或架构测试断言，先纳入 CI 为「警告必须清零」的清单，再转为失败。

## 4. 执行批次与冲突闸门

| 批次 | 内容 | 开跑前置条件 |
| --- | --- | --- |
| ARC-0 | 本文件 + 目录规模测试（只加测试，不动源码） | 无 |
| ARC-1 | `Grid/` 拆分（纯移动 + namespace/GlobalUsings 同步） | 网格三缺陷批次（`wt/p3-gridfix`）合并后 |
| ARC-2 | `Schema/` 拆分 | 无在跑的 Schema 批次 |
| ARC-3 | `Shell/` 拆分 | P4-1 设置页、i18n 批次合并后 |
| ARC-4 | `Workspace/` + `Connections/` 拆分 | P4-2 弹窗批次合并后 |
| ARC-5 | 架构测试四条依赖断言 + 分析器规则 | ARC-1..4 完成 |

硬规则：每批单独 PR；移动导致构建失败立即回滚该次移动；`dotnet format --verify-no-changes` 必须无输出；不改任何行为，只改位置与 namespace。

## 5. 盘点结论

- 超标 5 个目录、合计 269 个 `.cs`，占 `src` 的 66%，拆分后单目录最大 13（`Schema/Editors/Table/`）。
- 分层现状已满足「Abstractions 不放 UI」，但 `Core` 内仍有按方言的字符串判断（B5a/B7 新增的 Explain、DDL 生成），需在 ARC-5 前抽成能力描述对象，方案见 `docs/archive/datagrip-gap-plan.md` 的方言批次记录。
- 无 `Utils/Helpers/Common` 目录；`SharedObjectHistory.cs`（10 行）与 `TagSettingsBridge.cs`（14 行）属小壳文件，随所在子目录归位即可，不单独立目录。
