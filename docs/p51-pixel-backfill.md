# P2-1 §5 实测像素表 DataSurf 侧回填（无头回读）

本批一条 PR 回填 `docs/ui-parity-plan.md` §5 实测像素表的 **DataSurf 侧**基线值：真实构造数据源弹窗 / 新建向导，Measure/Arrange 后回读 `Bounds` / `FontSize` / `MinWidth` 等真实几何，并把可在无头读到的项锁成无头断言。DG 侧因本机不具备 DataGrip 桌面与输入注入通道，统一标注「未采」，不伪造对照值。

## 1. 背景与范围

- 长期挂账：§5 主表 4 行、§5.2 七测点、§5.3 十三测点的 DataSurf 侧长期只引自 §6.8 代码属性基线，无头回读实测缺失；DG 侧受环境限制未采。
- 本批只回填 DataSurf 自己的基线，不反推 DG、不实现新功能；测不到的项如实标「不可测 + 原因 + 建议采法」。
- 第一批新增无头测试类 `ParityMeasureHeadlessTests`（`tests/DataSurf.Ui.Headless.Tests/`），9 条弹窗 / 向导真读几何断言；2026-12-14 三批回填补 1 条外壳几何断言（内含主工具条 / 页签条 / 状态栏高与状态栏字号 4 项回读，§3.4、§6）。

## 2. 度量口径

- **单位**：无头会话按 96 DPI 渲染，1 逻辑 DIP = 1 渲染 px；下表几何值均为 **DIP（base-100 缩放）**，帧像素另注 px。DIP 与 px 在 100% 档数值相等，跨缩放档不可直接比。
- **缩放档**：无头默认 100%，未注入 `ZoomPercent`；外壳与对话框字号固定（缩放作用域限网格 + 结构树，见 `docs/zoom-percent-wiring.md`）。
- **主题**：无头挂 `FluentTheme` 默认态；下表不含浅色 / 深色主题分列色值，主题分列对照仍待 DG 帧。
- **数据根隔离**：测试经 `HeadlessFixture` 把偏好根指向临时目录（`UiSettings.TestAppDataRootOverride`），不读本机真实 `%APPDATA%\DataSurf\ui.json`；本批未改名、未移动、未覆盖真实偏好文件。
- **来源优先级**：①无头会话真实控件 Bounds 回读（首选，可复现）；②既有证据帧 `artifacts/**` 交叉校验；两者不一致时并列记录并标差异，不二选一掩盖。
- **断言口径**：几何来自 Measure/Arrange 后的 `Bounds`，不只读控件声明值；容差 0.5 DIP。

## 3. 逐项实测表（DataSurf 侧）

### 3.1 数据源弹窗（`ConnectDialog`）

| §5 测点 | 无头实测（DIP） | 单位 | 来源断言 / 接缝 | 帧交叉校验 |
| --- | --- | --- | --- | --- |
| 分页条按钮高度 | 32.0 | DIP | `PagerButtons_RealLayout_HeightIsThirtyTwo`（`NavForTest.ButtonsForTest[*].Bounds.Height`） | 无弹窗分页条既有帧；纠正 §6.8 旧记 MinHeight 38，见 §7 |
| 分页条图标尺寸 | 16 × 16 | DIP | `PagerIcons_RealLayout_Are16By16`（`NavForTest.IconForTest(i).Bounds`） | 全仓图标统一 16px，见 `IconSizeHeadlessTests` |
| 分页条图标-文字间距 | 8.0 | DIP | `PagerIconToLabel_RealLayout_GapIsEight`（`Label.Left - Icon.Right`） | 与 `PageTabStrip` 图标-文字 `Spacing = 8` 一致 |
| 分页条标签字号 | 12 | 字号 | `PagerLabel_FontSizeIsTwelve`（`LabelForTest(i).FontSize`） | 与 `PageTabStrip` 标签 `FontSize = 12` 一致 |
| 左栏工具栏按钮高度 | 28.0 | DIP | `RailToolButtons_RealLayout_HeightIsTwentyEight`（`RailToolButtonsForTest[*].Bounds.Height`） | `artifacts/button-spec-29/button-spec.detail.txt`：纯图标按钮 28×28、toolbar 图标 28×28，一致 |
| 左栏工具栏按钮宽度 / 最小宽 | 32.0 / MinWidth 32 | DIP | 探查回读 `Bounds.Width` / `MinWidth`（`RailToolButtonsForTest`） | button-spec 帧 toolbar 行 32 高，一致 |
| 左栏工具栏按钮间距 | 4.0 | DIP | `RailToolButtons_RealLayout_GapIsFour`（相邻按钮 `Right→Left` 差值） | 纠正 §6.8 旧记 Spacing 6，见 §7 |
| 列表行品牌图标尺寸 | 16 × 16 | DIP | `DraftRowBrandIcon_RealLayout_Are16By16`（行内 `Shapes.Path` Bounds） | 品牌图标走 `ProviderBrand.View(…, 16)` |
| 列表行名称字号 | 13 | 字号 | 既有 `DraftRows_AreSingleLine_…`（名称 `FontSize = 13`，本批不重复断言） | 同左 |
| 弹窗底部主按钮高度 | 28.0 | DIP | 既有 `Footer_HasSingleSeparator_…ButtonBarHeight28`（`FooterButtonsForTest[*].Bounds.Height`） | `artifacts/button-28-minwidth/geometry.txt`：文本按钮 72×28、minHeight 28，一致 |
| 弹窗标签列宽 | 88 | DIP | 既有 `LabelColumn_MinWidth88_Gap15`（标签 `MinWidth = 88`） | 标签-字段间距 ≥15 DIP（同条断言） |
| 列表行高 | ≥ 24.0（`ListRowHeight = 25`） | DIP | 既有 `DraftRows_…`（`Bounds.Height ≥ 24`） | 树行高代码侧 PASS 见 §5.2 |

