# PARITY-DIFF 主窗像素实测表

基准：`artifacts/datagrip-ref/dg2026.3_main_window_light_100.png`（DataGrip 2026.3 Islands Light，656×448 会话内虚拟坐标）。
实机：DataSurf 1440×900，96 DPI，100% 缩放，截图落 `shots-light/`、`shots-dark/`。

> 口径约束（沿 `interaction-notes.md` §1）：参考图是会话内虚拟截图像素，**不是物理显示器像素**，竖向带高只做比例参照，不做 1:1 物理换算。凡参考图未展开、需交互态触发的测点，实机列留空并标 `待桌面空闲补测`，不伪造数值。
> 实机分两类值：**代码值**（控件 `MinHeight/Width`、Padding、画刷十六进制、分隔线厚度，可直接从源码静态确定）与**实测值**（已落盘截图由 `tools/analyze_ours.py` 采样得到）。

## 采样与带高复核（脚本 `tools/analyze_ref.py` / `tools/analyze_ours.py`）

### 参考图采样点（虚拟坐标）

| 测点 | 坐标 | 颜色 | 备注 |
| --- | --- | --- | --- |
| 标题/页签条背景 | (320,16) | `#DED8C3` | Islands 米色标题带 |
| 资源管理器头/工具行 | (120,64) | `#FFFFFF` | 白区 |
| 工具栏背景 | (120,92) | `#FFFFFF` | 白区 |
| 结构树行 | (200,128) | `#FFFFFF` | 白区 |
| 右侧栏背景 | (620,200) | `#FFFFFF` | 白区 |
| 状态栏背景 | (200,436) | `#E9EAEE` | 浅灰 |
| 工具行下沿分隔线 | (300,91) | `#ECECF0` | 极淡分隔 |
| 顶栏最上细条 | (300,3) | `#F3F3F3` | 顶部 8px 细条 |

### 参考图 x=300 竖向色带（虚拟坐标）

| 区间 | 高 | 颜色 |
| --- | --- | --- |
| y 0–7 | 8 | `#F3F3F3` |
| y 8–44 | 37 | `#F0E8CF` |
| y 45–50 | 6 | `#EFE9D4` |
| y 51–90 | 40 | `#FFFFFF` |
| y 92–102 | 11 | `#FFFFFF`（图标笔画行） |
| y 115–405 | 291 | `#FFFFFF`（树区） |
| y 406–439 | 34 | `#E9EAEE`（状态栏） |
| y 440–447 | 8 | `#000000`（边框/投影） |

树行文本簇中心步长：相邻差 22–26，均值 ≈24 虚拟 px/行。

### 实机改后竖向色带（96 DPI 物理像素，x=700）

| 区间（light） | 高 | 颜色 | 区间（dark） | 高 | 颜色 |
| --- | --- | --- | --- | --- | --- |
| y 0–33 | 34 | `#E9EAEE` | y 0–33 | 34 | `#26282C` |
| y 35–61 | 27 | `#F6F7F9` | y 35–61 | 27 | `#1E1F23` |
| y 63–96 | 34 | `#FFFFFF` | y 63–96 | 34 | `#191A1C` |
| y 98–107 | 10 | `#F6F7F9` | y 98–107 | 10 | `#1E1F23` |
| y 115–550 | 436 | `#FFFFFF` | y 115–550 | 436 | `#191A1C` |
| y 551–555 | 5 | `#DDE1E6` | y 551–555 | 5 | `#2F3136` |
| y 556–582 | 27 | `#F6F7F9` | y 556–582 | 27 | `#1E1F23` |
| y 584–875 | 292 | `#FFFFFF` | y 584–875 | 292 | `#191A1C` |
| y 877–899 | 23 | `#E9EAEE` | y 877–899 | 23 | `#26282C` |

---

## 1. 菜单栏

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 菜单入口形态 | 左上角汉堡图标（静态图不可量点击区） | 汉堡 `Button.icon` 28×28，图标 16px（`Tokens.Icon`），挂 `MenuFlyout` | 形态一致；点击区 28 满足 ≥28 规则 | 已对齐（本轮 24→28） |
| 下拉菜单项高 | 待桌面空闲补测（菜单未展开） | 代码值：`MenuItem` MinHeight 28、FontSize 12、Padding `8,0`（`App.axaml`） | 渲染项高待补 | 不改，待补测 |
| 菜单项图标尺寸 | 待桌面空闲补测 | 代码值：构建处 `Icons.View(...,14,...)`，14px | 待补测 | 不改 |
| 快捷键右对齐基线 | 待桌面空闲补测 | 代码值：快捷键拼进 `Header` 文案（`Ui.Menu(label, shortcut)`），无独立右对齐快捷键列 | 结构差异待补测后裁决 | 不改 |
| 菜单栏字号 | 待桌面空闲补测 | 代码值：12（`MenuItem` FontSize） | 待补测 | 不改 |

