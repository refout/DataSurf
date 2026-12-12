# §6.8 代码属性基线全表复核（p68-baseline-audit）

基线 `ff415f5`（#297 squash merge）。本批把 `docs/ui-parity-plan.md` §6.8「现状像素基线」逐条对照现行源码复核，不抽查；过时值回改文档并加复核脚注，已移除属性保留删除线式历史说明，不删历史信息。本批不改产品代码、不接 CI 阻断，新增轻量守卫脚本 `tools/check-parity-baseline.ps1` 做代码常量与文档值对齐检查。

## 1. 结论摘要

### 1.1 三态计数

§6.8 主表 A/B/C 三段共 **40 个测点**（A 设置窗 15、B 弹窗 21、C 向导 4），逐条判定：

| 判定 | 数量 | 说明 |
| --- | --- | --- |
| 一致 | 10 | 文档登记值与现行源码 / 既有无头断言一致 |
| 过时 | 18 | 整行旧值已失效，现行代码取另值 |
| 部分过时 | 11 | 同行部分子项一致、部分子项过时 |
| 无对应实现 | 1 | 旧属性在现行重构中已移除，替代项已注明 |

### 1.2 裁定一览（§6.8 主表）

| 测点 | 区段 | 判定 | 旧值 → 现行值（要点） |
| --- | --- | --- | --- |
| A1 窗口尺寸 | 设置窗 | 一致 | 920×660 / 最小 760×520 |
| A2 右边距 | 设置窗 | 过时 | Margin 24,18,20,12 → 24,16,24,16 |
| A3 左栏标题边距 | 设置窗 | 过时 | 18,18,12,12 → 16,16,16,8 |
| A4 搜索框高度 / 边距 | 设置窗 | 部分过时 | Height 28 一致；Margin 12,0,12,8 → 16,0,16,8 |
| A5 导航内边距 / 项高 | 设置窗 | 过时 | Padding 8,10 → 8,4；MinHeight 30 → 32；Item Padding 10,0 → 12,8 |
| A6 图标 / 图标-文字间距 | 设置窗 | 部分过时 | 图标 16 一致；间距 10 → 8 |
| A7 页面标题到内容 | 设置窗 | 一致 | pageHost Margin 0,16,0,0 |
| A8 卡片内边距 / 行距 | 设置窗 | 过时 | Padding 14,12 → 16；行距 10 → 12 |
| A9 卡片间距 | 设置窗 | 过时 | 14 → 12 |
| A10 标签列宽 / 间距 | 设置窗 | 部分过时 | 宽 170 → 176；间距 3 → 4；字段 x=180 一致 |
| A11 标签-字段间距 | 设置窗 | 过时 | fieldHost Spacing 8 → 12 |
| A12 行容器竖向 padding | 设置窗 | 过时 | Padding 0,2 → 0,4 |
| A13 底部按钮组 | 设置窗 | 部分过时 | Spacing 8 一致；Margin 0,14,0,0 → 0,16,0,0；MinWidth 88 一致；高度主题默认 → 显式 Height 32 |
| A14 锁定徽标内边距 | 设置窗 | 过时 | Padding 6,1 → 8,4 |
| A15 下拉框宽度 | 设置窗 | 过时 | 190 → 200 |
| B1 窗口尺寸 | 弹窗 | 过时 | 880×640 / 最小 760×520 → 996×639 / 最小 996×639 |
| B2 左栏宽 | 弹窗 | 过时 | 264 → 293（RailWidth 45 + ListPanelWidth 248） |
| B3 头部内边距 / 间距 | 弹窗 | 过时 | 旧头部 Padding 18,12 / Spacing 2 装配已重构；现行头部标题并入页内，topRow Margin 16,12,16,8 |
| B4 分页条按钮 | 弹窗 | 部分过时 | MinHeight 38 → 32；Padding 12,0 / 图标 16 / 图标-文字 8 一致 |
| B5 分页内容外边距 / 间距 | 弹窗 | 过时 | Margin 20,16 → 16（四边）；Spacing 14 → 12 |
| B6 分组标题-内容 | 弹窗 | 一致 | Section Spacing 8 |
| B7 分组内控件间距 | 弹窗 | 过时 | Group Spacing 10 → 8 |
| B8 标签-输入框间距 | 弹窗 | 过时 | Row Spacing 4 → 标签-字段 LabelRightInset 15（无 Row Spacing 4） |
| B9 双列沟槽 | 弹窗 | 部分过时 | 沟槽 12 → Pair 列 `labelWidth,*,Auto,rightWidth`，沟槽靠 LabelRightInset 15，无显式 12 常量 |
| B10 分隔线 | 弹窗 | 部分过时 | Height 1 一致；Margin 0,2 → 0,8 |
| B11 备注文案 | 弹窗 | 一致 | FontSize 11；Margin 0,4,0,0 |
| B12 底部按钮组 | 弹窗 | 部分过时 | 面板 / 行 Spacing 8 一致；Padding 18,10 → 16,12；MinWidth 88 一致；高度主题默认 → 显式 Height 28 |
| B13 测试连接区 | 弹窗 | 过时 | Padding 18,8 → 16,0,16,12；外 Spacing 6 → 行 Spacing 8；结果行 Spacing 4 → 明细面板 6；行 Margin 0,2 无对应 |
| B14 测试结果标签列宽 | 弹窗 | 一致 | 80 |
| B15 左侧操作按钮 | 弹窗 | 过时 | 高 26 / Padding 10,0 / 字号 12 / 间距 6 / Margin 10,8,10,8 → 入口 32、工具按钮 28；Padding 0；间距 4；Margin 8,6,8,6；纯图标无字号 12 |
| B16 列表项内边距 / 项间距 | 弹窗 | 部分过时 | 行 Margin 10,4,10,4 → 24,2,8,2；列表 Spacing 2 无对应；徽标间距 6 → 8；名称-副题 Spacing 1 无副题（单行 name） |
| B17 空状态 Margin | 弹窗 | 过时 | 10,18,10,10 → 12,16,12,8 |
| B18 全选 / 全不选按钮 | 弹窗 | 无对应实现 | 旧按钮（高 26 / Padding 10,0）已移除；工具栏改为刷新 / 展开 / 折叠，BuildToolbarButton 高 28、Padding 6,4、MinWidth 32 |
| B19 schema 复选框 | 弹窗 | 部分过时 | MinHeight 26 无显式实现；FontSize 12 为主题继承默认 |
| B20 浏览按钮 | 弹窗 | 部分过时 | MinHeight 0 → 32；Padding 10,4 → 12,0；输入框右距 6 → 8 |
| B21 列表 / 表单图标尺寸 | 弹窗 | 一致 | 图标 16；provider 品牌 16 |
| C1 窗口尺寸 | 向导 | 一致 | 640×520 / 最小 480×380 |
| C2 头部 Margin / 间距 | 向导 | 一致 | 18,16,18,8；Spacing 2 |
| C3 列表行 Margin / 行内间距 | 向导 | 一致 | 8,6；图标-文字 10；图标 16 |
| C4 底部按钮组 | 向导 | 一致 | Margin 18,8,18,14；Spacing 8；继续 96 / 取消 88 |

