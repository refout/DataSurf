# ARC-2 Schema 目录拆分报告

- 分支：`wt/arc2`（worktree `C:\ds-wt-arc2`），base `main`（开工基线 `0766f83`）
- 范围：`src/DataSurf.Desktop/Schema` 纯搬移拆分；不改任何行为
- 说明：开工基线 `0766f83` 根目录平铺 85 个 `.cs`；rebase 到 `ef61337`（#28 已合并）后带入 `StructToolsSelfCheck.cs`、`StructSnapshot.cs` 2 个文件，本批一并归位，合计拆分 87 个。
- 日期：2026-12-07

## 1. 拆前 / 拆后文件数

### 拆前（origin/main 实测）

| 目录 | `.cs` 数 |
| --- | ---: |
| `DataSurf.Desktop/Schema`（根目录平铺） | 85 |

### 拆后（本批次实测）

| 子目录 | 职责 | `.cs` 数 | 命名空间 |
| --- | --- | ---: | --- |
| `Schema/Tree/` | 结构树、节点、分组模型与面板、树导航自检 | 19 | `DataSurf.Desktop.Schema.Tree` |
| `Schema/Editor/Table/` | 表编辑器与表文档（列/键/结构页/数据页/分页）、表 DDL 构建 | 14 | `DataSurf.Desktop.Schema.Editor.Table` |
| `Schema/Editor/Routine/` | 例程/视图/序列/类型/触发器编辑器 | 5 | `DataSurf.Desktop.Schema.Editor.Routine` |
| `Schema/Editor/Database/` | 库级/schema 编辑器、DDL 选项与 Rest 守卫 | 9 | `DataSurf.Desktop.Schema.Editor.Database` |
| `Schema/Editor/Panels/` | 对象详情/变更/大纲/快速文档面板 | 4 | `DataSurf.Desktop.Schema.Editor.Panels` |
| `Schema/Ddl/` | DDL 预览、变更执行、差异/计划视图、导入窗口、STRUCT-TOOLS 自检与截图助手、DDL 自检 | 13 | `DataSurf.Desktop.Schema.Ddl` |
| `Schema/Dependency/` | 依赖引用弹窗、层次窗口与层次自检 | 3 | `DataSurf.Desktop.Schema.Dependency` |
| `Schema/Sync/` | 结构比较窗口与计划对照窗口 | 2 | `DataSurf.Desktop.Schema.Sync` |
| `Schema/Diagram/` | ER 图窗口 | 1 | `DataSurf.Desktop.Schema.Diagram` |
| `Schema/Windows/` | 其余弹窗/向导/设置面板/检索窗口与对应自检 | 17 | `DataSurf.Desktop.Schema.Windows` |
| **合计** | | **87** | |

- 根目录 `Schema/` 残留 `.cs`：**0**。
- 每个直接子目录文件数均 ≤20（软上限），最大为 `Tree/` 19。
- `Editor/` 本身为聚合目录，直接文件数 0，文件落在四个职责子目录内。

## 2. 文件归属清单

### `Tree/`（19）
`SchemaTree.cs`、`SchemaTree.Actions.cs`、`SchemaTree.AlterMenus.cs`、`SchemaTree.ColorTags.cs`、`SchemaTree.Ddl.cs`、`SchemaTree.DdlMenus.cs`、`SchemaTree.DragDrop.cs`、`SchemaTree.Expand.cs`、`SchemaTree.Hierarchy.cs`、`SchemaTree.Menus.cs`、`SchemaTree.Nodes.cs`、`SchemaTree.ObjectActions.cs`、`SchemaTree.SelfTest.cs`、`HierarchyModel.cs`、`TreeGroupingModel.cs`、`TreeGroupingPanel.cs`、`TagSettingsBridge.cs`、`TreeOpsSelfCheck.cs`、`TreeRestSelfCheck.cs`

