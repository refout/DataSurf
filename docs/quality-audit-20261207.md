# DataSurf 代码质量审计清单（2026-12-07）

只读审计，未改动任何产品代码，未提交、未开 PR。判定口径以 `docs/comment-conventions.md`、`docs/code-layout.md` 为准。

## 范围与方法

- 扫描范围：`src/DataSurf.Core`、`src/DataSurf.Desktop`、`src/DataSurf.Abstractions`、`src/DataSurf.Desktop.SelfChecks`、`tests/`；`bin/`、`obj/`、`*.g.cs` 生成文件不计入。
- 手段：rg / PowerShell 文本扫描 + 人工逐条复核；未跑 `dotnet build` / `dotnet test`。
- 每条均有实测证据；同文件多条合并一行。硬编码中文属 i18n 专项，本清单不列。
- 规模口径：新文件 600 行 / 存量宽限 1000 行；单类型 1500 行；单方法 60 行，`Build*` 100 行。

## 整改清单（按优先级排序）

| 问题ID | 文件:行 | 类别 | 实测证据 | 建议动作 | 预估风险 |
| --- | --- | --- | --- | --- | --- |
| Q-01 | src/DataSurf.Core/Tunneling/SshTunnel.cs:77-78 | 质量坑·阻塞 | `connectTask.Wait(cancellationToken);` 紧接 `connectTask.GetAwaiter().GetResult();`，同步等待异步连接 | 链路改 `await`；若必须保留同步边界，注释写明阻塞理由与取消口径 | 中：SSH 连接路径，改异步波及调用方 |
| Q-02 | src/DataSurf.Desktop/Shell/Navigation/ShellWindow.Tree.cs:34,709；ShellWindow.ProjectView.cs:28；ShellWindow.NavRest.cs:119；ShellWindow.BookmarkLetters.cs:93；ShellWindow.ResultEdit.cs:36；Grid/Actions/CopyTableWindow.cs:255；Shell/Settings/SettingsWindow.cs:280 | 质量坑·async void | 8 处 `async void`；除 ShellWindow.Tree.cs:34 有 try/catch 回写状态栏外，其余 7 处异常未就地收住 | 非事件处理器改 `async Task`；两个事件处理器补 try/catch 并回写状态栏 | 中：需逐一确认调用点不依赖 void 返回 |
| Q-03 | src/DataSurf.Core/Diagnostics/Log.cs:60；CrashReporter.cs:77；DiagnosticsPackage.cs:89 | 质量坑·静默空 catch | 三处 `catch (UnauthorizedAccessException){}` / `catch (IOException){}` 体为空、无注释；同文件兄弟 catch 均有回退说明 | 补回退口径注释或落一条诊断，与兄弟 catch 对齐 | 低：清理路径，不影响主流程 |
| Q-04 | Shell/Grid/ShellWindow.Results.cs:1（982）；DataSurf.Desktop.SelfChecks/App/App.SelfChecks.Schema.cs:1（982）；Grid/View/ResultGridView.Interaction.cs:1（973）；Shell/Navigation/ShellWindow.SchemaOps.cs:1（965）；Shell/Documents/ShellWindow.Documents.cs:1（961）；Shell/Documents/ShellWindow.Sessions.cs:1（961）；Shell/Chrome/ShellWindow.Layout.cs:1（945）；Shell/Chrome/ShellWindow.Menus.cs:1（940）；Schema/Tree/SchemaTree.Menus.cs:1（938）；Schema/Editor/Table/TableEditorWindow.cs:1（937）；Grid/View/ResultGridView.cs:1（913）；Core/Settings/UiSettings.cs:1（902） | 规模·文件接近上限 | 12 个文件 >900 行，逼近存量 1000 行宽限；最大 982 行 | 按职责继续拆 partial；优先 UiSettings 与 ResultGridView.Interaction | 中：拆分需保持分部间共享状态不丢 |
| Q-05 | Schema/Editor/Table/TableDdl.cs:1（780）；Schema/Editor/Routine/TriggerEditorWindow.cs:1（763）；ViewEditorWindow.cs:1（695）；TypeEditorWindow.cs:1（688）；RoutineEditorWindow.cs:1（687）；SequenceEditorWindow.cs:1（654）；Workspace/ProjectView/ProjectViewPanel.cs:1（724）；Schema/Editor/Panels/ObjectPanel.cs:1（683）；Core/Console/PlanTreeParser.cs:1（638）；Grid/Export/ResultGridViewExtraFormats.cs:1（667） | 规模·文件超限（600–900） | 10 个文件 600–900 行，未在 code-layout §4 拆分登记内；Routine 家族五窗各占一文件 | Routine 家族先抽公共骨架（见 Q-12）；其余按面板/页面拆 partial | 中：需先核对既有分部边界 |
| Q-06 | Shell/Chrome/ShellWindow.Menus.cs:18（BuildMenu 679）；Schema/Tree/SchemaTree.Menus.cs:410（BuildObjectMenu 504）、:218（BuildContainerMenu 158）；Grid/View/ResultGridView.Interaction.cs:235（BuildContextMenu 485）；Shell/Chrome/ShellWindow.Layout.cs:509（BuildLeftPanel 177）、:711（BuildWorkArea 116）；Grid/Filtering/ResultGridView.Filter.cs:255（BuildValueFilterPanel 159）；Connections/Dialog/ConnectDialog.cs:503（BuildProfile 152）；Shell/Editor/ShellWindow.EditorTools.cs:106（BuildFindBar 140）；Schema/Editor/Database/DatabaseEditorWindow.Preview.cs:37（BuildStatements 140）；Shell/Grid/ShellWindow.GridOps.cs:150（BuildResultPanel 138）；Schema/Windows/CatalogWindow.cs:52（BuildLayout 136）；Schema/Editor/Routine/TypeEditorWindow.cs:451（BuildSql 135）；Grid/View/ResultGridView.Rendering.cs:74（BuildHeader 120） | 规模·Build* 方法超限 | 14 个 `Build*` 方法超 100 行上限；最大 BuildMenu 679 行 | 菜单/面板按分组抽局部构建方法或落到分部文件 | 中：菜单顺序与回调挂载需回归核对 |
| Q-07 | Shell/Chrome/ShellWindow.Keyboard.cs:45（OnKeyDown 407）；Core/Settings/UiSettings.cs:246（Load 322）、:735（Save 161）；Shell/Navigation/ShellWindow.Connections.cs:13（ShowDatabasePickerAsync 176）、:192（EditConnectionAsync 175）；Shell/Navigation/ShellWindow.Tree.cs:180（OpenSearch 172）；Shell/Grid/ShellWindow.Results.cs:319（ExecuteAsync 156）；Core/Connections/ConnectionStore.cs:328（WriteConnections 151） | 规模·普通方法超限 | 8 个普通方法超 60 行；OnKeyDown 单方法 407 行承担全量快捷键分发 | 按分支/步骤拆私有方法；键位分发可按编辑器/窗口分组 | 中：拆分发路径需保留按键优先级 |
| Q-08 | SelfChecks/Grid/GridActionSelfCheck.cs:12 等自检入口与钩子（36 处，61–273 行）；tests/DataSurf.Providers.SqlServer.Tests/SqlServerProviderTests.cs:207（93）；tests/DataSurf.Providers.MySql.Tests/MySqlProviderTests.cs:194（82） | 规模·自检/测试方法 | 自检 `RunAsync`/`RunBeatsAsync`/`DebugEditorOps` 等 36 处；两个 RealInstance 集成测试 82–93 行 | 自检按 beat 步骤拆私有方法；集成测试偏长可保留，低优先 | 低：不进 Release 主路径 |
| Q-09 | Abstractions/SqlDialect.cs:1（8 类型，166 行）；Schema/Editor/Table/TableDdl.cs:1（8 类型，780 行）；Core/Import/DataImporter.cs:1（7）；Core/Results/GridParity/GridParityText.cs:1（6）；Workspace/Search/UsageResultModel.cs:1（6）；Abstractions/Metadata.cs:1（6）；中密度 5 个：ResultSetDiff.cs、ConfigPackage.cs、DepGraph.cs、ProjectViewModel.cs、SearchContextModel.cs（各 5） | 结构·多主类型 | 顶层类型堆在单文件；SqlDialect.cs 含接口 + 6 方言类 + 工厂，TableDdl.cs 含 7 个 Draft 记录 + builder | 记录/DTO 按聚合拆文件；方言实现是否下沉 Providers 先评审 | 中：涉及 Abstractions 分层边界 |
| Q-10 | Shell/Navigation/ShellWindow.Conn3.cs:1（125）；ShellWindow.DsLongTail.cs:1（447）；Shell/Grid/ShellWindow.Grid4.cs:1（167）；Shell/Grid/ShellWindow.P3.cs:1（162）；Shell/Editor/ShellWindow.Struct2.cs:1（62）；Shell/Navigation/ShellWindow.Tree5b.cs:1（308）；Workspace/ShellWindow.Ws4.cs:1（175）；Shell/Navigation/ShellWindow.NavRest.cs:1（345）；Shell/Chrome/ShellWindow.ToolWindows.B8.cs:1（210）；另 SchemaRestSelfCheck.cs、TreeRestSelfCheck.cs、ConsoleRestSelfCheck.cs、NavRestSelfCheck.cs 四个自检类同属剩余批次命名 | 命名·批次标签 partial | 9 个分部文件名用批次/迭代标签（Conn3、P3、Struct2、Tree5b、Ws4、B8、NavRest 等），非关注点；四个 Rest 自检类同理 | 改名对齐 `ShellWindow.<关注点>.cs`，自检类按职责重命名，不动逻辑 | 低：纯改名，注意 global using 与自检引用 |
| Q-11 | Editors/SqlTemplatesExtra.cs:1（117）；Editors/SqlTemplatesMore.cs:1（96）；Editors/TextTransformCatalogMore.cs:1（167）；Grid/Export/ResultGridViewExtraFormatsMore.cs:1（349）；Grid/Actions/ResultGridViewBulkActionsMore.cs:1（82） | 命名·More/Extra 追加 | 5 个文件以 More/Extra 表明批次追加，无语义职责 | 按模板/变换领域归并到既有分部或独立命名文件 | 低：改名为主 |
| Q-12 | Schema/Editor/Routine/RoutineEditorWindow.cs:1（687）；TriggerEditorWindow.cs:1（763）；TypeEditorWindow.cs:1（688）；ViewEditorWindow.cs:1（695）；SequenceEditorWindow.cs:1（654） | 结构·成对重复 | 五窗均直接继承 `Window`，无公共基类；成对 `InitializeAsync`/`SubmitAsync`/`BuildSql` 结构重复 | 先逐方法比对差异，再抽基类或公共助手，逐窗迁移 | 中：方法体差异未核对前不宜直接合并 |
| Q-13 | Schema/Editor/Database/DdlRestGuard.cs:1；Schema/Ddl/SchemaRestFamily.cs:1 | 命名·文件类型不符/空文档 | `DdlRestGuard.cs` 内主类型为 `CrossSourceGuard`；`SchemaRestFamily.cs` 的 `/// <summary>` 为空，Rest 为剩余批次标签 | 文件名与类型改名对齐，补 summary | 低 |
| Q-14 | Workspace/ProjectView/ProjectViewPanel.cs:212,288,365,404,497,539,668（7 处）；Shell/Navigation/ShellWindow.Connections.cs:488；Shell/Chrome/ShellWindow.ToolWindows.B8.cs:191 | 注释·装饰横幅 | 9 处 `// ---- ... ----` / 长横线横幅；ProjectViewPanel 占 7 处 | 按 comment-conventions §4 升级为职责 region 或删除 | 低 |
| Q-15 | Core/Audit/AuditStore.cs:120 | 注释·模糊词 | `/// <summary>按时间倒序读最近若干条…</summary>`，“若干”无度量口径 | 改为明确上限或由参数说明条数 | 低 |

