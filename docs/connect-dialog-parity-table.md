# 数据源对话框整窗对照表（DataGrip 取证 → DataSurf 实现）

口径：本表只填在 DataGrip 反编译源码里读到的值；取不到的项标「未证实 · TODO」，不用截图量值反填源码。截图量值仅在「差异」列作对照，不进入「DataGrip 值」列。

判断规则：只有 JVM 才存在、.NET 上无对应语义的项，状态记「Java 专属，不做」，不写差异、不算欠账，也不用置灰假控件占位。

证据引用格式：`jar 名 · 类全名 · 方法/字段 · 反编译文件:行号`，行号以本机反编译产物为准；每条附 evidence id（见文末「附录 A 证据 id 清单」）。反编译产物目录：`C:\Users\xizxi\Apps\CraftAnything\_vf_out`（外壳类）、`C:\Users\xizxi\Apps\CraftAnything\_vf_out2`（其余类）。

## 1. 外壳与左侧列表

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 根面板布局 | `BorderLayout`；外壳类构造器，`intellij.database.impl.jar · com.intellij.database.view.ui.DatabaseConfigEditorImpl · 构造器 · _vf_out/.../DatabaseConfigEditorImpl.java:198`（ev_b6989cb5…） | `ConnectDialog.cs` 代码建窗，未见显式根布局记录 | 未接线记录，需实现方核对 |
| 窗首选尺寸下限 | 宽 ≥ 980、高 ≥ 600（`Dimension` 取 max）；同文件 `:217-218`（ev_b6989cb5…） | `ConnectDialog.cs:170-173` 窗 880×640、Min 760×520 | 不一致：DataGrip 下限 980×600；本端现状 760×520，待对齐 |
| 右栏容器 | `NonOpaquePanel(new BorderLayout(0, 5))`，垂直 gap 5；`:200`（ev_b6989cb5…） | 未记录 | TODO：补右栏 gap 5 |
| 左右分栏 | `OnePixelSplitter(false, 0.3F)`，左栏占比 0.3；`:211`；分隔线 `Borders.customLine(JBColor.border(), 1,0,0,0)`；`:214`（ev_b6989cb5…） | `ConnectDialog.List.cs` 现有左右分区 | 比例/分隔线粗细待按 0.3 与 1px 核对 |
| 左栏数据源列表 | 列表由 `DataSourcesSideTab` 构建，基类 `DatabaseConfigSideTab`；`DatabaseConfigSideTab.java:91,203-204`（ev_cbc4e516…、ev_c0257cd2…） | `ConnectDialog.List.cs` | 结构对应；渲染细节见下两行 |
| 列表项宽度 | 动态测量：`DataSourceSidePanel.getItemWidth()` 取渲染组件 preferred width，无固定像素常量；`intellij.database.impl.jar · ...view.ui.DataSourceSidePanel · getItemWidth · _vf_out2/.../DataSourceSidePanel.java:118-122`（ev_73b0b1cc…）；`setMinimumWidth` 落到视口 `Dimension(w, -1)`；`:132-133` | 未记录固定列宽 | 未证实：截图口径「列表宽 248、左栏总宽 294」在源码中无常量，TODO 运行时量取复核 |
| 列表图标占位 | 空图标 `EmptyIcon.create(16,16)` 经 `JBUIScale.scaleIcon`；`DataSourceSidePanel.java:320`（ev_73b0b1cc…） | 未记录 | TODO：图标基准 16×16 |
| 列表图标边距 | 图标组件边框 `Borders.empty(0, 15, 0, 3)`（左 15 右 3）；`:326`；选中区 `JBUI.insets(0, 8)`；`:328`；文本边框 `Borders.empty(2)`；`:335`（ev_73b0b1cc…） | 未记录 | TODO：补图标/文本/选中内边距 |
| 列表行高 | 源码未设固定 rowHeight；行高由渲染组件 preferred height 决定，`DataSourceSidePanel` 内无 `setRowHeight`/高度常量（ev_73b0b1cc…） | 未记录固定行高 | 未证实 · TODO：截图行高值在源码无依据，需运行时量取 |
| 图标栏宽 45 | 未在上述类中读到 45px 图标栏常量；待查 `DataSourceSidePanel$MyGroupedItemsListRenderer` 与平台列表渲染 | 未记录 | 未证实 · TODO |