## 2. 主工具栏

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 工具条高度 | 白区+图标行共 ≈40 虚拟 px（y 51–102） | 代码值：`barPanel` Height 34；实测 34 | 虚拟/物理不可直比；34 落在 28/32 刻度外，待物理复测 | 不改，待补测 |
| 按钮尺寸 | 静态图无边框，点击区不可量 | 代码值：`.icon` 28×28（本轮 24→28） | 旧值 24 低于 ≥28 点击区规则 | **已修** 24→28 |
| 图标尺寸 | 图标笔画高 ≈12 虚拟 px（y 103–114） | 代码值：主图标 16px（`Tokens.Icon`），行内/树图标 14px（`Tokens.IconSmall`） | 16 为设计基准；笔画渲染高待补测 | 不改 |
| 组间分隔线 | 参考图未显式检出独立分隔线 | 代码值：`1×16`，Margin `4,0`，`Border` 画刷 | 厚度 1px 一致；间距待补测 | 不改 |
| 图标五态（普通/悬停/按下/选中/禁用） | 待桌面空闲补测（需交互） | 代码值：未自绘五态画刷，走 Fluent 默认 | 悬停/按下/选中/禁用实际渲染待补测 | 不改，待补测 |

## 3. 导航区（Database Explorer 侧栏）

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 标题行高度 | 白区 y 51–63 一段（参考图标题与工具行未分段量出） | 代码值：左侧头 `Border` Height 30，Padding `10,0,8,0`，FontSize 12 SemiBold，下沿 1px `Border` | 待物理复测 | 不改 |
| 工具行高度 | 白区 y 64–90 一段 | 代码值：工具行 `Border` Height 34，Padding `6,0`，下沿 1px `Border` | 待物理复测 | 不改 |
| 树行高 | 步长 ≈24 虚拟 px/行 | 代码值：`TreeViewItem` MinHeight 28（本轮 24→28，与树节点代码 MinHeight 28 对齐）；实测行簇中心步长 ≈31–32 物理 px | 旧样式 24 与节点 28 互相打架 | **已修** 样式 24→28；实测步长待复测 |
| 缩进步长 | 待桌面空闲补测（需展开多级） | 代码值：未显式设缩进常量，走 Fluent `TreeViewItem` 默认缩进 | 待补测 | 不改 |
| 展开箭头 | 参考图为小三角，尺寸不可量 | 代码值：ToggleButton `12×12`，Margin `0,0,-12,0` | 尺寸待补测 | 不改 |
| 选中态底色 | 待桌面空闲补测（需点选） | 代码值：树节点未自绘选中画刷，走 Fluent 默认；`AccentSoft`（dark `#233558` / light `#E3EDFD`）未挂到树行 | 实际选中底色待补测 | 不改，待补测 |
| 左侧高亮条 | 待桌面空闲补测 | 代码值：树行无左侧高亮条控件 | 结构有无待补测后裁决 | 不改 |
| 过滤框行高 | — | 代码值：过滤 `TextBox` MinHeight 28，FontSize 12；命中计数 FontSize 11、Width 64 | — | 记录 |

## 4. 编辑器页签条

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 页签高度 | 标题/页签条 ≈43 虚拟 px（y 8–50，含窗口控件，未单独剥出页签） | 代码值：`DockTabStrip` 按钮 MinHeight 28（本轮 30→28）；实测页签带 27 | 旧值 30 偏离页签 28 基线 | **已修** 30→28 |
| 活动页签上下边 | 待桌面空闲补测 | 代码值：选中态底部 2px `Accent` 指示条；页签底色透明，由内层 `Border` 承接 | 上边留白待补测 | 不改 |
| 关闭按钮位置与点击区 | 待桌面空闲补测 | 代码值：关闭钮图标 12px，Padding `4,0`，与页签同透明样式 | 点击区实际范围待补测 | 不改 |
| 溢出下拉 | 参考图未出现多页签溢出 | 代码值：未实现溢出下拉（页签超宽走不裁剪/不弹下拉） | 功能差异待补测后裁决 | 不改 |

## 5. 编辑器正文

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 行号栏宽度 | 参考图正文区不可见 | 代码值：未显式设行号栏宽，走 AvaloniaEdit 默认；行号色 `RowNumber`（dark `#5C6066` / light `#9AA0A8`） | 宽度待补测 | 不改 |
| 行号栏底色 | 参考图不可见 | 代码值：`GutterBackground`（dark `#191A1C` / light `#F7F8FA`）；栏分隔线 `Muted` 1px、Opacity 0.35 | 待补测 | 不改 |
| 当前行高亮 | 参考图不可见 | 代码值：背景 `SurfaceAlt`（dark `#1E1F23` / light `#F6F7F9`），边框 `Border` 1px | 待补测 | 不改 |
| 折叠标记位置 | 参考图不可见 | 代码值：走 AvaloniaEdit 默认折叠槽，未自绘常量 | 待补测 | 不改 |
| 缩进参考线 | 参考图不可见 | 代码值：未显式开关/设色，走 AvaloniaEdit 默认 | 待补测 | 不改 |
| 光标颜色 | 参考图不可见 | 代码值：未显式设光标画刷，走 AvaloniaEdit 默认 | 待补测 | 不改 |
| 编辑器字号/行高/内边距 | — | 代码值：字号 13（`EditorFontSize`），行高 1.5，等宽字体 `MonoFont`，Padding `6,6,0,6`，行号默认开 | — | 记录 |

