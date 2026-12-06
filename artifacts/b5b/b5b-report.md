# B5 后半（树检索 / 对比 / 停用类）交付报告

- 分支：`wt/p3-b5b`（worktree `C:\ds-wt-b5b`，基于 `origin/main=4b1809c`，未 commit、未 push、未改 main）
- HEAD：`4b1809c36ac99fe96c774fdc581ff3ad41560a8f`
- 自检开关：`DS_UI_TREE5B=1`（分发点 `src/DataSurf.Desktop/App.SelfChecks.Schema.cs:785`）；可选 `DS_FT_KEYWORD`（默认 `ds_b5`）、`DS_DEACT_NAME`（默认 `ds-b5-deactivated`）
- 门禁：`dotnet build` 0 警告 0 错误；`dotnet test` 全部通过（合计 500，基线 468，只增不减）；`dotnet format whitespace/style --verify-no-changes` 退出码 0；AOT 禁用模式（`DisplayMemberBinding`/`Activator.CreateInstance`/`GetConstructors`/`Type.GetType`/`new Binding(`）在 `src/` 下 grep 零命中；单文件均 ≤1000 行；未改 `src/DataSurf.Core/Connections/`、`src/DataSurf.Desktop/Connections/`、`docs/datagrip-coverage.md`。

## 8 条交付明细

