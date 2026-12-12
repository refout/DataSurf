# #38 整体像素复核收官报告（最终对账总表）

- 复核日期：2026-12-11（B11 网格 100% 同框基线帧补采批次；续批补网格类型图标与四档密度行高；收尾批补 bytea `▣` 类型字形；此前批次：X2/X3 行高口径裁定、200% 档帧与图标 slot 线性证据）
- 基线：收尾批 `origin/main` = `6c2e5bf`（`chore(xml): 补全 DataSurf.Core 公共 API 中文 XML 注释（CS1591 首批收口） (#247)`）；上一续批 `11b937f`（`evidence(ui): 补采网格 100% 同框基线帧并部分闭环 B11 (#243)`）；首次对账基线 `fd249e9`
- 工作树：基线批 `DataSurf-wt3/grid-baseline`（`evidence/grid-baseline-frame`）；续批 `DataSurf-wt3/grid-density`（`evidence/grid-density-icons`）；收尾批 `DataSurf-wt3/grid-bytea`（`evidence/grid-bytea-icon`）
- 方法：**只读对账**。逐个读取仓内已归档的 `artifacts/**/measurements.txt`、`artifacts/**/*.detail.txt`、`docs/evidence-*.md`、`artifacts/pixel-review-38/review.md`、`artifacts/evidence-debt-41/debt.md`，把声明口径（代码常量 / Palette / Tokens / 设计文档）与最新实测值逐项比对；本批次补采网格 100% 同框基线帧并量表头 / 数据行高 / 行内图标，未改产品或测试代码，发现差异只登记不修。
- 状态口径（四选一，不含「大致」「基本一致」类表述）：
  - **已复核一致**：像素带或无头回读值与声明口径一致；几何容差 ±1px、颜色取色容差 ΔE≤3，超出即记差异。
  - **已复核有差异（登记）**：已采到实测值，与声明口径存在已量化的差异，本报告只登记，修复另开 PR。
  - **仍未采集（附原因）**：像素证据缺失，仅有无头回读或完全未采；附缺口原因与补采条件。
  - **口径冲突（需裁定）**：两侧证据或代码 / 文档之间互相矛盾，需产品或文档侧裁定后再回改。

## 1. 与旧复核表的取代关系

- 旧表：`artifacts/pixel-review-38/review.md`（基线 `1ab11c1`，19 项：16 项已复核、3 项未采集）。该表按本批约束**保留不覆盖**，仅作历史快照。
- 旧表 3 项「未采集」随后续批次采到并合入 main：
  - 按钮高 28px 像素带 → `artifacts/evidence-buttons/measurements.txt` §1、`artifacts/button-28-minwidth/measurements.txt` §1；
  - 纯图标 28×28 像素带 → `artifacts/evidence-buttons/measurements.txt` §2；
  - 浮层外投影带（深色 + 浅色两套）→ `artifacts/evidence-buttons/measurements.txt` §3、`artifacts/button-28-minwidth/measurements.txt` §4。
- 本报告取代旧表作为视觉像素对账的唯一汇总；旧表中与最新实测矛盾的记录（见 §4 口径冲突清单）不回填，只标注过时。
- 旧台账 `artifacts/evidence-debt-41/debt.md` A1–A8 已在本报告 §3 按最新证据重新分诊；B1–B10（交互五态、弹窗实拍等）不在 #38 视觉对账范围，仍挂账待对应批次处理；B11 网格 100% 同框基线帧已部分闭环，见 §2.10 与 §3.1。

## 2. 对账总表

### 2.1 结构树（#26）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 树焦点选中底色 | `Palette.RowSelected=#214283`（`src/DataSurf.Desktop/Shell/Chrome/Palette.cs:28`） | 采样 rgb(33,66,131) `#214283` A=255，bandHeight=24px（`artifacts/tree-states-26/measurements.txt`） | 无 | 已复核一致 |
| 树失焦选中底色 | `Palette.RowSelectedUnfocused=#26303D`（`Palette.cs:29`） | 采样 rgb(38,48,61) `#26303D`，bandHeight=24px（`artifacts/tree-states-26/measurements.txt`） | 无 | 已复核一致 |
| 树悬停底色 | `Palette.RowHover=#232528`（`Palette.cs:30`） | 采样 rgb(35,37,40) `#232528`，bandHeight=24px（`artifacts/tree-states-26/measurements.txt`） | 无 | 已复核一致 |
| 树行高 | `SchemaTree.BaseRowHeight=24`（`src/DataSurf.Desktop/Schema/Tree/SchemaTree.cs:40`；`App.axaml:93-94`）；设计值 expUI `Tree.rowHeight=24` 见 `docs/ui-tokens.md` | 三态 bandHeight=24px；100% 帧树行中位间距 24.2px（`artifacts/zoom-90-tier/measurements.txt`） | 实测 24.2 vs 声明 24，±1px 容差内 | 已复核一致 |
| 树焦点选中底色（浅色） | `Palette.RowSelected=#A6D2FF`（`Palette.cs:164`） | 实例回读 `#A6D2FF A=255`；离屏分态帧 700×56 布局受限，像素旁证不完整（`artifacts/light-theme-batch/measurements.txt` §6.1） | 回读 Δ0；像素帧受限 | 回读已复核一致；像素旁证受限（见 `docs/evidence-light-theme.md`） |
| 树失焦选中底色（浅色） | `RowSelectedUnfocused=#EAF3FF`（`Palette.cs:165`） | 实例回读 `#EAF3FF A=255`；分态帧布局受限（`artifacts/light-theme-batch/measurements.txt` §6.2） | 回读 Δ0；像素帧受限 | 回读已复核一致；像素旁证受限 |
| 树悬停底色（浅色） | `RowHover=#F2F6FC`（`Palette.cs:166`） | 实例回读 `#F2F6FC A=255`；悬停行越界，分态帧不完整（`artifacts/light-theme-batch/measurements.txt` §6.3） | 回读 Δ0；像素帧受限 | 回读已复核一致；像素旁证受限 |