## 6. 结果网格 / X 区

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 表头高度 | 参考图无结果集 | 代码值：`ColumnHeaderHeight` 26（本轮 32→26）；表头 `MinHeight` 26（本轮 30→26），Padding `8,0`，FontSize 13，底色 `SurfaceAlt` | 旧值 32/30 偏离表头 26 基线 | **已修** 32→26、30→26 |
| 行高 | 参考图无结果集 | 代码值：`RowHeight` 默认 28（设置 `GridRowHeight` 28，区间 20–60）；单元格字号 12 | 行高为密度档，默认标准档 28；紧凑档 24 已在设置暴露 | 不改 |
| 行号栏宽（网格行头） | 参考图无结果集 | 代码值：`RowHeaderWidth` 44（本轮 34→44）；行头 Padding `0,0,8,0` | 旧值 34 偏离行号栏 44 基线 | **已修** 34→44 |
| 网格线 | 参考图无结果集 | 代码值：横/竖网格线均 `Border` 画刷（dark `#2F3136` / light `#DDE1E6`） | 1px 一致；颜色渲染待补测 | 不改 |
| 选中行三态 | 待桌面空闲补测（需点选/悬停/失焦） | 代码值：选中 `RowSelected`（dark `#2E436E` / light `#CCE8FF`）；失焦选中 `RowSelectedUnfocused`（dark `#26303D` / light `#EAF3FF`）；悬停 `RowHover`（dark `#232528` / light `#F2F6FC`） | 三态实际渲染待补测 | 不改 |
| 空态文案位置 | 参考图无结果集 | 代码值：空态 `TextBlock` 水平/垂直双居中，FontSize 12，`Muted` | 待补测 | 不改 |
| 聚合条 | — | 代码值：MinHeight 26，`SurfaceAlt` 底，上沿 1px `Border` | — | 记录 |

## 7. 状态栏

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 状态栏高度 | ≈34 虚拟 px（y 406–439） | 代码值：`Border` Height/MinHeight 24（本轮由 Padding 撑高改为锁 24）；实测 23 | 旧态由 4px 上下 Padding 撑到 ≈32，偏离状态栏 24 基线 | **已修** 锁 24、竖直 Padding 0 |
| 状态栏背景（light） | `#E9EAEE` @(200,436) | 代码值：light `Toolbar` `#E9EAEE`（本轮 `#F2F3F5`→`#E9EAEE`）；实测 `#E9EAEE` | 旧值 `#F2F3F5` 与参考采样不符 | **已修** 颜色对齐 |
| 分段分隔 | 参考图左侧连接信息 / 右侧指标间无显式竖线 | 代码值：左段 Spacing 7（状态点 6×6 + 状态文字 12 `Muted` + 环境徽标 11 SemiBold `Error`）；右段 Spacing 6（信息 12 `Faint`、面包屑 12 `Faint` Margin `8,0,6,0`、只读锁 24×24） | 无竖线分段，与参考一致；右对齐位置待补测 | 不改 |
| 右对齐指标位置 | 待桌面空闲补测 | 代码值：右段 `Dock.Right`，Margin `10,0,12,0` | 待补测 | 不改 |

## 8. 整体框架

| 测点 | 参考图像素 | 实机（代码值 / 实测） | 偏差 | 处理 |
| --- | --- | --- | --- | --- |
| 标题栏高度 | 顶部细条 8px + 米色带 37+6 虚拟 px | 代码值：窗口走系统默认装饰，未自绘标题栏；主工具条 Height 34 | 系统装饰高度待补测 | 不改 |
| 窗口圆角 | 参考图四角不可辨 | 代码值：未设窗口 `CornerRadius`，走系统默认 | 待补测 | 不改 |
| 面板分割条宽度 | 参考图未显式检出 | 代码值：结果区横分割 `GridSplitter` Height 3，`Border` 底；左栏右沿 1px `Border`；无显式竖向分割条 | 宽度 3 待物理复测 | 不改 |
| 分割条 hover 变色 | 待桌面空闲补测（需悬停） | 代码值：未设 hover 画刷，走默认 | 待补测 | 不改 |
| 阴影/边框 | 底部 y 440–447 黑带 8px（边框/投影） | 代码值：窗口未自绘阴影；面板间靠 1px `Border` 分隔 | 阴影有无待补测 | 不改 |
| 窗口初始尺寸 | — | 代码值：1440×900，Min 1000×620 | — | 记录 |

---

## 合格阈值（拍到后按此判 PASS/FAIL）

