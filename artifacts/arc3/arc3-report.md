# ARC-3 Shell 目录拆分报告

- 分支：`wt/arc3`（worktree `C:\ds-wt-arc3`），base `main`
- 开工基线 `039577e`；本批开发完成后多次 rebase 到最新 `origin/main`，最终基于 `976689f`（#35 GRID-PERF），链路并入 #31 DSRC-SEC、#32 i18n、#33 ARC-2、#34 EDIT-ADV、#35 GRID-PERF、#36 KEYMAP-HELP、#38 DATAEDIT-ADV
- 范围：`src/DataSurf.Desktop/Shell` 纯搬移拆分；不改任何行为
- 日期：2026-12-07

## 1. 拆前 / 拆后文件数

### 拆前（实测）

| 时点 | 目录 | `.cs` 数 |
| --- | --- | ---: |
| 开工基线 `039577e` | `DataSurf.Desktop/Shell`（根目录平铺） | 94 |
| rebase 到 `976689f`（#31/#34/#35/#36/#38 带入新增文件） | `DataSurf.Desktop/Shell`（根目录平铺） | 101 |

### 拆后（本批次实测，对 `976689f`）

| 子目录 | 职责 | `.cs` 数 | 命名空间 |
| --- | --- | ---: | --- |
| `Shell/Chrome/` | 主窗外壳、菜单/键盘/状态栏/停靠条、图标令牌配色主题、入口与资源缓存、i18n/内存/冒烟自检钩子分部 | 18 | `DataSurf.Desktop.Shell.Chrome` |
| `Shell/Editor/` | 编辑器宿主、控制台/输出动作分部（Chrome 命名空间）+ 输出客户端独立类型 | 17 | 分部 `.Chrome`；独立类型 `.Editor` |
| `Shell/Documents/` | 文档/会话生命周期、会话恢复、脚本目录导航 | 7 | `DataSurf.Desktop.Shell.Documents` |
| `Shell/Grid/` | 结果网格相关 `ShellWindow` 分部（物理归位，类型仍在 Chrome 命名空间） | 6 | `DataSurf.Desktop.Shell.Chrome` |
| `Shell/Navigation/` | 结构树/连接/内省/导航相关 `ShellWindow` 分部（物理归位，类型仍在 Chrome 命名空间） | 11 | `DataSurf.Desktop.Shell.Chrome` |
| `Shell/Settings/` | `SettingsWindow` 全部分部与键位模型 | 14 | `DataSurf.Desktop.Shell.Settings` |
| `Shell/Windows/` | 其余对话框/列表/帮助窗（信息/确认/提示/审批/动作/诊断/问题列表/状态栏/键位帮助） | 9 | `DataSurf.Desktop.Shell.Windows` |
| `Shell/SelfChecks/` | 各批自检类、性能/内存/冒烟 runner 与截图助手 | 19 | `DataSurf.Desktop.Shell.SelfChecks` |
| **合计** | | **101** | |

- 根目录 `Shell/` 残留 `.cs`：**0**。
- 每个直接子目录文件数均 ≤20（软上限），最大 `SelfChecks/` 20、`Editor/` 17。

### 分部类归属说明（关键约束）

`ShellWindow` 是一个含 **43 个分部**的主窗口类。C# 要求同一分部类的所有部分必须处于**同一命名空间**，否则不会合并（会被当成两个不同类型，成员全部找不到）。因此：

- 43 个 `ShellWindow` 分部（含文件名不以 `ShellWindow` 开头的 `ConsoleActions`、`ConsoleAdvActions`、`ConsoleViewActions`、`DialectParamActions`、`OutputClientActions`、`SwitcherFallbackCommands`、`UiMemoryHooks`、`UiSmokeHooks`）统一落在 `DataSurf.Desktop.Shell.Chrome` 命名空间；其中与网格/导航相关的部分按功能物理放入 `Grid/`、`Navigation/` 目录，编辑器相关部分放入 `Editor/`，但命名空间仍为 Chrome。
- `SettingsWindow` 12 个分部统一落在 `DataSurf.Desktop.Shell.Settings`。
- `Workspace/ShellWindow.Ws4.cs` 是 ShellWindow 的跨目录分部，命名空间同步对齐到 `DataSurf.Desktop.Shell.Chrome`（文件位置不动，属 ARC-4 边界）。

## 2. 文件归属清单

