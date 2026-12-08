# 图标资源导出清单（DataGrip 2026.3 取证）

- 导出目录：`artifacts/datagrip-ref/icons/`
- 取证方式：`ZipFile` 按条目名从 jar 提取原始 SVG（未手绘、未用字符替代）；本批 DatabaseTools 插件 jar 内未发现 PNG 位图资源。
- 日期：2026-12-08
- 来源 jar：
  - `intellij.database.jar`（`plugins\DatabaseTools\lib\modules\`）：数据库对象、锁标记、筛选、分页、驱动彩色块。
  - `intellij.platform.icons.jar`（`DataGrip\lib\`，平台 `AllIcons` 资源；插件源码只引用 `AllIcons.Actions / Toolbar / Diff` 常量，实际资源在平台 jar）：工具栏 +/−/刷新/复制/设置/搜索、箭头、展开折叠、跳转。
- 尺寸：导出 SVG 原始为 16×16（`viewBox="0 0 16 16"`），未做缩放。
- 实现口径（2026-12-09 订正）：以上 jar 内 SVG 仅作取证归档，代码侧未内嵌任何 SVG 路径资源；表头排序箭头、筛选漏斗与分页导航字形统一改用 `FluentIcons.Avalonia`（Fluent UI System Icons，MIT）内嵌字体字形，SVG 轮廓 / 不透明度口径只作为视觉对齐参考保留在本表。

## A. 平台工具栏 / 箭头 / 跳转（`intellij.platform.icons.jar`）

| 用途 | 文件名 | 原始路径 | 源码引用位置 |
| --- | --- | --- | --- |
| 刷新 | `toolbar-refresh.svg` | `actions/refresh.svg` | `DataSourceScopeEditor.java:677`；`DbSchemasSelector.java:176`；`DriverPropertiesComponent` 刷新动作 |
| 复制（SSH 配置复制按钮） | `toolbar-copy.svg` | `actions/copy.svg` | `DataSourceSshPanel.java:92` |
| 勾选标记（全选态） | `toolbar-checked.svg` | `actions/checked_selected.svg` | `DataSourceScopeEditor.java:528` |
| 闪电（预 introspected 开关态） | `toolbar-lightning.svg` | `actions/lightning.svg` | `DataSourceScopeEditor.java:712`；`DataSourceScopeEditorTree.java:745` |
| 移除槽位（移除筛选动作） | `toolbar-remove-slot.svg` | `toolbar/removeSlot.svg` | `DataSourceScopeEditor.java:466` |
| 工具栏 `+`（新增） | `toolbar-plus.svg` | `expui/general/add.svg` | 平台 `AllIcons`；本批面板源码未直接挂接，见 advanced.md TODO |
| 工具栏 `−`（移除） | `toolbar-minus.svg` | `expui/general/remove.svg` | 平台 `AllIcons`；本批面板源码未直接挂接，见 advanced.md TODO |
| 设置 | `toolbar-settings.svg` | `expui/general/settings.svg` | 平台 `AllIcons` |
| 搜索 | `toolbar-search.svg` | `expui/general/search.svg` | 平台 `AllIcons` |
| 单节点展开箭头 | `arrow-expand.svg` | `actions/arrowExpand.svg` | 平台 `AllIcons` |
| 单节点折叠箭头 | `arrow-collapse.svg` | `actions/arrowCollapse.svg` | 平台 `AllIcons` |
| 展开全部 | `expand-all.svg` | `actions/expandall.svg` | `DataSourceScopeEditor` 工具条 `ExpandAllAction` |
| 折叠全部 | `collapse-all.svg` | `actions/collapseall.svg` | `DataSourceScopeEditor` 工具条 `CollapseAllAction` |
| 跳转下一个 | `goto-next.svg` | `actions/nextOccurence.svg` | 平台 `AllIcons` |
| 跳转上一个 | `goto-prev.svg` | `actions/previousOccurence.svg` | 平台 `AllIcons` |
| 重置（右键「重置为驱动 / 默认」） | `diff-revert.svg` | `diff/revert.svg` | `DriverPropertiesComponent.java:197,213` |
| 字段右侧展开按钮（编辑器展开件） | `field-expand.svg` | `general/expandComponent.svg` | 平台 `ExpandableEditorSupport` |
| 下拉箭头（字段右侧 chevron） | `chevron-down.svg` | `expui/general/chevronDown.svg` | 平台 `AllIcons` |

## B. 数据库对象 / 锁 / 筛选 / 分页（`intellij.database.jar`）

| 用途 | 文件名 | 原始路径 | 源码引用位置 |
| --- | --- | --- | --- |
| 数据源 / 数据库节点 | `node-database.svg` | `icons/database.svg` | 平台数据库对象体系 |
| DBMS 标记 | `dbms-mark.svg` | `icons/dbms.svg` | `DatabaseIcons` |
| DBMS 标记（蓝色） | `dbms-mark-blue.svg` | `icons/dbmsBlue.svg` | `DatabaseIcons` |
| DDL 数据源 DBMS | `dbms-ddl.svg` | `icons/ddlDbms.svg` | `DbSchemasTree.java:58`（`DatabaseIcons.DdlDbms`） |
| 架构节点 | `node-schema.svg` | `icons/schema.svg` | 平台数据库对象体系 |
| 表节点 | `node-table.svg` | `icons/table.svg` | 平台数据库对象体系 |
| 视图 / 投影节点 | `node-view.svg` | `icons/projection.svg` | 平台数据库对象体系 |
| 列节点 | `node-column.svg` | `icons/col.svg` | 平台数据库对象体系 |
| 序列节点 | `node-sequence.svg` | `icons/sequence.svg` | 平台数据库对象体系 |
| 同义词节点 | `node-synonym.svg` | `icons/synonym.svg` | 平台数据库对象体系 |
| 存储过程节点 | `node-procedure.svg` | `icons/procedure.svg` | 平台数据库对象体系 |
| 函数节点 | `node-function.svg` | `icons/function.svg` | 平台数据库对象体系 |
| 触发器节点 | `node-trigger.svg` | `icons/trigger.svg` | 平台数据库对象体系 |
| 索引节点 | `node-index.svg` | `icons/index.svg` | 平台数据库对象体系 |
| 锁标记（节点锁定） | `lock-badge.svg` | `icons/locked.svg` | `DatabaseIcons` |
| 终极锁标记 | `lock-ultimate.svg` | `icons/lockUltimate.svg` | `DatabaseIcons` |
| 盾牌（SSL / 安全） | `shield-blue.svg` | `icons/shieldBlue.svg` | `DatabaseIcons` |
| 外部跳转箭头（字段右侧外链） | `field-external-link.svg` | `icons/external_link_arrow.svg` | `DataSourceScopeEditorTree.java:731`（`DatabaseIcons.External_link_arrow`） |
| 筛选器（未激活 / 灰） | `filter-gray.svg` | `icons/funnel-gray.svg` | `DatabaseIcons.FunnelGray`（`icons/DatabaseIcons.class` 字段常量取证）；16×16 填充剪影，`fill="#7F8B91" fill-opacity="0.5"`，无 stroke |
| 筛选器（悬停） | `filter-hover.svg` | `icons/funnel-hover.svg` | `DatabaseIcons.FunnelHover`；同轮廓，`fill="#7F8B91" fill-opacity="0.9"`，无 stroke |
| 筛选器（选中） | `filter-selected.svg` | `icons/funnel-selected.svg` | `DatabaseIcons.FunnelSelected`；同轮廓，`fill="#40B6E0"`，fill-opacity 1.0，无 stroke |
| 排序占位 / 多键标记 | `sortedSet.svg` / `sortedSetKey.svg` | `icons/sortedSet.svg` / `icons/sortedSetKey.svg` | `DatabaseIcons.SortedSet` / `DatabaseIcons.SortedSetKey`；16×16，`fill="#9AA7B0"` |
| 数据源管理入口 | `manage-data-sources.svg` | `icons/manageDataSources.svg` | `DatabaseIcons` |
| 内省级别 · 自动 | `level-auto.svg` | `icons/levelAuto.svg` | 选项页级别选择器 |
| 内省级别 · L1 | `level-1.svg` | `icons/level1.svg` | 选项页级别选择器 |
| 内省级别 · L2 | `level-2.svg` | `icons/level2.svg` | 选项页级别选择器 |
| 内省级别 · L3 | `level-3.svg` | `icons/level3.svg` | 选项页级别选择器 |
| 分页 · 首条 | `pagination-first.svg` | `icons/expui/playFirst.svg` | 结果集分页工具条 |
| 分页 · 上一条 | `pagination-back.svg` | `icons/expui/playBack.svg` | 结果集分页工具条 |
| 分页 · 下一条 | `pagination-forward.svg` | `icons/expui/playForward.svg` | 结果集分页工具条 |
| 分页 · 末条 | `pagination-last.svg` | `icons/expui/playLast.svg` | 结果集分页工具条 |

## C. 驱动彩色块（`intellij.database.jar`）

| 用途 | 文件名 | 原始路径 |
| --- | --- | --- |
| 驱动标识 · 蓝 1 | `driver-blue-1.svg` | `icons/driverBlue1.svg` |
| 驱动标识 · 蓝 2 | `driver-blue-2.svg` | `icons/driverBlue2.svg` |
| 驱动标识 · 蓝 3 | `driver-blue-3.svg` | `icons/driverBlue3.svg` |
| 驱动标识 · 蓝 4 | `driver-blue-4.svg` | `icons/driverBlue4.svg` |
| 驱动标识 · 绿 1 | `driver-green-1.svg` | `icons/driverGreen1.svg` |
| 驱动标识 · 绿 2 | `driver-green-2.svg` | `icons/driverGreen2.svg` |
| 驱动标识 · 绿 3 | `driver-green-3.svg` | `icons/driverGreen3.svg` |
| 驱动标识 · 绿 4 | `driver-green-4.svg` | `icons/driverGreen4.svg` |
| 驱动标识 · 粉 1 | `driver-pink-1.svg` | `icons/driverPink1.svg` |
| 驱动标识 · 粉 2 | `driver-pink-2.svg` | `icons/driverPink2.svg` |
| 驱动标识 · 粉 3 | `driver-pink-3.svg` | `icons/driverPink3.svg` |
| 驱动标识 · 粉 4 | `driver-pink-4.svg` | `icons/driverPink4.svg` |
| 驱动标识 · 红 1 | `driver-red-1.svg` | `icons/driverRed1.svg` |
| 驱动标识 · 红 2 | `driver-red-2.svg` | `icons/driverRed2.svg` |
| 驱动标识 · 红 3 | `driver-red-3.svg` | `icons/driverRed3.svg` |
| 驱动标识 · 红 4 | `driver-red-4.svg` | `icons/driverRed4.svg` |

## TODO / 未证实清单

1. **按 DBMS 区分的驱动 Logo**（如 PostgreSQL / MySQL / SQL Server / Oracle 专属位图）：本批 DatabaseTools 插件 jar 与各方言 jar 内未发现对应图片资源；现有 `driverBlue/Green/Pink/Red` 彩色块为通用驱动标识，具体 DBMS → Logo 的映射未在本批源码中取证。`TODO(evidence)`：需在驱动注册 / 方言图标类（`DatabaseDriverImpl`、dialect 图标常量）继续定位。
2. 深色（`_dark`）变体：本次仅导出默认亮色资源；暗色主题对应 `*_dark.svg` 未一并导出。
3. 部分平台图标（`toolbar-plus / minus / settings / search / goto-next / goto-prev`）在本批弹窗面板源码中未检索到直接挂接点，其使用位置需在对应工具条装配类进一步确认。
4. PNG / 位图资源：DatabaseTools 插件 jar 内未发现 `.png` / `.gif`；如弹窗存在栅格图标，来源需另查。
5. **结果表头升 / 降序箭头**：未取到专属 SVG 或反编译常量。`DatabaseIcons` 字段清单（`icons/DatabaseIcons.class` javap 取证）仅有 `SortedSet` / `SortedSetKey`；平台 `general/arrowUp.svg` / `general/arrowDown.svg`（`intellij.platform.icons.jar`）在结果表头的挂接点未定位，箭头三角底宽 / 矢高暂不编像素值。
6. **漏斗描边线宽**：三个漏斗变体 SVG 均为填充剪影、未使用 `stroke`，描边线宽在资源中无取值；代码侧按填充渲染，不臆造描边宽度。
