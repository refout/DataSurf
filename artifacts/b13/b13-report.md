# B13 台账收口报告（21 条：部分 / 未实现 → 已实现）

- 分支：`wt/p3-b13`（worktree `C:\ds-wt-b13`），基线 `origin/main`（含已合并的 B5b 提交 92ccb39）。
- 范围：结构树检索 / 对比 / 停用、内省级别、颜色规则、本地历史、方法层次、错误导航、数据源 XML 导入、方言页、解析作用域。
- 边界：未改 `Grid/**`、`Connections/ConnectDialog*.cs`、`Shell/SettingsWindow*.cs`；未使用 `git add -A`。

## 一、21 条逐条状态

| # | action id | 状态 | 入口 / 本体 | 取证节拍 |
|---|-----------|------|-----------|----------|
| 1 | DatabaseView.SetAutoIntrospectionLevelAction | 已实现 | 命令面板「内省级别与模型…」→ 面板「自动（完整内省）」；`ShellWindow.Introspect.cs` `SetAutoIntrospectionLevelForTest`；`IntrospectionLevelPanel.cs` | P3 `B10_AUTO match_L3=1` |
| 2 | DatabaseView.SetColor.Settings | 已实现 | 树右键「设置颜色…」/「配色规则…」；`SchemaTree.AlterMenus.cs:40/72`；`ColorRuleSettingsPanel.cs`、`ObjectColorTagPanel.cs` | P3 `B10_RULES match_probe=1` |
| 3 | DatabaseView.SetColor.Share | 已实现 | 树右键「跨数据源共享」勾选持久化；`SchemaTree.AlterMenus.cs:59-70`；`ColorSchemeShare.Export/Import` | P3 `B10_SHARE rules_match=1` |
| 4 | DatabaseView.SetInheritedIntrospectionLevelAction | 已实现 | 面板「继承上一级」；`ShellWindow.Introspect.cs` `SetInheritedIntrospectionLevelForTest` | P3 `B10_INHERIT follows_default=1` |
| 5 | LocalHistory.ShowHistory | 已实现 | 菜单「本地历史… Ctrl+Shift+H」；`ShellWindow.Menus.cs:71`；`FileHistoryWindow.cs`、`LocalHistoryWindow.cs` | P3 `B11_HISTORY restore_match=1` |
| 6 | DatabaseView.DeactivateAction | 已实现 | 树右键停用 / 菜单「停用当前数据源」；`ShellWindow.Tree5b.cs:92`；设置名单 `UiSettings.DeactivatedConnections` | Tree5b `DEACTIVATE deactivated` / `REACTIVATE active`（四库） |
| 7 | DatabaseView.Filter | 已实现 | 树工具栏过滤框（`*` 通配、CI）；`ShellWindow.Layout.cs` `BuildTreeFilterRow`；`SchemaTree.ApplyFilter` | Tree5b `B5B_FILTER hits>0` / `RESET 0`（四库） |
| 8 | DatabaseView.FullTextSearch | 已实现 | 菜单「跨对象全文检索…」；`ShellWindow.Tree5b.cs:31`；`SchemaFullTextWindow.cs`、`DefinitionSearch.cs` | Tree5b `B5B_FULLTEXT hits=1`（四库）；边界态 `命中 0 个对象` |
| 9 | DatabaseView.ScrollFromEditor | 已实现 | 菜单「从编辑器定位结构树」；`ShellWindow.Tree5b.cs:67`；`SchemaTree.RevealAsync` | Tree5b `B5B_SCROLL found=True`（四库） |
| 10 | DatabaseView.ShowDiff.Configured | 已实现 | 菜单「比较结构…」；`ShellWindow.Menus.cs:638`；`SchemaCompareWindow.cs`（两条已保存连接 / 自比） | Tree5b `B5B_COMPARE diff=0 无差异`（四库）；`DS_UI_SCHEMACMP` 开窗截图 |
| 11 | DatabaseView.ShowNewImport | 已实现 | 表右键「导入数据…」；`ImportWindow.cs`（CSV/TSV/JSONL 入库）；DDL 脚本导入向导 `SchemaImportWindow.cs` | `DS_UI_IMPORT` 开窗 820×700；Tree5b `B5B_IMPORT verified=1`（四库） |
| 12 | MethodHierarchy | 已实现 | 树右键「方法层次…」；`SchemaTree.Hierarchy.cs:29`；`HierarchyWindow.cs`、`HierarchyModel.cs` | P3 `B9_METHOD` 窗口加载（routine=public.add_demo_total） |
| 13 | MethodHierarchy.BaseOnThisMethod | 已实现 | 层次窗「基于此方法（仅调用方）…」；`SchemaTree.Hierarchy.cs:34`；`SetBaseOnThisMethodForTest` | P3 `B9_BASE upstream_only=1` |
| 14 | GotoNextError | 已实现 | 菜单 / 命令跳转下一个错误；`ShellWindow.DiagnosticNav.cs:12`；`ShellWindow.Menus.cs:157` | P3 `B12_NEXT errors=1 moved=1` |
| 15 | GotoPreviousError | 已实现 | 跳转上一个错误；`ShellWindow.DiagnosticNav.cs:15`；`ShellWindow.Menus.cs:158` | P3 `B12_PREV errors=1 moved=1` |
| 16 | DatabaseView.DataSourceFromModel | 已实现 | 数据源长尾「从模型新建数据源…」；`ShellWindow.DsLongTail.cs:227`；`ModelGroupStore` | DSRC2 `model objects=2 reload=1` |
| 17 | DatabaseView.ImportDataSources | 已实现 | 长尾「批量导入数据源…」；`ShellWindow.DsLongTail.cs:275`；`DataSourcePack.ImportNew` | DSRC2 `batchimport added=2 skipped=0` |
| 18 | DatabaseView.LayoutSqlDataSource | 已实现 | 导出包保留布局顺序，导入后顺序一致；`DataSourcePack.PackLayout`；`Dsrc2SelfCheck.cs:415` | DSRC2 `layout order=3 groups=2 columns=2 reload=1` |
| 19 | DatabaseView.OpenDataSourcesXml | 已实现 | 长尾「打开数据源配置…」；`ShellWindow.DsLongTail.cs:292`；`DataSourcePack.ReadFile` | DSRC2 `openconfig entries=1 reload=1` |
| 20 | DatabaseView.OpenSqlDialects | 已实现 | 菜单「SQL 方言…」；`ShellWindow.Tree5b.cs:48`；`SqlDialectsWindow.cs` | Tree5b `DIALECTS count=4 current=<provider>`（四库） |
| 21 | DatabaseView.OpenSqlResolutionScopes | 已实现 | 菜单「SQL 解析作用域…」；`ShellWindow.Tree5b.cs:55`；`SqlResolutionWindow.cs`、`ResolutionScope.cs` | Tree5b `SCOPES file=on paths=n/n`（四库） |

