# 数据源对话框复刻：证据 → 实现对照表（本 PR 切片）

配套取证总表：[`connect-dialog-parity-table.md`](connect-dialog-parity-table.md)。
口径：只把反编译源码或参考图像素量测能证实的项落到代码；未证实像素标 `TODO(evidence)`，不用目测值填死；JVM 专属项记「Java 专属，不做」。

> **2026-12-09 复核（main `8424a3be`）**：正文各表的状态列写于 #170/#174/#175 之前，已有 8 处与本端现状不符、6 处仍是真实差距。逐项对照见文末 §13，以 §13 为准；正文保留原文以便对照当初判定。

## 1. 外壳与左侧列表

| 证据 id / 源码位置 | DataGrip 值 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| ev_b6989cb5… · DatabaseConfigEditorImpl:217-218 | 窗首选下限宽 ≥980、高 ≥600 | `ConnectDialog.cs` Width/Height/MinWidth/MinHeight = 980×600 | 已落地 |
| ev_b6989cb5… · DatabaseConfigEditorImpl:200 | 右栏 `BorderLayout(0,5)`，垂直 gap 5 | `ConnectDialogParity.RightPaneGap = 5` | 已落地（右栏间距待主题层复核） |
| ev_b6989cb5… · DatabaseConfigEditorImpl:211 | `OnePixelSplitter(false, 0.3F)`，左栏占比 0.3 | 主体网格列 `0.3*,*`（`ConnectDialog.cs` body） | 已落地 |
| ev_73b0b1cc… · DataSourceSidePanel:320 | 空图标基准 `EmptyIcon.create(16,16)` | `ConnectDialogParity.ListIconSize = 16` | 已落地 |
| ev_73b0b1cc… · DataSourceSidePanel:326,328,335 | 图标边距 `empty(0,15,0,3)`；选中区 `insets(0,8)`；文本边框 `empty(2)` | 未补具体内边距 | TODO(evidence) |
| 附录 B · 图标栏宽 45 / 列表宽 248 / 左栏总宽 294 | 源码无常量 | 未写死像素，按 0.3 比例自适应 | TODO(evidence)，待运行时量取 |
| 附录 B · 列表行高 27/22 | 源码无固定 rowHeight | 行高由渲染组件偏好尺寸决定 | TODO(evidence) |

## 2. 顶部行（名称 / 颜色 / 注释）

| 证据 id / 源码位置 | DataGrip 值 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| ev_c25abaa2… · DatabaseNameComponent:75 | 名称组件 `GridLayoutManager(行数,6)` 6 列网格 | 顶部行：名称框 + 颜色下拉 + 注释链接同行 | 结构落地；6 列跨度待对齐 |
| ev_c25abaa2… · DatabaseNameComponent:132-133 | 注释链接边框 `empty(0,16,0,3)` | `commentLink` 已加；边距未按 16/3 | TODO(evidence) |
| ev_c25abaa2… · DatabaseNameComponent:121-123 | 颜色下拉在其它类，本组件未构建 | `_colorBox` 置于顶部行 | 控件归属 TODO(evidence) |

## 3. 页签行

| 证据 id / 源码位置 | DataGrip 值 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| ev_407d8630… · DataSourceConfigurable:185,230-234 | `JBTabbedPane` 五页签 General/Options/SSH·SSL/Schemas/Advanced | 中文页签 常规 / 选项 / SSH/SSL / 架构 / 高级（resx） | 已落地 |
| ev_407d8630… · DataSourceConfigurable:188-194 | 「另存为模板」`ActionLink`，PALETTE_LAYER | 页签右侧模板链接保留 | 已落地 |

## 4. 常规页