## 2. 顶部行（名称 / 颜色 / 注释）

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 名称输入框 | `JPanel(GridLayoutManager(行数, 6, JBUI.emptyInsets(), -1, -1))`；`intellij.database.impl.jar · ...dataSource.DatabaseNameComponent · 构造器 · _vf_out2/.../DatabaseNameComponent.kt:75`（ev_c25abaa2…） | `ConnectDialog.General.cs` / `ConnectDialog.Form.cs` 名称框 | 布局网格 6 列；本端列数待核对 |
| 名称标签列宽 | 标签宽 = 标签自身 preferred width（动态测量）；`rebuildLayout()`，`DatabaseNameComponent.kt:126-127,137`（ev_c25abaa2…） | 未记录动态测宽 | 未证实：截图「标签列宽 69px」在源码无固定值 |
| 名称控件跨度 | 名称框（或名称包装层）`createSimpleConstraints(0, 1, 5)`，跨 5 列；`:134,140`（ev_c25abaa2…） | 未记录跨度 | TODO：控件跨 5 列 |
| 注释链接 | `ActionLink`，词条 `DatabaseNameComponent.add.comment.action.text`；点击后显示注释行；边框 `Borders.empty(0, 16, 0, 3)`；`:65-74,103,132-133`（ev_c25abaa2…） | 未记录注释链接 | TODO：补「添加注释」链接及其 左 16 右 3 边距 |
| 注释输入框 | 第二行 `myComment`，空文本词条 `DatabaseNameComponent.comment.empty.text`；`createSimpleConstraints(1, 1, 5)`；`:97-98,138`（ev_c25abaa2…） | 未记录 | TODO |
| 面板外边距 | `Borders.empty(PANEL_REGULAR_INSETS.top, left, 0, right)`，底边 0；`:100`（ev_c25abaa2…） | 未记录 | TODO |
| 颜色下拉 | 构造器形参 `withColor: Boolean` 传入，但本组件内未构建颜色下拉；`:121-123`（ev_c25abaa2…） | 未记录 | 未证实 · TODO：颜色选择控件在其它类，需继续定位 |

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
| 连接类型分段（default / URL only） | 切换面板 `GridLayoutManager(1, 6)`；`DynamicJdbcUrlEditor.java:207`（ev_18d87695…）；分段控件具体类未在本轮反编译 | 未记录 | 未证实 · TODO：分段按钮控件定位待补 |
| 主机 + 端口同排 | 强制配对：`isPair` 中 `host` 与 `port` 必配成一行；`...url.ui.ParametersLayoutUtils · isPair · _vf_out2/.../ParametersLayoutUtils.java:155-163`（ev_e0811df9…） | 未记录同排规则 | 源码确证：主机/端口同排 |
| 同排列跨度 | 单行非 SMALL 字段 span 5；同排首字段 span 3；次字段有标签 span 1、无标签 span 2；`layoutComponent()`，`ParametersLayoutUtils.java:133-141`（ev_e0811df9…） | 未记录跨度 | TODO：主机 span 3、端口窄列 |
| 字段分组 | `user`/`password` 移出参数面板；`host/port/project/...` 为 head，`role/database/schema` 为 tail；`:35-39`（ev_e0811df9…） | 未记录 | TODO：字段分组顺序 |
| 身份验证行 | `myAuthPanel = JPanel(GridLayoutManager(2, 6, JBUI.emptyInsets(), -1, -1))`；`...url.ui.DatabaseAuthPanel · createAuthBox · _vf_out2/.../DatabaseAuthPanel.java:84`（ev_4e4a9ef8…） | 未记录 | TODO：认证面板 2×6 网格 |
| 认证类型下拉 | 标签 `createLabelConstraints(0, 0, 标签宽)`；下拉 `createAlignedConstraints(0, 1, 5, 10)` 跨 5 列；`validateAuthPanel()`，`DatabaseAuthPanel.java:127-128`（ev_4e4a9ef8…） | 未记录 | TODO |
| 用户 / 密码控件行 | 认证 widget 占整行 6 列：`createSimpleConstraints(1, 0, 6)`；`DatabaseAuthPanel.java:141`（ev_4e4a9ef8…） | `ConnectDialog.General.cs` 用户/密码 | 对应待核对 |
| 密码 + 保存下拉同排 | `PasswordControl` 与 `StorageControl` 同排放置；`...url.ui.DatasourceAuthWidgetHelperKt · fillControlsAndReturnFocused · _vf_out2/.../DatasourceAuthWidgetHelperKt.kt:96-100`（ev_9f48590b…） | `_savePassword`（`ConnectDialog.cs:51`） | 源码确证：密码与保存控件同排 |
| 同排列划分 | 主控件列 0 跨 4；保存控件列 4 跨 2；`place()`，`DatasourceAuthWidgetHelperKt.kt:125,128`（ev_9f48590b…） | 未记录列划分 | TODO：密码 4 列、保存 2 列 |
| 数据库字段 | 走参数面板 `UrlPropertiesPanel` → `ParametersLayoutUtils` 布局；`...url.ui.UrlPropertiesPanel · buildComponent · _vf_out2/.../UrlPropertiesPanel.java:81,97,101,172-175`（ev_ac837b4b…） | 未记录 | TODO |
| URL 多行框 | `EditorTextField` + `ExpandableEditorSupport`；`DynamicJdbcUrlEditor.java:273-274`；URL 子面板 `GridLayoutManager(2, 6)`、`setVGap(0)`；`:317-318`（ev_18d87695…） | 未记录多行框 | TODO：URL 多行编辑 |
| URL 下方灰字提示 | `JBBox(1)` 横向盒：小字号标签 + `Box.createVerticalStrut(4)`；词条 `data.source.editor.url.ad`（带认证）/ 避免凭据警告词条；`:324-336`（ev_18d87695…） | 未记录提示行 | TODO：提示行上方 4px 撑杆 |
| 标签列宽来源 | 标签约束 prefWidth = 标签 preferred width；`...url.ui.DatabaseUIUtils · createLabelConstraints · _vf_out2/.../DatabaseUIUtils.java:16-18`（ev_ef540f48…） | 未记录 | 未证实：截图「标签起点 x=302、标签列宽 69px」无固定常量 |
| 非首列标签左边距 | `innerLabelBorder()` = `Borders.emptyLeft(10)`；`DatabaseUIUtils.java:75-77`（ev_ef540f48…） | 未记录 | TODO：次列标签左内边距 10 |
| 约束行高 | 网格约束 prefHeight = -1（未指定行高）；`createConstraints()`，`DatabaseUIUtils.java:58-68`（ev_ef540f48…） | 未记录 | 未证实：截图「单行控件高 27px、多行域视觉高 22px（外框 27）」在源码无高度常量，高度由组件 preferred size 与平台外观决定 |
| 约束默认列宽 | prefWidth 传 -1 时默认 100；`DatabaseUIUtils.java:58-68`（ev_ef540f48…） | 未记录 | TODO |
| 主机框宽 436 / 内容区宽 593 / 内容左界 x=371 | 源码只给列跨度与动态测宽，无固定像素；坐标由运行时布局计算 | 未记录 | 未证实 · TODO：像素值需运行时量取 |
| 组间 24px / 区块间 44–61px | 本轮反编译的数据库类内未出现 24 / 44 / 61 常量；已读到的垂直间距为 12（`getVSpacing`）与平台兜底 vGap 5 | 未记录 | 未证实 · TODO：24 / 44–61 无源码依据 |