本批无「不做（边界）」条目。

## 二、四库真测输出（Tree5b 节拍）

| 节拍 | PostgreSQL | MySQL | SQLServer | SQLite |
|------|-----------|-------|-----------|--------|
| 过滤 hits / 清空 | hits=3 / 0 | hits=2 / 0 | hits=2 / 0 | hits=2 / 0 |
| 全文检索 | hits=1（postgres） | hits=1（mysql） | hits=1（sqlserver） | hits=1（sqlite） |
| 编辑器定位 | `public.ds_b5_ft_view` found=True | `datasurf_probe.ds_b5_ft_view` found=True | `dbo.ds_b5_ft_view` found=True | `main.ds_b5_ft_view` found=True |
| 结构对比 | diff=0 无差异 | diff=0 无差异 | diff=0 无差异 | diff=0 无差异 |
| DDL 导入 | plan=1 verified=1 | plan=1 verified=1 | plan=1 verified=1 | plan=1 verified=1 |
| 停用 / 激活 | deactivated → active | deactivated → active | deactivated → active | deactivated → active |
| 方言页 | count=4 current=postgres | count=4 current=mysql | count=4 current=sqlserver | count=4 current=sqlite |
| 解析作用域 | file=on 2/2 | file=on 1/1 | file=on 1/1 | file=on 1/1 |

既有条目 PG 取证：

