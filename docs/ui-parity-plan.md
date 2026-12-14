# DataSurf UI 对齐计划（P4）与长线（P5/P6）

口径：设置页与数据源管理弹窗要按 DataGrip 原样重构，不接受在现状上打补丁；每个控件必须有绑定 + 持久化 + 生效验证；「能用」不算完成，「四不像」退回重做。

状态只写四档：`未开始` / `测绘中` / `实现中` / `已验收`。每完成一项回填本表，不写「进行中」。

## 1. 文件边界（两条线互斥）

| 线 | 独占目录/文件 | 可对外依赖 |
| --- | --- | --- |
| P4-1 设置页 | `src/DataSurf.Desktop/Shell/Settings/SettingsWindow*.cs`、新建 `Shell/Settings/*.cs` | `Core/Settings/UiSettings`、`SettingsBridge` |
| P4-2 数据源弹窗 | `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog*.cs`、`Connections/Profiles/DataSourceSettingsPage.cs`、新建 `Connections/DataSourceDialog/*.cs` | 设置页读取连接默认值一律走 `DataSourceSettingsPage` 暴露的模型，不直接改设置页文件 |

## 2. P4-1 设置页（Settings / Preferences）

目标结构（DataGrip 原样）：模态窗 + 左侧可折叠分类树 + 顶部搜索 + 右侧分组卡片 + 底部 `Apply` / `OK` / `Cancel` + `Reset to Default` + 改动标记（未保存项左侧竖条/星号）。

| 分类 | 必须包含的设置项 | 状态 |
| --- | --- | --- |
| Appearance & Behavior | 主题（Light/Dark/跟随系统）、界面字号、紧凑模式、工具窗字体 | 未开始 |
| Editor | 字体族/字号/行高、连字、光标样式与闪烁、代码折叠默认、智能键（补全/括号/引号） | 未开始 |
| Database | 数据源列表入口、驱动目录、Schema 默认、SQL 方言默认、解析作用域（schema 搜索路径） | 未开始 |
| Data Editor and Viewer | 网格字体、行高、值编辑器（自动换行/最大行数）、NULL 显示、二进制显示 | 未开始 |
| SQL Execution | 语句超时、事务控制（自动提交/手动）、结果行数上限、执行前确认 | 未开始 |
| Keymap | 键位表（动作 id → 快捷键），冲突检测、恢复默认 | 未开始 |
| Diagnostics / Logs | 日志级别、日志目录、诊断信息导出 | 未开始 |

验收口径：

1. 每个控件真正绑定到偏好对象并落盘（`UiSettings` 或新设置分区），关闭再开值仍在。
2. 即时生效项（主题、字体、行高）改完立刻反映到主窗与网格；按 `Apply` 生效项在点 `Apply` 后生效，`Cancel` 丢弃未应用改动。
3. 锁定项置灰并显示来源（「由策略控制：数据源默认」等），不允许静默禁用。
4. 搜索框定位到具体设置项（不是只过滤分类）：输入「行高」直接跳到 Data Editor 卡片并高亮该行。
5. `Reset to Default` 只重置当前页，二次确认。

## 3. P4-2 数据源管理弹窗（Data Sources and Drivers）

左侧连接列表：分组（可折叠）、颜色点、只读/生产标记、复制、删除、拖拽排序。
右侧分页：General / Options / SSH-SSL / Schemas / Advanced；底部独立 `Test Connection` 结果区（版本、当前用户、可写性、错误原文）。

| 分页 | 必须包含的字段 | 状态 |
| --- | --- | --- |
| General | 名称、主机、端口、数据库、认证方式（用户/密码、Kerberos、IAM）、用户、密码、JDBC URL；底部一行只读「驱动：<名称> <版本>」 | 未开始 |
| Options | 只读、自动提交、启动脚本、内省范围（默认/Schema/全部）、自动断开（空闲秒数） | 未开始 |
| SSH/SSL | 跳板机主机/端口/用户、认证（密钥/口令）、私钥路径与口令、SSL 模式、证书链/信任库 | 未开始 |
| Schemas | 内省 schema 勾选树（按数据源加载真实 schema 列表） | 未开始 |
| Advanced | 连接属性键值表（增删改）、VM options | 未开始 |

驱动区（范围已收窄，2026-12-06 裁决）：

1. 只显示两项：驱动名称 + 版本，随内置包版本走，只读一行，不占版面。示例：
   - PG：`Npgsql 10.x`
   - MySQL：`MySqlConnector x.x`
   - SQL Server：`Microsoft.Data.SqlClient x.x`
   - SQLite：`Microsoft.Data.Sqlite x.x`
   - Redis：`StackExchange.Redis x.x`
2. 版本号必须从程序集实际版本读取，不许手写常量；读不到就显示「未知」，不伪造。
3. 不做（本轮明确排除，避免假按钮）：驱动下载、检查更新、缺失驱动安装入口、Drivers 下载页；驱动若后期独立成模块再单开需求。

连接测试：

1. `Test Connection` 对 PG / MySQL / SQL Server / SQLite 各跑一次，成功显示服务端版本 + 当前用户 + 可写性，失败显示错误原文。
2. 所有字段落盘到 `ConnectionStore`，重开弹窗值仍在。

## 4. P4-3 外壳与对话框视觉审计

对照对象：PG / MySQL / SQL Server / SQLite / Redis 五个真实连接。
审计维度：窗口尺寸、标题栏、按钮高度、分页标签、间距、字体、图标位置、禁用态、错误态。

每个弹窗交付「改前 / 改后」截图各一张，差异与结论写进本文件第 5 节对照表。判定为「四不像」的退回重做，不接受微调收工。

### 4.1 视觉细则（2026-12-06 裁决，适用于设置页 / 数据源弹窗 / 结果网格 / 工具栏）

**边距与对齐**

- 间距刻度只用 4 / 8 / 12 / 16 / 24，禁止 3、5、7、9 这类随手值；同类控件间距必须一致。
- 逐项实测并记录：弹窗外边距、分组标题到内容、标签到输入框、输入框到按钮、按钮之间、列表项内边距、表头到首行。
- 左对齐基线要齐：标签、输入框、复选框的中线不得忽高忽低；分页切换时不得跳位。
- 与 DataGrip 同位置截图叠对比，实际像素值写进第 5 节，禁止只写「已调整」。

**按钮与图标**

- 图标统一矢量 16px 设计；图标按钮 28px，编辑器 / 表数据页工具条整行 32px（内嵌控件 24px，上下各留 4px）；图标与文字间距统一（同一界面内只允许一个值）。
- 五种状态齐全：普通 / 悬停 / 按下 / 选中 / 禁用；禁用不能只靠「淡到看不见」，要有底色或边框区分。
- 图标不得拉伸、模糊、裁边；纯图标按钮必须正方形，点击区 ≥ 28×28。
- 90% / 100% / 125% / 150% / 200% 五档缩放逐个检查（Windows），不得出现锯齿、错位、半像素发虚。90% 为本轮新增档位（`UiScale.MinPercent=90`，`Levels=[90,100,125,150,200]`），实拍基线见 `artifacts/zoom-90-tier/measurements.txt`。**作用域口径**：本检查项适用于网格 / 结构树数据区；外壳框架、设置窗与连接弹窗字号固定，不随 `ZoomPercent` 重排（设计约束，依据 `docs/zoom-percent-wiring.md`），对话框帧按 DPI 位图整体放大复核。
- 浅色 / 深色各过一遍，图标颜色随主题，深色主题不得残留黑图标。

**可视化**

- 执行计划、ER 图、图表、状态色、空状态、错误态都属可视化范围。
- 节点/连线/文字不得重叠；缩放平移后文字仍可读；高 DPI 不糊。
- 颜色不能只靠红绿区分，必须有图标或文字辅助；选中/警告/错误态对比度达标（正文 ≥ 4.5:1）。
- 空状态不能只留空白，给出下一步操作；错误态要人话 + 可点处理入口。

**交付物**

- 每个界面：100% / 150% / 200% 三档截图 × 浅色/深色两套。
- 弹窗另交「边距标注图」（标注关键间距与对齐基线）。
- 错位、模糊、裁切、间距不一致一律退回，不接受「差不多」。

### 4.2 图标体系（统一 Fluent）

**来源**

- 全部图标走 Fluent 体系：统一引用 `FluentIcons.Avalonia.Fluent` 包（Fluent UI System Icons，字形随包内嵌字体，MIT 许可，来源 `github.com/davidxuang/FluentIcons`），语义名到 `Icon` 枚举的映射收在桌面层 `Icons` 封装；不再自绘几何、不内嵌 SVG path 资源，也不用字符 / emoji 充当图标。
- 禁止提取、临摹、重绘 JetBrains 专有图标。布局与位置可以对 DataGrip 像素级对齐，图形本身一律用 Fluent 语义近形。

**规格**

- 统一 16px 网格设计，必要时 20px；同一控件内不得混用其他尺寸。
- 线性/填充两态跟随选中态：未选中线性，选中填充；不与其他图标库混搭。
- 颜色随主题（浅/深各一套），禁用态用主题禁用色，不允许只降透明度。
- 不得模糊、裁边、变形：矢量优先，位图仅用于品牌图标，且提供 1x/1.5x/2x。

**映射表（动作名 → Fluent 图标名 → 近似替代判定）**

| 动作 | Fluent 图标 | 近似替代 | 备注 |
| --- | --- | --- | --- |
| 新建数据源 | `Add` | 无 | 通用加号 |
| 连接 / 断开 | `PlugConnected` / `PlugDisconnected` | `Link` / `LinkOff` | 连接态切换 |
| 刷新 | `ArrowClockwise` | `ArrowSync` | 禁止用 `Refresh` 自绘 |
| 展开 / 折叠 | `ChevronDown` / `ChevronRight` | 无 | 树节点 |
| 表 | `Table` | `Grid` | 结构树 |
| 视图 | `Eye` | `DocumentTable` | |
| 函数 / 例程 | `Code` | `Braces` | |
| 排序升 / 降 | `ArrowSortUp` / `ArrowSortDown` | `ArrowUp` / `ArrowDown` | 未排序占位用上下两枚叠放弱化显示 |
| 筛选 | `Filter` | 无 | 漏斗，浮层锚点 |
| 提交 / 回滚 | `Checkmark` / `ArrowUndo` | `Save` / `Undo` | |
| 编辑单元格 | `Edit` | `Pen` | |
| 复制 / 粘贴 | `Copy` / `ClipboardPaste` | 无 | |
| 导出 | `ArrowExport` | `Save` | |
| 执行 SQL | `Play` | `ArrowRight` | 取消用 `Stop` |
| 执行计划 | `DataHistogram` | `ChartMultiple` | 可视化入口 |
| 设置 | `Settings` | 无 | |
| 搜索 | `Search` | 无 | |
| 关闭页签 | `Dismiss` | `Cancel` | |
| 警告 / 错误 | `Warning` / `ErrorCircle` | 无 | 状态色另配文字 |
| 书签 | `Bookmark` | 无 | 字母槽位叠加文字 |

**补全映射（2026-12-07 核对，枚举名已在 FluentIcons.Common 2.1.341 包内核验存在；与 `src/DataSurf.Desktop/Shell/Chrome/Icons.cs` 现有 Map 对齐）**

| DataGrip 动作 | Fluent 图标名 | 近似判定 | 备注 |
| --- | --- | --- | --- |
| 新建数据源 / 新建对象 | `Add` | 有近似 | 通用加号，已在 Map |
| 连接 | `PlugConnected` | 有近似 | 已在 Map（plug） |
| 断开 | `PlugDisconnected` | 有近似 | 已在 Map（unplug） |
| 刷新 | `ArrowSync` | 有近似 | 已在 Map；禁止自绘 Refresh |
| 复制 | `Copy` | 有近似 | 已在 Map |
| 粘贴 | `ClipboardPaste` | 有近似 | 新增登记，包内枚举已核验 |
| 剪切 | `Cut` | 有近似 | 新增登记，包内枚举已核验 |
| 删除数据源 / 对象 | `Delete` | 有近似 | 已在 Map（trash） |
| 上移 / 下移 | `ArrowUp` / `ArrowDown` | 有近似 | 新增登记 |
| 数据库（连接 / 库） | `Database` | 有近似 | 已在 Map |
| 表 | `Table` | 有近似 | 已在 Map |
| 视图 | `Eye`（备选 `DocumentTable`） | 有近似 | 已在 Map（view） |
| 列 / 列集合 | `Column` / `Table` | 有近似 | 已在 Map（column/columns） |
| 索引 | `DatabaseSearch` | 有近似 | 已在 Map（index） |
| 序列 | `NumberSymbolSquare` | 有近似 | 已在 Map（sequence） |
| 函数 / 存储过程 | `MathFormula` | 有近似 | 已在 Map（function/aggregate） |
| 触发器 | `Pulse` | 有近似 | 已在 Map（trigger） |
| 外键 / 关联 | `Link` | 有近似 | 已在 Map（link） |
| 主键 | `Key` | 有近似 | 已在 Map（key） |
| 文件夹 / Schema | `Folder` | 有近似 | 已在 Map（folder） |
| 控制台 / SQL 终端 | `WindowConsole` | 有近似 | 已在 Map（terminal） |
| 导出 / Dump | `ArrowExport`（备选 `ArrowDownload`） | 有近似 | 已在 Map（download）；`ArrowExport` 枚举已核验 |
| 历史 | `History` | 有近似 | 已在 Map |
| 更多 | `MoreHorizontal` | 有近似 | 已在 Map（more） |
| 菜单 | `Navigation` | 有近似 | 已在 Map（menu） |
| 执行 SQL | `Play` | 有近似 | 已在 Map |
| 取消执行 | `Stop` | 有近似 | 已在 Map |
| 提交变更 | `Checkmark` | 有近似 | 已在 Map（check） |
| 回滚 / 撤销 | `ArrowUndo` | 有近似 | 已在 Map（undo） |
| 重做 | `ArrowRedo` | 有近似 | 已在 Map（redo） |
| 编辑单元格 | `Edit`（备选 `Pen`） | 有近似 | 两个枚举均已核验；Icons.cs 尚未登记，接线时补入 Map |
| 排序升 / 降 | `ArrowSortUp` / `ArrowSortDown` | 有近似 | 已在 Map（sort-up/down） |
| 排序第三态（不排序） | 未采用 `ArrowSort` | 有近似 | 实际未排序占位用 `ArrowSortUp` / `ArrowSortDown` 两枚叠放 + 弱化不透明度 |
| 筛选 | `Filter` | 有近似 | 已在 Map |
| 搜索 | `Search` | 有近似 | 已在 Map |
| 关闭页签 | `Dismiss` | 有近似 | 已在 Map（close） |
| 文本对齐 | `TextAlignLeft` | 有近似 | 已在 Map（align） |
| 类型 / 域标签 | `Tag` | 有近似 | 已在 Map（type/domain） |
| 角色 / 用户 | `People` | 有近似 | 已在 Map（role/users） |
| 锁 | `LockClosed` | 有近似 | 已在 Map（lock） |
| 状态点 | `CircleSmall` | 有近似 | 已在 Map（dot） |
| 自动提交标记 | `Flash` | 有近似 | 已在 Map（flash） |
| DDL / 文件文本 | `DocumentText` | 有近似 | 已在 Map（file-text） |
| 活动 / 执行计划入口 | `DataLine`（备选 `DataHistogram`） | 有近似 | 已在 Map（activity）；`DataHistogram` 枚举已核验 |
| 折叠全部 / 展开全部 | `ChevronUp` / `ChevronDown` | 有近似 | 已在 Map（collapse-all/expand-all） |
| 树节点展开 / 折叠 | `ChevronRight` / `ChevronDown` | 有近似 | 已在 Map（chevron-right/down） |
| 警告 | `Warning` | 有近似 | 已在 Map |
| 错误 | `ErrorCircle` | 有近似 | 已在 Map |
| 设置 | `Settings` | 有近似 | 已在 Map |
| 信息 | `Info` | 有近似 | 候选登记，枚举已核验；入 Map 前复核语义 |
| 云数据源 | `Cloud` | 有近似 | 本轮排除云入口，仅登记不接线 |

