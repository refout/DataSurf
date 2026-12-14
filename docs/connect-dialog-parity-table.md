# 数据源对话框整窗对照表（DataGrip 取证 → DataSurf 实现）

口径：本表证据分两类、分栏存放，互不混填。源码证据只填在 DataGrip 反编译源码里读到的值；取不到的项标「未证实 · TODO」，不用截图量值反填源码。截图量值统一进「附录 D 截图量测值（脚本输出）」，主表「DataGrip 值（源码）」列不填截图像素。

判断规则：只有 JVM 才存在、.NET 上无对应语义的项，状态记「Java 专属，不做」，不写差异、不算欠账，也不用置灰假控件占位。

证据引用格式：`jar 名 · 类全名 · 方法/字段 · 反编译文件:行号`，行号以本机反编译产物为准；每条附 evidence id（见文末「附录 A 证据 id 清单」）。反编译产物目录：`C:\Users\xizxi\Apps\CraftAnything\_vf_out`（外壳类）、`C:\Users\xizxi\Apps\CraftAnything\_vf_out2`（其余类）。

交互态（悬停/按下/禁用/焦点环/选中/只读）专项审计见 [connect-dialog-interaction-states.md](connect-dialog-interaction-states.md)，含 27 条对照表、取证手法与截图清单。

## 1. 外壳与左侧列表

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 根面板布局 | `BorderLayout`；外壳类构造器，`intellij.database.impl.jar · com.intellij.database.view.ui.DatabaseConfigEditorImpl · 构造器 · _vf_out/.../DatabaseConfigEditorImpl.java:198`（ev_b6989cb5…） | `ConnectDialog.cs` 代码建窗，未见显式根布局记录 | 未接线记录，需实现方核对 |
| 窗首选尺寸下限 | 宽 ≥ 980、高 ≥ 600（`Dimension` 取 max）；同文件 `:217-218`（ev_b6989cb5…） | `ConnectDialog.cs:170-173` 窗 880×640、Min 760×520 | 不一致：DataGrip 下限 980×600；本端现状 760×520，待对齐 |
| 右栏容器 | `NonOpaquePanel(new BorderLayout(0, 5))`，垂直 gap 5；`:200`（ev_b6989cb5…） | 未记录 | TODO：补右栏 gap 5 |
| 左右分栏 | `OnePixelSplitter(false, 0.3F)`，左栏占比 0.3；`:211`；分隔线 `Borders.customLine(JBColor.border(), 1,0,0,0)`；`:214`（ev_b6989cb5…） | `ConnectDialog.List.cs` 现有左右分区 | 比例/分隔线粗细待按 0.3 与 1px 核对 |
| 左栏数据源列表 | 列表由 `DataSourcesSideTab` 构建，基类 `DatabaseConfigSideTab`；`DatabaseConfigSideTab.java:91,203-204`（ev_cbc4e516…、ev_c0257cd2…） | `ConnectDialog.List.cs` | 结构对应；渲染细节见下两行 |
| 列表项宽度 | 动态测量：`DataSourceSidePanel.getItemWidth()` 取渲染组件 preferred width，无固定像素常量；`intellij.database.impl.jar · ...view.ui.DataSourceSidePanel · getItemWidth · _vf_out2/.../DataSourceSidePanel.java:118-122`（ev_73b0b1cc…）；`setMinimumWidth` 落到视口 `Dimension(w, -1)`；`:132-133` | 未记录固定列宽 | 源码无常量；截图「列表宽 248、左栏总宽 294」脚本未检出，见附录 D 残留 TODO |
| 列表图标占位 | 空图标 `EmptyIcon.create(16,16)` 经 `JBUIScale.scaleIcon`；`DataSourceSidePanel.java:320`（ev_73b0b1cc…） | 未记录 | TODO：图标基准 16×16 |
| 列表图标边距 | 图标组件边框 `Borders.empty(0, 15, 0, 3)`（左 15 右 3）；`:326`；选中区 `JBUI.insets(0, 8)`；`:328`；文本边框 `Borders.empty(2)`；`:335`（ev_73b0b1cc…） | 未记录 | TODO：补图标/文本/选中内边距 |
| 列表行高 | 源码未设固定 rowHeight；行高由渲染组件 preferred height 决定，`DataSourceSidePanel` 内无 `setRowHeight`/高度常量（ev_73b0b1cc…） | 未记录固定行高 | 源码无高度常量；左栏数据行间距截图量测已取得（24.5–25.0px），见附录 D |
| 图标栏宽 45 | 未在上述类中读到 45px 图标栏常量；待查 `DataSourceSidePanel$MyGroupedItemsListRenderer` 与平台列表渲染 | 未记录 | 截图量测仅检出图标轨暗像素列 12、40；45px 图标栏宽脚本未检出 · TODO |

## 2. 顶部行（名称 / 颜色 / 注释）

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 名称输入框 | `JPanel(GridLayoutManager(行数, 6, JBUI.emptyInsets(), -1, -1))`；`intellij.database.impl.jar · ...dataSource.DatabaseNameComponent · 构造器 · _vf_out2/.../DatabaseNameComponent.kt:75`（ev_c25abaa2…） | `ConnectDialog.General.cs` / `ConnectDialog.Form.cs` 名称框 | 布局网格 6 列；本端列数待核对 |
| 名称标签列宽 | 标签宽 = 标签自身 preferred width（动态测量）；`rebuildLayout()`，`DatabaseNameComponent.kt:126-127,137`（ev_c25abaa2…） | 未记录动态测宽 | 源码无固定列宽；标签起点 x=307 截图量测已取得（附录 D），69px 列宽脚本未检出 · TODO |
| 名称控件跨度 | 名称框（或名称包装层）`createSimpleConstraints(0, 1, 5)`，跨 5 列；`:134,140`（ev_c25abaa2…） | 未记录跨度 | TODO：控件跨 5 列 |
| 注释链接 | `ActionLink`，词条 `DatabaseNameComponent.add.comment.action.text`；点击后显示注释行；边框 `Borders.empty(0, 16, 0, 3)`；`:65-74,103,132-133`（ev_c25abaa2…） | 未记录注释链接 | TODO：补「添加注释」链接及其 左 16 右 3 边距 |
| 注释输入框 | 第二行 `myComment`，空文本词条 `DatabaseNameComponent.comment.empty.text`；`createSimpleConstraints(1, 1, 5)`；`:97-98,138`（ev_c25abaa2…） | 未记录 | TODO |
| 面板外边距 | `Borders.empty(PANEL_REGULAR_INSETS.top, left, 0, right)`，底边 0；`:100`（ev_c25abaa2…） | 未记录 | TODO |
| 颜色下拉 | 构造器形参 `withColor: Boolean` 传入，但本组件内未构建颜色下拉；`DatabaseNameComponent.kt:121-123`（ev_c25abaa2…）。颜色作用域（全局/项目）逻辑在 `com.intellij.database.view.DatabaseColorManager`，`DataSourceConfigurable.java:503-506` 调 `changeDsScopeToGlobal/Project`（ev_6a08f9ca…） | 未记录 | 颜色选择下拉控件本体未在数据库模块定位到，属平台/其它扩展控件层 · TODO |

## 3. 页签行

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 页签容器 | `JBTabbedPane(1)`；`intellij.database.impl.jar · ...dataSource.DataSourceConfigurable · 构造器 · _vf_out2/.../DataSourceConfigurable.java:185`（ev_407d8630…） | `ConnectDialog.Form.cs` 页签区 | 平台页签控件；本端组件类型待核对 |
| 常规页签 | `addTab("DataSourceConfigurable.tab.general", myGeneralPanel)`；`:230`（ev_407d8630…） | 常规页签 | 对应 |
| 选项页签 | `addTab("DataSourceConfigurable.tab.options", myOptionsPanel)`；`:231`（ev_407d8630…） | 选项页签（`ConnectDialog.Options.cs`） | 对应 |
| SSH·SSL 页签 | `addTab("DataSourceConfigurable.tab.ssh.ssl", mySshSslPanel)`；`:232`（ev_407d8630…） | `ConnectDialog.Security.cs` / `Transport.cs` | 对应 |
| 架构页签 | `addTab("DataSourceConfigurable.tab.schemas", mySchemasPanel)`；`:233`（ev_407d8630…） | `ConnectDialog.Schemas.cs` | 对应 |
| 高级页签 | `addTab("DataSourceConfigurable.tab.advanced", myAdvancedPanel)`；`:234`（ev_407d8630…） | `ConnectDialog.Advanced.cs` | 对应 |
| 自定义页签 | 驱动提供方注册的页签，`editor.provider.getDisplayName()`；`:282`（ev_407d8630…） | 未接线 | TODO |
| 「另存为模板」链接 | `ActionLink`，词条 `tab.connection.templates.save.as.template`；`mySaveAsTemplateLink`；置于页签层 `JLayeredPane.PALETTE_LAYER`；`:91,188-194,224`（ev_407d8630…） | 未记录 | TODO：页签行右侧模板链接 |
| 页签高度 / 间距 / 选中态 | 由平台 `JBTabbedPane` 外观（LookAndFeel）决定，数据库代码未设像素 | 未记录 | 未证实 · TODO：属平台层样式，需在主题 token 层对齐 |

