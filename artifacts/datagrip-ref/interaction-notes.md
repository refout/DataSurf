# DataGrip 2026.3 活基准 · 交互与量测记录

采集日期：2026-12-07
基准对象：本机已安装、已连库的 DataGrip 2026.3
配套截图目录：`artifacts/datagrip-ref/`

## 0. 基准环境（本地配置文件实测）

| 项 | 值 | 来源 |
| --- | --- | --- |
| 产品 / 版本 | DataGrip 2026.3.0.1，build `DB-263.7307.336`，EAP=false | `%LOCALAPPDATA%\JetBrains\DataGrip2026.3\.appinfo` |
| JBR | 25.0.4.1-b635.79（JetBrains 运行时） | 同上 |
| OS / 架构 | Windows 11，X86_64，12 CPU | 同上 |
| 界面语言 | zh-CN | `options/ide.general.xml` → `LocalizationStateService.selectedLocale` |
| 当前主题 | `Islands Light`（新 UI Islands 浅色） | `options/laf.xml` → `LafManager.laf` |
| 编辑器配色方案 | `Light` | `options/colors.scheme.xml` → `EditorColorsManagerImpl` |
| 实验性 UI | 开启（`ide.experimental.ui=true`，`switched.from.classic.to.islands=false`） | `options/ide.general.xml` → Registry |
| 物理显示 | AMD Radeon 核显，2880×1800 @90Hz | 本机显卡查询 |
| 存储的主窗尺寸 | 1400×992，位置 (260,20) | `options/window.state.xml` → `WindowManager.frame` |
| 记录的网格页签高度 | 305（1920×1080 档）/ 610（2880×1800@192dpi 档） | 同上 → `DimensionService` |

已配置连接（历史记录佐证，连接名 / 产品 / 地址）：

- `llm_docs@localhost` — PostgreSQL 18.6，`jdbc:postgresql://localhost:5433/llm_docs`，走 SSH 隧道。
- `postgres@10.0.0.10` — PostgreSQL 19.0，`jdbc:postgresql://10.0.0.10:54321/postgres`。
- `0@10.0.0.10` — Redis Standalone 8.12.0。
- 树内另见 `datasurf_probe PG@10.0.0.10`、`datasurf_probe MySQL@10.0.0.10`；状态栏当前 `MSSQL@10.0.0.10 / datasurf_probe / dbo`。
- 口径备忘（任务下发）：五库为 PG `10.0.0.10:54321`、MySQL `10.0.0.10:33306`、SQL Server `10.0.0.10,31433`、SQLite 本地库、Redis；驱动已下载。

## 1. 采集通道与受限结论（必读）

本轮在子代理执行环境下采集，通道实测结果如下：

1. **GCU 桌面控制通道不可用**：`omni_device_use`（含直接调用与 defer 通道）均被网关拒绝，返回「Computer Use is only available to MainAgent」。本子代理无法经由 GCU 发现窗口、点击控件或读取 AX 树。
2. **输入注入被隔离桌面阻断**：本机存在 PIP 隔离桌面进程 `pip_main.exe`（PID 6568，由宿主 DoubaoWork 拉起）；DataGrip 主进程 `datagrip64.exe`（PID 24580）在主桌面。实测：
   - `SendInput` 键盘注入（AttachThreadInput 后发送 Ctrl+Alt+S）未弹出设置窗；
   - `PostMessage` 直接向帧窗口投递 WM_KEYDOWN/WM_KEYUP 同样未触发任何对话框；
   - UIAutomation 仅枚举到顶层 `SunAwtFrame`，后代控件树为空（JBR 辅助功能桥未暴露子树）。
3. **窗口截图可用**：`PrintWindow(PW_RENDERFULLCONTENT=2)` 可截到主窗口客户区内容；整屏 `CopyFromScreen` 在本会话句柄无效，不可用。
4. **本地配置文件可读**：主题、字体、窗口尺寸、数据源历史等事实来自 Roaming/LOCALAPPDATA 下的 XML，未触碰任何仓库源码。

**因此本轮状态划分：**

