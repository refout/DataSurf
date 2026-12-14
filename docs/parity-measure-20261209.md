# DataGrip ↔ DataSurf 实测量测表（2026-12-09）

口径：本表数值均由 PIL 从仓内真实 DataGrip 截图量出（墨迹外接框 bbox / 取色 / 行投影），不是控件声明值，也不是目测估计。
- 量测脚本：`tools/measure_ds_dialog.py`、`tools/measure_boxes.py`；本轮新增复量步骤见各节坐标。
- 参考图：
  - `artifacts/datagrip-ref/dg2026.3_ds_general_light_100.png`（1564×777，2026-12-07 抓，171437 B）
  - `artifacts/datagrip-ref/live-20261209/datagrip-main-20261209.png`（1898×1024，2026-12-09 17:31 抓，342246 B）
  - `artifacts/datagrip-ref/dg2026.3_main_window_with_grid_light_100.png`（1564×777）
- 三列：**DataGrip 实测**（图名 + bbox/色值）｜**DataSurf 当前**（file:line，注明声明值/量测值）｜**差**。
- 判定：`达标` / `待修` / `证据不足`。取色容差 ΔE≤3；几何容差 ±1px。
- 反编译取值格式照 `docs/decompile/*.md`：`类·方法·文件:行号 + ev_id`；取不到标 `TODO(evidence)`。

> 状态：⑧⑨⑥ 三条 DG 侧已复量；其余四条（树缩进、表头/分页图标、工具栏、新建数据源图标、未连接按钮行为、详情弹窗）仍停在取证阶段，等桌面空闲后按 `tools/capture-datagrip-states.ps1` 补拍。

---

## ⑧ 页签选中态（PageTabStrip：常规/选项/SSH·SSL/架构/高级）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 选中 pill 底色 `#E3EBFE (227,235,254)`；bbox x 308–347、y 95–126（宽 40，高 31）；文字近黑 `#000`；图标蓝 `#3383D8 (51,131,216)`；页签条下边线 y=128。源图 `dg2026.3_ds_general_light_100.png`。 | 已改（声明值）：`Shell/Chrome/Palette.cs` 新增 `PillSelectedBackground/Foreground/Icon`，`Apply` 按 Dark/Light 分列赋值；`Connections/Profiles/PageTabStrip.cs` 四态分列——选中 `PillSelectedBackground` 底 + `PillSelectedForeground` 字 + `PillSelectedIcon` 图标，未选中透明底 + `Palette.Muted`。深色：底 `#2459C4 (36,89,196)`、字 `#FFFFFF`、图标 `#DCE9FF`（白字对底对比度 6.36 ≥4.5:1）；浅色：底 `#E3EBFE`、字 `#000000`、图标 `#3383D8`。无头断言 `SelectedTabPill_ForegroundAndIconContrast_AreCompliant`（文字/图标对比度均 ≥4.5:1）。 | 浅色照 DG 实拍；深色为派生值 + 实测对比度。几何（pill 宽 40、高 31、边线 y=128）待同状态重拍回读，尚未量测 DataSurf 运行 Bounds。 |

**复量核对**
- 底色 `(227,235,254)` 与给定值逐通道一致（ΔE=0）。
- 图标蓝采样 `(51,131,216)`，与 `#3383D8` 逐通道一致。
- 文字暗像素 `(0,0,0)` 38 px，与给定 `#000` 一致。
- **偏差标注**：pill 实测高 31px（y95–126），给定 29px；差 +2px，超出 ±1px 容差。宽度 40px 一致。可能为 pill 描边/抗锯齿计入外框，待同状态高清重拍复核内框净高；未悄悄改成 29 凑值。
- 下边线 y=128 已实测（横线占比 0.99）。

**判定：已改，待同状态重拍收敛。** 重拍后几何差须 ≤±1px、颜色 ΔE≤3；深色侧按「派生值 + 实测对比度」记录。

**反编译**：TODO(evidence)——导航页签组件的 UI DSL 类/方法未在本轮反编译；待补。

---

