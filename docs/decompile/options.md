# 选项页（Options）反编译取证

- 取证对象：`intellij.database.impl.jar`（`C:\Users\xizxi\AppData\Local\Programs\DataGrip\plugins\DatabaseTools\lib\modules\`）
- 取证方式：vineflower 1.12.0 反编译既有产物，源码落点 `_vf_out2/com/intellij/database/dataSource/`
- 日期：2026-12-08
- 证据口径：证据以「类名 + 方法 + 文件:行号」给出；类清单另有 craft-anything `--deep` 检索证据 id。
- 词条说明：标签取值来自 `messages/DatabaseBundle.properties` 默认（英文）词条；本包未随附中文语言包，中文显示文本未取证。

## 0. 证据 id 对照

| 类 | 证据 id | 说明 |
| --- | --- | --- |
| `com.intellij.database.dataSource.DataSourceOptionsPanel` | `ev_b3f586e31cad…55d6b` | 选项页主面板（Kotlin UI DSL） |
| `com.intellij.database.dataSource.ui.DbOptionsEditor` | `ev_18546de90b7a…d6498` | 嵌入式选项编辑器（按 `UiLocation` 分组） |

## 1. 面板骨架

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 根容器 | `JBScrollPane`，水平滚动条策略 `31`（`HORIZONTAL_SCROLLBAR_NEVER`），主面板置于视口 | 构造器 · `DataSourceOptionsPanel.kt:114,244-245` | `ev_b3f586e31cad…` | 已证实 |
| 主面板体系 | Kotlin UI DSL `BuilderKt.panel { }`（`DialogPanel`），未使用 `FormBuilder` / `GridBagLayout` | 构造器 · `DataSourceOptionsPanel.kt:197-243` | `ev_b3f586e31cad…` | 已证实 |
| 分组数量与列数 | 5 个 `Panel.group$default(...)`，每组列数 = 2（末参 `2`） | 构造器 · `DataSourceOptionsPanel.kt:199-239` | `ev_b3f586e31cad…` | 已证实 |
| 分组标题 1 | `data.source.connection.title` = "Connection" | `DataSourceOptionsPanel.kt:199-206` | `ev_b3f586e31cad…` | 已证实 |
| 分组标题 2 | `data.source.editor.url.label.Introspection.title` = "Introspection" | `DataSourceOptionsPanel.kt:209-215` | `ev_b3f586e31cad…` | 已证实 |
| 分组标题 3 | `data.source.other.title` = "Other" | `DataSourceOptionsPanel.kt:217-223` | `ev_b3f586e31cad…` | 已证实 |
| 分组标题 4 | `before.connection` = "Before connection" | `DataSourceOptionsPanel.kt:225-231` | `ev_b3f586e31cad…` | 已证实 |
| 分组标题 5 | `data.source.session.templates` = "Session Templates" | `DataSourceOptionsPanel.kt:233-239` | `ev_b3f586e31cad…` | 已证实 |

## 2. 分组 1：Connection（`lambda$9$0`）

行顺序按 `lambda$9$0` 内 `row` / `row$default` 调用顺序列出。

| 行序 | 标签词条（默认值） | 控件字段 | 控件类型 | 可见 / 联动 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 无标签（复选框内嵌文本）`data.source.read.only.label` = "Read-only" | `readOnlyCheckBox` | `JBCheckBox` | 常显 | `DataSourceOptionsPanel.kt:95,121,522` | `ev_b3f586e31cad…` | 已证实 |
| 2 | `data.source.transaction.control.label` = "Transaction control:" | `txComponent`（`txModeSelector` `TxModeSelectorImpl` + `txIsolationSelector` `TxIsolationSelectorImpl`） | 复合事务控件 | `.visible($txVisible)` | `DataSourceOptionsPanel.kt:88-89,118-119,523-524` | `ev_b3f586e31cad…` | 已证实 |
| 3 | `data.source.switch.schema.label` = "Switch schema:" | `switchControlBox` | `ComboBox<SchemaControl>`（`EnumComboBoxModel`） | 常显 | `DataSourceOptionsPanel.kt:107,133,525-526,459-461` | `ev_b3f586e31cad…` | 已证实 |
| 4 | `data.source.time.zone.label` = "Time zone:" | `timeZoneField` | `TextFieldWithAutoCompletion<String>`；`resizableColumn().align(FILL)` | `.visible($tzVisible)` | `DataSourceOptionsPanel.kt:113,465-466,527-528` | `ev_b3f586e31cad…` | 已证实 |
| 5 | 复选框内嵌 `data.source.keep.alive.label` = "Run keep-alive query each"；时长框后接 `DataSourceOptionsPanel.sec` = "sec." | `keepAliveEnable` + `keepAliveTimeout` | `JBCheckBox` + `JBTextField`（`columns(18)`） | 常显 | `DataSourceOptionsPanel.kt:96,103,122,129,471-475,529` | `ev_b3f586e31cad…` | 已证实 |
| 6 | 复选框内嵌 `data.source.auto.disconnect.label` = "Auto-disconnect after"；时长框后接 `sec.` | `autoCloseEnable` + `autoCloseTimeout` | `JBCheckBox` + `JBTextField`（`columns(18)`） | 常显 | `DataSourceOptionsPanel.kt:97,104,123,130,480-484,530` | `ev_b3f586e31cad…` | 已证实 |
| 7 | 无标签（复选框内嵌文本）`data.source.single.database.mode.label` = "&Single database mode" | `singleDatabaseMode` | `JBCheckBox` | `.visible(JdbcUrlParserUtil.isDatabaseBounded(dataSource))` | `DataSourceOptionsPanel.kt:102,128,489-490,531-532` | `ev_b3f586e31cad…` | 已证实 |
| 8 | `data.source.connection.mode.label` = "Session control:"；`contextHelp` = `data.source.connection.mode.description` | `connectionModeCombo` | `ComboBox<ConnectionMode>`（`EnumComboBoxModel`） | 常显 | `DataSourceOptionsPanel.kt:108,134,495-496,533-536` | `ev_b3f586e31cad…` | 已证实 |
| 9 | 无标签（嵌入式选项编辑器） | `connectionOptionsEditor` | `DbOptionsEditor<LocalDataSource>`（`UiLocation.CONNECTION`，`rowLength=2`）；`cell(...).align(FILL)` | 常显 | `DataSourceOptionsPanel.kt:91,143-145,501-503,537` | `ev_b3f586e31cad…` / `ev_18546de90b7a…` | 已证实 |
| 10 | `data.source.startup.script.label` = "Startup script:" | `initScript` | `EditorTextField`（`SqlFileType`，空串初始；`resizableColumn().align(FILL)`） | 常显 | `DataSourceOptionsPanel.kt:112,153,508-509,538-539,705-706` | `ev_b3f586e31cad…` | 已证实 |

## 3. 分组 2：Introspection（`lambda$9$1`）

| 行序 | 标签词条（默认值） | 控件字段 | 控件类型 | 可见 / 联动 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 无标签（复选框内嵌文本）`data.source.auto.sync.label` = "Auto sync" | `autoSyncCheckBox` | `JBCheckBox` | 常显 | `DataSourceOptionsPanel.kt:98,124,544-545,608` | `ev_b3f586e31cad…` | 已证实 |
| 2 | `introspectionLevel.selector.label` = "Default level:" | `introspectionLevelSelector` | `ComboBox<LevelItem>`（`LevelItemComboBoxModel`） | `.visibleIf(useLevelsProperty)` | `DataSourceOptionsPanel.kt:105,131,550-551,609-611` | `ev_b3f586e31cad…` | 已证实 |
| 3 | `data.source.load.sources.label` = "Load sources for:" | `sourceLoadingCombo` | `ComboBox<SourceLoading>`（`EnumComboBoxModel`） | `.visibleIf(not(useLevelsProperty))` | `DataSourceOptionsPanel.kt:106,132,556-557,612-614` | `ev_b3f586e31cad…` | 已证实 |
| 4 | `data.source.use.session.template` = "Use session template:" | `introspectionSessionTemplate` | `ComboBox<String>`；`resizableColumn().align(FILL)`；空选项词条 `action.DatabaseConfigEditor.none.text` = "None" | 常显 | `DataSourceOptionsPanel.kt:110,136,180-181,562-563,615-616` | `ev_b3f586e31cad…` | 已证实 |
| 5 | 无标签（复选框内嵌文本）`data.source.warn.outdated.label` = "Warn when editing outdated DDL" | `checkOutdatedCheckBox` | `JBCheckBox`；不支持时禁用并提示 `data.source.settings.options.outdated.check.unsupported` | 常显（禁用态按 DBMS 能力） | `DataSourceOptionsPanel.kt:99,125,568-569,617,390-397` | `ev_b3f586e31cad…` | 已证实 |
| 6 | 无标签（复选框内嵌文本）`settings.track.databases.schemas.creation.and.deletion` = "Track databases/schemas creation and deletion" | `trackNamespaces` | `JBCheckBox` | 常显 | `DataSourceOptionsPanel.kt:100,126,574-575,618,398` | `ev_b3f586e31cad…` | 已证实 |
| 7 | 无标签（复选框内嵌文本）`data.source.pre.introspected.label` = "Use pre-introspected objects for system catalogs that are not introspected" | `useMiniCat` | `JBCheckBox` | 常显 | `DataSourceOptionsPanel.kt:101,127,580-581,619,388` | `ev_b3f586e31cad…` | 已证实 |
| 8 | 无标签（嵌入式选项编辑器） | `introspectionOptionsEditor` | `DbOptionsEditor<LocalDataSource>`（`UiLocation.INTROSPECTION`，`rowLength=2`）；`cell(...).align(FILL)` | 常显 | `DataSourceOptionsPanel.kt:92,146-148,586-588,620` | `ev_b3f586e31cad…` / `ev_18546de90b7a…` | 已证实 |
| 9 | `data.source.external.data.label` = "Virtual objects and attributes:"；标签 tooltip `data.source.external.data.label.tooltip` | `externalModelData` | `TextFieldWithBrowseButton`；`resizableColumn().align(FILL)`；浏览对话框标题 `DataSourceConfigurable.choose.external.model.data` = "Choose External Model Data" | 常显 | `DataSourceOptionsPanel.kt:111,137,165,593-602,621` | `ev_b3f586e31cad…` | 已证实 |

## 4. 分组 3：Other（`lambda$9$2`）

| 行序 | 标签词条（默认值） | 控件字段 | 控件类型 | 可见 / 联动 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | `data.source.code.style.label` = "Code style:" | `codeStyleComboBox` | `ComboBox<String>`；模型 `SortedComboBoxModel`（大小写不敏感序） | 常显 | `DataSourceOptionsPanel.kt:109,135,192,626-627,633-634,669-670` | `ev_b3f586e31cad…` | 已证实 |

## 5. 分组 4：Before connection（`lambda$9$3`）

| 行序 | 标签词条（默认值） | 控件字段 | 控件类型 | 可见 / 联动 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 无标签（任务步骤面板） | `beforeRunStepsPanel` | `BeforeConnectionStepsPanel`；`cell(...).align(FILL)` | 常显 | `DataSourceOptionsPanel.kt:94,152,639-640,646` | `ev_b3f586e31cad…` | 已证实 |

## 6. 分组 5：Session Templates（`lambda$9$4`）

| 行序 | 标签词条（默认值） | 控件字段 | 控件类型 | 可见 / 联动 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 无标签（会话模板面板） | `sessionTemplates` | `DataSourceSessionTemplatesPanel`；`cell(...).align(FILL)` | 常显 | `DataSourceOptionsPanel.kt:93,149-151,651-653,659` | `ev_b3f586e31cad…` | 已证实 |

## 7. 字段取值 / 默认值与落库映射

| 控件字段 | 复位（`reset`）取值 | 保存（`saveData`）落库 | 兜底默认 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- |
| `readOnlyCheckBox` | `dataSource.isReadOnly()` | `setReadOnly(isReadonly)` | 随数据源 | `:317-322,382` | `ev_b3f586e31cad…` | 已证实 |
| `autoSyncCheckBox` | `dataSource.isAutoSynchronize()` | `setAutoSynchronize(...)` | 随数据源 | `:316,381` | `ev_b3f586e31cad…` | 已证实 |
| `introspectionLevelSelector` | `LevelItem.of(dataSource.getIntrospectionLevel())`；level 为空 → "Auto select" | `setIntrospectionLevel(...)`（仅 `useLevels` 时写入） | Level 词条：`auto.name`="Auto select"、`1.name`="Level 1: Names only"、`2.name`="Level 2: Skip sources"、`3.name`="Level 3: Everything" | `:323-331,383,807-816` | `ev_b3f586e31cad…` | 已证实 |
| `sourceLoadingCombo` | `dataSource.getSourceLoading()` | `setSourceLoading(...)`（仅非 `useLevels` 时写入） | 兜底 `SourceLoading.NO_SOURCES`；词条 `all`="All schemas"、`all.excl.system`="All excl. system schemas"、`none`="None" | `:332-340,384,697-699` | `ev_b3f586e31cad…` | 已证实 |
| `switchControlBox` | `dataSource.getSchemaControl()` | `setSchemaControl(...)` | 随数据源；词条 `auto`="Automatic"、`manual`="Manual"、`disabled`="Disabled" | `:345-346,387,686-688` | `ev_b3f586e31cad…` | 已证实 |
| `connectionModeCombo` | `dataSource.getConnectionMode()` | `setConnectionMode(...)` | 兜底 `ConnectionMode.DEFAULT_CONNECTION_MODE`；词条 `single`="Single shared session"、`multiple`="Dedicated sessions"、`separate.introspection`="Two sessions: shared and introspection" | `:349-355,389,350-353` | `ev_b3f586e31cad…` | 已证实 |
| `checkOutdatedCheckBox` | `dataSource.shouldCheckOutdated()` | `setCheckOutdated(...)`；可用性按 `DBIntrospectorFactory.isOutdatedCheckSupported(...)` | 随数据源 | `:356,390-397` | `ev_b3f586e31cad…` | 已证实 |
| `trackNamespaces` | `dataSource.shouldTrackNamespaces()` | `setTrackNamespaces(...)` | 随数据源 | `:357,398` | `ev_b3f586e31cad…` | 已证实 |
| `useMiniCat` | `dataSource.getSchemaMapping().isUseMiniCat()` | `getSchemaMapping().setUseMiniCat(...)` | 随数据源 | `:347,388` | `ev_b3f586e31cad…` | 已证实 |
| `singleDatabaseMode` | `!dataSource.isRewriteBounds()` | `setRewriteBounds(!selected)` | 随数据源 | `:348,386` | `ev_b3f586e31cad…` | 已证实 |
| `initScript` | `dataSource.getInitScript()`，null → `""` | `setInitScript(getText())` | 空串 | `:358,399-405` | `ev_b3f586e31cad…` | 已证实 |
| `keepAliveEnable` / `keepAliveTimeout` | `isKeepAlive()` / `getKeepAliveTimeout()` 文本 | `setKeepAlive(...)`；`setKeepAliveTimeout(parseInt(text, 0))` | 超时解析兜底 `0` | `:359,361,406,408` | `ev_b3f586e31cad…` | 已证实 |
| `autoCloseEnable` / `autoCloseTimeout` | `isAutoClose()` / `getAutoCloseTimeout()` 文本 | `setAutoClose(...)`；`setAutoCloseTimeout(parseInt(text, 0))` | 超时解析兜底 `0` | `:360,362,407,409` | `ev_b3f586e31cad…` | 已证实 |
| `timeZoneField` | `dataSource.getTimeZone()`，null → `""` | `setTimeZone(nullize(trim(text), true))` | 空串 | `:363,410-416` | `ev_b3f586e31cad…` | 已证实 |
| `externalModelData` | `ModelExternalData.getExternalDataPath(dataSource)`，null → `""` | `ModelExternalData.setExternalDataPath(nullize(text, true))` | 空串 | `:368,417-423` | `ev_b3f586e31cad…` | 已证实 |
| `codeStyleComboBox` | `dataSource.getCodeStyleName()` | `setCodeStyleName(...)` | 随数据源 | `:343-344,426` | `ev_b3f586e31cad…` | 已证实 |
| `introspectionSessionTemplate` | `dataSource.getIntrospectorSessionId()` | `setIntrospectorSessionId(getItem())` | 随数据源 | `:342,385` | `ev_b3f586e31cad…` | 已证实 |

## 8. 嵌入式 `DbOptionsEditor` 通用行规则

| 结构 | DataGrip 值 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 网格 | `GridLayoutManager(filtered.size(), myRowLength)`；本页 `rowLength=2` | `DbOptionsEditor.java:56`；`DataSourceOptionsPanel.kt:145,148` | `ev_18546de90b7a…` | 已证实 |
| 复选框行 | `JCheckBox` 直接把 provider 显示名作为按钮文本 | `DbOptionsEditor.java:65-67` | `ev_18546de90b7a…` | 已证实 |
| 双控件行 | `JBLabel`（显示名）占标签列，组件占剩余列 | `DbOptionsEditor.java:69-71` | `ev_18546de90b7a…` | 已证实 |
| 排序 | 编辑器按 provider `getDisplayName()` 排序（大小写不敏感序由面板模型保证） | `DbOptionsEditor.java:110` | `ev_18546de90b7a…` | 已证实 |
| 选项来源 | `DbOptionProvider.getProviders(targetClass)`，按 `UiLocation` 过滤（CONNECTION / INTROSPECTION） | `DbOptionsEditor.java:105-108`；`DataSourceOptionsPanel.kt:143-148` | `ev_18546de90b7a…` | 已证实 |

## 9. TODO / 未证实清单

1. 各 `DbOptionProvider` 扩展项的具体清单（控件类型、默认值）：来自插件扩展点，未在本 jar 逐一展开，需按 provider 类补证。
2. 中文显示文本：本包仅含默认英文词条，中文语言包未随附；界面上的中文标签需以实际语言包为准。
3. `$txVisible` / `$tzVisible` 两个可见性标志的具体判定条件：在构造器上游计算，本次未追到判定表达式。
4. 事务复合控件 `TxModeSelectorImpl` / `TxIsolationSelectorImpl` 内部子项与下拉文案：未在本类反编译。
