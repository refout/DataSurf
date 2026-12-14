# DataGrip 2026.3 文档 ↔ DataSurf 现状差异台账

- 取证基线：官方 2026.3 版本化页面，抓取日期 2026-12-07；原文归档见 `artifacts/datagrip-docs/`。
- 差异分类：
  - `语义错（必须改）`：交互语义、触发口径、数据口径与文档不一致，按文档 2026.3 修正；改前需开窗复核的，在「处置」注明挂起条件。
  - `缺功能（进 backlog）`：文档有功能 / 设置项，本地无对应实现，列入复刻 backlog。
  - `纯文档口径（不改）`：双方口径一致，或仅文案 / 归类差异，不改代码。
- 每条结构：文档说法 / 我们现状 / 差异 / 处置。代码位置为静态核对结果；标注「待静态复核」的项在第二阶段补证据。

> **磁盘告警注记（2026-12-07）**：D 段期间 DataGrip 弹出的「系统目录分区剩余少于 50MiB」告警为 DataGrip 误报；本机 C 盘实际剩余 18.3GB，不构成构建 / 测试阻塞，本台账不据此记录任何磁盘清理动作。

## 一、已知冲突核查结论（首轮必交）

### D1 排序触发点：列名旁排序图标 vs Alt+列头

- **文档说法**（`tables-sort.html`，归档 `artifacts/datagrip-docs/tables-sort.md`）：
  > To sort column data, click a sorting icon near the column name. By default, a new ORDER BY query is sent to the database each time you click a column name.
  > The column sorting is not stacked by default. … If you prefer to use the stacked sorting, click the sorting icon while pressing Alt.
- **我们现状**：裸单击列头只选中列，不触发排序；排序入口为 Alt+单击（追加升序）、Alt+双击（追加降序）、列头右键「添加到 ORDER BY 升序 / 降序」。代码：`src/DataSurf.Desktop/Grid/View/ResultGridView.HeaderGesture.cs:16-31`；右键菜单 `ResultGridView.HeaderMenu.cs:89-94`；翻转规则 `src/DataSurf.Core/Results/GridParity/SortToggle.cs`。
- **差异**：命中区域与默认手势口径不一致。文档主入口是「列名旁的排序图标」可直接点击触发排序；我们裸点列头 / 列名不排序，必须带 Alt 或走右键菜单。双方在「Alt 用于叠加排序」这一点上口径一致，但默认排序触发手势不同；DG 的排序图标是否为独立热区（裸点图标排序、点列名选列）需开窗实测确认。
- **处置**：`语义错（必须改）`，但先挂起待开窗复核。核对动作：在 DG 2026.3 实测排序图标的命中区域、裸点图标与裸点列名的分别行为；若文档口径为准，需在列头图标热区补裸点排序入口。裁决规则见 `docs/ui-parity-plan.md` §10。
- **分类**：语义错（必须改）——待开窗确认热区后改。

### D2 ORDER BY 条多列级别数字 1/2/3

- **文档说法**（`tables-sort.html`）：
  > The number to the right of the marker (1 on the picture) is the sorting level. You can sort by more than one column. In such cases, different columns will have different sorting levels.
- **我们现状**：排序指示槽带优先级序号，`priority = i + 1`（1 起始）；早期实现是 `priority > 1` 才画数字，首列只画箭头。
- **差异**：文档写「数字是排序级别」，2026-12-08 实拍把细节钉死了——**单键排序只有 `∧`，不画数字；键数 ≥ 2 才出现 `∧ 1`、`∧ 2`**，数字紧贴箭头右侧、与箭头同字号。依据：`artifacts/datagrip-ref/capture-report-20261208.md` §1，裁图 `capture-20261208/sort-single-key.png`、`sort-two-keys-levels.png`。
- **处置**：`已实现`——编号规则改成「键数 ≥ 2 才编号」，纯规则落 `Core/Results/GridParity/SortOrderList.LevelNumber`（键数 < 2 或越界返回 null），渲染层按 null 不画数字；单键升 / 降、双键 1/2、清除后一起消失均有断言。合并于 PR #119。
- **分类**：已实现（#119）。箭头与数字的精确间距、150%/200% 下的字号仍未量测，挂 `TODO(sortlevel)`。

### D3 服务端排序 vs 客户端排序：数据库对象数据与查询结果集是否区分

- **文档说法**（`tables-sort.html`）：
  > Server side sorting is only available for the database objects data, not for the query results set.
  > You can also sort the data on the client side. To do that, click Show Options Menu and deselect the Sort via ORDER BY option.
- **我们现状**：排序下推不区分结果来源——`PushOrderingAsync`（`src/DataSurf.Desktop/Shell/Grid/ShellWindow.P3.cs:64-91`）对当前结果一律包 ORDER BY 重跑；仅在下推抛 `ProviderException` 时退回本地排序。无「Sort via ORDER BY」开关，UiSettings 无对应字段。
- **差异**：
  1. 查询结果集上我们仍尝试服务端排序（下推 ORDER BY），文档规定结果集不适用服务端排序，应走客户端排序；
  2. 缺显式的客户端 / 服务端排序开关（Show Options Menu → Sort via ORDER BY）。
- **处置**：`缺功能（进 backlog）`——按结果来源区分：表数据页允许服务端 ORDER BY；查询结果集默认本地排序；补「Sort via ORDER BY」开关并持久化。与 D4（筛选同源问题）同批评估。
- **分类**：缺功能（进 backlog）。

## 二、首轮其余差异

### D4 服务端筛选适用范围（与 D3 同源）

- **文档说法**（`tables-filter.html`，归档 `artifacts/datagrip-docs/tables-filter.md`）：
  > Server side filtering is only available for the database objects data, not for the query results set.
- **我们现状**：`PushFilterAsync`（`ShellWindow.P3.cs:24-54`）同样不区分表数据页与查询结果集，一律下推 WHERE；下推失败才退本地筛选。
- **差异**：查询结果集上的服务端筛选口径与文档不一致。
- **处置**：`缺功能（进 backlog）`，与 D3 同批：按来源区分服务端 / 本地筛选。
- **分类**：缺功能（进 backlog）。

### D5 排序默认不叠加、Alt 叠加

- **文档说法**：默认每次点击发新 ORDER BY、不叠加；Alt 点击叠加。
- **我们现状**：同列翻转、跨列叠加走 Alt；`SortToggle` 规则与 #60 同列切向规则测试覆盖。
- **差异**：口径一致（叠加修饰键同为 Alt）；仅触发手势差异见 D1。
- **处置**：`纯文档口径（不改）`。
- **分类**：纯文档口径（不改）。

### D6 页大小默认值 500

- **文档说法**（`settings-tools-database-data-views.html`）：Limit page size to 控制单页行数；默认值见实拍配置（任务基线记录 500）。
- **我们现状**：`UiSettings.DefaultRowLimit = 500`。
- **差异**：默认值一致。
- **处置**：`纯文档口径（不改）`。
- **分类**：纯文档口径（不改）。

### D7 结果集预取大小 / 筛选历史条数 / 单值字节上限

- **文档说法**：Result set prefetch size（预取块大小）、Filter history size（最近筛选条件条数）、Maximum number of bytes loaded per value（单值加载字节上限）三个设置项；基线实拍默认 100 / 10 / 20480。
- **我们现状**：UiSettings 无 prefetch size、filter history size、per-value byte limit 字段；网格行上限有 `DefaultRowLimit`，单值大对象走 LOB 查看窗。
- **差异**：三个设置项与持久化未落地。
- **处置**：`缺功能（进 backlog）`。
- **分类**：缺功能（进 backlog）。