## ⑨ 表单标签列宽（ConnectDialog.Form.cs）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 标签文字右缘 x=364；字段左边框 x=379；标签—字段间距 15px；标签列从内容左缘起约 84–88px。源图 `dg2026.3_ds_general_light_100.png`，字段竖边框色 `(209,211,217)`。 | 已改（声明值）：`Connections/Dialog/ConnectDialog.Parity.cs` `LabelColumnWidth=88`（原 64）、`LabelRightInset=15`（原 10）；`ConnectDialog.Form.cs` `MakeLabel` `MinWidth=88`、右对齐、右内边距 15，`Row`/`Pair` 标签列共享固定宽 88；超长标签行走 `WideLabelRow` 按 preferred width 放开。无头断言 `LabelColumn_MinWidth88_Gap15_AndFieldNotCovered`（MinWidth=88、间距 ≥14.5、标签不越字段左缘）。 | 列宽由写死 64 → 88 地板共享列；间距 11 → 15。运行 Bounds（标签右缘/字段左界 x）待同状态重拍回读。 |

**复量核对**
- 标签右缘 364、字段左界 379、间距 15，与给定值一致（±0px）。
- 字段竖边框 x=379 由 `measure_ds_dialog.py` 候选竖线定位得到。

**判定：已改，待同状态重拍收敛。** 重拍后字段左缘对齐离散 ≤2px、标签不压字段；五个页签长标签（数据库文件、身份验证、客户端密钥密码等）逐行复核。

**反编译**：源码侧标签宽取 preferred width 动态测宽（`ev_ef540f48…`），列表宽取 `getItemWidth()` preferred width（`ev_73b0b1cc…`），无常量可回填。

---

## ⑥ 测试连接两行制（ConnectDialog.TestConnection.cs / ConnectDialog.cs footer）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 「测试连接」链接 + 驱动灰字在内容区最底部、分隔线之上：链接文字 y=648–658；分隔线 y=670；按钮条在分隔线之下，y=682–709（高 28px）。源图 `dg2026.3_ds_general_light_100.png`。 | 已改（声明值）：`ConnectDialog.TestConnection.cs` 链接走 `dlg-link` 真链接样式（`CreateLinkButton`）；版本/当前用户/可写三行不再内联，改为点状态文字在西北方位 `Flyout`（`PlacementMode.TopEdgeAlignedLeft`），`Flyout` 不参与布局测量；`ConnectDialog.cs` footer 单条顶部分隔线，确定/取消/应用按钮条 `Height=28`（原 32）。无头断言 `Footer_HasSingleSeparator_LinkAbove_ButtonBarHeight28`（单分隔线、链接存在、按钮条高 28、无内联详情三行）。 | 删掉内联详情整块；链接/按钮条按两行制归位；按钮条高 32 → 28。运行 y 坐标（链接基线、分隔线、按钮条顶/底）待同状态重拍回读。 |

**复量核对**
- 链接文字 y 648–658（蓝色 `(56,113,225)` 行投影），与给定一致。
- 分隔线 y=670（横线占比 1.00），与给定一致。
- 按钮条顶 y=682；给定高 28 → 底 710（底缘被状态栏蓝色图标污染，未单独复核）。

**判定：已改，待同状态重拍收敛。** 重拍后链接距分隔线 12px、按钮条高 28、footer 仅一条分隔线；详情弹窗锚点/尺寸/行距见 §7 取证项。链接为真链接机制（`dlg-link` 类 + hover 下划线），非置 0 边框留 hover 底色。

**反编译**：
- 底部条结构：`com.intellij.database.dataSource.ui.DataSourceTestConnectionComponent` · 构造器 · `DataSourceTestConnectionComponent.kt:50-61`（`ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d`）。
- 测试连接链接：同组件 · `lambda$0$0`/`lambda$0$0$0` · `DataSourceTestConnectionComponent.kt:137-138,109-116`（同上 ev_id）。
- 详情弹窗：同组件 · `showDetails` · `DataSourceTestConnectionComponent.kt:74-78,125-127`（同上 ev_id）。