## 2. 口径与方法

- **取值来源**：现行源码的常量、控件初始化、样式赋值；行内 `Padding` / `Margin` / `Height` / `MinHeight` / `Spacing` / `Width` / `FontSize` 直接回读。文档旧引用行号普遍漂移（设置窗装配已迁至 `SettingsWindowHost.cs`，弹窗分部文件多次调整），回改时以现行 file:line 为准。
- **三态定义**：
  - `一致`：文档登记值与现行源码取值相同；
  - `过时`：整行旧值已失效，现行代码取另值；
  - `部分过时`：同行多个子属性，部分一致、部分过时；
  - `无对应实现`：旧属性在现行重构中已移除或改名，替代项在处理列注明。
- **共存口径**：§5 已无头实测的项（分页按钮高 32、图标 16、图标-文字 8、标签字号 12、Rail 按钮高 28、间距 4、向导 footer MinWidth 88/96），§6.8 对应行注明「实测见 §5」；声明值与实测值并列，不以声明覆盖实测。
- **不臆造**：主题默认项不写数值；无头不可直测项在 §6.8 标注，待开窗帧复核。

## 3. A 设置窗逐条对照

源码路径前缀 `src/DataSurf.Desktop/Shell/Settings/`。

| 测点 | 属性 | 文档旧值 | 现行值 | 来源 file:line | 判定 | 处理 |
| --- | --- | --- | --- | --- | --- | --- |
| A1 | 窗口尺寸 | 920×660，最小 760×520 | 920×660，最小 760×520 | `SettingsWindow.cs:67-70` | 一致 | 行号旧记 62-65，更新为 67-70 |
| A2 | 右边距 | Margin 24,18,20,12 | Margin 24,16,24,16 | `SettingsWindow.cs:76` | 过时 | 回改；脚注「2026-12-12 复核，原记 24,18,20,12」 |
| A3 | 左栏标题边距 | Margin 18,18,12,12 | Margin 16,16,16,8 | `SettingsWindow.cs:95` | 过时 | 回改；脚注原记 18,18,12,12 |
| A4 | 搜索框高度 / 边距 | Height 28；Margin 12,0,12,8 | Height 28；Margin 16,0,16,8 | `SettingsWindow.cs:99-100` | 部分过时 | Height 保留；Margin 回改 16,0,16,8，脚注原记 12,0,12,8 |
| A5 | 导航内边距 / 项高 | Padding 8,10；MinHeight 30；Item Padding 10,0 | Padding 8,4；MinHeight 32；Item Padding 12,8 | `SettingsWindow.Tree.cs:50,80,81` | 过时 | 回改三项；脚注原记 8,10 / 30 / 10,0 |
| A6 | 图标 / 图标-文字间距 | 图标 16；Spacing 10 | 图标 16；Spacing 8 | `SettingsWindow.Tree.cs:66,62` | 部分过时 | 图标保留；间距回改 8，脚注原记 10 |
| A7 | 页面标题到内容 | pageHost Margin 0,16,0,0 | 0,16,0,0 | `SettingsWindow.cs:117` | 一致 | 行号旧记 110，更新为 117 |
| A8 | 卡片内边距 / 行距 | Padding 14,12；Spacing 10 | Padding 16；Spacing 12 | `SettingsWindowHost.cs:197,177` | 过时 | 回改；脚注原记 14,12 / 10 |
| A9 | 卡片间距 | Spacing 14 | Spacing 12 | `SettingsWindowHost.cs:204` | 过时 | 回改；脚注原记 14 |
| A10 | 标签列宽 / 标签-提示间距 | 宽 170；Spacing 3；字段 x=180 | 宽 176；Spacing 4；字段 x=180 | `SettingsWindowHost.cs:232,231,271` | 部分过时 | 宽 / 间距回改 176 / 4；x=180 保留；脚注原记 170 / 3 |
| A11 | 标签-字段间距 | fieldHost Spacing 8 | Spacing 12 | `SettingsWindowHost.cs:256` | 过时 | 回改；脚注原记 8 |
| A12 | 行容器竖向 padding | Border Padding 0,2 | Padding 0,4 | `SettingsWindowHost.cs:277` | 过时 | 回改；脚注原记 0,2 |
| A13 | 底部按钮组 | Spacing 8；Margin 0,14,0,0；MinWidth 88；高度主题默认 | Spacing 8；Margin 0,16,0,0；MinWidth 88；Height 32 显式 | `SettingsWindow.cs:166,173,180,142-150` | 部分过时 | Spacing / MinWidth 保留；Margin 回改 0,16,0,0；高度由「主题默认」改记显式 32，脚注原记 0,14,0,0 / 主题默认 |
| A14 | 锁定徽标内边距 | Padding 6,1 | Padding 8,4 | `SettingsWindowHost.cs:355` | 过时 | 回改；脚注原记 6,1 |
| A15 | 下拉框宽度 | 190 | 200 | `SettingsWindowHost.cs:151,169` | 过时 | 回改；脚注原记 190 |