## 5. 选项页

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 布局体系 | Kotlin UI DSL：`Panel.group` / `row` / `label` / `cell`（非 GridLayoutManager）；`intellij.database.impl.jar · ...dataSource.DataSourceOptionsPanel · 构造器 · _vf_out2/.../DataSourceOptionsPanel.kt:199-233,522-523`（ev_b3f586e3…） | `ConnectDialog.Options.cs` | 布局体系待对应 |
| 只读连接 | `JBCheckBox`，词条 `data.source.read.only.label`；`:121`（ev_b3f586e3…） | `_readOnly`（`ConnectDialog.cs:22`） | 对应 |
| 保活开关 | `JBCheckBox`，词条 `data.source.keep.alive.label`；`:122`；超时输入框 `keepAliveTimeout`，18 列宽；`:129,473`（ev_b3f586e3…） | 未记录保活超时 | TODO |
| 自动断开开关 | `JBCheckBox`，词条 `data.source.auto.disconnect.label`；`:123`；超时 `autoCloseTimeout`，18 列宽；`:130,482`（ev_b3f586e3…） | 未记录 | TODO |
| 自动同步 | `JBCheckBox`，词条 `data.source.auto.sync.label`；`:124`（ev_b3f586e3…） | 未记录 | TODO |
| 警告过时对象 | `JBCheckBox`，词条 `data.source.warn.outdated.label`；`:125`（ev_b3f586e3…） | 未记录 | TODO |
| 跟踪库/表增删 | `JBCheckBox`，词条 `settings.track.databases.schemas.creation.and.deletion`；`:126`（ev_b3f586e3…） | 未记录 | TODO |
| 使用预内省模型 | `JBCheckBox`，词条 `data.source.pre.introspected.label`；`:127`（ev_b3f586e3…） | 未记录 | TODO |
| 单库模式 | `JBCheckBox`，词条 `data.source.single.database.mode.label`；`:128`（ev_b3f586e3…） | 未记录 | TODO |
| 内省级别下拉 | `ComboBox<LevelItem>`；`:105,131`（ev_b3f586e3…） | 未记录 | TODO |
| 源加载方式下拉 | `ComboBox<SourceLoading>`；`:106,132`（ev_b3f586e3…） | 未记录 | TODO |
| 模式切换下拉 | `ComboBox<SchemaControl>`；`:107,133`（ev_b3f586e3…） | 未记录 | TODO |
| 连接模式下拉 | `ComboBox<ConnectionMode>`；`:108,134`（ev_b3f586e3…） | 未记录 | TODO |
| 代码风格下拉 | `ComboBox<String>`；`:109,135,192`（ev_b3f586e3…） | 未记录 | TODO |
| 会话模板下拉 | `ComboBox<String>`；`:110,136,180`（ev_b3f586e3…） | 未记录 | TODO |
| 外部模型数据 | `TextFieldWithBrowseButton`；`:111,137,417`（ev_b3f586e3…） | 未记录 | TODO |
| 初始化脚本 | `EditorTextField`（SQL 方言）；`:112,193,399`（ev_b3f586e3…） | 未记录 | TODO |
| 时区字段 | `TimeZoneTextField` 自动补全；`:25,158,410`（ev_b3f586e3…） | 未记录 | TODO |
| 分组标题 | 内省分组词条 `data.source.editor.url.label.Introspection.title`；事务控制分组词条 `data.source.transaction.control.label`；`:211,269,523`（ev_b3f586e3…） | 未记录分组 | TODO |

