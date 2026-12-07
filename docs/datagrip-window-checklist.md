# 必须开窗核对清单（第三阶段，本轮不执行）

> 本清单只列项，不做开窗操作。条目并入 GUI 串行队列后，在 DataGrip 2026.3 本机实拍核对；每条需记录截图文件名与文档链接，冲突按 `ui-parity-plan.md` §10 挂起裁定。

## 一、交互语义与命中区域

| # | 核对项 | 文档链接 | 现状代码线索 | 核对要点 |
| --- | --- | --- | --- | --- |
| W1 | 排序触发点：排序图标热区 vs 列名区域裸点行为 | `https://www.jetbrains.com/help/datagrip/2026.3/tables-sort.html` | `ResultGridView.HeaderGesture.cs:16-31`；`ResultGridView.HeaderMenu.cs:89-94` | DG 裸点图标是否直接排序；图标热区范围；点列名是否仅选列；Alt 叠加手势是否一致 |
| W2 | 多列排序级别号位置与字号（含首列 1） | 同上 | `ResultGridView.Rendering.cs:217-251` | 级别号相对箭头 / 列名的位置、字号、颜色；首列是否显示 1；2/3 后续编号样式 |
| W3 | 列头右键菜单条目集与顺序 | `https://www.jetbrains.com/help/datagrip/2026.3/data-editor-and-viewer.html` | `ResultGridView.HeaderMenu.cs`、`ResultGridView.Interaction.cs:239-576` | 菜单分组、条目文案、分隔线位置；「使列适应窗口」「添加到 ORDER BY 升/降序」等项是否与 DG 同位 |
| W4 | 列头筛选浮层取值列表与筛选历史 | `https://www.jetbrains.com/help/datagrip/2026.3/tables-filter.html` | `ResultGridView.Filter.cs` | 浮层尺寸、搜索框位置、全选 / 清空 / 取消按钮；Alt+↓ 历史下拉形态 |
| W5 | 单元格右键菜单分组与多算子条件 | 同上 | `ResultGridView.Interaction.cs:383-416` | Filter by 子菜单算子集（等于 / 不等于 / 大于 / 小于 / 包含等）按值类型的变化 |
| W6 | 分页导航栏位置与页数控件 | `https://www.jetbrains.com/help/datagrip/2026.3/rows.html` | `ResultGridView.Paging.cs` | 分页栏浮层位置（Grid 底部左右 / 工具条）；页大小切换控件形态；Ctrl+Alt+↑↓ 行为 |
| W7 | 值编辑器窗格布局（换行 / 格式化 / 数组网格） | `https://www.jetbrains.com/help/datagrip/2026.3/tables-view-data.html` | `CellTextWindow.cs:40,44` | 软换行开关、格式化按钮位置；数组专用网格；Hide Deleted Elements |
| W8 | 记录视图单 / 双列布局 | 同上 | `GridRecordWindow.cs` | 字段标签与值控件排布；双列切换；导航上一条 / 下一条 |
| W9 | 图表视图系列配置与导出 | 同上 | `GridChartWindow.cs` | 多系列面板、系列设置（Add Column / Modifier）、导出 PNG 入口；各图型默认配色 |
| W10 | 聚合视图汇总控件 | 同上 | `ResultGridView.Aggregate.cs` | 汇总算子菜单、选多格后的汇总回显位置；复制汇总结果 |

## 二、设置项归属与默认值

| # | 核对项 | 文档链接 | 现状代码线索 | 核对要点 |
| --- | --- | --- | --- | --- |
| W11 | 数据编辑器设置树分组（Limitations / Data Presentation / Controls Customization / Data Sorting / Data Modification） | `https://www.jetbrains.com/help/datagrip/2026.3/settings-tools-database-data-views.html` | `SettingsWindow.DataEditor.cs`、`UiSettings.cs` | 设置项归属分组；开关默认态；数值默认（页大小 500、预取 100、历史 10、单值 20480） |
| W12 | Sort via ORDER BY 开关位置与适用口径 | `tables-sort.html` | 无对应实现 | Show Options Menu 内开关位置；查询结果集下该开关是否禁用 |
| W13 | Query Execution 设置页（结果输出位置 / 新页签 / 页签名） | `https://www.jetbrains.com/help/datagrip/2026.3/run-a-query.html` | `SettingsWindow.SqlExecution.cs` | 结果落新页签、页签名规则（注释后文本）、固定页签入口 |
| W14 | 执行计划面板（树形 / 原始 / Analyze + Buffers） | 同上 | `PlanView.cs:55-56` | 页签命名、复制计划文本按钮位置；Analyze  buffers 列 |
| W15 | 查询历史对话框形态（筛选 / 双击粘贴 / Delete 单条） | 同上 | `HistoryPanel.cs:34,150` | 历史条目列、筛选框、单条删除按钮 / 快捷键；双击回写控制台 |