### D8 自动转置表（Never / If a table has one record / Always）

- **文档说法**：Automatically transpose tables；Never / If a table has one record / Always；该设置不转置查询结果。
- **我们现状**：转置仅手动菜单（`GridTransposeWindow.cs`），无自动转置策略设置项。
- **差异**：自动转置策略未落地。
- **处置**：`缺功能（进 backlog）`。
- **分类**：缺功能（进 backlog）。

### D9 布尔值显示方式（Text / Checkboxes）

- **文档说法**：Show boolean values as：Text（文本）/ Checkboxes（复选框）。
- **我们现状**：单元格编辑器有布尔三态下拉；UiSettings 无布尔显示方式设置项，全局口径未落地。
- **差异**：设置项归属与持久化缺一半。
- **处置**：`缺功能（进 backlog）`；现有单元格布尔编辑路径保留。
- **分类**：缺功能（进 backlog）。

### D10 本地筛选默认启用

- **文档说法**：Enable local filter by default：为每个新打开的网格启用本地筛选。
- **我们现状**：`FiltersEnabled` 为网格实例状态（`ResultGridView.Filter.cs:16`），默认值与「新网格默认启用」的持久化口径待静态复核。
- **差异**：可能存在默认值口径差，证据未闭环。
- **处置**：第二阶段静态核对 `_filtersEnabled` 初始值与设置持久化后再定分类；当前记 `待静态复核`。
- **分类**：待静态复核（暂不归入三类）。

### D11 结构比较入口与对象范围：连接级下拉 vs 树内选两个同类型对象

- **文档说法**（`schema-comparison-and-migration.html#show-differences-between-objects`）：In the Database Explorer, select two objects of the same type (schema / table / routine). Right-click Compare Structure With, or press Ctrl+D. Databases with objects can be hosted on different servers.
- **我们现状**：比较窗 `Schema/Sync/SchemaCompareWindow.cs:15`；两侧为已保存连接下拉 `:19-20`；限同 provider `:134`；入口在主菜单 `Shell/Chrome/ShellWindow.Menus.cs:649`「Compare Structure…」。
- **差异**：比较粒度是连接级而非对象级；无树内多选对象 Ctrl+D 直入；跨 provider / 跨服务器比较被同 provider 校验挡住。
- **处置**：`缺功能（进 backlog）`；先在比较窗支持选择对象（schema / 表 / 例程），入口挂树内多选 Ctrl+D；跨 provider 比较列为后续项。
- **分类**：缺功能（进 backlog）。

### D12 Migration 结果形态：无双栏树与三色编码

- **文档说法**（`schema-comparison-and-migration.html#color-coding`）：Migration 对话框分 Origin / Target 双栏；绿=Origin 新增（Target 将创建）、蓝=修改、红=Origin 删除（Target 将删除）。
- **我们现状**：单列表格 `SchemaCompareWindow.cs:23` `_list` + 只读脚本 `:24-32`；无 Origin / Target 双栏树；无绿 / 蓝 / 红状态色；无 Object Properties Diff、DDL Diff 页签。
- **差异**：差异不可视化归类，属性级 / DDL 级差异看不清。
- **处置**：`缺功能（进 backlog）`；先补 Object Properties Diff 属性表，再补 Origin / Target 双栏树与状态色，最后补 DDL Diff。
- **分类**：缺功能（进 backlog）。

### D13 迁移执行链路缺失：只展示不执行

- **文档说法**（`schema-comparison-and-migration.html#migrate-changes-between-objects`）：In the Script Preview tab, verify the migration scripts are correct. Click Execute. Alternatively, click Open Query in Console to open all the scripts in a query console.
- **我们现状**：窗口明示「迁移脚本（左 → 右，只展示不执行）」`SchemaCompareWindow.cs:98`；仅有「导出 SQL」`:57` `ExportAsync` 与「送入编辑器」`:59-67`；无 Execute 按钮。
- **差异**：比较结果不能落地为目标库变更；Open Query in Console 与控制台页签的对齐口径未闭环。
- **处置**：`缺功能（进 backlog）`；脚本核对后补 Execute（事务 + 确认对话框），并把「送入编辑器」对齐到控制台页签。
- **分类**：缺功能（进 backlog）。

### D14 树内 speed search 缺失：独立搜索窗 vs 树内命中高亮

- **文档说法**（`database-explorer.html#find-database-objects`）：To search for a database object in Database Explorer, start typing the object's name. Matching objects will be highlighted. To move between several highlighted items, press ↑ and ↓.
- **我们现状**：仅独立全局搜索窗 `Schema/Windows/ObjectSearchWindow.cs:55`，入口 `ShellWindow.Menus.cs:310`「Find Object… Ctrl+Alt+O」；无树内输入过滤 / 命中高亮 / ↑↓ 切换。
- **差异**：树内定位对象需弹窗跳转，交互口径与 DG 不同。
- **处置**：`缺功能（进 backlog）`；树控件支持输入即过滤 / 命中高亮，↑↓ 在命中项间移动。
- **分类**：缺功能（进 backlog）。

### D15 分组配置不持久化：会话内存 vs `.idea/db-forest-config.xml`

- **文档说法**（`database-explorer.html#use-folders-in-the-tree`）：Folders configuration is stored in `.idea/db-forest-config.xml`. You can add this configuration file to the VCS to share it with your colleagues, or ignore it.
- **我们现状**：分组模型 `Schema/Tree/TreeGroupingModel.cs:38` 注释明示「只保存在当前会话内存，重启后不保留；不回写数据库目录」；分组面板 `TreeGroupingPanel.cs:46`；拖拽 `SchemaTree.DragDrop.cs`。
- **差异**：分组 / 排序 / 置顶配置重启即丢，多机不可共享。
- **处置**：`缺功能（进 backlog）`；分组配置落盘到用户配置（类比 db-forest-config），支持导入导出。
- **分类**：缺功能（进 backlog）。

### D16 源码对象改动生命周期缺失

- **文档说法**（`modifying-source-code-of-database-objects.html`）：Database Changes 工具窗汇总所有改动；gutter 行级高亮 + Show Diff for Lines；缓存对象过期通知（Synchronize / Disable check）；提交冲突三态（Cancel / Abort Refactoring and Synchronize / Force Refactoring）；冲突持续时 Revert local / Keep local / Merge 三方合并；对象状态黑=无改 / 蓝=已改无冲突 / 红=冲突。
- **我们现状**：无对应实现（见矩阵第 10 节各行）；仅有各类编辑器提交链路 `Editor/Database/DatabaseEditorWindow.Submit.cs:31`、`Editor/Table/TableEditorWindow.Submit.cs:232`；无本地版本快照、无改动汇总窗、无过期检测、无冲突合并、无状态着色。
- **差异**：多人 / 第三方改动场景下提交无保护，改动不可追溯。
- **处置**：`缺功能（进 backlog）`；分期落地——先 Database Changes 汇总 + 本地版本快照，再做缓存过期检测与冲突合并对话框。
- **分类**：缺功能（进 backlog）。

### D17 口令保存策略缺失

- **文档说法**（`connecting-to-a-database.html#data-source`）：Password 旁有 Save: Forever 保存策略选项。
- **我们现状**：口令随连接配置持久化 `Connections/Dialog/ConnectDialog.cs:45-49`；无 Save 策略下拉（Forever / 不保存 / 会话内）。
- **差异**：口令留存口径不可配，与 DG 敏感信息策略不同。
- **处置**：`缺功能（进 backlog）`；补 Save 策略，选「不保存」时口令不落盘。
- **分类**：缺功能（进 backlog）。

### D18 结果工具窗快捷键口径错位

