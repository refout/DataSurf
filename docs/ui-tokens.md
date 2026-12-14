# 界面 token 与密度规则

界面的所有像素值都从这一页出。改界面之前先看这里，不要在控件里直接写数字——`Tokens.cs` 就是这条规则的落点。

## 三层结构

1. **原语（Palette.cs）**：只有颜色和字体族。数值来自 craft-anything 抓的 DataGrip 2026.2 真窗口，按区域取众数，不是估的。
2. **尺度（Tokens.cs）**：字号、间距、控件高度、圆角、图标、网格行高。
3. **组件（App.axaml + 各控件）**：只做组合，不引入新数值。

这三层的意义在于：换主题只动第一层，改密度只动第二层，动一个控件不会带歪一片。

## 原语

| 名 | 值 | 用在哪 |
| --- | --- | --- |
| Background / Surface | `#191A1C` | 内容区、编辑器、结果区、结构树 |
| SurfaceAlt | `#1E1F23` | 结果表头、下拉浮层 |
| Toolbar | `#26282C` | 顶栏、状态栏 |
| Border | `#2F3136` | 分隔线、面板边 |
| BorderSoft | `#26282C` | 极淡分割 |
| Text | `#C5C8CE` | 正文 |
| Muted | `#8C9099` | 次要信息、图标默认色 |
| Faint | `#6B6F76` | 面包屑、行号 |
| Accent | `#3574F0` | 主按钮、焦点边 |
| AccentSoft | `#233558` | 选中页签、树选中 |
| AccentEdge | `#2D4981` | 页签顶边 |
| GutterBackground | dark `#26282D` / light `#ECEEF1` | 编辑器行号栏（gutter）底色，与正文分栏可辨 |
| CurrentLineBackground | dark `#272930` / light `#EBF0F6` | 编辑器当前行高亮底色（独立高亮色，不复用 SurfaceAlt） |
| IndentGuide | dark `#33363C` / light `#DDE1E6` | 编辑器缩进参考线 |

代码着色另有一组（Code / Keyword / String / Number / Comment / Identifier），也是从同一张截图取的近似值。

## 尺度

| 类别 | 允许值 | 说明 |
| --- | --- | --- |
| 字号 | 11 / 12 / 13 | 11 辅助、12 次要、13 正文与编辑器 |
| 间距 | 4 / 8 / 12 / 16 / 24 | 图标-文字 4、组内元素 8、面板内边距 12、区块之间 16、大区块 24（`Tokens.BlockGap`）；出现 2 / 6 / 5 / 7 / 9 / 10 说明在凭手感调 |
| 控件高度 | 24 / 26 / 28 / 32 | 24 小按钮 / 左栏标题行 / 工具条内嵌控件（`Tokens.ToolbarControlHeight`）、26 标准控件、28 页签 / 图标按钮（`Tokens.TabHeight` / `Tokens.ButtonIconSquare`）、32 编辑器与表数据页工具条整行（`Tokens.ToolbarRowHeight`） |
| 结构高度 | 41 / 24 | 顶栏 41、状态栏 24 |
| 圆角 | 3 / 4 | 3 是默认，4 只给品牌方块 |
| 图标 | 16 | 统一 16×16（`Tokens.IconSize`），在 24px 行高 / 28px 按钮内居中；页签关闭钮等小槽位按 #31 口径另定 |
| 页签关闭钮热区 | 16×16 | 点击区域不小于 16×16（`Tokens.TabCloseHotSize`），视觉图标 12px 居中（`Tokens.TabCloseIconSize`） |
| 页签最大宽度 | 168 | 单页签标题超出后省略截断（`Tokens.TabMaxWidth`，`TextTrimming.CharacterEllipsis`）；放不下的页签收进右侧溢出下拉 |
| 结果网格 | 表头 26 / 行号栏 44（本应用无头回读一致）；数据行 28（100% 同框基线帧行内高 28.0px 复核一致）；数据行 24 为 2026.2 DataGrip 历史基线，2026.3 帧未复拍 | 表头 / 行号栏有本应用回读 26.0 / 44.0；数据行 28 已由 `artifacts/grid-baseline/measurements.txt` 栅格复核；DG 目标 24 仍待含类型列样本帧对照，不按 24 反推代码 |
| 编辑器边栏 | 书签槽 10 / 折叠槽 13；gutter 总宽 43（区间 36–44） | `Tokens.EditorBookmarkMarginWidth` / `EditorFoldingMarginWidth`；折叠槽由字号等比改为固定槽位 |

## 为什么是这些数

