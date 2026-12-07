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

## 三、待第二轮矩阵展开后补充

- Database Explorer 树节点、工具条、右键菜单条目。
- Connection 向导步骤与字段。
- Export / Import 向导步骤与提取器格式清单。
- Schema comparison 结果 diff 配色与列对齐。