### `Chrome/`（18）
`ShellWindow.cs`、`ShellWindow.Layout.cs`、`ShellWindow.Menus.cs`、`ShellWindow.Keyboard.cs`、`ShellWindow.Status.cs`、`ShellWindow.ToolWindows.cs`、`ShellWindow.ToolWindows.B8.cs`、`ShellWindow.Switcher.cs`、`ShellWindow.I18n.cs`、`UiMemoryHooks.cs`、`UiSmokeHooks.cs`、`DockTabStrip.cs`、`Icons.cs`、`Tokens.cs`、`Palette.cs`、`ThemeManager.cs`、`DesktopShell.cs`、`ResourceCache.cs`

### `Editor/`（17）
编辑器宿主与控制台/输出动作分部（Chrome 命名空间）：`ShellWindow.Editor.cs`、`ShellWindow.EditorCaret.cs`、`ShellWindow.EditorTools.cs`、`ShellWindow.BookmarkLetters.cs`、`ShellWindow.Struct2.cs`、`ShellWindow.DiagnosticNav.cs`、`ShellWindow.LocalHistory.cs`、`ShellWindow.EditorFolding.cs`、`ShellWindow.EditorPair.cs`、`ShellWindow.EditorSnippets.cs`、`ConsoleActions.cs`、`ConsoleAdvActions.cs`、`ConsoleViewActions.cs`、`DialectParamActions.cs`、`OutputClientActions.cs`；独立类型（`.Editor` 命名空间）：`OutputClientPanel.cs`、`OutputClients.cs`

### `Documents/`（7）
`ShellWindow.Documents.cs`、`ShellWindow.DocumentFiles.cs`、`ShellWindow.Sessions.cs`、`SessionRecovery.cs`、`RecoveryWindow.cs`、`SessionsWindow.cs`、`ScriptDirectoryNavigator.cs`

### `Grid/`（6，ShellWindow 分部，Chrome 命名空间）
`ShellWindow.Grid4.cs`、`ShellWindow.GridOps.cs`、`ShellWindow.ResultEdit.cs`、`ShellWindow.ResultEdit.Dml.cs`、`ShellWindow.Results.cs`、`ShellWindow.P3.cs`

### `Navigation/`（11，ShellWindow 分部，Chrome 命名空间）
`ShellWindow.Tree.cs`、`ShellWindow.SchemaOps.cs`、`ShellWindow.Introspect.cs`、`ShellWindow.NavRest.cs`、`ShellWindow.Connections.cs`、`ShellWindow.Conn3.cs`、`ShellWindow.NewDataSource.cs`、`ShellWindow.ProjectView.cs`、`SwitcherFallbackCommands.cs`、`ShellWindow.Tree5b.cs`、`ShellWindow.DsLongTail.cs`

### `Settings/`（14）
`SettingsWindow.cs`、`SettingsWindow.Appearance.cs`、`SettingsWindow.Controls.cs`、`SettingsWindow.DataSources.cs`、`SettingsWindow.Diagnostics.cs`、`SettingsWindow.Draft.cs`、`SettingsWindow.Editor.cs`、`SettingsWindow.EditorFont.cs`、`SettingsWindow.GridExport.cs`、`SettingsWindow.Keymap.cs`、`SettingsWindow.KeymapModel.cs`、`SettingsWindow.Search.cs`、`SettingsWindow.SqlExecution.cs`、`SettingsWindow.Tree.cs`

### `Windows/`（9）
`ActionsWindow.cs`、`ApprovalWindow.cs`、`ConfirmWindow.cs`、`DiagnosticsWindow.cs`、`InfoWindow.cs`、`PromptWindow.cs`、`StatusWindow.cs`、`ProblemsListView.cs`、`KeymapHelpWindow.cs`

### `SelfChecks/`（19）
`BookmarksSelfCheck.cs`、`ConsoleRestSelfCheck.cs`、`ConsoleAdvSelfCheck.cs`、`ConsoleB7SelfCheck.cs`、`EditAdvSelfCheck.cs`、`GridPerfRunner.cs`、`KeymapHelpSelfCheck.cs`、`NavP2SelfCheck.cs`、`NavRestSelfCheck.cs`、`P3SmallSelfCheck.cs`、`Settings1SelfCheck.cs`、`ToolWindowSelfCheck.cs`、`Tree5bSelfCheck.cs`、`TreeP2SelfCheck.cs`、`Tree5bSnapshot.cs`、`UiMemoryRunner.cs`、`UiSmokeCapture.cs`、`UiSmokeRunner.cs`、`UiSmokeSteps.cs`

## 3. 引用同步改动

除 `git mv` 重命名外，仅以下文件做最小引用修正：

