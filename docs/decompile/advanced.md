# 高级页（Advanced）反编译取证

- 取证对象：`intellij.database.impl.jar`（`C:\Users\xizxi\AppData\Local\Programs\DataGrip\plugins\DatabaseTools\lib\modules\`）
- 取证方式：vineflower 1.12.0 反编译既有产物（JBR `jbr/bin/java.exe`），源码落点 `_vf_out2/com/intellij/database/view/ui/`
- 日期：2026-12-08
- 证据口径：证据以「类名 + 方法 + 文件:行号」给出；类清单另有 craft-anything `--deep` 检索证据 id（`java-classes-find --path intellij.database.impl.jar`）。

## 0. 证据 id 对照

| 类 | 证据 id | 命中摘要 |
| --- | --- | --- |
| `com.intellij.database.view.ui.DriverPropertiesComponent` | `ev_d842a9c3306…30cca16` | 11/2406 classes match（含 `$1`–`$9`、`$FallThroughValues`） |
| `com.intellij.database.view.ui.AdvancedPropertiesPanel` | `ev_2aeccc34a123…173ce207` | 高级页容器，持有 `DriverPropertiesComponent` |

## 1. 属性表本体（DriverPropertiesComponent）

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 表组件类型 | `TableView<DriverPropertyInfo>`（平台 `com.intellij.ui.table.TableView`） | `DriverPropertiesComponent` 字段 `myPropertiesTable` · `DriverPropertiesComponent.java:93,120` | `ev_d842a9c3306…` | 已证实 |
| 表模型 | `ListTableModel<DriverPropertyInfo>`，2 列 `ColumnInfo<DriverPropertyInfo, String>` | `setupTableView` · `DriverPropertiesComponent.java:395,466-469` | `ev_d842a9c3306…` | 已证实 |
| 列 1（名称）标题 | `jdbc.properties.column.name` = "Name"；`valueOf` 取 `o.name`，必填名追加 ` *` | `ColumnInfo#valueOf` · `DriverPropertiesComponent.java:470-474` | `ev_d842a9c3306…` | 已证实 |
| 列 2（值）标题 | `jdbc.properties.column.value` = "Value"；`valueOf` 取 `myValuesMap.get(name)`，为空回退 `o.value` | `ColumnInfo#valueOf` · `DriverPropertiesComponent.java:517-522` | `ev_d842a9c3306…` | 已证实 |
| 行高 | `setRowHeight(new JTextField("").getPreferredSize().height)`（行高随默认文本框首选高度，未给固定像素值） | 构造器 · `DriverPropertiesComponent.java:122` | `ev_d842a9c3306…` | 已证实 |
| 斑马纹 / 交替行底色 | 源码未见斑马纹、交替行底色或自定义行高间隔设置 | — | — | 未证实 · TODO(evidence)：需补平台 `TableView`/`JBTable` 默认样式或自定义 stripe 实现 |
| 单元格渲染器 | 匿名 `DefaultTableCellRenderer`；选中态保留平台默认前景；非选中：空名 → `inactiveTextColor`；用户定义 → `PlatformColors.BLUE`；其余 → `labelForeground` | `setupTableView` 匿名渲染器 · `DriverPropertiesComponent.java:408-455` | `ev_d842a9c3306…` | 已证实 |
| 加粗判据（已设置属性） | `isUser = !isJdbcDef && myValuesMap.isUser(name)` → `style=1`（`Font.BOLD`）；其余情形：`resetsDrivers`（JDBC 默认且被覆写）列 0 常规 / 列 1 加粗；`isJdbcDef` 常规；驱动自带值列 0 加粗 / 列 1 常规 | 匿名渲染器 · `DriverPropertiesComponent.java:417-437` | `ev_d842a9c3306…` | 已证实 |
| 行状态 tooltip | 用户设置 `jdbc.properties.value.user`；重置驱动 `jdbc.properties.value.resets.driver`；JDBC 默认 `jdbc.properties.value.default`；驱动自带 `jdbc.properties.value.driver` | 匿名渲染器 · `DriverPropertiesComponent.java:423-435` | `ev_d842a9c3306…` | 已证实 |
| 表头排序 · 名称列 | `getComparator()`：用户定义项排后；空名排后；其余按 `StringUtil.naturalCompare(name)` 自然序 | 名称列 `ColumnInfo#getComparator` · `DriverPropertiesComponent.java:397-407,480-482` | `ev_d842a9c3306…` | 已证实 |
| 表头排序 · 值列 | `getComparator()` 按 `order()`：用户定义且非空名 = 0；`isUser` = 1；被覆写 = 2；其余 = 3 | 值列 `ColumnInfo#getComparator/#order` · `DriverPropertiesComponent.java:529-541` | `ev_d842a9c3306…` | 已证实 |
| 排序箭头图标 | 源码未显式设置表头排序升/降序箭头图标（走平台 `TableView` 默认） | — | — | 未证实 · TODO(evidence)：需补平台表头图标资源 |
| 列宽 / 列权重来源 | 两个 `ColumnInfo` 均未覆写 `getPreferredWidth`，源码未见列宽、最小宽或权重设置 | 名称/值列 `ColumnInfo` · `DriverPropertiesComponent.java:470-516,517-575` | `ev_d842a9c3306…` | 未证实 · TODO(evidence)：列宽由平台 `TableView` 默认布局决定，具体值未在本类取证 |
| 名称列可编辑条件 | `isCellEditable = isUserDefined(info)`；`isUserDefined` 判据为 `description == USER_DEFINED_DESCRIPTION`（"User defined driver property."） | 名称列 `ColumnInfo#isCellEditable` · `DriverPropertiesComponent.java:484-486,577-579` | `ev_d842a9c3306…` | 已证实 |
| 值列编辑器 | 有 `choices` → 不可编辑 `ComboBox` + `CollectionComboBoxModel`；否则 `JBTextField`；两个编辑器 `clickCountToStart=1` | 值列 `ColumnInfo#getEditor` · `DriverPropertiesComponent.java:456-465,561-567` | `ev_d842a9c3306…` | 已证实 |
| 空行占位文案 | 名称与值皆空时：列 0 显示 `user.defined`，列 1 显示 `value` | 匿名渲染器 · `DriverPropertiesComponent.java:439-441` | `ev_d842a9c3306…` | 已证实 |