## 4. B 弹窗逐条对照

源码路径前缀 `src/DataSurf.Desktop/Connections/Dialog/`。

| 测点 | 属性 | 文档旧值 | 现行值 | 来源 file:line | 判定 | 处理 |
| --- | --- | --- | --- | --- | --- | --- |
| B1 | 窗口尺寸 | 880×640，最小 760×520 | 996×639，最小 996×639 | `ConnectDialog.cs:152-155` | 过时 | 回改；脚注原记 880×640 / 760×520 |
| B2 | 左栏宽 | 264（Grid 列 264,*） | 293（RailWidth 45 + ListPanelWidth 248） | `ConnectDialog.Parity.cs:59,62,64` | 过时 | 回改；脚注原记 264 |
| B3 | 头部内边距 / 标题-副标题间距 | Padding 18,12；Spacing 2 | topRow Margin 16,12,16,8（旧头部装配已重构，标题并入页内） | `ConnectDialog.cs:300`（topRow Margin） | 过时 | 回记现行 topRow Margin 16,12,16,8；旧 Padding 18,12 / Spacing 2 以删除线式保留历史，脚注原记 18,12 / Spacing 2 |
| B4 | 分页条按钮 | MinHeight 38；Padding 12,0；图标 16；图标-文字 8 | MinHeight 32；Padding 12,0；图标 16；图标-文字 8 | `PageTabStrip.cs:43,44,34,48` | 部分过时 | MinHeight 回改 32（实测见 §5）；其余保留；脚注原记 38 |
| B5 | 分页内容外边距 / 页内间距 | Margin 20,16；Spacing 14 | Margin 16（四边）；Spacing 12 | `ConnectDialog.Form.cs:37,38,56,57` | 过时 | 回改；脚注原记 20,16 / 14 |
| B6 | 分组标题-内容 | Section Spacing 8 | Spacing 8 | `ConnectDialog.Form.cs:86` | 一致 | 行号旧记 80，更新为 86 |
| B7 | 分组内控件间距 | Group Spacing 10 | Spacing 8 | `ConnectDialog.Form.cs:120` | 过时 | 回改；脚注原记 10 |
| B8 | 标签-输入框间距 | Row Spacing 4 | 标签-字段 LabelRightInset 15（无 Row Spacing 4） | `ConnectDialog.Parity.cs:44`；`ConnectDialog.Form.cs:136-139` | 过时 | 改记 LabelRightInset 15；脚注原记 Row Spacing 4 |
| B9 | 双列沟槽 | Pair 列宽 `*,12,右列宽`；沟槽 12 | 列 `labelWidth,*,Auto,rightWidth`；沟槽靠 LabelRightInset 15 | `ConnectDialog.Form.cs:138`；`ConnectDialog.Parity.cs:44` | 部分过时 | 沟槽 12 标注「无显式 12 常量」；脚注原记 12 |
| B10 | 分隔线 | Height 1；Margin 0,2 | Height 1；Margin 0,8 | `ConnectDialog.Form.cs:104,106` | 部分过时 | Height 保留；Margin 回改 0,8，脚注原记 0,2 |
| B11 | 备注文案 | FontSize 11；Margin 0,4,0,0 | FontSize 11；Margin 0,4,0,0 | `ConnectDialog.Form.cs:112,115` | 一致 | 行号旧记 109，更新为 112/115 |
| B12 | 底部按钮组 | 面板 Spacing 8；行 Spacing 8；Padding 18,10；MinWidth 88；高度主题默认 | 面板 / 行 Spacing 8；Padding 16,12；MinWidth 88；Height 28 显式 | `ConnectDialog.cs:379`；按钮 Height 28 见 footer 装配 | 部分过时 | Spacing / MinWidth 保留；Padding 回改 16,12；高度改记显式 28；脚注原记 18,10 / 主题默认 |
| B13 | 测试连接区 | Padding 18,8；外 Spacing 6；标题行 8；结果行 4；行 Margin 0,2 | Padding 16,0,16,12；行 Spacing 8；明细面板 Spacing 6；行 Margin 0,2 无对应 | `ConnectDialog.TestConnection.cs:54,46,152` | 过时 | 回改四项；脚注原记 18,8 / 6 / 4 / 0,2 |
| B14 | 测试结果标签列宽 | 80 | 80 | `ConnectDialog.TestConnection.cs:172` | 一致 | 行号旧记 138，更新为 172 |
| B15 | 左侧操作按钮 | 高 26；Padding 10,0；FontSize 12；间距 6；Margin 10,8,10,8 | 入口按钮 32；工具按钮 28；Padding 0；间距 4；Margin 8,6,8,6；纯图标无字号 12 | `ConnectDialog.List.cs:58-65,148-153,84,85` | 过时 | 回改；脚注原记 26 / 10,0 / 12 / 6 / 10,8,10,8 |
| B16 | 列表项内边距 / 项间距 | Row Margin 10,4,10,4；列表 Spacing 2；徽标间距 6；名称-副题 1 | 行 Margin 24,2,8,2；列表无 Spacing 2；徽标间距 8；单行 name 无副题 | `ConnectDialog.List.cs:305,271` | 部分过时 | 行 Margin / 徽标间距回改；列表 Spacing 2 标注无对应；副题标注已移除（单行 name）；脚注原记 10,4,10,4 / 2 / 6 / 1 |
| B17 | 空状态提示 Margin | 10,18,10,10 | 12,16,12,8 | `ConnectDialog.List.cs:112` | 过时 | 回改；脚注原记 10,18,10,10 |
| B18 | 全选 / 全不选按钮 | 高 26；Padding 10,0 | 旧按钮已移除；工具栏改为刷新 / 展开 / 折叠，高 28、Padding 6,4、MinWidth 32 | `ConnectDialog.Schemas.cs:149-151,195-197` | 无对应实现 | 旧按钮标注「已移除（替代：刷新 / 展开 / 折叠工具按钮）」，保留删除线式历史 |
| B19 | schema 复选框 | MinHeight 26；FontSize 12 | 无显式 MinHeight；FontSize 12 为主题继承默认 | `ConnectDialog.Schemas.cs:480-485` | 部分过时 | MinHeight 26 标注无显式实现；字号 12 保留为继承默认；脚注原记 MinHeight 26 |
| B20 | 浏览按钮 | MinHeight 0；Padding 10,4；输入框右距 6 | Height/MinHeight 32；Padding 12,0；输入框右距 8 | `ConnectDialog.Form.cs:337-342,360` | 部分过时 | 三项回改；脚注原记 0 / 10,4 / 6 |
| B21 | 列表 / 表单图标尺寸 | 图标 16；品牌 16 | 图标 16；品牌 16 | `ConnectDialog.List.cs:60,150,286`；`ConnectDialog.cs:184` | 一致 | 保留 |