**无 Fluent 近似、按 DataGrip 原始资源重绘（2026-12-14 定形，明细 `docs/icon-map-20261214.md`）**

| DataGrip 动作 | 原始资源 | 近似判定 | 备注 |
| --- | --- | --- | --- |
| 内省级别切换（默认 / Schema / 全部） | `icons/levelAuto.svg`、`level1/2/3.svg`、`levelAutoInherited.svg` | 已定形 | 级别条 6×12，自动档竖框 + 三点；继承态压淡 |
| 标记色分享 | `ColorSelectionItem.getIcon(color)` 生成的色块 | 已定形 | 图标随颜色变，不是固定字形 |
| 变更集预览 / 待提交计数 | `icons/previewChanges.svg` | 已定形 | 眼睛 + 绿色上箭头 `#59A869` |
| 转储到指定数据源 | `actions/execute.svg`（`AllIcons.Actions.Execute`，字节码取证） | 已定形 | 绿三角 10×12 |
| 作用域选择（当前库 / Schema） | `expui/general/import.svg`、`export.svg`（`AllIcons.ToolbarDecorator.Import/Export`） | 已定形 | 折角框 + 斜箭头，12×12 |

补全规则：表中「近似替代」非「无」时优先用主图标；找不到语义近似的，选同族最接近者并在本表登记，不自行造形。

**截图验收**

- 每个含图标的界面：普通/悬停/按下/选中/禁用五态 × 浅色/深色 × 100%/125%/150%/200%，检查模糊、裁边、变形、尺寸不一。

### 4.3 窗口材质（可选，不默认铺满）

**默认与选项**

- 默认 **纯色**：与 DataGrip 对照时不偏色，所有对照截图统一用纯色模式。
- 设置项「窗口材质」：跟随系统 / 云母 / 亚克力 / 纯色，落 `UiSettings`，重启后保持。

**使用范围**

| 材质 | 允许位置 | 禁止位置 |
| --- | --- | --- |
| Mica | Windows 11 主窗口背景（标题栏与空白区） | 编辑器正文、结果网格、设置内容区 |
| Acrylic | 右键菜单、浮层、临时弹窗 | 结果网格、编辑器正文、设置内容区 |
| 纯色 | 全部 | — |

**回退规则**（自动降级为纯色，并在设置页灰显不可选项 + 说明原因）

- Windows 10、Linux、macOS。
- 远程桌面会话、远程应用。
- 系统高对比度模式开启。
- 系统「透明效果」关闭。
- 显卡/合成器不支持或 DWM 不可用。

**可读性**

- 材质不得影响正文对比度（仍 ≥4.5:1）；网格选中色、NULL 色、错误色、修改标记不得被背景透色污染。
- 材质层与内容层之间加不透明内容底板，禁止文字直接压在透明材质上。

**性能与开关**

- 提供性能开关（材质关闭即纯色）。
- 开启材质后滚动 10 万行结果集不得掉帧；掉帧则该环境默认关材质并记录到诊断日志。

**截图验收**

- 材质四选项各一张（Windows 11 可用时）；回退场景（高对比度、远程桌面）各一张；材质开/关同界面并排对比一张；大结果集滚动时材质开启的帧率记录。

## 5. 对照记录

| 弹窗 | 改前截图 | 改后截图 | 差异结论 | 状态 |
| --- | --- | --- | --- | --- |
| Settings | 外部对照缺（本机无 DG） | — | DataSurf 设置窗几何见 §5.3 测点（卡片内边距 / 标签列宽等本批未无头直测）；DG 未采 | 部分完成：DataSurf 侧已登记口径，DG 帧缺，卡点见 §5.7 |
| Data Sources and Drivers | 外部对照缺（本机无 DG） | — | DataSurf 弹窗几何已无头实测：分页按钮高 32、图标 16×16、图标-文字 8、标签字号 12，Rail 按钮高 28、间距 4，列表行图标 16×16（明细 `docs/p51-pixel-backfill.md`）；DG 未采 | 部分完成：DataSurf 侧已实测并锁断言，DG 帧缺，卡点见 §5.7 |
| New Data Source 向导 | 外部对照缺（本机无 DG） | — | DataSurf 向导行图标 16×16、底部「取消」MinWidth 88 / 「继续」MinWidth 96 已无头实测；按钮高走主题默认 29.0（明细 `docs/p51-pixel-backfill.md`）；DG 未采 | 部分完成：DataSurf 侧已实测并锁断言，DG 帧缺，卡点见 §5.7 |
| Test Connection 结果区 | 外部对照缺（本机无 DG） | — | DataSurf 测试连接区 Padding 18,8、外 Spacing 6、结果行 Spacing 4 为代码声明值，本批未无头直测；DG 未采 | 未开始：DataSurf 侧未直测，DG 帧缺，卡点见 §5.7 |

### 5.1 2026-12-07 基准采集记录（受限说明）

本轮在子代理执行环境采集：GCU 桌面控制通道对本子代理角色关闭，输入注入被 PIP 隔离桌面阻断（SendInput / PostMessage 均未触发弹窗，UIA 子树为空）；仅 `PrintWindow` 可截主窗口内容，本地配置 XML 可读。凡需点击菜单 / 列头 / 漏斗 / 右键 / 切主题的场景本轮未实测，明细与复测步骤见 `artifacts/datagrip-ref/interaction-notes.md`。

口径：下表「DataGrip 实测」一列，凡标「待复测」者表示本轮未在主桌面量到物理像素，**不得预判对齐 / 需改**；DataSurf 现状引自 §6.8 代码侧测绘基线。截图像素为会话内虚拟坐标，物理 px 需主桌面按真实 DPI 换算后回填。2026-12-10 D 批复跑仅补齐自动化链路证据（无头断言 + PG smoke2），DG 实测列仍待采集，卡点见 §5.7。

### 5.1a 2026-12-11 对账收口（基线 `6c2e5bf`）

- **§5.1 主表四行**（Settings / Data Sources and Drivers / New Data Source 向导 / Test Connection 结果区）：**未开始**。DG 桌面帧仍缺，卡点见 §5.7，本轮无 DataGrip 实拍。
- **§5.2 主窗七测点**：**部分完成**。树行高代码侧 PASS（#11，`BaseRowHeight=24`，100% 实测 24.2px）；图标已统一 16px。剩余：标题/状态栏高、浅深背景、分隔线、图标笔画高的 DG 物理像素复测；主题分列不可直比。
- **§5.3 弹窗与设置页十三测点**：**未开始**。DG 实测列仍「待采集」，DataSurf 现状引自 §6.8 A/B/C 段，差值与判定维持「待复测」，不计入需改。
- **§5.4 九条未验证交互态**（#5/#7/#8/#14/#15/#19/#21/#31/#32）：**部分完成**。代码接线多已修（图标 16px、树三态、页签热区/溢出下拉、折叠三态、光标色、分割条 hover）；剩余真实指针悬停/按压/失焦/禁用态像素复核，清单挂 `docs/datagrip-window-checklist.md` §四 W-PAR-*。
- **§5.5 缩放档位缺口**：**部分完成**。#243 网格 100% 同框基线、#233 90 档放行、#238 200% 档行高与图标 slot、#245 类型图标与四档密度已闭环；2026-12-11 `artifacts/grid-raster/` 补浅色 100% 网格基线与深色网格 100/150/200 栅格矩阵；剩余 DG 2026.3 网格绝对像素外部对照（bytea 字形样本已由 `grid-bytea/` 闭环）。

明细见 `docs/backlog-reconcile.md` §二。

### 5.2 主窗口实测对照（浅色 Islands Light，截图 `artifacts/datagrip-ref/dg2026.3_main_window_light_100.png`）

| 测点 | DataGrip 实测 | DataSurf 现状（无头实测 / §6.8 基线） | 差值 | 判定 |
| --- | --- | --- | --- | --- |
| 标题 / 页签条高度 | 外部对照缺（本机无 DG）；代理证据：无头 ShellWindow 真实布局 Bounds 回读（`ParityMeasureHeadlessTests.ShellChrome_Measure_RealLayout`，报告 `artifacts/ui-parity-measure/shell-chrome-measure.json`）；栅格化代理帧 `artifacts/grid-raster/`、`artifacts/grid-density/` | 无头实测：主工具条 Border 35.0 DIP（内条 Height 34 + 1px 底边；`MainToolbarBorderForTest.Bounds.Height`，`ShellWindow.Layout.cs:90`）；文档页签条 29.0 DIP（条目 MinHeight 28 + 1px 底边；`DocumentTabsForTest.Bounds.Height`） | 代码侧已锁定（无头实测）；DG 待补 | 代码侧 PASS（#41 无头实测）；DG 对照待补 |
| 状态栏高度 | 外部对照缺（本机无 DG）；代理证据：同上无头 ShellWindow Bounds 回读 | 无头实测 25.0 DIP（`StatusBarBorderForTest.Bounds.Height`；声明 Height/MinHeight=25，`ShellWindow.Layout.cs:507`）；状态栏文案字号 12.0（`StatusTextBlockForTest.FontSize`） | 代码侧已锁定（无头实测）；DG 待补 | 代码侧 PASS（#41 无头实测）；DG 对照待补 |
| 结构树行高（文本步长） | 外部对照缺（本机无 DG）；代理证据：树行高既有代码侧断言（#11） | 树 `BaseRowHeight=24`（`SchemaTree.cs:40`；`App.axaml:93-94` MinHeight=24）；100% 实测 24.2px（#11） | DG 未采 | 代码侧 PASS（#11） |
| 内容区背景（light） | 外部对照缺（本机无 DG）；代理证据：无头只读消费侧真实画刷 + 深色基线帧 | 深色基线 Surface `#191A1C`（ui-tokens，主题分列不可直比） | 主题分列 | 待复测（DG 未采） |
| 状态栏背景（light） | 外部对照缺（本机无 DG）；代理证据：无头只读消费侧真实画刷 + 深色基线帧 | 深色基线 Toolbar `#26282C` | 主题分列 | 待复测（DG 未采） |
| 分隔线（工具行下沿） | 外部对照缺（本机无 DG）；代理证据：无头只读消费侧真实画刷 + 深色基线帧 | 深色基线 Border `#2F3136` | 主题分列 | 待复测（DG 未采） |
| 工具栏图标笔画高 | 外部对照缺（本机无 DG）；代理证据：无头 `ParityToolbarIconSpecForTest` 回读图标 DesiredSize | 图标统一 16px（`IconSizeHeadlessTests`；无 14/15 站点） | DG 未采 | 代码侧 PASS（16px 断言） |

### 5.3 弹窗与设置页测点清单（DataGrip 实测待主桌面采集）

下表测点按 §4.1 要求逐项量测；DataSurf 现状列引自 §6.8 A/B/C 段，供复测时逐项打勾。本轮无 DataGrip 实测值，判定一律「待复测」，不计入「需改」。