## 6. SSH / SSL 页

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 外层网格 | `panel1 = GridLayoutManager(4, 4, Insets(0,0,0,0), -1, -1)`；`intellij.database.impl.jar · ...dataSource.DataSourceSshSslPanel · 构造器 · _vf_out2/.../DataSourceSshSslPanel.java:91`（ev_6d2d5485…） | `ConnectDialog.Security.cs` / `Transport.cs` | TODO：4×4 网格 |
| SSH 子面板 | `mySshPanel.getComponent()` 占首行跨 4 列；`:144`（ev_6d2d5485…） | `_useTunnel`（`ConnectDialog.cs:59`） | SSH 字段子面板未在本轮反编译 · TODO |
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

来源：`intellij.database.jar`（`plugins/DatabaseTools/lib/modules/`），资源前缀 `icons/`；`_dark.svg` 为深色变体、`@2x.svg` 为倍图，本表只列常规稿。平台通用动作图标（刷新、展开/折叠箭头、搜索、增删）引用 `com.intellij.icons.AllIcons.Actions / General / ToolbarDecorator`（见 `DataSourcesSideTab.java:37-39`，ev_c0257cd2…），其 SVG 位于平台图标 jar，本轮未逐一导出 · TODO。

| 用途 | jar 内文件 | 备注 |
| --- | --- | --- |
| 新增数据源 | `icons/add.svg`、`icons/add-hover.svg` | 常规 + 悬停 |
| 数据源/驱动 Dbms 图标 | `icons/dbms.svg`、`icons/dbmsBlue.svg`、`icons/ddlDbms.svg` | 侧栏与下拉 |
| 驱动彩色占位 | `icons/driverBlue1-4.svg`、`icons/driverGreen1-4.svg`、`icons/driverPink1-4.svg`、`icons/driverRed1-4.svg`、`icons/userDriver.svg` | 8 色 × 4 序号 |
| 锁标记 | `icons/locked.svg`、`icons/lockUltimate.svg` | 驱动/受保护项标记；下拉内具体绑定待核对 |
| 内省级别 | `icons/level1.svg`、`icons/level2.svg`、`icons/level3.svg`、`icons/levelAuto.svg`；另有 `_declared/_details/_inherited` 变体 | 侧栏级别动作 |
| 筛选漏斗 | `icons/funnel-gray.svg`、`icons/funnel-hover.svg`、`icons/funnel-selected.svg` | 对象筛选 |
| 回滚 / 提交 | `icons/rollbackDB.svg`、`icons/submitDB.svg` | 底部动作 |
| 展开/折叠、刷新、搜索 | 平台 `AllIcons`（Actions/General/ToolbarDecorator） | TODO：从平台图标 jar 导出具体文件名 |

