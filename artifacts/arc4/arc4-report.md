# ARC-4 目录拆分报告（DataSurf）

- 分支：`wt/arc4`（base `origin/main` @ `b9a792b`，已含 ARC-3 Shell 拆分）
- 起点 worktree：`C:\ds-wt-arc4`（`git worktree add C:\ds-wt-arc4 -b wt/arc4 origin/main`）
- 日期：2026-12-07
- 范围：白名单中剩余三条超限目录，按功能域拆到 ≤20 个 `.cs`/目录，并从白名单移出。
- 性质：纯搬移重构。除文件路径、`namespace` 声明、`using`/限定名与测试内文件路径外，未改业务逻辑；公开 API 名称不变。

## 1. 结论摘要

| 目录 | 拆前直接 `.cs` | 拆后根目录直接 `.cs` | 子目录（直接 `.cs` 数） | 状态 |
| --- | ---: | ---: | --- | --- |
| `src/DataSurf.Desktop/Workspace` | 35 | 3 | Bookmarks 5 · Changeset 2 · Favorites 2 · History 6 · ProjectView 2 · Search 9 · SelfChecks 4 · Switcher 2 | 达标，已移出白名单 |
| `src/DataSurf.Desktop/Connections` | 32 | 0 | Dialog 15 · Profiles 7 · SelfChecks 5 · Testing 1 · Wizard 4 | 达标，已移出白名单 |
| `src/DataSurf.Core/Schema` | 23 | 0 | Batch 1（既有）· Ddl 7 · Dependency 5 · Diff 4 · Migration 1（既有）· Model 5 · Sync 1（既有）· Usage 5 | 达标，已移出白名单 |

- 搬移文件合计 **87** 个（Workspace 32 + Connections 32 + Schema 23），`git diff -M --cached` 全部识别为 `R` 重命名，无拆分分部类（split_partials = 0）。
- 白名单 `tests/DataSurf.Architecture.Tests/dirs-allowed-over-limit.txt` 三条全部删除；未调大软上限（仍为 20），未新增任何白名单条目。
- 门禁：构建 0 警告 0 错误；测试 **734 通过 / 0 失败**；`dotnet format --verify-no-changes` 干净。

## 2. 拆分前后计数表

### 2.1 `DataSurf.Desktop/Workspace`（拆前 35，平铺无子目录）

| 位置 | 拆前 | 拆后 |
| --- | ---: | ---: |
| 根目录（直接 `.cs`） | 35 | 3 |
| `Bookmarks/` | — | 5 |
| `Favorites/` | — | 2 |
| `Changeset/` | — | 2 |
| `History/` | — | 6 |
| `ProjectView/` | — | 2 |
| `Search/` | — | 9 |
| `Switcher/` | — | 2 |
| `SelfChecks/` | — | 4 |
| **合计** | **35** | **35** |

### 2.2 `DataSurf.Desktop/Connections`（拆前 32，平铺无子目录）

| 位置 | 拆前 | 拆后 |
| --- | ---: | ---: |
| 根目录（直接 `.cs`） | 32 | 0 |
| `Dialog/` | — | 15 |
| `Wizard/` | — | 4 |
| `Profiles/` | — | 7 |
| `Testing/` | — | 1 |
| `SelfChecks/` | — | 5 |
| **合计** | **32** | **32** |

### 2.3 `DataSurf.Core/Schema`（拆前根目录 23；既有子目录 Batch 1 / Ddl 1 / Dependency 2 / Migration 1 / Sync 1）

| 位置 | 拆前 | 拆后 |
| --- | ---: | ---: |
| 根目录（直接 `.cs`） | 23 | 0 |
| `Batch/`（既有，未动） | 1 | 1 |
| `Ddl/`（既有目录，并入 6 个） | 1 | 7 |
| `Dependency/`（既有目录，并入 3 个） | 2 | 5 |
| `Migration/`（既有，未动） | 1 | 1 |
| `Sync/`（既有，未动） | 1 | 1 |
| `Diff/`（新增） | — | 4 |
| `Model/`（新增） | — | 5 |
| `Usage/`（新增） | — | 5 |
| **合计** | **29** | **29** |

## 3. 文件 → 新目录归属清单

### 3.1 `Workspace`

