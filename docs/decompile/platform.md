# 平台层取证（JBTabbedPane / DialogWrapper / Tree / JBList / SegmentedButton）

口径：本表只填在 DataGrip 反编译源码里读到的值；取不到的项标「本轮未取到」并写明卡点，不用推测填。证据格式：`jar 名 · sha256 前 8 位 · 类全名.方法 · 反编译文件:行号 · evidence id`。反编译产物目录 `C:\ds-vf\platform\out`，外部类路径挂 DataGrip `lib`。动态测宽类像素值（控件高 27/22、标签列宽 64/69、栏宽 45/248/294）维持对照表附录 D 的截图量测结论，不进本表。

## 1. JBTabbedPane 页签高度 / 内边距 / 选中指示条

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 页签标签构造 | `insertTab` 建 `JLabel` 标签，边框 `Borders.empty(1)`，字体取面板 `getFont()`，再挂为 TabComponent | `intellij.platform.ide.jar`(0511917C) · `com.intellij.ui.components.JBTabbedPane.insertTab` · `JBTabbedPane.java:57-61` | ev_897852a55119901c8dc7b5ac9d394b8249cab65a40c2181a42fb0a7737fc7d5d | 已证实 |
| 组件内边距 | `myTabComponentInsets = UIUtil.PANEL_SMALL_INSETS`，可经 `setTabComponentInsets` 覆盖；`setInsets` 把该边距加到内容组件 | `intellij.platform.ide.jar`(0511917C) · `JBTabbedPane.<init>/setInsets/getInsetsForTabComponent/setTabComponentInsets` · `JBTabbedPane.java:26,101-120` | ev_897852a55119901c8dc7b5ac9d394b8249cab65a40c2181a42fb0a7737fc7d5d | 已证实 |
| 页签高度 | `JBTabbedPane` 内无显式页签高度/行高常量；高度由 JTabbedPane 外观（LAF）+ 标签 preferred size 推导 | `intellij.platform.ide.jar`(0511917C) · `JBTabbedPane` · 全类无高度常量 | ev_897852a55119901c8dc7b5ac9d394b8249cab65a40c2181a42fb0a7737fc7d5d | 已证实（源码无高度常量） |
| TabLabel 内边距 | `apply()` 用 `EmptyBorder(labelInsets)` 设标签边框；`iconTextGap` 设图标文字间距；内容占位边框取 `contentInsetsSupplier.apply(actionsPosition)` | `intellij.platform.ide.jar`(0511917C) · `com.intellij.ui.tabs.impl.TabLabel.apply` · `TabLabel.kt:443-453` | ev_5aab405a2a8ea75d596853a789b996a2b42ff7eb376e21ad9c578448aa7a1668 | 已证实 |
| 选中指示条（下划线） | 下划线高度取 `tabs.tabPainter.getTabTheme().underlineHeight`；指示条绘制在 painter 层，`TabLabel` 自身不画指示条 | `intellij.platform.ide.jar`(0511917C) · `TabLabel.paintFadeout` · `TabLabel.kt:256` | ev_5aab405a2a8ea75d596853a789b996a2b42ff7eb376e21ad9c578448aa7a1668 | 已证实 |
| 拖拽圆角与偏移 | 拖拽圆角取 `Button.hoverArc()`；顶部偏移 `JBUI.scale(6)`，底部偏移为顶部 ×2 + `JBUI.scale(1)` | `intellij.platform.ide.jar`(0511917C) · `TabLabel.getDropTargetArc/getDropTargetTopOffset/getDropTargetBottomOffset` · `TabLabel.kt:227-239` | ev_5aab405a2a8ea75d596853a789b996a2b42ff7eb376e21ad9c578448aa7a1668 | 已证实 |