| 测点 | DataGrip 实测 | DataSurf 现状（无头实测 / §6.8 基线） | 差值 | 判定 |
| --- | --- | --- | --- | --- |
| 弹窗外边距 | 外部对照缺（本机无 DG） | 设置窗右 Margin 24,18,20,12；弹窗头 Padding 18,12；向导头 18,16,18,8（代码声明值，本批未无头直测） | DG 未采 | 待复测（DG 未采） |
| 分组标题到内容 | 外部对照缺（本机无 DG） | Section Spacing 8（`ConnectDialog.Form.cs:80`，声明值未直测） | DG 未采 | 待复测（DG 未采） |
| 标签到输入框 | 外部对照缺（本机无 DG） | 表单堆叠行 Row Spacing 4（`ConnectDialog.Form.cs:145`）；设置窗标签列 Spacing 4、字段列 Spacing 12（`SettingsWindowHost.cs:231,256`，声明值未直测）；弹窗标签列宽 88、标签-字段间距 ≥15 已无头断言 | DG 未采 | 待复测（声明值未直测） |
| 输入框到按钮 | 外部对照缺（本机无 DG） | 浏览按钮 Padding 10,4；输入框右距 6（`ConnectDialog.Form.cs:157,174`，声明值未直测） | DG 未采 | 待复测（DG 未采） |
| 按钮之间间距 | 外部对照缺（本机无 DG） | 主按钮组 Spacing 8；弹窗左栏工具栏 Spacing 4（无头实测 4.0 DIP，`ConnectDialog.List.cs:84`；§6.8 旧记 6 已纠正） | DG 未采 | 待复测（DG 未采） |
| 列表项内边距 | 外部对照缺（本机无 DG） | 列表行 Margin 10,4,10,4；列表 Spacing 2；徽标 Spacing 6（`ConnectDialog.List.cs:159,15,142`，声明值未逐边直测） | DG 未采 | 待复测（DG 未采） |
| 表头到首行 | 外部对照缺（本机无 DG） | 数据源弹窗列表无表头结构；不可测（§6.8 未单列），待网格 / 列表代码侧回读 | DG 未采 | 不可测（弹窗侧不适用） |
| 按钮高度 | 外部对照缺（本机无 DG） | 分页按钮无头实测 32.0 DIP（纠正 §6.8 旧记 38）；左栏工具栏按钮实测 28.0 DIP（纠正旧记 26）；弹窗 footer 主按钮 28.0（既有断言）；向导 footer 主题默认 29.0；schema 按钮 26；浏览按钮 MinHeight 0 | DG 未采 | 待复测（DG 未采）；非刻度项见 §6.8 E |
| 图标尺寸 / 图标-文字间距 | 外部对照缺（本机无 DG） | 图标统一 16×16 DIP（分页 / 列表行 / 向导行均无头实测）；分页图标-文字间距 8.0 DIP（实测）；导航 10、向导 10、列表行 6、下拉 8 为声明值，同界面多值待统一 | DG 未采 | 待复测（DG 未采） |
| 分页标签高度 | 外部对照缺（本机无 DG） | 分页按钮无头实测 32.0 DIP（`PageTabStrip.cs:43` MinHeight 32；纠正 §6.8 旧记 38） | DG 未采 | 待复测（DG 未采） |
| 卡片内边距 / 卡片行距 | 外部对照缺（本机无 DG）；代理证据：SettingsWindow 无头可构造（`SettingsAppearancePageHeadlessTests`），卡片行容器 Bounds 本批未回读 | 声明值未直测：卡片 Border Padding 16,16；卡片内 panel Spacing 12；页内 panel Spacing 12；行容器 Padding 0,4（`SettingsWindowHost.cs:177,197,204,277`）。差异标注：§6.8/p51 旧记卡片 Padding 14,12、行距 10、卡片间距 14 已与当前代码不符，以代码声明为准，待无头 Bounds 复测 | DG 未采 | 待复测（声明值未直测） |
| 标签列宽 / 标签-提示间距 | 外部对照缺（本机无 DG）；代理证据：同上 | 声明值未直测：标签列 Width 176、标签-提示 Spacing 4（`SettingsWindowHost.cs:229-233`）；字段列与徽标间距 fieldHost Spacing 12（`:253-258`）。差异标注：旧记标签宽 170、Spacing 3 已过时；弹窗标签列宽 88 已无头断言 | DG 未采 | 待复测（声明值未直测） |
| 锁定徽标内边距 | 外部对照缺（本机无 DG）；代理证据：同上 | 声明值未直测：徽标 Border Padding 8,4（`SettingsWindowHost.cs:355`）。差异标注：旧记 6,1 已过时 | DG 未采 | 待复测（声明值未直测） |

### 5.3a 度量口径（DataSurf 侧回填）

- **单位**：无头会话按 96 DPI 渲染，1 逻辑 DIP = 1 渲染 px；表内几何值为 base-100 缩放 DIP，帧像素另注 px。跨缩放档不可直接比，DIP 与 px 仅在 100% 档数值相等。
- **缩放档**：无头默认 100%，未注入 `ZoomPercent`；外壳与对话框字号固定，缩放作用域限网格 + 结构树（见 `docs/zoom-percent-wiring.md`）。
- **主题**：无头挂 `FluentTheme` 默认态；本表不含浅 / 深主题分列色值，主题分列对照待 DG 帧。
- **数据根隔离**：测试经 `HeadlessFixture` 把偏好根指向临时目录（`UiSettings.TestAppDataRootOverride`），不读本机真实 `%APPDATA%\DataSurf\ui.json`；运行 / 取证一律以 `DS_DATASURF_DATA_ROOT` 指 `%TEMP%` 隔离，前后校验偏好文件 SHA256，不改名、不移动、不覆盖。
- **来源优先级**：①无头会话真实控件 `Bounds` / `FontSize` / `MinWidth` 回读（首选，可复现，断言锁在 `ParityMeasureHeadlessTests`）；②既有证据帧 `artifacts/**` 交叉校验；不一致时并列记录并标差异，不二选一掩盖。
- **未采项**：DG 列统一标「外部对照缺（本机无 DG）」；无头不可测项的原因与建议采法见 `docs/p51-pixel-backfill.md` §5。明细与断言清单见 `docs/p51-pixel-backfill.md`。

### 5.4 DataGrip 2026.3 实拍结论（网格与设置页）

采集口径：2026-12-07 主桌面实拍，截图存 `artifacts/datagrip-ref/`；2026-12-08 主桌面补拍（`artifacts/datagrip-ref/capture-report-20261208.md` + `capture-20261208/`）。每条按「DataGrip 实测 / DataSurf 现状（file:line）/ 结论」三段式。结论分 `已修` / `待修`；本轮帧内未复核的项单列 §5.5 缺口，不计入通过。

**1. 列头手势与排序入口**

| 项 | 内容 |
| --- | --- |
| DataGrip 实测 | 裸单击**列名**只选中整列，不改 ORDER BY；点列名右侧的**箭头图标**才排序（文档口径「点击列标题中的箭头图标」）；`Alt+点击图标` 为叠加排序；右键菜单 `ORDER BY 升序` / `ORDER BY 降序` 另两条入口；`Ctrl+Alt+Shift+Backspace` 清空排序。 |
| DataSurf 现状 | 裸单击列名选列：`ResultGridView.Interaction.cs:778-793`；手势判定 `ResultGridView.HeaderGesture.cs:16-31`、Core 规则 `HeaderGesture.cs:35-43`。图标热区（#102）：`SortFromIndicator` `ResultGridView.HeaderGesture.cs:53-69`，裸点走 `SortTriggerKind.ReplaceClick`（整份 ORDER BY 换成该列、同列再点翻方向），`Alt+点` 仍走叠加；槽位与四态标记 `ResultGridView.Rendering.cs:132,170,187-265`；列序计算 `Core/Results/GridParity/SortOrderList.cs`。右键 ORDER BY 升 / 降：`ResultGridView.HeaderMenu.cs:89-94`。同列翻转规则回放：`GridHeaderOrderRuleTests.cs:53,76,212-219`、`SortOrderListTests.cs`。清空快捷键：`ResultGridView.HeaderGesture.cs:55-66`、`HeaderGesture.cs:50-51`。 |
| 结论 | 已修（列头双热区与四态标记收口于 #102；2026-12-08 复核按 `capture-report §1` 把级别号改成「键数 ≥ 2 才编号」，#119）。列名选列、图标排序、Alt 叠加、右键两条、清空路径齐；同列翻转由 `SortToggle` 规则回归覆盖。单键无级别数字、双键 `∧ 1`/`∧ 2` 均有断言；箭头与数字的精确间距、三档字号仍挂 `TODO(sortlevel)`。 |

**2. 列头右键菜单**

| 项 | 内容 |
| --- | --- |
| DataGrip 实测 | **2026-12-08 完整实拍 15 条 + 2 个分组标题**（`capture-report §2`）：复制列名称 / 选择列 `Ctrl+W` / 固定列 / 将此列及之前的列固定 / 隐藏列 / 隐藏其他列 / 管理列… `Ctrl+F12` / 使列适应窗口 / 重置列宽 `Ctrl+Alt+Shift+向左箭头` / 分组头 `ORDER BY`（升序 `Alt+Shift+↑`、降序 `Alt+Shift+↓`）/ 分组头 `添加到 ORDER BY`（升序 `Alt+单击`、降序 `Alt+双击`）/ 设置本地筛选器 / 清除排序 `Ctrl+Alt+Shift+Backspace` / 设置高亮显示语言… / 更改显示类型 ▸。2026-12-07 的 7 项是窗口受限时的截断读数，不再作为计数口径。 |
| DataSurf 现状 | 菜单规格 `Core/Results/GridParity/ColumnHeaderMenu.cs`（15 条 + 2 分组头，分组头不可点）；派发 `ResultGridView.HeaderMenu.cs`；动作实名按 `docs/datagrip-grid-actions-20261208.md` 收口；`PivotValues` 已移除（官方资源无此键）。 |
| 条目级差异 | ① 「使列适应窗口」「重置列宽」「清除排序」「设置本地筛选器」「设置高亮显示语言」五项**实拍确认存在**，此前记「推测」的判定作废。② 菜单条目由 17 条改成 15 条 + 2 分组头（#120），`PivotValues` 删除、不置灰占位。③ 「清除排序」在无排序时整条置灰并给禁用原因。④ 「更改显示类型 ▸」子菜单内容与本地筛选器 Toggle/WithCell/ClearAll 变体未实拍，挂待实拍。 |
| 结论 | 已修（#120 结构、#125 实名）。剩余未落地是子菜单内容与筛选器变体，属新增取证项，不再作为「17 项 vs 7 项」的条目集争议。 |

**3. 选中色**

| 项 | 内容 |
| --- | --- |
| DataGrip 实测 | 浅色选中底 `#A6D2FF`，深色选中底 `#214283`；对比度：浅色配 `#24292F` = 9.27:1，深色配 `#BCBEC4` = 5.20:1，均 ≥4.5:1（WCAG 公式复算一致）。 |
| DataSurf 现状 | 目标配色 `GridParityText.cs:54,57`；列级高亮 `ColumnSelectionSpec` `GridParityText.cs:67,70`；桌面画笔 `ResultGridView.ColumnHighlight.cs:44-55`。 |
| 结论 | 已修。配色与对比度对齐实拍；§9.2 旧表为改前基线，保留备查。 |

**4. 筛选浮层**

| 项 | 内容 |
| --- | --- |
| DataGrip 实测 | 标题 `<列名> 的本地筛选器`；`值 / 计数` 两列表头；逐值复选框 + 计数；底部提示与 `匹配数 N`；宽约 210px；浮层锚在列头下方，不遮表头。 |
| DataSurf 现状 | 标题 `GridParityText.cs:21`；值 / 计数表头 `ResultGridView.Filter.cs:262-285`；逐值复选框 + 计数 `ResultGridView.Filter.cs:311-359`；底部提示 / 匹配数 `ResultGridView.Filter.cs:287-309`；宽度 `GridParityText.cs:9`（210）；面板容器 `ResultGridView.Filter.cs:370-398`。 |
| 结论 | 已修。结构与宽度对齐实拍。 |

**5. 行胶囊与状态栏摘要**

| 项 | 内容 |
| --- | --- |
| DataGrip 实测 | 右下 `N 行 ⋮` 胶囊；状态栏 `SUM: 115.25  6 个单元  3 行`，段间双空格分隔；留存帧内另见同格式取值 `SUM: 13.50  3 个单元  1 行`、`SUM: 101.00  3 个单元  1 行`，随选列 / 选行变化。 |
| DataSurf 现状 | 胶囊 `ResultGridView.P3FloatingBar.cs:93-118,141-147`；胶囊文案 `GridParityText.cs:40-41`；状态栏摘要 `ResultGridView.Aggregate.cs:156-178`；摘要文案 `GridParityText.cs:44-47`。 |
| 结论 | 已修。胶囊与摘要格式对齐实拍。 |

**6. 设置页分类树**

| 项 | 内容 |
| --- | --- |
| DataGrip 实测 | 实拍设置页左侧分类树未见独立 Diagnostics 分类（`dg2026.3_settings_appearance_light/dark_100.png` 等）。 |
| DataSurf 现状 | 设置树 7 页，含独立 `Diagnostics` 页：`SettingsWindow.Tree.cs:18,40-42`。 |
| 结论 | 待修。repo 多出独立 Diagnostics 分类；DG 口径下日志 / 诊断项落点待主桌面复核完整树后定。 |

**7. 主题族**

| 项 | 内容 |
| --- | --- |
| DataGrip 实测 | `Islands` 族：`Islands Light` / `Islands Dark`（设置页主题下拉；本地配置 `laf.xml` 当前 `Islands Light`）。 |
| DataSurf 现状 | 主题模式字段 `UiSettings.cs:21,24`；外观页主题下拉 `Shell/Settings/Pages/AppearancePage.cs:44-46`（N2-2 迁出，原 `SettingsWindow.Appearance.cs` 已删），选项为 `Theme System` / `Theme Dark` / `Theme Light`，未登记 Islands 族命名。 |
| 结论 | 待修。repo 主题选项未做 Islands 族命名对照。 |

### 5.5 未验证 / 缺口