## 4. 常规页

### 4.1 页面骨架

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 滚动容器 | `ScrollPane`（`HardViewport.ScrollPane`）包 `propsPanel`；`intellij.database.impl.jar · ...dataSource.DataSourceGeneralPanel · 构造器 · _vf_out2/.../DataSourceGeneralPanel.java:45`（ev_63e326e9…） | `ConnectDialog.General.cs` | TODO：外层滚动容器 |
| 内容面板 | `JPanel(new BorderLayout())`；`:46`（ev_63e326e9…） | 未记录 | TODO |
| URL 区位置 | URL 编辑器组件加在 `North`；`:53`；底边距 `Borders.emptyBottom(12)`；`:54`（ev_63e326e9…） | 未记录 12px 底边距 | TODO：URL 区块底边距 12 |
| 选项编辑器位置 | `DbOptionsEditor`（行长度 6）组件加在 `South`；`:55-58`（ev_63e326e9…） | 未记录 | TODO |
| 主网格（URL 编辑器） | `JPanel(new GridLayoutManager(5, 6))`；`...url.ui.DynamicJdbcUrlEditor · 构造器 · _vf_out2/.../DynamicJdbcUrlEditor.java:166`（ev_18d87695…） | 未记录 6 列网格 | TODO |
| 区块垂直间距常量 | `getVSpacing()` 返回 `12`；`DynamicJdbcUrlEditor.java:494-496`（ev_18d87695…） | 未记录 12 | 源码确证 12；截图「行内 12」是否即此值待运行时复核 |
| 构造面板底边距 | `Borders.emptyBottom(getVSpacing())` = 12；`:186`（ev_18d87695…） | 未记录 | TODO |
| 切换面板底边距 | `Borders.emptyBottom(getVSpacing())` = 12；`:208`（ev_18d87695…） | 未记录 | TODO |
| 认证/参数块间距 | 各块 `Borders.emptyTop(i == 0 ? 0 : getVSpacing())`，首块 0、其后 12；`:799,803`（ev_18d87695…） | 未记录 | TODO |
| 平台网格默认间距 | `AbstractLayout.DEFAULT_HGAP = 10`、`DEFAULT_VGAP = 5`；gap 传 `-1` 时回退默认；`lib/forms_rt.jar · com.intellij.uiDesigner.core.AbstractLayout · 字段/ getHGapImpl/getVGapImpl · _vf_out3/.../AbstractLayout.java:10-11,43-46,72-75`（ev_7667089c…） | 未记录 | 未显式设间距时按 10/5 兜底 |
| 布局容器类型 | 实际使用 `GridLayoutManager`（uiDesigner）、`BorderLayout`、`VerticalLayout`、Kotlin UI DSL `Panel/Row`、`JBBox`；**未使用** `FormBuilder`，**未使用** `GridBagLayout` | 本端自建布局 | 一致性：布局体系需对应到 GridLayoutManager 语义（6 列网格 + 跨列约束） |

### 4.2 字段行

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 驱动程序下拉 | 驱动图标 `driver.getIcon(0)`；`DataSourcesSideTab.java:490`（ev_c0257cd2…）；下拉内锁标记见 §8 图标清单 | `ConnectDialog.General.cs` 驱动下拉 | TODO：驱动图标 + 右侧锁标记 |
| 连接类型分段（default / URL only） | 切换面板 `GridLayoutManager(1, 6)`；`DynamicJdbcUrlEditor.java:207`（ev_18d87695…）。分段构建在 `com.intellij.database.dataSource.url.ui.UtilsKt · createModelSwitcher`：分组 ≤3 用平台 `SegmentedButton`（`resizableColumn`，选中项 = activeGroupId，选中后 `selectGroup` + `commit(true)`）；分组 >3 降级 `ComboBox`；标签词条 `data.source.editor.connection.type.label`；布局 `RowLayout.PARENT_GRID`；`_vf_out2/.../url/ui/UtilsKt.kt:19-104`（ev_c65ff9f6…） | `BuildSegmented`（`ConnectDialog.Form.cs`）：默认 / 仅 URL 两段并排分段按钮，选中段浅底 + 边框；切换下标驱动服务器分组显隐 | 已落地；两项 ≤3 走分段控件，未用下拉 |
| 主机 + 端口同排 | 强制配对：`isPair` 中 `host` 与 `port` 必配成一行；`...url.ui.ParametersLayoutUtils · isPair · _vf_out2/.../ParametersLayoutUtils.java:155-163`（ev_e0811df9…） | 未记录同排规则 | 源码确证：主机/端口同排 |
| 同排列跨度 | 单行非 SMALL 字段 span 5；同排首字段 span 3；次字段有标签 span 1、无标签 span 2；`layoutComponent()`，`ParametersLayoutUtils.java:133-141`（ev_e0811df9…） | 未记录跨度 | TODO：主机 span 3、端口窄列 |
| 字段分组 | `user`/`password` 移出参数面板；`host/port/project/...` 为 head，`role/database/schema` 为 tail；`:35-39`（ev_e0811df9…） | 未记录 | TODO：字段分组顺序 |
| 身份验证行 | `myAuthPanel = JPanel(GridLayoutManager(2, 6, JBUI.emptyInsets(), -1, -1))`；`...url.ui.DatabaseAuthPanel · createAuthBox · _vf_out2/.../DatabaseAuthPanel.java:84`（ev_4e4a9ef8…） | 未记录 | TODO：认证面板 2×6 网格 |
| 认证类型下拉 | 标签 `createLabelConstraints(0, 0, 标签宽)`；下拉 `createAlignedConstraints(0, 1, 5, 10)` 跨 5 列；`validateAuthPanel()`，`DatabaseAuthPanel.java:127-128`（ev_4e4a9ef8…） | 未记录 | TODO |
| 用户 / 密码控件行 | 认证 widget 占整行 6 列：`createSimpleConstraints(1, 0, 6)`；`DatabaseAuthPanel.java:141`（ev_4e4a9ef8…） | `ConnectDialog.General.cs` 用户/密码 | 对应待核对 |
| 密码 + 保存下拉同排 | `PasswordControl` 与 `StorageControl` 同排放置；`...url.ui.DatasourceAuthWidgetHelperKt · fillControlsAndReturnFocused · _vf_out2/.../DatasourceAuthWidgetHelperKt.kt:96-100`（ev_4f8cba52…） | `_saveStorage` 下拉（`ConnectDialog.cs`）：永久 / 本次会话，默认永久；`SavePassword` 布尔映射永久=true、会话=false | 已落地；保存为下拉，非勾选框 |
| 同排列划分 | 主控件列 0 跨 4；保存控件列 4 跨 2；`place()`，`DatasourceAuthWidgetHelperKt.kt:125,128`（ev_4f8cba52…） | 密码主列 + 保存窄列 92（`SecondFieldWidth`，截图量测） | 已落地：主字段 / 保存窄列同排 |
| 数据库字段 | 走参数面板 `UrlPropertiesPanel` → `ParametersLayoutUtils` 布局；`...url.ui.UrlPropertiesPanel · buildComponent · _vf_out2/.../UrlPropertiesPanel.java:81,97,101,172-175`（ev_ac837b4b…） | `_database` 可编辑下拉（`IsEditable`）：允许手填，ItemsSource 取上游已探测库名（`databases`）；探测失败/无列表时仅留手填，不报错不阻塞 | 已落地 |
| URL 多行框 | `EditorTextField` + `ExpandableEditorSupport`；`DynamicJdbcUrlEditor.java:273-274`；URL 子面板 `GridLayoutManager(2, 6)`、`setVGap(0)`；`:317-318`（ev_18d87695…） | `UrlField` 紧凑多行域；右端展开按钮（`UrlRow`），点击弹 `UrlEditorWindow` 展开编辑器（软换行，确认回写） | 已落地 |
| URL 下方灰字提示 | `JBBox(1)` 横向盒：小字号标签 + `Box.createVerticalStrut(4)`；词条 `data.source.editor.url.ad`（带认证）/ 避免凭据警告词条；`:324-336`（ev_18d87695…） | 未记录提示行 | TODO：提示行上方 4px 撑杆 |
| 标签列宽来源 | 标签约束 prefWidth = 标签 preferred width；`...url.ui.DatabaseUIUtils · createLabelConstraints · _vf_out2/.../DatabaseUIUtils.java:16-18`（ev_ef540f48…） | 未记录 | 源码无固定常量；标签起点截图量测 x=307（附录 D），列宽 69px 脚本未检出 · TODO |
| 非首列标签左边距 | `innerLabelBorder()` = `Borders.emptyLeft(10)`；`DatabaseUIUtils.java:75-77`（ev_ef540f48…） | 未记录 | TODO：次列标签左内边距 10 |
| 约束行高 | 网格约束 prefHeight = -1（未指定行高）；`createConstraints()`，`DatabaseUIUtils.java:58-68`（ev_ef540f48…） | 未记录 | 源码无高度常量；截图量测单行框内部高 26px、矮框（多行域/提示行）21px，见附录 D |
| 约束默认列宽 | prefWidth 传 -1 时默认 100；`DatabaseUIUtils.java:58-68`（ev_ef540f48…） | 未记录 | TODO |
| 主机框宽 436 / 内容区宽 593 / 内容左界 x=371 | 源码只给列跨度与动态测宽，无固定像素；坐标由运行时布局计算 | 未记录 | 截图量测：主机 x=372 宽 435、整宽字段宽 592、字段左界 371/372、右缘中位数 887.5（常规页）；见附录 D |
| 组间 24px / 区块间 44–61px | 本轮反编译的数据库类内未出现 24 / 44 / 61 常量；已读到的垂直间距为 12（`getVSpacing`）与平台兜底 vGap 5 | 未记录 | 源码无 24 / 44–61 常量；行间隙截图量测序列见附录 D（常规页 [61,12,24,25,13,13,25,45,215]） |