| 证据 id / 源码位置 | DataGrip 值 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| ev_18d87695… · DynamicJdbcUrlEditor:494-496 | 区块垂直间距 `getVSpacing()=12` | `ConnectDialogParity.SectionVSpacing = 12` | 已落地 |
| ev_7667089c… · AbstractLayout:10-11,43-46 | 平台默认 hgap 10 / vgap 5 | `ConnectDialogParity.DefaultHGap/VGap` | 已落地 |
| ev_e0811df9… · ParametersLayoutUtils:155-163 | 主机与端口强制同排 | `Pair(Host, _host, Port, _port, 150)` 同行 | 已落地 |
| ev_e0811df9… · ParametersLayoutUtils:133-141 | 同排首字段 span 3、次字段窄列 | 列跨度未细分 | TODO(evidence) |
| ev_4e4a9ef8… · DatabaseAuthPanel:84,127-128 | 认证面板 2×6 网格，下拉跨 5 列 | 认证下拉整行；网格跨度待对齐 | TODO(evidence) |
| ev_9f48590b… · AuthWidgetHelperKt:96-100,125,128 | 密码与保存控件同排；主列 0 跨 4、保存列 4 跨 2 | `Pair(Password, _password, Save Password, _savePassword, 150)` 同行 | 已落地；4/2 列划分 TODO |
| ev_18d87695… · DynamicJdbcUrlEditor:273-274,317-318 | URL `EditorTextField` + `ExpandableEditorSupport` 多行 | `_jdbcUrl` 多行框 | 已落地 |
| ev_18d87695… · DynamicJdbcUrlEditor:324-336 | 提示行 `JBBox(1)` + 4px 竖撑杆 | `Note(重写上方设置)` 灰字；4px 撑杆未补 | TODO(evidence) |

## 5. 架构页

| 证据 id / 源码位置 | DataGrip 值 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| ev_535f23e3… · DataSourceSchemasPanel:171 | 根网格 `GridLayoutManager(2,1)` | 树区 + 底部字段两段 | 结构落地 |
| ev_535f23e3… · DataSourceSchemasPanel:173-174,190-191 | 树形区 1px 底部分隔线 | 分隔线未补 | TODO(evidence) |
| ev_535f23e3… · DataSourceSchemasPanel:176-177 | 底部字段 `GridLayoutManager(3,2)` | 架构模式 / 对象筛选器两行 | 部分落地；网格列待对齐 |
| ev_535f23e3… · :96,116-120,183-186 | 架构模式 `TextFieldWithAutoCompletion` | `_schemasPattern`（默认 `0:0`） | 已落地 |
| ev_535f23e3… · :95,116,145,179-182 | 对象筛选器 `ExpandableTextField` | `_objectFilter` + 展开按钮 | 已落地 |
| 任务书层级口径（参考图 f2e7cb93） | 顶层：所有数据库 / 所有架构 / 默认架构；默认库展开含所有架构 + 默认架构；其余库收起、半选；禁止每库重复「所有架构」、禁止全展开 | `BuildSchemaTree` / `BuildDatabaseNode`：顶层三节点；默认库 `IsExpanded=true`，其余 `false`；懒加载只挂其他架构组 | 已落地 |
| 量测 `reference-measurements.txt` + 平台主题 | 选中底 RGB(208,223,254)；`expUI_light.theme.json` 的 `ui.*.selectionForeground=Gray1=#000000`，图标保持彩色 | `ConnectDialogParity.SelectionBackground/SelectionText`；列表与树共用 | 已落地 |

## 6. 底部条与按钮

| 证据 id / 源码位置 | DataGrip 值 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| ev_399987e6… · TestConnectionComponent:50-61 | 单 row 底部公共条 | `BuildSchemaTestRow` | 已落地 |
| ev_399987e6… · :138,142 | 测试链接 `RightGap.SMALL`；状态图标同间距 | 行内 spacing 8 | 部分落地；SMALL 间距值 TODO |
| ev_399987e6… · :143-148 | 驱动版本灰字 cell | `_schemaDriverVersion` Faint 灰字 | 已落地 |
| ev_b6989cb5… · DatabaseConfigEditorImpl:1047,1069；ev_da59851e… · AbstractDatabaseConfigurable | 有改动才启用回滚/应用（`isModified()`） | `_dirty` 跟踪；`_applyButton` 无改动置灰，应用后清零 | 已落地；平台事件订阅链 TODO |
| 附录 B · 确定/取消/应用(A) 尺寸与订阅链 | 平台 dialog 封装，未在插件代码内 | 三按钮 确定 / 取消 / 应用(A) | 结构落地；尺寸 TODO(evidence) |