- **文档说法**（`guided-tour-around-the-user-interface.html#tool-windows`）：To open the Database Output tool window, press Alt+8.
- **我们现状**：Alt+8 绑定 `ActivateServicesToolWindow`（数据源 / Services 面板）；Alt+0 绑定 `ActivateRunToolWindow`（结果网格，即 Database Output 类比）`Shell/Chrome/ShellWindow.Keyboard.cs:75-82`；菜单文案「运行 / 结果 Alt+0」`Shell/Chrome/ShellWindow.Menus.cs:771`。
- **差异**：同一 Alt+8 在 DG 是结果窗，我方是 Services 窗；结果窗占用 Alt+0。工具窗快捷键映射与文档口径不一致。
- **处置**：`待开窗核对后裁决`；若对齐 DG，需把结果窗改绑 Alt+8，Services 面板另择未占用快捷键，并同步菜单文案与台账 action 绑定记录。
- **分类**：语义口径差异（快捷键映射，待裁决）。

## 三、待第二阶段静态核对的条目

- 菜单入口 → 实现链路抽查：`已实现` 行的 action 是否能从 UI 入口走到实现、符号是否存在、有无半截实现（方法在但无人调用）。
- `部分` 行缺半定位：逐条写明缺的是入口 / 参数 / 回显 / 持久化。
- D10 默认值口径闭环。

## 四、二次取证：文档精确口径（2026-12-07 晚）

来源：`zh-cn/tables-sort.html`（2026-11-25）、`zh-cn/settings-tools-database-data-views.html`（2026-11-25）、`zh-cn/explore-data-in-data-editor.html`。以下为原文明确写出、且我们尚未落地的条目。

### D19 排序标记四态与级别号画法（补强 D2）

- **文档说法**：标记只有四态——未排序（列名右侧上下双箭头）、升序（`^`）、降序（`v`）、带级别（`v 1`，数字在标记**右侧**）。"标记右侧的数字（图片中的 1）是排序级别"，即**首列也显示 1**。
- **我们现状**：仅 `priority > 1` 才画数字，首列不画；未排序态是否画上下双箭头待静态复核。代码 `ResultGridView.Rendering.cs:217-251`。
- **处置**：`已实现`——首列画 1 的规则已在 2026-12-08 实拍推翻并改掉，见 D2；未排序态的上下小箭头常显（不依赖悬停，放大前后都像一个小字形），级别数字固定在标记右侧、与箭头同字号。
- **落地**：`SortIndicator` / `SortMarkerIdle` 落于 `ResultGridView.Rendering.cs`（#102）；编号规则改「键数 ≥ 2 才编号」（#119）。实拍依据 `capture-report-20261208.md` §1。
- **分类**：已实现（#102 + #119）。

### D20 排序热区：列名旁的图标是独立热区（补强 D1）

- **文档说法**：`explore-data-in-data-editor.html`「要对列数据进行排序，请点击列标题中的箭头图标」；`tables-sort.html` 同义。Alt+点箭头图标为叠加排序。
- **我们现状**：裸点列头只选列，排序必须 Alt+点或走右键菜单。
- **差异**：文档把「列名」与「箭头图标」当两个热区：点列名=选列，点图标=排序。我们只有一块热区，靠修饰键区分。
- **处置**：`语义错（必须改）`——列头拆两个热区：列名区选列、图标区（列名右侧约 16px 见方）裸点排序、Alt+点图标叠加。落点 `ResultGridView.HeaderGesture.cs:16-31`。
- **落地**：已改——排序热区并入列名右侧指示槽（18×20），裸点走新增的 `SortTriggerKind.ReplaceClick`（整份 ORDER BY 换成该列、同列再点翻方向），Alt+点仍走叠加；列名与表头空白只选列。列序计算抽到 `Core/Results/GridParity/SortOrderList.cs`。合并于 PR #102（`399b8f1`），落点 `ResultGridView.HeaderGesture.cs:53-69`、`ResultGridView.Rendering.cs:187-265`。
- **分类**：语义错（已实现 #102）。

### D21 ORDER BY 条可直接输入

- **文档说法**：在工具栏下的 ORDER BY 字段输入查询（语法同 ORDER BY 子句，但不写 `ORDER BY` 关键字），按 Enter 生效；叠加排序用逗号分隔列名；清除按钮重置。
- **我们现状**：ORDER BY 条只读展示已有排序（待静态复核是否有输入框）。
- **处置**：`缺功能（进 backlog）`——ORDER BY 条支持内联输入 + Enter 提交 + 清除。
- **落地**：已实现（PR #106）。条由只读 `TextBlock` 改成可输入 `TextBox`；`OrderByExpression.Parse` 认 `列名` / `列名 asc|desc` / 逗号多列，列名大小写不敏感并归一到结果列名，列序复用 `SortOrderList` 同一 `(string Column, bool Descending)` 模型；Enter 经新事件 `OrderByReplaced` 下推回库，Esc 还原，清除沿用 `ClearSortRequested`；未知列 / 格式错 / 空表达式三类给确定提示并保留原排序。条可见性由「无排序即隐藏」改为「有列即可见」（依据：文档里该字段常驻网格上方，要留输入入口）。**未覆盖**：WHERE 字段在 `SqlInlineEditor`，与本地搜索框都未接 `Alt+↓`，`FilterHistoryStore.Where` 分桶已预留。
- **分类**：缺功能（已实现 #106）。

### D22 筛选历史：`Alt+↓` 弹层与容量

- **文档说法**：点击 WHERE 或 ORDER BY 字段后按 `Alt+↓` 打开筛选历史；条目数由「筛选历史大小」控制（默认 10）。
- **我们现状**：无筛选历史、无 `Alt+↓` 绑定、UiSettings 无该字段。
- **处置**：`缺功能（进 backlog）`——补 `Alt+↓` 弹层、历史环形缓冲、容量设置项。
- **落地**：已实现（PR #106）。`Alt+↓` 在 ORDER BY 条拉起历史弹层，选中只回填不直接提交；`FilterHistory` 是会话内存环形缓冲，置顶、重复去重、按容量截断，**不落盘**（依据：文档只规定入口与容量，没有持久化口径）；`UiSettings.FilterHistorySize` 默认 10、范围 1–100，属性 / `Save()` / `Load()` 三处接线且越界钳制；设置页「网格与导出」卡片给 5/10/20/50 下拉，`Draft` 往返可落盘。
- **2026-12-08 实拍补强**（PR #118）：弹层形态与实拍一致——单条记录就是**完整条件串**（实拍值 `amount > 10`），无表头、无图标、无「删除单条」按钮；无历史时浮层内一行「没有数据」；容量仍按设置项（默认 10，最近 10 条、最新在前、忽略大小写去重）。实拍依据 `capture-report-20261208.md` §3、裁图 `capture-20261208/filter-history-popup.png`；圆角 / 内边距 / 行高未量测，挂 `TODO(filterhistory)`。
- **分类**：缺功能（已实现 #106 + #118）。

### D23 分页控件位置四选与每页显示数预设