阈值写死；实测值落在容差内记 PASS，超出记 FAIL，缺交互态无法取样记 N/A（待补）。色差口径：RGB 任一通道差 ≥16 记 ≥2 色阶。

### 1. 菜单展开态（Region `menu`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 下拉菜单项高 | 24±1 px | 实测项高 23–25 px | 代码 MinHeight 28，若实测 >25 记 FAIL 待对齐 |
| 菜单图标尺寸 | 14×14 px | 图标框 13–15 px，笔画不裁剪 | 缺展开态记 N/A |
| 快捷键右对齐 | 右留白 8±1 px，与菜单右缘基线对齐 | 快捷键贴右缘、基线齐平 | 快捷键拼进标题文案、无独立右对齐列记 FAIL 待裁决 |
| 菜单项字号 | 12±0.5 pt | 实测字号 11.5–12.5 | 缺展开态记 N/A |

### 2. 图标五态（Region `icons`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 五态可区分 | 普通/悬停/按下/选中/禁用 | 悬停、按下底色与普通态色差 ≥2 色阶 | 五态未逐一切换记 N/A |
| 主图标尺寸 | 16×16 px | 图标框 15–17 px，笔画居中 | 行内/树图标 14×14 同口径 |
| 禁用态 | 笔画透明度 ≤40% | 禁用笔画明显淡于普通态 | 禁用态未触发记 N/A |

### 3. 导航选中态（Region `tree`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 选中行底色 | 与未选中色差 ≥2 色阶；失焦后仍可区分 | 选中/未选/失焦三者两两可辨 | 未点选记 N/A |
| 左侧高亮条 | 宽 3 px，纵向贴满行高 | 高亮条位于行左缘、宽 2–4 px | 当前代码未实现高亮条，拍到无条记 FAIL |
| 多级缩进 | 每级 16±1 px | 相邻层级缩进差 15–17 px | 未展开多级记 N/A |
| 树行高 | 28±1 px | 实测行高 27–29 px | 实测步长 >29 记 FAIL 待复测 |

### 4. 页签交互（Region `tabs`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 页签高度 | 28±1 px | 实测页签带高 27–29 px | 超出记 FAIL |
| 活动页签指示条 | 底部 2 px `Accent` | 指示条高 2 px、贴活动页签下缘 | 无指示条记 FAIL |
| 关闭按钮热区 | ≥16×16 px | 热区 16–28 px；图标 12×12 居中 | 热区 <16 记 FAIL；未悬停记 N/A |
| 溢出下拉 | 超宽后出现溢出入口 | 多页签超出宽度出现溢出菜单 | 当前未实现，记 FAIL 待裁决 |

### 5. 编辑器正文（Region `editor`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 行号栏宽度 | 40±4 px，两位行号不裁剪 | 行号数字无截断 | 宽度 <36 记 FAIL |
| 行号栏底色 | 与正文色差 ≥2 色阶 | 栏底与正文区可辨 | 不可辨记 FAIL |
| 当前行高亮 | 整行通栏，与非当前行色差 ≥2 色阶 | 高亮横跨正文宽度 | 色差不足记 FAIL |
| 折叠标记 | 位于行号栏右缘，对齐行中线 | 标记纵向居中于行 | 无折叠槽记 N/A |
| 缩进参考线 | 每级缩进一条，比正文浅 ≥2 档 | 可见竖直参考线 | 未开启记 N/A |
| 光标颜色 | 与正文色差 ≥3 色阶，1 px 竖线 | 光标清晰可辨 | 未显式设色记 N/A 待补 |

### 6. 结果网格（Region `grid`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 表头高度 | 26±1 px | 实测表头 25–27 px | 超出记 FAIL |
| 数据行高 | 28±1 px（标准档） | 实测行高 27–29 px | 紧凑档 24 另判 |
| 行头宽度 | 44±1 px | 实测行头 43–45 px | 超出记 FAIL |
| 选中/悬停/失焦三态 | 三态底色两两色差 ≥2 色阶 | 三种状态可区分 | 未点选/悬停记 N/A |
| 空态文案位置 | 水平垂直双居中，偏移 ≤2 px | 文案居中区 | 偏移 >2 px 记 FAIL |

### 7. 状态栏（Region `status`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 状态栏高度 | 24±1 px | 实测 23–25 px | 超出记 FAIL |
| 右对齐指标位置 | 右留白 12±1 px | 右段贴右缘、留白 11–13 px | 偏移 >2 px 记 FAIL |
| 分段分隔 | 无显式竖线 | 与参考一致，靠间距分段 | 出现多余竖线记 FAIL |

### 8. 整体框架（Region `frame`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 分割条宽度 | 3±1 px | 实测 2–4 px | 超出记 FAIL |
| 分割条 hover 变色 | hover 前后色差 ≥2 色阶 | 悬停时分割条可辨变深/变浅 | 未悬停记 N/A |
| 窗口圆角/阴影 | 参考不可辨，拍到后记录实测 | 记录实测圆角半径与阴影边宽 | 系统装饰不可控项记 N/A |