## 7. 高级页（四块结构）

| 证据 id / 源码位置 | DataGrip 值 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| ev_2aeccc34… · AdvancedPropertiesPanel:111-112 | 顶部 `+`/`−` 图标按钮 + 展开/设置/跳转图标 | `BuildAdvancedToolbar` | 已落地 |
| ev_2aeccc34… · :149 | 名称/值两列表格：可排序、就地编辑、未设置为空串、已设置项加粗、表头固定 + 竖向滚动 | `BuildPropertiesTable` / `AddPropertyRow`：名称加粗按值是否为空；值就地编辑；空串；表头固定 + 滚动 | 已落地；行高/斑马纹/选中态 token 待反编译 `DriverPropertiesComponent` 后对齐 |
| ev_2aeccc34… · 描述区（`DriverPropertiesComponent` 内，未反编译） | 跟随选中行显示说明；无选中占位 | `BuildDescriptionArea`，占位 `属性描述。` | 已落地；描述目录 TODO(evidence) |
| ev_2aeccc34… · :113,126-129 | VM options（`RawCommandLineEditor`） | — | Java 专属，不做 |
| ev_2aeccc34… · :114,123-125 | 虚拟机环境 / 环境变量 | — | Java 专属，不做 |
| ev_2aeccc34… · :141-145,152 | 工作目录(W) | — | Java 专属，不做 |
| ev_2aeccc34… · :146-148,161-169 | 专家选项折叠区（JVM 专家参数） | — | Java 专属，不做 |
| ev_2aeccc34… · :115,133-137,151 | JBR 运行时选择 | — | Java 专属，不做 |
| 通用规则 | 堆/GC、Java 类路径、驱动 jar 类名 | — | Java 专属，不做 |

## 8. 未证实 / 待回填清单

1. 像素：本轮已由截图量测回填标签列宽 64、图标栏 45、列表 248、左栏 293、列表行高 25、主字段 435、窄字段 92、矮框内部高 21（见对照表附录 D.3，源码无常量）；仍 TODO：标签起点 x=302 复核、组间 24、区块间 44–61。
2. 平台层：`JBTabbedPane` 页签高度/间距/选中态；三按钮尺寸与应用置灰事件订阅链。
3. 待反编译：`DriverPropertiesComponent`（高级表行高/斑马纹/选中态/表头箭头/描述区）、SSH 子面板、连接类型分段控件、颜色下拉控件、平台通用动作图标 SVG 文件名。
4. 词条中文渲染文案逐条核对（如「重写上方设置」灰字）。

## 9. 第二轮退回修改切片（本 PR）