- **文档说法**：「网格分页控件的位置」四选——网格底部（浮动）/ 网格左下角（浮动）/ 网格右下角（浮动）/ 数据编辑器工具栏。「页面大小限制为」旁的分页工具栏「更改每页显示数」下拉预设为 1 / 4 / 10 / 100 / 500 / 1,000 / All / Custom…，底部另有 `Change Default: 500`。
- **我们现状**：分页固定底部浮动，每页固定 500，无位置选项、无预设下拉。
- **处置**：`部分` → `缺功能（进 backlog）`——补四选位置、预设下拉与 Change Default 入口。
- **落地**：已实现（PR #107）。四个位置都真实重挂父级：底部居中 / 左下 / 右下走浮层覆盖，数据编辑器工具栏落到新增顶部承载条（自检回读 `mount=toolbar|overlay`，无置灰占位）。每页预设 1 / 4 / 10 / 100 / 500 / 1,000 / All / Custom…，`All` 复用既有 `PageSize = 0` 不分页路径，`Custom…` 弹窗对 0 / 负数 / 非数字 / 超上限窗内报错且不改当前值。`Change Default: {默认}` 写 `UiSettings.DefaultPageSize` 落盘。持久化 `PagingControlPosition`（默认 `gridLeft`）与 `DefaultPageSize`（默认 500）三处接线，非法值回落不抛。分页工具条抽成独立控件 `Grid/Paging/GridPagingBar.cs`（只暴露 `PageSizeChanged` / `ChangeDefaultRequested`），`Grid/View` 保持 20 个 .cs，未登记白名单。
- **行为变化**：新建网格每页默认 **100 → 500**，依据本节「Change Default: 500」；只影响新建网格的初始默认，Apply 不重置当前会话已改值。
- **2026-12-08 实拍补强**（PR #121）：默认落点的显示串是 **`网格底部(浮动)`**（带「(浮动)」后缀，不是文档里的「网格底部」），模型内部 slug 为 `gridBottom`，设置页下拉、持久化默认值、分页实际落位三处一致；非法值回落 `GridCenter`。右下角还常显三段药丸 `N 行 ▾ ⋮`（PR #123），行数为当前结果集行数，`▾` 复用每页条数与位置菜单，`⋮` 挂既有行计数动作。实拍依据 `capture-report-20261208.md` §4、§8。
- **分页动作落地**（PR #128）：按官方 action 键把分页控件做实——`ShowPaginationAction`（药丸 ▾ 里的「分页」开关，关掉只藏整条 `_pagingBar`、药丸保留）、`FirstPage` / `PreviousPage` / `NextPage` / `LastPage`（1-based 页位，首页禁「上一页」、末页禁「下一页」且再点页码不动）、`Reload`（`ReloadRequested` 事件 → `ShellWindow` 调 `ReloadCurrentResultAsync()` 重查，不改结果集语义）、`group.Console.TableResult.ChangePageSize`（▾ 浮层里预设列表之上加禁用分组标题，选值走既有 `PageSizeChanged`）。置灰一律 `IsEnabled`，无假控件；导航按钮尺寸留 `TODO(paging)`（100% 基线缺失，不用 150/200 比值反推）。
- **待实拍**：分页条与承载条的像素尺寸、间距、对齐无文档数字，未硬编码；整页分页条（多页数据）未拍，实际落位待复核；导航按钮已于 2026-12-09 接入 FluentIcons（`ChevronDoubleLeft` / `ChevronLeft` / `ChevronRight` / `ChevronDoubleRight`，重载 `ArrowSync`，自定义 `Settings`），字符字形不再使用。
- **分类**：缺功能（已实现 #107 + #121 + #123 + #128）。

### D24 布尔文本模式的真值白点与作弊键

- **文档说法**：布尔显示为「文本」时，`true` 前显示白点以便与 `false` 区分；编辑可用下拉、Space 切换、首字母 `f`/`t`/`n`/`g`/`c` 快速置值。
- **我们现状**：布尔三态下拉有，白点与首字母作弊键无。
- **处置**：`缺功能（进 backlog）`（视觉细节 + 输入快捷键）。
- **落地**：已实现（PR #105）。`true` 前画 `Ellipse`（`Palette.TextStrong`，深浅主题自适应、垂直居中），`false` / NULL 不画；直径与文字间距文档无数字，写 `TODO(d24)` 挂待实拍，只落「有/无 + 相对位置」语义。`Space` 轮转 true→false→null→true；`f` / `t` / `d` / `n` 置 false / true / 默认值 / NULL；`g`（generated）与 `c`（computed）模型未建，只提示不改值。五个键位进 `KeymapCatalog`（分组 Grid），键位帮助可查。NULL 与 DEFAULT 待提交值仍走原 `SetCellValue`，`UpdatePlanner` 拒绝规则与四库 NULL 语义未动。
- **依据补注**：字母语义取自 JetBrains 2026.2 英文文档 `settings-tools-database-data-views.html`；归档的 2026.3 页面没有字母表，`d`=default 也来自该文档，与本节初版「f/t/n/g/c」不完全一致，以官方文档为准。
- **g/c 落地**（PR #115）：生成列状态进模型，不再靠提示猜。`ColumnInfo` 增 `bool? IsGenerated`（true 是 / false 不是 / **null 未知**，不拿 false 顶未知）与 `GeneratedColumnKind?`（Stored / Virtual）。取数：SQL Server 读 `sys.columns.is_computed`；PostgreSQL 读 `pg_attribute.attgenerated`（`'s'` → Stored，PG 12 缺列报 42703 时降级、状态回 null）；MySQL 读 `information_schema.columns.extra`（`VIRTUAL GENERATED` / `STORED GENERATED` 细分，其它取值不是生成列）；SQLite 改走 `pragma table_xinfo`（hidden 0 普通、1 内部隐藏虚拟列不误判、2 virtual、3 stored）。编辑侧由 `Core/Editing/ColumnEditPolicy` 统一口径，`UpdatePlanner` 与 `IsIdentity` 同级拒绝生成列进 SET，直连提交绕不过，拒绝原因走双 resx；`g` / `c` 只在列确为生成列时生效，false / null 给「键不适用」提示，两种都不改值，`f` / `t` / `d` / `n` 行为不变。
- **分类**：缺功能（已实现 #105；白点像素待实拍；g/c 已建模 #115，编辑器置灰的视觉表现待实拍）。

### D25 设置页三组缺失：数据排序 / 数据修改 / 自定义日期时间格式

- **文档说法**（`settings-tools-database-data-views.html`）：
  - 数据排序：「通过 ORDER BY 排序」（勾选）、「按数字主键排序表」（升序 / 降序）、「添加列到排序中」（默认 Alt+点击）。
  - 数据修改：「立即提交更改」。
  - 自定义日期/时间格式：日期时间/时间戳、带时区的日期时间/时间戳、时间、带时区的时间、日期、时区，外加「日期模式」链接。