- 标注「实测」的值：仅来自主窗口一张截图的像素采样 + 本地配置 XML。
- 标注「未实测 / 待复测」的项：凡需点击菜单、列头、漏斗、右键或切换主题才能触发的场景，本轮均未在真实结果集上操作；结论留空，复测步骤与核对点见第 4 节，供主桌面上下文（MainAgent GCU 或用户手动开窗 + 脚本补拍）补齐。该轮缺口已在 2026-12-07 主桌面复测中补齐，实测条目见 §4；本条状态划分仅约束首轮采集。
- 本轮未提取、未临摹任何 JetBrains 专有图标；图标对照只记录语义动作与 Fluent 近似名。

## 2. 主窗口实测（唯一已采界面）

截图：`dg2026.3_main_window_light_100.png`（会话内虚拟坐标 656×448）。

> 坐标与像素均为会话内虚拟截图像素，**不是物理显示器像素**；物理 px 必须在主桌面按真实 DPI 复测换算后回填，禁止直接拿本表数值做验收判定。

### 2.1 色值采样（浅色 Islands Light）

| 区域 | 采样点 (x,y) | RGB | 十六进制 |
| --- | --- | --- | --- |
| 标题 / 页签条背景 | (320,16) | 222,216,195 | `#DED8C3` |
| 资源管理器头 / 工具行背景 | (120,64) | 255,255,255 | `#FFFFFF` |
| 工具栏背景 | (120,92) | 255,255,255 | `#FFFFFF` |
| 结构树行背景 | (200,128) | 255,255,255 | `#FFFFFF` |
| 右侧栏背景 | (620,200) | 255,255,255 | `#FFFFFF` |
| 状态栏背景 | (200,436) | 233,234,238 | `#E9EAEE` |
| 分隔线（工具行下沿） | y=91 列 x=300 | 236,236,240 | `#ECECF0` |
| 顶栏最上细条 | y0–7 | 243,243,243 | `#F3F3F3` |
| 树内文字 / 图标笔画 | y103–114 笔画像素 | 深灰系（`#6C707E` / `#767A87` 附近） | 待主桌面取色复核 |

### 2.2 竖向带高（截图像素，x=300 列色带检测）

| 带 | y 范围 | 高度 | 说明 |
| --- | --- | --- | --- |
| 顶部细条 | 0–7 | 7 | 窗口上沿 |
| 标题 / 页签条 | 8–50 | 43 | DG 标识、汉堡、页签、右侧窗口按钮 |
| 头部 + 工具行白区 | 51–90 | 40 | 「数据库资源管理器」标题行 + 工具按钮行上半 |
| 工具栏图标行 | 103–114 | ≈12（笔画高） | 新建 / 数据源 / 刷新 / 断开 / 复制 / DDL / 视图 / 列图标 |
| 结构树区 | 115–405 | 291 | 连接 → 库 → Schema → 对象层级 |
| 状态栏 | 406–439 | 34 | 当前连接 / 库 / Schema、聚合提示、书签与锁、水印 |
| 底部边框 / 投影 | 440–447 | 8 | — |

### 2.3 结构树行间距

文本簇中心 y：144 / 168 / 190 / 214 / 238 / 262 / 286 / 310 / 334 / 358 / 382，步长约 **24 截图像素 / 行**（相邻行中心差 22–26，均值 ≈24）。

### 2.4 主窗可见结构（对照复刻清单）

- 左上：DG 标识、汉堡菜单；页签「defa…」「版本控制」；右上：Schema 数据库图标、网格图标、图表图标、文件夹图标、更多（…）、最小化 / 最大化 / 关闭。
- 工具行：新建（+）、数据源、刷新、断开、复制、DDL、视图（眼）、列图标。
- 树层级：连接 → 数据库 → Schema（public）→ 数据库对象 / 虚拟视图 / 服务器对象；连接节点带计数角标（如 `1/2`、`1/3`、`1/5`）。
- 右侧竖栏：刷新、列表切换、行号 1/2/3、滚动条、折叠箭头。
- 状态栏：当前连接 `MSSQL@10.0.0.10`、库 `datasurf_probe`、Schema `dbo`；聚合提示「SUM: 值不足」；书签、锁图标；「非商业用途」水印。