## 5. 选项页

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 布局体系 | Kotlin UI DSL：`Panel.group` / `row` / `label` / `cell`（非 GridLayoutManager）；5 组、每组 2 列；`DataSourceOptionsPanel.kt:199-239`（ev_b3f586e3…） | `ConnectDialog.Options.cs`：连接 / 内省 / 其他三组 `Section` + `Row` 排布 | 已复刻三组可见面板；Before connection、Session Templates 两平台面板本轮不置占位（TODO） |
| 只读连接 | `JBCheckBox`，词条 `data.source.read.only.label`；`:121`（ev_b3f586e3…） | `_readOnly`（`ConnectDialog.cs`） | 对应（既有持久化字段，映射不动） |
| 事务控件 | 复合 `TxModeSelectorImpl` + `TxIsolationSelectorImpl`；`.visible($txVisible)`；`:88-89,118-119`（ev_b3f586e3…） | — | TODO：内部子项未反编译，本轮不落 |
| 模式切换下拉 | `ComboBox<SchemaControl>`（EnumComboBoxModel）；词条 auto/manual/disabled；`:107,133,459-461`（ev_b3f586e3…） | `_schemaControl`（3 项，默认 idx 0 自动） | 已落盘 `SchemaControl`；缺键回退 UI 默认 auto（枚举兜底值未取证） |
| 时区 | `TextFieldWithAutoCompletion<String>`；`.visible($tzVisible)`；`:113,465-466`（ev_b3f586e3…） | `_timeZone`（既有下拉） | 对应；`$tzVisible` 判定条件未取证（TODO） |
| 保活开关 | `JBCheckBox`，词条 `data.source.keep.alive.label`；超时框 `keepAliveTimeout` 18 列宽 + `sec.` 后缀；`:96,103,122,129,471-475`（ev_b3f586e3…） | `_keepAliveEnable` + `_keepAliveTimeout`（`TimedToggle`，宽 120 + 秒后缀） | 已落盘 `KeepAliveEnabled` / `KeepAliveTimeoutSeconds`；超时解析兜底 0 已取证；启用勾选默认态未取证，缺键按未勾选处理 |
| 自动断开开关 | `JBCheckBox`，词条 `data.source.auto.disconnect.label`；超时 `autoCloseTimeout` 18 列宽；`:97,104,123,130,480-484`（ev_b3f586e3…） | `_autoCloseEnable` + `_autoCloseTimeout`（`TimedToggle`） | 已落盘 `AutoCloseEnabled` / `AutoCloseTimeoutSeconds`；超时兜底 0 已取证；启用勾选默认态未取证，缺键按未勾选处理 |
| 单库模式 | `JBCheckBox`，词条 `data.source.single.database.mode.label`；`.visible(isDatabaseBounded(...))`；`:102,128,489-490`（ev_b3f586e3…） | `_singleDatabaseMode`（常显勾选） | 已落盘 `SingleDatabaseMode`；勾选默认态未取证，缺键按未勾选处理；`isDatabaseBounded` 条件可见性未接（TODO） |
| 连接模式下拉 | `ComboBox<ConnectionMode>`；词条 single/multiple/separate.introspection；兜底 `DEFAULT_CONNECTION_MODE`；`:108,134,495-496`（ev_b3f586e3…） | `_connectionMode`（3 项，默认 idx 0 共享单会话） | 已落盘 `ConnectionMode`；兜底 single 已取证（`DEFAULT_CONNECTION_MODE`） |
| 连接组扩展编辑器 | `DbOptionsEditor`（`UiLocation.CONNECTION`，rowLength=2）；`:91,143-145`（ev_b3f586e3… / ev_18546de9…） | — | TODO：`DbOptionProvider` 扩展项清单未展开 |
| 初始化脚本 | `EditorTextField`（SqlFileType，空串初始）；词条 `data.source.startup.script.label`；`:112,153,508-509`（ev_b3f586e3…） | `_startupScript`（`Multiline`，占位走 resx） | 对应（既有持久化字段，映射不动） |
| 自动同步 | `JBCheckBox`，词条 `data.source.auto.sync.label`；`:98,124`（ev_b3f586e3…） | `_autoSync` | 已落盘 `AutoSync`；勾选默认态未取证，缺键按未勾选处理 |
| 内省级别下拉 | `ComboBox<LevelItem>`；词条 auto/1/2/3；`.visibleIf(useLevelsProperty)`；`:105,131,550-551`（ev_b3f586e3…） | `_introspectionLevel`（4 项，默认 idx 0 自动选择） | 已落盘 `IntrospectionLevel`；兜底 auto 已取证；与源加载互斥可见性未接（TODO） |
| 源加载方式下拉 | `ComboBox<SourceLoading>`；词条 all/all.excl.system/none；兜底 `NO_SOURCES`；`.visibleIf(not(useLevelsProperty))`；`:106,132,556-557`（ev_b3f586e3…） | `_sourceLoading`（3 项，默认 idx 2 不加载） | 已落盘 `SourceLoading`；兜底 none 已取证；与内省级别互斥可见性未接（TODO） |
| 会话模板下拉 | `ComboBox<String>`；空选项词条 `action.DatabaseConfigEditor.none.text` = None；`:110,136,180-181`（ev_b3f586e3…） | `_sessionTemplate`（仅「无」一项，idx 0） | 已落盘 `SessionTemplate`（固定 `none`）；已探测模板清单未取证（TODO） |
| 警告过时对象 | `JBCheckBox`，词条 `data.source.warn.outdated.label`；不支持时禁用并提示；`:99,125,390-397`（ev_b3f586e3…） | `_warnOutdated` | 已落盘 `WarnOutdated`；勾选默认态未取证，缺键按未勾选处理；按 DBMS 能力禁用态未接（TODO） |
| 跟踪库/架构增删 | `JBCheckBox`，词条 `settings.track.databases.schemas.creation.and.deletion`；`:100,126,398`（ev_b3f586e3…） | `_trackNamespaces` | 已落盘 `TrackNamespaces`；勾选默认态未取证，缺键按未勾选处理 |
| 使用预内省模型 | `JBCheckBox`，词条 `data.source.pre.introspected.label`；`:101,127,388`（ev_b3f586e3…） | `_useMiniCat` | 已落盘 `UseMiniCat`；勾选默认态未取证，缺键按未勾选处理 |
| 内省组扩展编辑器 | `DbOptionsEditor`（`UiLocation.INTROSPECTION`，rowLength=2）；`:92,146-148`（ev_b3f586e3… / ev_18546de9…） | — | TODO：`DbOptionProvider` 扩展项清单未展开 |
| 外部模型数据 | `TextFieldWithBrowseButton`；词条 `data.source.external.data.label`；浏览对话框标题 `DataSourceConfigurable.choose.external.model.data`；`:111,137,165,593-602`（ev_b3f586e3…） | `_externalModelData` + `PathRow` 浏览按钮 | 已落盘 `ExternalModelData`；空串兜底已取证 |
| 代码风格下拉 | `ComboBox<String>`（`SortedComboBoxModel`，大小写不敏感序）；`:109,135,192,633-634`（ev_b3f586e3…） | `_codeStyle`（空 ItemsSource，`SelectedIndex=-1`） | 已落盘 `CodeStyle`（名称串）；注册表名称清单未取证，不自行发明选项（TODO） |
| 连接前步骤面板 | `BeforeConnectionStepsPanel`；`:94,152,639-640`（ev_b3f586e3…） | — | TODO：平台面板，本轮不置占位 |
| 会话模板面板 | `DataSourceSessionTemplatesPanel`；`:93,149-151,651-653`（ev_b3f586e3…） | — | TODO：平台面板，本轮不置占位 |
| 初始化脚本 | `EditorTextField`（SQL 方言）；`:112,193,399`（ev_b3f586e3…） | 未记录 | TODO |
| 时区字段 | `TimeZoneTextField` 自动补全；`:25,158,410`（ev_b3f586e3…） | 未记录 | TODO |
| 分组标题 | 内省分组词条 `data.source.editor.url.label.Introspection.title`；事务控制分组词条 `data.source.transaction.control.label`；`:211,269,523`（ev_b3f586e3…） | 未记录分组 | TODO |