- **我们现状**：设置页三组均无对应控件，UiSettings 无对应字段。
- **处置**：`缺功能（进 backlog）`——按文档文案逐项补控件与持久化；「按数字主键排序表」需接打开表时的默认 ORDER BY。
- **落地**：已实现（PR #108）。持久化拆到 `Core/Settings/UiSettings.DataEditorViews.cs`（10 个字段，主文件保持 917 行），`Draft` 的 Capture / ApplyTo 与「恢复默认」同步接；18 条文案键进双 resx，`I18nResources.g.cs` 重生成后 en / zh-CN 各 1298 键对等。消费点：「通过 ORDER BY 排序」关掉后打开表不再补主键默认排序，显式 ORDER BY 与点列头排序仍生效（`TableDocument.DataPage.cs:40,53-58`）；「按数字主键排序表」升 / 降只套数字类型主键，无数字主键时摘要栏与状态栏给确定提示（`GridQueryBuilder.cs:136-153`、`TableDocument.DataPage.cs:42-50,121-122`）；「添加列到排序中」写 `HeaderGesture.AppendModifier`，复用既有手势链，启动期 `ShellWindow.cs:413-419` 与 Apply 时 `ShellWindow.Tree.cs:80-86` 两处灌入；「立即提交更改」接表数据页 `CommitAsync` 与结果网格 `CommitEditsAsync`，Issues 非空不自动提交，并有 `_committingImmediately` 防重入。
- **日期时间格式出口**：`ResultGridView.Rendering.cs:421` 私有 `Format` 按 CLR 类型路由到 `Core/Values/TemporalDisplay.cs`——`DateTime`→日期时间格式、`DateTimeOffset`→带时区日期时间格式（先按 `DisplayTimeZone` 换算）、`DateOnly`→日期格式、`TimeOnly`→时间格式；null / bool / byte[] / 其它 `IFormattable` 保持原口径，空串或非法模式回退默认且不抛不变空。跨库覆盖：PG `timestamptz`、SQL Server `datetimeoffset` 走 DateTimeOffset 分支，MySQL `datetime` 走 DateTime 分支，SQLite 文本原样透传。
- **带时区的时间 / 时区两类落地**（PR #114）：值模型最小侵入加两种只读 kind——`Core/Values/TimeWithOffset.cs`（`readonly record struct TimeWithOffset(TimeOnly Time, TimeSpan Offset)`）与 `Core/Values/ZoneOffset.cs`（`readonly record struct ZoneOffset(TimeSpan Offset)`），行结构与 `object?[]` 约定没动。PG `timetz` 按 `ColumnInfo.TypeName`（`timetz` / `time with time zone`）映射，只取时间与偏移，不带 BCL 的纪元日期；MySQL `time`、SQL Server `time`、SQLite 文本仍走原 CLR 分支。格式化走「带时区的时间」模式（`Default.TimeWithZone = "HH:mm:sszzz"`），空模式回退默认不抛异常；「时区」设置只作用于无偏移的 `DateTime`，出口对 `DateTimeOffset` 不再做 `ConvertTime`，`DisplayTimeZone` 不二次换算带偏移值，headless 断言切换时区后展示文本与 `UtcDateTime` / `Offset` 均不变。编辑侧形状渲染为只读并给原因（双 resx `Grid Time With Zone Readonly`），提交链路不写 Pending。
- **仍受限**：暂无 provider 产出 `ZoneOffset`，该分支就位等纯时区列单独成列；排序、复制/导出等拿不到列类型名的出口仍按原始 CLR 类型渲染。
- **格式串改 Z 口径**（PR #117）：2026-12-08 实拍 `capture-report-20261208.md` §4 给出五类真值——`yyyy-MM-dd HH:mm:ss`、`yyyy-MM-dd HH:mm:ss Z`、`HH:mm:ss`、`HH:mm:ss Z`、`yyyy-MM-dd`，带时区的输出形如 `15:21:44 +0800`。DataGrip 的模式串是 Java `DateTimeFormatter` 口径，`Z` 表示**无冒号偏移**；格式化出口改成按 Java 语义解释大写 `Z`（`zzz` 等 .NET 旧写法仍接受并保留 `+08:00` 形状，老配置不迁移），设置项显示串、预览、实际渲染三处共用同一模式串。`TimeWithZone` 默认由 `HH:mm:sszzz` 改为 `HH:mm:ss Z`。
- **设置页实拍值**（PR #121）：「在时区中显示时间数据」是空输入框（未设置即空，不回填系统时区）；「数据修改」三项默认 立即提交 ☐ / JOIN 编辑 ☑ / DML 预览 ☑；「URL 点击设置」四项全 ☐。
- **分类**：缺功能（已实现 #108 + #114 + #117 + #121）；只读编辑器样式与浮层文案待实拍。

### D26 自定义数字格式默认值

- **文档说法**：小数分隔符默认 `.`；分组分隔符留空；无限 `Infinity`；NaN `NaN`。
- **我们现状**：实测与文档一致（本次实拍 小数分隔符 `.`、无限 `Infinity`、NaN `NaN`）。
- **处置**：`纯文档口径（不改）`。
- **分类**：纯文档口径（不改）。

### D27 列头右键菜单项集合（实拍）

- **实拍**（DataGrip 2026.3，中文界面，右键列头）：复制列名称 / 选择列 `Ctrl+W` / 固定列 / 将此列及之前的列固定 / 隐藏列 / 隐藏其他列 / 管理列… `Ctrl+F12`。
- **我们现状**：#62 落地 17 项菜单，含适应窗口、排序升/降、ORDER BY 拆分等。**复核更正（2026-12-07 夜间）**：固定列两条并不缺失——`ColumnHeaderMenu.cs:28-29` 已登记 `FreezeColumn` / `FreezeThroughColumn`，`ResultGridView.HeaderMenu.cs:75-80` 接到 `PinCurrentColumn` / `FreezeThroughCurrent`，落 `ResultGridView.Columns.cs:216-245` 的 `FrozenColumnCount`，点下去真的改冻结区并回写状态栏。
- **2026-12-08 完整实拍**（`capture-report-20261208.md` §2，裁图 `capture-20261208/header-menu-top.png`、`header-menu-bottom.png`）：菜单是 **15 条 + 2 个分组标题**，顺序为 复制列名称 / 选择列 `Ctrl+W` / 固定列 / 将此列及之前的列固定 / 隐藏列 / 隐藏其他列 / 管理列… `Ctrl+F12` / 使列适应窗口 / 重置列宽 `Ctrl+Alt+Shift+向左箭头` / 分组头 `ORDER BY`（升序 `Alt+Shift+向上箭头`、降序 `Alt+Shift+向下箭头`）/ 分组头 `添加到 ORDER BY`（升序 `Alt+单击`、降序 `Alt+双击`）/ 设置本地筛选器 / 清除排序 `Ctrl+Alt+Shift+Backspace`（无排序整条置灰）/ 设置高亮显示语言… / 更改显示类型 ▸（子菜单）。据此，`ResetColumnsWidth`、`FitColumnWidthToViewport`、`ColumnSortReset`、`ColumnLocalFilter`、`ChangeColumnLanguage` 五项**从「推测」改判为实拍确认**；菜单已按此重建（PR #120）。
- **处置**：`部分`——实拍 7 项（复制列名称 / 选择列 `Ctrl+W` / 固定列 / 将此列及之前的列固定 / 隐藏列 / 隐藏其他列 / 管理列 `Ctrl+F12`）我方已齐。原记「推测」的其余列头动作，2026-12-08 对照官方资源包核对后按实名收口（实名来源：`docs/datagrip-grid-actions-20261208.md`）：

| 旧记录（推测） | 官方资源键 | 文案 |
| --- | --- | --- |
| `ResetColumnWidth` | `action.ResetColumnsWidth` | 重置列宽 |
| `FitColumnWidth` / `FitColumnWidthToViewport` | `action.FitColumnWidthToViewport` | 使列适应窗口 |
| `OrderAscending` | `action.Console.TableResult.ColumnSortAsc` | 升序 |
| `OrderDescending` | `action.Console.TableResult.ColumnSortDesc` | 降序 |
| `AddToSort` / `AddToOrderByAscending` | `action.Console.TableResult.ColumnSortAddAsc` | 添加升序 |
| `AddToSort` / `AddToOrderByDescending` | `action.Console.TableResult.ColumnSortAddDesc` | 添加降序 |
| `LocalFilter` | `action.Console.TableResult.ColumnLocalFilter` | 设置本地筛选器 |
| `ClearSort` | `action.Console.TableResult.ColumnSortReset` | 清除排序 |
| `HighlightLanguage` | `action.Console.TableResult.ChangeColumnLanguage` | 设置高亮显示语言… |
| `PivotValues` | — | **未证实，已从菜单移除**：官方 `DataGridBundle` 中查无同名字样，不置灰占位，也不进键位表与派发。 |