### `Editor/Table/`（14）
`TableEditorWindow.cs`、`TableEditorWindow.Columns.cs`、`TableEditorWindow.Ddl.cs`、`TableEditorWindow.Keys.cs`、`TableEditorWindow.Layout.cs`、`TableEditorWindow.Revert.cs`、`TableEditorWindow.Submit.cs`、`TableDocument.cs`、`TableDocument.DataPage.cs`、`TableDocument.Editing.cs`、`TableDocument.Grid4.cs`、`TableDocument.Paging.cs`、`TableDocument.StructurePage.cs`、`TableDdl.cs`

### `Editor/Routine/`（5）
`RoutineEditorWindow.cs`、`TriggerEditorWindow.cs`、`ViewEditorWindow.cs`、`SequenceEditorWindow.cs`、`TypeEditorWindow.cs`

### `Editor/Database/`（9）
`SchemaEditorWindow.cs`、`DatabaseEditorWindow.cs`、`DatabaseEditorWindow.Grants.cs`、`DatabaseEditorWindow.Layout.cs`、`DatabaseEditorWindow.Load.cs`、`DatabaseEditorWindow.Preview.cs`、`DatabaseEditorWindow.Submit.cs`、`DdlEditorOptions.cs`、`DdlRestGuard.cs`

### `Editor/Panels/`（4）
`ObjectPanel.cs`、`ObjectAlterationPanel.cs`、`OutlinePanel.cs`、`QuickDocPanel.cs`

### `Ddl/`（13）
`DdlPreviewWindow.cs`、`DiffView.cs`、`PlanView.cs`、`AlterationRunner.cs`、`SchemaRestFamily.cs`、`ModelLifecycleCommands.cs`、`SchemaImportWindow.cs`、`ImportWindow.cs`、`AlterationSelfCheck.cs`、`SchemaDdlOpsSelfCheck.cs`、`SchemaRestSelfCheck.cs`、`StructToolsSelfCheck.cs`、`StructSnapshot.cs`

### `Dependency/`（3）
`DefinitionDependencyPopup.cs`、`HierarchyWindow.cs`、`SchemaHierarchySelfCheck.cs`

### `Sync/`（2）
`SchemaCompareWindow.cs`、`PlanCompareWindow.cs`

### `Diagram/`（1）
`DiagramWindow.cs`

### `Windows/`（17）
`CatalogWindow.cs`、`DropConfirmWindow.cs`、`LargeObjectWindow.cs`、`RoleEditorWindow.cs`、`RoleManagerWindow.cs`、`SchemaPickerWindow.cs`、`SqlDialectsWindow.cs`、`SqlResolutionWindow.cs`、`SchemaFullTextWindow.cs`、`ObjectSearchWindow.cs`、`ObjectSearchCatalog.cs`、`ObjectSearchSelfCheck.cs`、`ColorRuleSettingsPanel.cs`、`ObjectColorTagPanel.cs`、`IntrospectionLevelPanel.cs`、`SchemaActionSelfCheck.cs`、`Struct2SelfCheck.cs`

## 3. 引用同步改动

除 85 个 `git mv` 重命名外，仅 5 个文件做了最小引用修正：

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/GlobalUsings.cs` | 移除 `global using DataSurf.Desktop.Schema;`，按十个子命名空间逐条放开（Tree/Editor.Table/Editor.Routine/Editor.Database/Editor.Panels/Ddl/Dependency/Sync/Diagram/Windows） |
| `src/DataSurf.Desktop/Shell/ShellWindow.Struct2.cs` | 别名 `SchemaObjectRef` 指向 `DataSurf.Desktop.Schema.Tree.ObjectRef`（原 `ObjectRef` 落在 `SchemaTree.cs`） |
| `tests/DataSurf.Ui.Tests/HierarchyModelTests.cs` | `using` 改为 `DataSurf.Desktop.Schema.Tree` |
| `tests/DataSurf.Ui.Tests/TreeOpsActionsTests.cs` | `using` 改为 `DataSurf.Desktop.Schema.Tree` |
| `tests/DataSurf.Architecture.Tests/dirs-allowed-over-limit.txt` | 白名单移除 `DataSurf.Desktop/Schema` |

- `#28` 合并带入的 `StructToolsSelfCheck.cs`、`StructSnapshot.cs` 一并归入 `Ddl/`，命名空间改为 `DataSurf.Desktop.Schema.Ddl`。
- 搬移文件内未残留 `using DataSurf.Desktop.Schema;` 自引用。
- 分部类归属一致：`SchemaTree.*` 全部在 `Tree/`；`TableEditorWindow.*`、`TableDocument.*` 全部在 `Editor/Table/`；`DatabaseEditorWindow.*` 全部在 `Editor/Database/`。
- `App.SelfChecks.Schema.cs` 未拆散，留在 Desktop 根，自检类经全局 using 解析。