### 3.2 新建数据源向导（`NewDataSourceWizard`）

| §5 测点 | 无头实测（DIP） | 单位 | 来源断言 / 接缝 | 帧交叉校验 |
| --- | --- | --- | --- | --- |
| 向导行品牌图标尺寸 | 16 × 16 | DIP | `WizardBrandIcon_RealLayout_Is16By16`（行内 `Shapes.Path` Bounds） | 品牌图标走 `ProviderBrand.View(…, 16)` |
| 向导行名称字号 | 13 | 字号 | 探查回读首块 `TextBlock.FontSize = 13`（未单列断言） | 与向导 `TextBlock FontSize = 13` 一致 |
| 底部「取消」按钮最小宽 | 88 | DIP | `WizardFooterButtons_MinWidths_AreEightyEightAndNinetySix`（`MinWidth`） | 向导 `cancelButton MinWidth = 88` |
| 底部「继续」按钮最小宽 | 96 | DIP | 同上（`MinWidth`） | 向导 `continueButton MinWidth = 96` |
| 向导底部按钮高度 | 29.0 | DIP | 探查回读 `Bounds.Height`（主题默认，未显式设高；未收紧断言） | 与弹窗 footer 显式 28 并列，差异见 §4 |

### 3.3 既有测试已锁、本批不重复的项

- 间距五档 4 / 8 / 12 / 16 / 24：`SpacingHeadlessTests`（token 常量 + 真实布局间隙）。
- 全仓图标统一 16px、无 14 / 15 站点：`IconSizeHeadlessTests`。
- 弹窗标签列宽 88、标签-字段间距 ≥15、列表行高 ≥24、名称字号 13、底部按钮高 28：`ConnectDialogLayoutHeadlessTests`。

### 3.4 外壳主窗（`ShellWindow`，2026-12-14 三批回填）

| §5 测点 | 无头实测（DIP） | 单位 | 来源断言 / 接缝 | 帧交叉校验 |
| --- | --- | --- | --- | --- |
| 主工具条高度 | 35.0（内条 Height 34 + 1px 底边） | DIP | `ShellChrome_Measure_RealLayout`（`MainToolbarBorderForTest.Bounds.Height`，`ShellWindow.Layout.cs:90`） | `artifacts/ui-console-finish/final-shell.png` 主窗框架帧 |
| 文档页签条高度 | 29.0（条目 MinHeight 28 + 1px 底边） | DIP | 同上（`DocumentTabsForTest.Bounds.Height`） | 同上 |
| 状态栏高度 | 25.0 | DIP | 同上（`StatusBarBorderForTest.Bounds.Height`，`ShellWindow.Layout.cs:507`） | 同上 |
| 状态栏文案字号 | 12.0 | 字号 | 同上（`StatusTextBlockForTest.FontSize`） | 同上 |

## 4. 与证据帧交叉校验及差异

**一致项**

- 左栏工具栏按钮高 28.0：`artifacts/button-spec-29/button-spec.detail.txt` 记纯图标按钮 28×28、toolbar 图标 28×28；无头回读 28.0，无冲突。
- 弹窗底部主按钮高 28.0：`artifacts/button-28-minwidth/geometry.txt` 记文本按钮 bounds 72×28、minHeight 28；无头回读 28.0，无冲突。
- 图标 16×16：与 button-spec / 既有图标套件帧一致。