「管理列…」已接通，见下条；置灰未落地项（高亮语言、更改显示类型）待实拍后裁定。
- **「管理列…」已接通**（PR #113）：右键「管理列…」与 `Ctrl+F12` 走同一入口 `RaiseManageColumnsEntry`，面板列出全部列、逐列可见性勾选、按列名过滤、全选 / 全不选 / 恢复默认（回到面板打开时的快照），确定实时预览、取消与 Esc 连已预览的可见性一并回滚；会话级生效，落盘与否写 `TODO(colmanage)` 挂待实拍。面板宽高、行高、勾选框尺寸走控件默认密度，未编数值。
- **分类**：部分（菜单结构已按 #120 重建、实名已按 #125 收口；剩余未落地项是「更改显示类型」子菜单内容与本地筛选器变体，；已按 grid-plugin 描述文件与 ChangeColumnDisplayTypeAction 字节码收口（PR 见 #66，证据 `docs/evidence-display-type-20261214.md`）。

## 五、本轮取证受阻记录（2026-12-07 23:5x）

- **已取得**：设置页「数据库 > 数据编辑器和查看器」上半（限制 / 控件自定义 / 数据展示）实拍值；列头右键菜单实拍项集合（见 D27）；100% 缩放下表头结构（本地过滤漏斗 + 列名 + 列名右侧小箭头）。
- **未取得**：150% / 200% 缩放对照图、列头排序图标在悬停与排序后的形态、设置页下半（数据排序 / 数据修改）、筛选历史弹层与多列级别数字实拍。
- **受阻原因**：桌面捕获在 23:5x 后整屏全黑（DataGrip 进程存活，`list_apps` 仍可见），GUI 通道无法观察；且同轮内网格区坐标点击多次落偏（归一化坐标 0–1000，网格无 AX 节点可对齐）。
- **后续口径**：上述四项挂 `待实拍`，禁止凭文档图例直接实现像素细节；实拍恢复后按「键盘动作 + 屏幕裁图」方式取证，不再用裸坐标点击网格。
- **待实拍项未挂追踪（2026-12-07 夜间复核）**：#102 落地 D19/D20 后，代码（`ResultGridView.Rendering.cs` / `HeaderGesture.cs`）与本节都没写下「排序图标悬停形态、150%/200% 缩放下的图标尺寸与级别号字号 / 颜色」这组待实拍项，`docs/datagrip-window-checklist.md` 也没有对应 W-PAR 行。这组仍未取证，按上一行口径处理，不许按文档图例补。

## 六、2026.3 实机设置项逐项对照（D28）

> 取证基线：2026-12-07 在 DataGrip 2026.3 实机逐项核对；实测值为用户实机口径，最高优先级，不再猜测或改值。本批只同步能确定的部分；我方侧无对应设置项的条目记「缺设置项」并写明落点，不放假按钮 / 占位控件。与 §四 D7、D9、D22、D23、D26 交叉引用，不重复展开 backlog 细节。

### D28 数据编辑器和查看器设置默认值（19 项逐项对照）

判定口径：`一致` = 我方已有对应设置且默认值 / 状态对齐；`部分一致` = 值对齐但配套开关 / 持久化缺；`缺设置项` = 我方无对应字段与持久化；`不一致` = 已有对应项但默认值 / 状态与实拍不同。

| # | 设置项 | DataGrip 2026.3 实测 | 我方现状（代码落点） | 判定 | 动作 / 落点说明 |
| --- | --- | --- | --- | --- | --- |
| 1 | 页面大小限制 | 500，**已勾选** | `UiSettings.DefaultRowLimit = 500`（`src/DataSurf.Core/Settings/UiSettings.cs:30`）；无「启用页大小限制」独立勾选，行上限始终生效 | 部分一致 | 数值默认已对齐，不改；启用勾选列 backlog，落点 `UiSettings` 增 `PageSizeLimitEnabled`，设置页 SqlExecution 卡接线 |
| 2 | 结果集预取 | 100 | 无对应字段 / 持久化（见 D7） | 缺设置项 | backlog：`UiSettings` 增 `ResultSetPrefetchSize`（默认 100），连接读取链路消费 |
| 3 | 筛选器历史 | 10 | `UiSettings.FilterHistorySize`（默认 10，范围 1–100）已随 #106 落地，设置页「网格与导出」给 5/10/20/50 下拉，`FilterHistory` 会话内存环形缓冲按此截断 | 一致（容量）；持久化口径未取证 | 历史不落盘：文档只规定入口与容量，没有持久化口径，待实拍确认后再定 |
| 4 | 每值最大字节 | 204800 | 无字段；大对象走 LOB 查看窗（见 D7） | 缺设置项 | backlog：`UiSettings` 增 `MaxBytesPerValue`（默认 204800） |
| 5 | 显示文档中前 10 行预览 | 默认开启 | 无字段 | 缺设置项 | backlog：`UiSettings` 增 `PreviewFirstRowsEnabled`（默认 true），预览行数常量 10 |
| 6 | 默认在「编辑器中结果」中启用分页 | **未勾选** | 无字段 | 缺设置项 | backlog：`UiSettings` 增 `PagingInEditorResultEnabled`（默认 false） |
| 7 | 网格分页控件位置 | 网格底部（浮动） | `_pagingDock = GridLeft`（`src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs:30`），底部浮动；水平左 / 中 / 右对齐实拍未注明（见 D23） | 一致（位置类别）；水平对齐待取证 | 底部浮动口径已对齐；水平对齐列入开窗复核（W6），不预判改左 / 中 / 右 |
| 8 | 显示单元的快速操作弹出工具栏 | **勾选** | 无字段 | 缺设置项 | backlog：`UiSettings` 增 `CellQuickActionToolbarEnabled`（默认 true） |
| 9 | 启用快速操作弹出工具栏的自定义 | **勾选** | 无字段 | 缺设置项 | backlog：`UiSettings` 增 `CellQuickActionToolbarCustomizable`（默认 true） |
| 10 | 使用自定义字体 | **未勾选**；JetBrains Mono 13.0 / 行高 1.2 灰显不可编辑 | 网格字体无勾选 / 族 / 行高持久化；编辑器字体另属 EditorFont 卡（`SettingsWindow.EditorFont.cs`） | 缺设置项；灰显展示值按本批落地 | 本批在网格设置卡加只读灰显参考行展示「JetBrains Mono 13 · 1.2」，不切字体；勾选与持久化（`UseCustomGridFont / GridFontFamily / GridFontSize / GridLineHeight`）列 backlog |
| 11 | 交替行颜色 | **未勾选** | 无字段；无斑马纹开关 | 缺设置项 | backlog：`UiSettings` 增 `AlternatingRowColorEnabled`（默认 false） |
| 12 | 布尔值显示 | 文本 | 无全局显示方式字段；单元格布尔三态下拉是编辑路径（见 D9、D24） | 缺设置项 | backlog：`UiSettings` 增 `BooleanDisplay`（默认 text），渲染按文本 / 复选框切换 |
| 13 | 自动转置 | 从不 | 无自动转置策略字段；转置仅手动菜单（见 D8） | 缺设置项 | backlog：`UiSettings` 增 `AutoTranspose`（默认 never） |
| 14 | 自动检测二进制值 | 文本 + UUID | `BinaryDisplay`（`UiSettings.cs:223`，hex / base64 / decimal）是二进制渲染格式，与「自动检测二进制值」下拉属不同控制 | 缺设置项 | backlog：新增 `BinaryAutoDetect`（默认 text+uuid）；现有 `BinaryDisplay` 保留不动 |
| 15 | 默认启用本地筛选器 | **勾选** | `_filtersEnabled = true`（`ResultGridView.cs:100`），实例默认开启；未持久化到 `UiSettings` | 一致（默认态） | 默认态已对齐；「新网格默认值」的持久化口径列后续项，不在本批改 |
| 16 | 在网格文本单元中启用即时补全 | **勾选** | 无字段 | 缺设置项 | backlog：`UiSettings` 增 `GridInlineCompletionEnabled`（默认 true） |
| 17 | 将几何值显示为十六进制字符串 | **未勾选** | 无字段 | 缺设置项 | backlog：`UiSettings` 增 `GeometryAsHex`（默认 false） |
| 18 | 将数组值作为文本编辑 | **未勾选** | 无字段 | 缺设置项 | backlog：`UiSettings` 增 `ArrayAsTextEditable`（默认 false） |
| 19 | 自定义数字格式 | 小数点分隔符 `.`；无限 `Infinity`；NaN `NaN` | 无字段（见 D26） | 缺设置项 | backlog：`UiSettings` 增数字格式三元组（DecimalSeparator="."、Infinity="Infinity"、NaN="NaN"） |