- **菜单计数口径**（2026-12-08 更新）：以 `capture-report-20261208.md` §2 为准 —— **15 条 + 2 个分组标题**，其中「使列适应窗口」「重置列宽」「清除排序」「设置本地筛选器」「设置高亮显示语言」五项已由实拍证实，原先记「推测」的判定作废；`PivotValues` 官方资源查无，已从菜单移除。2026-12-07 的「7 项」是窗口受限截断读数，「14 / 16 项」不再作为判据。计数落地见 §5.4 第 2 条与 `docs/datagrip-doc-deltas.md` D27。
- **缩放档位**（2026-12-08 更新）：150% / 200% 已拍，但拍的是**设置页 + 网格混拍**——`zoom-100.png` 实际落在缩放设置页，不含数据网格，所以网格在 100% 的绝对像素仍无基线；150 / 200 两档已出裁图像素值（`artifacts/parity-diff/zoom-measure-20261208.md`），设置导航树行距三档 24.5 / 39 / 49 px 已量（`measurements-20261208.md`）。缺口收窄为「网格 100% 同框基线 + 网格表头/行高/图标三档」。
- **网格 100% 同框基线**（2026-12-11 更新，B11 基本闭环）：基线帧 `artifacts/grid-baseline/open-table-after.png`：数据行内高 28.0px / pitch 27.5px、表头回读 26.0、表头字形墨框 12×8、行号数字 7×10。续批 `artifacts/grid-density/`：类型样本表 `public.demo_event` / `public.users` 与两条投影查询帧，五类类型字形墨框中位 5.5–6×7（声明字号 9 / 槽 12）；四档密度 24/28/32/36 行内高实测与声明差 0，单元格墨高恒 10px。收尾批 `artifacts/grid-bytea/`：临时表 `ds_probe_bytea` 的 bytea `▣` 墨框 6×5（两帧一致，表采集后已 drop）。2026-12-11 `artifacts/grid-raster/` 再补浅色 100% 带数据 + 首行选中 + 表头类型图标帧，深色网格 100/150/200 栅格矩阵行内高 28/42/56 px、base-DIP 均 28.0（明细 `docs/p24-grid-raster.md`）。仅剩 DG 2026.3 网格绝对像素外部对照——外部不具备环境，不反推代码值。
- **缩放档位 #34 收口**（2026-12-11 更新）：旧口径 `MinPercent=100`，90% 被钳到 100，90% 帧与 100% 帧字节级一致；本轮改为放行 90，`MinPercent=90`、`Levels=[90,100,125,150,200]`、`MaxPercent=200`。真实开窗实测（`artifacts/zoom-90-tier/measurements.txt`）：90% 树行高 21.9px、100% 24.2px、125% 29.5px、150% 36.0px；90 与 100 帧字节 34985 / 35776，不再一致，90 档按 0.9 系数独立渲染。200% 保留为上限档，本轮未重采其栅格行高；非法值 80 被钳到 90（非 100）。
- **125% 批次补帧**（2026-12-11 更新，`artifacts/zoom-125/`，明细 `docs/p22-zoom-125.md`）：主窗真实 zoom 档 125 帧 `main-window-125.png`（1440×900，树节点行中心距中位 30.0 px / 24.0 DIP，与 #34 基线 29.5 px 量级一致）；7 个设置页 + 2 个弹窗页 RTB scale=1.25 帧（设置窗 1150×825、弹窗 1245×799）。设置页 / 弹窗控件不接 `ZoomPercent` 重排经 `docs/zoom-percent-wiring.md` 核实为**设计约束**（ZoomPercent 作用域限网格 + 树），该两类 125% 帧为 RTB 位图放大属既有口径，不再列为待修债；弹窗 Advanced / Security / Schemas 三页 125% 帧缺；控件逻辑 Bounds 未回读；DG 2026.3 网格绝对像素外部对照仍缺。
- **深色高缩放档补帧**（2026-12-11 更新，`artifacts/zoom-dark-hi/`，明细 `docs/p25-dark-hi-zoom.md`）：深色主窗 solid 100/150/200 + system 100 对照共 4 帧（树行高中位 24.5 / 36.0 / 47.75 px，换算 DIP 24.5 / 24.0 / 23.88，标签墨框中位 12.0 / 18.0 / 22 px）；editor / data-sources / sql-execution / grid-export / diagnostics 五设置页深色 150/200 共 10 帧（1380×990 / 1840×1320，RTB 放大口径，墨框中位 150% 19–20 px、200% 23 px）。深色结果网格 100/150/200 栅格已由 `artifacts/grid-raster/` 补齐（行内高 28/42/56 px、base-DIP 28.0，明细 `docs/p24-grid-raster.md`）。剩余：RDP 会话 system/solid 回退纯色不可区分，可对照材质需真实 Win11 会话；设置页字段级纯行距 Bounds 未回读。
- **DGREF 未拍场景**（2026-12-14 更新）：Editor General 深色、改动标记 + Reset to Default（深色）、Test Connection 成功（SQLite）/ 失败（PG 连接拒绝）已于本日补拍；设置页 Grid / Diagnostics 核实为 DataGrip 无独立页（网格项在数据编辑器和查看器页，诊断在 Help › 诊断工具 动作组），按替代图记录。剩余：改动标记浅色、多列排序、筛选清空态、150/200% 缩放；明细见 `artifacts/datagrip-ref/scenario-map.md` §2 与 `capture-report-20261214.md`。
- **SUM 摘要串**：`SUM: 115.25  6 个单元  3 行` 未在留存帧内直接读到；帧内可见同格式其他取值，具体数值待主桌面复核。
- **多列排序与 NULL 位置**（2026-12-08 更新）：列头 1/2 序号位置已实测（`∧ 1` / `∧ 2`，数字紧贴箭头、同字号，`capture-report §1`），本项只剩各方言 NULL 首尾位置未测。
- **匹配数渲染**：浮层有勾选值时 `匹配数 N` 的实际呈现未逐帧核对。

### 5.6 PARITY-INTERACTION 批次取证结论（2026-12-07 自检钩子矩阵）

取证口径：PR #52 评测表 34 条阈值原始记录 **PASS 7 / FAIL 0 / N/A 27**；本批对 27 行 N/A 经自检钩子走产品真实路径复测，PG 与 SQLite 双库各一遍，截图 PNG + 数值明细落 `artifacts/parity-interaction/<case>/{postgres,sqlite}/`。2026-12-10 回填后本批结论：**PASS 18 / FAIL 0 / 未验证 9**；未验证项须人工开窗或补样例，已单列 `docs/datagrip-window-checklist.md` §四（W-PAR-*），不计入通过。逐条回填与证据路径见 `artifacts/parity-diff/pixel-diff.md` 34 行表（原编号不变、列数不变）。
> 编辑器修复批次（证据 `artifacts/parity-editor-fix/`）：#16、#17、#18、#20 已由 FAIL 转 **PASS**；#2、#3 由 PR #190（`fix(shell): 菜单项补齐图标列与独立右对齐快捷键列`）修掉，当前残留 FAIL 清零。

| 区域 | 原编号 | 测点 | 实测结论 | 证据 / 落点 |
| --- | --- | --- | --- | --- |
| 菜单 | #1 | 下拉菜单项高 | **PASS**：MinHeight 24，24±1 内；右键 ContextMenu 项高 28 不纳入本项口径 | 代码 `src/DataSurf.Desktop/App.axaml:50-52`（`MenuItem` MinHeight=24；`:43-47` 为右键 ContextMenu 项样式 MinHeight=28）；无头套件无专用项高断言；自检探针 `RunMenuOpen` 经 TestHook `ParityMenuSpecForTest` 回读 minHeight=24.0（`artifacts/p1v-p2/menu-open-after.detail.txt`，2026-12-09 自检快照，非本轮新截图）；旧读数 MinHeight=28 为 #180 之前口径，已作废 |
| 菜单 | #2 | 菜单图标尺寸 | **PASS**：图标列 16×16，无图标留同宽占位，标题左缘统一 | 代码 `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.MenuItems.cs:17`（`MenuIconColumnSize=16` 固定图标列）、`:50-57`（图标列 16×16 占位，无图标同宽）、`:104-109`（`CreateSkeletonMenuItem` 项高 24）；无头断言 `MenuItemsHeadlessTests.SkeletonLayout_IconColumnFixed_PlaceholderMatches_HotkeyRightAligned_RowHeight24`（图标列 16×16、占位同宽、项高 ≥24）、`MenuItemsHeadlessTests.AssembledMenu_HeaderIsSkeletonGrid_TitleContainsNoTab`（Header 为三列骨架网格，标题无制表符）；落点 PR #190 分支 `fix/menu-icon-hotkey-column`；旧读数 iconCount=0 为 #190 之前口径，已作废 |
| 菜单 | #3 | 快捷键右对齐 | **PASS**：独立右对齐快捷键列，快捷键右缘对齐；标题不再拼快捷键 | 代码 `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.MenuItems.cs:20`（`MenuHotkeyGap=28` 独立快捷键列）、`:77-87`（hotkey 独立列、右对齐）；无头断言 `MenuItemsHeadlessTests.SkeletonLayout_IconColumnFixed_PlaceholderMatches_HotkeyRightAligned_RowHeight24`（快捷键右缘同组成线、右对齐）、`MenuItemsHeadlessTests.AssembledMenu_HeaderIsSkeletonGrid_TitleContainsNoTab`（标题不含制表符）；实测口径：快捷键右缘对齐，项高 ≥24；旧读数「快捷键拼进 Header 文案」为 #190 之前口径，已作废 |
| 菜单 | #4 | 菜单项字号 | **PASS**：12 pt，12±0.5 内 | 同上 |
| 图标 | #5 | 五态可区分 | 未验证：悬停/按下/选中/禁用需真实指针与命令禁用态 | 人工 `W-PAR-5` |
| 图标 | #6 | 主图标尺寸 | **PASS**：FluentIcon 16×16（5 个图标按钮） | `artifacts/parity-interaction/toolbar-icons/{postgres,sqlite}/toolbar-icons-light.detail.txt` |
| 图标 | #7 | 禁用态 | 未验证：禁用命令态未触发 | 人工 `W-PAR-7` |
| 导航 | #8 | 选中行底色 | 未验证：回读选中底色=#FFFFFF=正文，通道差 0；失焦/悬停未取样 | `artifacts/parity-interaction/tree-probe/{postgres,sqlite}/tree-probe-light.detail.txt`；人工 `W-PAR-8` |
| 导航 | #9 | 左侧高亮条 | **PASS**：贴行左缘 3px 高亮条，随选中态显隐 | 代码 `src/DataSurf.Desktop/Schema/Tree/SchemaTree.Nodes.cs:87`（`SelectionBarKey`）、`:89-125`（`AttachSelectionBar`）：`Width=3`（`:98`）、`HorizontalAlignment=Left`（`:100`）、`IsVisible` 跟随 `IsSelected`（`:101`、`:104-110`），挂在整行铺满的 `PART_LayoutRoot` 背景 Border 容器内；无头套件无专用高亮条断言；自检探针 `RunTreeProbeAsync` 经 TestHook `ParityTreeStateForTest` 回读 `highlightTagged=1 / highlightBarWidth=3.0 / highlightBarAlign=Left`（`artifacts/p1v-p2/tree-probe-after.detail.txt`）；旧读数「无贴左缘高亮条」为 #180 之前口径，已作废 |
| 导航 | #10 | 多级缩进 | **PASS**：每级缩进 18px，箭头/图标/文本整体平移；背景 Border 不挂缩进 | 代码 `src/DataSurf.Desktop/Schema/Tree/SchemaTree.cs:43`（`IndentPerLevel=18`）；`src/DataSurf.Desktop/Schema/Tree/SchemaTree.Nodes.cs:59-80`（`ApplyLevelIndent`，`:79` `PART_Header` Margin=`level×18,0,0,0`）；无头断言 `TreeRowIndentHeadlessTests.IndentShiftsArrowIconTextTogether_PerLevelEighteen`（每级净位移 17–19，箭头/图标/文本同层平移、同层箭头—图标间距恒定）、`TreeRowIndentHeadlessTests.IndentedRowBackgroundStillFullBleeds`（背景 X=0、铺满面板）；旧读数 paddingLeft=0.0 / 每级 16px 为 #184 之前口径，已作废 |
| 导航 | #11 | 树行高 | **PASS**：MinHeight 24，24±1 内 | 代码 `src/DataSurf.Desktop/Schema/Tree/SchemaTree.cs:40`（`BaseRowHeight=24`）；`src/DataSurf.Desktop/App.axaml:93-96`（`TreeViewItem` MinHeight=24）；无头断言 `ResultGridViewZoomHeadlessTests.TreeRowAndLabelScaleByFactor`（100% 行高 24）、`TreeRowHighlightFullBleedHeadlessTests.FullBleedHoldsUnderZoom`（100% 行高 24）；旧读数 MinHeight=28、28±1 口径为 #184 之前，已作废 |
| 页签 | #14 | 关闭按钮热区 | 未验证：热区需悬停/按压量测 | 人工 `W-PAR-14` |
| 页签 | #15 | 溢出下拉 | 未验证：单页签未触发，当前未实现溢出入口 | 人工 `W-PAR-15` |
| 编辑器 | #16 | 行号栏宽度 | **PASS**：改后 43.0 px（light/dark 一致），落在 36–44；分解 书签 10 + 行号 16 + 分隔 4 + 折叠 13 | `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`、深色 `.../postgres/editor-multiline-dark.detail.txt`；落点 `Tokens.EditorBookmarkMarginWidth` / `EditorFoldingMarginWidth` |
| 编辑器 | #17 | 行号栏底色 | **PASS**：light `#ECEEF1` diff 19、dark `#26282D` diff 17，与正文可辨 | `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`；落点 `Palette.GutterBackground`，三边栏同铺 |
| 编辑器 | #18 | 当前行高亮 | **PASS**：light `#EBF0F6` diff 20、dark `#272930` diff 20，整行通栏 | `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`；落点 `Palette.CurrentLineBackground`（独立高亮色，不再复用 SurfaceAlt） |
| 编辑器 | #19 | 折叠标记 | 未验证：foldingCount=0，无可折叠块 | 人工 `W-PAR-19`，补可折叠样例后复核 |
| 编辑器 | #20 | 缩进参考线 | **PASS**：核实 AvaloniaEdit 12.0.0 无 Guide 渲染成员，经 `EditorIndentGuideRenderer`（`IBackgroundRenderer`）自绘，每缩进级一条；light `#DDE1E6` diff 34、dark `#33363C` diff 32 | `artifacts/parity-editor-fix/editor-multiline/{postgres,sqlite}/editor-multiline-light.detail.txt`；画刷 `Palette.IndentGuide` |
| 编辑器 | #21 | 光标颜色 | 未验证：CaretBrush 未赋值，回读 none | 人工 `W-PAR-21` |
| 网格 | #22 | 表头高度 | **PASS**：26.0，26±1 内 | `artifacts/parity-interaction/grid-geometry/{postgres,sqlite}/grid-geometry-light.detail.txt` |
| 网格 | #23 | 数据行高 | **PASS**：28.0，28±1 标准档 | 同上 |
| 网格 | #24 | 行头宽度 | **PASS**：44.0，44±1 内 | 同上 |
| 网格 | #25 | 选中/悬停/失焦三态 | **PASS**（选中态，选中行索引 [0] 经产品链路回读）；悬停/失焦未取样 | `artifacts/parity-interaction/grid-select/{postgres,sqlite}/grid-select-light.detail.txt`；余两态人工复核 |
| 网格 | #26 | 空态文案位置 | **PASS**：0 行 DML 触发空态，Center/Center 双居中 | `artifacts/parity-interaction/grid-empty/{postgres,sqlite}/grid-empty-light.detail.txt` |
| 状态栏 | #28 | 右对齐指标位置 | **PASS**：右留白 12.0，12±1 内 | `artifacts/parity-interaction/status-right/{postgres,sqlite}/status-right-light.detail.txt` |
| 框架 | #31 | 分割条 hover 变色 | 未验证：需真实指针悬停 | 人工 `W-PAR-31` |
| 框架 | #32 | 圆角/阴影 | 未验证：系统装饰不可自绘取样 | 人工 `W-PAR-32` |