## 三、第二轮矩阵展开补充（W16–W25）

| # | 主题 | 核对项 | 文档链接 | 现状代码线索 | 核对要点 |
| --- | --- | --- | --- | --- | --- |
| W16 | Database Explorer | 树内对象类型 item filter 勾选面板、Object filter 正则语法提示 | `https://www.jetbrains.com/help/datagrip/2026.3/database-explorer.html#filter-database-objects` | 无对应实现；独立搜索窗 `Schema/Windows/ObjectSearchWindow.cs:55` | DG Filter 弹窗类型勾选（All / None / Invert）形态；Object filter 模式语法与 Ctrl+Q 提示；核对我方缺哪个 |
| W17 | Database Explorer | 树视图选项分组开关（Data Sources / Databases and Schemas / Server and Database Objects / Object Elements / Schema Objects） | `database-explorer.html#customize-the-view-of-objects` | `Schema/Tree/TreeGroupingModel.cs:32`、`TreeGroupingPanel.cs:15-17` | View Options 分组清单逐项实拍；分组生效口径；我方按类型 / 名称分组与 DG 差距 |
| W18 | Database Explorer | 数据源配色 Set Color 子菜单与颜色显示区域 | `database-explorer.html#assign-colors-to-folders-and-database-objects` | `SchemaTree.ColorTags.cs:19`；菜单 `SchemaTree.AlterMenus.cs:40`；面板 `Windows/ObjectColorTagPanel.cs` | Auto / No Color / 预设色 / Custom / Apply to Children 子菜单；颜色在树 / 编辑器 / 页签 / 网格 / 工具条的显示范围 |
| W19 | Connection | 认证方式 Kerberos / IAM 链路；口令保存策略选项 | `https://www.jetbrains.com/help/datagrip/2026.3/connecting-to-a-database.html#data-source` | `Connections/Dialog/ConnectDialog.General.cs:11`；口令 `ConnectDialog.cs:45-49` | Kerberos / IAM 认证是否可连通；Save: Forever / 不保存 / 会话内下拉形态；我方策略缺口 |
| W20 | Schema comparison | Migration 对话框双栏树、绿 / 蓝 / 红三色编码、Show identical、勾选排除变更 | `https://www.jetbrains.com/help/datagrip/2026.3/schema-comparison-and-migration.html` | `Schema/Sync/SchemaCompareWindow.cs:15,23` | Origin / Target 双栏树布局；新增 / 修改 / 删除状态色；Show identical 勾选；差异行勾选排除 / 全选全不选 |
| W21 | Schema comparison | DDL Diff 控件：前后差异跳转、Unified / Side-by-side、空白与高亮模式、同步滚动 | `schema-comparison-and-migration.html#controls-of-ddl-diff` | 无对应实现；`Schema/Ddl/DiffView.cs` 非对象 DDL 比对 | F7 / Shift+F7 跳转；Side-by-side / Unified 切换；Whitespaces 四档；Highlighting 五档；Synchronize Scrolling |
| W22 | Modify source code | 例程 / 视图 / 触发器 / 序列 / 类型编辑器提交：迁移脚本核对对话框与执行口径 | `https://www.jetbrains.com/help/datagrip/2026.3/modifying-source-code-of-database-objects.html` | `Editor/Database/DatabaseEditorWindow.Submit.cs:31`；`Editor/Table/TableEditorWindow.Submit.cs:232` | 提交前是否弹迁移脚本核对框；脚本生成口径（CREATE OR REPLACE / 限定引用）；有无冲突检测分支 |
| W23 | Diagrams | 现有 DiagramWindow 入口与能力边界实拍 | `https://www.jetbrains.com/help/datagrip/2026.3/creating-diagrams.html` | `Schema/Diagram/DiagramWindow.cs:18`；入口 `ShellWindow.Tree.cs:92` | 缩放档位 / 显示列开关 / 截图导出实拍；与 DG Diagrams 插件（拖拽加表、注释、配色、导出多格式、Analyze Graph）差距逐项核对 |
| W24 | User files | Files 工具窗附着目录 / 新建 SQL / 排除分离操作形态 | `https://www.jetbrains.com/help/datagrip/2026.3/working-with-user-files.html` | 无对应实现；单文件打开 `Shell/Documents/ShellWindow.DocumentFiles.cs:17` | Attach Directory 入口；New SQL File 对话框；Exclude / Include / Detach / Delete 菜单形态；确认整体缺口范围 |
| W25 | User interface | 状态栏控件全集与 SettingsWindow 模态 / Pin 口径 | `https://www.jetbrains.com/help/datagrip/2026.3/guided-tour-around-the-user-interface.html` | 瞬时消息 `SetStatus`；只读锁 `ShellWindow.cs:251`；设置窗 `Shell/Settings/SettingsWindow.cs:138` | 行列号 / 换行 / 编码 / 缩进 / 内存 / 通知 widget 实拍；Settings 默认非模态、Pin Window、项目级标题；我方模态口径差距 |

