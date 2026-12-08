# 常规页表单取证（General）

口径：本表只填在 DataGrip 反编译源码里读到的值；取不到的项标「TODO(evidence)」，不拿截图量值反填源码。证据格式：`类全名 · 方法/字段 · 反编译文件:行号` + evidence id。反编译产物目录 `C:\ds-vf\general\out`，外部类路径挂 DataGrip `lib` 与 `plugins/DatabaseTools/lib/modules`。

## 1. 页面骨架

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 根滚动容器 | `ScrollPane`（`HardViewport.ScrollPane`）包 `propsPanel`；水平滚动条策略 31（隐藏） | `com.intellij.database.dataSource.DataSourceGeneralPanel` · 构造器 · `DataSourceGeneralPanel.java:45-48` | ev_63e326e991a5adf028ac05e80fc8a4a3a88b6c5dd823084f272aeae07e38898c | 已证实 |
| 内容面板 | `JPanel(new BorderLayout())`；URL 编辑器加在 `North`，选项编辑器加在 `South` | `DataSourceGeneralPanel` · 构造器 · `DataSourceGeneralPanel.java:46,53,58` | ev_63e326e991a5adf028ac05e80fc8a4a3a88b6c5dd823084f272aeae07e38898c | 已证实 |
| URL 区块底边距 | `Borders.emptyBottom(12)` | `DataSourceGeneralPanel` · 构造器 · `DataSourceGeneralPanel.java:54` | ev_63e326e991a5adf028ac05e80fc8a4a3a88b6c5dd823084f272aeae07e38898c | 已证实 |
| 选项编辑器（South） | `DbOptionsEditor`，位置过滤 `UiLocation.GENERAL`，6 列宽 | `DataSourceGeneralPanel` · 构造器 · `DataSourceGeneralPanel.java:55-57` | ev_63e326e991a5adf028ac05e80fc8a4a3a88b6c5dd823084f272aeae07e38898c | 已证实 |
| URL 编辑器主网格 | `JPanel(new GridLayoutManager(5, 6))` | `com.intellij.database.dataSource.url.ui.DynamicJdbcUrlEditor` · 构造器 · `DynamicJdbcUrlEditor.java:166` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 垂直区块间距常量 | `getVSpacing()` 返回 `12`；构造面板与切换面板底边距均取此值 | `DynamicJdbcUrlEditor` · `getVSpacing` · `DynamicJdbcUrlEditor.java:494-496`；底边距 `:186,208` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |

## 2. 字段顺序与分组

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 移出参数组的字段 | `user`、`password` 从参数面板移除，交给认证 widget | `com.intellij.database.dataSource.url.ui.ParametersLayoutUtils` · `TO_REMOVE` · `ParametersLayoutUtils.java:35,175-177` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 | 已证实 |
| 头组字段顺序 | HEADS：`host, port, project, region, SID, tns_name, service, instance, driver, file, path, localdb_pipe`；按该表优先级排序 | `ParametersLayoutUtils` · `HEADS`/`groupParameters`/`priority` · `ParametersLayoutUtils.java:36-38,73-86,170-173,179-181` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 | 已证实 |
| 尾组字段顺序 | TAILS：`role, database, schema`；按该表优先级排序 | `ParametersLayoutUtils` · `TAILS`/`groupParameters` · `ParametersLayoutUtils.java:39,73-86` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 | 已证实 |
| 头/尾面板装配 | 头组、尾组分别实例化为两组编辑器并各自布局；`user/password` 不在其中 | `com.intellij.database.dataSource.url.ui.UrlPropertiesPanel` · 构造器/`layoutComponent` · `UrlPropertiesPanel.java:81-85,95-103,172-175` | ev_ac837b4b1c42680b8608057219101cdbd4fe471e6b7e7bfcbc27c9f96d88be85 | 已证实 |
| 额外字段可见性 | 额外字段（extra）仅在已有取值时显示 | `UrlPropertiesPanel` · `isVisible`/`resetVisibility` · `UrlPropertiesPanel.java:70-79,168-170` | ev_ac837b4b1c42680b8608057219101cdbd4fe471e6b7e7bfcbc27c9f96d88be85 | 已证实 |

## 3. 同行分组与列跨度

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 配对规则 | 同一行最多两项；`host` 必与 `port` 配对；或第二项为 SMALL 尺寸字段时配对 | `ParametersLayoutUtils` · `getLayout`/`isPair` · `ParametersLayoutUtils.java:88-105,155-163` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 | 已证实 |
| 首字段跨度 | 单行非 SMALL 字段 span 5；同排首字段 span 3 | `ParametersLayoutUtils` · `layoutComponent` · `ParametersLayoutUtils.java:133-135` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 | 已证实 |
| 次字段跨度 | 次字段有标签 span 1；无标签 span 2 | `ParametersLayoutUtils` · `layoutComponent` · `ParametersLayoutUtils.java:136-141` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 | 已证实 |
| 参数字板网格 | `GridLayoutManager(行数, 6)` | `ParametersLayoutUtils` · `layoutComponent` · `ParametersLayoutUtils.java:110` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613 | 已证实 |

