# 数据源对话框交互态审计（27 条）

## 1. 范围与口径

- 范围：仅「新建/编辑数据源」对话框这一个窗；覆盖常规、选项、SSH/SSL、高级四个页签内的可交互控件（按钮、勾选、下拉、输入框、列表行、工具条图标、页签）。架构页（Schemas）不在本轮取证范围。
- 审计方式：只登记差异，不改布局、不改控件样式；发现未实现的态记为缺口，不顺手补实现。
- 状态维度：悬停（hover）、按下（pressed）、禁用（disabled）、焦点环（focus）、选中（selected）、只读（readonly）。
- 结论分档：**必须修**（缺口或接线缺失，需跟进）、**可接受**（接线存在或有意为之，当前表现可接受）、**未证实**（离屏环境无法强制复现，需真实交互复核）。
- 基线口径见 `docs/connect-dialog-parity-table.md`（附录 A/B/D）与 `docs/decompile/*.md`。本文为主对照表的交互态专项小节。

## 2. 取证手法与钩子说明

### 2.1 采集链路

- 走真实 `DataSurf.exe`，离屏 `RenderTargetBitmap` 栅格化；无头 xunit 进程内 `RenderTargetBitmap` 不栅格化（bytes=0），因此不走进测试进程。
- 环境变量门控：`DS_UI_SHOT=none`、`DS_UI_DLG2=1`、`DS_UI_DLG2_PAGE=<0/1/2/4>`、`DS_UI_DLG2_STATE=<令牌>`、`DS_UI_DLG2_SHOT=<路径>`、`DS_UI_DLG2_SCALE=1`、`DS_THEME=light`。采集脚本：`artifacts/connect-dialog-parity/capture-states.ps1`。
- 自检回调仅在 `DS_UI_SHOT`（或 edge shot）存在时注册；正常启动不带这些环境变量，不进入采集分支（`App.Startup.cs:40-48`）。

### 2.2 强制视觉态的手段

- 焦点：在采集分支调用目标控件 `Focus()`。
- 悬停/按下：经反射读取 `StyledElement.PseudoClasses`，走显式接口 `IPseudoClasses.Add/Remove` 写入 `:pointerover` / `:pressed`。`Classes` 公开 `Add/Remove` 对 `:` 伪类有归属保护（抛“may only be … by the control itself”），显式接口实现不做该校验；写入后由集合通知触发样式重算。
- 未使用绘图手段伪造悬停/按下态；所有截图来自真实控件经主题样式渲染。

### 2.3 钩子落点与启动影响

- 采集逻辑落在 `DataSurf.Desktop.SelfChecks/Connections/Dlg2SelfCheck.cs`；测试访问器落在 `ConnectDialog.TestHooks.cs`。
- 产品代码仅把底部确定/取消按钮由局部变量提为字段，供测试访问器读取；未改动任何样式、布局或业务行为。
- 钩子由环境变量门控，且只编进 `DEBUG || ENABLE_SELF_CHECKS` 路径；正常启动与 NativeAOT 发布路径不读取、不调用。

### 2.4 复核局限

- 离屏环境没有真实指针；`:focus-visible` 焦点环、真实悬停高亮的像素级复现需在桌面真实键盘/指针交互下复核。
- 浅色主题下 Fluent 默认悬停填充对比偏弱，截图中差异较小属正常现象。

## 3. 27 条对照表