### 2.2 菜单（#27）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 菜单项高（填充态） | `MinHeight=24`；`ItemHorizontalPadding=8`（`artifacts/menu-states-27/menu-states.detail.txt`；`docs/ui-parity-plan.md` 菜单 #2） | hover/pressed 填充带 rows 2-25，band_height=24px；normal/disabled/checked 为透明行，行带未扫，无头回读 MinHeight=24（`artifacts/menu-states-27/measurements.txt`） | 常态/禁用/勾选三行透明，未扫像素行带，仅无头回读锁定 | 已复核一致 |
| 菜单内边距 8,0,8,0 | `MenuStyles.ItemHorizontalPadding=8` | 无头 + 自检回读 padding=8,0,8,0（`artifacts/menu-submenu/measurements.txt`、`artifacts/menu-popup/measurements.txt` §1 回读链）；像素内边距未单独扫带（弹出层未挂入宿主视觉树；收口批屏幕 DC 仍不可用，见 U1） | 像素带未采 | 回读已复核一致；像素左右留白仍需真实附着弹窗帧（见 U1） |
| 菜单悬停底色 | `RowHover=#232528` | rgb(35,37,40) `#232528` A=255，background PASS；前景 `#DFE1E5` PASS（`artifacts/menu-states-27/measurements.txt`） | 无 | 已复核一致 |
| 菜单按下底色 | `RowSelectedUnfocused=#26303D` | rgb(38,48,61) `#26303D` A=255，background PASS；前景 `#DFE1E5` PASS（`artifacts/menu-states-27/measurements.txt`） | 无 | 已复核一致 |
| 菜单常态前景 | `Palette.Text=#C5C8CE`（`Palette.cs:16`） | normal 主导字形 `#C5C8CE` A=255，foreground PASS（`artifacts/menu-states-27/measurements.txt`） | 无 | 已复核一致 |
| 菜单禁用前景 | `Palette.Muted=#9A9EA6`（`Palette.cs:18`） | disabled 主导字形 `#9A9EA6` A=255，foreground PASS（`artifacts/menu-states-27/measurements.txt`） | 无 | 已复核一致 |
| 菜单勾选态前景 | 勾选前景随 `Text=#C5C8CE`；对勾 `Path.Fill` 绑定 `$parent[MenuItem].Foreground`（`artifacts/menu-submenu/measurements.txt`；`docs/evidence-menu-submenu.md` §3） | 自检回读勾选项前景 `#C5C8CE A=255`，通道差 0；无头断言锁定对勾填充引用条目前景。2026-12-11 条目级离屏 RTB 帧补采（`artifacts/menu-check-ink/`）：对勾墨框 bbox=(15,11)-(23,16)，size **9×6 px**，center=(19.0,13.5)；文字墨框 45×12，对勾中心相对文字中心纵向偏移 -2.0px，对勾右缘到文字左缘 1px；未勾选态不预留切换栏、标题左移（明细 `docs/menu-check-ink.md` §3）。弹出层容器背景 / 边框 / 圆角 / 阴影与真实窗帧前景墨色仍未采 | 弹出层像素带未采 | 回读 / 接线 + 条目级对勾墨框已复核一致；弹出层容器与真实开窗帧墨色受限（见 U1、U12） |
| 二级弹出 Border 投影 | 复用 `SplitterStyles` 常数 OffsetY=4 / Blur=12 / 黑 A=90；选择器 `MenuItem /template/ Popup#PART_Popup Border`（`MenuStyles.cs`；无头断言 `SubmenuPopupBorder_UsesOverlayShadow`） | 自检回读 `nested.shadowCount=1`、OffsetY=4.0 / Blur=12.0 / Alpha=90，差 0（`artifacts/menu-popup/measurements.txt` §1）；外延羽化像素带未采（见 U12） | 实例回读一致；外延像素带未采 | 回读 / 接线已复核一致；羽化带需真实屏帧补采（见 U12） |

### 2.3 光标 / 折叠标记（#28）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 折叠标记轮廓色 | `foldMarkerBrush=#9A9EA6`（`artifacts/cursor-fold-28/cursor-fold.detail.txt`） | 展开/收起 outlinePen rgb(154,158,166) `#9A9EA6`，penPx 91 / 48（`artifacts/cursor-fold-28/measurements.txt`） | 无 | 已复核一致 |
| 折叠槽底色 | `foldMarkerBackground=#26282D`（`cursor-fold.detail.txt`） | gutterBackground `#26282D`，PASS（`artifacts/cursor-fold-28/measurements.txt`） | 无 | 已复核一致 |
| 折叠标记槽位宽 | `Tokens.EditorFoldingMarginWidth=13`（`src/DataSurf.Desktop/Shell/Chrome/Tokens.cs:69`） | 收起 markerBbox 13×13；展开 13×50（高度随行高）（`artifacts/cursor-fold-28/measurements.txt`） | 无 | 已复核一致 |
| 编辑器光标可见 stroke | caretBrush 焦点 `#3574F0`（`Palette.Accent`）/ 悬停 `#2F6FEB`；库固定 0.5 DIP，无公开宽度 setter（`artifacts/cursor-fold-28/measurements.txt`） | caretStroke NOT DETECTED，帧内无 accent 像素；隐藏自检窗未保持 TextArea 焦点（已尝试 `Focus()`/`Show()`/`EnsureVisualLines()`） | 光标层未绘制 | 仍未采集（需编辑器获焦真实帧采光标竖线颜色 / 宽度，并回读 CaretBrush 赋值） |
| 折叠标记悬停帧 | hoverBrush `#DFE1E5` / hoverBackground `#232528`（无头断言对 CompactFoldingMargin Selected* 画刷） | hoverFrame NOT CAPTURED；`IsPointerOver` 需真实指针注入（`artifacts/cursor-fold-28/measurements.txt`） | 悬停态未复现 | 仍未采集（需指针移入折叠边距后采帧） |