| 文件 | 改动 |
| --- | --- |
| `src/DataSurf.Desktop/GlobalUsings.cs` | 移除 `global using DataSurf.Desktop.Shell;`，按 Chrome/Editor/Documents/Settings/Windows/SelfChecks 子命名空间放开（Grid/Navigation 无独立类型，未单列全局 using）；rebase 时保留 #33 带入的 Schema 子命名空间 |
| `src/DataSurf/Program.cs` | 入口 `using` 改为 `DataSurf.Desktop.Shell.Chrome`（`DesktopShell` 归 Chrome） |
| `src/DataSurf.Desktop/Workspace/UsageSelfCheck.cs` | `ShellWindow` 别名指向 `.Shell.Chrome.ShellWindow` |
| `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs` | 跨目录分部命名空间对齐 `.Shell.Chrome` |
| `src/DataSurf.Desktop/Schema/SchemaTree.Ddl.cs` | 全限定 `PromptWindow` 指向 `.Shell.Windows.PromptWindow` |
| `src/DataSurf.Desktop/Schema/SchemaTree.Hierarchy.cs` | 全限定 `Icons` 指向 `.Shell.Chrome.Icons` |
| `src/DataSurf.Desktop/App.SelfChecks.Schema.cs` | 全限定 `ConfirmWindow` 指向 `.Shell.Windows.ConfirmWindow`；自检调度顺序与 flag 块未动 |
| `tests/DataSurf.Ui.Tests/GridP3Tests.cs` | `using` 改为 `.Shell.Chrome` |
| `tests/DataSurf.Ui.Tests/SettingsWindowTests.cs` | `using` 改为 `.Shell.Settings` |
| `tests/DataSurf.Ui.Tests/Settings1KeymapTests.cs` | `using` 改为 `.Shell.Settings` |
| `tests/DataSurf.Ui.Tests/KeymapHelpTests.cs` | `using` 由旧父 `.Shell` 改为 `.Shell.Settings` + `.Shell.Windows` |
| `tests/DataSurf.Ui.Tests/I18nAlignmentTests.cs` | 8 个已接线对话框 + `KeymapHelpWindow.cs` 硬编码路径跟随到 `Shell/Windows/`；rebase 时保留 #32 新增的 Workspace 面板路径 |
| `tests/DataSurf.Architecture.Tests/dirs-allowed-over-limit.txt` | 白名单移除 `DataSurf.Desktop/Shell` |

- `App.SelfChecks.*.cs` 系列（Desktop 根目录）未拆散；其调度顺序、flag 块与断言均未改动，仅随全局 using 解析到对应子命名空间。
- 搬移文件内未残留 `using DataSurf.Desktop.Shell;` 自引用；全仓无 `namespace DataSurf.Desktop.Shell;` 旧父命名空间声明。

### rebase 冲突合并说明

从基线 `039577e` rebase 到 `45eb1de` 时，4 个文件出现冲突，均按双方合并、未丢任一方改动：

| 冲突文件 | 合并处理 |
| --- | --- |
| `GlobalUsings.cs` | 同时保留 #33 的 Schema 子命名空间与本批 Shell 子命名空间；去掉父 `DataSurf.Desktop.Shell` / `DataSurf.Desktop.Schema` |
| `I18nAlignmentTests.cs` | 8 个 Shell 对话框走 `Windows/`，同时保留 #32 的 24 个 Workspace 面板路径 |
| `dirs-allowed-over-limit.txt` | 移除 `Desktop/Shell`；#33 已移除 Schema；保留 Workspace/Connections/Core/Schema |
| `ShellWindow.I18n.cs` | 保留 #32 的 `using DataSurf.Core.Localization;`，命名空间改 Chrome |

rebase 后后续批次在 Shell 根目录新增的文件本批一并归位：
- #34：3 个 `ShellWindow` 分部（`EditorFolding`/`EditorPair`/`EditorSnippets`）→ `Editor/`、命名空间 Chrome；`EditAdvSelfCheck.cs` → `SelfChecks/`、命名空间 SelfChecks。
- #35：`GridPerfRunner.cs`（网格性能自检 runner）→ `SelfChecks/`、命名空间 SelfChecks；`UiMemoryHooks.cs`、`UiSmokeHooks.cs` 为 ShellWindow 分部，归入 `Chrome/`。
- #36：`KeymapHelpWindow.cs`（含 `KeymapHelpEntry` 记录）→ `Windows/`、命名空间 Windows；`KeymapHelpSelfCheck.cs` → `SelfChecks/`、命名空间 SelfChecks。