## 2. DialogWrapper OK / Cancel / Apply 按钮构造与启用刷新链

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 动作构造 | `createDefaultActions()` 建 `OkAction` / `CancelAction` / `HelpAction`；`createActions()` 返回 OK + Cancel（可选 Help） | `intellij.platform.ide.jar`(0511917C) · `com.intellij.openapi.ui.DialogWrapper.createDefaultActions/createActions` · `DialogWrapper.java:377-380,959-963` | ev_ece6e6563ae1bca00c00d5b183d8d5fa67938e49493e10eb4a72783047b2a37a | 已证实 |
| OK 启用判据 | `isOKActionEnabled()` 读 `myOKAction.isEnabled()`；`setOKActionEnabled(boolean)` 直接 `myOKAction.setEnabled` | `intellij.platform.ide.jar`(0511917C) · `DialogWrapper.isOKActionEnabled/setOKActionEnabled` · `DialogWrapper.java:1289-1295` | ev_ece6e6563ae1bca00c00d5b183d8d5fa67938e49493e10eb4a72783047b2a37a | 已证实 |
| 校验定时刷新链 | `initValidation()` 定时跑 `doValidateAll()` → `updateErrorInfo()` → EDT 内 `setOKActionEnabled(ContainerUtil.all(info, okEnabled))` | `intellij.platform.ide.jar`(0511917C) · `DialogWrapper.initValidation/updateErrorInfo` · `DialogWrapper.java:1201-1210,366-374` | ev_ece6e6563ae1bca00c00d5b183d8d5fa67938e49493e10eb4a72783047b2a37a | 已证实 |
| DialogPanel 校验回调 | 中心面板为 `DialogPanel` 时 `registerValidators` 回调内 `setOKActionEnabled(and(map.values(), okEnabled))` | `intellij.platform.ide.jar`(0511917C) · `DialogWrapper.<init>` 面板装配段 · `DialogWrapper.java:1126-1129` | ev_ece6e6563ae1bca00c00d5b183d8d5fa67938e49493e10eb4a72783047b2a37a | 已证实 |
| OkAction 触发链 | `OkAction.doAction` 先 `doValidateAll()`；有未通过项则聚焦首个问题组件、`updateErrorInfo` + `startTrackingValidation`，否则 `doOKAction()` | `intellij.platform.ide.jar`(0511917C) · `DialogWrapper$OkAction.doAction` · `DialogWrapper.java:1775-1804` | ev_ece6e6563ae1bca00c00d5b183d8d5fa67938e49493e10eb4a72783047b2a37a | 已证实 |
| Apply 按钮装配与启用 | `DialogWrapper` 无内置 `myApplyAction` 字段；Apply 按钮由子类或平台层另行装配，本类未反编译到对应动作 | `intellij.platform.ide.jar`(0511917C) · `DialogWrapper` 全类无 Apply 字段 | ev_ece6e6563ae1bca00c00d5b183d8d5fa67938e49493e10eb4a72783047b2a37a | 本轮未取到：Apply 装配/刷新链不在本类，需在子类或平台 dialog 层继续取证 |
| 按钮快捷键（Alt+A 一类） | `DialogWrapper` 内未绑定对话框按钮快捷键；快捷键映射属平台动作定义层 | — | — | 本轮未取到：卡点为平台动作定义层未反编译 |

## 3. Tree 行高来源

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 树基类归属 | 平台 jar 内无独立 `JBTree` 类；数据库树基类为 `com.intellij.ui.treeStructure.Tree`（extends `JTree`），表格内树为 `JBTreeTable$MyTree` | `intellij.platform.ide.jar`(0511917C) · `com.intellij.ui.treeStructure.Tree`；`com.intellij.ui.components.JBTreeTable$MyTree` | ev_5d3ce62cb31f60ecdd2b03bdf8a39e9b0ede99351634538463691e681f398003 | 已证实 |
| 行高取值优先级 | `getDefaultRowHeight()`：`getRowHeight() > 0` 用显式行高；否则回退主题 token `CurrentTheme.Tree.rowHeight()`；再否则为 0（交 JTree 默认按 renderer preferred size） | `intellij.platform.ide.jar`(0511917C) · `Tree.getDefaultRowHeight` · `Tree.java:1037-1048` | ev_5d3ce62cb31f60ecdd2b03bdf8a39e9b0ede99351634538463691e681f398003 | 已证实 |
| 是否硬编码 25 | `Tree` 基类未显式 `setRowHeight(25)`；本轮反编译范围内未见 25px 行高常量 | `intellij.platform.ide.jar`(0511917C) · `Tree` 全类 | ev_5d3ce62cb31f60ecdd2b03bdf8a39e9b0ede99351634538463691e681f398003 | 已证实（源码无 25 常量） |
| 渲染器偏好尺寸 | JTree 默认按 `TreeCellRenderer` 偏好尺寸；本轮未解具体树渲染器实现类 | — | — | 本轮未取到：卡点为具体渲染器类不在本轮反编译范围 |