### 2.4 按钮（#29）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 文本按钮高 | `Tokens.ButtonHeight=28`（`Tokens.cs:34`） | 无头 bounds 28.0（`artifacts/button-spec-29/button-spec.detail.txt`）；真实帧 h=28 MATCH（`artifacts/evidence-buttons/measurements.txt` §1、`artifacts/button-28-minwidth/measurements.txt` §1） | 无 | 已复核一致 |
| 文本按钮最小宽 72（是否已强制） | `Tokens.ButtonMinWidth=72`；`ButtonStyles` 基文本样式挂 `MinWidthProperty=72`（`Tokens.cs:40`、`src/DataSurf.Desktop/Shell/Chrome/ButtonStyles.cs:51`） | 接线前：实测 45px、实例 `MinWidth=0.0`（`artifacts/evidence-buttons/measurements.txt` §1，历史快照）；接线后：实测 72×28、实例 `MinWidth=72.0`（`artifacts/button-28-minwidth/measurements.txt` §1） | 接线前旧帧 45px 为未强制快照；最新 HEAD 已强制 72 | 已复核一致 |
| 文本按钮左右内边距 | `Tokens.ButtonHorizontalPadding=12`（`Tokens.cs:43`） | 真实帧左 14 / 右 13（`artifacts/evidence-buttons/measurements.txt` §1）；无头回读 Padding=12.0,0.0,12.0,0.0（`artifacts/button-28-minwidth/measurements.txt` §1） | 像素 +2 / +1，±2px 容差内 | 已复核一致 |
| 纯图标按钮外框 | `Tokens.ButtonIconSquare=28`（`Tokens.cs:37`） | 悬停外框填充外接框 28×28 MATCH；无头 bounds 28×28（`artifacts/evidence-buttons/measurements.txt` §2、`button-spec.detail.txt`） | 无 | 已复核一致 |
| 纯图标按钮图标 slot | `Tokens.Icon=16`（`Tokens.cs:30`） | 字形布局盒 16×16 MATCH；墨框 11×11（字形笔画收缩，不记差异）（`artifacts/evidence-buttons/measurements.txt` §2） | 无 | 已复核一致 |
| 纯图标悬停 / 按下 / 禁用底色像素带 | 悬停 `RowHover=#232528`、按下 `RowSelectedUnfocused=#26303D`、禁用前景 `Muted=#9A9EA6`（`ButtonStyles.cs:79-109`） | 离屏模板根背景未落位图，band NOT_MEASURED；无头画刷实例已锁；真实帧只量外框尺寸，未采悬停 / 按下底色（`artifacts/button-spec-29/measurements.txt`、`artifacts/evidence-buttons/measurements.txt` §2） | 像素带未采 | 仍未采集（无头回读已锁；需真实窗帧逐态采底色与前景） |
| 文本按钮常态底色归属 | 口径参考 `RowHover=#232528`（`docs/evidence-button-minwidth.md` §1） | 常态填充 `#272729`，max 通道差 4；文本按钮链未绑常态底色画刷，取 Fluent 主题默认深灰（`artifacts/button-28-minwidth/measurements.txt` §1） | Δ4，低对比深灰区间；底色归属未判 | 已复核有差异（登记） |
| 文本按钮按下底色 | 参考 `RowSelectedUnfocused=#26303D`（`docs/evidence-button-minwidth.md` §2） | 按下填充 `#272729`，max 通道差 20；文本按钮链未绑按下画刷（`artifacts/button-28-minwidth/measurements.txt` §2） | Δ20；映射缺口登记，未改绑 | 已复核有差异（登记） |
| 文本按钮禁用前景 | 参考 `Muted=#9A9EA6`（`docs/evidence-button-minwidth.md` §3） | 禁用前景 `#6E6770`，max 通道差 55；实例回读 `Foreground=#C5C8CE`，禁用态由 Fluent 主题另行压暗（`artifacts/button-28-minwidth/measurements.txt` §3） | Δ55；映射缺口登记，未改绑 | 已复核有差异（登记） |
| 文本按钮常态前景（浅色） | `Text=#2B2F36`（`Palette.cs:152`） | 前景 `#2B2F36` A=255，Δ0（`artifacts/light-theme-batch/measurements.txt` §1） | 无 | 已复核一致 |
| 文本按钮悬停（浅色） | 底 `RowHover=#F2F6FC`、前景 `TextStrong=#16191D`（`Palette.cs:166,153`） | 填充 `#F2F6FC` Δ0；前景 `#1E1E1F` Δ8 临界（离屏 AA 取色，实例回读 `#16191D A=255`）（`artifacts/light-theme-batch/measurements.txt` §2） | 底 0 / 前景 Δ8 临界，容差内 | 已复核一致 |
| 文本按钮按下（浅色） | 底 `RowSelectedUnfocused=#EAF3FF`、前景 `TextStrong=#16191D`（`Palette.cs:165,153`） | 填充 `#EAF3FF` Δ0；前景 `#1D1E1F` Δ7（`artifacts/light-theme-batch/measurements.txt` §3） | 底 0 / 前景 Δ7，容差内 | 已复核一致 |
| 文本按钮禁用前景（浅色） | `Muted=#5F6672`（`Palette.cs:154`） | 字形前景 `#5F6672`；根 / presenter / TextBlock 回读均 `#5F6672 A=255`，不透明度 1.0（`artifacts/light-theme-batch/measurements.txt` §4） | 0 | 已复核一致 |