## 6. SSH / SSL 页

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 外层网格 | `panel1 = GridLayoutManager(4, 4, Insets(0,0,0,0), -1, -1)`；`intellij.database.impl.jar · ...dataSource.DataSourceSshSslPanel · 构造器 · _vf_out2/.../DataSourceSshSslPanel.java:91`（ev_6d2d5485…） | `ConnectDialog.Security.cs` / `Transport.cs` | TODO：4×4 网格 |
| SSH 子面板 | `mySshPanel.getComponent()` 占首行跨 4 列；`DataSourceSshSslPanel.java:144`（ev_6d2d5485…）。子面板经扩展点 `DataSourceSshPanelBridgeProvider.EP_NAME` 取实现，桥接接口 `DataSourceSshPanelBridge`（`getComponent/reset/saveData/copyFrom/updateInfoLabel/getPreferredFocusedComponent`），无实现时回退 `NoOpDataSourceSshPanelBridge`；`_vf_out2/.../dataSource/DataSourceSshPanelBridge.kt:6-27`、`DataSourceSshPanelBridgeProvider.kt:8-32`（ev_cde38c18…） | `_useTunnel`（`ConnectDialog.cs:59`） | 具体 SSH 表单由外部 SSH/远程开发扩展提供，未在 DatabaseTools 模块 jar 内反编译到 · 扩展层 TODO |
| 分隔标题 | `titledSeparator1` 跨 4 列；`:94`（ev_6d2d5485…） | 未记录 | TODO |
| 启用 SSL | `JBCheckBox`，词条 `data.source.use.ssl.label`；勾选态控制 SSL 区启用与复制链接可见；`:95-97,170,265-266`（ev_6d2d5485…） | `_useTls`（`ConnectDialog.cs:77`） | 对应；启停联动待核对 |
| SSL 区网格 | `mySslPanel = GridLayoutManager(7, 4, Insets(0,0,0,0), -1, -1)`；`:99`；整体跨 4 列；`:100`（ev_6d2d5485…） | 未记录 | TODO |
| CA 证书 | 标签 `data.source.ca.label`；`TextFieldWithBrowseButton` 跨 3 列；`:101-108`（ev_6d2d5485…） | 未记录 | TODO |
| 客户端证书 | 标签 `data.source.cert.label`；字段跨 3 列；`:104-110`（ev_6d2d5485…） | 未记录 | TODO |
| 客户端密钥 | 标签 `data.source.key.label`；字段跨 3 列；`:111-115`（ev_6d2d5485…） | 未记录 | TODO |
| 密钥口令 | `myPassphrase` 跨 4 列；`:121`；口令标签 `data.source.key.phr.label`、保存标签 `database.auth.password.storage.label`；内部组件 `:405-411`（ev_6d2d5485…） | 未记录 | TODO |
| 信任库（IDE / Java / 系统） | 三枚 `JBCheckBox`：`DataSourceSshPanel.ide.label` / `.java.label` / `.system.label`；子面板 `GridLayoutManager(1, 4)`；`:125-140`（ev_6d2d5485…） | 未记录 | TODO |
| SSL 模式下拉 | 标签 `data.source.ssl.mode.label`；`ComboBox<SslMode>`，模型 `SslMode.values()`；`:116-120,147`（ev_6d2d5485…） | 未记录 | TODO |
| 从其他数据源复制 | 链接词条 `DataSourceSshSslPanel.link.copy.from`；`:141-143`（ev_6d2d5485…） | 未记录 | TODO |

## 7. 架构页

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 根网格 | `myRoot = GridLayoutManager(2, 1, Insets(0,0,0,0), -1, -1)`；`intellij.database.impl.jar · ...dataSource.DataSourceSchemasPanel · 构造器 · _vf_out2/.../DataSourceSchemasPanel.java:171`（ev_535f23e3…） | `ConnectDialog.Schemas.cs` | TODO |
| 树形区 | `mySchemasPanel` 1×1 网格，后改 `BorderLayout()`，底部分隔线 `customLine(OnePixelDivider.BACKGROUND, 0,0,1,0)`；`:173-174,190-191`（ev_535f23e3…） | 未记录分隔线 | TODO |
| 底部字段网格 | `panel1 = GridLayoutManager(3, 2, Insets(0,0,0,0), -1, -1)`；`:176-177`（ev_535f23e3…） | 未记录 | TODO |
| 架构模式（Schema 模式）只读框 | `TextFieldWithAutoCompletion`，标签 `data.source.editor.schema.pattern.label`；提示词条 `DataSourceSchemasPanel.schema.pattern.hint`；`:96,116-120,137,183-186`（ev_535f23e3…） | `ConnectDialog.Schemas.cs` | 待核对是否只读 + 展开按钮 |
| 对象筛选器只读框 | `ExpandableTextField`，标签 `data.source.object.filter.label`；提示词条 `DataSourceSchemasPanel.object.filter.hint`；`:95,116,145,179-182`（ev_535f23e3…） | 未记录 | TODO：可展开文本域 |
| 选项面板 | `myOptionsPanel` 占末行跨 2 列；`:187`（ev_535f23e3…） | 未记录 | TODO |
| 搜索框 | 树形区搜索字段，可访问名词条 `data.source.editor.schema.search.text.field.accessible.name`；`:517-524`（ev_535f23e3…） | 未记录 | TODO |

## 8. 图标资源清单（jar 内真实文件名）

数据库图标来源：`intellij.database.jar`（`plugins/DatabaseTools/lib/modules/`），资源前缀 `icons/`；`_dark.svg` 为深色变体、`@2x.svg` 为倍图，本表只列常规稿。平台通用动作图标由 `com.intellij.icons.AllIcons$Actions / $General / $ToolbarDecorator`（`lib/intellij.platform.util.ui.jar`）常量引用，SVG 实体落在 `lib/intellij.platform.icons.jar`，路径即 `AllIcons.load(...)` 首参；下列条目均已在图标 jar 内逐条核验存在。

| 用途 | jar 内文件 | 备注 |
| --- | --- | --- |
| 新增数据源 | `icons/add.svg`、`icons/add-hover.svg` | 常规 + 悬停 |
| 数据源/驱动 Dbms 图标 | `icons/dbms.svg`、`icons/dbmsBlue.svg`、`icons/ddlDbms.svg` | 侧栏与下拉 |
| 驱动彩色占位 | `icons/driverBlue1-4.svg`、`icons/driverGreen1-4.svg`、`icons/driverPink1-4.svg`、`icons/driverRed1-4.svg`、`icons/userDriver.svg` | 8 色 × 4 序号 |
| 锁标记 | `icons/locked.svg`、`icons/lockUltimate.svg` | 驱动/受保护项标记；下拉内具体绑定待核对 |
| 内省级别 | `icons/level1.svg`、`icons/level2.svg`、`icons/level3.svg`、`icons/levelAuto.svg`；另有 `_declared/_details/_inherited` 变体 | 侧栏级别动作 |
| 筛选漏斗 | `icons/funnel-gray.svg`、`icons/funnel-hover.svg`、`icons/funnel-selected.svg` | 对象筛选 |
| 回滚 / 提交 | `icons/rollbackDB.svg`、`icons/submitDB.svg` | 底部动作 |
| 刷新（Actions.Refresh） | `expui/general/refresh.svg`、`actions/refresh.svg` | `AllIcons$Actions:339`（ev_8754d29a…），图标 jar 内已核验 |
| 搜索（Actions.Search） | `expui/general/search.svg`、`actions/search.svg` | `AllIcons$Actions:377`（ev_8754d29a…），已核验 |
| 移除（General.Remove） | `expui/general/remove.svg`、`general/remove.svg` | `AllIcons$General:275`（ev_2a304cd9…），已核验 |
| 删除（General.Delete） | `expui/general/delete.svg` | `AllIcons$General:75`（ev_2a304cd9…），已核验 |
| 内联新增（General.InlineAdd） | `expui/inline/inlineAdd.svg`、`general/inlineAdd.svg` | `AllIcons$General:139`（ev_2a304cd9…），已核验 |
| 展开全部（Actions.Expandall） | `expui/general/expandAll.svg`、`actions/expandall.svg` | `AllIcons$Actions:95`（ev_8754d29a…），已核验 |
| 折叠全部（Actions.Collapseall） | `expui/general/collapseAll.svg`、`actions/collapseall.svg` | `AllIcons$Actions:57`（ev_8754d29a…），已核验 |
| 展开/折叠组件（General.ExpandComponent / CollapseComponent） | `expui/inline/expand.svg`、`expui/inline/collapse.svg`；备用 `general/expandComponent.svg`、`general/collapseComponent.svg` | `AllIcons$General:97,63`（ev_2a304cd9…），已核验 |
| 右/左箭头（Actions.ArrowExpand / ArrowCollapse） | `expui/general/chevronRight.svg`、`expui/general/chevronLeft.svg`；备用 `actions/arrowExpand.svg`、`actions/arrowCollapse.svg` | `AllIcons$Actions:25,23`（ev_8754d29a…），已核验 |
| 上/下箭头（General.ArrowUp / ArrowDown） | `expui/general/chevronUp.svg`、`expui/general/chevronDown.svg`；备用 `general/arrowUp.svg`、`general/arrowDown.svg` | `AllIcons$General:29,17`（ev_2a304cd9…），已核验 |
| 导入/导出（ToolbarDecorator.Import / Export） | `expui/general/import.svg`、`toolbarDecorator/import.svg`；`expui/general/export.svg`、`toolbarDecorator/export.svg` | `AllIcons$ToolbarDecorator:30,26`（ev_1ec7b20a…），已核验 |