**2026-12-09 回填说明**

- 回填范围：本表 #1（下拉菜单项高）、#9（左侧高亮条）、#10（多级缩进）、#11（树行高）四项；原编号、列数与表结构不变。
- 修复提交：
  - #1、#9 由 `a445ce8`（#180，`fix(shell): 锁形开关归位 + 菜单对齐 DataGrip + 树行选中条/缩进（P1-2/P1-3/P1-4）`）修掉：菜单项高 28→24；选中行左缘补 3px 高亮条，挂 `PART_LayoutRoot` 容器内随选中态显隐。
  - #10、#11 由 `3de277c`（#184，`fix(shell): 结构树缩进落模板头部容器（每级 18px）+ 行高 24px（P1-4 口径修正）`）修掉：缩进从 `item.Padding` 改为 `PART_Header` Margin，每级 18px；树行高 28→24，`App.axaml` `TreeViewItem` MinHeight 与 `SchemaTree.BaseRowHeight` 同步。
- 旧读数作废：`artifacts/parity-interaction/menu-open/{postgres,sqlite}/menu-open-light.detail.txt` 的 minHeight=28、`artifacts/parity-interaction/tree-probe/{postgres,sqlite}/tree-probe-light.detail.txt` 的 highlightBars=1（非左缘条）/ paddingLeft=0.0 / minHeight=28.0，均为 #180、#184 之前的自检快照，代码改口径后未重跑，不能作为当前判据；`artifacts/p1v-p2/`、`artifacts/parity-interaction-p1v/` 留存明细为 #180 时点，其中 #10 paddingLeft=16.0、#11 minHeight=28.0 已被 #184 代码口径覆盖，属过期读数。
- 本轮证据来源：a147ff5 分支代码落点 + 无头测试断言（#10、#11）；#1、#9 无头套件无专用断言，自动化回读为自检探针 TestHook 留存快照；本轮未启动桌面 GUI、未拍新截图。树缩进与行高三列对照另见 `docs/parity-measure-20261209.md` §①。

**2026-12-10 回填说明**

- 回填范围：本表 #2（菜单图标尺寸）、#3（快捷键右对齐）两项；原编号、列数与表结构不变。
- 修复提交：#2、#3 由 PR #190（分支 `fix/menu-icon-hotkey-column`，`0bd9240`，`fix(shell): 菜单项补齐图标列与独立右对齐快捷键列`）修掉：三列骨架固定 16×16 图标列（无图标同宽占位）+ 标题列 + 间距 28 的独立右对齐快捷键列，`CreateSkeletonMenuItem` 项高 24。
- 无头断言：`MenuItemsHeadlessTests.SkeletonLayout_IconColumnFixed_PlaceholderMatches_HotkeyRightAligned_RowHeight24`、`MenuItemsHeadlessTests.AssembledMenu_HeaderIsSkeletonGrid_TitleContainsNoTab`；几何来自无头会话 Measure/Arrange 后 Bounds，不只读属性声明值。
- 合并顺序依赖：#190 先合入 main，本回填 PR 后合；本分支代码基线为 main，#190 无头用例随 #190 合入后生效。

### 5.7 2026-12-10 D 批复跑记录（取证口径与未闭环卡点）

基线：`main @ c0978d75`（与 `origin/main` 同 SHA）。本批只跑自动化取证，不补 DataGrip 实拍；任何 DG 像素值本轮未采集，也不沿用 2026-12-07 / 12-08 历史快照读数。

**本轮已取到的自动化证据**

| 项 | 取值 | 取证命令 / 来源 |
| --- | --- | --- |
| PG 链路 smoke2 汇总 | `total=35 pass=35 fail=0 provider=postgres` | `tools/run-ui-smoke2.ps1 -Provider postgres -OutDir artifacts/evidence-batch-d/smoke2-pg`；结果 `artifacts/evidence-batch-d/smoke2-pg/smoke2-result.txt:36`（2026-12-10 10:50:08 +08:00） |
| 主窗收尾帧 | `final-shell.png` 70795 B | `artifacts/evidence-batch-d/smoke2-pg/final-shell.png`（2026-12-10 10:50:09 +08:00） |
| 链路关键明细 | tree `objects=68`；open-table `rows=4 cols=2`；filter `total=4 filtered=1 restored=4`；history `=32`；settings-persist `rowHeight=34 connectTimeout=30`；language-switch `en=1 zh=1`；help-shortcuts `entries=40` | `artifacts/evidence-batch-d/smoke2-pg/smoke2-result.txt:1-35` |
| 无头测试（折叠 / 库名 SQL） | 11/11 通过，0 失败 0 跳过 | `dotnet test ... --filter "FullyQualifiedName~EditorFoldingApplyHeadlessTests|FullyQualifiedName~DatabaseListSqlTests"`；日志 `artifacts/evidence-batch-d/headless-test-20261210.log`（2026-12-10 10:45:06 +08:00） |
| 无头测试（菜单 / 树） | 10/10 通过，0 失败 0 跳过 | 同日志二次运行段；filter 含 `MenuItemsHeadlessTests`、`TreeRowIndentHeadlessTests`、`TreeRowHighlightFullBleedHeadlessTests` |

**仍未闭环的行与卡点**

| §5 位置 | 待采集 / 待复测项 | 卡点原因 |
| --- | --- | --- |
| §5 主表（Settings / Data Sources and Drivers / New Data Source 向导 / Test Connection 结果区） | 4 行 DataGrip 改前截图 | 本环境未安装 DataGrip 桌面；子代理无输入注入通道（见 §5.1 受限说明），无法点开对应弹窗取帧 |
| §5.2 主窗口测点 | DG 实测列（标题/页签条高、状态栏高、树行高、背景、图标笔画高等） | 无 DG 实拍像素；DataSurf 侧现状仍以 §6.8 代码基线为准，本轮未从主窗帧回量像素 |
| §5.3 弹窗与设置页测点 | DG 实测列（外边距、分组间距、标签-输入间距、按钮间距、列表内边距、按钮高、图标尺寸、分页标签高、卡片内边距、标签列宽、徽标内边距等） | 同上：无 DG 桌面实测；DataSurf 侧引用 §6.8 A/B/C 段代码落点，差值与判定维持「待复测」，不计入需改 |
| 交互态 #5/#7/#8/#14/#15/#19/#21/#31/#32 | 悬停 / 按压 / 失焦 / 溢出 / 折叠标记 / 光标 / 分割条 hover / 圆角阴影 | 现有离线脚本只回读计数与文本，不产出真实指针态与系统装饰取样；需人工开窗逐态复核（W-PAR-*） |

口径：上表「待采集／待复测」行在 DG 实拍补齐前不得判 PASS；DataSurf 侧代码落点未变，本批不改动 §6.8 基线数值。

### 5.7b 2026-12-14 二次回填（#41 证据债收口）

**可达性预检**：`10.0.0.10` ICMP 可达，但 PG `54321` / MySQL `33306` / SQL Server `31433` 三端口 TCP 拒绝连接；需活库计划树 / 活库网格样本的测点本轮无法取远端实测，按阻塞登记，不用本机 SQLite 冒充。

**DataSurf 侧已闭环**：

- 主窗收尾帧 `artifacts/ui-console-finish/final-shell.png` 离屏 RTB 落盘（重跑新页签与执行计划页签同框）；钩子 `ConsoleFinishSelfCheck.CaptureMainShellAsync`，门控 `DS_UI_CONSOLEFIN=1`。
- §5.2 / §5.3 中已有无头 `Bounds` / `FontSize` 回读断言的行，实测值与断言出处沿用既有锁定项（`ParityMeasureHeadlessTests` 等，见 §5.3a 来源优先级①），本轮不新增直测值；标「声明值未直测」的测点维持「待复测」，登记「当前门控不可产出」——尚无对应无头回读钩子，不预判对齐或需改。

**外部对照缺（DG 同框不可得）**：本机无 DataGrip 桌面与输入注入通道，主窗几何、配色、弹窗边距与间距均无 DG 同框实测。代理证据为既有无头断言与 `artifacts/grid-raster/`、`artifacts/grid-density/`、`artifacts/grid-bytea/` 栅格帧；DG 绝对像素外部对照补齐前不反推代码值，相关行不得判 PASS。

### 5.7c 2026-12-14 三批回填（#41 外壳几何无头实测）

**新增无头断言**（`ParityMeasureHeadlessTests.ShellChrome_Measure_RealLayout`，报告 `artifacts/ui-parity-measure/shell-chrome-measure.json`）：

- 主工具条 Border 高 35.0 DIP（内条 Height 34 + 1px 底边；`MainToolbarBorderForTest.Bounds.Height`，`ShellWindow.Layout.cs:90`）。
- 文档页签条高 29.0 DIP（条目 MinHeight 28 + 1px 底边；`DocumentTabsForTest.Bounds.Height`）。
- 状态栏 Border 高 25.0 DIP（`StatusBarBorderForTest.Bounds.Height`；声明 Height/MinHeight=25，`ShellWindow.Layout.cs:507`）；状态栏文案字号 12.0（`StatusTextBlockForTest.FontSize`）。

**未回填项与原因**：

- 设置窗卡片 Padding / 行距 / 标签列宽 / 徽标内边距：现有钩子未暴露卡片祖先 Border 与标签 TextBlock 的 Bounds，本批按声明值登记（§5.3 差异标注），待补无头卡片接缝后复测。
- 弹窗外边距、列表项逐边内边距：需 `TranslatePoint` 双向定位 / 逐边回读，当前接缝未暴露，维持「声明值未直测」。
- 配色（内容区 / 状态栏 / 分隔线 light 态）：主题分列且需 DG 同框实拍，本机无 DG，维持外部对照缺。

## 6. 现状测绘（代码侧）
测绘基线：worktree `wt/p4-map`，代码对齐 `origin/main`（6690e00）；下列 file:line 均为该基线行号。结论分三档：已有 / 部分 / 缺失。

### 6.1 总览

| 现状文件 | 行数 | 现状要点 | 目标 |
| --- | --- | --- | --- |
| `Shell/Settings/SettingsWindow.cs` 及 10 个分部 | 1349（主 408 + 分部 941） | 左树 + 搜索 + 卡片 + Apply/OK/Cancel 骨架已搭；7 页均为部分实现，缺项见 6.2 | 按第 2 节重排，缺项补齐 |
| `Connections/ConnectDialog*.cs`（12 个分部） | 1927 | 五分页骨架已搭；General/Options/SSH-SSL/Schemas 部分实现，Advanced 仅只读回显 | 按第 3 节补齐 |
| `Connections/Profiles/DataSourceSettingsPage.cs` | 148 | 纯只读列表 UserControl，无分页表单结构 | 作为两条线唯一接口，内部重排 |
| `Connections/Wizard/NewDataSourceWizard.cs` + `NewDataSourceWizardModel.cs` | 249 + 49 | 单步 provider 选择 → 复用 ConnectDialog → 落盘；无独立字段 | 跟随弹窗线重排 |
| `Core/Settings/UiSettings.cs` | 518 | 偏好字段齐全但近半数无设置窗界面；落盘/读取闭环 | 缺界面项补绑定 |
| `Core/Connections/ConnectionStore.cs` | 505 | 连接/凭据落盘闭环；第 3 节部分字段尚无持久化位置 | 随弹窗字段补模型 |

### 6.2 设置窗 `Shell/SettingsWindow*.cs`