**并列登记的差异项（不二选一）**

| 项 | 无头回读 | 既有帧 / 旧文档 | 说明 |
| --- | --- | --- | --- |
| 向导底部按钮高度 | 29.0 DIP（无头） | 弹窗 footer 显式 minHeight 28（帧与既有断言） | 向导 footer 按钮未显式设高，走主题默认渲染得 29；与弹窗 footer 的 28 差 1 DIP，属主题默认高度差，不在本批改代码；待真实开窗帧复核。 |
| 分页条按钮高度 | 32.0 DIP（无头） | §6.8 旧记 MinHeight 38 | 现行 `PageTabStrip.cs` 已为 MinHeight 32，无头实测 32.0；旧文档值过时，见 §7。 |
| 左栏工具栏按钮高度 | 28.0 DIP（无头） | §6.8 旧记 26 | 现行 `ConnectDialog.List.cs` 已为 Height 28，无头实测 28.0；旧文档值过时，见 §7。 |
| 左栏工具栏按钮间距 | 4.0 DIP（无头） | §6.8 旧记 6 | 现行 `ConnectDialog.List.cs` 工具栏 `Spacing = 4`，无头实测 4.0；旧文档值过时，见 §7。 |

## 5. 不可测项与建议采法

下列项在无头环境未直测，原因与建议采法登记如下；本批不拿声明值冒充实测像素。

| 测点 | 无头状态 | 原因 | 建议采法 |
| --- | --- | --- | --- |
| 弹窗外边距 / 头部内边距 | 未直测 | 窗口 Margin / Padding 声明值，需窗与子控件 `TranslatePoint` 双向定位，无头接缝未暴露 | 真实开窗离屏 RTB 帧，按子控件相对窗原点量测内缩 |
| 分组标题到内容间距 | 未直测 | Section Spacing 声明值；标题与内容块未在测试接缝暴露引用 | 开窗帧量测标题块底缘到内容块顶缘 |
| 标签到输入框间距（表单堆叠行） | 未直测 | Row Spacing 声明值；堆叠行标签 / 字段上下排布，未在无头拆行回读 | 开窗帧逐行量测标签底缘到字段顶缘 |
| 输入框到浏览按钮间距 | 未直测 | 浏览按钮 Padding / 字段右距声明值 | 开窗帧量测字段右缘到按钮左缘 |
| 列表项内边距 | 未直测 | 行 Margin 声明值；行内子控件相对行 Bounds 内缩未逐边回读 | 开窗帧量测行内图标 / 文字相对行边距 |
| 表头到首行 | 不可测（弹窗列表无表头） | 数据源弹窗列表无表头结构；§6.8 未单列 | 待网格 / 列表结构代码侧回读，弹窗侧不适用 |
| 卡片内边距 / 卡片行距 / 卡片间距 | 未直测（声明值已核对现行代码） | 卡片 Border Padding 16,16、卡片内 / 页内 panel Spacing 12、行容器 Padding 0,4 为声明值；现有钩子未暴露卡片祖先 Border 的 Bounds，未逐边回读 | 开窗帧量测卡片内边距与卡片垂直间距；补无头卡片接缝后复测 |
| 设置窗标签列宽 / 标签-提示间距 | 未直测（声明值已核对现行代码） | 标签列 Width 176、标签-提示 Spacing 4、字段列 Spacing 12 为声明值；标签 TextBlock 接缝未暴露 | 开窗帧量测标签列宽与标签-提示间距 |
| 锁定徽标内边距 | 未直测（声明值已核对现行代码） | 徽标 Border Padding 8,4 为声明值，接缝未暴露 | 开窗帧量测徽标文字相对徽标边距 |
| 向导行图标-文字间距 | 未直测 | 行内为「图标 + 竖排文字 StackPanel」嵌套容器，无头两子块左缘不直接相邻，相减不可靠 | 开窗帧量测图标右缘到文字块左缘；现行声明值 Spacing 10 |
| 主窗工具条 / 页签条 / 状态栏高、状态栏字号 | 已直测（2026-12-14 三批回填） | 主工具条 35.0 DIP、页签条 29.0 DIP、状态栏 25.0 DIP、状态栏字号 12.0 由 `ShellChrome_Measure_RealLayout` 无头回读（§3.4） | 主窗开窗帧分主题复核；树行高、图标尺寸沿用 §5.2 既有结论 |
| 主窗背景色、分隔线 light 态 | 未直测 | 主题分列色值，需 DG 同框实拍；本机无 DG | 待 DG 主桌面按主题分列采集物理像素 |
| DG 侧全部测点 | 未采 | 本机无 DataGrip 桌面与输入注入通道（SendInput / PostMessage / UIA 均不可用），仅 `PrintWindow` 可截主窗 | 待具备 DG 主桌面环境后按 §5.1 口径采集物理像素，主题分列后再直比 |