- DataGrip 这台机器上没覆盖字体（`options\editor-font.xml` 只有版本号），界面和编辑器都是默认 13 号，所以正文用 13，不是 12。
- 它的复选框是 15 见方、3 圆角；Fluent 默认 20 见方，放进 26 高的工具条里会压过图标，必须整块换模板。
- 顶栏 41、页签 28、状态栏 24；结构树行高代码 24、100% 实测 24.2px（±1px 内）。结果网格表头 26、行号栏 44 有本应用无头回读；数据行 28 已由 100% 同框基线帧栅格复核，数据行 24 为未复拍的历史 DataGrip 基线。
- 字号与高度是一套比例：13 号字配 26 高控件、24 高表格行，看着不挤也不散。单独改一个会立刻显得失衡。

## 设计值（2026-12-08，来自主题/图标资源）

本节数值来自本机 DataGrip 安装目录 `C:\Users\xizxi\AppData\Local\Programs\DataGrip`，用 python `zipfile` 扫描 jar 内 `*.theme.json`、`*.svg` 与 `misc/registry.properties`，未安装新工具。

**等级口径**：

- `设计值`：主题/资源文件里声明的默认口径，不等于本项目渲染实测值；实际渲染还受字体度量、DPI、布局取整影响。
- `实拍`：已归档截图做程序化像素量测得到的值。两类分列并存，设计值**不覆盖**上面「尺度」「为什么是这些数」里的现有实测行。
- 设计值落地前须以实拍复核；与代码基值冲突时先进下方「待裁决清单」，本轮不改 `UiScale` / `RowHeight` / `ColumnHeaderHeight` 等基值。

### 主题 JSON / 注册项设计值

| 口径 | 设计值 | 来源 jar | 资源路径 | 键名 | 等级 |
| --- | --- | --- | --- | --- | --- |
| 结构树 / 列表行高（expUI 深色/浅色） | 24 px | `intellij.platform.resources.jar` | `themes/expUI/expUI_dark.theme.json`、`themes/expUI/expUI_light.theme.json` | `ui.Tree.rowHeight`、`ui.List.rowHeight` | 设计值 |
| 结构树 / 列表行高（Darcula 旧主题） | 20 px（compact 22） | `intellij.platform.resources.jar` | `themes/darcula.theme.json` | `ui.List.rowHeight`、`ui.List.rowHeight.compact` | 设计值 |
| 按钮 / 输入框 / 下拉 / Spinner 最小高度 | 28 px（平台设计最小宽 72 / 49；按钮最小宽 72 已由 `ButtonStyles` 基文本按钮样式强制，复测外框 72 px；接线前短文本按钮实测 45px，见 `evidence-button-minwidth.md` §1） | `intellij.platform.resources.jar` | `themes/expUI/expUI_dark.theme.json`、`themes/expUI/expUI_light.theme.json` | `ui.Button.minimumSize`、`ui.TextField.minimumSize`、`ui.ComboBox.minimumSize`、`ui.Spinner.minimumSize` | 设计值 |
| 复选框 / 单选框图标尺寸 | 24 px | `intellij.platform.resources.jar` | `themes/expUI/expUI_dark.theme.json`、`themes/expUI/expUI_light.theme.json` | `ui.CheckBox.iconSize`、`ui.RadioButton.iconSize` | 设计值 |
| 选项卡高度 | 40 px | `intellij.platform.resources.jar` | `themes/expUI/expUI_dark.theme.json`、`themes/expUI/expUI_light.theme.json` | `ui.TabbedPane.tabHeight` | 设计值 |
| 工具窗标题按钮首选尺寸 | 40×40（compact 40×30） | `intellij.platform.resources.jar` | `themes/expUI/expUI_dark.theme.json`、`themes/expUI/expUI_light.theme.json` | `ui.TitlePane.Button.preferredSize` | 设计值 |
| 主工具条图标内边距 | 5,5,5,5 | `intellij.platform.resources.jar` | `themes/expUI/expUI_dark.theme.json`、`themes/expUI/expUI_light.theme.json` | `ui.MainToolbar.Icon.insets` | 设计值 |
| 编辑器页签下划线高度 | 4 px | `intellij.platform.resources.jar` | `themes/expUI/expUI_dark.theme.json`、`themes/expUI/expUI_light.theme.json` | `ui.EditorTabs.underlineHeight` | 设计值 |
| 项目图标尺寸 | 20 px | `util-8.jar` | `misc/registry.properties` | `ide.project.icon.size` | 设计值 |
| 编辑器规范化行距 | 18.0 | `util-8.jar` | `misc/registry.properties` | `ide.new.ui.editor.normalized.line.height` | 设计值 |
| 低于 100% 缩放是否只缩字号 | 否，图标一起缩 | `util-8.jar` | `misc/registry.properties` | `ide.scale.below.100.only.fonts=false` | 设计值（行为口径） |

### 图标 SVG 画布设计值

扫描 1464 个 jar 内 5602 个 SVG；`viewBox` 与 `width`/`height` 属性一致，矢量图标可等比缩放。