## 四、PARITY-INTERACTION 批次未取证项（W-PAR-*，对应 `artifacts/parity-diff/pixel-diff.md` 34 行表原编号）

> 下列 9 条自检钩子无法合成真实指针 / 焦点切换 / 禁用态，或缺可折叠样例，本轮记「未验证」，未标 PASS。证据明细见 `artifacts/parity-interaction/<case>/{postgres,sqlite}/`。

| # | 原表编号 | 核对项 | 现状代码线索 | 核对要点 |
| --- | --- | --- | --- | --- |
| W-PAR-5 | #5 | 图标五态（普通/悬停/按下/选中/禁用）可区分 | 主工具条 `ShellWindow.Layout.cs` 工具条装配 | 逐态切换后量底色/笔画色色差 ≥2 色阶；悬停、按下、选中、禁用分别取样 |
| W-PAR-7 | #7 | 图标禁用态笔画透明度 ≤40% | 命令禁用态接线 | 切到禁用菜单/命令后量笔画透明度，明显淡于普通态 |
| W-PAR-8 | #8 | 导航选中行底色（选中/未选/失焦两两可辨） | `Schema/Tree/SchemaTree.TestHooks.cs`；树行模板 `App.axaml` | 点选一行后量选中底色；切出窗口失焦后复核仍可辨；与未选态色差 ≥2 色阶 |
| W-PAR-14 | #14 | 页签关闭按钮热区 ≥16×16 px | `DockTabStrip.cs`、页签关闭钮 | 悬停关闭钮量点击热区 16–28 px；图标 12×12 居中 |
| W-PAR-15 | #15 | 页签溢出下拉（超宽出现溢出入口） | 页签宿主 `ShellWindow.Layout.cs` | 多开 ≥10 页签超出宽度后核对溢出菜单入口与形态；当前未实现待裁决 |
| W-PAR-19 | #19 | 编辑器折叠标记位置（行号栏右缘对齐行中线） | `Shell/Editor/ShellWindow.ParityHooks.cs`；折叠管理 `_foldingManager` | 补 BEGIN/END 或注释块样例后，核对折叠槽纵向居中于行、贴行号栏右缘 |
| W-PAR-21 | #21 | 编辑器光标颜色（与正文色差 ≥3 色阶，1 px 竖线） | `_editor.TextArea.Caret.CaretBrush` | 开窗核对光标颜色与正文色差、1 px 竖线形状与闪烁；CaretBrush 当前未显式赋值 |
| W-PAR-31 | #31 | 分割条 hover 变色（hover 前后色差 ≥2 色阶） | `GridSplitter` 装配 `ShellWindow.Layout.cs` | 真实指针悬停分割条，比对 hover 前后变深/变浅色差 |
| W-PAR-32 | #32 | 窗口圆角/阴影（系统装饰实测） | 系统窗口装饰 | 记录实测圆角半径与阴影边宽；核对我方系统装饰与 DG 差距 |