---

## 1. 树层级缩进（取证阶段，待补拍）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 源图 `dg2026.3_main_window_with_grid_light_100.png`，树区 x0–255、y130–720。层级基线（箭头 x / 图标 x / 文本 x）：L0 26 / 47 / 62；L1 43 / 66 / 81；L2 64 / 85 / 100；L3 83 / 104 / 119；L4 102 / 123 / 138。每级净位移箭头 +19、图标 +18、文本 +19；行高 24px。 | `Schema/Tree/SchemaTree.Nodes.cs:55-67` `ApplyRowIndent` 写 `item.Padding = (level+1)*16` 左缩进；`App.axaml:92-103` 仅设 MinHeight 28 / Padding 0，模板 ToggleButton Margin `0,0,-12,0`、Width 12。 | Padding 只挤内容、不移动模板箭头；箭头钉死最左、图标被推远。 |

**判定：证据不足（DG 侧已有同状态实拍可继续量；DataSurf 侧待无头/截图回读）。** 目标：箭头与图标作为整体按层级右移，缩进落到模板 ItemsPresenter/内容容器，每级净位移 16±1；3px 左缘选中条保留，行背景整行铺满。

---

## ① 树层级缩进与行高（新口径：每级 18px、行高 24px）

| DataGrip 实测（图名 + 每级 bbox x） | DataSurf 实测（headless 布局量到的每级 x） | 差 |
| --- | --- | --- |
| 源图 `artifacts/datagrip-ref/dg2026.3_main_window_with_grid_light_100.png`（1564×777）。箭头 / 图标 / 文本 x：L0 26 / 47 / 62；L1 43 / 66 / 81；L2 64 / 85 / 100；L3 83 / 104 / 119；L4 102 / 123 / 138。每级净位移箭头 +17~21、图标 +19、文本 +19；行高 24px。 | headless 布局（300px 宽面板，未连库的三层构造树）箭头 / 图标 / 文本 x：L0 13 / 39 / 59；L1 31 / 57 / 77；L2 49 / 75 / 95。每级净位移箭头 +18、图标 +18、文本 +18；同层箭头—图标间距恒为 26。L3、L4 无 headless 样本，**待重拍**。行高 24px（`BaseRowHeight=24`，App.axaml `TreeViewItem MinHeight=24`）。 | 每级步长：DG 18–19 vs DS 18，±1 内达标。箭头—图标间距：DG 21–23 vs DS 26，基线偏 +3~5px，待真机对齐。L0 起点：DG 26 vs DS 13，差 -13px（面板基边距/折叠槽宽度口径不同），待同状态重拍收敛。 |

**实现落点**
- 缩进不再写 `item.Padding`；落在模板头部容器 `PART_Header`（箭头 + 图标 + 文本整行），按父链层数每级右移 `IndentPerLevel = 18`（`Schema/Tree/SchemaTree.Nodes.cs` `ApplyLevelIndent`）；背景 `PART_LayoutRoot` 不挂缩进，行背景整行铺满。
- 3px 左缘高亮条保留：`SelectionBarKey` / `AttachSelectionBar`，贴行左缘随选中态显隐。
- 自检 #10 改为逐级回读箭头/图标/文本可视 x（`levelArrowX / levelIconX / levelTextX / levelArrowIconGap`），断言跨层平移 18±1、同层箭头—图标间距不随层级增大；不再读 `paddingLeft` 声明值。#11 行高口径 24±1。

**TODO(evidence)**：探针表 `ds_parity_probe`（待对照的表(35)）展开到**表名层级**（连接/库 → schema → 表分组 → 表名）的 100% 缩放实拍对照图，待桌面空闲后补：窗口取主窗默认尺寸（宽 ≥1440、高 ≥900），左侧结构树完整可见，逐级截下箭头/图标/文本 bbox，回填本表 L3/L4 与 L0 起点差。本轮次未启动 DataSurf、未抓窗口截图。

---