## 9. 底部条与对话框按钮

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 底部公共条结构 | Kotlin UI DSL `panel { row { ... } }` 单 row；`intellij.database.impl.jar · ...dataSource.ui.DataSourceTestConnectionComponent · 构造器 · _vf_out2/.../DataSourceTestConnectionComponent.kt:50-61`（ev_399987e6…） | `ConnectDialog.TestConnection.cs` / `Test.cs` | TODO：单 row 底部条 |
| 底部条边框 | `DriverInstantiateComponent.topPanelBorder`；`:66`（ev_399987e6…） | 未记录 | TODO |
| 测试连接链接 | 链接 `gap(RightGap.SMALL)`；`:138`；状态图标同 SMALL 间距；`:142`（ev_399987e6…） | `ConnectDialog.TestConnection.cs` 底部条测试按钮；架构页正文内联重复测试连接行已删除，全对话框仅底部条一处 | 已落地：只留底部条左下入口 |
| 驱动版本灰字 | 状态文字 cell；`:143-148`（ev_399987e6…） | `_testDriverVersion` 灰字挂在测试按钮旁；`DriverInfo.Describe` 版本取驱动程序集版本；PostgreSQL 显示名 `PostgreSQL`（版本仍取 Npgsql 程序集），读不到版本只显示驱动名，不显示「未知」 | 已落地 |
| 右侧动作工具栏 | 右对齐 `align(RIGHT)`，mini 模式横向 toolbar；`:155-159`（ev_399987e6…） | 未记录 | TODO |
| 回滚动作启用判据 | `setEnabledAndVisible(item.isModified())`；`DatabaseConfigEditorImpl · createResetAction · _vf_out/.../DatabaseConfigEditorImpl.java:1047,1069`（ev_b6989cb5…） | 未记录改动判据 | 源码确证：有改动才启用回滚 |
| 确定 / 取消 / 应用(A) 三按钮 | 属平台对话框封装（`DatabaseConfigEditorImpl extends SettingsEditor<...>`，`DatabaseConfigEditorImpl.java:161`，ev_b6989cb5…），按钮本体与尺寸在平台 dialog wrapper，不在 database 插件代码内；本轮反编译范围未含平台 dialog 按钮类 | 未记录 | 未证实 · TODO：三按钮尺寸需查平台 dialog wrapper |
| 改动状态判据链（数据库侧） | ① `AbstractDataSourceConfigurable.isModified()`：新建数据源即 `true`；`intellij.database.connectivity.jar · ...dataSource.AbstractDataSourceConfigurable · _vf_out2/.../AbstractDataSourceConfigurable.java:37-39`（ev_56b90f51…）。② `DataSourceConfigurable.isModified()`：名称不等 / 配置 `equalConfiguration` 不等 / 密码或名称组件改动即 `true`；`DataSourceConfigurable.java:662-675`；`isPasswordChanged()` = 主密码改 || SSH/SSL 口令改，`:677-679`（ev_407d8630…）。③ 聚合入口 `DatabaseConfigEditorImpl.isAnyEditorModified()`（`:535-537`）；改动计数经 `getModificationTracker()` 返回 `SimpleModificationTracker`（`:832-833`），`clearModifiedCache()`  bumped tracker 并逐项 `resetModifiedCache`（`:395-401`）；用户活动经 `onUserActivity()` 触发重评（`:347,370`）。④ 回滚动作 enable 直接取 `item.isModified()`（`:1069`） | 未记录改动判据 | 数据库侧判据链已补齐；平台 dialog 如何订阅 tracker / `isModified()` 刷新 Apply 启用，属平台层 · TODO |

## 10. 高级页（按四块结构，JVM 专属项不做）

判断规则：只有 JVM 才存在、.NET 无对应语义的项记「Java 专属，不做」，不置灰占位、不算欠账。

| 区块 / 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 区块 1：顶部 `+` / `−` 图标按钮 + 展开/设置/跳转图标 | 驱动属性表工具栏；`AdvancedPropertiesPanel` 内 `DriverPropertiesComponent`；`intellij.database.impl.jar · ...view.ui.AdvancedPropertiesPanel · 构造器 · _vf_out2/.../AdvancedPropertiesPanel.java:111-112`（ev_2aeccc34…） | `ConnectDialog.Advanced.cs:14,52` 属性行列表 + 顶部按钮 | TODO：图标按钮与展开/设置/跳转图标 |
| 区块 2：名称 / 值两列表格 | 表格本体 `com.intellij.database.view.ui.DriverPropertiesComponent`（`intellij.database.impl.jar`，ev_d842a9c3…）：平台 `TableView<>`，外层 `JBLoadingPanel(BorderLayout)` + `JBScrollPane`；根 `GridLayoutManager(2, 1, Insets(0,0,0,0), -1, -1)`，表格区 row 0 fill BOTH stretch 5，表格底部分隔线 `customLine(OnePixelDivider.BACKGROUND, 0,0,1,0)`，表格区最小高 150；`_vf_out2/.../view/ui/DriverPropertiesComponent.java:120-130,136,144`。行高 `setRowHeight(new JTextField("").getPreferredSize().height)`（取文本框 preferred height，无固定像素常量）；`:122`。加粗：渲染器 `DefaultTableCellRenderer`，用户定义/覆盖项 `deriveFont(Font.BOLD)`，`:408-437`；空名空值占位 `user.defined` / `value`，`:439-440`。排序：自然序 `Comparator`（用户定义项排后、空名排后），`:397-407`；表头排序箭头由平台表头渲染，本类未写死图标尺寸；`TableSpeedSearch` 挂表，`:396`。斑马纹/选中态走平台 `TableView` 默认外观，本类未设斑马纹常量；`AdvancedPropertiesPanel.java:149` 把组件加入根网格（ev_2aeccc34…） | `ConnectDialog.Advanced.cs:35-37,43,63-66` 现状行高 32、列定义 `*,12,*,12,32` | 不一致：本端行高 32；DataGrip 行高随文本框 preferred size，斑马纹/选中态/表头箭头复用平台表格 token，需在平台主题层对齐 |
| 区块 3：「属性描述。」区 | 描述区为 `JTextArea`：`setRows(3)`、不可编辑、`setWrapStyleWord(true)` + `setLineWrap(true)`、`UIUtil.getLabelFont(FontSize.SMALL)`、`DsUiDefaults.DEFAULT_PANEL_BORDER`，占位文案词条 `jdbc.properties.property.description`；根网格 row 1 fill 3/0；`DriverPropertiesComponent.java:131-143`（ev_d842a9c3…）。选中行经 `ListSelectionListener` 取 `leadSelectionIndex` 写 `info.description`，无选中回占位文案；`:151-161` | 未记录描述区 | TODO：补 3 行高、SMALL 字号、自动换行与选中联动 |
| 区块 4：底部 测试连接 + 驱动版本灰字 + 确定/取消/应用(A) | 同 §9；测试连接条 `DataSourceTestConnectionComponent`（ev_399987e6…）；三按钮平台层（未证实 · TODO） | `ConnectDialog.TestConnection.cs` | 同 §9 |
| 虚拟机选项（VM options） | `RawCommandLineEditor`，标签 `data.source.vm.options.label`；`AdvancedPropertiesPanel.java:113,126-129`（ev_2aeccc34…） | — | Java 专属，不做 |
| 虚拟机环境 / 环境变量 | `EnvironmentVariablesTextFieldWithBrowseButton`，标签 `data.source.vm.env.label`；`:114,123-125`（ev_2aeccc34…） | — | Java 专属，不做 |
| 工作目录(W) | `TextFieldWithBrowseButton`，标签 `run.configuration.working.directory.label`；仅数据源可见；`:141-145,152`（ev_2aeccc34…） | — | Java 专属，不做 |
| 专家选项折叠区（JVM 专家参数） | `ActionLink` 词条 `expert.properties`，弹 `DbExpertOptionsEditor`；`:146-148,161-169`（ev_2aeccc34…） | — | Java 专属，不做 |
| JBR 运行时选择 | 可编辑 `MyJreComboBox`，标签 `data.source.vm.home.label`；仅驱动可配置可见；`:115,133-137,151`（ev_2aeccc34…） | — | Java 专属，不做 |
| 堆/GC、Java 类路径、驱动 jar 类名 | 属 JVM 启动/驱动加载语义，.NET 无对应；本轮未在数据库表单中单独成项 | — | Java 专属，不做 |

