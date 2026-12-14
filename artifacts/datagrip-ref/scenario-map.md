# DataGrip 2026.3 参考场景 ↔ 实拍图映射（45 张）

按 `capture-checklist.md` 的 23 个场景口径归并（深色作为同场景变体，不单独计场景）。实际存量 **45 张**，覆盖 **17 / 23** 个场景，另有两个场景在 DataGrip 里没有对应设置页（见 §2 备注），**4 个场景缺口**。

## 1. 场景映射表

| # | 场景 | 应有文件（浅/深 × 100%） | 实到 | 状态 |
| --- | --- | --- | --- | --- |
| 1 | 主窗口（含结果网格态） | `main_window_light_100`、`main_window_with_grid_light_100`、`..._dark_100` | 3 | 齐 |
| 2 | 数据源弹窗 General | `ds_general_light/dark_100` | 2 | 齐 |
| 3 | 数据源弹窗 Options | `ds_options_light/dark_100` | 2 | 齐 |
| 4 | 数据源弹窗 SSH/SSL | `ds_sshssl_light/dark_100` | 2 | 齐 |
| 5 | 数据源弹窗 Schemas | `ds_schemas_light/dark_100` | 2 | 齐 |
| 6 | 数据源弹窗 Advanced | `ds_advanced_light/dark_100` | 2 | 齐 |
| 7 | **Test Connection 成功态** | `ds_test_success_light_100` | 0 | **缺** |
| 8 | **Test Connection 失败态（错密码原文）** | `ds_test_failure_light_100` | 0 | **缺** |
| 9 | 设置页 Appearance | `settings_appearance_light/dark_100` | 2 | 齐 |
| 10 | 设置页 Editor General | `settings_editor_general_light/dark_100` | 2 | 齐（深色 2026-12-14 补拍） |
| 11 | 设置页 Data Editor | `settings_data_editor_light/dark_100` | 2 | 齐 |
| 12 | 设置页 SQL Execution | `settings_sql_execution_light/dark_100` | 2 | 齐 |
| 13 | 设置页 Keymap | `settings_keymap_light/dark_100` | 2 | 齐 |
| 14 | 设置页 Grid | `settings_grid_light/dark_100` | 0 | **无独立页**：网格分页/控制自定义在「数据库 › 数据编辑器和查看器」页内，已由 `settings_data_editor_dark_100` 记录 |
| 15 | 设置页 Diagnostics | `settings_diagnostics_light/dark_100` | 0 | **无设置页**：诊断入口在 Help › 诊断工具 动作组，已由 `help_diagnostics_actions_dark_100` 记录 |
| 16 | 改动标记 + Reset to Default 状态 | `settings_dirty_reset_light_100`、`..._dark_100` | 1（深色） | **浅色缺**；深色已拍到「还原更改」+ 橙色改动行 |
| 17 | 排序：升序（含 NULL 位置） | `grid_sort_asc_light/dark_100`、`grid_sort_none_light_100` | 3 | 齐 |
| 18 | 排序：降序（NULL 是否翻转） | `grid_sort_desc_light/dark_100` | 2 | 齐 |
| 19 | **排序：多列 + 列头 1/2 序号** | `grid_sort_multi_light_100` | 0 | **缺** |
| 20 | 筛选浮层打开态 | `grid_filter_popup_light/dark_100` | 2 | 齐 |
| 21 | 筛选应用态 / 清空态 | `grid_filter_applied_light_100`、`grid_filter_cleared_light_100` | 1（应用态） | **清空态缺** |
| 22 | 行三态（选中 / 悬停 / 失焦选中） | `grid_row_{selected,hover,inactive_selected}_{light,dark}_100` | 6 | 齐（含取色依据） |
| 23 | 右键菜单（结构树 / 单元格 / 列头） | `menu_tree_*`、`menu_grid_cell_*`、`menu_grid_header_*`（各浅深） | 6 | 齐，且比清单多一组「列头右键」——正是本次列头改口径的直接依据 |

合计实到 **45** 张；齐 **17** 场景，另有两项用替代图记录（Grid 无独立页、Diagnostics 无设置页），缺 **4** 场景。

## 2. 缺口清单（含已知未拍）

| 缺口 | 影响的验收项 | 补拍要点 |
| --- | --- | --- |
| Test Connection 成功 / 失败（#7、#8） | 数据源弹窗的「连接结果区」文案与错误原文呈现 | 两个状态各一张，失败态要能读到认证错误原文 |
| 设置页 Grid、Diagnostics、改动标记（#14、#15、#16） | 网格行为设置项是否与 DataGrip 同名同序；Reset to Default 的位置与置灰规则 | Grid 页优先，用来复核列头/行高/选中色设置项。2026-12-14 核实：DataGrip 没有独立 Grid 页，网格分页/控制项在数据编辑器和查看器页内；没有 Diagnostics 设置页，诊断在 Help › 诊断工具；设置页没有页级 Reset 按钮，改动后页头出现「还原更改」链接，点它整页回默认 |
| 多列排序（#19） | 列头 1/2 序号的位置、字体、间距 | 两列 Alt+单击各一次后截图 |
| 筛选清空态（#21） | 清空后是否回到「选择一个复选框来筛选行」提示 | 应用筛选后再点清空 |
| Editor General 深色（#10 变体） | 深色下编辑器设置页色调 | 切深色复拍一张 |
| **150% / 200% 缩放** | 缩放线性、无发虚/错位 | 主窗 + 设置页各两档，共 4 张 |

## 3. 已用于代码修正的四条实拍依据

| 偏差 | 依据文件 |
| --- | --- |
| 列头单击选列、右键/Alt 排序、列头右键菜单 15 项 | `menu_grid_header_light/dark_100.png`、`grid_sort_asc/desc/none_*` |
| 选中行底色 `#A6D2FF` / `#214283` | `grid_row_selected_light/dark_100.png`、`grid_row_inactive_selected_*` |
| 筛选浮层标题 `值 / 计数`、底部提示、约 210px 宽 | `grid_filter_popup_light/dark_100.png`、`grid_filter_applied_light_100.png` |
| 右下 `3 行 ⋮` 胶囊、状态栏 `SUM: 115.25  6 个单元  3 行` | `main_window_with_grid_light/dark_100.png` |