- P3SMALL（内省 / 配色 / 历史 / 层次 / 错误导航）：`B10_AUTO match_L3=1`、`B10_INHERIT follows_default=1`、`B10_RULES match_probe=1`、`B10_SHARE rules_match=1`、`B11_HISTORY restore_match=1`、`B9_METHOD` 窗口加载、`B9_BASE upstream_only=1`、`B12_NEXT/PREV moved=1`。
- DSRC2（数据源长尾）：`model objects=2 reload=1`、`layout order=3 groups=2 columns=2 reload=1`、`batchimport added=2`、`openconfig entries=1 reload=1`。
- 数据导入窗：`DS_UI_IMPORT=public/users` 开窗 820×700，列映射 / 预览 / 错误策略齐全。

日志原件：`artifacts/b13/pg-tree5b.stdout.log`、`mysql-tree5b.stdout.log`、`mssql-tree5b.stdout.log`、`sqlite-tree5b.stdout.log`、`pg-p3small.stdout.log`、`pg-dsrc2.stdout.log`、`pg-cmp-import.stdout.log`、`pg-import.stdout.log`（对应 `.stderr.log` 均为空）。

## 三、界面点击路径（21 条）

通用前置：启动 DataSurf → 顶部「连接」选择数据源 → 左侧「数据库资源管理器」展开根节点 → 展开库 / Schema 分组。

1. **SetAutoIntrospectionLevelAction**：命令面板搜「内省级别与模型…」→ 打开面板 → 选「自动（完整内省）」→ 树重载后列 / 索引计数与 Level3 一致。
2. **SetColor.Settings**：结构树右键数据源 / 表 →「设置颜色…」打开颜色标签面板；或「配色规则…」打开规则面板 → 新增 `table / probe_*` 规则 → 回读匹配命中。
3. **SetColor.Share**：结构树右键 → 勾选「跨数据源共享」→ 规则 / 标签随配色方案导出并在另一设置实例导入，两侧计数一致。
4. **SetInheritedIntrospectionLevelAction**：内省级别面板 → 选「继承上一级」→ 切默认级别 Level1 / Level3，继承快照分别跟随。
5. **LocalHistory.ShowHistory**：菜单「文件 / 本地历史… Ctrl+Shift+H」→ 历史列表出两个快照 → 选首条预览 → 还原内容与最新快照一致。
6. **DeactivateAction**：结构树右键已保存数据源 →「停用数据源」（或菜单「停用当前数据源」）：会话断开、节点灰显、配置保留；右键「激活数据源」去灰显并重连。
7. **Filter**：树工具栏过滤框输入 `ds*` → 计数显示命中数、仅保留匹配节点；清空输入框恢复全量树。
8. **FullTextSearch**：菜单「编辑 / 检索」→「跨对象全文检索…」→ 输入关键词回车；结果按「类型 · schema.对象 + 定义片段」列出；双击跳转；无命中时列表为空、状态栏「命中 0 个对象」。
9. **ScrollFromEditor**：SQL 编辑器写带表名语句（如 `select * from ds_b5_ft_view`）→ 菜单「编辑」→「从编辑器定位结构树」→ 树展开到目标对象并选中高亮。
10. **ShowDiff.Configured**：菜单「数据源 / 结构」→「比较结构…」→ 左右各选一条已保存连接 →「比较」；列表分「仅左 / 仅右 / 不同」，下方迁移脚本只读；同一数据源自比结论「结构一致，无差异」。
11. **ShowNewImport**：表右键「导入数据…」选文件、对列、看前 100 行预览、选错误策略后「开始导入」；DDL 路径走「导入 DDL 脚本…」→ 预览语句清单 →「预览无误后执行导入」→ 回读成功条数。
12. **MethodHierarchy**：结构树右键函数 / 过程 →「方法层次…」→ 层次窗加载调用方 / 被调用方两个方向。
13. **MethodHierarchy.BaseOnThisMethod**：层次窗内切换「基于此方法（仅调用方）」→ 视图收窄为上游调用方。
14. **GotoNextError**：编辑器存在错误诊断时，菜单 / 快捷键跳到下一个错误位置，光标行号随诊断移动。
15. **GotoPreviousError**：同上，跳到上一个错误位置。
16. **DataSourceFromModel**：数据源下拉「数据源长尾」→「从模型新建数据源…」→ 选模型组 → 落盘后回读对象数。
17. **ImportDataSources**：长尾 →「批量导入数据源…」→ 选备份文件 → 新增 / 跳过计数回读。
18. **LayoutSqlDataSource**：导出数据源包（含分组 / 列 / 顺序）→ 重新导入 → 布局顺序、分组、列与导出一致。
19. **OpenDataSourcesXml**：长尾 →「打开数据源配置…」→ 读配置文件条目并回读落盘连接。
20. **OpenSqlDialects**：菜单「数据源」→「SQL 方言…」→ 四方言卡片列出版本特性，当前连接方言高亮并标「当前连接」。
21. **OpenSqlResolutionScopes**：菜单「数据源」→「SQL 解析作用域…」→ 勾选文件作用域；按 schema 搜索路径逐条勾选 / 取消；「保存作用域设置」落盘。