## 2. 新增 / 删除行与右键菜单

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 新增行默认名 / 默认值 | `ensureNewPropertyPresent()` 末尾补一个空属性：`addUserDefinedProperty("", "", false)`；用户定义属性 description 为常量 `"User defined driver property."`；同一名空名空值行只保留一个 | `ensureNewPropertyPresent` / `addUserDefinedProperty` · `DriverPropertiesComponent.java:261-263,581-605` | `ev_d842a9c3306…` | 已证实 |
| 工具栏 `+` / `−` 按钮 | 本类源码未见工具栏增/删按钮，未发现独立的 `Add` / `Remove` 动作挂到表上 | — | — | 未证实 · TODO(evidence)：若弹窗工具条另有 `+`/`−`，需在容器类（`AdvancedPropertiesPanel` / `DatabaseConfigEditor`）进一步定位 |
| 删除行条件 | 本类无删除行入口；行的清除走右键「重置为驱动 / 重置为默认」，不在表内直接删行 | 右键动作 · `DriverPropertiesComponent.java:168-235` | `ev_d842a9c3306…` | 未证实（删除按钮路径）· TODO(evidence) |
| 右键菜单 · 刷新 | `Actions.Refresh`，词条 `jdbc.properties.refresh` = "Refresh" | `PopupHandler.installPopupMenu` 匿名动作 · `DriverPropertiesComponent.java:168-181` | `ev_d842a9c3306…` | 已证实 |
| 右键菜单 · 重置为驱动 | `Diff.Revert`，词条 `jdbc.properties.reset.to.driver` / `reset.to.driver2`（带驱动名 `{0}`） | 匿名动作 · `DriverPropertiesComponent.java:197-211` | `ev_d842a9c3306…` | 已证实 |
| 右键菜单 · 重置为默认 | `Diff.Revert`，词条 `jdbc.properties.reset.to.default` / `reset.to.default2`（带驱动名 `{0}`） | 匿名动作 · `DriverPropertiesComponent.java:213-234` | `ev_d842a9c3306…` | 已证实 |
| 禁用属性名 | 不区分大小写集合：`user, password, host, port, dbname, pwd, uid, pghost, pgport, pgdbname`；后台取 `DriverPropertyInfo` 时跳过这些名 | `PROHIBITED_PROPERTIES_NAMES` · `DriverPropertiesComponent.java:88-90,315` | `ev_d842a9c3306…` | 已证实 |