| 用途目录 | 主流画布 | 来源 | 等级 |
| --- | --- | --- | --- |
| 节点 / 文件类型 / 操作 / 通用（`expui/nodes`、`nodes`、`expui/fileTypes`、`fileTypes`、`expui/actions`、`actions`、`expui/general`、`general`） | 16×16 | `intellij.platform.resources.jar` 等 jar 内 SVG | 设计值 |
| 工具窗图标（`expui/toolwindows`、`toolwindows`） | 20×20 与 16×16 并存 | 同上 | 设计值 |
| 少见画布 | 12 / 13 / 14 / 19 / 24 / 28 / 32 / 40 等对应边长，见扫描直方图 | 同上 | 设计值 |

### 已量测实拍结论（仅导航/结构树行距口径，勿当网格行高）

| 缩放档位 | 设置导航树文本行距 | 相对 100% 倍数 | 来源 | 等级 |
| --- | --- | --- | --- | --- |
| 100% | 24.5 px | 1.00 | `artifacts/datagrip-ref/measurements-20261208.md` §1 | 实拍 |
| 150% | 约 39.0 px | 约 1.59 | 同上 | 实拍 |
| 200% | 49.0 px | 2.00 | 同上 | 实拍 |

> 这条行距结论只用于结构树 / 导航树行距口径。数据网格的表头行高、数据行行高、列宽在三档下的绝对像素**未量测**（归档的 `zoom-*.png` 拍到的是缩放设置页，不含数据网格），不得用这三档行距反推网格行高。

### 设计值与当前代码基值差异（待裁决，本轮不改基值）

| 项 | 当前代码基值 | 主题设计值 / 既有实测 | 状态 |
| --- | --- | --- | --- |
| 结构树节点行高 | `SchemaTree.BaseRowHeight = 24`（`SchemaTree.cs:40`；`App.axaml:93-94`） | 设计值 `Tree.rowHeight = 24`（expUI）；Darcula 20 | 已复核一致：100% 实测 24.2px、三态 bandHeight=24px，±1px 内；旧 28 读数为 #184 前快照，已作废 |
| 树标签 / 计数字号 | 13 / 11 | 主题 JSON 无 base fontSize（平台默认口径） | 挂待实拍 |
| 树节点图标 | 16（`Tokens.IconSize`） | SVG 主流画布 16×16；项目图标 20 | 已对齐 16×16（#228 后全仓图标统一 16px，无 14/15 站点）；项目图标 20 另口径 |
| 结果网格数据行高 | `ResultGridView.RowHeight = 28`（`ResultGridView.cs:51`；`UiSettings.GridRowHeight` 默认 28，可配置 20–60） | 无头回读 rowHeight=28.0（grid-geometry detail）；100% 同框基线帧行内高中位 28.0px、pitch 27.5px（`artifacts/grid-baseline/measurements.txt`），与代码一致；「行 24」为 2026.2 DG 历史基线，2026.3 帧未量测 | 代码侧已复核一致；DG 目标 24 未复拍，禁止按 24 反推代码 |
| 结果网格表头行高 | `BaseHeaderHeight = 26`（`ResultGridView.cs:56`） | 无头回读 headerHeight=26.0（grid-geometry detail）；栅格观察带 32px 含未界定上下留白，未按 32 记差异（`artifacts/grid-baseline/measurements.txt`） | 回读已复核一致；栅格净高未独立界定 |
| 类型字形 / 排序标记字号 | 类型标记 16（`BaseTypeGlyphFontSize`）、排序槽字形 16（`HeaderIconGlyphFontSize`） | 100% 离屏实测：类型墨迹 10×10、排序箭头 8×12、未排序槽 2×10（`artifacts/header-icon-ink/ink-bbox.md`）；DG 对照 16×14 / 6×11 | 已实测；形状差（字符 vs 图标）转 #57 |
| 结果网格列宽估算 | 7.8 px/字符 + 92 余量 | 资源未声明；实拍未量测 | 挂待实拍 |

### 渲染实测待复拍挂账

- 数据网格表头 / 数据行高、列宽三档绝对像素：待重拍含网格的 `zoom-100/150/200` 同框图。
- 图标边长、排序槽字形尺寸三档值：待复拍。
- 上表「待裁决」项须实拍复核后再改代码基值；在此之前设计值只作参考口径，不进 `Tokens.cs` 与控件。

## 不做什么

- 不暴露可调界面字号：`UiFontSize` 旋钮在现有 token 边界内没有在域落点，已裁定不适用（`docs/ui-font-size-ruling.md`）；网格单元格字号走 `GridFontSize`、编辑器字号走 `EditorFontSize`，外壳与结构树标签固定三档，不另挂全局字号槽。
- 不追求和 DataGrip 1:1：它有右侧文件面板、多页签编辑器，我们不需要。
- 不加装饰性动效：悬停只有一档底色变化，没有阴影、没有渐变。
- 不为单个控件破例：真需要新数值时先在本页加一行，再改 `Tokens.cs`，最后才到组件里用。