## 4. 门禁结果

| 门禁 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx` | **0 警告 / 0 错误** |
| `dotnet test DataSurf.slnx` | **729 通过 / 0 失败 / 0 跳过**（Architecture 7、Sql.Structure 62、SqlServer 15、MySql 17、Core 408、Contract 37、Ui 183） |
| 架构目录规模守卫 | 7 项全绿；`Shell/` 及各子目录均 ≤20，白名单诚实性检查通过 |
| 单文件 ≤1000 行 | 通过（未新增/拆分大文件；全目录无超 1000 行文件） |
| `dotnet format whitespace --verify-no-changes` | 退出 0，无输出 |
| `dotnet format style --verify-no-changes` | 见下方遗留说明 |

### UI 冒烟（`tools/run-ui-smoke.ps1`，PG 探针，rebase 后当前树）

```
SMOKE step=connect ok=1 detail=version=PostgreSQL 19.0 ... user=postgres persisted=1
SMOKE step=connect-fail ok=1 detail=err=password authentication failed for user "postgres"
SMOKE step=tree ok=1 detail=objects=51 after=51 headers=63 menuOk=1 refreshEqual=1
SMOKE step=open-table ok=1 detail=rows=4 cols=2
SMOKE step=grid-sort ok=1 detail=asc=alpha,beta,delta,gamma desc=gamma,delta,beta,alpha none=alpha,beta,gamma,delta
SMOKE step=grid-filter ok=1 detail=total=4 filtered=1 restored=4
SMOKE step=grid-edit ok=1 detail=original=alpha afterCommit=alpha-committed afterRevert=alpha-committed
SMOKE step=settings ok=1 detail=rowHeight=34 connectTimeout=30 theme=dark
SMOKE step=console ok=1 detail=run=1 cancelStopped=1 cancelMs=343 planRows=1
SMOKE step=error ok=1 detail=err=Failed to connect to 10.0.0.10:59999
SMOKE total=10 pass=10 fail=0
```

主窗正常启动、连接探针库、结构树/表数据/网格排序筛选编辑/设置页/控制台/错误导航链路全部跑通。冒烟产物：`artifacts/ui-smoke/20261207-arc3-final/`。

### style 遗留（非本批改动，不在本 PR 修）

`dotnet format style` 剩 4 条 IDE0005（多余 using），均为后续批次带入，本批未触碰：

- `src/DataSurf.Desktop/Grid/View/ResultGridView.cs`（ARC-1/Grid 拆分带入）
- `src/DataSurf.Desktop/Grid/SelfChecks/DataEditAdvSelfCheck.cs`（#38 DATAEDIT-ADV 带入）
- `src/DataSurf.Desktop/Editors/EditorPairRenderer.cs`、`src/DataSurf.Desktop/Shell/Editor/ShellWindow.EditorPair.cs`（#34 EDIT-ADV 带入）

本批搬移文件除上述后续批次新文件外 style 校验零告警。

## 5. 白名单差异

`tests/DataSurf.Architecture.Tests/dirs-allowed-over-limit.txt`（对比 `45eb1de`）：

```diff
-DataSurf.Desktop/Shell
 DataSurf.Desktop/Workspace
 DataSurf.Desktop/Connections
 DataSurf.Core/Schema
```

未调大目录上限；其余超标目录留待对应批次拆分后逐条移出。

## 6. 行为改动声明

**无行为改动。** 本批为纯目录搬移：
- 101 个文件除命名空间行外，内容零改动；
- 未改方法体、未调整装配、未增删类型；自检调度顺序与 flag 块原样保留；
- 构建、全量测试与 UI 冒烟在搬移后通过。

搬移过程中未暴露需要在本批修复的真实缺陷。

## 7. 遗留给后续批次

1. **ARC-4（Workspace / Connections 拆分）**：`Workspace` 34、`Connections` 25 仍超标；`Workspace/ShellWindow.Ws4.cs` 作为 ShellWindow 跨目录分部，ARC-4 拆 Workspace 时需继续保持其命名空间与 `Shell.Chrome` 一致。
2. **ARC-5**：`Core/Schema` 23 仍挂白名单；分层四条依赖断言与 Roslyn 分析器规则待落地。
3. `Grid/`、`Navigation/` 目录当前只承载 ShellWindow 分部（共享 Chrome 命名空间）；后续若在这些功能域新增独立类型，可再补对应子命名空间。
4. Agent 工程 2 条既有 IDE0005、#34 带入的 2 条 IDE0005 留待清理批次，本批未触碰。