| 项 | 证据 / 口径 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| 标签与控件同行（核心结构） | ev_ef540f48… `DatabaseUIUtils.createLabelConstraints`、次列 `Borders.emptyLeft(10)`；general.md GridLayoutManager 6 列；对照表 §4.2 | `Row`/`Pair` 改为标签左、控件同排；标签列 `LabelColumnWidth=64`（截图量测），右内边距 10；主机 span 主列 + 端口窄列 92；密码主列 + 保存窄列 92；控件左缘同一列对齐 | 已落地；回归测试 `GeneralPage_LabelsSitInline_AndFieldsAlignToSameLeftEdge` 读 Bounds 断言 Y 中点一致、标签右缘 < 控件左缘、左缘离散 ≤2px |
| 架构页底部两行 | ev_535f23e3… `DataSourceSchemasPanel:179-182`，底部条 `GridLayoutManager(3,2)`、`EmptyBorder(8,12,8,12)`，两个 `ExpandableTextField` + `ExpandableEditorSupport` | `BuildFilterRow` 两行收进 `bottomBar`（Padding 12,8,12,8 + 顶部分隔线）；架构模式默认 `0:0`；对象筛选器空值占位 `[]`（PlaceholderText），不落 null；右端展开按钮保留 | 已落地；测试 `ObjectFilter_ShowsEmptyPlaceholder_NotNull` |
| URL 多行域 + 灰字提示 | ev_18d87695… `DynamicJdbcUrlEditor`：URL `EditorTextField` + `ExpandableEditorSupport`；URL 子面板 `GridLayoutManager(2,6)` `setVGap(0)`；提示行 `JBBox(1)` 横盒 + `Box.createVerticalStrut(4)` | `UrlField()` 紧凑多行域（内部高 21 起步、可增长、AcceptsReturn + Wrap）；下方 `Note(重写上方设置)` 灰字，4px 上边距；文案走 resx `Connect Dialog Rewrite Above` 双语 | 已落地 |
| 左栏列表宽度 | 源码 `DataSourceSidePanel.getItemWidth()` 取 preferred width，无常量；248 为截图量测（对照表附录 D.3，引 `artifacts/connect-dialog-measure/*.json`） | 主体网格左栏固定 293（图标栏 45 + 列表 248）；`_draftListHost` 宽 248 铺满 | 已落地；常量标「截图量测」，未伪装源码常量 |
| 列表项行模板 | 参考图 f2e7cb93 行间距 24.5–25.0px；任务书口径：单行横排、行高 25、选中块整宽圆角 4、字号 13、缩进 12/24、组标题灰 #6C707E | 行内 16×16 图标 + 名称横排居中、间距 8；`ListRowHeight=25`；选中 `Border` 整宽 Stretch、圆角 4；名称 13px #2B2F36，组标题 13px #6C707E；条目左内边距 24、组标题 12；去掉图标/文字上下堆叠与 TreeView 默认缩进 | 已落地；测试 `DraftRows_AreSingleLine_FullBleed_WithConsistentHeightAndFont` 断言行高 ≥24、左缘 x=0、Stretch 对齐、字号 13、列宽常量 248/45/293 |
| 对话框画布尺寸 | PR 并排对比图口径 | `ConnectDialog` 996×639 | 已落地 |

### 9.2 第三轮退回修改切片（本 PR 复核 6 处）

| 项 | 证据 / 口径 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| 左栏条目名称回退与行内排版 | 空名草稿（`BlankDraft` Name 空串）行内 TextBlock 不可见，选中行只剩图标 | 名称为空时回退 `ProviderLabel(providerId)`；行内 DockPanel：图标 Dock.Left 16×16 + 间距 8，名称 LastChildFill 左对齐、`CharacterEllipsis` 裁剪；无头测试断言名称非空 | 已落地；测试 `DraftRows_AreSingleLine_FullBleed_WithConsistentHeightAndFont` |
| 连接类型分段控件 | ev_c65ff9f6… `UtilsKt.createModelSwitcher`：分组 ≤3 用平台 `SegmentedButton`，>3 降级 ComboBox；ev_42560364… `UrlEditorModel` 末尾追加 "URL only" 组 | `BuildSegmented`（`ConnectDialog.Form.cs`）两段并排分段按钮（默认 / 仅 URL），选中段 `SelectionBackground` 浅底 + 边框；`_connectionTypeIndex` 驱动服务器分组显隐并 MarkDirty | 已落地；两项 ≤3 走分段控件，不再用 ComboBox |
| 保存策略下拉 | ev_4f8cba52… `DatasourceAuthWidgetHelperKt`：`PasswordControl` 与 `StorageControl` 同排，密码列 0 跨 4、保存列 4 跨 2；`StorageControl` 为下拉 | 密码右侧 92 宽下拉：永久 / 本次会话，默认永久；`SavePassword` 布尔映射：永久=true、会话=false；构造回填、`BuildProfile`、关闭结果三处读写适配 | 已落地；替换原 CheckBox |
| 架构页标签不截断 | 参考图 f2e7cb93；固定 64 标签列把 `(D)` 快捷键字母切掉 | 底部两行标签列改 `Auto`，按最宽标签自适应；标签右对齐，不出现省略截断 | 已落地 |
| 测试连接去重 | DataGrip 仅底部条一处（左下，旁驱动版本灰字）；架构页正文不再重复 | 删除架构页内联测试连接行（链接 + 版本 + 结果文本块）；底部条头部测试按钮旁挂驱动名灰字；`DriverInfo.Describe` 读不到版本时只显驱动名，不显示「未知」 | 已落地 |
| 认证词条对齐 DataGrip | DataGrip 中文词条「用户与密码」 | resx 新增 `Connect Dialog Auth Password`（en `Username & password` / zh `用户与密码`）；下拉首项走 resx，不自创「用户名/密码」 | 已落地 |
| 架构页归属确认 | e7a7d2a0（常规页）底部无此两行；f2e7cb93（架构页）y=587..607、621..646 | 架构模式 / 对象筛选器置于「架构」页，归属与 DataGrip 一致；不在常规页 | 已确认（不改代码，写入 PR 说明） |

