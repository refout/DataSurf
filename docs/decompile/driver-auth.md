# 驱动下拉与连接类型取证（driver / connection type / URL only）

口径：本表只填在 DataGrip 反编译源码里读到的值；取不到的项标「TODO(evidence)」，不拿截图量值反填源码。证据格式：`类全名 · 方法/字段 · 反编译文件:行号` + evidence id。反编译产物目录 `C:\ds-vf\driver\out`、`C:\ds-vf\general\out`，外部类路径挂 DataGrip `lib` 与 `plugins/DatabaseTools/lib/modules`。

## 1. 驱动下拉入口与图标

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 驱动选择弹窗入口 | 点驱动链接弹出 `JBPopup` 动作组弹窗；含「转到驱动」动作 + 各驱动动作；`ActionSelectionAid.SPEEDSEARCH` | `com.intellij.database.dataSource.url.ui.DynamicJdbcUrlEditor` · `onDriverLinkClicked` · `DynamicJdbcUrlEditor.java:650-678` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 驱动动作图标 | 每个驱动动作图标 = `driver.getIcon(0)` | `DynamicJdbcUrlEditor` · `onDriverLinkClicked` · `DynamicJdbcUrlEditor.java:666` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 侧栏驱动动作图标 | 侧栏驱动列表动作同样取 `driver.getIcon(0)`；动作词条由驱动名提供 | `com.intellij.database.view.ui.DataSourcesSideTab` · `ChooseDriverGroup.getChildren` · `DataSourcesSideTab.java:488-505` | ev_c0257cd2812ebc3efdc31c85b445bee1b0b62cb9640cb2386f490c0aefdad274 | 已证实 |
| 转到驱动动作 | 图标 `General.Settings`，词条 `data.source.editor.go.to.driver`；动作 `navigateTo(driver, false)` | `DynamicJdbcUrlEditor` · `onDriverLinkClicked` · `DynamicJdbcUrlEditor.java:655-659` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 驱动名展示 | 实际驱动名；无驱动显示 `no.driver`；未装 jars 追加「0/1 自定义 jars」；支持范围区间与未下载提示拼入名称 | `DynamicJdbcUrlEditor` · `getDriverName` · `DynamicJdbcUrlEditor.java:604-647` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 锁标记（受保护/终极驱动角标） | 驱动动作内未叠加锁图标；`locked.svg` / `lockUltimate.svg` 的绑定类未在本轮侧栏/下拉类内定位 | — | — | TODO(evidence)：锁角标绑定类待在驱动侧栏（driver side tab）继续定位 |

## 2. 连接类型分段控件（default / URL only）

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 真实控件构建 | `UtilsKt.createModelSwitcher(model)`：分组 ≤3 用平台 `SegmentedButton`（`resizableColumn`）；分组 >3 降级 `ComboBox`；标签词条 `data.source.editor.connection.type.label`；布局 `RowLayout.PARENT_GRID` | `com.intellij.database.dataSource.url.ui.UtilsKt` · `createModelSwitcher` · `UtilsKt.kt:19-104` | ev_c65ff9f6d1a3373adca7aef0e17b0afdce648151c3bf47aa7acae6e7450241d4 | 已证实 |
| 分段选中态 | 选中项 = `model.getActiveGroupId()`；`SegmentedButton.selectedItem` 初始化同值 | `UtilsKt` · `createModelSwitcher` · `UtilsKt.kt:82-90` | ev_c65ff9f6d1a3373adca7aef0e17b0afdce648151c3bf47aa7acae6e7450241d4 | 已证实 |
| 切换回调 | 选中后 `model.selectGroup(group)` + `model.commit(true)`；ComboBox 分支同样 `selectGroup` + `commit(true)` | `UtilsKt` · `createModelSwitcher` · `UtilsKt.kt:72-80,90-94` | ev_c65ff9f6d1a3373adca7aef0e17b0afdce648151c3bf47aa7acae6e7450241d4 | 已证实 |
| 分组模型 | 解析器按名称分组，末尾追加固定「URL only」分组（空解析器列表） | `com.intellij.database.dataSource.url.template.UrlEditorModel` · 构造器 · `UrlEditorModel.java:25-40` | ev_425603641d198f96489bd35cc21ea9c2ccbcf61079b4717f1543c0f051c59238 | 已证实 |
| URL only 判定 | `isUrlOnly()` = 当前活动分组为末位分组 | `UrlEditorModel` · `isUrlOnly` · `UrlEditorModel.java:301-303` | ev_425603641d198f96489bd35cc21ea9c2ccbcf61079b4717f1543c0f051c59238 | 已证实 |
| 切到 / 退出 URL only | `setUrlOnly(true)` 选末位分组；`false` 选 default 分组（无 default 则 0）；同时置冷启动标记 | `UrlEditorModel` · `setUrlOnly`/`getDefaultIdx` · `UrlEditorModel.java:305-320` | ev_425603641d198f96489bd35cc21ea9c2ccbcf61079b4717f1543c0f051c59238 | 已证实 |
| 分组切换参数转移 | 切组时若新组 URL 不合法且与旧组共有参数，转移参数；否则清错误、回写 URL；触发 `URL_CHANGED` 失效 | `UrlEditorModel` · `selectGroup` · `UrlEditorModel.java:273-290` | ev_425603641d198f96489bd35cc21ea9c2ccbcf61079b4717f1543c0f051c59238 | 已证实 |