| # | 表面 | 控件 × 状态 | 源码位置 | 现状判定 | 证据截图 | 结论档 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 左栏 | 列表条目行 · 选中 | `ConnectDialog.List.cs:311-319,262` | 符合：选中行 `SelectionBackground` + `SelectionText` 接线在位 | `states/general-default.png` | 可接受 |
| 2 | 左栏 | 列表条目行 · 悬停 | `ConnectDialog.List.cs:304-320` | 已修：行 Border 挂 `dlg-row` 类，走 `:pointerover` 伪类样式刷 `RowHover` 浅底；选中行保留本地选中底，悬停不覆盖选中 | `states/fixed-02-list-row-hover.png` | 已修 |
| 3 | 左栏 | 分组标题行 · 展开/选中 | `ConnectDialog.List.cs:202-250` | 部分：chevron 折叠切换接线在位；标题行无悬停/选中底色 | `states/general-default.png` | 可接受 |
| 4 | 左栏 | 工具条图标按钮（新增/复制/删除/设置/外链）· 悬停 | `ConnectDialog.List.cs:146-160` | 已修：按钮挂 `dlg-icon` 类，`:pointerover` 时由模板内 `PART_ContentPresenter` 刷 `RowHover` 浅底 | `states/fixed-04-toolbar-icon-hover.png` | 已修 |
| 5 | 左栏 | 工具条图标按钮（复制/删除）· 禁用 | `ConnectDialog.List.cs:191-199` | 符合：无选中草稿时按 `_selectedDraft` 置 `IsEnabled=false` | `states/general-default.png` | 可接受 |
| 6 | 左栏 | 侧栏图标轨入口按钮（5 类）· 悬停 | `ConnectDialog.List.cs:45-71` | 已修：入口按钮挂 `dlg-icon` 类，`:pointerover` 时 presenter 刷 `RowHover` 浅底，与 #4 同一套悬停样式 | `states/fixed-06-rail-icon-hover.png` | 已修 |
| 7 | 页签 | 页签 ToggleButton · 选中 | `Profiles/PageTabStrip.cs:26-65` | 符合：`IsChecked` 驱动选中态 | `states/options-default.png` | 可接受 |
| 8 | 页签 | 页签 ToggleButton · 悬停 | `App.axaml:79-85` | 可接受：有意将 `:pointerover`/`:pressed` 强制透明，底色只由选中态决定，避免切换跳色 | `states/general-default.png` | 可接受 |
| 9 | 常规 | 主按钮（确定/取消/应用）· 悬停 | `ConnectDialog.cs:381-383` | 符合：继承 Fluent 默认悬停浅填充 | `states/button-hover-ok.png` | 可接受 |
| 10 | 常规 | 主按钮 · 按下 | `ConnectDialog.cs:381-383` | 符合：继承 `:pressed` 态 | `states/button-pressed-ok.png` | 可接受 |
| 11 | 常规 | 主按钮（应用）· 禁用 | `ConnectDialog.cs:383,466-467,491` | 符合：初始 `IsEnabled=false`，`RefreshApplyState` 按 dirty 刷新；离屏探针经预填后呈启用态，禁用灰态未在截图复现 | `states/button-disabled-apply.png` | 可接受 |
| 12 | 常规 | 主按钮 · 焦点环 | `ConnectDialog.cs:381-383` | 未证实：当前未为按钮定制焦点环样式，继承 Fluent 默认；离屏 `Focus()` 未触发 `:focus-visible` 焦点环。卡点：本机无 DG 桌面帧可对照、对话框无输入注入通道，需真实键盘交互复核 | — | 未证实 |
| 13 | 常规 | 链接按钮（注释/模板/复制 From）· 悬停 | `ConnectDialog.cs:299-345`；`ConnectDialog.Security.cs:51-60` | 已修：链接按钮挂 `dlg-link` 类，`:pointerover` 时前景由 `Accent` 换 `TextStrong`，内容文字加 `Underline` 下划线 | `states/fixed-13-link-hover.png` | 已修 |
| 14 | 常规 | 文本输入框 · 焦点环 | `ConnectDialog.General.cs:31-44` | 符合：名称框渲染蓝色聚焦边框 | `states/input-focus-name.png` | 可接受 |
| 15 | 常规 | 下拉框 · 悬停 | `ConnectDialog.General.cs:32-39` | 符合：继承 Fluent 默认悬停 | `states/combobox-focus-provider.png` | 可接受 |
| 16 | 常规 | 下拉框 · 焦点环 | `ConnectDialog.General.cs:32-39` | 未证实：`focus:provider` 截图未见焦点边框强化；卡点同 #12——本机无 DG 桌面帧、无输入注入通道，离屏 `Focus()` 不触发 `:focus-visible` 焦点环，需真实键盘复核 | `states/combobox-focus-provider.png` | 未证实 |
| 17 | 常规 | 分段按钮 · 选中 | `ConnectDialog.Form.cs:198-207` | 符合：选中项浅底 + 边框 + 文字色接线在位 | `states/general-default.png` | 可接受 |
| 18 | 常规 | 分段按钮 · 悬停 | `ConnectDialog.Form.cs:212-229` | 已修：分段按钮挂 `dlg-segment` 类，未选段 `:pointerover` 时 presenter 刷 `RowHover` 浅底；选中段保留本地选中底 | `states/fixed-18-segmented-hover.png` | 已修 |
| 19 | 常规 | URL 展开图标按钮 · 悬停 | `ConnectDialog.Form.cs:269-298` | 已修：展开图标按钮挂 `dlg-icon` 类，`:pointerover` 时 presenter 刷 `RowHover` 浅底 | `states/fixed-19-url-expand-hover.png` | 已修 |
| 20 | 常规 | 浏览按钮 · 悬停 | `ConnectDialog.Form.cs:301-329` | 符合：普通 Button，继承 Fluent 默认悬停 | `states/general-default.png` | 可接受 |
| 21 | 选项 | 勾选框 · 选中 | `ConnectDialog.Options.cs:83-85` | 符合：勾选渲染继承 FA CheckBox | `states/options-default.png` | 可接受 |
| 22 | 选项 | 勾选框（自动提交）· 禁用 | `ConnectDialog.cs:191-192` | 符合：`IsEnabled=false` + 说明 tooltip | `states/options-default.png` | 可接受 |
| 23 | 选项 | 保活/断开超时框 · 联动禁用 | `ConnectDialog.Options.cs:124-140` | 已修：`TimedToggle` 订阅勾选框 `IsCheckedChanged`，时长框 `IsEnabled` 随勾选同步；未勾选默认禁用，勾选后启用，取消勾选再禁用 | `states/fixed-23-timeout-disabled.png` | 已修 |
| 24 | 选项 | 下拉框（代码风格/会话模板）· 空选项/受限 | `ConnectDialog.Options.cs:78-82,89-93` | 部分：`codeStyle` 空 `ItemsSource`、`SelectedIndex=-1`；`sessionTemplate` 单项；属占位过渡，已在主对照表登记 | `states/options-default.png` | 可接受 |
| 25 | SSH/SSL | 分组开关勾选（SSH/SSL）· 选中联动启用 | `ConnectDialog.Security.cs:145-168,192-197` | 符合：勾选后子面板 `IsEnabled=true` | `states/transport-disabled.png` | 可接受 |
| 26 | SSH/SSL | SSH/SSL 子面板 · 禁用 | `ConnectDialog.Security.cs:148,195` | 符合：未勾选时子面板 `IsEnabled=false` 联动 | `states/transport-disabled.png` | 可接受 |
| 27 | SSH/SSL | 信任库勾选（IDE/Java/System）· 选中 | `ConnectDialog.Security.cs:62-64,261-274` | 符合：三勾选框在位，选中态继承 FA 渲染 | `states/sshssl-default.png` | 可接受 |