### 9.1 对比截图（artifacts/connect-dialog-parity/）

- 常规页 996×639：`dialog-general-996x639.png`
- 架构页 996×639：`dialog-schemas-996x639.png`
- 主窗 1440×900：`main-window-1440x900.png`

采集脚本：`artifacts/connect-dialog-parity/capture.ps1`（走既有 DLG2 / DSRC2 自检链 RenderTargetBitmap 渲染）。

## 10. 选项页切片（本批独立 PR）

证据：`ev_b3f586e3…`（`DataSourceOptionsPanel`）、`ev_18546de9…`（嵌入式 `DbOptionsEditor`）；取证稿 `docs/decompile/options.md`。

| 组 / 控件 | 证据位置 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| 连接组标题 | `data.source.connection.title`；`OptionsPanel.kt:199-206` | `Section(Options Group Connection)` | 已落地 |
| 只读连接 | `readOnlyCheckBox`；`:95,121,522` | `_readOnly`（既有持久化字段） | 对应 |
| 模式切换下拉 | `switchControlBox` 三枚举 auto/manual/disabled；`:107,133,459-461` | `_schemaControl`（3 项，默认 idx 0） | 已落地；已落盘 `SchemaControl` |
| 时区 | `timeZoneField`；`:113,465-466` | `_timeZone`（既有下拉） | 对应 |
| 保活开关 + 超时 | `keepAliveEnable`/`keepAliveTimeout`，18 列宽 + `sec.`；`:96,103,122,129,471-475` | `_keepAliveEnable`/`_keepAliveTimeout`，`TimedToggle` 宽 120 + 秒后缀 | 已落地；已落盘 `KeepAliveEnabled`/`KeepAliveTimeoutSeconds`，启用默认态未取证 |
| 自动断开开关 + 超时 | `autoCloseEnable`/`autoCloseTimeout`；`:97,104,123,130,480-484` | `_autoCloseEnable`/`_autoCloseTimeout`，`TimedToggle` | 已落地；已落盘 `AutoCloseEnabled`/`AutoCloseTimeoutSeconds`，启用默认态未取证 |
| 单库模式 | `singleDatabaseMode`；`:102,128,489-490` | `_singleDatabaseMode` | 已落地；已落盘 `SingleDatabaseMode`（默认态未取证）；`isDatabaseBounded` 条件可见性 TODO |
| 连接模式下拉 | `connectionModeCombo` 三枚举 single/multiple/separate；兜底 `DEFAULT_CONNECTION_MODE`；`:108,134,495-496` | `_connectionMode`（3 项，默认 idx 0） | 已落地；已落盘 `ConnectionMode`，兜底 single 已取证 |
| 初始化脚本 | `initScript`，SqlFileType 空串；`:112,153,508-509` | `_startupScript`（`Multiline`，占位走 resx） | 对应 |
| 内省组标题 | `data.source.editor.url.label.Introspection.title`；`:209-215` | `Section(Options Group Introspection)` | 已落地 |
| 自动同步 | `autoSyncCheckBox`；`:98,124` | `_autoSync` | 已落地；已落盘 `AutoSync`（默认态未取证） |
| 内省级别下拉 | `introspectionLevelSelector` 四枚举 auto/1/2/3；`:105,131,550-551` | `_introspectionLevel`（4 项，默认 idx 0） | 已落地；已落盘 `IntrospectionLevel`，兜底 auto 已取证；与源加载互斥可见性 TODO |
| 源加载方式下拉 | `sourceLoadingCombo` 三枚举 all/all.excl.system/none；兜底 `NO_SOURCES`；`:106,132,556-557` | `_sourceLoading`（3 项，默认 idx 2） | 已落地；已落盘 `SourceLoading`，兜底 none 已取证；与内省级别互斥可见性 TODO |
| 会话模板下拉 | `introspectionSessionTemplate`，空选项 None；`:110,136,180-181` | `_sessionTemplate`（仅「无」一项，idx 0） | 已落地；已落盘 `SessionTemplate`（固定 `none`）；模板清单 TODO |
| 警告过时 DDL | `checkOutdatedCheckBox`；`:99,125,390-397` | `_warnOutdated` | 已落地；已落盘 `WarnOutdated`（默认态未取证）；能力禁用态 TODO |
| 跟踪库/架构增删 | `trackNamespaces`；`:100,126,398` | `_trackNamespaces` | 已落地；已落盘 `TrackNamespaces`（默认态未取证） |
| 预内省对象 | `useMiniCat`；`:101,127,388` | `_useMiniCat` | 已落地；已落盘 `UseMiniCat`（默认态未取证） |
| 外部模型数据 | `externalModelData` 浏览按钮；`:111,137,165,593-602` | `_externalModelData` + `PathRow` | 已落地；已落盘 `ExternalModelData`，空串兜底已取证 |
| 其他组标题 | `data.source.other.title`；`:217-223` | `Section(Options Group Other)` | 已落地 |
| 代码风格下拉 | `codeStyleComboBox`（`SortedComboBoxModel`）；`:109,135,192,633-634` | `_codeStyle`（空 ItemsSource，`SelectedIndex=-1`） | 已落盘 `CodeStyle`（名称串）；注册表名称清单 TODO，不自行发明选项 |
| 连接前步骤面板 | `beforeRunStepsPanel`；`:94,152,639-640` | — | TODO：平台面板，本轮不置占位 |
| 会话模板面板 | `sessionTemplates`；`:93,149-151,651-653` | — | TODO：平台面板，本轮不置占位 |
| 事务复合控件 | `txComponent`（`TxModeSelectorImpl` + `TxIsolationSelectorImpl`）；`:88-89,118-119` | — | TODO：内部子项未反编译 |