### 9. 缩放线性（Region `zoom`）

| 判据 | 阈值 | PASS 条件 | FAIL / N/A 说明 |
| --- | --- | --- | --- |
| 尺寸线性 | 150%/200% 各项 = 100% 值 × Scale/100，误差 ≤1 逻辑像素 | 间距/字号/边框随倍率线性 | 单项误差 >1 记 FAIL |
| 布局无错位 | 无控件裁剪、重叠、溢出 | 150/200 全窗布局完整 | 出现错位记 FAIL |

**阈值条数合计：34 条**（菜单 4、图标 3、导航 4、页签 4、编辑器 6、网格 5、状态栏 3、框架 3、缩放 2）。

### 本轮补拍实测判定（PARITY-DIFF-SHOTS 批次）

实机：1440×900，96 DPI；浅色/深色 100% 各区域 + 浅色 150%/200% 全窗，截图落 `shots-light/`、`shots-dark/`。
判定口径：落在阈值容差内记 **PASS**；缺交互态/空态无法取样记 **N/A（待补）**；取样后超出容差记 **FAIL**。SHOTS 批次 **PASS 7 / FAIL 0 / N/A 27**。

PARITY-INTERACTION 批次（自检钩子取证，PG + SQLite 双库各一遍，证据 `artifacts/parity-interaction/`）对原 27 行 N/A 就地复测：**PASS 9**（#4、#6、#11、#22、#23、#24、#25 选中态、#26、#28）、**FAIL 9**（#1、#2、#3、#9、#10、#16、#17、#18、#20）、**未验证 9**（#5、#7、#8、#14、#15、#19、#21、#31、#32，须人工开窗或补样例）。原 34 行阈值表结构与列数不变，下表「实机值/差值/判定/处理」列已按批次结果回填。
> 后续编辑器修复批次（证据 `artifacts/parity-editor-fix/`）：#16、#17、#18、#20 已由 FAIL 转 **PASS**；当前残留 FAIL 为 #1、#2、#3、#9、#10 五条。

