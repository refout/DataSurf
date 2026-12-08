# 架构页（Schemas）反编译取证

- 取证对象：`intellij.database.impl.jar`（`C:\Users\xizxi\AppData\Local\Programs\DataGrip\plugins\DatabaseTools\lib\modules\`）
- 取证方式：ZipFile 按包路径解出指定 class → vineflower 1.12.0 反编译（JBR `jbr/bin/java.exe`）
- 解包目录：`C:\ds-vf\schemas\extract`；反编译输出：`C:\ds-vf\schemas\src`
- 反编译类：`DataSourceSchemasPanel`、`DataSourceSchemasPanel$MyScopeEditor`、`DataSourceScopeEditor`、`DataSourceScopeEditorTree`、`DataSourceScopeEditorUtilKt`、`DbCheckBoxTree`
- 证据口径：证据以「类名 + 方法 + 文件:行号」给出，行号对应上述输出目录里的文件；类清单另有 craft-anything 证据 id。
- craft-anything 证据 id（类检索 `java-classes-find --path intellij.database.impl.jar --query DataSourceSchemasPanel`，9/2406 命中，jar sha256 `79ca7668…`）：`ev_535f23e37abc48988d5782d9602c1bd4e00e5f4d6eabec23f6ee7b8717b7961e`；工程目录 `C:\ds-cany-schemas`。
- 日期：2026-12-08

## 1. 面板骨架

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | 是否已证实 |
| --- | --- | --- | --- |
| 根面板 | `JPanel` + `GridLayoutManager(2, 1, Insets(0,0,0,0), -1, -1)`：第 0 行是树，第 1 行是「架构模式 / 对象筛选器」条 | `DataSourceSchemasPanel.构造器` · `DataSourceSchemasPanel.java:174-175` | 已证实 |
| 树面板 | `JPanel` + `BorderLayout`；上边框 `Borders.customLine(OnePixelDivider.BACKGROUND, 0,0,1,0)`（1px 顶分隔线）；`myScopeEditor.getComponent()` 加在 `Center` | `DataSourceSchemasPanel.java:194-196` | 已证实 |
| 树面板在根中的约束 | `GridConstraints(0,0,1,1, fill=3, anchor=3)`（上下左右都撑满） | `DataSourceSchemasPanel.java:178` | 已证实 |
| 底部条面板 | `JPanel` + `GridLayoutManager(3, 2)`；内边距 `BorderFactory.createEmptyBorder(8, 12, 8, 12)`（上 8 / 左 12 / 下 8 / 右 12） | `DataSourceSchemasPanel.java:179-182` | 已证实 |
| 底部条占位 | 架构模式输入框在 (0,1)、对象筛选器在 (1,1)、第三行 `myOptionsPanel` 跨两列 (2,0,1,2)；标签占 (0,0) 与 (1,0) | `DataSourceSchemasPanel.java:183-191` | 已证实 |

## 2. 底部两个带展开按钮的输入框

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | 是否已证实 |
| --- | --- | --- | --- |
| 架构模式（Schema pattern）控件类型 | `ExpandableTextField`（不是普通 TextField），字体强制与对象筛选器一致 | `DataSourceSchemasPanel.java:118-123` | 已证实 |
| 对象筛选器（Object filter）控件类型 | `ExpandableTextField`，绑定 `ExpandableEditorSupport`，带 tooltip 词条 | `DataSourceSchemasPanel.java:95,118-132` | 已证实 |
| 展开按钮行为 | `ExpandableEditorSupport` 挂在同一个字段上，快捷键注册到字段本身（`registerCustomShortcutSet(..., myObjectFilter)`） | `DataSourceSchemasPanel.java:124-154` | 已证实 |
| 标签词条 | 架构模式 = `data.source.editor.schema.pattern.label`；对象筛选器 = `data.source.object.filter.label`（bundle `messages/DatabaseBundle`） | `DataSourceSchemasPanel.java:185,189` | 已证实 |
| 标签与字段关联 | `setLabelFor(...)` 分别指向两个输入框，点标签聚焦对应字段 | `DataSourceSchemasPanel.java:192,203` | 已证实 |
| 落库字段 | 架构模式 → `dataSource.setSchemaMapping(...)`；对象筛选器 → `dataSource.setObjectPattern(StringUtil.nullize(text))`（空串归一成 null） | `DataSourceSchemasPanel.java:286-287,297` | 已证实 |

## 3. 树本体

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | 是否已证实 |
| --- | --- | --- | --- |
| 树组件类型 | `FilteringTree<CheckedTreeNode, DbNamespaceNode>`（平台筛选树 + 勾选节点），不是自绘树 | `DataSourceScopeEditor.getFilteringTree` · `DataSourceScopeEditor.java:203-204` | 已证实 |
| 根节点构造 | `new DbNamespaceNode(null, null, null){...}` 作为树根，节点对象是 `DbNamespaceNode` | `DataSourceScopeEditor.java:101` | 已证实 |
| 树容器 | `JPanel(BorderLayout)` + `ScrollPaneFactory.createScrollPane(tree, true)`（带滚动） | `DataSourceScopeEditor.java:128-130` | 已证实 |
| 节点头部工具条 | `ActionToolbar("DbSourceScopeEditor")`，动作组由 `createTreeActions()` 提供，含 `CollapseAllAction` / `ExpandAllAction` | `DataSourceScopeEditor.java:153-155,402,417` | 已证实 |
| 节点头部上边线 | `Borders.customLine(OnePixelDivider.BACKGROUND, 0,0,1,0)`，1px | `DataSourceScopeEditor.java:127` | 已证实 |
| 搜索 | `installSimple()` / `SpeedSearchSupply`，`getSearchModel().updateStructure()` 驱动结构刷新 | `DataSourceScopeEditor.java:157,187,254` | 已证实 |
| 选中态写入模型 | `getEditorState()` → `DbNamespacesTree.buildPattern(root, perm)`；勾选变化后 `myTree.recheck(mySelectedScope)` | `DataSourceScopeEditor.java:207-230,243-250` | 已证实 |

## 4. 勾选与启用传播

| 控件/结构 | DataGrip 值 | 源码类名 + 方法 + 文件:行号 | 是否已证实 |
| --- | --- | --- | --- |
| 勾选回调 | `onNodeChecked(node)` → `setNodeState(searchModel.getNode(node), node.isChecked())` | `DbCheckBoxTree.java:46-50` | 已证实 |
| 空格键切换 | `processKeyEvent` 取当前节点勾选态取反后 `setNodeState(...)`，随后 `updateFromNodes()` | `DbCheckBoxTree.java:62-73` | 已证实 |
| 全量回算 | `updateFromNodes()` → `updateEnabled(this, null)` | `DbCheckBoxTree.java:81-82` | 已证实 |
| 状态变化回调 | `onNodeStateChanged(treeNode)` → `super.onNodeStateChanged` + `updateEnabled(tree, node)` | `DbCheckBoxTree.java:90-95` | 已证实 |
| 启用判定 | `shouldBeEnabled(n, searchModel)`：父节点未启用则子不可用；父节点为 null 时按「全部节点」`parent.getAllNode(kind)` 取对应 all 节点判断 | `DbCheckBoxTree.java:130-148` | 已证实 |
| 不可用时级联禁用子节点 | `disableAllChildren(node, searchModel)` 递归 | `DbCheckBoxTree.java:148-154` | 已证实 |
| 半选（⊟）实现 | 由平台 `FilteringTree` + `CheckedTreeNode` 统一维护父/子聚合，数据库层没有自写三态算法；本类只负责「启用/禁用」与状态回写 | `DbCheckBoxTree.java`（全类） | 已证实（实现位置） |
| 半选的具体聚合公式 | 平台 `com.intellij.ui.CheckedTreeNode` / `CheckboxTree` 内部实现，本次未反编译该类 | — | 未证实 · TODO(evidence)：需补 `com.intellij.ui.CheckedTreeNode` |

## 5. 与现状实现的差异（给实现方）

| 项 | DataGrip | 我们现状 | 处理 |
| --- | --- | --- | --- |
| 底部条位置 | 树在根面板第 0 行、底部条在第 1 行，底部条内边距 8/12/8/12 | 字段散落 | 按 GridLayoutManager(2,1) 重排 |
| 两个输入框 | `ExpandableTextField` + 展开按钮，空串归一 null | 无 | 新增，含展开按钮 |
| 树类型 | FilteringTree + CheckedTreeNode（平台三态） | 自建平铺 CheckBox 列表 | 需换成树 + 三态 |
| 顶部工具条 | 折叠全部 / 展开全部 等动作 + 搜索 | 无 | 补 |

## 6. TODO

- `com.intellij.ui.CheckedTreeNode` / `CheckboxTree` 的三态聚合公式（父半选判据）待反编译确认。
- 树行高、缩进像素、勾选框尺寸：数据库层无常量，属平台外观（`DbCheckBoxTree` 未设行高），需主题 token 层或运行时量测。
- 树节点层级文案（「所有数据库」「所有架构」「默认架构」「默认数据库」）的词条 key 尚未逐条定位。

## 7. 树侧数据库筛选浮层（数据源节点徽标弹出）

> 目标：核对树数据源节点右侧徽标点击后弹出的数据库勾选浮层——宿主类、勾选写回模型、「添加模式」动作、总开关与单库关系，以及截图顶部标题的真实含义。
>
> 取证对象：`intellij.database.impl.jar`（`C:\Users\xizxi\AppData\Local\Programs\DataGrip\plugins\DatabaseTools\lib\modules\intellij.database.impl.jar`，sha256 前 8 位 `79CA7668`）。

### 7.1 浮层宿主与标题

| 项 | 结论 | 位置 | 状态 |
| --- | --- | --- | --- |
| 宿主类 | 浮层由 `DataSourceUiUtil.buildHiddenNamespacesPopup(project, dataSource, selection)` 构建，内嵌 `DataSourceScopeEditor`，经 `JBPopupFactory.createComponentPopupBuilder(editor.getComponent(), editor.getTree())` 装配为可移动、可调整大小的弹窗 | `DataSourceUiUtil.java:163-199`（builder 链 `192-199`） | 已证实 |
| 标题设置 | builder 链上**未调用 `setTitle`**；仅 `setAdText(DatabaseBundle.message("manage.data.sources.ad"))`，即底部提示条，不是标题 | `DataSourceUiUtil.java:199` | 已证实 |
| 词条 | `manage.data.sources.ad` = 「按 Enter 或点击列表外部以应用」；`label.add.pattern` = 「添加模式」；`data.source.scope.editor.tree.all.node.pattern` = 「所有 {0}」；`data.source.scope.editor.tree.current.node.pattern` = 「默认{0}」 | `DatabaseBundle.properties` | 已证实 |
| 证据 id | `ev_d2ec7c8bccb82e3ea527281ed0a33801d6e4a34d0c3ca245d0877b44ab3a2237` | — | — |

### 7.2 勾选写回的模型

| 项 | 结论 | 位置 | 状态 |
| --- | --- | --- | --- |
| 初始值来源 | 打开浮层时，编辑器状态取自 `dataSource.getIntrospectionScope()`、`dataSource.getSchemaMapping()`、`dataSource.getFakeCurrentSchema()` | `DataSourceUiUtil.java:185-188` | 已证实 |
| 回写动作 | 弹窗 final runnable 内取 `editor.getFakeCurrentSchema()` 与 `editor.getSchemaMapping()`；与现值比较，有变化才 `dataSource.setFakeCurrentSchema(...)` / `dataSource.setSchemaMapping(...)`，再 `DataSourceStorage.updateDataSource` 落盘、`applyMappings` 重放映射，并排队 scope 内省任务 | `DataSourceUiUtil.java:227-245` | 已证实 |
| 对应我方状态 |  introspection scope / schema mapping 对应我方 `ConnectionProfile.SchemasPattern`（架构模式表达式）与 `ConnectionProfile.ObjectFilter`（对象筛选器表达式）；浮层与数据源对话框「架构页」读写同一份 `ConnectionProfile`，不落第二套 | `ConnectionProfile.cs` | 已证实（口径映射） |
| 证据 id | `ev_b8de0612c5875038e6c8b6c8dfdfdc5629073bd6cf98cb9209198d5579d7ab40` | — | — |

### 7.3 「添加模式」动作

| 项 | 结论 | 位置 | 状态 |
| --- | --- | --- | --- |
| 动作性质 | **不是独立对话框**。行内 `add_pattern` hover 标签点击后调用 `DataSourceScopeEditor.addPattern(editor, parent, meta)` | `DataSourceScopeEditor.java:586-604`（挂载）、`448-462`（实现） | 已证实 |
| 具体行为 | 插入 `PatternWrapper` 通配符节点（初始通配符 `abc.*`），挂到父节点过滤子级，置勾选，随后 `startEditingAtPath(...)` 进入行内单元格编辑，直接改通配符文本 | `DataSourceScopeEditor.java:448-462` | 已证实 |
| 我方移植 | 本 PR 浮层为扁平勾选列表，未移植行内通配符编辑；「添加模式」先做只读入口（`TODO(evidence)`），不自造对话框 | — | 已证实（原端行为） |
| 证据 id | `ev_519387b03252efe5d285d95cc34a849e13eec8e8c606bac8213ed0797c746297` | — | — |

### 7.4 总开关与单库勾选的关系

| 项 | 结论 | 位置 | 状态 |
| --- | --- | --- | --- |
| 关系 | **聚合，非互斥**。「所有数据库」为根节点；单库勾选向上回传父节点三态，总开关向下批量勾选全部子节点 | `DataSourceScopeEditor.java:580-608`（内部类 `MyTree`） | 已证实 |
| 三态实现 | 父/子三态聚合由平台 `CheckedTreeNode` / `FilteringTree` 维护，数据库层不自写三态算法；半选（⊟）判据公式未在本次反编译范围 | `CheckedTreeNode`（平台类，未展开） | 聚合关系已证实；三态公式未证实，沿用 §6 TODO |
| 证据 id | `ev_28cba47da388a997cd913f243971dc4f44797f1d5ac38c439bbc7d64a833d6aa` | — | — |

### 7.5 截图顶部「0 个连接」标题（待核）

| 项 | 结论 | 位置 | 状态 |
| --- | --- | --- | --- |
| 标题来源 | `buildHiddenNamespacesPopup` 路径未设置任何标题；`DatabaseBundle.properties` 未检索到「{0} 个连接」形态的词条。截图顶部该标题在本路径未定位到对应实现，**含义未证实**，不作为我方文案依据 | `DataSourceUiUtil.java:163-252`；`DatabaseBundle.properties` | 未证实 · TODO(evidence) |
| 证据 id | `ev_38ee0e9bf8c4e333c6c982fc6fed8b3783d8e2aa5d87a8a0cc4b61addbda1c77` | — | — |