持久化取舍：选项控件已纳入 `ConnectionProfile` / `SavedConnection` 序列化往返——`SchemaControl`、`KeepAliveEnabled`、`KeepAliveTimeoutSeconds`、`AutoCloseEnabled`、`AutoCloseTimeoutSeconds`、`SingleDatabaseMode`、`ConnectionMode`、`AutoSync`、`IntrospectionLevel`、`SourceLoading`、`SessionTemplate`、`WarnOutdated`、`TrackNamespaces`、`UseMiniCat`、`ExternalModelData`、`CodeStyle`；缺键按 null 读入、不抛异常，UI 侧回退默认值。既有已落库字段（ReadOnly、TimeZone、StartupScript、IntrospectionScope、IdleDisconnectSeconds、Connect/CommandTimeout）映射保持不动。勾选类控件的 DataGrip 默认勾选态未在反编译稿取证，缺键按未勾选处理。

### 10.1 截图

- 选项页 996×639：`dialog-options-996x639.png`（`DS_UI_DLG2_PAGE=1`，light 主题，PostgreSQL）。选项页无同窗口 DataGrip 参考图并排；PR 内说明参考图来源页签。

## 11. 常规页可编辑库名下拉 + 驱动标签（第二批独立 PR）

| 项 | 口径 / 证据 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| 数据库可编辑下拉 | 允许手填，同时列出上游已探测库名；连接类型默认、方言已知时探测 `SELECT datname FROM pg_database` 一类库列表；探测失败只留手填，不报错、不阻塞 | `_database` 由 `TextBox` 改为 `ComboBox`（`IsEditable=true`）；`ItemsSource` 取 `databases`（上游已探测列表），无列表时空 ItemsSource；选中/失焦标脏 | 已落地 |
| 驱动版本标签 | 底部驱动版本由 `Npgsql` 改为 `PostgreSQL <版本>`；版本号取驱动程序集版本（Npgsql 程序集 `AssemblyName.Version`，主.次）；取不到只显示 `PostgreSQL`，不显示「未知」 | `DriverInfo` 目录 postgres 显示名改 `PostgreSQL`，程序集清单仍为 `Npgsql`；`Describe` 读不到版本只返回驱动名 | 已落地 |

