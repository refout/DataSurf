# 网格对齐 DataGrip 2026.3 — 四条硬偏差收口记录

## 0. 基线与门禁

- 仓库 worktree：`C:\ds-wt-smoke2`，分支 `wt/smoke2`，base `main`（HEAD `dd61fb1`）。
- 构建：`dotnet build DataSurf.slnx -c Debug` —— **0 警告 / 0 错误**。
- 非 UI 测试（本批约束不开窗、不跑 `DS_UI_*`、不跑整链）：

| 项目 | 通过 / 总计 |
| --- | --- |
| Core | 444（基线 433 + 本批 11） |
| Sql.Structure | 62 |
| Contract | 37 |
| Architecture | 7 |
| Providers.MySql | 17 |
| Providers.SqlServer | 15 |

- `dotnet format DataSurf.slnx --verify-no-changes`：干净（exit 0）。

## 1. 范围与约束（务必先读）

本批被约束为**全程不开窗**：不启动 DataSurf/Avalonia、不跑 UI 自检与截图、只跑非 UI 分项目测试。因此本批落地两类内容：

1. **纯规则入 Core**：列头菜单规格、手势意图判定、ORDER BY / 筛选浮层 / 状态栏文案与配色常量，全部离线可单测。
2. **桌面配色常量对齐**：选中行浅/深底色换成实拍目标值，并用 WCAG 对比度核算把关。

**仍待 UI 槽位接线（本批未改运行时行为）**：列头单击改选整列、Alt 手势接事件、15 项列头菜单挂到表头右键、筛选浮层布局/定位重做、右下胶囊与状态栏 SUM 控件落地。这些改动需要在可开窗、可截图、可跑 Ui.Tests 的槽位完成视觉与行为验收；本批不做盲接，避免留下粗糙控件。

## 2. 四条偏差落点与状态

### 偏差 1：列头选择与排序口径 —— 规则已落地，运行时接线待办

目标口径：单击列头=选中整列（整列高亮，状态栏 `SUM/x 个单元`），不改 ORDER BY；`Alt+单击` 追加升序；`Alt+双击` 追加降序；`Ctrl+Alt+Shift+Backspace` 清除排序；排序走列头右键菜单。

- 纯规则：
  - `src/DataSurf.Core/Results/GridParity/HeaderGesture.cs` —— `Interpret`（单击/Alt 单击/Alt 双击 → 选择列 / 追加升序 / 追加降序）、`IsClearSort`（Ctrl+Alt+Shift+Backspace）。
  - `src/DataSurf.Core/Results/GridParity/ColumnHeaderMenu.cs` —— 15 项菜单规格与固定顺序。
  - `src/DataSurf.Core/Results/GridParity/GridParityText.cs` —— `OrderByLabel.Render`（`amount` / `amount DESC`，多列按序）。
- 现状入口（待接线处）：
  - `src/DataSurf.Desktop/Grid/View/ResultGridView.Rendering.cs:140-144`（排序热区 `sortButton.PointerPressed`）。
  - `src/DataSurf.Desktop/Grid/View/ResultGridView.Rendering.cs:156-161`（列名 `label.PointerPressed`）。
  - 现状两处单击即 `SortRequested`（回库排序），需改为：裸单击只调列选择；Alt 组合走追加；清除排序接 `ClearSortRequested`。
  - 现有大串单元格/行右键菜单在 `ResultGridView.Interaction.cs:260-744`，与目标「列头右键 15 项」是两套入口，待拆分为表头菜单。

### 偏差 2：选中行颜色 —— 已落地，对比度达标

- 目标值：浅色 `#A6D2FF`、深色 `#214283`（原浅 `#CCE8FF` / 深 `#223352`）。
- 落点 `src/DataSurf.Desktop/Shell/Chrome/Palette.cs`：
  - L28 初始画刷 `RowSelected` → `#214283`。
  - L107 深色 `Scheme.RowSelected` → `#214283`。
  - L140 浅色 `Scheme.RowSelected` → `#A6D2FF`。
- 纯常量与对比度断言：`ParityColors`、`GridParityTests.选中行底色与主文字对比度达到AA`。
- 三态取值依据：
  - **选中（聚焦）**：实拍目标蓝，主文字（Code/Text）按新底色重算对比度，均 ≥4.5:1（AA）。
  - **选中（失焦）**：保留 `#26303D`（深）/ `#EAF3FF`（浅），比聚焦选中更去饱和、更贴近表面层，主文字对比度 7.19 / 13.09。
  - **悬停**：保留 `#232528`（深）/ `#F2F6FC`（浅），中性表面色，不与选中态混淆，主文字对比度 8.27 / 13.51。

WCAG 对比度核算（`Contrast.Ratio`，AA 正文阈值 4.5:1）：