**本批对照汇总**：一致 3（#3 筛选器历史 10、#7 底部浮动位置、#15 本地筛选默认开启）；部分一致 1（#1 数值 500 一致，启用勾选缺设置项）；不一致 0；缺设置项 15（#2、#4、#5、#6、#8、#9、#10、#11、#12、#13、#14、#16、#17、#18、#19）。

## 七、网格动作默认键位：资源核对（2026-12-08）

> **来源等级**：本节结论来自 DataGrip 安装目录 jar 内的动作声明 xml 与 keymap xml，记「资源核对」；与此前菜单文字、截图得到的「实拍」结论分开记录，二者并列、互不覆盖。既有实拍结论见 §一 D1、§四 D27，原文保留未改。
>
> **扫描范围**：安装目录 `C:\Users\xizxi\AppData\Local\Programs\DataGrip`，Python `zipfile` 全量扫描 1464 个 jar（`lib/`、`plugins/`、`modules/`）。keymap xml 共 11 个，全部位于 `intellij.platform.resources.jar`：`keymaps/$default.xml` 为默认基线，`idea/DefaultKeymap.xml` 为 136 字节骨架、无目标动作条目；另有 GNOME / KDE / XWin / Mac / Sublime / Emacs 等平台 keymap。本次以 `$default` 基线为准，已核对 `Default for XWin.xml` 未覆盖下表继承引用；其它平台的差异化覆盖未纳入本次对照。
>
> **解析口径**：`<keyboard-shortcut>` 为动作内联键盘条目；`use-shortcut-of="X"` 表示继承动作 X 在默认 keymap 中的快捷键，已回到 `$default.xml` 解析到具体键位；`<mouse-shortcut>` 为鼠标手势条目。xml 中无对应条目的记「资源内未检出」，不按实拍或文档反填。动作声明来源：`plugins/grid-plugin.jar` `META-INF/plugin.xml`、`modules/intellij.grid.impl.jar` `intellij.grid.impl.xml`；引用条目另见 `plugins/database-plugin.jar`、`modules/intellij.database.grid.impl.jar`、`modules/intellij.database.impl.jar`。

### 7.1 对照表

判定口径：`一致` = 资源默认键与目录现值相同；`不一致` = 资源有默认键且与目录现值不同；`目录未登记` = 资源有默认键，目录无对应条目；`资源未检出 · 沿用实拍` = 资源无条目，目录现值来自实拍手势；`资源未检出 · 目录无条目` = 资源无条目，目录也无条目。

| 动作实名（资源键） | xml 注册 id | 资源内默认键（资源核对） | 目录现值（`KeymapCatalog`） | 是否一致 | 来源等级 / 备注 |
| --- | --- | --- | --- | --- | --- |
| `action.ResetColumnsWidth` | `ResetColumnsWidth` | `Ctrl+Alt+Shift+Up`（继承 `ResizeToolWindowUp`，`$default.xml`） | `grid.reset.column.width`：`Ctrl+Alt+Shift+Left` | **不一致** | 资源核对；实拍菜单文字记 `Ctrl+Alt+Shift+向左箭头`（见 `docs/datagrip-grid-actions-20261208.md` §4），与资源基线向上箭头方向不同，待代码线 / 开窗复核裁决 |
| `action.Console.TableResult.ColumnSortReset` | `Console.TableResult.ColumnSortReset` | `Ctrl+Alt+Shift+Backspace`（内联） | `grid.clear.sort`：`Ctrl+Alt+Shift+Backspace` | 一致 | 资源核对 |
| `action.Console.TableResult.ColumnSortAddAsc` | `Console.TableResult.ColumnSortAddAsc` | 资源内未检出（无键盘 / 鼠标条目，无继承） | `grid.addtoorderby.ascending`：`Alt+Click`（实拍手势） | 资源未检出 · 沿用实拍 | 资源核对（未检出）；现值来源为实拍 |
| `action.Console.TableResult.ColumnSortAddDesc` | `Console.TableResult.ColumnSortAddDesc` | 资源内未检出；xml 无鼠标手势条目 | `grid.addtoorderby.descending`：`Alt+Double Click`（实拍 `Alt+双击`） | 资源未检出 · 沿用实拍 | 资源核对（未检出）；鼠标手势在 xml 无 `<mouse-shortcut>` 条目，沿用实拍，不反填资源值 |
| `action.Console.TableResult.ColumnSortAsc` | `Console.TableResult.ColumnSortAsc` | `Alt+Shift+Up`（继承 `MoveLineUp`） | `grid.order.ascending`：`Alt+Shift+Up` | 一致 | 资源核对 |
| `action.Console.TableResult.ColumnSortDesc` | `Console.TableResult.ColumnSortDesc` | `Alt+Shift+Down`（继承 `MoveLineDown`） | `grid.order.descending`：`Alt+Shift+Down` | 一致 | 资源核对 |
| `action.FitColumnWidthToViewport` | `FitColumnWidthToViewport` | 资源内未检出 | 目录无条目 | 资源未检出 · 目录无条目 | 资源核对（未检出） |
| `action.Console.TableResult.ColumnLocalFilter` | `Console.TableResult.ColumnLocalFilter` | 资源内未检出 | 目录无条目 | 资源未检出 · 目录无条目 | 资源核对（未检出） |
| `action.Console.TableResult.ChangeColumnLanguage` | `Console.TableResult.ChangeColumnLanguage` | 资源内未检出 | 目录无条目 | 资源未检出 · 目录无条目 | 资源核对（未检出） |
| `action.Console.TableResult.CopyColumnName` | `Console.TableResult.CopyColumnName` | 资源内未检出 | 目录无条目 | 资源未检出 · 目录无条目 | 资源核对（未检出） |
| `action.TableResult.SelectColumn` | `TableResult.SelectColumn` | `Ctrl+W`（继承 `EditorSelectWord`） | `grid.select.column`：`Ctrl+W` | 一致 | 资源核对；另有重复注册 id `Console.TableResult.SelectColumn`（`database-plugin.jar`），内联 `Ctrl+Space`，与本表动作不是同一注册 id，未计入对照 |
| `action.Console.TableResult.ColumnsList` | `Console.TableResult.ColumnsList` | `Ctrl+F12`（继承 `FileStructurePopup`） | `grid.manage.columns`：`Ctrl+F12` | 一致 | 资源核对 |
| `action.Console.TableResult.ShowPaginationAction` | `Console.TableResult.ShowPaginationAction` | 资源内未检出 | 目录无条目 | 资源未检出 · 目录无条目 | 资源核对（未检出） |
| `action.Console.TableResult.FirstPage` | `Console.TableResult.FirstPage` | 资源内未检出 | 目录无条目 | 资源未检出 · 目录无条目 | 资源核对（未检出） |
| `action.Console.TableResult.PreviousPage` | `Console.TableResult.PreviousPage` | `Ctrl+Alt+Up`（内联） | 目录无条目 | 目录未登记 | 资源核对；供 backlog 补登记 |
| `action.Console.TableResult.NextPage` | `Console.TableResult.NextPage` | `Ctrl+Alt+Down`（内联） | 目录无条目 | 目录未登记 | 资源核对；供 backlog 补登记 |
| `action.Console.TableResult.LastPage` | `Console.TableResult.LastPage` | 资源内未检出 | 目录无条目 | 资源未检出 · 目录无条目 | 资源核对（未检出） |
| `action.Console.TableResult.Reload` | `Console.TableResult.Reload` | `Ctrl+F5`（继承 `Refresh`） | 目录无条目 | 目录未登记 | 资源核对；供 backlog 补登记 |