## 2. 表头类型/排序/漏斗图标 + 分页条字形（取证阶段，待补拍）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 表头未排序态：`capture-20261208/header-icons-idle.png`；单键排序 `sort-single-key.png`；双键 `sort-two-keys-levels.png`。图标墨迹 bbox **未完成逐框量测**（宽幅合成图行列投影混叠）。分页条 6 按钮字形 **无实拍**——`capture-report-20261208.md` §6 记录需 500+ 行表才逼出分页条，本轮未取到。 | `Core/Results/HeaderIconMetrics.cs:13,16,22,34,43-44`：IconBoxSize 12、IdleOpacity 0.30、FunnelIdleOpacity 0.5（2026-12-14 已分别回填 0.81 / 0.93）、HeaderLabelFontSize 13；`Grid/View/ResultGridView.Rendering.cs:81,215-216,243-245,268-269,286`；`Shell/Chrome/Icons.cs:81,85`（size 直接当 FontSize + Width/Height）。分页条 `ResultGridView.P3FloatingBar.cs`。 | 类型图标/排序/漏斗墨迹偏小偏淡；分页条字形未对齐 16px。 |

**判定：证据不足。** 缺口：① 表头 5 列图标墨迹 bbox（类型 #/A/•、漏斗、排序槽）；② 分页条 « ‹ › » ⟳ ⚙ 6 按钮墨迹 bbox；③ 未排序态取色（同坐标取色给 RGB 与差值）。需要：结果集 ≥ 一页行数的表，补拍表头 + 分页条。

---

## ② 表头/分页图标（本轮改动，2026-12-09）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 实测（离屏渲染量到的 bbox） | 差 |
| --- | --- | --- |
| 未排序态取 `dg2026.3_grid_sort_none_light_100.png`（1564×777），列头带 y155–167；未排序双箭头两段各 6×3、合计 6×11，合成灰度约 110；漏斗 12×13、灰度 112.4；类型标记 16×14、灰度 111（详见 `docs/header-icon-ink-20261214.md`）。分页条 « ‹ › » ⟳ ⚙ 6 按钮**无实拍**（需 ≥ 一页行数的结果集才逼出分页条）→ TODO(evidence)，缺图：分页条状态实拍。 | 真实像素墨迹 bbox 已闭环：宿主自检 `DS_UI_HEADER_INK=1` 离屏渲出 `artifacts/header-icon-ink/grid-header-100.png`，裁九个小图后由 `tools/measure_header_icon_ink.py` 量得类型 10×10、漏斗 12×8、排序箭头 8×12、未排序槽 2×10、分页六钮 10–16px，`ink-bbox.md` 全部断言通过（`PASS 全部墨迹高度达标`）。合成灰度：类型 101、漏斗 114.5、排序箭头 106、未排序槽 112.1。 | 灰度已对齐（DG 110–112.4）；形状仍差：类型标记本侧是字符墨迹 10×10（DG 是 16×14 品类图标）、漏斗本侧三横线 12×8（DG 描边三角 12×13）、未排序槽本侧宽 2（DG 6）——转 #57 图标映射缺口。 |

**改动文件**
- `src/DataSurf.Core/Results/HeaderIconMetrics.cs`：新增 `IconGlyphFontSize=16`（Fluent 字形字号 ≈1.33×12 方框）；`IdleOpacity` 加 TODO(evidence) 注释，保留可配置常量。
- `src/DataSurf.Desktop/Shell/Chrome/Icons.cs`：`View/Solid` 把 `boxSize`（方框）与可选 `glyphFontSize`（字形字号）解耦；`Make` 内 `FontSize=glyphFontSize ?? boxSize`，`Width/Height=boxSize`。
- `src/DataSurf.Desktop/Grid/View/ResultGridView.Rendering.cs`：漏斗/排序箭头传入解耦字形字号 `HeaderIconGlyphFontSize`；新增同名字号属性（已乘缩放系数）。
- `src/DataSurf.Desktop/Grid/View/ResultGridView.P3FloatingBar.cs`：自定义（齿轮）按钮提升为字段 `_customizeButton`，补 `PagingCustomizeButtonForTest` 钩子。
- `src/DataSurf.Desktop/Grid/View/ResultGridView.TestHooks.cs`：补 `HeaderTypeGlyphForTest` 钩子。

