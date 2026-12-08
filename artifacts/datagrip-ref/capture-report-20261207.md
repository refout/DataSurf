# DataGrip 2026.3 参考图采集报告（2026-12-07）

主会话在 XIZXI 本机用 `computer_use` 实拍，窗口最大化 1564×777 逻辑像素，缩放 100%。主题 `Islands Light` / `Islands Dark`（DataGrip 2026.3 新 UI 默认族），采集结束后已恢复 `Islands Light`，并清掉排序、筛选，DataGrip 保持原状。

## 1. 已采清单（42 张）

主窗 3：`main_window_light`、`main_window_with_grid_light`、`main_window_with_grid_dark`。

数据源弹窗 10：`ds_{general,options,sshssl,schemas,advanced}_{light,dark}`。

设置页 9：`settings_{appearance,data_editor,sql_execution,keymap}_{light,dark}`、`settings_editor_general_light`。

结果网格 15：
- 排序：`grid_sort_{asc,desc,none}_light`、`grid_sort_{asc,desc}_dark`
- 筛选：`grid_filter_popup_{light,dark}`、`grid_filter_applied_light`
- 行三态：`grid_row_{selected,hover,inactive_selected}_{light,dark}`
- 菜单：`menu_grid_header_{light,dark}`、`menu_grid_cell_{light,dark}`、`menu_tree_{light,dark}`

## 2. 关键交互结论（直接影响 1:1 复刻）

**列头不是“点一下就排序”。** DataGrip 2026.3 里单击列头是**选中整列**（整列高亮，状态栏出现 `SUM/n 个单元` 聚合），不会改 ORDER BY。排序入口有三条：

1. 列头右键 → `ORDER BY` → 升序 / 降序；
2. `Alt + 单击` 列头 → 追加升序，`Alt + 双击` → 追加降序；
3. 列头右键 → `添加到 ORDER BY` → 升序 / 降序。

清除排序是 `Ctrl+Alt+Shift+Backspace`。排序列头显示上下箭头，`ORDER BY` 条显示 `amount` / `amount DESC`。

**列头右键菜单完整项**：复制列名称、选择列、固定列、将列及之前的列固定、隐藏列、隐藏其他列、管理列、列值透视图、重置列宽、ORDER BY（升序/降序）、添加到 ORDER BY（升序/降序）、设置本地筛选器、清除排序、设置高亮显示语言。

**筛选浮层**：标题是 `<列名> 的本地筛选器`，下面是带放大镜的搜索框，表头两列 `值 / 计数`，逐值复选框，底部提示 `选择一个复选框来筛选行`，筛选后变成 `匹配数 N`。浮层宽度约 210px，从漏斗图标下方展开，不遮表头行。

**网格形态**：表头一行列名 + 一行漏斗/排序图标；其上还有 `WHERE` 与 `ORDER BY` 两个横条；行号栏独立；右下角浮动 `3 行 ⋮` 胶囊；底部状态栏左侧是面包屑，右侧是 `SUM: 115.25  6 个单元  3 行` 加缩放与通知图标。

## 3. 颜色实测（单点采样，需复核）

| 位置 | Islands Light | Islands Dark |
|---|---|---|
| 选中行 | `#A6D2FF` (166,210,255) | `#214283` (33,66,131) |
| 表头底 | `#FFFFFF` | `#191A1C` |
| 网格空白底 | `#FFFFFF` 附近 | `#1F2024` 附近 |

对照 DataSurf 现状：浅色选中 `#CCE8FF`、深色 `#223352`。两者都偏灰、饱和度不足，和 DataGrip 的 `#A6D2FF` / `#214283` 有明显差，属于需要改的项。深色表头 `#191A1C` 也比 DataSurf 更深。

## 4. 设置页结构

左侧树顶层：数据库、外观与行为、系统设置、文件颜色、作用域、通知、数据编辑器和查看器、受信任的位置、必需插件、快速列表、路径变量、Presentation Assistant、按键映射、编辑器、插件、版本控制、语言、AI、工具、Backup and Sync、高级设置。

外观页顶部是 `主题` 下拉 + `与操作系统同步` 复选框，下面是编辑器配色方案、自定义字体、UI 选项（紧凑模式、平滑滚动、助记键、主菜单位置）、树视图缩进。主题下拉候选：Islands Dark / Islands Light / Islands Darcula / High Contrast / Dark / Light / Light with Light Header / Darcula。

DataGrip 2026.3 没有独立的 `Diagnostics` 设置分类，对应内容分散在 `系统设置`（HTTP 代理、更新、服务器证书）和 `工具` 下，原先清单里的该项按“不存在”处理。

## 5. 未采到 / 缺口

- **测试连接成功/失败态**：弹窗左下 `测试连接` 链接点击后无任何回显（多次精确点、Alt+T 均无反应），两张冒烟图已删除，避免冒充证据。若要补，可改用 `右键数据源 → 打开…` 后从主工具栏触发，或直接以 DataSurf 自身截图为准。
- **多列排序截图**：`Alt+单击` 在自动化注入下被当成普通单击，`添加到 ORDER BY` 菜单项点击也未落第二列，只有单列证据。可用 `Ctrl+Alt+Shift+Backspace` 后重试，或人工补一张。
- **缩放 150%/200%**：本轮只做 100%，未改 Windows 缩放，避免影响用户桌面。
- **SSH/SSL 展开态、Schemas 勾选细节**：只采默认折叠态。

## 6. 对 DataSurf 的直接影响

1. 结果网格列头行为要改成“单击选列 + 右键/Alt 排序”，否则和 DataGrip 的手感不一致。
2. 选中行两套颜色要按实测值调，浅色往 `#A6D2FF` 靠、深色往 `#214283` 靠。
3. 筛选浮层标题、`值/计数` 两列、底部提示文案要照抄。
4. 底部 `3 行 ⋮` 胶囊与 `SUM/x 个单元/y 行` 状态栏是 DataGrip 2026.3 新增的可视元素，DataSurf 目前没有。