### 7.2 待代码线修正（本次不改产品代码）

仅列「资源有默认键、与目录现值不一致」的条目；资源未检出的实拍手势不判不一致，保留现状。本 PR 只提交文档改动，下列条目转代码线处理。

| 动作实名 | 资源值（资源核对） | 目录现值（`KeymapCatalog`） | 目录条目 |
| --- | --- | --- | --- |
| `action.ResetColumnsWidth` | `Ctrl+Alt+Shift+Up`（继承 `ResizeToolWindowUp`） | `Ctrl+Alt+Shift+Left` | `grid.reset.column.width` |

资源有默认键、目录尚未登记的动作（属于 backlog 补登记，不属于现值冲突）：`Console.TableResult.PreviousPage` `Ctrl+Alt+Up`、`Console.TableResult.NextPage` `Ctrl+Alt+Down`、`Console.TableResult.Reload` `Ctrl+F5`。

### 7.3 与既有实拍结论的并列说明

- §四 D27 实拍「选择列 `Ctrl+W`」「管理列… `Ctrl+F12`」与本次资源核对一致；实拍原文保留，未改写。
- §一 D1、§四 D27 记录的 Alt+单击（追加升序）、Alt+双击（追加降序）为实拍手势；资源 xml 对 `ColumnSortAddAsc` / `ColumnSortAddDesc` 无键盘与鼠标条目，本次核对既不能证实也不能证伪该手势，仍沿用实拍记录。
- `docs/datagrip-grid-actions-20261208.md` §4 标注「重置列宽 `Ctrl+Alt+Shift+向左箭头` 尚未从键位表核对，仅来自实拍菜单文字」；本次资源核对结果为 `Ctrl+Alt+Shift+Up`（向上箭头），与实拍向左箭头方向不同。该差异留待代码线 / 开窗复核裁决，本节不覆盖实拍原文。

### 7.4 复现口径

- 扫描方式：`zipfile` 遍历安装目录全部 jar；读取 `intellij.platform.resources.jar` 的 `keymaps/$default.xml`、`idea/DefaultKeymap.xml`；在动作声明 xml 中提取 `<keyboard-shortcut>`、`<mouse-shortcut>` 与 `use-shortcut-of` 属性，继承引用回到 `$default.xml` 解析。
- 基线范围：本次结论基于 `$default` 基线。其它平台 keymap 对同一继承动作存在差异化覆盖（例如 Mac 下 `EditorSelectWord` 为 `Alt+Up`、`Refresh` 为 `Meta+R`），未纳入本次对照；如需其它平台口径需另行扫描对应 keymap 文件。

## 八、2026-12-08 实拍取证汇总（capture-report-20261208 及其增量）

本节只做索引与结论挂接，不复述每条细节；逐项读数在原始报告里。

### 8.1 证据清单

| 证据 | 路径 | 覆盖 |
| --- | --- | --- |
| 实拍报告 | `artifacts/datagrip-ref/capture-report-20261208.md` | §1 表头与排序标记、§2 列头菜单 15 条 + 2 分组头、§3 筛选历史、§4 设置页下半段、§5 ORDER BY 条补全、§6 未取到项、§8 缩放三档 |
| 裁图 12 张 | `artifacts/datagrip-ref/capture-20261208/` | `header-icons-idle`、`sort-single-key`、`sort-two-keys-levels`、`header-menu-top/bottom`、`filter-history-popup`、`settings-01..06`、`zoom-100/150/200` |
| 缩放量测（设置导航树行距） | `artifacts/datagrip-ref/measurements-20261208.md` | 行距 100% = 24.5px、150% ≈ 39、200% = 49，倍数 1.00 / 1.59 / 2.00 |
| 缩放量测（网格裁图） | `artifacts/parity-diff/zoom-measure-20261208.md` | 150/200 两档表头、行、图标、箭头、药丸的实测值与 200/150 比值 |
| 动作实名表 | `docs/datagrip-grid-actions-20261208.md` + `artifacts/datagrip-ref/dg-grid-action-keys.txt` | 官方资源键、纠偏表、未证实项、分页动作六项 |
| 设计值 | `docs/ui-tokens.md`「设计值（2026-12-08）」节 | 主题 JSON / 图标 SVG 取到的字号、行高、图标画布 |

### 8.2 已并入实现的条目

| 条目 | 实拍结论 | 落地 |
| --- | --- | --- |
| D2 / D19 排序级别号 | 单键只有 `∧`，≥ 2 键才 `∧ 1` / `∧ 2` | #119 |
| D27 列头菜单 | 15 条 + 2 分组头，5 项由推测转实拍确认 | #120（结构）、#125（实名） |
| D27 新增手势 | `Alt+单击` = 添加升序，`Alt+双击` = 添加降序 | #120 |
| D22 筛选历史 | 单条为完整条件串、无表头无图标、空态「没有数据」 | #118 |
| D25 时间格式 | 带时区用 `Z`（无冒号偏移），`HH:mm:ss Z` / `yyyy-MM-dd HH:mm:ss Z` | #117 |
| D23 / D28 设置默认 | 分页位置 `网格底部(浮动)`、时区空输入、数据修改三项、URL 点击四项全关 | #121 |
| 行数药丸 | `N 行 ▾ ⋮` 三段常显 | #123 |
| IDE 缩放 | 重排版非位图放大，`值 × 系数` 贯通行高、表头、字号、树行高 | #124 |

### 8.3 证据偏差（必须记着）

- `capture-20261208/zoom-100.png` 实拍到的不是数据网格，而是「设置 > 外观」的缩放滑块页；因此**网格在 100% 下的绝对像素值没有基线**，只能报 150/200 两档与 200/150 比值（`zoom-measure-20261208.md` §0）。需要 100% 基线时按同框重拍网格，不得反推。
- `measurements-20261208.md` 的 24.5 / 39 / 49 是**设置导航树文本行距**，不是网格行高，不能拿来当表头或数据行高的实拍值。

### 8.4 仍未取证（继续挂待实拍）

- 150% / 200% 下数据网格的行高、表头、图标边长（100% 基线缺失，见 8.3）。
- DGREF 7 个缺口（Test Connection 成功/失败、设置页 Grid、设置页 Diagnostics、改动标记 + Reset to Default、Editor General 深色等）。
- 整页分页条（需多页数据）；本轮只拍到右下角药丸。
- 多条筛选历史时的排序与容量表现。
- 渲染实测：所有「设计值」都还没在本机渲染中复拍比对，`docs/ui-tokens.md` 的设计值节已单列挂账。