| 组合 | 比值 | 是否达标 |
| --- | --- | --- |
| 浅选中 `#A6D2FF` / 正文 `#24292F` | 9.27 | 达标 |
| 浅选中 `#A6D2FF` / 正文 `#2B2F36` | 8.50 | 达标 |
| 深选中 `#214283` / 正文 `#BCBEC4` | 5.20 | 达标 |
| 深选中 `#214283` / 正文 `#C5C8CE` | 5.77 | 达标 |
| 浅选中 / 弱化文字 `#5F6672` | 3.66 | 不达标（弱化文字不作正文；选中行主要使用 Code/Text，待 UI 槽位复核弱化色） |
| 深选中 / 弱化文字 `#9A9EA6` | 3.60 | 同上 |

### 偏差 3：本地筛选浮层 —— 文案/宽度常量已落地，布局定位待办

目标：标题 `<列名> 的本地筛选器`；表头两列 `值 / 计数`；逐值复选框 + 计数；底部「选择一个复选框来筛选行」；筛选后「匹配数 N」；宽约 210px，漏斗下方展开、不遮表头。

- 常量落点 `src/DataSurf.Core/Results/GridParity/GridParityText.cs`（`FilterPopupSpec`）：`Title`、`ValueHeader`、`CountHeader`、`SelectHint`、`Matched`、`Width=210`。
- 现状浮层（待重做处）：`src/DataSurf.Desktop/Grid/Filtering/ResultGridView.Filter.cs:240-451`（`BuildValueFilterPanel`，当前宽 420、标题只放列名、条件框/搜索/全选清空/应用取消结构与实拍不同）。
- 自检入口保留：`DebugFilterPanel`、`DebugOpenHeaderFilter`、`DebugCheckHeaderFilterValue`（同文件 528-583），供 UI 槽位验收。

### 偏差 4：右下胶囊 + 状态栏 SUM —— 文本格式已落地，控件待办

目标：右下浮动胶囊 `3 行 ⋮`；底部状态栏右侧 `SUM: 115.25  6 个单元  3 行`（选列/选行时数值与单位随实际变化）。

- 格式落点 `GridParityText.cs`（`GridStatusText.Pill` / `GridStatusText.Sum`）。
- 现状：右下为分页浮动条 `ResultGridView.P3FloatingBar.cs`（分页器，非行计数胶囊）；底部聚合条在 `ResultGridView.Aggregate.cs`，文本口径与目标 `SUM: … 个单元 … 行` 不同，待 UI 槽位对齐。

## 3. 列头菜单置灰项及原因（15 项顺序照 DataGrip）

| # | 文案 | 状态 | 置灰原因 |
| --- | --- | --- | --- |
| 1 | 复制列名称 | 启用 | — |
| 2 | 选择列 | 启用 | — |
| 3 | 固定列 | 启用 | — |
| 4 | 将列及之前的列固定 | 启用 | — |
| 5 | 隐藏列 | 启用 | — |
| 6 | 隐藏其他列 | 启用 | — |
| 7 | 管理列 | 置灰 | 列管理面板尚未接入，待桌面 UI 槽位补齐 |
| 8 | 列值透视图 | 置灰 | 透视图视图尚未接入，待桌面 UI 槽位补齐 |
| 9 | 重置列宽 | 启用 | — |
| 10 | ORDER BY 升序 | 启用 | — |
| 11 | ORDER BY 降序 | 启用 | — |
| 12 | 添加到 ORDER BY | 启用 | — |
| 13 | 设置本地筛选器… | 启用 | — |
| 14 | 清除排序 | 启用 | — |
| 15 | 设置高亮显示语言 | 置灰 | 当前列语言仅作文本着色，尚未提供语言切换入口 |

## 4. 本批改动文件清单

- `src/DataSurf.Core/Results/GridParity/ColumnHeaderMenu.cs`（新增）
- `src/DataSurf.Core/Results/GridParity/HeaderGesture.cs`（新增）
- `src/DataSurf.Core/Results/GridParity/GridParityText.cs`（新增）
- `tests/DataSurf.Core.Tests/Results/GridParityTests.cs`（新增，11 个用例）
- `src/DataSurf.Desktop/Shell/Chrome/Palette.cs`（选中行底色对齐）

## 5. 待 UI 槽位续做点

1. 表头裸单击改选整列（整列高亮 + 状态栏单元计数），不再回库排序；Alt 单击/双击接追加升/降序；`Ctrl+Alt+Shift+Backspace` 清除排序。
2. 15 项列头右键菜单挂到表头，启用项接现有列冻结/隐藏/筛选/排序方法，置灰项按上表原因；排序列头箭头与顶部 ORDER BY 条按 `OrderByLabel` 渲染。
3. 筛选浮层重做：210px、`值/计数` 两列表头、标题文案、底部提示与「匹配数 N」、漏斗下方展开不遮表头。
4. 右下 `N 行 ⋮` 胶囊与状态栏 `SUM: … 个单元 … 行` 控件落地，数值随选列/选行联动。
5. 上述接线完成后补 Ui.Tests 用例，并在可开窗槽位截图比对 `pixel-diff.md` 阈值。