## 3. 「属性描述」区

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 描述区组件 | `JTextArea`，`rows=3`，`wrapStyleWord=true`、`lineWrap=true`，不可编辑，字体 `UIUtil.getLabelFont(FontSize.SMALL)`，边框 `DsUiDefaults.DEFAULT_PANEL_BORDER` | 构造器 · `DriverPropertiesComponent.java:133-142` | `ev_d842a9c3306…` | 已证实 |
| 初始占位文案 | `jdbc.properties.property.description` = "Property description." | 构造器 · `DriverPropertiesComponent.java:143` | `ev_d842a9c3306…` | 已证实 |
| 选中行描述来源 | 选中行取 `DriverPropertyInfo.description`；无选中行清空；光标定位到 0 | 选中监听（`$2`）· `DriverPropertiesComponent.java:151-166` | `ev_d842a9c3306…` | 已证实 |
| 描述文本上游 | 后台任务 `driver.getPropertyInfo(url, new Properties())` 返回 `DriverPropertyInfo[]`，逐条收集描述；即描述文本来自 JDBC 驱动 `Driver.getPropertyInfo` | 后台加载任务（`$6`）· `DriverPropertiesComponent.java:306-323` | `ev_d842a9c3306…` | 已证实 |
| 用户定义属性描述 | 常量 `USER_DEFINED_DESCRIPTION = "User defined driver property."`，不来自驱动 | 字段 · `DriverPropertiesComponent.java:87,261-263` | `ev_d842a9c3306…` | 已证实 |

## 4. 面板布局

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 根布局 | `myRoot`：`GridLayoutManager(2, 1, Insets(0,0,0,0), -1, -1)`；上行为属性表滚动区，下行为描述区滚动条 | 构造器 · `DriverPropertiesComponent.java:125-135` | `ev_d842a9c3306…` | 已证实 |
| 表内快速搜索 | `TableSpeedSearch.installOn(table)`，`SpeedSearchComparator(false)` | `setupTableView` · `DriverPropertiesComponent.java:396` | `ev_d842a9c3306…` | 已证实 |

## 5. 不做项（Java 专属，按纪律不取证）

以下控件属于 JVM / 运行配置专属，本次不反编译取值、不进入复刻对照：

| 控件 | 源码位置 | 处置 |
| --- | --- | --- |
| VM options（`myVMParameters`，`RawCommandLineEditor`，词条 `data.source.vm.options.label`） | `AdvancedPropertiesPanel.java:87,113,127-129` | 不做 |
| VM environment（`myVMEnv`，`EnvironmentVariablesTextFieldWithBrowseButton`，词条 `data.source.vm.env.label`） | `AdvancedPropertiesPanel.java:89,114,122-125` | 不做 |
| VM home / JRE 下拉（`myJreCombo`，`MyJreComboBox`，可编辑） | `AdvancedPropertiesPanel.java:91,115,136-137` | 不做 |
| Working directory（`myWorkingDir`，`TextFieldWithBrowseButton`，词条 `run.configuration.working.directory.label`，来自 `messages/ExecutionBundle`） | `AdvancedPropertiesPanel.java:95,141-145` | 不做 |
| Expert options（`myExpertOptions` `ActionLink` + `DbExpertOptionsEditor`，词条 `expert.properties`） | `AdvancedPropertiesPanel.java:97-98,146-148,161-165` | 不做 |
| 可见性分流 | `myDriverPanel` 仅 `owner instanceof DatabaseDriverConfigurable` 可见；`myDataSourcePanel` 仅 `owner instanceof DataSourceConfigurable` 可见 | `AdvancedPropertiesPanel.java:130-140,151-152`（仅记录分流条件，控件本身不取证） |