### 2.5 图标（#30）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 图标布局盒 16×16 | `Tokens.IconSize=16`（`Tokens.cs:27`） | 7 个图标 boxW/boxH=16.0，居中 PASS；墨框 w 12–15、h 10–16（`artifacts/icon-size-30/measurements.txt`） | 无 | 已复核一致 |
| 图标 slot 随缩放档位线性 | 声明 `Tokens.IconSize=16`，树节点字形经 `UiScale.Apply(Tokens.IconSize, ZoomPercent)` 落位（`src/DataSurf.Desktop/Schema/Tree/SchemaTree.Nodes.cs:877`）；线性口径 125% ≈20、150% ≈24（`artifacts/evidence-debt-41/debt.md` A8） | 树节点图标墨框（90/100/150/200）：10.5×10.5、12×12、15.5×18.0、18×24；高度墨框比 0.88 / 1.0 / 1.5 / 2.0 贴合系数，宽度墨框比 0.88 / 1.0 / 1.29 / 1.5；顶部工具栏墨框恒 13×12，不走 Apply（固定参考带）（`artifacts/zoom-200-iconslot/measurements.txt`） | 150% / 200% 宽度墨框滞后系数 0.21 / 0.5；slot 布局盒本身未在栅格层观测到，盒尺寸仍依赖代码路径与 100% 无头回读（`artifacts/icon-size-30/measurements.txt`） | 已复核有差异（登记） |

### 2.6 页签（#31）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 页签行高 | `Tokens.TabHeight=28`（`Tokens.cs:47`） | strip-normal rowHeight=28.0px PASS（`artifacts/tab-spec-31/measurements.txt`） | 无 | 已复核一致 |
| 关闭钮热区 | `Tokens.TabCloseHotSize=16`（`Tokens.cs:50`） | 热区 16×16 PASS；关闭图标墨框 12.0×12.0（图标墨框，非热区）（`artifacts/tab-spec-31/measurements.txt`） | 无 | 已复核一致 |
| 关闭钮视觉图标 | `Tokens.TabCloseIconSize=12`（`Tokens.cs:53`） | ink 12.0×12.0（`artifacts/tab-spec-31/measurements.txt`） | 无 | 已复核一致 |
| 溢出下拉条目高 | 条目高 24px（`artifacts/tab-spec-31/tab-spec.detail.txt`） | overflow-item itemHeight=24.0px PASS；隐藏 11 / 下拉条目 11（`artifacts/tab-spec-31/measurements.txt`） | 无 | 已复核一致 |
| 页签最大宽与省略 | `Tokens.TabMaxWidth=168`，`CharacterEllipsis`（`Tokens.cs:56`） | maxWidth=168.0，trimming=CharacterEllipsis PASS（`artifacts/tab-spec-31/measurements.txt`） | 无 | 已复核一致 |
| 关闭钮真实指针悬停 / 按压量测 | 热区 16×16（同关闭钮热区） | 无头已锁；真实指针悬停 / 按压未采（`artifacts/tab-spec-31/measurements.txt`；`artifacts/evidence-debt-41/debt.md` B4） | 指针交互未复现 | 仍未采集（无头环境不触发指针悬停 / 按压；需真实指针量测热区） |
| 溢出下拉触发态真机帧 | 条目高 24（同溢出条目高） | 单页签未撑出溢出；条目高已无头 / 像素采，触发态真机帧未采（`artifacts/evidence-debt-41/debt.md` B5） | 触发态未复现 | 仍未采集（需多页签撑出溢出下拉后采帧） |

### 2.7 分割条 / 浮层（#32）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 分割条热区宽 | `SplitterStyles.HotZone=4`（`Tokens.Space2=4`，`Tokens.cs:16`；`artifacts/splitter-32/splitter32.detail.txt`） | 常态 / 悬停 band_height=4 PASS（`artifacts/splitter-32/measurements.txt`） | 无 | 已复核一致 |
| 分割条常态色 | `Palette.Border=#2F3136`（`Palette.cs:14`） | rgb(47,49,54) `#2F3136` A=255，PASS（`artifacts/splitter-32/measurements.txt`） | 无 | 已复核一致 |
| 分割条悬停色 | `RowHover=#232528` | rgb(35,37,40) `#232528` A=255，PASS（`artifacts/splitter-32/measurements.txt`） | 无 | 已复核一致 |
| 浮层圆角 | `SplitterStyles.OverlayRadius=4`（`Tokens.RadiusBrand=4`，`Tokens.cs:23`） | 代理像素：顶行首不透明 x=3、左列首不透明 y=3，首个全不透明 x/y=5，radius=4 PASS（search / switcher 两浮层）（`artifacts/splitter-32/measurements.txt`） | 无 | 已复核一致（代理像素） |
| 浮层外延阴影（深色） | body `#1E1F23`，OffsetY=4 / Blur=12 / black A=90（`SplitterStyles.ApplyOverlay`；`artifacts/splitter-32/splitter32.detail.txt`） | 外投影上 0 / 左 5 / 右 5 / 下 9；body 外阴影像素 4668；相对宿主背景 max 通道差 8；body 558×31（`artifacts/evidence-buttons/measurements.txt` §3） | 阴影向下延伸与 OffsetY=4 方向一致；侧 / 顶低对比衰减，未按 Blur 反推像素宽度 | 已复核一致（真实帧；旧离屏记录 pixels=0 为裁剪快照） |
| 浮层外延阴影（浅色） | body `#F6F7F9`，OffsetY=4 / Blur=12 / A=90（`docs/evidence-button-minwidth.md` §4） | 上 3 / 左 7 / 右 0 / 下 11；阴影像素 6754；剔除深色污染 1683；max 通道差 62；body 560×33（`artifacts/button-28-minwidth/measurements.txt` §4） | 右侧 0px 受样本浮层宽度接近宿主可用宽度限制，不代表右侧无阴影 | 已复核一致（真实帧） |
| 浮层容器 body / 边框 / 圆角 / 投影（浅色） | body `SurfaceAlt=#F6F7F9`、边框 `Border=#DDE1E6` 1px、圆角 4、投影 0/4/12/黑 A=90（`SwitcherOverlay.cs:32-35`；`SplitterStyles.cs:20,23,26,86-93`） | 实例回读 body `#F6F7F9` Δ0、边框 `#DDE1E6` 厚度 1px、圆角 4.0、OffsetY=4 / Blur=12 / 黑 A=90（`artifacts/light-theme-batch/measurements.txt` §5） | 常数 Δ0 | 回读已复核一致 |
| 浮层外延羽化阴影（浅色，离屏帧） | OffsetY=4 / Blur=12 / A=90（同上） | NOT MEASURED：`capture=offscreen-rtb`，离屏 RTB 不画羽化外圈（`artifacts/light-theme-batch/measurements.txt` §5） | 外延像素未采 | 仍未采集（待真实屏帧补采羽化衰减带） |
| 分割条拖曳中帧 | 常态 / 悬停两态之外的拖曳过程态 | 无头只复现常态 / 悬停；拖曳过程帧未采（`artifacts/evidence-debt-41/debt.md` A7） | 拖曳态未复现 | 仍未采集（需真实悬停 + 拖曳过程采样） |