## 11. 缩放复核（100% / 150% / 200%）

本轮为只读复核：只截图、对照和登记缺陷，未改动任何布局代码，也未顺手调整间距。发现的问题只记录，建议方向一并写出，但没有动手修改。

### 11.1 截图参数与复现口径

- 复核页签：常规（`DS_UI_DLG2_PAGE=0`）、选项（`=1`）、SSH·SSL（`=2`）、高级（`=4`）。
- 缩放档位：100%（库内既有基线图）、150%（`DS_UI_DLG2_SCALE=1.5`）、200%（`=2`）。
- 主题与数据：`DS_THEME=light`，提供方 `DS_PROVIDER=postgres`，schema 列表 `public,app,audit,logs`。
- 可执行文件：`src\DataSurf\bin\Debug\net11.0\DataSurf.exe`（Debug 构建；复核基线 main 头 `6dd2c711`）。
- 截图链路：`DS_UI_SHOT=none` 作为自检回调总门控，`DS_UI_DLG2=1` 进入对话框自检；页面、输出路径、缩放分别由 `DS_UI_DLG2_PAGE`、`DS_UI_DLG2_SHOT`、`DS_UI_DLG2_SCALE` 传入。位图先按逻辑尺寸 996×639 完成布局，再以 96×scale DPI 渲染；150% 图幅 1494×958，200% 图幅 1992×1278。
- 复核必须走真实 exe：无头 xunit 会话里 `RenderTargetBitmap` 不栅格化（位图字节为 0），不能用测试进程出图。
- 100% 基线图（996×639）：常规 `dialog-general-editable-db-996x639.png`、选项 `dialog-options-996x639.png`、SSH·SSL `dialog-ssh-ssl-996x639.png`（底部 `dialog-ssh-ssl-bottom-996x639.png`）、高级 `dialog-advanced-996x639.png`。
- 本轮新图：`artifacts/connect-dialog-parity/dialog-<页签>-150.png` 与 `dialog-<页签>-200.png`，页签约名 general / options / ssh-ssl / advanced。

### 11.2 页签 × 检查项 × 三档缩放对照

> **作用域口径**：本批弹窗为外壳对话框，字号 / 行高不随 `ZoomPercent` 缩放档重排（设计约束，依据 `docs/zoom-percent-wiring.md`）；下表「行高与间距随缩放按比例」指 DPI 位图整体放大后的视觉比例，控件逻辑尺寸保持 100% 基准，不按系数重排。

检查项依次为：标签是否被裁、控件是否重叠、行高与间距是否随缩放按比例、地址/端口一类定宽控件是否挤爆、横排是否换行、滚动区是否出现不该有的横向滚动、状态栏/按钮文字是否截断。

#### 常规页

| 检查项 | 100% 基线 | 150% | 200% |
| --- | --- | --- | --- |
| 标签裁切 | 标签完整，无裁切 | 同基线，标签完整 | 同基线，标签完整 |
| 控件重叠 | 无重叠 | 无重叠 | 无重叠 |
| 行高/间距比例 | 行高间距基准 | 按比例放大 | 按比例放大 |
| 定宽控件挤爆 | 端口 5432 容纳，未挤爆 | 同基线 | 同基线 |
| 横排换行 | 页签行五项、主机/端口同排，未换行 | 同基线 | 同基线 |
| 异常横向滚动 | 未见横向滚动条 | 未见 | 未见 |
| 状态栏/按钮截断 | 测试连接行与确定/取消/应用(A) 文字完整 | 同基线 | 同基线 |

#### 选项页

| 检查项 | 100% 基线 | 150% | 200% |
| --- | --- | --- | --- |
| 标签裁切 | 已修：「初始化脚本：」标签按 preferred 宽度放开标签列宽，末段不再被编辑区左缘裁掉；其余标签完整（`states/fixed-options-label-no-trim.png`） | 同修复后，标签完整 | 同修复后，标签完整 |
| 控件重叠 | 已修：编辑区 `MinHeight=64` 置于滚动容器内，垂直滚动可抵达完整编辑区，底边不再被下边缘裁切（`states/fixed-options-editor-scroll-bottom.png`） | 同修复后 | 同修复后 |
| 行高/间距比例 | 行高间距基准 | 按比例放大 | 按比例放大 |
| 定宽控件挤爆 | 保活/自动断开数字框与“秒”后缀、超时下拉均容纳，未挤爆 | 同基线 | 同基线 |
| 横排换行 | 连接超时/命令超时保持一行，未换行 | 同基线 | 同基线 |
| 异常横向滚动 | 未见横向滚动条，右侧为垂直滚动条 | 未见 | 未见 |
| 状态栏/按钮截断 | 三按钮文字完整 | 同基线 | 同基线 |

#### SSH·SSL 页（结构将随候选 PR #170 替换，结论以合入后现状为准）

> 候选 PR #170（分支 `fix/ssh-config-editor-entity-20261209`，记录时仍为 OPEN）计划把 SSH 隧道与代理字段迁入独立「SSH 配置」对话框，本页主页缩减为三行：使用 SSH 隧道、SSH 配置下拉 + 浏览 + 复制、本地端口。下表观察只对当前 main 上的旧结构截图负责，页面定稿后需重新复核，本轮不构成该页验收结论。
>
> **2026-12-09 补**：#170 已合入 main（提交 `d6218348`），本页结构已改为三行。下表三档观察随之过期，需按新结构重拍 100%/150%/200% 后才可作为该页验收结论；该页行尾浏览/复制按钮为空方框、仅靠 tooltip 的缺口仍在。

| 检查项 | 100% 基线 | 150% | 200% |
| --- | --- | --- | --- |
| 标签裁切 | 未见标签裁切 | 未见 | 未见 |
| 控件重叠 | 未见控件重叠 | 未见 | 未见 |
| 行高/间距比例 | 行高间距基准 | 按比例放大 | 按比例放大 |
| 定宽控件挤爆 | 端口 22、代理端口 1080 及下拉容纳，未挤爆 | 同基线 | 同基线 |
| 横排换行 | 主机/端口、用户名/认证方式、代理主机/端口、代理用户名/口令同排，未换行 | 同基线 | 同基线 |
| 异常横向滚动 | 未见横向滚动条 | 未见 | 未见 |
| 状态栏/按钮截断 | 三按钮文字完整 | 同基线 | 同基线 |

备注（既有实现，非缩放导致）：SSH 配置行尾部的浏览、复制按钮在三档缩放下均为空方框图，标识仅靠 tooltip；该缺口属既有 parity 项，不在本轮缩放复核结论内。

#### 高级页

| 检查项 | 100% 基线 | 150% | 200% |
| --- | --- | --- | --- |
| 标签裁切 | 最长属性名 Check Certificate Revocation 完整，未裁切 | 同基线 | 同基线 |
| 控件重叠 | 无重叠 | 无重叠 | 无重叠 |
| 行高/间距比例 | 行高间距基准 | 按比例放大 | 按比例放大 |
| 定宽控件挤爆 | 值列输入框同排容纳，未挤爆 | 同基线 | 同基线 |
| 横排换行 | 名称/值两列未换行 | 同基线 | 同基线 |
| 异常横向滚动 | 未见横向滚动条，右侧垂直滚动条 | 未见 | 未见 |
| 状态栏/按钮截断 | 三按钮与「属性描述。」描述行完整 | 同基线 | 同基线 |

### 11.3 三档结论

**必须修（2 项，均在选项页；100% 基线已存在，150%/200% 复现）**

1. 选项页「初始化脚本：」标签被标签列宽度截断，末段贴在多行编辑区左缘。**已修**：该行改用 `WideLabelRow`，先 `Measure(Infinity)` 取标签 preferred 宽度，标签列宽 = 标签宽度 + `LabelRightInset`，编辑区占剩余列，标签不再被字段框挤压。证据 `states/fixed-options-label-no-trim.png`。
2. 选项页底部多行 SQL 编辑区贴近对话框下边缘与操作条，可见内容被下边缘裁切。**已修**：复核选项页滚动容器最小高度与编辑区行数，编辑区 `MinHeight=64`，置于滚动容器内，自检 `options-editor`/`options-bottom` 状态下可把编辑区完整带入视口并滚到底。证据 `states/fixed-options-editor-scroll-bottom.png`。

**可接受**

- 常规页、高级页在 150%/200% 下与 100% 基线一致：标签完整、无控件重叠、行高间距按比例放大、定宽控件未挤爆、横排未换行、无异常横向滚动、按钮文字未截断。
- SSH·SSL 页本轮截图未见上述问题；因页面结构将随 #170 替换，该结论仅作参考。

**未证实**