## 9. 底部条与对话框按钮

| 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 底部公共条结构 | Kotlin UI DSL `panel { row { ... } }` 单 row；`intellij.database.impl.jar · ...dataSource.ui.DataSourceTestConnectionComponent · 构造器 · _vf_out2/.../DataSourceTestConnectionComponent.kt:50-61`（ev_399987e6…） | `ConnectDialog.TestConnection.cs` / `Test.cs` | TODO：单 row 底部条 |
| 底部条边框 | `DriverInstantiateComponent.topPanelBorder`；`:66`（ev_399987e6…） | 未记录 | TODO |
| 测试连接链接 | 链接 `gap(RightGap.SMALL)`；`:138`；状态图标同 SMALL 间距；`:142`（ev_399987e6…） | 测试连接入口 | TODO：链接右小间距 |
| 驱动版本灰字 | 状态文字 cell；`:143-148`（ev_399987e6…） | 未记录版本灰字 | TODO |
| 右侧动作工具栏 | 右对齐 `align(RIGHT)`，mini 模式横向 toolbar；`:155-159`（ev_399987e6…） | 未记录 | TODO |
| 回滚动作启用判据 | `setEnabledAndVisible(item.isModified())`；`DatabaseConfigEditorImpl · createResetAction · _vf_out/.../DatabaseConfigEditorImpl.java:1047,1069`（ev_b6989cb5…） | 未记录改动判据 | 源码确证：有改动才启用回滚 |
| 确定 / 取消 / 应用(A) 三按钮 | 属平台对话框封装（SettingsEditor 对话框外壳），不在 database 插件代码内；本轮反编译范围未含平台 dialog 按钮类 | 未记录 | 未证实 · TODO：三按钮尺寸与「无改动时应用置灰」判据需查平台 dialog wrapper；监听对象为 configurable 的 `isModified()` 状态 |
| 应用按钮置灰判据 | 数据库侧可见的改动状态入口：`AbstractDatabaseConfigurable.isModified()`（`intellij.database.connectivity.jar · ...dataSource.AbstractDatabaseConfigurable`，ev_da59851e…）；平台按钮如何订阅该状态未在本轮取证 | 未记录 | TODO：平台层事件订阅链待补 |

## 10. 高级页（按四块结构，JVM 专属项不做）

判断规则：只有 JVM 才存在、.NET 无对应语义的项记「Java 专属，不做」，不置灰占位、不算欠账。