**窗口骨架（`SettingsWindow.cs`，408 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 模态窗 + 左侧分类 + 顶部搜索 + 右侧卡片 | 构造 `:58-118`；搜索框 `:90-94`；导航 `SettingsWindow.Tree.cs:44-84` | 已有 |
| 底部 Apply / OK / Cancel | `SettingsWindow.cs:133-158` | 已有 |
| Reset to Default（仅当前页 + 二次确认） | 全文件无 Reset/重置入口 | 缺失 |
| 改动标记（未保存项竖条/星号） | 仅 `_dirty` 开关控制 Apply 按钮可用 `:176-180`；无逐行标记 | 部分 |
| 锁定项置灰并显示来源 | `:289-295`；锁定解析 `DiagnosticsPage.cs:98-147` | 已有 |
| 搜索定位到具体设置项（跳卡 + 高亮行） | `SettingsWindow.Search.cs:7-20` 过滤页；`:22-34` 行透明度/底色高亮 | 部分 |
| 草稿隔离（Cancel 丢弃） | `Draft.cs:7-86`；提交 `SettingsWindow.cs:161-171` | 已有 |

**Appearance 页（`SettingsWindow.Appearance.cs`，86 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 主题 Light / Dark / 跟随系统 | `:14-27` | 已有 |
| 界面字号 | 字段 / 草稿往返 / 持久化齐备（`UiSettings.cs:168,608,941`、`Draft.cs:13,152,224`），但无控件消费；网格归 `GridFontSize`、编辑器归 `EditorFontSize`、外壳与树标签固定 token 三档，现有设计内无在域落点 | **已裁定：不适用（非缺陷）**，见 `docs/ui-font-size-ruling.md`；设置页下拉入口已随裁定移除，字段保留向前兼容 |
| 紧凑模式 | `:29-44` 密度档落到 `GridRowHeight`，与网格行高双向同步；非全局密度 | 部分 |
| 工具窗字体 | 无控件、无字段 | 缺失 |
| 界面语言（清单外） | `:46` 仅「简体中文」单选项 | 已有 |

**Editor 页（`SettingsWindow.Editor.cs`，48 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 编辑器字号 | `:9-14` | 已有 |
| 字体族 / 行高 | 无控件、无字段 | 缺失 |
| 连字 | 无 | 缺失 |
| 光标样式与闪烁 | 无 | 缺失 |
| 代码折叠默认 | 无 | 缺失 |
| 智能键（补全 / 括号 / 引号） | 无 | 缺失 |
| 行号（清单外） | `:16-22` | 已有 |
| 错误 / 拼写检查开关（清单外） | `:24-38` | 已有 |

**Database 页（`SettingsWindow.DataSources.cs`，157 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 数据源列表入口 | `:14-39`（行内编辑 + 新建按钮） | 已有 |
| 嵌入 `DataSourceSettingsPage` | `:123-144` | 已有 |
| 驱动目录 | 无控件、无字段 | 缺失 |
| Schema 默认 | 无（弹窗 Options 页有默认 schema 文本框，设置页未暴露） | 缺失 |
| SQL 方言默认 | 无 | 缺失 |
| 解析作用域（schema 搜索路径） | 无 | 缺失 |

**SQL Execution 页（`SettingsWindow.SqlExecution.cs`，77 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 连接超时 / 命令超时（语句超时） | `:17-28` / `:30-41` | 已有 |
| 结果行数上限 | `:9-15` | 已有 |
| 事务控制（自动提交 / 手动） | 无 | 缺失 |
| 执行前确认 | 无 | 缺失 |

**Data Editor and Viewer 页（`SettingsWindow.GridExport.cs`，88 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 网格字号 / 行高 | `:29-34` / `:11-27` | 已有 |
| 值编辑器（自动换行 / 最大行数） | 无控件、无字段 | 缺失 |
| NULL 显示 | 无界面；`UiSettings.CsvNullText` 字段存在但未接控件 | 缺失 |
| 二进制显示 | 无 | 缺失 |
| 导出格式 / 编码（清单外） | `:36-47` / `:49-59` | 已有 |

**Keymap 页（`SettingsWindow.Keymap.cs`，86 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 键位方案下拉（default / idea / vscode） | `:11-21` | 部分 |
| 动作 id → 快捷键可编辑键位表 | 无；`:27-51` 为静态只读快捷键清单 | 缺失 |
| 冲突检测 | 无 | 缺失 |
| 恢复默认 | 无 | 缺失 |

**Diagnostics / Logs 页（`SettingsWindow.Diagnostics.cs`，147 行）**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 日志级别 | `:15-26` | 已有 |
| 日志目录 | `:49-61` 仅回显数据目录路径，无独立日志目录控件 | 部分 |
| 诊断信息导出 | 无 | 缺失 |
| 会话恢复 / 默认时区 / 配置包 / 锁定来源（清单外） | `:28-47`、`:78-82` | 已有 |

**配套分部**：`Draft.cs` 86 行（草稿字段 `:9-41`，Capture `:43-62`，ApplyTo `:65-85`）；`SettingsWindow.Search.cs` 78 行；`SettingsWindow.Tree.cs` 88 行（页键 `:11-17`，目录 `:19-42`）。

### 6.3 偏好模型 `Core/Settings/UiSettings.cs`（518 行）

**已有设置窗界面并落盘的字段**（Save `:413-514`，Load `:150-410`）：

| 字段 | 声明行 | 备注 |
| --- | --- | --- |
| `DarkTheme` / `ThemeMode` | `:18-21` | 主题 |
| `EditorFontSize` | `:89` | 编辑器字号 |
| `ShowLineNumbers` | `:91` | 行号 |
| `CheckErrors` / `CheckWarnings` | `:94` / `:97` | 输入检查 |
| `DefaultRowLimit` | `:24` | 行数上限 |
| `ConnectTimeoutSeconds` / `CommandTimeoutSeconds` | `:27` / `:30` | 超时 |
| `LogLevel` | `:33` | 日志级别 |
| `Language` / `TimeZone` | `:36` / `:39` | 语言 / 时区 |
| `RestoreSession` | `:42` | 会话恢复 |
| `Keymap` | `:45` | 键位方案 |
| `GridRowHeight` / `GridFontSize` | `:48` / `:51` | 网格行高 / 字号 |
| `ExportFormat` / `ExportEncoding` | `:54` / `:57` | 导出 |

**有字段且落盘、但设置窗无界面的字段**：

| 字段 | 声明行 | 用途 |
| --- | --- | --- |
| `CsvDelimiter` / `CsvQuoteChar` / `CsvIncludeHeader` / `CsvEncoding` / `CsvLineEnding` / `CsvNullText` | `:60-75` | CSV 导出细则（NULL 显示对应 `CsvNullText`） |
| `GridSkipComputedColumns` / `GridSkipGeneratedColumns` | `:78` / `:81` | 生成/计算列跳过 |
| `DiagramShowsColumns` | `:86` | ER 图列显示 |
| `HiddenSchemas` | `:100` | 按连接隐藏的 schema |
| `ObjectColorTags` / `ColorPropagateToSchema` / `ColorShareAcrossConnections` | `:103-109` | 对象标记色 |
| `ColumnLanguageTags` | `:112` | 列内容语言标记 |
| `FavoriteRefs` | `:115` | 收藏对象 |
| `UsageFilterComments` / `UsageFilterGeneratedCode` / `UsageFilterImports` / `UsageFilterReadAccess` / `UsageFilterWriteAccess` / `UsageGrouping` / `UsageRecent` | `:118-136` | 查找用法过滤与历史 |

### 6.4 连接模型 `Core/Connections/ConnectionStore.cs`（505 行）

**已落盘的连接字段**（`SavedConnection`，`Abstractions/SavedConnection.cs:7-22`）：`Id`、`Name`、`ProviderId`、`ConnectionString`、`Environment`、`ReadOnly`、`Tunnel`、`HasSecret`、`Tls`、`Proxy`、`AllowAgent`、`ConnectTimeoutSeconds`、`CommandTimeoutSeconds`、`TimeZone`、`SavePassword`。

| 子模型 | 定义 | 已存字段 |
| --- | --- | --- |
| SSH 隧道 `SshTunnelOptions` | `Abstractions/SshTunnelOptions.cs:10-20` | `Host`、`Port`、`User`、`Password`、`PrivateKeyPath`、`PrivateKeyPassphrase`、`AcceptUnknownHostKey`、`ExpectedFingerprint`、`OneTimeCode`、`Prompt`（委托不落盘） |
| TLS `TlsOptions` | `Abstractions/TransportOptions.cs:12-16` | `Mode`、`RootCertificate`、`ClientCertificate`、`ClientKey` |
| 代理 `ProxyOptions` | `Abstractions/TransportOptions.cs:27-32` | `Kind`、`Host`、`Port`、`User`、`Password` |

读写路径：读连接 `:197-238`；写连接 `:302-404`；凭据库 `:406-498`（DB / SSH / Proxy 三类口令分键存储）。

**对照第 3 节尚无持久化位置的字段**：认证方式（Kerberos / IAM）、自动提交开关、启动脚本、内省范围（默认/Schema/全部）、自动断开空闲秒数、Advanced 连接属性键值表、VM options、独立 JDBC URL 字段（现状连接串由对话框拼接，只读回显）。

### 6.5 数据源弹窗 `Connections/ConnectDialog*.cs`（12 个分部，1927 行）

**左侧连接列表**

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 分组（可折叠） | 按 provider 分组 `ConnectDialog.List.cs:81-88,314-319`；组头为静态 TextBlock `:113-120`，不可折叠 | 部分 |
| 颜色点 | 颜色下拉在 `ConnectDialog.General.cs:8-9,20,28-39`，存草稿；列表行无颜色点 `ConnectDialog.List.cs:122-184` | 部分 |
| 只读 / 生产标记 | `ConnectDialog.List.cs:146-154` | 已有 |
| 复制 | `ConnectDialog.List.cs:218-239` | 已有 |
| 删除 | `ConnectDialog.List.cs:241-261` | 已有 |
| 拖拽排序 | 无；仅上移 / 下移按钮 `ConnectDialog.List.cs:37-43,263-279` | 缺失 |

**General 分页**（`ConnectDialog.General.cs` 41 行；字段声明 `ConnectDialog.cs:18-55`）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 类型选择 | `ConnectDialog.cs:18,192-212` | 已有 |
| 名称 | `:19,225` | 已有 |
| 主机 / 端口 / 数据库 / 用户 / 密码 | `:45-49,227-236` | 已有 |
| 认证方式（用户/密码、Kerberos、IAM） | 仅用户/密码；无 Kerberos / IAM 选项 | 缺失 |
| JDBC URL | 无独立字段；连接串仅 Advanced 只读回显 | 缺失 |
| 底部只读「驱动：<名称> <版本>」 | `ConnectDialog.Advanced.cs:11,17,31` 驱动版本硬编码「未提供」，未从程序集读版本；驱动名称未展示 | 缺失 |

**Options 分页**（`ConnectDialog.Options.cs` 19 行）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 只读 | `ConnectDialog.cs:21,186,189-190`；`ConnectDialog.Options.cs:16` | 已有 |
| 自动提交 | `ConnectDialog.cs:24,187-188`：复选框置灰，Tooltip 说明本版本不提供开关 | 部分 |
| 启动脚本 | 无 | 缺失 |
| 内省范围（默认 / Schema / 全部） | 无；仅默认 schema 文本框 `ConnectDialog.cs:25`、`ConnectDialog.Options.cs:14` | 缺失 |
| 自动断开（空闲秒数） | 无 | 缺失 |
| 连接/命令超时、时区、默认 schema、智能体访问（清单外） | `ConnectDialog.cs:26-40`；`ConnectDialog.Options.cs:10-15,18` | 已有 |

**SSH/SSL 分页**（`ConnectDialog.Security.cs` 21 行 + `ConnectDialog.Transport.cs` 99 行）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 跳板机主机 / 端口 / 用户 | `ConnectDialog.cs:59-61`；`ConnectDialog.Transport.cs:60-65` | 已有 |
| 认证（密钥 / 口令） | `ConnectDialog.cs:62-66`；`ConnectDialog.Transport.cs:51-56,66-70` | 已有 |
| 私钥路径与口令 | `ConnectDialog.cs:68-69`；`ConnectDialog.Transport.cs:69-70` | 已有 |
| SSL 模式 | `ConnectDialog.cs:77-81`；`ConnectDialog.Transport.cs:39-45,77-83` | 已有 |
| 证书链 / 信任库 | `ConnectDialog.cs:82-84`；`ConnectDialog.Transport.cs:46-48,84-86`：根/客户端证书与私钥路径输入；无信任库选择 | 部分 |
| 代理组（清单外） | `ConnectDialog.cs:87-96`；`ConnectDialog.Transport.cs:12-30,89-97` | 已有 |

**Schemas 分页**（`ConnectDialog.Schemas.cs` 121 行）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 按数据源加载真实 schema 清单 | 数据库切换回调 `:24-45`；渲染复选框 `:89-119`；全选/全不选 `:49-76` | 部分（平铺复选框，非树形结构） |

**Advanced 分页**（`ConnectDialog.Advanced.cs` 33 行）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 连接属性键值表（增删改） | 无 | 缺失 |
| VM options | 无 | 缺失 |
| 数据源 ID / 连接串只读回显（现状） | `:9-10,15-16,29-30` | 已有 |

**Test Connection 结果区**（`ConnectDialog.TestConnection.cs` 178 行 + `Test.cs` 57 行）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 服务端版本 | `ConnectDialog.TestConnection.cs:81,112`；探针 SQL `:162-169` | 已有 |
| 当前用户 | `:82,113`；探针 SQL `:171-177` | 已有 |
| 可写性 | `:83,114`（只读会话 / 可写会话） | 已有 |
| 错误原文 | `:88,120-129`（只读 TextBox 回显 `ex.Message`） | 已有 |