## 4. 列表选中态圆角与内边距

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 列表 UI 归属 | `JBList` 未显式 `setRowHeight`；`setUI` 时 BasicListUI 被替换为 `WideSelectionListUI`（受 registry `ide.wide.selection.list.ui` 控制） | `intellij.platform.ide.jar`(0511917C) · `com.intellij.ui.components.JBList.setUI` · `JBList.java:165-170` | ev_e0e15f7cc0b0cd57b83d0eea8fdc8825aea833d89f87d8f8dea3e85fef27bd89 | 已证实 |
| 选中背景绘制 | 选中行背景 `fillRect` 整行；背景依次取 `RenderingUtil.getSelectionBackground` / hover 背景 / `ColoredItem` 自定义色 | `intellij.platform.ide.jar`(0511917C) · `WideSelectionListUI.paintCell/getBackground` · `WideSelectionListUI.java:64-67,119-134` | ev_54b47dfdd01c375b1202d7b6c528608b2f118b9709eb53c2ca9c1a8b0f59af49 | 已证实 |
| 焦点行圆角 | 焦点行矩形由 `RectanglePainter.DRAW.paint(..., 0)` 绘制，圆角半径传 0；未在 UI 层取圆角常量 | `intellij.platform.ide.jar`(0511917C) · `WideSelectionListUI.paintCell` · `WideSelectionListUI.java:104,108` | ev_54b47dfdd01c375b1202d7b6c528608b2f118b9709eb53c2ca9c1a8b0f59af49 | 已证实 |
| 选中内边距 | UI 层无独立选中内边距常量；渲染器组件挂在 `rendererPane` 上，行内 insets 由各 `ListCellRenderer` 自定 | `intellij.platform.ide.jar`(0511917C) · `WideSelectionListUI.paintCell` · `WideSelectionListUI.java:70-78` | ev_54b47dfdd01c375b1202d7b6c528608b2f118b9709eb53c2ca9c1a8b0f59af49 | 已证实（UI 层无 insets 常量） |
| 渲染器 insets 具体值 | 本轮未解 `ListCellRenderer` 实现，渲染器内部内边距取值未取到 | — | — | 本轮未取到：卡点为具体渲染器类不在本轮反编译范围 |

## 5. SegmentedButton 尺寸与间距

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| DSL 接口 API | `SegmentedButton<T>` 接口只声明 `resizableColumn()` / `gap()` / `customize()` / `maxButtonsCount()` 等 API，接口层无尺寸常量；默认最大按钮数 `DEFAULT_MAX_BUTTONS_COUNT = 6` | `intellij.platform.ide.jar`(0511917C) · `com.intellij.ui.dsl.builder.SegmentedButton` · `SegmentedButton.kt:13-66` | ev_7110a4dd595529df61606fcfc486fb96b80f0eac5ceab6675b7f561c3a02540d | 已证实 |
| 分段边框圆角 | `SegmentedButtonBorder` 圆角取 `DarculaUIUtil.BUTTON_ARC`；焦点/选中走 `DarculaUIUtil.paintOutlineBorder`；边框内边距 `JBUI.insets(BW.unscaled + LW.unscaled)`；边框非不透明 | `intellij.platform.ide.impl.jar`(F09212EF) · `com.intellij.ui.dsl.builder.components.SegmentedButtonBorder.paintBorder/getBorderInsets` · `SegmentedButtonBorder.kt:30,38,48-55` | ev_e0feb48f94074f62547fa3e3076f9244c8d15e30f472cd5e4ea86f24d38f457b | 已证实 |
| 选中配色 | `SegmentedButtonLook` 按状态取背景：聚焦选中 `SegmentedButton.FOCUSED_SELECTED_BUTTON_COLOR`，普通选中 `SELECTED_BUTTON_COLOR`，悬停 `ActionButton.hoverBackground()` | `intellij.platform.ide.impl.jar`(F09212EF) · `SegmentedButtonLook.getStateBackground` · `SegmentedButtonLook.kt:14-33` | ev_b78b515483334aab006e955ae6686f15e1f50b31236102a9809774523b71420a | 已证实 |
| 按钮高度与按钮间距 | `SegmentedButtonComponent` 反编译失败（vineflower NPE：`n.simpleName` 为 null），组件高度与按钮间距常量未取到 | `intellij.platform.ide.impl.jar`(F09212EF) · `com.intellij.ui.dsl.builder.components.SegmentedButtonComponent` | ev_8a7df14cee9eb826495f349de10284ad74030e4365b47700dbd6c65fbd8b584e | 本轮未取到：卡点为反编译器无法解析该 Kotlin 组件类，需换 CFR/Procyon 或读字节码 |

## 6. 本轮未取到 / 卡点汇总

1. Apply 按钮装配与启用刷新链：`DialogWrapper` 无内置 Apply 动作字段，需在数据源配置子类或平台 dialog 层继续取证。
2. 对话框按钮快捷键（Alt+A 一类）：平台动作定义层未反编译。
3. 具体树渲染器 / 列表渲染器内部内边距取值：渲染器实现类不在本轮反编译范围。
4. SegmentedButton 组件高度与按钮间距：`SegmentedButtonComponent` 被 vineflower 反编译阻断，需换反编译器或读字节码。