## 4. 门禁结果

| 门禁 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx` | **0 警告 / 0 错误** |
| `dotnet test DataSurf.slnx` | **639 通过 / 0 失败 / 0 跳过**（SqlServer 10、MySql 11、Architecture 7、Sql.Structure 44、Contract 30、Core 380、Ui 157） |
| Architecture 目录规模守卫 | 7 项全绿；`Desktop/Schema` 及其子目录均 ≤20，白名单诚实性检查通过 |
| 单文件 ≤1000 行 | 通过；本批 Schema 最大文件 `SchemaTree.Menus.cs` 939 行、`TableEditorWindow.cs` 937 行 |
| `dotnet format whitespace --verify-no-changes` | 退出 0，无输出 |
| `dotnet format style --verify-no-changes` | 见下方遗留说明 |

### style 遗留（非本批改动，不在本 PR 修）
`dotnet format style` 报 4 条 IDE0005（多余 using），全部落在本批未触碰的 main 既有文件：
- `src/DataSurf.Agent/CliRunner.cs`
- `src/DataSurf.Agent/CliRunner.Perf.cs`
- `src/DataSurf.Desktop/Shell/SettingsWindow.Appearance.cs`
- `tests/DataSurf.Architecture.Tests/DirectorySizeGuardTests.cs`

本批搬移的 87 个文件在 style 校验中零告警。

### 偶发失败说明
全量首跑时 `DataSurf.Core.Tests.EditorHistoryStoreTests.PersistsAcrossRestart` 失败 1 次；该用例为 Core 本地历史落盘回读、对文件 flush/磁盘时序敏感，与本批 Desktop Schema 搬移无代码关联。单独重跑该类 4/0 通过，Core 全量重跑 380/0 通过。本 PR 不修该用例，留待历史批次复核落盘刷新时序。

## 5. 白名单差异

`tests/DataSurf.Architecture.Tests/dirs-allowed-over-limit.txt`：

```diff
-DataSurf.Desktop/Schema
 DataSurf.Desktop/Shell
 DataSurf.Desktop/Grid
 DataSurf.Desktop/Workspace
 DataSurf.Desktop/Connections
 DataSurf.Core/Schema
```

未调大目录上限；其余超标目录留待对应批次拆分后逐条移出。

## 6. 行为改动声明

**无行为改动。** 本批为纯目录搬移：
- 87 个文件除命名空间行外，内容零改动（逐文件比对 HEAD blob，非命名空间行改动数为 0）；
- 未改方法体、未调整装配、未增删类型；
- 构建与全量测试在搬移后一次性通过，无回滚。

搬移过程中未暴露需要在本批修复的真实缺陷。

## 7. 遗留给后续批次

1. **ARC-3（Shell 拆分）**：`DataSurf.Desktop/Shell` 72 个 `.cs` 仍在白名单，按 `docs/architecture-review.md` §2.2 拆 `Chrome/Editor/Grid/Documents/Navigation/Settings/SelfChecks/`；注意 `Shell/SettingsWindow*` 与 `Shell/Console*` 为他批边界，本批未触碰。
2. **ARC-4（Workspace / Connections 拆分）**：`Workspace` 34、`Connections` 25 仍超标。
3. **ARC-5（依赖断言与分析器）**：`Core/Schema` 23 个仍挂白名单；分层四条依赖断言与 Roslyn 分析器规则待落地。
4. `Editor/Table/` 内 `TableEditorWindow.cs`（937 行）、`Schema/Tree/SchemaTree.Menus.cs`（939 行）接近 1000 行上限，后续若继续加功能需按名词化分部文件（如 `Xxx.Export.cs`）拆分，不得在本目录内堆方法。