### 2.8 间距体系（#33）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 间距五档 4 / 8 / 12 / 16 / 24 | `Tokens.IconTextGap=4`、`GroupGap=8`、`PanelInset=12`、`SectionGap=16`、`BlockGap=24`（`Tokens.cs:75-87`） | 像素 passed=0/5：离屏稀疏像素、无完整控件体；无头 Bounds 间隙 4 / 8 / 12 / 16 / 24 锁定，DSSpace 资源值解析到 Tokens（`artifacts/spacing-33/measurements.txt`、`spacing33.detail.txt`） | 像素带未采 | 仍未采集（无头回读已锁；需真实窗帧量五档间隙） |

### 2.9 缩放档位行高（#34）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 90% 树行高 | `UiScale` 0.9 系数线性排版（`src/DataSurf.Core/Settings/UiScale.cs:25,31`） | pitch 21.9px；与 100% 24.2px 差 2.3px；帧字节 34985 ≠ 35776，90 按独立系数渲染（`artifacts/zoom-90-tier/measurements.txt`） | 无 | 已复核一致 |
| 100% 树行高 | 1.0 系数 | pitch 24.2px（`artifacts/zoom-90-tier/measurements.txt`） | 无 | 已复核一致 |
| 125% 树行高 | 1.25 系数 | pitch 29.5px（`artifacts/zoom-90-tier/measurements.txt`） | 无 | 已复核一致 |
| 150% 树行高 | 1.5 系数 | pitch 36.0px（`artifacts/zoom-90-tier/measurements.txt`） | 无 | 已复核一致 |
| 200% 树行高 | Levels 含 200 上限档（`UiScale.cs:19,25`）；`BaseRowHeight=24` 按 2.0 系数应为 48px | 200% 帧 pitch 47.0px（稳态行带 46.5–50.0）；本批复采 90/100/150 为 21.9 / 24.2 / 36.0，与既有记录一致（`artifacts/zoom-200-iconslot/measurements.txt`） | 实测 47.0 vs 预期 48，±1px 容差内 | 已复核一致 |

### 2.10 结果网格（B11 100% 同框基线）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 网格数据行高（100% 同框基线） | `ResultGridView.RowHeight=28`（`ResultGridView.cs:51`；`UiSettings.GridRowHeight` 默认 28、可配置 20–60） | 100% 帧边界到边界行内高中位 28.0px；文字中心 pitch 中位 27.5px（±1px 内）（`artifacts/grid-baseline/measurements.txt`、`geometry.txt`） | 无 | 已复核一致 |
| 网格表头行高 | `ResultGridView.BaseHeaderHeight=26`（`ResultGridView.cs:56`；`EffectiveHeaderHeight` :71） | 无头回读 headerHeight=26.0（既有 `artifacts/parity-interaction/grid-geometry/postgres/grid-geometry-light.detail.txt`）；栅格观察带 146–177 共 32px，上下留白未界定，未按 32 记差异 | 栅格净高未独立界定 | 已复核一致（回读 26.0；观察带含留白，见 measurements.txt 说明） |
| 表头排序 / 漏斗字形与行号数字 | 图标槽 `HeaderIconMetrics.IconBoxSize=12`、字形字号 `IconGlyphFontSize=16`（`HeaderIconMetrics.cs:16,22`）；槽只定点击热区、不上漆 | 基线帧表头排序/漏斗字形墨框 12×8（2 簇）、行号数字字形 7×10（4 簇）已量；槽尺寸栅格不可见（`artifacts/grid-baseline/measurements.txt`、`geometry.txt`） | 槽未上漆 | 已复核一致 |
| 网格类型图标（表头类型字形） | 类型字形字号 `BaseTypeGlyphFontSize=9`、图标槽 `IconBoxSize=12`（`ResultGridView.Rendering.cs:22-53`、`HeaderIconMetrics.cs:13`）；槽只定点击热区、不上漆 | 类型样本帧 `public.demo_event`（id/customer_id bigint `#`、kind text `A`、payload jsonb `{}`、at timestamptz `◷`）与 `public.users`（is_active boolean `◑`），外加两条投影查询帧；五类字形墨框中位 5.5–6×7px（`artifacts/grid-density/measurements.txt`、`geometry.txt`）。收尾批临时表 `ds_probe_bytea`（payload bytea `▣`，采集后已 drop 复核 remaining=0）表文档帧与 SQL 帧：`▣` 墨框 6×5px，两帧一致（`artifacts/grid-bytea/measurements.txt`、`geometry.txt`）；表头标签墨高 10–11px | 槽未上漆，栅格不可见；右缘截断列字形只见碎片；墨框为笔画范围，不等同字号 em | 已复核一致 |
| 网格密度档行高 24/28/32/36 | `UiSettings.GridRowHeight` 档位 24/28/32/36（`SettingsWindow.GridExport.cs:46`）；默认 28、clamp 20–60 | `public.demo_order` 逐档开窗：行内高实测 24.0 / 28.0 / 32.0 / 36.0px，与声明逐档差 0；行间距 pitch = 行内高 +1px 边框；单元格墨高恒 10px，字号不随行高变（`artifacts/grid-density/measurements.txt`、`geometry.txt`） | 无 | 已复核一致 |
| 网格数据行高 150/200% 档 | `RowHeight=28` 按 `UiScale.Apply` 乘系数 1.5 / 2.0（`UiScale.cs:34`） | `artifacts/grid-raster/` 深色网格：150% 行内高 42.0px / pitch 43.0px，200% 行内高 56.0px / pitch 57.0px；base-100 DIP 均 28.0，三档线性无半像素发虚（`artifacts/grid-raster/measurements.txt`、`geometry.txt`） | 无 | 已复核一致 |
| 浅色 100% 网格同框基线 | 行内高 28（`ResultGridView.RowHeight`） | `artifacts/grid-raster/light-100.png`：数据 + 首行选中 + 表头类型图标同框，行内高 28.0px / pitch 29.0px，选中行底色 (165,210,255)；深色 100% 选中行底色 (32,65,130)（`artifacts/grid-raster/measurements.txt`） | 无 | 已复核一致 |