### 11.1 截图

- 常规页 996×639：`dialog-general-editable-db-996x639.png`（`DS_UI_DLG2_PAGE=0`，light 主题，PostgreSQL）。

### 11.2 未证实 / 遗留

- 新建数据源向导场景下，对话框不在打开时主动建会话探测库名；库名列表来自调用方上游已探测结果，列表为空时仅可手填。
- 方言库列表 SQL 仅 PostgreSQL 口径已在外壳会话查询复用；MySQL / SQL Server 的库列表探测未在对话框侧展开。

## 12. JDBC URL 右端展开按钮（第三批独立 PR）

取证链：数据库侧 `DynamicJdbcUrlEditor.java:273-280`（ev_18d87695…）挂 `ExpandableEditorSupport`；平台基类 `com.intellij.ui.components.fields.ExpandableSupport`（`intellij.platform.ide.jar`）经 `createExpandExtension()` 生成右端扩展按钮。

| 项 | DataGrip 证据 | 本端落点 | 状态 |
| --- | --- | --- | --- |
| 按钮真实类 | `ExpandableSupport.createExpandExtension()`；扩展挂在 `ExtendableTextComponent.Extension`；动作 id `action.expand` / `action.collapse` | `ConnectDialog.Form.cs` `UrlRow` 内 `_urlExpandButton` | 已落地 |
| 图标资源 | 展开态 `AllIcons.General.ExpandComponent` + `ExpandComponentHover`；收起态 `CollapseComponent` + `CollapseComponentHover`；SVG `expui/inline/expand.svg`、`collapse.svg`（对照表 §icons 行 172） | `Icons.View("expand-component")` → Fluent `ArrowExpand`；收起态映射 `ArrowMinimize` 备用 | 已落地 |
| 点击行为 | `expand()` 用 `ComponentPopupBuilder` 弹出展开编辑器，`prepare()` 取内容并聚焦；URL 编辑器 `initPopupEditor` 开启软换行 | `UrlEditorWindow`：多行软换行编辑器，确认回写 URL 文本并标脏，取消丢弃 | 已落地 |

### 12.1 截图

- 常规页 996×639：`dialog-general-url-expand-996x639.png`（`DS_UI_DLG2_PAGE=0`，light 主题，PostgreSQL）。

### 12.2 未证实 / 遗留

- 平台 `ExpandableEditorSupport` 的悬停高亮态、键盘快捷键（动作 id `action.expand`）未在本端复刻；当前按钮为最小可信行为。
- 展开编辑器弹窗在 DataGrip 内为轻量 popup；本端用模态次级窗口实现，尺寸/定位未按平台 popup 量测。

## 13. 2026-12-09 复核：状态列回填

核对基线 main `8424a3be`，落点已迁到多项目结构（`src/DataSurf.Desktop/Connections/Dialog/`、`src/DataSurf.Core/Connections/`）。判定只用两类证据：代码里读得到的具体值，与源码/参考图已取证的数值。

### 13.1 已过期（正文状态列落后于代码）