**根目录保留（3，namespace 不变）**
- `AuditPanel.cs`
- `ClipboardText.cs`
- `ShellWindow.Ws4.cs`（例外：`ShellWindow` 分部类，namespace 保持 `DataSurf.Desktop.Shell.Chrome`，见 §7）

**`Bookmarks/`（5）**
- `BookmarkMnemonic.cs`
- `BookmarksListView.cs`
- `BookmarkTypeManagerPanel.cs`
- `BookmarkTypeModel.cs`
- `MnemonicBookmarkWindow.cs`

**`Favorites/`（2）**
- `FavoritesModel.cs`
- `FavoritesToolWindow.cs`

**`Changeset/`（2）**
- `ChangesetModel.cs`
- `ChangesetPanel.cs`

**`History/`（6）**
- `DataSourceHistoryPanel.cs`
- `FileHistoryWindow.cs`
- `HistoryPanel.cs`
- `LocalHistoryWindow.cs`
- `NavigationHistory.cs`
- `SharedObjectHistory.cs`

**`ProjectView/`（2）**
- `ProjectViewModel.cs`
- `ProjectViewPanel.cs`

**`Search/`（9）**
- `OccurrenceFinder.cs`
- `OccurrenceListWindow.cs`
- `PaletteGroupNavigator.cs`
- `SearchContextModel.cs`
- `SearchPalette.cs`
- `UsageHighlight.cs`
- `UsageResultModel.cs`
- `UsageResultsPanel.cs`
- `UsageTree.cs`

**`Switcher/`（2）**
- `SwitcherOverlay.cs`
- `SwitcherSelection.cs`

**`SelfChecks/`（4）**
- `B1SelfCheck.cs`
- `ProjectViewSelfCheck.cs`
- `UsageSelfCheck.cs`
- `WorkspaceWs4SelfCheck.cs`

### 3.2 `Connections`

**`Dialog/`（15，`ConnectDialog` 全部分部同目录同命名空间）**
- `ConnectDialog.cs`
- `ConnectDialog.Advanced.cs`
- `ConnectDialog.DriverInfo.cs`
- `ConnectDialog.Form.cs`
- `ConnectDialog.General.cs`
- `ConnectDialog.List.cs`
- `ConnectDialog.Options.cs`
- `ConnectDialog.Schemas.cs`
- `ConnectDialog.Security.cs`
- `ConnectDialog.Test.cs`
- `ConnectDialog.TestConnection.cs`
- `ConnectDialog.Transport.cs`
- `ConnectDialog.Validation.cs`
- `CustomDriverDialog.cs`
- `ConfigPackWindow.cs`

**`Wizard/`（4）**
- `NewDataSourceWizard.cs`
- `NewDataSourceWizardModel.cs`
- `DataSourceWizardPersistence.cs`
- `DataSourcePromptWindow.cs`

**`Profiles/`（7）**
- `DataSourceSettingsPage.cs`
- `LinkedDataSourcePanel.cs`
- `ProviderBrand.cs`
- `DataSourcePickerWindow.cs`
- `EmptyStatePanel.cs`
- `EmptyStateLinks.cs`
- `PageTabStrip.cs`

**`Testing/`（1）**
- `DemoSeeder.cs`

**`SelfChecks/`（5）**
- `Conn3SelfCheck.cs`
- `DataSourceWizardSelfCheck.cs`
- `Dlg2SelfCheck.cs`
- `Dsrc2SelfCheck.cs`
- `DsrcSecSelfCheck.cs`

### 3.3 `Core/Schema`

**`Ddl/`（并入 6；既有 `ObjectDdlExporter.cs` 保留）**
- `TableDdlGenerator.cs`
- `InsertTemplateGenerator.cs`
- `SqlScriptTemplates.cs`
- `ExpressionTransforms.cs`
- `AlterationService.cs`
- `ScriptImport.cs`

**`Dependency/`（并入 3；既有 `DepGraph.cs`、`DependencyGraphService.cs` 保留）**
- `SchemaDependencies.cs`
- `SchemaRoutineDependencies.cs`
- `ReferencingRows.cs`

**`Diff/`（新增 4）**
- `SchemaCompare.cs`
- `SchemaDiff.cs`
- `SchemaDdlDiff.cs`
- `SchemaActions.cs`