**2026-12-14 实测回填**
- `src/DataSurf.Core/Results/HeaderIconMetrics.cs`：`IdleOpacity` 0.30 → 0.81、`FunnelIdleOpacity` 0.50 → 0.93、`FunnelHoverOpacity` 0.90 → 1.0，均按 DG 同坐标灰度反算。
- `src/DataSurf.Desktop/Grid/View/ResultGridView.Rendering.cs`：`BaseTypeGlyphFontSize` 9 → 16、类型标记方框 12 → 16、前景 `Palette.Faint` → `Palette.Muted`。
- `src/DataSurf.Desktop.SelfChecks/Shell/Grid/HeaderIconInkSelfCheck.cs`、`App/SelfCheckRunner.Entry.cs`：新增 `DS_UI_HEADER_INK=1` 门控，离屏渲九张图标小图并落 `ink-rects.txt`。
- `artifacts/header-icon-ink/`：`grid-header-100.png`、九个图标小图、`ink-rects.txt`、`ink-bbox.md`。

**取证限制说明**：本轮已在可运行宿主离屏出图闭环（`DS_UI_HEADER_INK=1` + `tools/measure_header_icon_ink.py`），表头三类图标墨迹高度达标（类型 10px、排序箭头 12px），分页六钮 10–16px；分页条 DG 侧仍无实拍，符号形制对齐留待后续补拍。

---

## 3. 编辑器工具栏行居中（取证阶段，待补拍）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 源图 `dg2026.3_main_window_with_grid_light_100.png` 工具栏行；标签条底边、工具栏底边、组合框上下边、左侧图标中心线 **未完成逐边量测**。 | `Schema/Editor/Table/TableDocument.cs:225-285` 工具行横向 StackPanel（Spacing 4、VerticalAlignment Center、Margin 6,0,0,0），无显式行高；事务组 `:434-465`（`_txLabel` FontSize 11、Margin 4,0,4,0；提交/回滚 Padding 6,1）。 | 行高由内容+控件内边距撑出，内容居中偏上，上下留白不对称。 |

**判定：证据不足。** 缺口：标签条底边 y、工具栏底边 y、组合框上下边 y、左侧首图标墨迹中心 y；需 100% 缩放放大图逐边量。

---

## ③ 工具栏行（行高 32 / 组合框 24 / 垂直居中）

落点：表数据页工具行 `Schema/Editor/Table/TableDocument.cs:225-285`（左图标组 StackPanel、右导出组，原无显式行高）；编辑器工具行 `Shell/Chrome/ShellWindow.Layout.cs:241-282`（左动作组、右库名胶囊 + 事务组）。库名胶囊不在表工具行内，按 shell 侧一并对齐行高与居中。行高/控件高度常量 `Shell/Chrome/Tokens.cs`（`ToolbarRowHeight=32`、`ToolbarControlHeight=24`）。

| DataGrip 实测（图名 + bbox/色值） | DataSurf 实测（无头布局 Bounds，100% 缩放） | 差 |
| --- | --- | --- |
| TODO(evidence)：仓内无 DataGrip 工具条行实拍，未量到 DG 行高/胶囊 bbox。 | 工具条整行高 **32px**：barTop=64、barBottom=96（`measure.json` shell.barTop/barBottom）。 | TODO（待 DG 实拍后填） |
| TODO(evidence) | 库名胶囊（组合框）高 **24px**：chipTop=68、chipBottom=92（shell.chipTop/chipBottom）。 | TODO |
| TODO(evidence) | 胶囊上留白 **4px**（shell.marginTop=4）。 | TODO |
| TODO(evidence) | 胶囊下留白 **4px**（shell.marginBottom=4）；上下留白差 0px。 | TODO |
| TODO(evidence) | 左侧首图标墨迹中心 y=80，胶囊中心 y=80，中心线差 **0px**（shell.centerDiff=0）。 | TODO |
| 标签条高（见 §1，28 不动）。 | 标签条高 28，本轮未改；tabStripBottom=64。 | 0 |