| 正文位置 | 原记 | 现状实测 | 证据 |
| --- | --- | --- | --- |
| §4 行「提示行 + 4px 竖撑杆」 | `4px 撑杆未补` | 已补 | `ConnectDialog.Form.cs:109-116` `Note()` 的 `Margin = new Thickness(0, 4, 0, 0)` |
| §5 行「树形区 1px 底部分隔线」 | `分隔线未补` | 已补（顶边 1px） | `ConnectDialog.Schemas.cs:66` `BorderThickness = new Thickness(0, 1, 0, 0)`；另有 `Divider()` 助手 `ConnectDialog.Form.cs:101-106` |
| §12.2「悬停高亮态未复刻」 | 未复刻 | 已复刻 | `ConnectDialog.Form.cs:381-431` `.dlg-icon:pointerover` / `.dlg-row:pointerover` / `.dlg-segment:pointerover` / `.dlg-link:pointerover`，随 #175 收口 |
| §1 行「窗首选尺寸下限」 | 未对齐 980×600 | 已对齐（且更大） | `ConnectDialog.cs:150-153` 996×639、Min 996×639 |
| §6 行「三按钮尺寸 TODO」 | TODO | 有确定值 | `ConnectDialog.cs:321-323` MinWidth 88 / Height 32 / MinHeight 32；是否与平台封装的真实尺寸一致仍未量测 |
| §9 行「URL 多行域 + 灰字提示」中的 4px | 已在 §9 记已落地 | 一致 | 同上，两处表述合并 |

### 13.2 仍是真实差距（代码里确实没做或没对齐）

| 项 | 源码/取证要求 | 本端现状 | 落点 | 验收方式 |
| --- | --- | --- | --- | --- |
| 列表项图标内边距 | `Borders.empty(0,15,0,3)`（左 15 右 3）、选中区 `insets(0,8)` | 条目左内边距 24、图标右间距 8，未见 15/3 | `ConnectDialog.List.cs:305,287` | 右间距改 3、补 15 左基准后按 100/150/200% 量测 |
| 注释链接内边距 | `Borders.empty(0,16,0,3)` | 链接仅在顶部行右对齐，无 16/3 内边距 | `ConnectDialog.cs:287-292` | 加 `Margin` 后量测左 16 右 3 |
| 认证区网格 | `GridLayoutManager(2,6)`，下拉跨 5 列；密码主列 0 跨 4、保存列 4 跨 2 | 认证方式 / 用户名 / 密码各占一行，无 2×6 网格与跨列 | `ConnectDialog.General.cs:32-40` | 先裁决「行式布局视觉等价」是否可接受；要 1:1 则改网格并量测列跨度 |
| 高级页属性表 | 行高、斑马纹、选中态、表头箭头 | 只有名称加粗与就地编辑，行高/斑马纹/选中态未对齐 | `ConnectDialog.Advanced.cs:280-310` | 反编译 `DriverPropertiesComponent` 取 token 后补 |
| 选项页平台面板 | 连接前步骤面板、会话模板面板、事务复合控件（`txComponent`） | 三项均未置占位 | `ConnectDialog.Options.cs:12` 已自述 | 裁决是否在支持范围内；若做需先反编译子项 |
| 库名候选探测 | 四方言均有库概念 | 仅 `postgres` 有 `pg_database` 查询，其余返回当前库 | `Shell/Documents/ShellWindow.Sessions.cs:85-94` | MySQL 用 `information_schema.schemata`（Provider 已有同款查询）、SQL Server 用 `sys.databases`，SQLite 单库可明确记不做 |
| 单库模式条件可见性 | `isDatabaseBounded` 影响部分控件可见性 | 全仓无 `isDatabaseBounded`，该联动未接线 | `ConnectDialog.Options.cs`（无相关分支） | 接甲方库/多库模式判断，切换后部分控件隐藏 |

### 13.3 口径说明

`TODO(evidence)` 的本义是「落点已实现、缺源码值或量测值」，不是「功能未实现」。本轮把 26 处逐条判完后，属「未记录/未量测」的 12 处不需要写代码，只需补量测或改断言口径；属真差距的 6 类列在 13.2。