## 4. 标签列宽与控件间距

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 标签列宽来源 | 标签约束 prefWidth = 标签自身 `getPreferredSize().getWidth()`（动态测宽，无固定像素） | `ParametersLayoutUtils` · `layoutComponent` · `ParametersLayoutUtils.java:129`；`com.intellij.database.dataSource.url.ui.DatabaseUIUtils` · `createLabelConstraints` · `DatabaseUIUtils.java:16-18` | ev_e0811df90b9efe70d1cdc4a0429369219219dd32492f0253d9ca7707c8774613；ev_ef540f48f57c1e94c6ed27d0a17f2ac2124285bb61fc0fa805d23262548e5c2f | 已证实 |
| 非首列标签左边距 | `Borders.emptyLeft(10)` | `DatabaseUIUtils` · `innerLabelBorder` · `DatabaseUIUtils.java:75-77`；使用点 `ParametersLayoutUtils.java:122-124` | ev_ef540f48f57c1e94c6ed27d0a17f2ac2124285bb61fc0fa805d23262548e5c2f | 已证实 |
| 行高约束 | 网格约束 prefHeight = -1（未指定行高）；prefWidth 传 -1 时默认 100 | `DatabaseUIUtils` · `createConstraints` · `DatabaseUIUtils.java:62-68` | ev_ef540f48f57c1e94c6ed27d0a17f2ac2124285bb61fc0fa805d23262548e5c2f | 已证实 |
| 平台网格兜底间距 | gap 传 -1 时回退平台默认 hGap 10 / vGap 5（forms_rt.jar `AbstractLayout`） | `DatabaseUIUtils` · `createConstraints` · `DatabaseUIUtils.java:67`；平台兜底见对照表附录 A | ev_ef540f48f57c1e94c6ed27d0a17f2ac2124285bb61fc0fa805d23262548e5c2f | 已证实（数据库侧）；平台常量见 forms_rt 取证 |
| 标签起点/列宽像素 | 源码无固定像素；截图量测值见对照表附录 D | — | — | TODO(evidence)：像素属运行时量测，不在源码列 |

## 5. 认证行（认证类型 / 用户 / 密码 / 保存）

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 认证面板网格 | `JPanel(GridLayoutManager(2, 6, JBUI.emptyInsets(), -1, -1))` | `com.intellij.database.dataSource.url.ui.DatabaseAuthPanel` · `createAuthBox` · `DatabaseAuthPanel.java:84` | ev_4e4a9ef89397f81c84db94f8d4d7b08f76292751461742eb4d9423e4720ff414 | 已证实 |
| 认证类型下拉 | 仅可选认证提供方 >1 时显示；标签 col0，下拉 col1 跨 5 列、anchor 10 | `DatabaseAuthPanel` · `validateAuthPanel` · `DatabaseAuthPanel.java:123-132,127-128` | ev_4e4a9ef89397f81c84db94f8d4d7b08f76292751461742eb4d9423e4720ff414 | 已证实 |
| 认证 widget 行 | widget 组件占整行 6 列，置于 row 1 | `DatabaseAuthPanel` · `validateAuthPanel` · `DatabaseAuthPanel.java:134-143` | ev_4e4a9ef89397f81c84db94f8d4d7b08f76292751461742eb4d9423e4720ff414 | 已证实 |
| 密码 + 保存同排 | 密码控件与保存（Storage）控件同排；密码列 0 跨 4，保存列 4 跨 2 | `com.intellij.database.dataSource.url.ui.DatasourceAuthWidgetHelperKt` · `fillControlsAndReturnFocused`/`place`/`addControl` · `DatasourceAuthWidgetHelperKt.kt:86-88,96-100,114-128,138-158` | ev_4f8cba52c76ec64639dc65fe2c462f5772c5f1235de64b649606c6a179f9fd47 | 已证实 |
| 认证控件行计数 | 有保存控件时行数 = 控件数 − 1；网格 6 列 | `DatasourceAuthWidgetHelperKt` · `fillControlsAndReturnFocused` · `DatasourceAuthWidgetHelperKt.kt:86-88` | ev_4f8cba52c76ec64639dc65fe2c462f5772c5f1235de64b649606c6a179f9fd47 | 已证实 |

## 6. URL 多行框与提示

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| URL 编辑框 | `EditorTextField`（PLAIN_TEXT）+ `ExpandableEditorSupport`，弹窗编辑器开启软换行 | `DynamicJdbcUrlEditor` · 构造器 · `DynamicJdbcUrlEditor.java:273-280` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| URL 子面板网格 | `GridLayoutManager(2, 6)`，`setVGap(0)`；标签 col0，字段 col1 跨 5 | `DynamicJdbcUrlEditor` · 构造器 · `DynamicJdbcUrlEditor.java:317-323` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| URL 下方灰字提示 | 带认证：小字号标签词条 `data.source.editor.url.ad`；无认证：常规字号 + `General.Warning` 图标，词条 `tab.connection.templates.avoid.credentials.warning`；提示行上方 `Box.createVerticalStrut(4)` | `DynamicJdbcUrlEditor` · 构造器 · `DynamicJdbcUrlEditor.java:324-336` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |

## 7. 未证实 / TODO

1. 标签起点 x、标签列宽、单行控件高、主机/整宽字段宽度、组间与区块间距的像素值：源码无常量，属运行时截图量测，见对照表附录 D；本文件不回填像素。
2. 各字段在具体驱动下的实际可见性与默认值，由驱动 `TypesRegistryUi` / 参数 holder 决定，未在本轮逐驱动核对。