**改前 / 改后五条 y 值**（改前为用户桌面 100% 截图、基线 `ac72aab9`；改后为无头窗口布局实测，两者绝对原点不同，只比相对量）：

| 量项 | 改前（现状截图） | 改后（无头实测） |
| --- | --- | --- |
| 标签条底边 y | 37 | 64 |
| 工具栏底边 y | 72（行高 35） | 96（行高 32） |
| 组合框上边 y | 40 | 68 |
| 组合框下边 y | 63（高 23） | 92（高 24） |
| 左侧首图标墨迹中心 y | 51.5（行中心 54.5，偏上 3.0px） | 80（行中心 80，对齐） |
| 上 / 下留白 | 3 / 9（不对称 6px） | 4 / 4（差 0px） |

**取证图**：`artifacts/toolbar-32/shell-toolbar-left.png`（左图标组实拍）、`artifacts/toolbar-32/shell-toolbar-right.png`（右胶囊 + 事务组实拍）；回量数据 `artifacts/toolbar-32/measure-readback.json`，原始布局 `artifacts/toolbar-32/measure.json`。旧 PIL 示意图改名保留为 `shell-toolbar-left-pil.png` / `shell-toolbar-right-pil.png`，只作历史对照。

**取证口径说明**：2026-12-14 用 `PrintWindow` 抓取 DataSurf 主窗真实像素（1456×939），左段裁 `x14–320 y92–134`、右段裁 `x1150–1446 y92–134`，未缩放、未重绘。工具条行顶 y=96、行底 y=128（高 32），上下各 1px 分隔线在 y=95 / 129。加号图标墨迹 bbox `x24–38 y106–118`，墨迹中心 y=112，行中心 y=112，中心差 0。右侧「尚未连接」胶囊文字墨迹 bbox `x1207–1273 y105–115`，「事务：自动」`x1304–1358 y104–114`。实拍绝对 y 含标题与页签偏移，只用于行内居中复核，不与无头 `barTop` 直接相减；无头 Bounds 几何仍以 `measure.json` 为准。DG 侧仍待 100% 缩放工具条行实拍后回填 bbox 与差值。

---

## 4. 「新建数据源」图标是否双色（取证阶段，待补拍）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 待核 `artifacts/datagrip-ref/icons/` 原图与主窗工具条「新建数据源」图标；**未完成双色判定**。 | 待定位我们新建数据源图标的构建处（工具条第 2 个）。 | 现状图标右下角叠小蓝点/小加号，下标糊成一坨。 |

**判定：证据不足。** 核对结论（哪张图、看到什么）补录于此；若 DG 不是双色/带加号字形，只用单色 Database 字形，不叠角标，「新建」含义走 ToolTip。

---

## 4-bis. 资源管理器工具条「数据源属性」图标撤掉角标（已改）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| 核对 `artifacts/datagrip-ref/icons/` 抽取原图：`toolbar-plus.svg` 单色 `#6C707E` 加号、无角标；`manage-data-sources.svg` 单色 `#6E6E6E` 数据库字形、无角标；`toolbar-settings.svg` 单色齿轮、无角标；icons 目录内不存在蓝色角标 / 双色叠加资产。主窗实拍 `dg2026.3_main_window_light_100.png` 资源管理器工具条第二图标右下角带蓝色小齿轮徽标，该徽标无对应抽取 SVG 原图 → TODO(evidence)。判定：DG 工具条图标不是双色叠角标字形。 | 已改（声明值）：`Shell/Chrome/ShellWindow.Layout.cs` `DatabasePropertiesButton` 去掉 `IconWithCorner("database", "settings", Palette.Accent, 8)` 叠加，Content 改为单色 `Icons.View("database", Tokens.Icon, Palette.Text)`；入口含义由 ToolTip「数据源属性」表达，不在下标画装饰件。无头断言 `PropertiesButton_HasSingleDatabaseGlyph_NoCornerBadge`：按钮内容为单个 `FluentIcon`，无第二层角标控件。 | 原 Accent 蓝色设置角标（8px）叠在 Database 字形右下角，下标糊成一坨；现已移除。DG 实拍第二图标的蓝色齿轮徽标缺抽取原图，待同状态补拍核对。 |