## 5. C 向导逐条对照

源码 `src/DataSurf.Desktop/Connections/Wizard/NewDataSourceWizard.cs`。

| 测点 | 属性 | 文档旧值 | 现行值 | 来源 file:line | 判定 | 处理 |
| --- | --- | --- | --- | --- | --- | --- |
| C1 | 窗口尺寸 | 640×520，最小 480×380 | 640×520，最小 480×380 | `NewDataSourceWizard.cs:34-37` | 一致 | 保留 |
| C2 | 头部 Margin / 标题-副标题 | 18,16,18,8；Spacing 2 | 18,16,18,8；Spacing 2 | `NewDataSourceWizard.cs:108,107` | 一致 | 保留 |
| C3 | 列表行 Margin / 行内间距 | 8,6；图标-文字 10；图标 16 | 8,6；图标-文字 10；图标 16 | `NewDataSourceWizard.cs:91,90,94` | 一致 | 保留 |
| C4 | 底部按钮组 | Margin 18,8,18,14；Spacing 8；继续 96 / 取消 88 | Margin 18,8,18,14；Spacing 8；继续 96 / 取消 88 | `NewDataSourceWizard.cs:136,134,126,128` | 一致 | 保留；按钮高走主题默认（实测见 §5 向导 footer 29.0 DIP） |