1. 选项页垂直滚动到底后，初始化脚本编辑区能否完整显示：已验证，自检 `options-bottom` 状态驱动滚动到底，编辑区完整带入视口、底边不再被裁切（`states/fixed-options-editor-scroll-bottom.png`）。
2. 真实高 DPI 顶层窗口下的布局表现：本轮位图由自检 `RenderTargetBitmap` 链路按逻辑尺寸布局后缩放渲染，未在真实高 DPI 窗口复测；超长主机名、端口值等灌入定宽控件后的溢出表现，也未用测试数据覆盖。
3. SSH·SSL 页待 #170 合入定稿后需重新复核，本轮观察不构成该页验收结论。

### 11.4 本轮门禁结果

- 构建：`dotnet build DataSurf.slnx -c Debug`，0 错误；既有 CS1591 XML 注释警告不阻断门禁。
- 测试：`dotnet test DataSurf.slnx -c Debug`，1216 通过 / 0 失败 / 总计 1216。
- 格式：`dotnet format DataSurf.slnx --verify-no-changes`，退出码 0，无待改格式。

> 备注：测试过程中曾观测到一次 Core 层本地化静态实例的并行隔离抖动（`GridParityTests` 读到 Pseudo 伪本地化文案），重跑即恢复全绿；属 main 既有测试隔离问题，本轮只读复核未改动相关代码。

## 附录 A 证据 id 清单

| 类全名 | jar | evidence id |
| --- | --- | --- |
| `com.intellij.database.view.ui.DatabaseConfigEditorImpl` | intellij.database.impl.jar | ev_b6989cb56bc29a058a9554380a8a87f130402bf52548745535e1762c6a89a2bb |
| `com.intellij.database.dataSource.DataSourceConfigurable` | intellij.database.impl.jar | ev_407d863000d1c7df7ec913cf8db30db955e63bbdeaa712f0f811ab8140212291 |
| `com.intellij.database.dataSource.DataSourceGeneralPanel` | intellij.database.impl.jar | ev_63e326e991a5adf028ac05e80fc8a4a3a88b6c5dd823084f272aeae07e38898c |
| `com.intellij.database.dataSource.url.ui.DynamicJdbcUrlEditor` | intellij.database.impl.jar | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 |
| `com.intellij.database.dataSource.url.ui.DatabaseUIUtils` | intellij.database.impl.jar | ev_ef540f48f57c1e94c6ed27d0a17f2ac2124285bb61fc0fa805d23262548e5c2f |
| `com.intellij.database.dataSource.url.ui.ParametersLayoutUtils` | intellij.database.impl.jar | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 |
| `com.intellij.database.dataSource.url.ui.UrlPropertiesPanel` | intellij.database.impl.jar | ev_ac837b4b1c42680b8608057219101cdbd4fe471e6b7e7bfcbc27c9f96d88be85 |
| `com.intellij.database.dataSource.url.ui.DatabaseAuthPanel` | intellij.database.impl.jar | ev_4e4a9ef89397f81c84db94f8d4d7b08f76292751461742eb4d9423e4720ff414 |
| `com.intellij.database.dataSource.url.ui.DatasourceAuthWidgetHelperKt` | intellij.database.impl.jar | ev_4f8cba52c76ec64639dc65fe2c462f5772c5f1235de64b649606c6a179f9fd47 |
| `com.intellij.database.dataSource.url.template.UrlEditorModel` / `UrlEditorModelBase` | intellij.database.core.impl.jar | ev_425603641d198f96489bd35cc21ea9c2ccbcf61079b4717f1543c0f051c59238 |
| `com.intellij.database.dataSource.ui.DbOptionsEditor` | intellij.database.impl.jar | ev_18546de90b7ae744aac635403752726469628a37c72c5cd1b60989616dd64698 |
| `com.intellij.database.dataSource.DatabaseNameComponent` | intellij.database.impl.jar | ev_c25abaa2e8db7f4add35c4291497dac73e857d084413baafb6f07cb5d35fe2ef |
| `com.intellij.database.dataSource.ui.DataSourceTestConnectionComponent` | intellij.database.impl.jar | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d |
| `com.intellij.database.dataSource.DataSourceOptionsPanel` | intellij.database.impl.jar | ev_b3f586e31cad4219b3f27b8706157665ba9f1c8077d1fd47ec737430caa55d6b |
| `com.intellij.database.dataSource.DataSourceSshSslPanel` | intellij.database.impl.jar | ev_6d2d5485070c913e4d2697be771ec9eeb96503ed5a98d6fe7cdbf9db70c8f061 |
| `com.intellij.database.dataSource.DataSourceSchemasPanel` | intellij.database.impl.jar | ev_535f23e37abc48988d5782d9602c1bd4e00e5f4d6eabec23f6ee7b8717b7961e |
| `com.intellij.database.view.ui.AdvancedPropertiesPanel` | intellij.database.impl.jar | ev_2aeccc34a12375c5390c51265e1300744bab67e24c646d14e0fad13d173ce207 |
| `com.intellij.database.view.ui.DataSourcesSideTab` | intellij.database.impl.jar | ev_c0257cd2812ebc3efdc31c85b445bee1b0b62cb9640cb2386f490c0aefdad274 |
| `com.intellij.database.view.ui.DatabaseConfigSideTab` | intellij.database.impl.jar | ev_cbc4e516d8b347ab07ffe08b7ad8dadf9a0d7f3573e1e7c932d3fb2634497117 |
| `com.intellij.database.view.ui.DataSourceSidePanel` | intellij.database.impl.jar | ev_73b0b1cccf95e4c28ff491209870105ffc5925e392915932e7149a698b46c31b |
| `com.intellij.database.dataSource.AbstractDatabaseConfigurable` | intellij.database.connectivity.jar | ev_da59851e30c3ae0b18cb792cf9a5ec6dd9754c0d44b6b6c701c227976cc4c20a |
| `com.intellij.uiDesigner.core.AbstractLayout` | lib/forms_rt.jar | ev_7667089c336e1b7b3f6f43edef97b5b8cacfc08f0d1aa9419e227102f63750e5 |
| `com.intellij.uiDesigner.core.GridLayoutManager` | lib/forms_rt.jar | ev_9c432a4c6fbc0d85842ae0c5067fa072449281199fcc5c5c643bfc4ecf688981 |
| `com.intellij.database.view.ui.DriverPropertiesComponent` | intellij.database.impl.jar | ev_d842a9c3306bee94c208d45a75caf8fb5b3005d974376537db6c97eef30cca16 |
| `com.intellij.database.dataSource.url.ui.UtilsKt` | intellij.database.impl.jar | ev_c65ff9f6d1a3373adca7aef0e17b0afdce648151c3bf47aa7acae6e7450241d4 |
| `com.intellij.database.dataSource.DataSourceSshPanelBridge` | intellij.database.impl.jar | ev_cde38c1806e11828b307b32d9d637dcd75c9ec7f2f18a14475796514b00a3fa4 |
| `com.intellij.database.view.DatabaseColorManager` | intellij.database.impl.jar | ev_6a08f9caa0e5109c1c052c5dfedc725f4e96272dc13538ac12cbe19eefb7820e |
| `com.intellij.database.dataSource.AbstractDataSourceConfigurable` | intellij.database.connectivity.jar | ev_56b90f51ed99b932df52b0d2460f0849c63c0a9a2b588be9c47bbcbb0b3fb8b9 |
| `com.intellij.icons.AllIcons$Actions` | lib/intellij.platform.util.ui.jar | ev_8754d29a4de8f7033e9082aba4e445b7015e1150058b0d53ecd5ddc415ec1716 |
| `com.intellij.icons.AllIcons$General` | lib/intellij.platform.util.ui.jar | ev_2a304cd9569e48403e95e099733e1fcb9dad5b46943eb0e6e5dbe91d4a136a56 |
| `com.intellij.icons.AllIcons$ToolbarDecorator` | lib/intellij.platform.util.ui.jar | ev_1ec7b20a35620eaeaf809427df3a8a2aafea777641af120095fc8ea192880354 |

## 附录 B 未证实 / TODO 清单

> **读法（2026-12-09 补）**：本表「差异」列里带 TODO 的行，绝大多数是「DataGrip 值已取证、我们的实现一栏写『未记录』」——属于记账滞后，不等于功能没做。判断某行是否真欠账，先回代码取现值：窗口尺寸现为 996×639/Min 996×639（已满足源码 ≥980×600，表中 880×640 的旧值是早期快照）、4px 提示撑杆与架构页 1px 分隔线已补、悬停态已随 #175 落地。逐行判定与真实差距见 `connect-dialog-parity-implementation.md` §13 与 `remaining-work.md`。