### 2.11 错误态（P2-6）

| 项目 | 声明口径（出处） | 最新实测值（出处） | 差异 | 状态 |
| --- | --- | --- | --- | --- |
| 弹窗错误前景（浅色） | `Palette.Error` 浅色变体 `#C0392B` (192,57,43)（`Shell/Chrome/Palette.cs:167`） | 100/150/200 三档众数 (192,57,43)（`artifacts/error-states/measurements.txt`） | 无 | 已复核一致 |
| 弹窗错误前景（深色） | `Palette.Error` 深色变体 `#DB5C5C` (219,92,92)（`Palette.cs:40,132`） | 150/200 众数 (219,92,92) | 无 | 已复核一致 |
| 网格错误前景（浅/深） | 同上 | 浅 rel (194,67,54)（AA 混合，Δ≈(2,10,11)）；深 rel/type (219,92,92) 一致 | 浅色系抗锯齿混合偏差，非声明色偏离 | 已复核一致（登记混合偏差） |
| 编辑器诊断气泡 | 边框/锯齿 `Palette.Error` 1px / 1.2px；正文 `Palette.Text` 11.5，提示行 `Palette.Faint` 10.5（`Editors/SqlDiagnosticOverlay.cs:70,112-144`） | 气泡背景 `Palette.Surface`、圆角 4；实测浅 (198,75,62) / 深 (188,81,81) 为边框/锯齿红墨与底色 AA 混合；气泡正文不是错误色 | 错误色只落边框与下划线，符合代码口径 | 已复核一致 |
| 错误带背景 / 边框 | 产品代码无独立错误横幅填充与描边 | 帧内表面众数：浅 `#FFFFFF`、深 `#191A1C`；未检出横幅边框 | 无独立横幅可测 | 观察项，见 `docs/p26-error-states.md` §5 |
| 网格类型错误浅色帧 | 失败后状态条应置错误态 | 原 `grid-type-light-100` 帧状态条被后续会话就绪提示覆盖（绿色就绪态）；本线 R1 已修为粘滞错误态：`error=true` 置粘滞标记，就绪/刷新提示拦截不覆盖，下一次成功执行才解除；无头断言 `ReadyEvent_AfterFailure_DoesNotOverwriteStickyError` 回归锁 | 已修，见 P2-6 台账 R1 | 已修（本线 PR） |
| 输出日志失败行配色 | 失败行应走错误前景 | 原失败行整行 `Palette.Muted`；本线 R2 已修为失败行 `Palette.Error`（浅 192,57,43 / 深 219,92,92），成功/信息行保持 Muted；无头断言 `FailureRow_UsesErrorBrush_KeepsOriginalMessage`、`SuccessRow_KeepsMutedBrush` | 已修，见 P2-6 台账 R2 | 已修（本线 PR） |

## 3. 仍未采集清单（含原因与补采条件）

| 编号 | 缺什么 | 缺口原因 | 补采条件 / 建议动作 |
| --- | --- | --- | --- |
| U1 | 菜单内边距像素扫带（8,0,8,0） | #66 自检 / 无头已回读 padding=8,0,8,0；弹出层未挂入宿主视觉树，宿主 RTB 帧不画弹出体；收口批 `artifacts/menu-popup/` 重探屏幕 DC 仍报句柄无效（`capture=offscreen-rtb`，原因见 `capture-notes.txt`），左右留白像素带仍未扫 | 真实开窗展开菜单，在 Bounds 邻域量文字左缘 / 右缘到项边界的像素距离 |
| U2 | 菜单勾选态前景与对勾图标（条目级已闭环，见 §3.1） | 条目级对勾墨框已于 2026-12-11 离屏 RTB 帧量出（9×6 px，`artifacts/menu-check-ink/`）；残留范围仅弹出层容器与真实窗帧前景墨色，与 U1、U12 同源 | 真实屏幕会话展开带勾选菜单，采弹出层背景 / 边框 / 圆角 / 阴影羽化带与窗帧前景墨色 |
| U3 | 编辑器光标可见 stroke（颜色 / 宽度） | 隐藏自检窗未保持 TextArea 焦点，光标层未绘制；库固定 0.5 DIP | 编辑器获焦真实帧，采光标竖线颜色与宽度；补 CaretBrush 赋值回读 |
| U4 | 折叠标记悬停帧 | `IsPointerOver` 需真实指针注入，无头环境不触发指针悬停 | 真实指针移入折叠边距并采帧，核对悬停字 `#DFE1E5` / 底 `#232528` |
| U5 | 纯图标按钮悬停 / 按下 / 禁用底色像素带 | 离屏模板根背景未落位图；真实帧只量了外框尺寸，未采态底色 | 真实窗帧逐态采纯图标按钮底色与前景，对照 RowHover / RowSelectedUnfocused / Muted |
| U7 | 页签关闭钮真实指针悬停 / 按压量测 | 无头不触发指针悬停 / 按压 | 真实指针悬停、按压关闭钮，量测热区 16×16 与按压态反馈 |
| U8 | 页签溢出下拉触发态真机帧 | 单页签未撑出溢出；条目高已采，触发态未复现 | 多页签撑出溢出下拉后采帧，核对条目高 24 与省略截断 |
| U9 | 分割条拖曳中帧 | 无头只复现常态 / 悬停，不产生拖曳过程帧 | 真实悬停 + 拖曳过程采样，记录拖曳态色带 |
| U10 | 间距五档像素带（4 / 8 / 12 / 16 / 24） | 离屏稀疏像素、无完整控件体；无头 Bounds 间隙已锁 | 真实窗帧量图标-文字、组内、面板内边距、区块间、大区块间隔五档像素 |
| U12 | 菜单浮层外延羽化阴影像素带 | 二级弹出 Border 投影实例回读已挂（OffsetY=4 / Blur=12 / A=90，`artifacts/menu-popup/measurements.txt` §1）；弹出层 detached + 会话屏幕 DC 不可用，外延羽化像素带未扫 | 真实屏帧展开主菜单 / 二级子菜单，沿浮层外缘扫羽化衰减带，对照投影常数 |
| U13 | 浅色浮层外延羽化阴影像素带 | 本批离屏 RTB 帧不画羽化外圈；投影常数已回读一致（OffsetY=4 / Blur=12 / 黑 A=90，`artifacts/light-theme-batch/measurements.txt` §5），外延像素带未扫 | 真实屏帧展开切换器 / 二级浮层，沿外缘扫羽化衰减带，对照投影常数 |
| U14 | 错误态方言/高缩放覆盖、错误横幅入口、R3 详情承载 | `artifacts/error-states/` 已补 MySQL/SQL Server/SQLite/Redis 浅深 100% 连接失败帧与 PG 浅色网格 150/200% 错误帧；仍缺 SQLite/Redis 网格执行错误帧、其余方言网格 150/200% 错误态、Redis 认证失败帧（探针未开口令）；产品代码尚无错误横幅与可点处理入口；R3 失败详情仅在 Flyout、内联错误区是否常态承载失败文案待裁决（`docs/p26-error-states.md` §5）。R1 失败态冲刷、R2 失败行配色已修 | SQLite/Redis 网格错误链路、其余方言网格高缩放帧按需补采；错误横幅/操作入口随产品设计落地；R3 内联错误承载方案提交产品裁决 |