**删除项核查（2026-12-06 裁决口径）**：现状未发现驱动下载、检查更新、缺失驱动安装入口、Drivers 下载页按钮；`ConnectDialog.Security.cs:20` 注释明确「本页不提供驱动下载」。本轮无删除项需要清理。

### 6.6 嵌入列表 `Connections/Profiles/DataSourceSettingsPage.cs`（148 行）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| 已保存数据源只读列表 | `Reload :72-80`；行构建 `:82-131` | 已有 |
| 行点击回调编辑 / 新建入口 | 构造 `:28-39`；行点击 `:129` | 已有 |
| DataGrip 分页表单结构 | 无；纯列表 UserControl，不落盘 | 缺失（按第 1 节边界由弹窗线内部重排） |

### 6.7 新建向导 `Connections/Wizard/NewDataSourceWizard.cs`（249 行）+ `NewDataSourceWizardModel.cs`（49 行）

| 目标项 | 现状 file:line | 结论 |
| --- | --- | --- |
| provider 选择页 | `NewDataSourceWizard.cs:82-117`；排序 `NewDataSourceWizardModel.cs:13-19`；说明文案 `NewDataSourceWizardModel.cs:40-48` | 已有 |
| 复用 ConnectDialog 填表 / 测试连接 | `NewDataSourceWizard.cs:181-197` | 已有 |
| 落盘到 ConnectionStore | `NewDataSourceWizard.cs:211-220`；`DataSourceWizardPersistence.cs:13-46` | 已有 |
| 向导内独立字段 | 无；表单字段全部在 ConnectDialog | — |

### 6.8 现状像素基线（间距 / 尺寸 / 对齐，改前实测自代码属性）

口径：数值取自 padding / margin / height / Spacing 赋值，96dpi 下 1 单位 = 1px；未显式赋值的记「主题默认」，不臆造数值。刻度对照 §4.1：间距刻度 `4 / 8 / 12 / 16 / 24`，按钮高度 `28 / 32px`，图标基准 `16px`（嵌入页品牌图标另有 14px 站点，见 D 段），纯图标按钮正方形且点击区 ≥28×28。

> 2026-12-12 复核：本表逐条对照现行源码回改；标注「原记 X」的行，旧值为历史快照，不再作为现状判据。§5 已无头实测的项注明「实测见 §5」，声明值不覆盖实测值；逐条对照与三态判定见 `docs/p68-baseline-audit.md`。

**A. 设置窗（`SettingsWindow*.cs`）**

| 测点 | 现状值 | file:line | 刻度对照 |
| --- | --- | --- | --- |
| 窗口尺寸 | 920×660，最小 760×520 | `SettingsWindow.cs:67-70` | — |
| 右侧内容外边距 | Margin 24,16,24,16 ¹ | `SettingsWindow.cs:76` | 24✓ / 16✓ / 16✓ |
| 左侧栏标题边距 | Margin 16,16,16,8 ² | `SettingsWindow.cs:95` | 16✓ / 8✓ |
| 搜索框高度 / 边距 | Height 28；Margin 16,0,16,8 ³ | `SettingsWindow.cs:99-100` | 高度 28✓；16✓ / 8✓ |
| 导航栏内边距 / 项高 | Padding 8,4；ListBoxItem MinHeight 32、Padding 12,8 ⁴ | `SettingsWindow.Tree.cs:50,80,81` | 8✓ / 4✓；项高 32✓ |
| 导航图标尺寸 / 图标-文字间距 | 图标 16；Spacing 8 ⁵ | `SettingsWindow.Tree.cs:66,62` | 图标 16✓；间距 8✓ |
| 页面标题到内容 | pageHost Margin 0,16,0,0 | `SettingsWindow.cs:117` | 16✓ |
| 卡片内边距 / 卡片内行距 | Padding 16；Spacing 12 ⁶ | `SettingsWindowHost.cs:197,177` | 16✓ / 12✓ |
| 页内卡片间距 | Spacing 12 ⁷ | `SettingsWindowHost.cs:204` | 12✓ |
| 标签列宽 / 标签-提示间距 | 标签 StackPanel Width 176、Spacing 4；字段列起点 x=180 ⁸ | `SettingsWindowHost.cs:232,231,271` | 间距 4✓ |
| 标签-字段间距 | fieldHost Spacing 12 ⁹ | `SettingsWindowHost.cs:256` | 12✓ |
| 行容器竖向 padding | Border Padding 0,4 ¹⁰ | `SettingsWindowHost.cs:277` | 4✓ |
| 底部按钮组 | Spacing 8；Margin 0,16,0,0；按钮 MinWidth 88、Height 32 显式 ¹¹ | `SettingsWindow.cs:166,173,180,142-150` | 8✓；16✓；高度 32✓ |
| 锁定徽标内边距 | Padding 8,4 ¹² | `SettingsWindowHost.cs:355` | 8✓ / 4✓ |
| 下拉框宽度 | 200 ¹³ | `SettingsWindowHost.cs:151,169` | — |

脚注（A 段，2026-12-12 复核）：¹ 原记 Margin 24,18,20,12。² 原记 18,18,12,12。³ 原记 Margin 12,0,12,8。⁴ 原记 Padding 8,10、MinHeight 30、Item Padding 10,0。⁵ 原记间距 10。⁶ 原记 Padding 14,12、Spacing 10。⁷ 原记 Spacing 14。⁸ 原记宽 170、Spacing 3；字段 x=180 一致。⁹ 原记 fieldHost Spacing 8。¹⁰ 原记 Padding 0,2。¹¹ 原记 Margin 0,14,0,0、高度主题默认。¹² 原记 Padding 6,1。¹³ 原记 190。

**B. 数据源弹窗（`ConnectDialog*.cs`）**

| 测点 | 现状值 | file:line | 刻度对照 |
| --- | --- | --- | --- |
| 窗口尺寸 | 996×639，最小 996×639 ¹ | `ConnectDialog.cs:152-155` | — |
| 左栏宽 | 293（RailWidth 45 + ListPanelWidth 248）² | `ConnectDialog.Parity.cs:59,62,64` | — |
| 头部内边距 / 标题-副标题间距 | ~~Padding 18,12；Spacing 2~~（已移除：头部标题并入页内；现行 topRow Margin 16,12,16,8）³ | `ConnectDialog.cs:300` | 16✓ / 12✓ |
| 分页条按钮 | MinHeight 32；Padding 12,0；图标 16；图标-文字 Spacing 8（实测见 §5）⁴ | `PageTabStrip.cs:43,44,34,48` | 高度 32✓；12✓；图标 16✓；8✓ |
| 分页内容外边距 / 页内间距 | Margin 16（四边）；Spacing 12 ⁵ | `ConnectDialog.Form.cs:37,38,56,57` | 16✓；12✓ |
| 分组标题-内容 | Section Spacing 8 | `ConnectDialog.Form.cs:86` | 8✓ |
| 分组内控件间距 | Group Spacing 8 ⁶ | `ConnectDialog.Form.cs:120` | 8✓ |
| 标签-输入框间距 | 标签-字段 LabelRightInset 15 ⁷ | `ConnectDialog.Parity.cs:44`；`ConnectDialog.Form.cs:136-139` | 15 非刻度（截图量测口径） |
| 双列沟槽 | Pair 列 `labelWidth,*,Auto,rightWidth`；沟槽靠 LabelRightInset 15，无显式 12 常量 ⁸ | `ConnectDialog.Form.cs:138`；`ConnectDialog.Parity.cs:44` | — |
| 分隔线 | Height 1；Margin 0,8 ⁹ | `ConnectDialog.Form.cs:104,106` | 8✓ |
| 备注文案 | FontSize 11；Margin 0,4,0,0 | `ConnectDialog.Form.cs:112,115` | 4✓ |
| 底部按钮组 | 面板 / 行 Spacing 8；Padding 16,12；MinWidth 88；Height 28 显式 ¹⁰ | `ConnectDialog.cs:379` | 8✓；16✓ / 12✓；高度 28✓ |
| 测试连接区 | Padding 16,0,16,12；行 Spacing 8；明细面板 Spacing 6；行 Margin 0,2 无对应 ¹¹ | `ConnectDialog.TestConnection.cs:54,46,152` | 16✓ / 12✓；8✓；6 非刻度 |
| 测试结果标签列宽 | 80 | `ConnectDialog.TestConnection.cs:172` | — |
| 左侧操作按钮 | 入口按钮 32、工具按钮 28；Padding 0；间距 4；Margin 8,6,8,6；纯图标无字号 12 ¹² | `ConnectDialog.List.cs:58-65,148-153,84,85` | 高度 32/28✓；间距 4✓；8✓ / 6✓ |
| 列表项内边距 / 项间距 | 行 Margin 24,2,8,2；列表无 Spacing 2；徽标间距 8；单行 name 无副题 ¹³ | `ConnectDialog.List.cs:305,271` | 24✓ / 2✓ / 8✓；8✓ |
| 空状态提示 Margin | 12,16,12,8 ¹⁴ | `ConnectDialog.List.cs:112` | 12✓ / 16✓ / 8✓ |
| 全选 / 全不选按钮 | ~~高 26；Padding 10,0~~（已移除：替代为刷新 / 展开 / 折叠工具按钮，高 28、Padding 6,4、MinWidth 32）¹⁵ | `ConnectDialog.Schemas.cs:149-151,195-197` | 高度 28✓ |
| schema 复选框 | 无显式 MinHeight；FontSize 12（主题继承默认）¹⁶ | `ConnectDialog.Schemas.cs:480-485` | — |
| 浏览按钮 | Height/MinHeight 32；Padding 12,0；输入框右距 8 ¹⁷ | `ConnectDialog.Form.cs:337-342,360` | 高度 32✓；12✓；8✓ |
| 列表 / 表单图标尺寸 | 图标 16；provider 品牌 16 | `ConnectDialog.List.cs:60,150,286`；`ConnectDialog.cs:184` | 图标 16✓ |

脚注（B 段，2026-12-12 复核）：¹ 原记 880×640、最小 760×520。² 原记 264（Grid 列 264,*）。³ 旧头部 Padding 18,12 / Spacing 2 装配已重构，现行头部标题并入页内。⁴ 原记 MinHeight 38。⁵ 原记 Margin 20,16、Spacing 14。⁶ 原记 Group Spacing 10。⁷ 原记 Row Spacing 4。⁸ 原记沟槽 12。⁹ 原记 Margin 0,2。¹⁰ 原记 Padding 18,10、高度主题默认。¹¹ 原记 Padding 18,8、外 Spacing 6、结果行 Spacing 4、行 Margin 0,2。¹² 原记高 26、Padding 10,0、FontSize 12、间距 6、Margin 10,8,10,8。¹³ 原记 Row Margin 10,4,10,4、列表 Spacing 2、徽标间距 6、名称-副题 Spacing 1。¹⁴ 原记 10,18,10,10。¹⁵ 旧全选 / 全不选按钮已移除，工具栏改为刷新 / 展开 / 折叠。¹⁶ 原记 MinHeight 26；现行无显式 MinHeight。¹⁷ 原记 MinHeight 0、Padding 10,4、右距 6。

**C. 新建向导（`NewDataSourceWizard.cs`）**

| 测点 | 现状值 | file:line | 刻度对照 |
| --- | --- | --- | --- |
| 窗口尺寸 | 640×520，最小 480×380 | `NewDataSourceWizard.cs:34-37` | — |
| 头部 Margin / 标题-副标题 | 18,16,18,8；Spacing 2 | `NewDataSourceWizard.cs:108,107` | 18✗ / 16✓ / 8✓；2✗ |
| 列表行 Margin / 行内间距 | 8,6；图标-文字 Spacing 10；图标 16 | `NewDataSourceWizard.cs:91,90,94` | 8✓ / 6✗；10✗；图标 16✓ |
| 底部按钮组 | Margin 18,8,18,14；Spacing 8；继续 MinWidth 96 / 取消 88（实测见 §5） | `NewDataSourceWizard.cs:136,134,126,128` | 18✗ / 8✓ / 14✗；高度主题默认（实测 29.0 DIP） |

**D. 对齐与非刻度间距核查**

> 2026-12-12 复核：非刻度间距族的现行落点逐条见 `docs/p68-baseline-audit.md` §6.1；下表归纳为现行口径，已消除的旧值在该文档 §6.1 标注。

- 标签 / 输入框 / 复选框左对齐 x：
  - 设置窗：标签列 x=0（宽 176），字段列 x=180；复选框整行贴 x=0，复选框文字相对标签左缩进一个复选框 glyph 宽度，**标签与复选框文字左缘不一致**。
  - 弹窗：标签在输入框上方（堆叠），标签与输入框同宽 stretch，无并排标签列；复选框贴内容区左缘。
- **非刻度间距命中**（§4.1 刻度外）：现行落点逐条见 `docs/p68-baseline-audit.md` §6.1。已消除的旧值：标签-提示 Spacing 3、分组间距 10、卡片间距 14、分隔线 Margin 0,2、导航间距 10、列表操作按钮间距 6。仍在命中的非刻度值族：`1 / 2 / 5 / 6 / 10 / 14 / 18`；未见 `7` / `9` 刻度。
- 按钮实测高度（代码显式值；主题默认项改后需回读实测）：
  - 主按钮组：设置窗 / 弹窗 footer 已显式 Height 32 / 28；向导 footer 走主题默认（实测 29.0 DIP，见 §5）。
  - 列表操作按钮：工具按钮 28、入口 32（旧记 26，已纠正）。
  - 分页条 ToggleButton：MinHeight 32（旧记 38，已纠正；实测见 §5）。
  - schema 全选 / 全不选：按钮已移除（旧记 26）。
  - 浏览按钮：Height/MinHeight 32（旧记 MinHeight 0，已纠正）。
  - 新建数据源按钮：嵌入页 MinHeight 26（`DataSourceSettingsPage.cs:38,59`）。