**`Model/`（新增 5）**
- `SchemaDefinition.cs`
- `ColorRule.cs`
- `ObjectTagKeys.cs`
- `ResolutionScope.cs`
- `NameMatcher.cs`

**`Usage/`（新增 5）**
- `SchemaUsage.cs`
- `UsageClassifier.cs`
- `UsageSearch.cs`
- `UsageTextScanner.cs`
- `DefinitionSearch.cs`

## 4. namespace 改动清单

namespace 跟随目录；除 §7 例外文件外，搬移文件的命名空间按下表整体替换。

### 4.1 `Workspace`

| 旧 namespace | 新 namespace | 文件数 |
| --- | --- | ---: |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.Bookmarks` | 5 |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.Favorites` | 2 |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.Changeset` | 2 |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.History` | 6 |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.ProjectView` | 2 |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.Search` | 9 |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.Switcher` | 2 |
| `DataSurf.Desktop.Workspace` | `DataSurf.Desktop.Workspace.SelfChecks` | 4 |

### 4.2 `Connections`

| 旧 namespace | 新 namespace | 文件数 |
| --- | --- | ---: |
| `DataSurf.Desktop.Connections` | `DataSurf.Desktop.Connections.Dialog` | 15 |
| `DataSurf.Desktop.Connections` | `DataSurf.Desktop.Connections.Wizard` | 4 |
| `DataSurf.Desktop.Connections` | `DataSurf.Desktop.Connections.Profiles` | 7 |
| `DataSurf.Desktop.Connections` | `DataSurf.Desktop.Connections.Testing` | 1 |
| `DataSurf.Desktop.Connections` | `DataSurf.Desktop.Connections.SelfChecks` | 5 |

### 4.3 `Core/Schema`

| 旧 namespace | 新 namespace | 文件数 |
| --- | --- | ---: |
| `DataSurf.Core.Schema` | `DataSurf.Core.Schema.Ddl` | 6 |
| `DataSurf.Core.Schema` | `DataSurf.Core.Schema.Dependency` | 3 |
| `DataSurf.Core.Schema` | `DataSurf.Core.Schema.Diff` | 4 |
| `DataSurf.Core.Schema` | `DataSurf.Core.Schema.Model` | 5 |
| `DataSurf.Core.Schema` | `DataSurf.Core.Schema.Usage` | 5 |

### 4.4 引用方 `using` / 限定名同步

- `src/DataSurf.Desktop/GlobalUsings.cs`：按子命名空间放开全局 using；移除已空的根命名空间 `DataSurf.Desktop.Connections`，保留仍有 3 个文件的 `DataSurf.Desktop.Workspace`；新增 Core.Schema 各子命名空间全局 using。
- Core 层（无全局 using 文件）按文件补显式 `using`：
  - `Settings/UiSettings.cs`、`Settings/ColorSchemeShare.cs` → `Schema.Model`
  - `Connections/DemoDatabaseDefinition.cs` → `Schema.Ddl`
  - `Schema/Sync/SchemaSyncPlan.cs` → `Schema.Ddl`、`Schema.Diff`
  - `Schema/Ddl/AlterationService.cs`、`Schema/Ddl/SqlScriptTemplates.cs` → `Schema.Diff`
  - `Schema/Ddl/ObjectDdlExporter.cs` → `Schema.Model`
  - `Schema/Usage/UsageSearch.cs` → `Schema.Dependency`
  - `Schema/Usage/SchemaUsage.cs` → `Schema.Ddl`
- 全限定引用补入子命名空间段（如 `DataSurf.Core.Schema.ReferencingRows` → `DataSurf.Core.Schema.Dependency.ReferencingRows`；`DataSurf.Desktop.Connections.DataSourceSettingsPage` → `…Profiles.DataSourceSettingsPage`）。
- 测试项目按引用类型补子命名空间 `using`；`I18nAlignmentTests` 内硬编码的对话框文件路径同步到新位置。

## 5. 白名单 diff

文件：`tests/DataSurf.Architecture.Tests/dirs-allowed-over-limit.txt`

```diff
 #   1. 路径相对 src/，使用正斜杠；每行一个目录。
 #   2. ARC-1..4 拆分批次完成后，逐条把达标目录移出本名单；全部拆分完成后本文件清空。
 #   3. 已降到 ≤20 的条目若仍挂在名单里，架构测试会直接失败提醒移出。