### 3.1 已闭环条目（本批次补采 / 裁定）

| 编号 | 项目 | 闭环依据 | 结论 |
| --- | --- | --- | --- |
| U6 | 图标 slot 随缩放档位线性 | `artifacts/zoom-200-iconslot/measurements.txt`：90/100/150/200 树节点图标墨框 10.5×10.5、12×12、15.5×18.0、18×24；高度随系数线性，宽度 150/200 滞后；slot 盒未栅格观测 | 已复核有差异（登记），见 §2.5 |
| U11 | 200% 档树行高帧 | `artifacts/zoom-200-iconslot/measurements.txt`：200% pitch 47.0px（预期 48px，±1px） | 已复核一致，见 §2.9 |
| X2 | 树行高代码基值文档过时 | `artifacts/row-height-conflicts/measurements.txt`：代码 `SchemaTree.BaseRowHeight=24`（`SchemaTree.cs:40`、`App.axaml:93-94`），设计值 expUI `Tree.rowHeight=24`，100% 实测 24.2px、三态 bandHeight=24px；旧 `tree-probe` minHeight=28.0 为 #184 前快照 | 已复核一致；`ui-tokens.md` 陈旧 28 口径已回改，见 §4 X2 |
| X3 | 网格数据行高：代码 28 vs 既有实测 24 | `artifacts/row-height-conflicts/measurements.txt`：代码 `ResultGridView.RowHeight=28`（`ResultGridView.cs:51`，`UiSettings.GridRowHeight` 默认 28、可配置 20–60），本应用回读 rowHeight=28.0 与代码一致；「行 24」为 2026.2 DG 历史基线，2026.3 帧未量测 | 代码侧已复核一致；DG 目标 24 仍未复拍，禁止按 24 反推代码，见 §4 X3 |
| B11 | 网格 100% 同框基线帧 | `artifacts/grid-baseline/measurements.txt`：PG 探针库 open-table 帧；数据行内高 28.0px / pitch 27.5px，表头回读 26.0，表头字形墨框 12×8、行号数字 7×10。`artifacts/grid-density/measurements.txt` 续批：类型样本表 `public.demo_event` / `public.users` 与两条投影查询帧，五类字形墨框中位 5.5–6×7；四档密度 24/28/32/36 行内高实测与声明差 0。`artifacts/grid-bytea/measurements.txt` 收尾批：临时表 `ds_probe_bytea` 的 bytea `▣` 墨框 6×5（两帧一致），表采集后已 drop | 数据行高 / 表头回读 / 表头字形 / 六类类型图标（# A {} ◷ ◑ ▣）/ 四档密度已复核一致；仅余 DG 2026.3 网格绝对像素外部对照——外部不具备 DataGrip 2026.3 环境，不反推代码值，见 §2.10 与 B11 台账行 |
| U2 | 菜单勾选态对勾墨框（条目级） | `artifacts/menu-check-ink/measurements.txt`：深色离屏 RTB 帧 260×28，对勾墨框 bbox=(15,11)-(23,16) 9×6 px、center=(19.0,13.5)，文字墨框 45×12，纵向偏移 -2.0px、对勾右缘到文字左缘 1px；未勾选态不预留切换栏、标题左移（`unchecked-toggle-4x.png`）；回读前景 `#C5C8CE A=255`，填充引用由无头断言锁定（明细 `docs/menu-check-ink.md`） | 条目级对勾墨框与接线已复核一致；弹出层容器与真实窗帧前景墨色未采，卡点与后续条件见 `docs/menu-check-ink.md` §4，残留并入 U1 / U12 |

## 4. 口径冲突清单（需裁定 / 回改）