## 四、截图清单（13 张，`artifacts/ui-b13/`）

| 文件 | 场景 / 状态 | 对应条目 |
|------|-------------|----------|
| `tree-filter-before.png` | 操作前：全量结构树 | 7 |
| `tree-filter-applied.png` | 操作后：过滤 `ds*` 树收敛到命中分组 | 7 |
| `fulltext-result.png` | 操作后：全文检索命中视图，附定义片段 | 8 |
| `fulltext-zero-hit.png` | 边界态：无命中，状态栏「命中 0 个对象（方言 sqlite）」 | 8 |
| `scroll-located.png` | 操作后：定位到探针视图，选中高亮、列分组展开 | 9 |
| `compare-no-diff.png` | 操作后：自比「结构一致，无差异」，无迁移语句 | 10 |
| `import-plan-preview.png` | 操作前：DDL 导入向导待执行语句预览 | 11 |
| `import-after.png` | 操作后：「导入完成：1 / 1 条语句成功」 | 11 |
| `import-data-window.png` | 数据导入窗：源文件 / 编码 / 错误策略 / 列映射 / 预览 | 11 |
| `deactivate-grayed.png` | 边界态：停用节拍后主树（占位名未落盘） | 6 |
| `reactivate-active.png` | 操作后：再激活后主树恢复 | 6 |
| `dialects-page.png` | 四方言卡片，当前连接高亮 | 20 |
| `scopes-page.png` | 文件作用域勾选，启用路径 1/1 已保存 | 21 |

## 五、门禁与测试

- `dotnet build`：0 警告 0 错误。
- `dotnet test`：**575 通过 / 0 失败**（Sql.Structure 44、SqlServer 10、MySql 11、Contract 30、Core 339、Ui 141）。
- `dotnet format whitespace/style --verify-no-changes`：退出 0。
- AOT 禁用模式（`DisplayMemberBinding` / `Activator.CreateInstance` / `GetConstructors` / `Type.GetType` / `new Binding(`）在本批新增 / 修改代码中零命中；现存两处命中均为 main 文件注释文字说明。
- 单文件 ≤1000 行；未改 `Connections/` 目录与 `docs/datagrip-coverage.md` 之外的受保护文件。

## 六、遗留说明

- **解析作用域候选过滤未接入补全**：`ResolutionScope.FilterTables / IsSchemaEnabled` 模型与持久化已就位；现有补全快照 `SchemaSnapshot.Tables` 以裸表名归集、未保留 schema 维度，按启用路径裁剪补全候选需在快照补 schema 键后接入，不在本批改动范围。
- 结构对比的「两条已保存连接互比」复用既有 `SchemaCompareWindow`；自检现场无落盘连接，走当前会话自比路径产出「无差异」结论。
- 停用节拍自检用不落盘占位名，只校验设置口径与名单回读，不断开当前会话；生产路径对已保存连接断会话并灰显行。
- SQLite 目录检索走 `sqlite_master.sql`（`substr` 截断）；存在性回查走 `sqlite_master`，与其余三方言的 `information_schema` / `sys` 目录分别隔离。