## 6. 本批新增无头断言清单

测试类：`tests/DataSurf.Ui.Headless.Tests/ParityMeasureHeadlessTests.cs`

1. `PagerButtons_RealLayout_HeightIsThirtyTwo` — 分页按钮高 ≈32 DIP。
2. `PagerIcons_RealLayout_Are16By16` — 分页图标 16×16 DIP。
3. `PagerIconToLabel_RealLayout_GapIsEight` — 分页图标-文字间距 ≈8 DIP。
4. `PagerLabel_FontSizeIsTwelve` — 分页标签字号 12。
5. `RailToolButtons_RealLayout_HeightIsTwentyEight` — 左栏工具栏按钮高 ≈28 DIP。
6. `RailToolButtons_RealLayout_GapIsFour` — 左栏工具栏按钮间距 ≈4 DIP。
7. `DraftRowBrandIcon_RealLayout_Are16By16` — 列表行品牌图标 16×16 DIP。
8. `WizardBrandIcon_RealLayout_Is16By16` — 向导行品牌图标 16×16 DIP。
9. `WizardFooterButtons_MinWidths_AreEightyEightAndNinetySix` — 取消 MinWidth 88、继续 MinWidth 96。
10. `ShellChrome_Measure_RealLayout` — 主工具条 Border 高 ≈35 DIP、文档页签条 ≈29 DIP、状态栏 ≈25 DIP、状态栏字号 12；回读报告 `artifacts/ui-parity-measure/shell-chrome-measure.json`。

## 7. §6.8 旧值与现行实现 / 实测差异登记

回填 §5 表以现行代码与无头实测为准；以下 §6.8 旧记录与现状不一致，本批登记待台账后续统一回改 §6.8，不在本批改产品代码。

| 测点 | §6.8 旧记 | 现行代码 / 无头实测 | 落点 |
| --- | --- | --- | --- |
| 分页条 ToggleButton 高度 | MinHeight 38 | MinHeight 32；实测 32.0 DIP | `src/DataSurf.Desktop/Connections/Profiles/PageTabStrip.cs:43` |
| 左栏操作按钮高度 | 26 | Height 28；实测 28.0 DIP | `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.List.cs:152` |
| 左栏工具栏按钮间距 | 6 | Spacing 4；实测 4.0 DIP | `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.List.cs:84` |
| 设置窗导航项高度 | MinHeight 30 | MinHeight 32（本批未补无头断言） | `src/DataSurf.Desktop/Shell/Settings/SettingsWindow.Tree.cs:80` |
| 设置窗导航图标-文字间距 | 10 | Spacing 8（本批未补无头断言） | `src/DataSurf.Desktop/Shell/Settings/SettingsWindow.Tree.cs:62` |
| 设置窗卡片 Padding / 行距 / 卡片间距 | 14,12；Spacing 10；间距 14 | Padding 16,16；卡片内 / 页内 panel Spacing 12；行容器 Padding 0,4（声明值未直测） | `src/DataSurf.Desktop/Shell/Settings/SettingsWindowHost.cs:177,197,204,277` |
| 设置窗标签列宽 / 标签-提示间距 | 170 / Spacing 3 | Width 176 / Spacing 4；字段列 Spacing 12（声明值未直测） | `src/DataSurf.Desktop/Shell/Settings/SettingsWindowHost.cs:229-233,253-258` |
| 锁定徽标内边距 | 6,1 | Padding 8,4（声明值未直测） | `src/DataSurf.Desktop/Shell/Settings/SettingsWindowHost.cs:355` |

## 8. DG 侧未采说明

本机执行环境未安装 DataGrip 桌面，子代理角色无输入注入通道（SendInput / PostMessage 不触发弹窗，UIA 子树为空）；`artifacts/datagrip-ref/` 既有帧为 2026-12-07 受限会话截取，截图像素为虚拟坐标，物理 px 需主桌面按真实 DPI 换算。本批 §5 表 DG 列统一标注「外部对照缺（本机无 DG）」，待具备 DG 主桌面环境后按 §5.1 口径补采；主题分列前不做跨主题直比。