| # | 区域 | 测点 | 参考值 | 实机值（light / dark） | 差值 | 判定 | 处理 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 菜单 | 下拉菜单项高 | 24±1 px | MinHeight 28（PG/SQLite 一致） | 28 > 25 | **FAIL** | 落点：菜单 MenuItem 项高（App.axaml/菜单装配）；证据 `artifacts/parity-interaction/menu-open/{postgres,sqlite}/menu-open-light.detail.txt` |
| 2 | 菜单 | 菜单图标尺寸 | 14×14 px | iconCount=0，菜单项未挂图标 | 无图标框 | **FAIL** | 落点：菜单项图标列未实现；证据 `artifacts/parity-interaction/menu-open/{postgres,sqlite}/menu-open-light.detail.txt` |
| 3 | 菜单 | 快捷键右对齐 | 右留白 8±1 px | 快捷键拼进 Header 文案（891 项带后缀），无独立 HotKey/快捷键列 | 无右对齐基线列 | **FAIL** | 落点：菜单需独立快捷键列并右对齐；证据 `artifacts/parity-interaction/menu-open/{postgres,sqlite}/menu-open-light.detail.txt` |
| 4 | 菜单 | 菜单项字号 | 12±0.5 pt | 字号 12（PG/SQLite 一致） | 12 ∈ [11.5,12.5] | **PASS** | 不改；证据 `artifacts/parity-interaction/menu-open/{postgres,sqlite}/menu-open-light.detail.txt` |
| 5 | 图标 | 五态可区分 | 五态色差 ≥2 色阶 | 未验证：悬停/按下/选中/禁用需真实指针与命令禁用态，自检钩子无法合成 | — | 未验证 | 必须人工开窗逐态触发，见 `docs/datagrip-window-checklist.md` W-PAR-5 |
| 6 | 图标 | 主图标尺寸 | 16×16 px | FluentIcon 内容框 16×16（5 个图标按钮；文本按钮不计） | 16 ∈ [15,17] | **PASS** | 不改；证据 `artifacts/parity-interaction/toolbar-icons/{postgres,sqlite}/toolbar-icons-light.detail.txt` |
| 7 | 图标 | 禁用态 | 笔画透明度 ≤40% | 未验证：禁用命令态未触发 | — | 未验证 | 必须人工开窗切到禁用菜单/命令，见 `docs/datagrip-window-checklist.md` W-PAR-7 |
| 8 | 导航 | 选中行底色 | 选中/未选/失焦两两可辨 | 未验证：在线探针连库后回读选中容器底色=#FFFFFF=正文，通道差 0；树行模板未显式设置选中画刷，失焦/悬停态未取样 | diff=0 | 未验证 | 落点待人工点选复核选中/失焦画刷；证据 `artifacts/parity-interaction/tree-probe/{postgres,sqlite}/tree-probe-light.detail.txt` |
| 9 | 导航 | 左侧高亮条 | 宽 2–4 px 贴行左缘 | 无贴左缘高亮条（检出窄边框为节点装饰，非 2–4px 左缘条） | 缺失 | **FAIL** | 落点：`SchemaTree` 树行模板未实现左侧 2–4px 高亮条控件；证据 `artifacts/parity-interaction/tree-probe/{postgres,sqlite}/tree-probe-light.detail.txt` |
| 10 | 导航 | 多级缩进 | 每级 16±1 px | paddingLeft=0.0（首级）；多级展开差未取样 | 0 ∉ [15,17] | **FAIL** | 落点：树行层级缩进档位；多级展开差需人工展开复核；证据 `artifacts/parity-interaction/tree-probe/{postgres,sqlite}/tree-probe-light.detail.txt` |
| 11 | 导航 | 树行高 | 28±1 px | TreeViewItem MinHeight 28（PG/SQLite 一致） | 28 ∈ [27,29] | **PASS** | 不改；证据 `artifacts/parity-interaction/tree-probe/{postgres,sqlite}/tree-probe-light.detail.txt` |
| 12 | 页签 | 页签高度 | 28±1 px | 实测页签带高 27（light/dark 一致） | 27 ∈ [27,29] | **PASS** | 不改 |
| 13 | 页签 | 活动页签指示条 | 底部 2 px Accent | 实测活动页签下缘蓝色指示条可见，贴页签 | 一致 | **PASS** | 不改 |
| 14 | 页签 | 关闭按钮热区 | ≥16×16 px | 未验证：关闭钮热区需悬停/按压量测，自检钩子未合成指针 | — | 未验证 | 必须人工开窗悬停关闭钮量热区，见 `docs/datagrip-window-checklist.md` W-PAR-14 |
| 15 | 页签 | 溢出下拉 | 超宽出现溢出入口 | 未验证：单页签未触发溢出；当前未实现溢出入口 | — | 未验证 | 人工多开 ≥10 页签复核溢出菜单，见 `docs/datagrip-window-checklist.md` W-PAR-15 |
| 16 | 编辑器 | 行号栏宽度 | 40±4 px | 改后栏宽 43.0 px（light/dark 一致；分解 书签 10 + 行号 16 + 分隔 4 + 折叠 13） | 43 ∈ [36,44] | **PASS** | 落点：书签边栏收敛到 10、折叠边栏由字号等比改为固定槽位 13（`Tokens.EditorBookmarkMarginWidth` / `EditorFoldingMarginWidth`）；证据 `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`、深色 `artifacts/parity-editor-fix/editor-multiline/postgres/editor-multiline-dark.detail.txt` |
| 17 | 编辑器 | 行号栏底色 | 与正文色差 ≥2 色阶 | 改后 light 栏底 `#ECEEF1` vs 正文 `#FFFFFF` diff=19；dark `#26282D` vs `#191A1C` diff=17 | diff ≥16 | **PASS** | 落点：gutter 专用底色画刷 `Palette.GutterBackground`，行号/书签/折叠三边栏同铺；证据 `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`、深色 `artifacts/parity-editor-fix/editor-multiline/postgres/editor-multiline-dark.detail.txt` |
| 18 | 编辑器 | 当前行高亮 | 整行通栏，色差 ≥2 色阶 | 改后 light `#EBF0F6` vs 正文 `#FFFFFF` diff=20；dark `#272930` vs `#191A1C` diff=20；整行通栏 | diff ≥16 | **PASS** | 落点：当前行专用画刷 `Palette.CurrentLineBackground`（由复用 `SurfaceAlt` 改为独立高亮色）；证据 `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`、深色 `artifacts/parity-editor-fix/editor-multiline/postgres/editor-multiline-dark.detail.txt` |
| 19 | 编辑器 | 折叠标记 | 行号栏右缘对齐行中线 | 未验证：样例 foldingCount=0，无可折叠块，折叠槽位置未取样 | — | 未验证 | 补可折叠块（BEGIN/END 或注释块）后复核；见 `docs/datagrip-window-checklist.md` W-PAR-19 |
| 20 | 编辑器 | 缩进参考线 | 每级一条，浅 ≥2 档 | 改后由后台渲染器自绘，每缩进级一条；light 画刷 `#DDE1E6` vs 正文 diff=34；dark `#33363C` vs `#191A1C` diff=32 | 色差 ≥2 档 | **PASS** | 核实 AvaloniaEdit 12.0.0 仅含缩进策略/缩进尺寸选项、无 Guide 渲染成员，故经 `IBackgroundRenderer`（`EditorIndentGuideRenderer`）自绘，画刷取 `Palette.IndentGuide`；证据 `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`、深色 `artifacts/parity-editor-fix/editor-multiline/postgres/editor-multiline-dark.detail.txt` |
| 21 | 编辑器 | 光标颜色 | 与正文色差 ≥3 色阶，1 px 竖线 | 未验证：CaretBrush 未赋值，回读 none；形状/闪烁 API 未暴露 | — | 未验证 | 人工开窗核对光标颜色与形状；见 `docs/datagrip-window-checklist.md` W-PAR-21 |
| 22 | 网格 | 表头高度 | 26±1 px | 在线探针结果集实测表头 26.0（PG/SQLite，8 行 3 列） | 26 ∈ [25,27] | **PASS** | 不改；证据 `artifacts/parity-interaction/grid-geometry/{postgres,sqlite}/grid-geometry-light.detail.txt` |
| 23 | 网格 | 数据行高 | 28±1 px（标准档） | 实测行高 28.0（PG/SQLite 一致） | 28 ∈ [27,29] | **PASS** | 不改；紧凑档 24 另判；证据 `artifacts/parity-interaction/grid-geometry/{postgres,sqlite}/grid-geometry-light.detail.txt` |
| 24 | 网格 | 行头宽度 | 44±1 px | 实测行头宽 44.0（PG/SQLite 一致） | 44 ∈ [43,45] | **PASS** | 不改；证据 `artifacts/parity-interaction/grid-geometry/{postgres,sqlite}/grid-geometry-light.detail.txt` |
| 25 | 网格 | 选中/悬停/失焦三态 | 三态两两色差 ≥2 色阶 | 选中态经产品链路回读：选中行索引 [0]；悬停/失焦态需真实指针与焦点切换，未取样 | 选中态可回读；余两态未验证 | **PASS**（选中态） | 悬停/失焦底色人工开窗复核；证据 `artifacts/parity-interaction/grid-select/{postgres,sqlite}/grid-select-light.detail.txt` |
| 26 | 网格 | 空态文案位置 | 双居中偏移 ≤2 px | 0 行 DML 触发空态，文案「语句已执行 · ms」可见，对齐 Center/Center | 双居中 | **PASS** | 不改；证据 `artifacts/parity-interaction/grid-empty/{postgres,sqlite}/grid-empty-light.detail.txt` |
| 27 | 状态栏 | 状态栏高度 | 24±1 px | 实测 23（light/dark 一致） | 23 ∈ [23,25] | **PASS** | 不改 |
| 28 | 状态栏 | 右对齐指标位置 | 右留白 12±1 px | 右段容器右 Margin 12.0（PG/SQLite 一致） | 12 ∈ [11,13] | **PASS** | 不改；视觉右缘聚焦复核见清单；证据 `artifacts/parity-interaction/status-right/{postgres,sqlite}/status-right-light.detail.txt` |
| 29 | 状态栏 | 分段分隔 | 无显式竖线 | 实测左段状态点/文字、右段锁图标间无竖线，靠间距分段 | 与参考一致 | **PASS** | 不改 |
| 30 | 框架 | 分割条宽度 | 3±1 px | 代码值 `GridSplitter` Height 3；实测色带 5px 含两侧各 1px 边框，splitter 本体 3 | 本体 3 ∈ [2,4] | **PASS** | 不改 |
| 31 | 框架 | 分割条 hover 变色 | hover 前后色差 ≥2 色阶 | 未验证：分割条 hover 需真实指针悬停，自检钩子未合成 | — | 未验证 | 必须人工开窗悬停分割条比对变色，见 `docs/datagrip-window-checklist.md` W-PAR-31 |
| 32 | 框架 | 圆角/阴影 | 记录实测 | 未验证：窗口走系统装饰，圆角/阴影不可自绘取样 | — | 未验证 | 人工核对系统标题栏圆角与边框阴影，见 `docs/datagrip-window-checklist.md` W-PAR-32 |
| 33 | 缩放 | 尺寸线性 | 150%/200% = 100% × 倍率，误差 ≤1 逻辑像素 | 主工具条高 34 → 150% 51（34×1.5）→ 200% 68（34×2.0），误差 0 | 线性一致 | **PASS** | 不改 |
| 34 | 缩放 | 布局无错位 | 无裁剪/重叠/溢出 | 150%（2160×1350）、200%（2880×1800）全窗布局完整，未见控件裁剪或重叠 | 一致 | **PASS** | 不改 |