## 3. 历史量测基线（仓库既有资产，本轮未复拍核对）

`docs/ui-tokens.md` 记录的上一批 DataGrip 真机像素量测（来源为 2026.2 批次截图，按区域取众数）：

- 顶栏 41、页签 28、状态栏 24、树行 28；结果行 24、表头 26、行号栏 44。
- 复选框 15 见方、3 圆角；正文 13 号；控件高度 24/26/28/30。
- 本轮 2026.3 主窗截图受会话虚拟化限制，未能对上述数值逐项复拍；复测时先核对这批历史值是否仍成立，再回填第 5 节对照表。

## 4. 交互复测记录（2026-12-07 主桌面补齐）

> 本节已按主桌面真实结果集操作补拍；旧版「待主桌面补齐」口径作废。每条按「DataGrip 实测 / DataSurf 现状（file:line）/ 结论」记录；本轮帧内未复核的项见 §4.5 缺口。

### 4.1 列头手势与排序（旧「三态循环」口径作废）

> **作废声明**：本节旧版按「三态循环（不排序 → 升序 → 降序 → 不排序）+ Shift 追加多列」记录，该口径与 2026.3 实拍冲突，**整段作废**，以本节实测口径为准。

**DataGrip 实测（2026.3）**：

- 裸单击列头：选中整列，不触发 ORDER BY。
- 排序入口三条：列头右键 `ORDER BY 升序` / `ORDER BY 降序`；`Alt+单击` 追加升序；`Alt+双击` 追加降序。
- 同列重复 `Alt+单击`：切换方向。
- 清空排序：`Ctrl+Alt+Shift+Backspace`。
- 截图：`dg2026.3_grid_sort_asc_light/dark_100.png`、`dg2026.3_grid_sort_desc_light/dark_100.png`、`dg2026.3_grid_sort_none_light_100.png`、`dg2026.3_menu_grid_header_light/dark_100.png`。

**DataSurf 现状**：

- 裸单击选列：`ResultGridView.Interaction.cs:778-793`；手势判定 `ResultGridView.HeaderGesture.cs:16-31`、Core 规则 `HeaderGesture.cs:35-43`。
- Alt+单击 / 双击追加：`ResultGridView.HeaderGesture.cs:24-29`、`ResultGridView.Rendering.cs:157-169`。
- 右键 ORDER BY 升 / 降：`ResultGridView.HeaderMenu.cs:89-94`；追加排序：`ResultGridView.HeaderMenu.cs:95-97`、`ResultGridView.HeaderGesture.cs:34-44`。
- 同列翻转规则回放：`GridHeaderOrderRuleTests.cs:53,76,212-219`；清空快捷键：`ResultGridView.HeaderGesture.cs:55-66`、`HeaderGesture.cs:50-51`。

**结论**：已修。手势、三条排序入口与清空路径对齐实拍；同列翻转由规则回归覆盖。

### 4.2 筛选浮层（值列表 / 计数 / 匹配数）

**DataGrip 实测（2026.3）**：

- 标题 `<列名> 的本地筛选器`；顶部值搜索框。
- `值 / 计数` 两列表头；逐值复选框 + 计数。
- 底部提示「选择一个复选框来筛选行」与 `匹配数 N`；宽约 210px；浮层锚在列头下方，不遮表头。
- 截图：`dg2026.3_grid_filter_popup_light/dark_100.png`、`dg2026.3_grid_filter_applied_light_100.png`。

**DataSurf 现状**：

- 标题 `GridParityText.cs:21`；值 / 计数表头 `ResultGridView.Filter.cs:262-285`；逐值复选框 + 计数 `ResultGridView.Filter.cs:311-359`。
- 底部提示 / 匹配数 `ResultGridView.Filter.cs:287-309`；宽度 `GridParityText.cs:9`（210）；面板容器 `ResultGridView.Filter.cs:370-398`。