-# 现状登记（2026-12-07 基线实测）：
-#   - 5 个 Desktop 目录对应 docs/architecture-review.md §1 超标清单，随 ARC-1..4 拆分移出。
-#   - DataSurf.Core/Schema 为本次实测新增超标（23 个），需在 Core 侧拆分后移出。
-DataSurf.Desktop/Workspace
-DataSurf.Desktop.Connections
-DataSurf.Core/Schema
+# 现状（2026-12-07 ARC-4 完成）：三条超标目录（Desktop/Workspace、Desktop/Connections、Core/Schema）
+# 均已按功能域拆分达标并移出本名单，名单当前为空；后续新增目录若超 20 个 .cs，须先拆分再登记。
```

- 三条超标目录全部删除；软上限仍为 20，未调大；未新增白名单条目；当前名单无非注释条目。

## 6. 门禁明细

| 门禁命令 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx --nologo -v q -m:1 -nodeReuse:false` | 已成功生成，**0 个警告，0 个错误** |
| `dotnet test DataSurf.slnx --nologo -v q -m:1 -nodeReuse:false` | **734 通过 / 0 失败 / 0 跳过** |
| `dotnet format DataSurf.slnx --verify-no-changes` | 干净，退出码 0 |

测试分项（与基线一致）：

| 测试程序集 | 通过 | 失败 | 跳过 | 合计 |
| --- | ---: | ---: | ---: | ---: |
| DataSurf.Architecture.Tests | 7 | 0 | 0 | 7 |
| DataSurf.ContractTests | 37 | 0 | 0 | 37 |
| DataSurf.Core.Tests | 408 | 0 | 0 | 408 |
| DataSurf.Providers.MySql.Tests | 17 | 0 | 0 | 17 |
| DataSurf.Providers.SqlServer.Tests | 15 | 0 | 0 | 15 |
| DataSurf.Sql.Structure.Tests | 62 | 0 | 0 | 62 |
| DataSurf.Ui.Tests | 188 | 0 | 0 | 188 |
| **合计** | **734** | **0** | **0** | **734** |

## 7. 非逻辑改动与例外说明

1. **分部类例外**：`Workspace/ShellWindow.Ws4.cs` 是 `internal sealed partial class ShellWindow`，与 `src/DataSurf.Desktop/Shell/Chrome/` 下的 `ShellWindow` 分部必须同命名空间。为保证分部合并，该文件**保留在 Workspace 根目录、namespace 保持 `DataSurf.Desktop.Shell.Chrome` 不变**，未跟随目录改名；此为搬移前即存在的跨目录分部归属，未改动其任何成员。
2. **`ConnectDialog` 分部**：13 个 `ConnectDialog.*` 分部连同主类一并归入 `Dialog/`，保持同一命名空间，未拆散到不同子目录。
3. **限定名 / 测试路径**：源码与测试中对搬移类型的全限定名、短前缀限定名补入子命名空间段；`I18nAlignmentTests.WiredDialogsHaveNoHardcodedCjk` 扫描清单内的文件路径更新到新位置。这些均为位置/命名空间同步，不含行为变更。
4. **冗余 using 清理**：拆分后失效的根命名空间 `using` 由 `dotnet format style --diagnostics IDE0005` 自动移除（未手删）；`dotnet format --verify-no-changes` 复核干净。
5. **未触碰**：既有子目录 `Schema/Batch`、`Schema/Migration`、`Schema/Sync` 及其文件未移动；未改任何方法体、表达式、公开类型/成员名称；未调整项目引用与依赖方向。
6. **悬空 using 复核**：构建 0 错误、format 校验干净，无残留指向已不存在命名空间的 using；无新增 IDE0005。

## 8. 校验证据

- `git diff -M --cached --name-status`：`R` 重命名 **87** 个，无 `A`/`D` 拆分分部。
- 目录规模守卫（Arch 7 项）通过：三条目录根目录直接 `.cs` 分别为 3 / 0 / 0，所有子目录 ≤20。
- 命名守卫通过：未出现 `Utils` / `Helpers` / `Common` 兜底目录。
- 依赖方向守卫通过：Core 未引用 Providers，Providers 未引用 Desktop，下层未引用 Desktop。