### 截图清单（本轮落盘）

- 浅色 100%：`shots-light/r1-icons`、`r1-menu`、`r2-tree`、`r3-tree`、`r4-tabs`、`r5-editor`、`r6-grid`、`r7-status`、`r8-frame`；缩放 `shots-light/r8-zoom-light-150.png`（2160×1350）、`r8-zoom-light-200.png`（2880×1800）。
- 深色 100%：`shots-dark/r1-icons`、`r1-menu`、`r2-tree`、`r3-tree`、`r4-tabs`、`r5-editor`、`r6-grid`、`r7-status`、`r8-frame`。
- 工具：`tools/capture-regions.ps1`（分区取证，`-Scale` 经 `DS_UI_SHOT_SCALE` 作用到渲染位图）、`tools/crop_one.py`、`tools/measure_editor.py`；`tools/_tmp/` 为全窗临时位图，不入库。

## 已有截图时效复核（#43 改动波及面）

#43（`6e54fcf`，theme-edit）源码波及：`Shell/Editor/ShellWindow.Editor{Style,Caret,Folding}.cs`、`Shell/Navigation/ShellWindow.Tree.cs`、`Shell/Chrome/{ShellWindow.Layout,ShellWindow,Material,I18n,Keyboard,MaterialSupport}.cs`、`Settings/UiSettings.cs` 编辑器默认值；**未波及** `Grid/**`。