## 4. 历史缺口清单（2026-12-11 代码复核对齐，均已修）

> **口径声明**：本节为历史缺口清单，状态以 §3「27 条对照表」为准；以下 7 条已于 2026-12-11 逐条回代码复核，确认接线在位（样式规则落点见 §3 源码位置列），不再列为待修。若 §3 与本节历史描述冲突，以 §3 为准。

| 编号 | 历史条目 | 复核结论（2026-12-11） |
| --- | --- | --- |
| 2 | 列表行悬停浅底 | 已修：`dlg-row` 类挂 `:pointerover`，悬停刷 `RowHover` 浅底，选中行保留本地选中底（`ConnectDialog.List.cs:317`；`ConnectDialog.Form.cs:391-398`） |
| 4 | 左栏工具条图标按钮悬停浅底 | 已修：`dlg-icon` 类挂 `:pointerover`，模板 `PART_ContentPresenter` 刷 `RowHover`（`ConnectDialog.List.cs:155`；`ConnectDialog.Form.cs:371-388`） |
| 6 | 侧栏图标轨入口按钮悬停浅底 | 已修：与 #4 同一套 `dlg-icon` 悬停样式（`ConnectDialog.List.cs:66`；`ConnectDialog.Form.cs:383-388`） |
| 13 | 链接按钮悬停变色/下划线 | 已修：`dlg-link` 类悬停前景由 `Accent` 换 `TextStrong`，内容文字加 `Underline`（`ConnectDialog.Form.cs:414-450`；`ConnectDialog.cs:269,296`、`ConnectDialog.Security.cs:53`） |
| 18 | 分段按钮悬停浅底 | 已修：`dlg-segment` 类未选段 `:pointerover` 刷 `RowHover`，选中段保留本地选中底（`ConnectDialog.Form.cs:255`；`ConnectDialog.Form.cs:401-410`） |
| 19 | URL 展开图标按钮悬停浅底 | 已修：与 #4 同一套 `dlg-icon` 悬停样式（`ConnectDialog.Form.cs:313`；`ConnectDialog.Form.cs:383-388`） |
| 23 | 超时输入框联动禁用 | 已修：`TimedToggle` 订阅勾选框 `IsCheckedChanged`，时长框 `IsEnabled` 随勾选同步；未勾选默认禁用、勾选后启用（`ConnectDialog.Options.cs:129-148`） |