## 复核后未列入问题的类别

- 裸 TODO / FIXME / HACK：范围内 0 处；无 `TODO(name): 条件 + issue` 待补。
- 注释掉的死代码：去除字符串字面量后扫描 0 处。
- 流水账日期/版本变更史：关键词命中多为正常行为描述（如“本次连接”“改成指定值”），人工复核后不列入。
- NativeAOT 红线：`Activator.CreateInstance`、`Type.GetType`、`Assembly.Load`、`new Binding(...)` 范围内 0 命中。
- 其余 `.Wait(...)` 均为带界等待：ProxyTunnel.cs:100 连接超时、:292 关停回收 2 秒、ShellWindow.cs:561-562 释放 300ms，口径明确，不单列；仅 SshTunnel.cs:77-78 为无超时同步等待异步连接，列入 Q-01。
- 目录平铺：Desktop 根仅 4 个 `.cs`（`App.Startup`/`App.Theme`/`GlobalUsings`/`SelfCheckCallback`）；超 20 文件目录 `Grid/Actions`、`Shell/Chrome`、`Schema/Tree`、`Schema/Windows` 为已登记豁免。
- 单类型 >1500 行：仅生成文件 `I18nResources.g.cs`（豁免）；范围内生产类型无超限。
- 硬编码中文 4355 条属 i18n 专项，不在本清单。

## 建议动手顺序

1. Q-01：SshTunnel 阻塞调用改异步链路，或补阻塞边界注释。
2. Q-02：非事件处理器 `async void` 改 `async Task`，事件处理器补 try/catch。
3. Q-03：三处静默空 catch 对齐兄弟 catch 的回退注释或诊断。
4. Q-06/Q-07：拆头部超长菜单与方法（BuildMenu、BuildObjectMenu、BuildContextMenu、OnKeyDown、UiSettings.Load）。
5. Q-04：推进 >900 行文件拆 partial，优先 UiSettings、ResultGridView.Interaction。
6. Q-12：Routine 五窗先比对方法体差异，再抽公共骨架。
7. Q-09：拆分多主类型文件；SqlDialect 方言实现归属先评审。
8. Q-05：其余 600–900 行文件按面板/页面拆 partial。
9. Q-10/Q-11/Q-13：批次标签与 More/Extra 改名对齐（纯改名，低风险批量处理）。
10. Q-14/Q-15：横幅清理与模糊词修订。