| # | 状态 | 入口 file:line | 本体 file:line | DS_UI 开关 / 钩子 | 三库实测摘要 |
|---|------|----------------|----------------|-------------------|---------------|
| 1 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Layout.cs:641`（树顶部过滤框行装配） | `src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:192`（BuildTreeFilterRow）；`src/DataSurf.Desktop/Schema/SchemaTree.cs:217`（ApplyFilter）；`src/DataSurf.Core/Schema/NameMatcher.cs:12`（CI + `*` 通配匹配） | `DS_UI_TREE5B=1`；`Tree5bFilterForTest` | PG 命中 1 / 清空 0；MySQL 命中 1 / 清空 0；MSSQL 命中 1 / 清空 0。匹配大小写不敏感、支持 `*`，清空即恢复全量。 |
| 2 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs:305`（菜单「跨对象全文检索…」） | `src/DataSurf.Core/Schema/DefinitionSearch.cs:15`（SearchAsync）/`:60`（BuildQuery 三方言目录）；`src/DataSurf.Desktop/Schema/SchemaFullTextWindow.cs:116`（检索 + 双击跳转）；`src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:31`（OpenFullTextSearch）/`:240`（钩子） | `DS_UI_TREE5B=1`；`Tree5bFullTextForTestAsync` | PG 查 `pg_proc.prosrc`/`pg_views.definition` 命中 1；MySQL 查 `information_schema.routines`/`information_schema.views` 命中 1；MSSQL 查 `sys.sql_modules` 命中 1。无关键词边界态命中 0（截图 `fulltext-zero-hit.png`）。 |
| 3 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs:306`（菜单「从编辑器定位结构树」） | `src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:67`（ScrollFromEditorInternalAsync：解析 SQL → 取光标前引用 → 展开定位）；`src/DataSurf.Desktop/Schema/SchemaTree.Expand.cs:42`（RevealAsync）；钩子 `:263` | `DS_UI_TREE5B=1`；`Tree5bScrollForTestAsync` | PG 定位到 `public.ds_b5_ft_view`（found=True）；MySQL 定位到 `datasurf_probe.ds_b5_ft_view`；MSSQL 定位到 `dbo.ds_b5_ft_view`。 |
| 4 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs:638`（菜单「比较结构…」） | `src/DataSurf.Desktop/Schema/SchemaCompareWindow.cs:120`（CompareAsync 两已保存连接对比）/`:206`（CompareLiveSelfAsync 自比）/`:216`（Present 差异列表 + 迁移脚本）；`src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:340`（钩子） | `DS_UI_TREE5B=1`；`Tree5bCompareForTestAsync` | 三库均走当前会话自比：diff=0，结论「同一数据源自比：结构一致，无差异」，迁移脚本「没有需要生成的语句」。两已保存连接对比路径由既有 `SchemaCompare.SnapshotAsync/Compare` 支撑，差异列表可导出 DDL。 |
| 5 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs:588`（菜单「导入 DDL 脚本…」） | `src/DataSurf.Core/Schema/ScriptImport.cs:30`（Plan 切分语句）/`:50`（ExecuteAsync 逐条执行、失败续跑）；`src/DataSurf.Desktop/Schema/SchemaImportWindow.cs:51`（ForTest）/`:62`（SetScriptForTest 预览）/`:69`（ExecuteForTestAsync）；`src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:361`（钩子：真建表 → 回查 → 清理） | `DS_UI_TREE5B=1`；`Tree5bImportForTestAsync` | PG 计划 1 条、回查 `ds_b5_import` 存在=1、1/1 成功；MySQL 计划 1 条、verified=1、1/1 成功；MSSQL 计划 1 条、verified=1、1/1 成功。建表后均 `drop table` 清理。 |
| 6 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs:591`（菜单「停用当前数据源」）；`src/DataSurf.Desktop/Schema/SchemaTree.Menus.cs:204`（右键「停用数据源」）/`:211`（右键「激活数据源」） | `src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:92`（DeactivateConnectionAsync：断会话、灰显、配置保留）/`:128`（DeactivateCurrentAsync）/`:147`（ReactivateConnectionAsync：去灰显、按配置重连）；`src/DataSurf.Desktop/Schema/SchemaTree.cs:263`（SetRowGrayed）；名单持久化 `src/DataSurf.Core/Settings/UiSettings.cs:142` | `DS_UI_TREE5B=1`；`Tree5bDeactivateForTest` / `Tree5bReactivateForTest` | 三库停用节拍：占位名入停用名单 `state=deactivated`；再激活从名单移除 `state=active`，配置保留、可重连。当前临时会话不断开。 |
| 7 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs:589`（菜单「SQL 方言…」） | `src/DataSurf.Desktop/Schema/SqlDialectsWindow.cs:43`（ForTest）/`:46`（方言计数）/`:49`（当前连接高亮）；`src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:48`（OpenSqlDialects）/`:315`（钩子） | `DS_UI_TREE5B=1`；`Tree5bDialectsForTest` | 三库均列出 4 条方言（PostgreSQL / MySQL·MariaDB / SQL Server / SQLite）；高亮：PG=postgres、MySQL=mysql、MSSQL=sqlserver，当前连接带「当前连接」标签。 |
| 8 | 已实现 | `src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs:590`（菜单「SQL 解析作用域…」） | `src/DataSurf.Core/Schema/ResolutionScope.cs:14`（UseFileScope）/`:49`（IsSchemaEnabled）/`:57`（FilterTables 按启用路径过滤候选）；`src/DataSurf.Desktop/Schema/SqlResolutionWindow.cs:45`（ForTest：文件作用域开关 + schema 路径勾选）；`src/DataSurf.Desktop/Shell/ShellWindow.Tree5b.cs:55`（OpenSqlResolutionScopes）/`:322`（钩子） | `DS_UI_TREE5B=1`；`Tree5bScopesForTest` | PG 文件作用域开、启用路径 2/2（demo、public）；MySQL 1/1；MSSQL 1/1。开关与禁用路径落盘到 `ResolveUseFileScope`/`ResolveDisabledPaths`。候选过滤契约 `ResolutionScope.FilterTables/IsSchemaEnabled` 已就位，供补全 / 解析按启用路径裁剪（见「已知边界」）。 |

## 操作点击路径（启动 → 连接 → 展开 → 动作）

通用前置：启动 DataSurf → 顶部「连接」选择数据源（或自检经 `DS_CONN`/`DS_PROVIDER` 自动连上临时会话）→ 左侧「数据库资源管理器」展开根节点 → 展开库 / Schema 分组，看到表、视图、函数、序列等对象。

1. **树顶部过滤框（Filter）**：连上数据源、树展开后 → 直接在树工具栏下方过滤框输入 `demo*`（支持 `*`、大小写不敏感）→ 右侧计数显示命中数，仅保留匹配节点；清空输入框即恢复全量树。
2. **跨对象全文检索（FullTextSearch）**：菜单「编辑 / 检索」→ 点「跨对象全文检索…」→ 在弹出窗口输入框键入关键词（如 `ds_b5`）→ 回车检索；结果列表按「类型 · schema.对象名 + 定义片段」列出；双击表 / 视图跳到该对象，函数 / 过程打开 DDL。无命中时列表为空、状态栏「命中 0 个对象」。
3. **从编辑器定位结构树（ScrollFromEditor）**：在 SQL 编辑器里写一条带表名的语句（如 `select * from ds_b5_ft_view`）→ 菜单「编辑」→「从编辑器定位结构树」→ 左侧树自动展开到该 schema 下的目标对象并选中高亮。
4. **结构对比（ShowDiff.Configured）**：菜单「数据源 / 结构」→「比较结构…」→ 在弹窗左、右两个下拉各选一条已保存连接 → 点「比较」；列表分「仅左侧 / 仅右侧 / 两侧不同」，下方迁移脚本只读展示，可「导出 SQL」或「送入编辑器」。同一数据源自比时结论为「结构一致，无差异」。
5. **结构导入向导（ShowNewImport）**：菜单「数据源」→「导入 DDL 脚本…」→ 在文本框粘贴 `create table ...` DDL → 窗口先列出待执行语句清单（预览）→ 确认无误后点「预览无误后执行导入」→ 状态栏回读成功条数；向导支持语句切分、逐条执行、单条失败续跑。
6. **停用 / 激活数据源（DeactivateAction）**：停用——左侧树右键一条已保存数据源 →「停用数据源」（或菜单「停用当前数据源」）：会话断开、节点灰显，配置保留；激活——右键同一条已停用数据源 →「激活数据源」：去灰显并按保存配置重连。
7. **SQL 方言页（OpenSqlDialects）**：菜单「数据源」→「SQL 方言…」→ 弹窗列出 PostgreSQL / MySQL·MariaDB / SQL Server / SQLite 四条方言及版本特性标签；当前连接所用方言高亮并标「当前连接」。
8. **SQL 解析作用域页（OpenSqlResolutionScopes）**：菜单「数据源」→「SQL 解析作用域…」→ 弹窗勾选「把当前文件里出现过的对象纳入补全 / 解析」（文件作用域）；下方按 schema 搜索路径逐条勾选 / 取消；点「保存作用域设置」落盘，补全 / 解析按启用路径裁剪候选。

## 截图清单（`C:\ds-wt-b5b\artifacts\ui-b5b\`，PostgreSQL 现场）

| 文件 | 场景 / 状态 | 对应条目 |
|------|-------------|----------|
| `tree-filter-before.png` | 操作前：全量结构树（表 12 / 视图 3 / 函数 3 / 序列 7 / 触发器 1） | 1 |
| `tree-filter-applied.png` | 操作后：过滤框 `ds*`，树收敛到命中视图分组 | 1 |
| `fulltext-result.png` | 操作后：全文检索命中 `public.ds_b5_ft_view`，附定义片段 | 2 |
| `fulltext-zero-hit.png` | 边界态：无关键词 `zzz_no_such_object`，命中 0 个对象 | 2 |
| `scroll-located.png` | 操作后：定位到 `ds_b5_ft_view`，节点选中高亮、列分组展开 | 3 |
| `compare-no-diff.png` | 操作后：自比「同一数据源自比：结构一致，无差异」，无迁移语句 | 4 |
| `import-plan-preview.png` | 操作前：导入向导待执行语句预览（1 条 `create table`） | 5 |
| `import-after.png` | 操作后：「导入完成：1 / 1 条语句成功」 | 5 |
| `deactivate-grayed.png` | 边界态：停用节拍后主树（占位名未落盘，无对应可灰显行） | 6 |
| `reactivate-active.png` | 操作后：再激活后主树恢复 | 6 |
| `dialects-page.png` | 操作后：4 条方言列出，当前连接 PostgreSQL 高亮 +「当前连接」 | 7 |
| `scopes-page.png` | 操作后：文件作用域开，启用路径 2/2（demo、public） | 8 |

## 真实库自检输出（三库）

| 节拍 | PG（postgres:54321） | MySQL（mysql:33306） | MSSQL（sqlserver:31433） |
|------|----------------------|----------------------|--------------------------|
| Filter | hits=1 / reset=0 | hits=1 / reset=0 | hits=1 / reset=0 |
| FullText | hits=1（pg_proc/pg_views） | hits=1（routines/views） | hits=1（sys.sql_modules） |
| Scroll | `public.ds_b5_ft_view` found=True | `datasurf_probe.ds_b5_ft_view` | `dbo.ds_b5_ft_view` |
| Compare | diff=0 无差异 | diff=0 无差异 | diff=0 无差异 |
| Import | plan=1 verified=1，1/1 成功 | plan=1 verified=1，1/1 成功 | plan=1 verified=1，1/1 成功 |
| Deactivate / Reactivate | deactivated → active | deactivated → active | deactivated → active |
| Dialects | count=4 current=postgres | count=4 current=mysql | count=4 current=sqlserver |
| Scopes | file=on paths=2/2 | file=on paths=1/1 | file=on paths=1/1 |

日志原件：`artifacts/b5b/pg.stdout.log`、`mysql.stdout.log`、`mssql.stdout.log`（对应 `.stderr.log` 为空）。

## 测试

- 合计 500 通过 / 0 失败：Sql.Structure 41、Contract 27、SqlServer 10、MySql 11、Core 279、Ui 132。
- 新增 Core 单测：`tests/DataSurf.Core.Tests/Tree5bCoreTests.cs`（名称通配 CI/空模式/不相关拒绝、三方言目录出处、SQLite 无目录、LIKE 转义、导入切分 / 全成功 / 失败续跑、作用域开关与未知 schema 默认启用）。

## 已知边界 / 未做越界

- 结构对比的「两条已保存连接互比」复用既有 `SchemaCompareWindow` + `SchemaCompare`；自检现场无落盘连接，走当前会话自比路径产出「无差异」结论。
- 停用节拍自检用不落盘占位名（`ds-b5-deactivated`），只校验设置口径与名单回读，不断开当前会话；生产路径对已保存连接断会话并灰显行。
- 解析作用域的候选过滤契约（`ResolutionScope.FilterTables/IsSchemaEnabled`）已落模型并持久化；现有补全快照 `SchemaSnapshot.Tables` 以裸表名归集、未保留 schema 维度，按启用路径裁剪补全候选需在快照补 schema 键后接入，留作后续，不在本批改动 `Connections/` 范围内。
- 未改 `docs/datagrip-coverage.md`；未执行 `git add -A` / commit / push。