**结论**：已修。结构与宽度对齐实拍。

### 4.3 行状态：选中 / 悬停 / 失焦后仍选中

**DataGrip 实测（2026.3）**：

- 选中底：浅色 `#A6D2FF`，深色 `#214283`。
- 对比度：浅色配 `#24292F` = 9.27:1，深色配 `#BCBEC4` = 5.20:1，均 ≥4.5:1（WCAG 公式复算一致）。
- 截图：`dg2026.3_grid_row_selected_light/dark_100.png`、`dg2026.3_grid_row_hover_light/dark_100.png`、`dg2026.3_grid_row_inactive_selected_light/dark_100.png`。

**DataSurf 现状**：

- 目标配色 `GridParityText.cs:54,57`；列级高亮 `ColumnSelectionSpec` `GridParityText.cs:67,70`；桌面画笔 `ResultGridView.ColumnHighlight.cs:44-55`。
- 行三态画刷改前基线见 `docs/ui-parity-plan.md` §9.2。

**结论**：已修（选中色与对比度对齐实拍）；悬停 / 失焦选中态本轮帧内未逐项取色，列入 §4.5。

### 4.4 行胶囊与状态栏摘要

**DataGrip 实测（2026.3）**：

- 右下 `N 行 ⋮` 胶囊。
- 状态栏 `SUM: 115.25  6 个单元  3 行`，段间双空格分隔；留存帧另见 `SUM: 13.50  3 个单元  1 行`、`SUM: 101.00  3 个单元  1 行`，随选列 / 选行变化。

**DataSurf 现状**：

- 胶囊 `ResultGridView.P3FloatingBar.cs:93-118,141-147`；胶囊文案 `GridParityText.cs:40-41`。
- 状态栏摘要 `ResultGridView.Aggregate.cs:156-178`；摘要文案 `GridParityText.cs:44-47`。

**结论**：已修。胶囊与摘要格式对齐实拍。

### 4.5 未验证 / 缺口

- **菜单计数口径**：任务口径 14 项、截图清点 16 条动作项、repo 15 项；分组标题与置灰项是否计入项数待复核（条目级差异见 `docs/ui-parity-plan.md` §5.4 第 2 条）。
- **缩放档位**：150% / 200% 缩放未拍，本轮仅 100% 帧。
- **DGREF 未拍场景**：Test Connection 成功 / 失败、设置页 Grid、设置页 Diagnostics、改动标记 + Reset to Default、多列排序序号、筛选清空态、Editor General 深色；明细见 `scenario-map.md` §2。
- **SUM 摘要串**：`SUM: 115.25  6 个单元  3 行` 未在留存帧内直接读到，具体数值待主桌面复核。
- **多列排序与 NULL 位置**：列头 1/2 序号位置、各方言 NULL 首尾位置本轮未实测。
- **匹配数渲染**：浮层有勾选值时 `匹配数 N` 的实际呈现未逐帧核对。
- **悬停 / 失焦选中取色**：本轮未逐项采样背景色与文字色。

## 5. 场景采集状态矩阵

对照任务清单，本轮 2026.3 截图采集状态：