---

## 5. 未连接时点数据源按钮的真实行为（取证阶段，待补拍）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| **无实拍**。需未连接数据源上下文，点「编辑连接」「选择架构」按钮，记录 DataGrip 是直接开界面还是报错。 | `Shell/Documents/ShellWindow.Sessions.cs:457` `EditCurrentConnectionAsync`、`:468` `ChooseCurrentSchemasAsync`；现有红字「先连接一个已保存的数据源」。 | 未连接即报错；未按临时连接预填另存。 |

**判定：证据不足。** 缺口：未连接状态下两按钮的真实 DataGrip 行为截图。

---

## 5-bis. 数据源入口不再要求先连接（已改）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| **无实拍**：未连接状态下点「数据源属性 / 选择架构」时 DG 的真实弹窗与预填值 → TODO(evidence)。 | 已改（声明值）：`Shell/Documents/ShellWindow.Sessions.cs` `EditCurrentConnectionAsync` / `ChooseCurrentSchemasAsync` 命中已保存数据源（哪怕未连接）直接进对应界面；未命中时走 `Shell/Documents/ShellWindow.SaveAsDataSource.cs` `OpenSaveAsDataSourceAsync`，打开连接对话框按当前临时连接预填主机/端口/库供另存。原红字「先连接一个已保存的数据源」已从两处入口移除，全仓 grep 无复用。无头断言 `EditEntry_TempConnectionWithoutSavedMatch_OpensSaveAsDialog_NoError`、`SchemasEntry_TempConnectionWithoutSavedMatch_OpensSaveAsDialog_NoError`：记录到 SaveAsDataSource 对话框、接收预填连接串、状态栏非错误态。 | 行为对齐：未连接不再弹红字拦截；临时连接另存路径已接通。DG 未连接态弹窗锚点与字段预填几何缺实拍，待补拍核对。 |

---

## 7. 测试连接详情弹窗（2026-12-14 补齐）

| DataGrip 实测（图名 + bbox/色值） | DataSurf 当前（file:line） | 差 |
| --- | --- | --- |
| `dg2026.3_ds_test_success_sqlite_dark_100.png`：结果面板 x235–546、y517–664，312×148；内容左起 251，值列 294（标签 43）；行 ink 564–576 / 582–592 / 599–609，行距 18；边框 `#33353B`，正文 `#D1D3D9`，成功色 `#98D2A0`。面板不含当前用户 / 可写。失败态 `dg2026.3_ds_test_failure_postgres_dark_100.png` 面板同宽，红字 `已失败`。 | `Connections/Dialog/ConnectDialog.TestConnection.cs:145-190`：Flyout 内容 MinWidth 278、标签 44、行距 1（墨迹 18）、值列 MaxWidth 234；成功态 312×87，失败态 312×66；图 `artifacts/test-connection/ds_testconn_details_{success,failure}_dark_100.png`。 | 宽 0，左内边距 +1，标签列 +1，行距 0；成功/失败两态弹窗均定宽 312，长错误折行。 |

**判定：几何闭合。** 成功/失败两态的点状态文字弹窗已在真实窗口拍到；常态底部条高度未受弹窗影响。DataGrip 2026.3 该面板没有当前用户 / 可写字段，这两行属 DataSurf 产品口径，不能当作 DG 原样。

---

## 待回填 §5（ui-parity-plan.md）

本表结论待对应 PR 收口后，按 `docs/ui-parity-plan.md` §5 既有三段式（DataGrip 实测 / DataSurf 现状 file:line / 结论）回填；本轮先挂在本文件，不提前改写 §5。