## 6. D / E 归纳段复核

### 6.1 对齐与非刻度间距

D 段非刻度间距族的现行落点复核：

- `1`：`DataSourceSettingsPage.cs:121`（名称-副题 Spacing 1）仍在；弹窗列表已无副题（B16）。徽标 Padding 5,1 现行弹窗为 8,4（`ConnectDialog.List.cs:402`），嵌入页为 5,1（`DataSourceSettingsPage.cs:135`）。
- `2`：`DataSourceSettingsPage.cs:15`（列表 Spacing 2）仍在；分隔线 Margin 0,8（`ConnectDialog.Form.cs:106`）已非 0,2；设置窗行容器 Padding 0,4（`SettingsWindowHost.cs:277`）已非 0,2；向导标题-副标题 Spacing 2 仍在（`NewDataSourceWizard.cs:107`）。
- `3`：设置窗标签-提示 Spacing 3 已改 4（`SettingsWindowHost.cs:231`），明令禁止项已消除。
- `5`：嵌入页徽标 Padding 5,1 仍在（`DataSourceSettingsPage.cs:135`）；弹窗徽标已改 8,4。
- `6`：弹窗工具栏间距 4（`ConnectDialog.List.cs:84`）、徽标间距 8（`ConnectDialog.List.cs:271`）；测试结果行 Spacing 6（`ConnectDialog.TestConnection.cs:152`）；输入框右距 8（`ConnectDialog.Form.cs:360`）；嵌入页徽标间距 6（`DataSourceSettingsPage.cs:101`）；向导列表行 Margin y 向 6（`NewDataSourceWizard.cs:91`）。
- `10`：导航间距 8（`SettingsWindow.Tree.cs:62`）、分组间距 8（`ConnectDialog.Form.cs:120`）；浏览按钮 Padding 12,0（`ConnectDialog.Form.cs:342`）；向导图标-文字 10（`NewDataSourceWizard.cs:90`）。
- `14`：卡片间距 12（`SettingsWindowHost.cs:204`）；页内间距 12（`ConnectDialog.Form.cs:38`）；底部按钮组上距 16（`SettingsWindow.cs:180`）；向导底部 y 向 14（`NewDataSourceWizard.cs:136`）。
- `18`：弹窗头部 / 底部 / 测试区 Padding 现行均为 16 / 16,12 / 16,0,16,12；设置窗边距 16；向导头尾 Margin 18。
- `20`：分页内容外边距现行 16（`ConnectDialog.Form.cs:37`）。
- 未见 `7` / `9` 刻度。

