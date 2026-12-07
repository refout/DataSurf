# DataGrip 2026.3 文档 ↔ DataSurf 现状差异台账

- 取证基线：官方 2026.3 版本化页面，抓取日期 2026-12-07；原文归档见 `artifacts/datagrip-docs/`。
- 差异分类：
  - `语义错（必须改）`：交互语义、触发口径、数据口径与文档不一致，按文档 2026.3 修正；改前需开窗复核的，在「处置」注明挂起条件。
  - `缺功能（进 backlog）`：文档有功能 / 设置项，本地无对应实现，列入复刻 backlog。
  - `纯文档口径（不改）`：双方口径一致，或仅文案 / 归类差异，不改代码。
- 每条结构：文档说法 / 我们现状 / 差异 / 处置。代码位置为静态核对结果；标注「待静态复核」的项在第二阶段补证据。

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
- **我们现状**：排序指示槽带优先级序号，`priority = i + 1`（1 起始）；渲染时仅 `priority > 1` 才画数字，首列（优先级 1）只画箭头、不画级别号。代码：`src/DataSurf.Desktop/Grid/View/ResultGridView.Rendering.cs:217` `SortIndicator`、`:238` `if (priority > 1)`；优先级赋值 `ResultGridView.cs` `SortOrderFor`。
- **差异**：DG 各级别列都显示级别号（首列显示 1）；我们第一列不显示 1，只在第二列及以后显示 2、3…。
- **处置**：`语义错（必须改）`——补首列级别号渲染（优先级 1 也显示 1），位置与字号按实拍刻度对齐；代码落点 `ResultGridView.Rendering.cs:217-251`。该项不依赖开窗，可先改渲染条件；首列序号的实拍位置待第三阶段清单核对。
- **分类**：语义错（必须改）。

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

## 三、待第二阶段静态核对的条目

- 菜单入口 → 实现链路抽查：`已实现` 行的 action 是否能从 UI 入口走到实现、符号是否存在、有无半截实现（方法在但无人调用）。
- `部分` 行缺半定位：逐条写明缺的是入口 / 参数 / 回显 / 持久化。
- D10 默认值口径闭环。