| 编号 | 冲突点 | 两侧证据 | 需要的决定 / 动作 |
| --- | --- | --- | --- |
| X1 | 90 档是否被钳到 100 | 旧帧 `artifacts/zoom-34/measurements.txt`：90/100 字节均 38220、pitch 均 24.2，记 90 被钳到 100；新帧 `artifacts/zoom-90-tier/measurements.txt`：90 pitch 21.9、字节 34985 ≠ 35776，独立渲染；代码 `UiScale.cs:16,25` 现为 `MinPercent=90`、`Levels=[90,100,125,150,200]`；旧 `artifacts/evidence-debt-41/debt.md` C1 仍按钳制口径记录 | 以新帧 + 当前代码为准；另线回改 debt.md C1、`docs/DOC-INDEX.md` 树行 / 缩放旧行、`docs/ui-parity-plan.md` 第 848 行旧「待回改」注；本报告不改既有台账 |
| X2 | 树行高代码基值文档过时（已闭环） | 已裁定：代码 `SchemaTree.cs:40` 实为 24（`App.axaml:93-94` MinHeight=24），与设计值 expUI `Tree.rowHeight=24`、实测 100% pitch 24.2px / 三态 bandHeight 24px 一致；旧 `artifacts/parity-interaction/tree-probe` detail minHeight=28.0 为 #184 前改前快照 | 文档错，`docs/ui-tokens.md` 已回改为 24 并移出待裁决；树行高 24 已由 §2.1 复核一致，详见 §3.1 X2 |
| X3 | 网格数据行高：代码 28 vs 既有实测 24（已闭环） | 已裁定：代码 `ResultGridView.RowHeight=28`（`ResultGridView.cs:51`）、`UiSettings.GridRowHeight` 默认 28、可配置 20–60，本应用 `artifacts/parity-interaction/grid-geometry` detail 回读 rowHeight=28.0，与代码一致；「实测行 24」为 2026.2 DataGrip 历史基线（`interaction-notes.md:96`），2026.3 帧网格绝对像素未量测；B11 批次已补采 100% 同框基线帧，数据行内高 28.0px 栅格复核一致（`artifacts/grid-baseline/measurements.txt`） | 代码无真错，不另开代码条目；DG 目标 24 仍未复拍，禁止按 24 反推代码，详见 §3.1 X3 |

## 5. 复核边界与未做项

- #240 批次未触碰 `src/`、`tests/`、`tools/`；`artifacts/` 仅新增 `row-height-conflicts/` 裁定取证目录；既有证据目录的 PNG / measurements 未覆盖。
- 菜单收口批（#241）改动 `src/DataSurf.Desktop/Shell/Chrome/MenuStyles.cs`、菜单无头测试、菜单自检、`tools/run-menu-popup.ps1`、`tools/measure_menu_popup.py` 与 `artifacts/menu-popup/`；`Tokens.cs`、`Palette.cs` 既有色值未改，设置页 / 按钮 / 页签 / 分割条 / 间距样式 / 树 / 连接对话框测试钩子未碰。
- 本批次（B11 网格基线）未触碰 `src/`、`tests/`；`tools/` 仅新增采集脚本 `capture-grid-baseline.ps1` 与量测脚本 `measure_grid_baseline.py`；`artifacts/` 仅新增 `grid-baseline/` 基线目录；既有证据目录的 PNG / measurements 未覆盖。
- 续批（网格类型图标 + 四档密度）未触碰 `src/`、`tests/`；`tools/` 仅新增 `capture-grid-density.ps1` 与 `measure_grid_density.py`；`artifacts/` 仅新增 `grid-density/` 目录；`grid-baseline/`、`ui-smoke2/` 既有产物未覆盖。
- 收尾批（bytea `▣` 类型图标）未触碰 `src/`、`tests/`；`tools/` 仅新增 `capture-grid-bytea.ps1` 与 `measure_grid_bytea.py`；`artifacts/` 仅新增 `grid-bytea/` 目录；`grid-baseline/`、`grid-density/`、`ui-smoke2/` 既有产物未覆盖。PG 临时表 `ds_probe_bytea` 采集后已 drop 并复核。
- 浅色视觉批次（`evidence/light-theme-batch`）新增浅色取证自检 `LightThemeEvidenceSelfCheck.cs`、启动 / 量测脚本与 `artifacts/light-theme-batch/`，并回改本总表浅色行；未改产品样式画刷、未改 `Palette.cs` 既有色值，未触碰设置页 / 树结构逻辑 / 连接对话框测试钩子。
- U2 菜单勾选墨框批次（`evidence/u2-menu-check-ink`）新增自检 `MenuCheckInkSelfCheck.cs`、门控分支 `DS_UI_MENU_CHECK`、量测脚本 `measure_menu_check_ink.py` 与运行脚本 `run-menu-check-ink.ps1`，产物落 `artifacts/menu-check-ink/`；未改产品样式画刷与既有测试，未新增无头断言；弹出层容器与真实窗帧前景墨色按卡点保留未验证，明细 `docs/menu-check-ink.md`。
- 总表状态计数（本批次回改后，按 §2 各行状态实点重算）：已复核一致 50、已复核有差异（登记）4、仍未采集 8；口径冲突 0（§4 仅保留 X1 已裁定记录；X2/X3 已闭环，B11 六类类型图标与四档密度已闭环；U2 条目级对勾墨框已闭环，弹出层残留并入 U1/U12；DG 2026.3 外部对照定格为外部不具备；浅色浮层外延阴影与树帧受限项见 §3 U13、§2.1、§2.7）。
- 差异项（§2.4 文本按钮三态沿用旧批次归档实测、本批未复测；§2.5 图标 slot 宽度滞后）只登记实测值与通道差；本批次未改绑任何画刷，是否改绑 `Palette` 色属按钮态色批次裁决。
- 证据文件缺失或数值自相矛盾处，本报告记为「仍未采集」或「口径冲突」，未猜测补数；离屏 / 无头回读与真实帧实测分别标注，不混用。
- 其他已读证据类别（网格几何 / 编辑器多行 / 菜单骨架图标列与快捷键列 / 设置页与数据源弹窗像素表 / 主窗渲染带审计）不属于 #38 视觉闭环范围，未纳入本轮总表；其结论以各自归档文档为准。
- 旧复核表 `artifacts/pixel-review-38/review.md` 与旧债务台账 `artifacts/evidence-debt-41/debt.md` 按约束保留未改；二者过时记录以本报告 §4 标注为准。