同源说明（历史根因，留档）：#4、#6、#13、#18、#19 旧根因相同——自定义图标/链接/分段按钮在实例上写死透明底、零边框，又未接 `PointerEntered` 悬停背景，Fluent 默认悬停被实例属性压住；现按悬停背景接线模式在对话框作用域统一复用。

## 5. 附加观察（未计入 27 条主清单）

| 编号 | 控件 × 状态 | 源码位置 | 判定 | 证据 |
| --- | --- | --- | --- | --- |
| A1 | 高级属性表行 · 选中 | `ConnectDialog.Advanced.cs:276-283` | 符合：选中行 `#D0DFFE` 选中底（离屏探针已复现） | `states/advanced-row-selected.png` |
| A2 | 高级属性表 · 斑马纹 | `ConnectDialog.Advanced.cs:281` | 符合：奇数行 `SurfaceAlt` 交替底色 | `states/advanced-default.png` |
| A3 | 只读呈现 | 驱动行 `ConnectDialog.General.cs:29`；高级描述区 `ConnectDialog.Advanced.cs:89-97`；测试失败错误框 `ConnectDialog.TestConnection.cs:121-130`（`IsReadOnly=true`） | 符合：只读文本/只读框接线在位 | `states/advanced-default.png` |
| A4 | 代理分组 · 联动禁用 | `ConnectDialog.Security.cs:182-189` | 符合：直连时代理主机行/认证类型/凭据行 `IsEnabled=false` | `states/transport-disabled.png` |
| A5 | 高级工具条删除按钮 · 禁用 | `ConnectDialog.Advanced.cs:229-238` | 不符：无选中行时删除动作直接返回，但按钮 `IsEnabled` 未随选中联动；与左栏复制/删除按钮行为不一致 | `states/advanced-toolbar-hover.png` |
| A6 | 表头排序头 · 点击 | `ConnectDialog.Advanced.cs:115-136` | 可接受：`PointerPressed` 接 `SortBy`；点击态未单独定制 | `states/advanced-default.png` |

## 6. 截图清单

目录：`artifacts/connect-dialog-parity/states/`

| 文件 | 取证目标 |
| --- | --- |
| `general-default.png` | 常规页基线：选中列表行、选中页签、分段选中、主按钮 |
| `input-focus-name.png` | 名称输入框焦点环 |
| `combobox-focus-provider.png` | 驱动下拉焦点取证（焦点环未强化） |
| `button-hover-ok.png` | 主按钮悬停浅填充 |
| `button-pressed-ok.png` | 主按钮按下态 |
| `toolbar-icon-hover.png` | 左栏工具条图标按钮悬停 |
| `link-hover-comment.png` | 注释链接按钮悬停 |
| `segmented-hover.png` | 分段按钮悬停 |
| `advanced-toolbar-hover.png` | 高级工具条图标按钮悬停 |
| `options-default.png` | 选项页基线：勾选未选中、超时框未禁用、自动提交禁用 |
| `button-disabled-apply.png` | 应用按钮基线 |
| `transport-disabled.png` | SSH/SSL 子面板与代理行禁用态 |
| `advanced-row-selected.png` | 高级属性表行选中 |
| `sshssl-default.png` | SSH/SSL 折叠基线 |
| `advanced-default.png` | 高级页斑马纹、表头基线 |