## 3. URL 多行框

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| URL 编辑框 | `EditorTextField`（PLAIN_TEXT）+ `ExpandableEditorSupport`；弹窗编辑器开启软换行；粘贴时整段选中去首尾空白 | `DynamicJdbcUrlEditor` · 构造器 · `DynamicJdbcUrlEditor.java:273-315` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| URL 子面板网格 | `GridLayoutManager(2, 6)`，`setVGap(0)`；标签 col0，字段 col1 跨 5 | `DynamicJdbcUrlEditor` · 构造器 · `DynamicJdbcUrlEditor.java:317-323` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| URL 下方提示 | 带认证：小字号词条 `data.source.editor.url.ad`；无认证：常规字号 + `General.Warning` 图标，词条 `tab.connection.templates.avoid.credentials.warning`；提示行上方 `Box.createVerticalStrut(4)` | `DynamicJdbcUrlEditor` · 构造器 · `DynamicJdbcUrlEditor.java:324-336` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 文档监听回写 | URL 文档变更（非更新中）→ `model.setUrl(text)` + `model.commit(true)` | `DynamicJdbcUrlEditor` · 构造器文档监听 · `DynamicJdbcUrlEditor.java:283-291` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |

## 4. 切 URL only 时字段禁用 / 隐藏联动

| 联动项 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 参数面板按分组重建 | 切组后 `setCurrentTag(idx)` 重建构造面板：取当前分组的头组/尾组组件；头、尾均为空（URL only 分组无解析器参数）时，只放认证面板；否则按 头组 + 认证面板（`isNeeded()` 时）+ 尾组排列 | `DynamicJdbcUrlEditor` · `setCurrentTag` · `DynamicJdbcUrlEditor.java:772-806` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 面板垂直间距 | 非首块面板 `Borders.emptyTop(getVSpacing())`，间距 12 | `DynamicJdbcUrlEditor` · `setCurrentTag` · `DynamicJdbcUrlEditor.java:799-804`；`getVSpacing` `:494-496` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 模型状态同步 | `stateChanged`：回写 URL 文本框 → `setCurrentTag` → 把模型参数推入参数面板 → 认证 widget `updateFromUrl` → `updateUrlFieldState` → 触发变更回调 | `DynamicJdbcUrlEditor` · `stateChanged` · `DynamicJdbcUrlEditor.java:415-449` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| URL 框禁用态 | 未发现对 URL 编辑框 `setEnabled(false)`；URL only 下 URL 框保持可编辑，仅刷新错误/参数高亮 | `DynamicJdbcUrlEditor` · `updateUrlFieldState` · `DynamicJdbcUrlEditor.java:827-859` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 认证面板保留条件 | 头/尾均空时认证面板直接放入；有参数组时认证面板仅 `isNeeded()` 才放入 | `DynamicJdbcUrlEditor` · `setCurrentTag` · `DynamicJdbcUrlEditor.java:780-791` | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 「重写上方设置」提示词条 | 该中文提示对应的 bundle key 未在本轮 URL 编辑器/模型类内定位 | — | — | TODO(evidence)：提示词条与显隐条件待补 |

## 5. 未证实 / TODO

1. 驱动锁角标（`locked.svg` / `lockUltimate.svg`）的绑定类与叠加条件，需在驱动侧栏（driver side tab / `DatabaseDriverConfigurable`）继续定位。
2. 「重写上方设置」提示文案的 bundle key、触发条件与联动字段未定位。
3. 各解析器分组下具体参数字段的默认可见性，由驱动 `TypesRegistryUi` / 参数 holder 决定，未逐驱动核对。