## 6. TODO / 未证实清单

1. 斑马纹 / 交替行底色：本类未设置，需补平台 `TableView` 默认样式证据。
2. 表头排序升/降序箭头图标来源：源码未显式引用，需补平台表头图标资源。
3. 列宽 / 列权重来源：`ColumnInfo` 未覆写宽度，具体默认列宽未在本类取证。
4. 工具栏 `+` / `−` 按钮与删除行条件：本类仅有右键重置菜单，若弹窗工具条另有增删按钮，需在容器类继续定位。

<!-- metadata-filter:start -->
## 5. .NET 连接串 builder 元数据过滤（BrowsableAttribute，构建期快照）

> 本节由 `tools/ConnectionMetadataGenerator` 在标记区间内生成，重跑生成器自动刷新；请勿手改区间内容。

过滤口径：仅纳入 `TypeDescriptor.GetProperties(builder)` 中 `IsBrowsable = true` 的属性；判定只看驱动标注的 `BrowsableAttribute`，不维护手写排除表。
过滤在构建期完成，运行时不反射驱动 builder。被滤键不静默丢弃，下表给出关键字、属性名、声明类型与 `Browsable` 实测值。
注：`ConnectionString` 实测 `Browsable = true`（`DbConnectionStringBuilder` 基类属性），保留在生成物中；高级页 curated 属性表不收录该键。

### postgres（Npgsql 11.0.0）：纳入 53 条；滤掉 0 条。

无被滤属性。

### mysql（MySqlConnector 2.6.2）：纳入 55 条；滤掉 0 条。

无被滤属性。

### sqlserver（Microsoft.Data.SqlClient 7.1.2）：纳入 42 条；滤掉 6 条。

| 关键字 | 属性名 | 声明类型 | Browsable |
| --- | --- | --- | --- |
| BrowsableConnectionString | BrowsableConnectionString | System.Data.Common.DbConnectionStringBuilder | False |
| Count | Count | System.Data.Common.DbConnectionStringBuilder | False |
| IsFixedSize | IsFixedSize | Microsoft.Data.SqlClient.SqlConnectionStringBuilder | False |
| IsReadOnly | IsReadOnly | System.Data.Common.DbConnectionStringBuilder | False |
| Keys | Keys | Microsoft.Data.SqlClient.SqlConnectionStringBuilder | False |
| Values | Values | Microsoft.Data.SqlClient.SqlConnectionStringBuilder | False |

### sqlite（Microsoft.Data.Sqlite 11.0.0）：纳入 14 条；滤掉 6 条。

| 关键字 | 属性名 | 声明类型 | Browsable |
| --- | --- | --- | --- |
| BrowsableConnectionString | BrowsableConnectionString | System.Data.Common.DbConnectionStringBuilder | False |
| Count | Count | System.Data.Common.DbConnectionStringBuilder | False |
| IsFixedSize | IsFixedSize | System.Data.Common.DbConnectionStringBuilder | False |
| IsReadOnly | IsReadOnly | System.Data.Common.DbConnectionStringBuilder | False |
| Keys | Keys | Microsoft.Data.Sqlite.SqliteConnectionStringBuilder | False |
| Values | Values | Microsoft.Data.Sqlite.SqliteConnectionStringBuilder | False |

### redis（StackExchange.Redis 3.4.35）：纳入 0 条；滤掉 0 条。

无被滤属性。

<!-- metadata-filter:end -->