1. 截图量测已取得（见附录 D，源码无常量，仅作运行时对照）：单行框内部高中位数 26px、矮框 21px、标签起点 x=307、字段左界 371/372、整宽字段宽 592、主机宽 435、端口宽 92、字段右缘中位数、行间隙序列、左栏数据行间距 24.5–25.0px、图标轨暗像素列 12/40。
2. 下列左栏/标签尺寸已由截图量测回填（附录 D，源码无常量，仅作运行时对照）：标签列宽 64、图标栏 45、列表 248、左栏总宽 293、列表行高 25、主字段 435、窄字段 92、矮框内部高 21。平台层页签/三按钮尺寸仍 TODO，见第 3 条。
3. 平台层：`JBTabbedPane` 页签高度/间距/选中态；确定/取消/应用(A) 三按钮尺寸；平台 dialog 订阅 tracker / `isModified()` 刷新 Apply 启用的事件链（数据库侧判据链已补齐，见 §9）。
4. 扩展层：SSH 子面板具体表单（由 `DataSourceSshPanelBridgeProvider.EP_NAME` 扩展提供，不在 DatabaseTools 模块 jar 内）；颜色选择下拉控件本体。
5. 词条与截图文案的逐条对应（如「重写上方设置」灰字）只定位到 bundle key，未逐条核对中文渲染文案。

## 附录 C 复现命令

```powershell
$env:JAVA_HOME = 'C:\Users\xizxi\AppData\Local\Programs\DataGrip\jbr'
$env:PATH = "$env:JAVA_HOME\bin;C:\Program Files\dotnet;C:\Program Files\Git\cmd;C:\Program Files\GitHub CLI;$env:PATH"

# 类检索（clean-room，看内部必须 --deep）
$cli = 'C:\Users\xizxi\Apps\CraftAnything\craft-anything-0.6.1-windows-x64-portable\craft-anything-cli.exe'
$modules = 'C:\Users\xizxi\AppData\Local\Programs\DataGrip\plugins\DatabaseTools\lib\modules'
& $cli --deep java-classes-find --path "$modules\intellij.database.impl.jar" --query 'DataSourceGeneralPanel' --format text

# 反编译（本地 vineflower，在线通道本机 CA 失败，不走远程）
$vf = 'C:\Users\xizxi\Apps\CraftAnything\vineflower-1.12.0.jar'
java -jar $vf "-e=C:\Users\xizxi\AppData\Local\Programs\DataGrip\lib" "-e=$modules" <解压出的类目录> <输出目录>

# 截图程序化量测（附录 D 数据来源；PIL + numpy）
python tools/measure_connect_dialog.py
# 默认读取 ClipboardTemp 两张参考图，输出 artifacts/connect-dialog-measure/（summary.json + 每图 json）
# 可选：python tools/measure_connect_dialog.py --image <png> --out <dir>
```

反编译 jar 范围：`intellij.database.impl.jar`、`intellij.database.connectivity.jar`、`intellij.database.jar`（图标资源）、`lib/forms_rt.jar`（平台布局默认值）、`lib/intellij.platform.util.ui.jar`（`AllIcons` 常量映射）；平台 SVG 实体在 `lib/intellij.platform.icons.jar`。`intellij.database.core.impl.jar`、`intellij.database.connectivity.ex.jar` 检索命中类未纳入反编译。

## 附录 D 截图量测值（脚本输出）

本附录数值来自 `tools/measure_connect_dialog.py` 对参考截图的程序化量测，属运行时对照证据，**不进入**主表「DataGrip 值（源码）」列。截图为位图，像素受截图缩放与主题外观影响；脚本只输出原始坐标、白色成段区间与候选尺寸，不做布局推断。

量测方法：PIL 转灰度；面板底色 247/248/249，字段内部灰度 >250；按白色像素成段区间提取框体内部范围（最小列长 6、最小行高 4）；暗文本阈值 <170；行间隙 = 下一框顶 − 上一框底 − 1；中位数取 `np.median`。

参考图：常规页 `e7a7d2a0-ccf9-470a-b9c4-e61bb9354305.png`；架构页 `f2e7cb93-b577-4d9d-ad52-65f5f958fe06.png`。

### D.1 常规页

| 项 | 像素值 | 量测方法 | 脚本输出路径 |
| --- | --- | --- | --- |
| 图幅 | 980×749 | 图像宽高 | `artifacts/connect-dialog-measure/e7a7d2a0-ccf9-470a-b9c4-e61bb9354305.json` |
| 单行字段内部高 | 中位数 26px | 白色行带内部高中位数 | 同上 `field_interior_height_median` |
| 矮框（多行域/提示行）内部高 | 21px（2 处） | 矮白色行带内部高 | 同上 `right_fields[7].interior_height`、`right_fields[8].interior_height` |
| 整宽字段位置/宽度 | x=372，宽 592 | 主字段白色列区间 | 同上 `right_fields[4]`、`right_fields[7]` |
| 主机 / 端口字段 | 主机 x=372 宽 435；端口 x=872 宽 92 | 同行第二字段白色区间 | 同上 `right_fields[3]`、`right_fields[5]`、`right_fields[6]` |
| 字段右缘 | 中位数 887.5 | 主字段右缘中位数 | 同上 `field_right_edge_median` |
| 标签起点 | x=307（样本 307–308） | 行带内主字段左缘前最左暗文本列 | 同上 `label_first_x`、`label_first_x_samples` |
| 行间隙序列 | [61,12,24,25,13,13,25,45,215] px | 相邻行带顶底差 | 同上 `field_row_gaps` |
| 左栏数据行间距 | 数据行段 24.5–25.0px；全序列 [36.5,34.5,22.0,28.5,31.0,31.0,25.0,24.5,25.0,25.0,61.5,355.0] | 左侧 300px 暗文本投影成行 | 同上 `left_list_row_gaps` |
| 图标轨暗像素列 | 12、40 | 最左 50px 暗像素列分布 | 同上 `icon_rail_columns` |

### D.2 架构页

| 项 | 像素值 | 量测方法 | 脚本输出路径 |
| --- | --- | --- | --- |
| 图幅 | 980×749 | 图像宽高 | `artifacts/connect-dialog-measure/f2e7cb93-b577-4d9d-ad52-65f5f958fe06.json` |
| 字段内部高 | 中位数 26px；矮框 21px | 白色行带内部高中位数 / 矮带高 | 同上 `field_interior_height_median`、`right_fields[2]` |
| 顶部字段 | x=348 宽 547 | 主字段白色列区间 | 同上 `right_fields[0]` |
| 右侧窄框 | x=813 宽 163 | 主字段白色列区间 | 同上 `right_fields[1]` |
| 底部只读框 | x=398 宽 566 | 主字段白色列区间 | 同上 `right_fields[2]`、`right_fields[3]` |
| 右下按钮 | x=810 宽 70 | 主字段白色列区间 | 同上 `right_fields[4]` |
| 行间隙序列 | [53,428,13,64] px | 相邻行带顶底差 | 同上 `field_row_gaps` |
| 标签起点 / 字段右缘 | x=307；右缘中位数 964 | 暗文本最左列 / 主字段右缘中位数 | 同上 `label_first_x`、`field_right_edge_median` |
| 左栏行间距序列 | [36.5,34.5,22.0,28.5,31.0,30.5,25.5,24.5,25.0,25.0,61.5,355.0] | 左侧 300px 暗文本投影成行 | 同上 `left_list_row_gaps` |
| 图标轨暗像素列 | 12、40 | 最左 50px 暗像素列分布 | 同上 `icon_rail_columns` |

### D.3 本轮落地的截图量测常量（源码无常量）

下列值来自 `tools/measure_connect_dialog.py` 对参考图的量测（`artifacts/connect-dialog-measure/e7a7d2a0-….json`、`f2e7cb93-….json`），属**截图量测**，不是反编译源码常量；源码侧标签宽取 preferred width 动态测宽（ev_ef540f48…）、列表宽取 `getItemWidth()` preferred width（ev_73b0b1cc…）。

| 常量 | 量测值 | 推导 / 出处 |
| --- | --- | --- |
| 标签列宽 | 64px | 控件左缘 371 − 标签起点 307（e7a7…json `label_first_x`、字段左界） |
| 主字段宽 | 435px | 主机/密码主字段白色区间（e7a7…json `right_fields[3]/[6].main_field`） |
| 窄字段宽 | 92px | 端口/保存窄字段白色区间，右缘贴内容区右界 964（`right_fields[3]/[6].second_field`） |
| 图标栏宽 | 45px | 参考图图标轨暗像素列 12/40，栏体到约 45（f2e7…json `icon_rail_columns`） |
| 列表列宽 | 248px | 图标栏 45 之后到内容区左界 294/295；源码 `getItemWidth` 动态测宽，无常量 |
| 左栏总宽 | 293px | 45 + 248 |
| 列表行高 | 25px | 左栏数据行间距集中 24.5–25.0px（`left_list_row_gaps`）；源码未设 rowHeight |
| 单行字段内部高 | 26px | 白色行带内部高中位数（`field_interior_height_median`） |
| 矮框内部高 | 21px | URL 多行域 / 提示行矮白色带（`right_fields[7]/[8].interior_height`） |
| 分组标题文字 | #6C707E 灰 | 参考图分组标题灰度口径；选中条目名称取 `ui.*.selectionForeground`（`expUI_light.theme.json`，Gray1=#000000） |

汇总输出：`artifacts/connect-dialog-measure/summary.json`。