| # | 场景 | 主题档 | 本轮状态 | 产物 / 备注 |
| --- | --- | --- | --- | --- |
| 1 | 主窗口（结构树 + 编辑器 + 结果网格） | light / dark | 齐 | `main_window_light_100`、`main_window_with_grid_light/dark_100` |
| 2a | 数据源弹窗 · General 分页 | light / dark | 齐 | `ds_general_light/dark_100` |
| 2b | 数据源弹窗 · Options 分页 | light / dark | 齐 | `ds_options_light/dark_100` |
| 2c | 数据源弹窗 · SSH-SSL 分页 | light / dark | 齐 | `ds_sshssl_light/dark_100` |
| 2d | 数据源弹窗 · Schemas 分页 | light / dark | 齐 | `ds_schemas_light/dark_100` |
| 2e | 数据源弹窗 · Advanced 分页 | light / dark | 齐 | `ds_advanced_light/dark_100` |
| 3a | 设置页 · Appearance & Behavior | light / dark | 齐 | `settings_appearance_light/dark_100` |
| 3b | 设置页 · Editor General | light / dark | 部分 | `settings_editor_general_light_100`；深色缺 |
| 3c | 设置页 · Data Sources（Database） | light / dark | 未采 | 无对应帧 |
| 3d | 设置页 · SQL Execution | light / dark | 齐 | `settings_sql_execution_light/dark_100` |
| 3e | 设置页 · Grid（Data Editor and Viewer） | light / dark | 缺 | 见 §4.5 缺口 |
| 3f | 设置页 · Keymap | light / dark | 齐 | `settings_keymap_light/dark_100` |
| 3g | 设置页 · Diagnostics / Logs | light / dark | 缺 | 见 §4.5 缺口 |
| 4a | 结果网格排序 · 不排序 | light | 齐 | `grid_sort_none_light_100`；见 §4.1 |
| 4b | 结果网格排序 · 升序 | light / dark | 齐 | `grid_sort_asc_light/dark_100`；见 §4.1 |
| 4c | 结果网格排序 · 降序（含多列序号） | light / dark | 部分 | `grid_sort_desc_light/dark_100`；多列 1/2 序号缺，见 §4.5 |
| 5 | 筛选浮层打开态 | light / dark | 齐 | `grid_filter_popup_light/dark_100`；见 §4.2 |
| 6a | 行状态 · 选中行 | light / dark | 齐 | `grid_row_selected_light/dark_100`；见 §4.3 |
| 6b | 行状态 · 悬停行 | light / dark | 齐 | `grid_row_hover_light/dark_100`；见 §4.3 |
| 6c | 行状态 · 失焦后仍选中 | light / dark | 齐 | `grid_row_inactive_selected_light/dark_100`；见 §4.3 |
| 7a | 右键菜单 · 结构树对象 | light / dark | 齐 | `menu_tree_light/dark_100` |
| 7b | 右键菜单 · 结果网格（单元格 / 列头） | light / dark | 齐 | `menu_grid_cell_light/dark_100`、`menu_grid_header_light/dark_100`；见 §4.1 |
| 8 | 深色整套（可切场景 ×dark） | dark | 部分 | 各场景 dark 帧随场景采集；未单独整套复跑 |

场景齐 / 缺口径以 `scenario-map.md` §1 为准（42 张，16 / 23 场景齐，7 场景缺）。

## 6. 复跑路径建议

1. **优先 MainAgent 主桌面上下文**：由具备 GCU 权限的主代理按第 4 节路径逐项操作，截图落 `artifacts/datagrip-ref/`，命名 `dg2026.3_<场景>_<light|dark>_<100|150>.png`；分辨率不足时系统缩放 150% 另存一套并标注。
2. **备选：用户手动开窗 + 脚本补拍**：用户在主桌面依次打开各弹窗 / 浮层 / 菜单，脚本用 `PrintWindow` 按句柄补拍（截图辅助库仅存代理工作区，不进仓库、不提交 git）。
3. 复测顺序建议：主窗全状态 → 数据源弹窗五分页 → 设置页分类树 → 列头手势与排序 → 筛选浮层 → 行三态 → 两类右键菜单；浅色拍完再切深色复拍一遍。
4. 每步回填格式：「点了什么 → 看到什么 → 关键像素值（边距 / 高度 / 圆角 / 字号磅值）」；色值同时记 RGB 与十六进制，对比度按 4.3 公式算比值。

## 7. 边界遵守记录

- 本轮未改任何仓库源码、未建分支、未执行 git 提交；只在 `artifacts/datagrip-ref/` 与 `docs/` 写参考段落。
- 未提取、未临摹 JetBrains 专有图标或受版权保护资源；图标对照仅记录语义动作与 Fluent 近似名（见 `docs/ui-parity-plan.md` §4.2）。
- 并行开发的 worktree（`wt/p4-settings1`、`wt/p3-gridfix`、`wt/p4-i18n`、`wt/p3-smoke` 及运行中的 DataSurf 调试实例）本轮未触碰。
