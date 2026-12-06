# DataGrip 2026.3 参考采集执行清单

用途：本文件是给 **具备桌面控制权限的一方**（MainAgent 或用户）照单执行的采集脚本级清单。执行完把图丢进 `artifacts/datagrip-ref/`，命名按 `dg2026.3_<场景>_<light|dark>_<100|150>.png`。

## 0. 前置

- DataGrip 2026.3，纯色主题（Settings → Appearance → Theme 里先关掉任何材质/透明效果），缩放 100% 优先。
- 五个连接已就绪：PG `10.0.0.10:54321/datasurf_probe`、MySQL `10.0.0.10:33306/datasurf_probe`、SQL Server `10.0.0.10,31433/datasurf_probe`、SQLite 本地、Redis。
- 建议固定窗口尺寸 1600×1000 再截，便于像素比对。

## 1. 主窗口（3 张）

1. 连上 PG，展开 `datasurf_probe` → `public` → 若干表，打开一张表的数据页。
2. 打开一个控制台，跑 `select * from <表> limit 500;` 让结果网格出现。
3. 截图：`dg2026.3_main_window_light_100.png`（已有基线）、`dg2026.3_main_window_with_grid_light_100.png`、切深色后 `..._dark_100.png`。

## 2. 数据源弹窗（10 张）

`File → Data Sources and Drivers`（或 Ctrl+Alt+Shift+S）：

1. 选中 PG 连接，逐页截：General / Options / SSH/SSL / Schemas / Advanced → `dg2026.3_ds_<page>_light_100.png`。
2. 切深色重复一遍 → `_dark_100.png`。
3. 在 General 页点 `Test Connection`，成功态截一张；故意改错密码再点，失败态截一张。

## 3. 设置页（14 张）

`Ctrl+Alt+S`：

1. 左侧树展开，逐分类截：Appearance / Editor / Data Sources / SQL Execution / Grid / Keymap / Diagnostics → `dg2026.3_settings_<page>_light_100.png`。
2. 切深色重复 → `_dark_100.png`。
3. 顺便截一张「改动标记 + Reset to Default」的状态（改一项后不 Apply）。

## 4. 结果网格排序（6 张 + 交互记录）

用 PG 与 MySQL 各做一个含 NULL 的结果集（如 `select null::int as a, 1 as b union all select 2, 2 union all select null, 3;`）：

1. 点列头一次 → 升序（截 `dg2026.3_grid_sort_asc_light_100.png`），记录箭头样式与 NULL 位置。
2. 再点 → 降序（截 `..._desc_...`），记录 NULL 位置是否翻转。
3. 再点 → 回到不排序（截 `..._none_...`）。
4. 按住 Shift 点第二列 → 多列（截 `..._multi_...`），记录列头是否显示 1/2 序号、序号位置与字体。
5. 深色重复 3 张。

## 5. 筛选浮层（4 张）

点某列漏斗图标：

1. 浮层打开态（截 `dg2026.3_grid_filter_popup_light_100.png`），量：浮层宽高、离列头距离、是否遮表头、条件行高度、值列表高度、按钮高度。
2. 输入条件后应用 → 截结果态。
3. 点清空 → 截清空后态。
4. 深色重复打开态一张。

## 6. 行三态（6 张）

1. 选中一行（单击行首）→ 截 `dg2026.3_grid_row_selected_light_100.png`。
2. 鼠标悬停另一行 → 截 `..._hover_...`。
3. 点一下编辑器让网格失焦（选中仍在）→ 截 `..._inactive_selected_...`。
4. 深色重复 3 张。
5. 取色：三态背景 RGB + 文字 RGB，算 WCAG 对比度，写进 `interaction-notes.md` §4.3。

## 7. 右键菜单（4 张）

1. 结构树表节点右键 → `dg2026.3_menu_tree_light_100.png`。
2. 网格单元格右键 → `dg2026.3_menu_grid_light_100.png`。
3. 深色各一张。

## 8. 量测（写进 `docs/ui-parity-plan.md` §5）

对设置页与数据源弹窗各量一遍并记数值：

- 弹窗外边距、分组标题到内容、标签到输入框、输入框到按钮、按钮之间、列表项内边距、分页标签高、按钮高度、图标尺寸、图标-文字间距、标签/输入框/复选框左对齐 x。

判定列填「对齐 / 需改」，与「DataSurf 现状」列（`docs/ui-parity-plan.md` §6.8 已有基线）逐项比。

## 9. 已知阻塞

- 2026-12-07：子智能体与本 Organizer 会话都无法取得桌面控制权限（`Computer Use is only available to MainAgent`），DataGrip 窗口在 Main 桌面、代理 shell 在 PIP 隔离桌面，`SendInput`/`PostMessage` 均无法驱动弹窗。已产出：主窗浅色 1 张（`PrintWindow` 抓取）+ 交互核对点清单 `interaction-notes.md`。其余 23 个场景必须由 MainAgent 或用户按本清单补拍。