### 6.2 按钮高度归纳

- 主按钮组（设置窗 OK/Apply/Cancel、弹窗连接/取消/测试连接、向导继续/取消）：设置窗与弹窗 footer 已显式设 Height（32 / 28）；向导 footer 走主题默认（实测 29.0 DIP，见 §5）。
- 列表操作按钮：旧记 26 → 现行工具按钮 28、入口按钮 32（B15）。
- 分页条 ToggleButton：旧记 38 → 现行 MinHeight 32（B4，实测见 §5）。
- schema 全选 / 全不选：旧记 26 → 按钮已移除（B18）。
- 浏览按钮：旧记 MinHeight 0 → 现行 Height/MinHeight 32（B20）。
- 新建数据源按钮：嵌入页仍 MinHeight 26（`DataSourceSettingsPage.cs:38,59`），保留登记。

### 6.3 图标尺寸归纳

- 旧记「全仓图标统一 16px，无 14/15 站点」需纠正：`DataSourceSettingsPage.cs:114` 嵌入页 provider 品牌图标取 14px（`ProviderBrand.View(..., 14)`），现行存在 14px 站点；其余导航 / 列表行 / 品牌 / 分页条 / 向导 picker 均为 16。Tokens.IconSize = 16（`Tokens.cs:27`）。

### 6.4 图标-文字间距归纳

现行分布：导航 8、分页条 8、弹窗列表行 8、向导 10、provider 下拉 8；弹窗界面内不再并存 6 / 8 / 10 三值（旧记 6 已改 4 / 8）。

## 7. 守卫脚本

`tools/check-parity-baseline.ps1`：把 §6.8 中能在源码里 grep 到的常量 / 显式赋值与文档回改值对齐检查。

- 检查对象：`Tokens.cs` 常量（IconSize、ButtonHeight、ButtonIconSquare 等）与 §6.8 登记的关键显式值（分页 MinHeight 32、Rail 工具按钮 Height 28、设置窗按钮 Height 32、弹窗窗口 996×639、分组 / 卡片间距 8 / 12 等）。
- 输出：逐项「源码实读值 / 文档期望值」；不一致列入差异清单。
- 退出码：0 表示无差异，1 表示存在差异。
- 本批不接 CI 阻断：脚本先作为本地守卫，后续可在 CI 门禁中以退出码接入阻断（文档写明后续接入位）。

## 8. 未接 CI 阻断与后续

- 本批只回改文档基线与补本地守卫脚本，不改产品代码。
- 无头未直测项（设置窗卡片 / 标签列宽 / 徽标内边距的真实 Bounds、测试连接区明细行几何）仍待开窗帧复核，归入 P2-1 既有缺口，不在本批新开任务。
- 守卫脚本后续接入 CI 时，在门禁链追加 `pwsh tools/check-parity-baseline.ps1`，按退出码 1 判失败；当前先实跑确认 0 差异。