- 图标实测尺寸：`Tokens.IconSize = 16`（`Tokens.cs:27`）；现行存在 14px 站点——嵌入页 provider 品牌图标 `DataSourceSettingsPage.cs:114` 取 14；其余导航 / 列表行 / 品牌 / 分页条 / 向导 picker 均为 16。
- 图标-文字间距现行分布：导航 8、分页条 8、弹窗列表行 8、向导 10、provider 下拉 8；弹窗界面内不再并存 6 / 8 / 10 三值。
- 纯图标按钮：现行纯图标按钮均为正方形、≥28×28（工具按钮 28、入口 32）；后续新增图标按钮须满足正方形 + ≥28×28 点击区。

**E. 待视觉审计复核项**：向导 footer 高度走主题默认（实测 29.0 DIP，与弹窗 footer 显式 28 差 1 DIP，并列登记见 §5）；schema 复选框无显式 MinHeight；嵌入页品牌图标 14px 站点；间距 1/2/5/6/10/14/18 等非刻度值待统一到 4/8/12/16/24。改后按 §4.1 回读实测像素并出 100%/150%/200% 三档 × 浅深两套截图。

## 7. P5 性能与可靠性（待排期）

| 项 | 判定口径 | 状态 |
| --- | --- | --- |
| 大库结构加载 | 5000 表库首次加载 ≤ 8s，滚动不卡顿 | 未开始 |
| 10 万行网格 | 打开 ≤ 3s，滚动 60fps，内存增量 ≤ 200MB | 未开始 |
| 取消/超时 | 语句取消 1s 内生效，超时按设置中断并留结果 | 未开始 |
| 内存占用 | 空闲 ≤ 300MB，10 万行后 ≤ 600MB | 未开始 |
| AOT 产物体积与启动 | win-x64 单文件 ≤ 60MB，冷启动 ≤ 2s | 未开始 |
| 集合与绑定变更线程 | `ObservableCollection` 与绑定属性变更必须在 UI 线程；Debug 下加线程断言——现状仓库尚无该断言（待加），现有跨线程回切见 `EditorGutterStyle.cs:17`、`SchemaTree.DragDrop.cs:152`、`ShellWindow.Status.cs:39,79`；Release 下靠 review | 未开始 |

## 8. P6 交付（待排期）

| 项 | 交付物 | 状态 |
| --- | --- | --- |
| 安装包/单文件 | win-x64 / linux-x64 / osx-arm64 单文件 + 校验和 | 未开始 |
| CLI / MCP 冒烟 | 连接、查询、导出三条命令的可重复脚本 | 未开始 |
| 539 条验收矩阵 | 每条 已实现/不做 + 证据，导出 CSV | 未开始 |
| 文档与发布说明 | README、变更说明、已知限制 | 未开始 |

## 9. 结果网格缺陷（P3 立即修）

隔离 worktree `wt/p3-gridfix`（基线 `origin/main=1dd41c1`），改动范围限 `src/DataSurf.Desktop/Grid/**`、`src/DataSurf.Core/Sql/GridQueryBuilder.cs` 与主题画刷；Shell 仅改网格接线文件。

### 9.1 缺陷与修复

| 缺陷 | 修复口径 | 涉及文件 | 状态 |
| --- | --- | --- | --- |
| 表头排序只在本页重排；无三态循环；多列无优先级序号；NULL 位置各方言不一致 | 三态循环 升序 → 降序 → 不排序；Shift 追加多列，列头挂 1/2/3 序号；ORDER BY 下推服务端；NULL 口径：PG 原生 `NULLS LAST/FIRST`，MySQL/SQLite 用 `(col is null)` 前置表达式，SQL Server 用 `CASE WHEN col IS NULL` 前置；统一升序 NULL 在后、降序 NULL 在前 | `Core/Sql/GridQueryBuilder.cs`；`Desktop/Grid/View/ResultGridView.Rendering.cs`、`ResultGridView.Interaction.cs`；`Schema/Editor/Table/TableDocument.Paging.cs`、`TableDocument.DataPage.cs`；`Shell/Grid/ShellWindow.P3.cs`、`ShellWindow.GridOps.cs`、`ShellWindow.Results.cs` | 已验收 |
| 筛选弹窗为多层 `MenuFlyout`，与 DataGrip 单层浮层不符 | 重写为单层 Border 浮层：条件框、值搜索框、28px 行高复选框列表、底部 全选/清空/取消/应用；工作副本点「应用」才写回取值筛选与列条件，「取消」丢弃 | `Desktop/Grid/Filtering/ResultGridView.Filter.cs` | 已验收 |
| 选中行沿用主题默认蓝，三态不可分，NULL 色/状态色被整行压暗 | 行三态画刷：选中（聚焦）/ 选中（失焦）/ 悬停；背景只写在行根与行背景矩形，不动单元格前景、NULL 色、修改标记色。深色：选中 `#223352`、失焦 `#26303D`、悬停 `#232528`；浅色：选中 `#CCE8FF`、失焦 `#EAF3FF`、悬停 `#F2F6FC` | `Desktop/Shell/Palette.cs`；`Desktop/Grid/ResultGridView.RowState.cs` | 已验收 |

> 2026.3 实拍复核注记（2026-12-07）：
> - 列头排序口径以 §5.4 第 1 条为准：裸单击选列、不改 ORDER BY；旧「三态循环 / Shift 追加多列」表述为改前基线，不代表 2026.3 实测手势。
> - 选中底配色经实拍复核更新为 `#A6D2FF`（浅色）/ `#214283`（深色），见 §5.4 第 3 条；本表旧行三态画刷色值为改前基线，保留备查。
> - 本节三项缺陷修复状态维持「已验收」；新发现的待修项（菜单子菜单内容、Diagnostics 分类、主题族命名）见 §5.4 第 2 / 6 / 7 条与 §5.5。菜单条目集与多列序号已在 2026-12-08 实拍后收口（#119 / #120 / #125）。

### 9.2 对比度（WCAG 2.1，正文 ≥4.5:1）

| 主题 | 行状态 | 背景 | 正文前景 | 对比度 |
| --- | --- | --- | --- | --- |
| 深色 | 选中（聚焦） | `#223352` | `#C5C8CE` | 7.53:1 |
| 深色 | 选中（聚焦）· 强文本 | `#223352` | `#DFE1E5` | 9.64:1 |
| 深色 | 选中（聚焦）· NULL 灰 | `#223352` | `#9A9EA6` | 4.70:1 |
| 深色 | 选中（失焦） | `#26303D` | `#C5C8CE` | 7.97:1 |
| 深色 | 悬停 | `#232528` | `#C5C8CE` | 9.17:1 |
| 浅色 | 选中（聚焦） | `#CCE8FF` | `#2B2F36` | 10.59:1 |
| 浅色 | 选中（聚焦）· 强文本 | `#CCE8FF` | `#16191D` | 13.90:1 |
| 浅色 | 选中（聚焦）· NULL 灰 | `#CCE8FF` | `#5F6672` | 4.56:1 |
| 浅色 | 选中（失焦） | `#EAF3FF` | `#2B2F36` | 12.01:1 |
| 浅色 | 悬停 | `#F2F6FC` | `#2B2F36` | 12.39:1 |

### 9.3 间距实测（96dpi，刻度 4 / 8 / 12 / 16 / 24）

| 测点 | 实测值 | 位置 |
| --- | --- | --- |
| 浮层外边距（Border Padding） | 12 | `ResultGridView.Filter.cs` 面板 |
| 标题 → 条件框 | 8 | 面板 StackPanel Spacing 8 |
| 条件框 → 搜索框 | 8 | 同上 |
| 搜索框 → 列表 | 8 | 同上 |
| 列表 → 底部按钮 | 8 | 同上 |
| 同组按钮之间 | 8 | 底部 footer Spacing 8 |
| 列表项行高 | 28 | 复选框行 Height 28 |
| 条件 / 搜索框高 | 28 | TextBox Height 28 |
| 底部按钮高 / 最小宽 | 28 / 72 | 全选/清空/取消/应用；最小宽 72 已在 `ButtonStyles` 基文本按钮样式落地，复测外框 72 px（接线前短文本按钮实测 45 px）；自定义/覆写按钮另设 88/96，见 `docs/evidence-button-minwidth.md` §1 |
| 表头高 / 数据行高 | 32 / 28 | `ResultGridView.cs` |
| 表头 → 首行 | 1px 网格线（Border `#2F3136`） | `GridLinesVisibility.All` |
| 箭头 ↔ 列名 / 序号 ↔ 箭头 | 4 / 4 | `ResultGridView.Rendering.cs` 指示槽与指示面板 |
| 漏斗 / 排序热区 | 28×28 正方形 | 表头纯图标按钮 |
| 漏斗图标 | 12×12 FluentIcon（`Filter` 填充变体） | `ResultGridView.Rendering.cs` `ApplyFunnelVisual` |

本轮清理的非刻度值：类型标记右距 2→4；指示槽左距 2→4；序号-箭头间距 2→4；空列表纵向边距 10→12。

### 9.4 截图与未达标项

- 截图目录 `artifacts/ui-gridfix/`：网格与浮层各 100 / 125 / 150 / 200% × 浅色 / 深色；浮层边距标注图 `filter-dark-100-annotated.png`。
- 未达标 / 待办：
  - DataGrip 同位叠对比图：执行环境未安装 DataGrip，无参考截图可叠，待主桌面采集 DataGrip 同位置画面后补叠。
  - 按钮悬停 / 按下 / 禁用三态已在文本按钮链接 `Palette` 画刷并像素复核（悬停 `#232528`、按下 `#26303D`、禁用前景 `#9A9EA6`，差 0，见 `docs/evidence-button-tristate.md`）；常态 / 按下 / 禁用色带历史实测见 `docs/evidence-button-minwidth.md`。选中态仍未接线或出静态截图，浅色三态未重复采样。
- 待修（2026.3 实拍对照）：列头右键菜单条目集未对齐（实拍 7 项 vs repo 17 项，多出 10 项来源为推测待裁、「管理列」仍置灰），见 §5.4 第 2 条；设置树多出独立 Diagnostics 分类，见 §5.4 第 6 条；主题选项未做 Islands 族命名对照，见 §5.4 第 7 条。

> **待回改（缩放 90 档，另一 PR 进行中）**：当前代码 `UiScale.Levels = [100,125,150,200]`、`MinPercent=100`，90 被钳到 100；产品侧拟补 90 档（90 仍钳到 100）。该代码 PR 合入后，本节档位矩阵与 §4.1「四档」表述需按新 Levels 回改；本 PR 不改动档位结论。口径冲突见 `artifacts/evidence-debt-41/debt.md` C1、`artifacts/zoom-34/measurements.txt`。
>
> **2026-12-11 对账收口（口径已变更）**：上述旧前提已不成立。该 PR 已合入为 #233（merge `8249554`，`feat(ui): 缩放档位纳入 90% 档并放行 0.9 系数`）；源码 `UiScale.cs:16,25,30` 为 `MinPercent=90`、`Levels=[90,100,125,150,200]`、90→0.9 系数。§4.1（`:86`）与 §5.5（`:363`）已按五档回改；本块「90 钳到 100」描述作废，仅留作历史。对账明细见 `docs/backlog-reconcile.md` §二。
- 明细报告：`artifacts/gridfix/gridfix-report.md`。

## 10. 文档 ↔ 实拍冲突裁决规则（2026-12-07 增补）

本节约束「官方文档」与「本机实拍」两类证据冲突时的取舍口径，配合 `datagrip-doc-feature-matrix.md` 与 `datagrip-doc-deltas.md` 使用。

### 10.1 证据归属

| 证据类别 | 裁决基准 | 覆盖内容 |
| --- | --- | --- |
| 像素 / 颜色 / 间距 / 控件尺寸 | 以本机实拍为准 | 控件宽高、行距、边距、图标尺寸、配色值、字号、对齐刻度；实测刻度先记入 §9 对照表，再落代码 |
| 交互语义 / 快捷键 / 设置项归属 / 默认值 | 以官方文档 2026.3 为准 | 触发手势与命中区域、菜单层级、动作归属、快捷键绑定、设置树位置、选项默认值 |

### 10.2 冲突挂起，不许默默选边

- 两类证据冲突时，记一条「实拍与文档不一致」，字段：截图文件名、文档链接（2026.3 版本化 URL）、双方口径摘要、涉及功能点、挂起原因。
- 挂起项等裁定后再改代码；禁止在未记录冲突的情况下，单方面按实拍或按文档改一边。
- 已挂起条目在 `datagrip-doc-deltas.md` 标注「待开窗复核 / 待静态复核」，并在本节 §10.4 清单登记。

### 10.3 取证纪律

- 取证源仅限 `jetbrains.com/help/datagrip` 与 `jetbrains.com.cn/help/datagrip`；优先 `/2026.3/` 版本化 URL。
- 一律从目录页 `getting-started.html` 逐层进入，禁止猜 URL；目录有条目但页面取不到的，记「目录有条目、页面取不到 + 抓取日期」。
- 文档原文关键段落入档 `artifacts/datagrip-docs/<topic>.md`，英文原词不翻译；矩阵「文档原文要点」列保留原词。
- 版本化页取不到时用版本无关页，并在矩阵行内标注抓取日期。

### 10.4 首轮挂起清单

| 编号 | 功能点 | 冲突类型 | 截图文件名 | 文档链接 | 状态 |
| --- | --- | --- | --- | --- | --- |
| D1 | 排序触发点（图标热区 vs Alt+列头） | 交互语义 | 待第三阶段开窗补截图 | `https://www.jetbrains.com/help/datagrip/2026.3/tables-sort.html` | 待开窗复核 |
| D10 | 本地筛选默认启用 | 默认值口径 | 待静态核对 | `https://www.jetbrains.com/help/datagrip/2026.3/settings-tools-database-data-views.html` | 待静态复核 |