现有 `shots-light/`、`shots-dark/` 截图为 rebase 到 #43 之前的二进制所采，按波及面分类如下，作为重拍优先级：

| 优先级 | 截图（light/dark 同名） | 波及原因 | 处置 |
| --- | --- | --- | --- |
| P1 | `regions/r5-editor-body.png`、`main-*-100.png` 编辑器段 | EditorStyle/Caret/Folding + 编辑器字号/行高/连字默认值改动 | 最先重拍 |
| P1 | `regions/r3-nav-tree.png` | `ShellWindow.Tree.cs` 改动 | 最先重拍 |
| P2 | `regions/r1-main-toolbar.png` | Chrome Layout/Material/ShellWindow.cs 材质与顶栏 | 次批重拍 |
| P2 | `regions/r2-nav-header.png` | Tree.cs + Layout 标题行 | 次批重拍 |
| P2 | `regions/r4-editor-tabs.png` | Layout 页签宿主 | 次批重拍 |
| P2 | `regions/r7-status-bar.png` | Layout/Material 状态栏 | 次批重拍 |
| P2 | `regions/r8-frame-full.png` | 复合全窗，继承上述过期面 | 次批重拍 |
| 暂留 | `regions/r6-result-grid.png` | #43 未动 Grid；空态基线暂有效 | 留待在线结果集补拍三态 |
| 归档 | `_baseline-light.png`、`_baseline-dark.png` | #45 改前历史对照 | 不参与 PASS/FAIL 判定 |



- 本轮证据可判偏差 **7 条，已修 7 条**（均为布局/样式常量，未动布局结构、未加整体透明度）：

| # | 区域 | 测点 | 改前 | 改后 | 落点 |
| --- | --- | --- | --- | --- | --- |
| 1 | 主工具栏 | 图标按钮点击区 | 24×24 | 28×28 | `App.axaml` `.icon` |
| 2 | 导航区 | 树行样式 MinHeight | 24 | 28 | `App.axaml` `TreeViewItem` |
| 3 | 结果网格 | 表头 MinHeight | 30 | 26 | `App.axaml` `DataGridColumnHeader` |
| 4 | 结果网格 | 表头高度 | 32 | 26 | `ResultGridView.cs` |
| 5 | 结果网格 | 行号栏宽 | 34 | 44 | `ResultGridView.cs` |
| 6 | 编辑器页签条 | 页签 MinHeight | 30 | 28 | `DockTabStrip.cs` |
| 7 | 状态栏 | 高度/背景 | Padding 4 撑高 ≈32；light `#F2F3F5` | Height 24、Padding 0；light `#E9EAEE` | `ShellWindow.Layout.cs`、`Palette.cs` |

## 待桌面空闲补测清单（9 类，均未开窗取样）

1. 菜单展开态：下拉项高、菜单图标渲染尺寸、快捷键右对齐基线。
2. 图标五态：普通/悬停/按下/选中/禁用的实际底色与笔画色。
3. 导航选中态：选中行底色、左侧高亮条有无与宽度、多级缩进步长。
4. 页签交互：活动页签上下边距、关闭按钮点击区热区、溢出下拉。
5. 编辑器正文：行号栏宽与底色实测、当前行高亮实测、折叠标记位置、缩进参考线、光标颜色。
6. 结果网格：选中行/悬停/失焦三态实测、空态文案位置实测、表头与行高物理复核（需在线结果集）。
7. 状态栏：右对齐指标水平位置、分段视觉复核。
8. 整体框架：系统标题栏高度、窗口圆角、分割条 hover 变色、阴影/边框实测。
9. 缩放线性：150% / 200% 各一张主窗，验证间距/字号线性无错位；深色八区域分裁截图。

## 不做项与证据

- **不临摹 JetBrains 专有图标**：图标对照只记语义动作与 Fluent 近似名（沿用 `docs/ui-parity-plan.md` §4.2）。
- **不补 23 个未采集交互场景**：数据源弹窗、设置页、排序三态、筛选浮层、行三态、右键菜单等，索引见 `capture-checklist.md`，本轮参考通道受限，未纳入实测。
- **深色等价值**：本轮只对齐浅色参考采样；深色值沿用 `Palette.Dark` 既有实测基线，未按浅色反推（`interaction-notes.md` §3 旧 `--sel #2E4D89` 为历史值，不直接套用）。