| 区块 / 控件 | DataGrip 值（evidence id / 源码:行号） | 我们的实现（文件/常量） | 差异 |
| --- | --- | --- | --- |
| 区块 1：顶部 `+` / `−` 图标按钮 + 展开/设置/跳转图标 | 驱动属性表工具栏；`AdvancedPropertiesPanel` 内 `DriverPropertiesComponent`；`intellij.database.impl.jar · ...view.ui.AdvancedPropertiesPanel · 构造器 · _vf_out2/.../AdvancedPropertiesPanel.java:111-112`（ev_2aeccc34…） | `ConnectDialog.Advanced.cs:14,52` 属性行列表 + 顶部按钮 | TODO：图标按钮与展开/设置/跳转图标 |
| 区块 2：名称 / 值两列表格 | 可排序、可就地编辑；未设置为空串、已设置项加粗；表头 12×12 排序箭头；行高/斑马纹/选中态复用网格 token；表头固定 + 竖向滚动。表格本体在 `DriverPropertiesComponent`（本轮未反编译）；`AdvancedPropertiesPanel.java:149` 将其加入根网格（ev_2aeccc34…） | `ConnectDialog.Advanced.cs:35-37,43,63-66` 现状行高 32、列定义 `*,12,*,12,32` | 不一致：本端行高 32；DataGrip 表格行高/斑马纹/选中态 token 待反编译 `DriverPropertiesComponent` 后对齐 · TODO |
| 区块 3：「属性描述。」区 | 跟随选中行；无选中显示占位。描述区组件在 `DriverPropertiesComponent` 内，本轮未反编译（ev_2aeccc34…） | 未记录描述区 | TODO |
| 区块 4：底部 测试连接 + 驱动版本灰字 + 确定/取消/应用(A) | 同 §9；测试连接条 `DataSourceTestConnectionComponent`（ev_399987e6…）；三按钮平台层（未证实 · TODO） | `ConnectDialog.TestConnection.cs` | 同 §9 |
| 虚拟机选项（VM options） | `RawCommandLineEditor`，标签 `data.source.vm.options.label`；`AdvancedPropertiesPanel.java:113,126-129`（ev_2aeccc34…） | — | Java 专属，不做 |
| 虚拟机环境 / 环境变量 | `EnvironmentVariablesTextFieldWithBrowseButton`，标签 `data.source.vm.env.label`；`:114,123-125`（ev_2aeccc34…） | — | Java 专属，不做 |
| 工作目录(W) | `TextFieldWithBrowseButton`，标签 `run.configuration.working.directory.label`；仅数据源可见；`:141-145,152`（ev_2aeccc34…） | — | Java 专属，不做 |
| 专家选项折叠区（JVM 专家参数） | `ActionLink` 词条 `expert.properties`，弹 `DbExpertOptionsEditor`；`:146-148,161-169`（ev_2aeccc34…） | — | Java 专属，不做 |
| JBR 运行时选择 | 可编辑 `MyJreComboBox`，标签 `data.source.vm.home.label`；仅驱动可配置可见；`:115,133-137,151`（ev_2aeccc34…） | — | Java 专属，不做 |
| 堆/GC、Java 类路径、驱动 jar 类名 | 属 JVM 启动/驱动加载语义，.NET 无对应；本轮未在数据库表单中单独成项 | — | Java 专属，不做 |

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
| `com.intellij.database.dataSource.url.ui.DatasourceAuthWidgetHelperKt` | intellij.database.impl.jar | ev_9f48590b1e1621a1e93b184ae15cb1f3c90342fe9fd3d22b6f17c875aa7bfd8f |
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

## 附录 B 未证实 / TODO 清单

1. 像素尺寸类：单行控件高 27px、多行域视觉高 22px、标签列宽 69px、标签起点 x=302、内容区左界 x=371、内容区宽 593、主机框宽 436、图标栏宽 45、列表宽 248、左栏总宽 294、列表行高、组间 24px、区块间 44–61px——数据库表单源码未写死这些像素，需运行时量取或平台主题 token 层取证。
2. 平台层：`JBTabbedPane` 页签高度/间距/选中态；确定/取消/应用(A) 三按钮尺寸与应用置灰事件订阅链。
3. 待反编译类：`DriverPropertiesComponent`（高级属性表本体：行高、斑马纹、选中态、表头箭头、描述区）；SSH 子面板组件；连接类型分段控件；颜色下拉控件；平台通用动作图标（刷新/展开折叠/搜索）的 SVG 文件名。
4. 词条与截图文案的逐条对应（如「重写上方设置」灰字）只定位到 bundle key，未逐条核对中文渲染文案。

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
```

反编译 jar 范围：`intellij.database.impl.jar`、`intellij.database.connectivity.jar`、`intellij.database.jar`（图标资源）、`lib/forms_rt.jar`（平台布局默认值）；`intellij.database.core.impl.jar`、`intellij.database.connectivity.ex.jar` 本轮检索命中类未纳入反编译。
