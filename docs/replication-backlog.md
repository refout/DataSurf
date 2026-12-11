# DataSurf 复刻总清单

最后核账回填：2026-12-09（main `8424a3be`）。**全文手工维护**：条目、批次、统计均按代码与产物实测逐条回填，不设脚本生成段，条目增减直接改正文。

**生成器已停用（2026-12-11，P3-1）**：`tools/gen-replication-backlog.ps1` 不再修复、禁止执行，文件仅作历史追溯保留。停用原因：①依赖的缺口计划已归档至 `docs/archive/datagrip-gap-plan.md`，脚本仍按旧根目录名读取，源文件缺失；②现行覆盖台账明细为四列格式（`| id | 部分：描述 | 证据 | — |`），脚本三列状态正则匹配不到行，且部分 / 未实现均为 0；③脚本整份覆写 §1–§6 旧版「待派」骨架，一旦执行会冲掉现行章节。剩余工作总表见 `docs/remaining-work.md`。

## 1. 口径

- 每条最终只能是 **已实现（带证据）** 或 **不做（带理由 + 证据）**，不允许「部分 / 未实现 / 待定」长期挂账。
- 证据四样：单测/集成结果、真实库（PG / MySQL / SQL Server / SQLite，Redis 按需）输出、界面点击路径、截图（前/后/异常；弹窗另加浅色/深色、100%/150%/200%）。
- 批次一律短分支 + PR，合并前过 build / test / format / AOT 四道门禁；并发 5，完成一个补一个。
- 每条证据落 `artifacts/<batch>/`，文件名写清场景；本表「证据」列填绝对路径或 PR 号。

## 1.1 支持范围（2026-12-08 锁定）

- **已支持、进当前验收范围**：PostgreSQL、MySQL、SQL Server、SQLite、Redis。
- **后续实现**：Oracle、DB2、Snowflake、H2 等其它方言。一律按「后续实现」处理，**不参与当前未完成计数**，也不再当作缺口统计；哪天真做某个方言，再单独立批次、单列验收。
- 影响面：`docs/datagrip-coverage.md` 的「不做（边界）」里含未支持方言，属于故意排除，不是欠账。

## 2. 台账剩余（0 条，2026-12-07 B13 收口）

2026-12-07 之前记录剩余 45 部分 + 73 未实现；经 B2/B6/B7/B8/B9-B12 分批回填、B13 复核回填 21 条后，**数据库核心域已无「部分 / 未实现」**（复算见下文与 `datagrip-coverage.md` 附录 A：已实现 501 / 部分 0 / 未实现 0）。

> 回填条数口径（2026-12-11 复核，P3-5 收口）：归档 `docs/archive/datagrip-gap-plan.md` §1/§2 分项可复算合计 **69 条** = B2 22 + B6 17 + B7 8 + B8 13 + B9 2 + B10 4 + B11 1 + B12 2；B13 复核回填 **21 条**另计（逐条见 `artifacts/b13/ids-b13.txt` 与 `artifacts/b13/b13-report.md`）。本文旧记「B2/B6-B12 回填 97 条」在归档清单、B13 报告与覆盖台账中均无分项依据，与 69 相差 28 条，查无对账来源，已按 69 剔除 97 这一无依据数字；旧记录 45 部分 + 73 未实现与 69 + 21 之间的 28 条差额同样未留凭据，不在本批反推。

复算（`%TEMP%\ds-coverage\recompute-coverage.ps1`）：

- 已实现 501 / 部分 0 / 未实现 0 / 不做（边界）2365（合计 2866）
- 数据库域覆盖率 **88.9%**；全量参考覆盖率 17.5%（501 / 2866 = 17.48%，取 17.5%）

逐条明细见 `docs/datagrip-coverage.md` 附录 A；本批闭合记录见 PR #22 描述与 `artifacts/b13/b13-report.md`。

## 3. 重做与缺陷（优先于新功能）

| 批次 | 范围 | 验收要点 | 负责人 | 状态 | 证据 |
| --- | --- | --- | --- | --- | --- |
| GRID-SORT / FILTER / SELECT | 结果网格三缺陷：表头三态排序 + 服务端 ORDER BY + Shift 多列 + 方言 NULL 排序；筛选浮层改单层；选中行三态配色 | 四库 `RULE=PASS`；间距实测；对比度 ≥4.5:1 | 网格 worker | 已合并 | PR #23，`artifacts/gridfix/`、`artifacts/ui-gridfix/`（16 张 + 标注图） |
| P4-1 | 设置页完整重做（7 分类树 + 右栏表单 + Apply/OK/Cancel + 持久化 + 搜索定位 + 改动标记） | 与 DataGrip 同位置对比；边距标注；100/150/200% × 浅深 | 设置 worker | 已合并 | PR #20，`artifacts/ui-settings/`（24 张 + 点击路径 + 像素表） |
| P4-2 | 数据源管理弹窗完整重做（5 分页 + 驱动只读名称版本 + Test Connection 成功/失败） | 分页不跳位；左对齐基线齐；四库真连 | 设置 worker | 已合并 | PR #27，`artifacts/ui-datasource/`（34 张 + `click-paths.md` + `db-probe.md`） |

## 4. 能力域批次

| 批次 | 范围 | 验收要点 | 负责人 | 状态 | 证据 |
| --- | --- | --- | --- | --- | --- |
| CONSOLE-ADV | 控制台高级：执行计划跨方言解析、参数化查询、事务控制、查询历史、SQL 格式化与重构 | 四库真实计划 JSON/SHOWPLAN 解析节点；事务提交/回滚真落库读回 | 控制台 worker | 已合并 | PR #25，`artifacts/ui-console/`（2 张 + `plans/` 四库原文 + 报告） |
| STRUCT-TOOLS | 结构工具：完整 DDL、对象依赖、Schema 比较与同步、迁移脚本、ER 图缩放导出、对象搜索、批量计划 | DDL 副本执行回查；比较 diff 归零；ER 三档缩放 | 结构 worker | 已合并 | PR #28，`artifacts/struct/`（四库日志 + 迁移脚本）、`artifacts/ui-struct/`（16 张） |
| DSRC-SEC | 数据源安全：SSH 隧道、SSL 档位、代理、凭据分离与 DPAPI 保护、超时与取消 | 三库真连 + 错密码原文；凭据文件无明文；超时归因 | 连接 worker | 已合并 | PR #31，`artifacts/dsrc-sec/`（报告 + 探针证据） |
| I18N | 中英资源底座 + 接线三批：菜单/工具窗/弹窗/设置框架/Workspace 面板/键位帮助 | 键集对齐、无中文残留、伪本地化截断归零（冻结区除外） | i18n worker | 已合并 | PR #17 / #26 / #32（817/817 对齐），`artifacts/ui-i18n*/`（6 + 4 + 9 张） |
| ARC-0 / ARC-1 | 架构守卫测试落地；`Desktop/Grid` 拆为 7 子目录（58→60 文件，零行为变化） | 目录 ≤20 .cs、依赖方向、文件 ≤1000 行；测试数不减 | 架构 worker | 已合并 | PR #21、#30；`tests/DataSurf.Architecture.Tests/` |
| ARC-2 | `Desktop/Schema`（87 文件）按功能域拆分为 10 子目录 | 同上；白名单移出 Schema | 结构 worker | 已合并 | PR #33 |
| MEM-SAFE / GRID-PERF | 内存 20 轮不单调上涨 + 关闭释放断言；网格滚动帧率与虚拟化验证、导出流式、LOB 分块、事件解绑 | 20 轮 `released=1`、`aliveDocs/Grids/Results=0`；fps 实测与前后对比 | 网格 worker | 已合并 | PR #24（内存）、PR #35（网格性能，fps P50 366/407），`artifacts/mem-safety/`、`artifacts/ui-memory/`、`artifacts/grid-perf/` |
| PERF-DELIVERY | 10 万行数据侧测量、冷启动、连接复用、单文件打包 | 首屏 ≤1200ms、排序/过滤 ≤100ms；包 ≤100MB | 性能 worker | 已合并 | PR #29，`artifacts/perf/`、`docs/perf-baseline.md` |
| EDITOR-ADV | SQL 编辑器增强：补全（表/列/别名/CTE）、括号匹配、折叠、多光标、正则查找替换、实时校验、Snippet | 单测 + 真实点界面截图 | 编辑器 worker | 已合并（多光标记不做：AvaloniaEdit 12 无 API） | PR #34 |
| KEYMAP-HELP | 快捷键帮助窗 + 菜单瞬时反馈 + 筛选摘要格式化串 + 伪本地化矩阵补拍 | 帮助条目与真实绑定一致；无中文残留 | i18n worker | 已合并 | PR #36，`artifacts/ui-keymap-help/`（20 张） |
| DATAEDIT-ADV | 数据编辑高级：值编辑器、批量修改、转置、聚合、库间复制表数据 | 四库真改真读回；转置/聚合结果截图 | 数据编辑 worker | 已合并 | PR #38、#40，`artifacts/dataedit-adv/` |
| SETTINGS-FULL | 设置项全覆盖（主题/编辑器行为/网格行为/语言）+ 键位冲突替代键 + 即刻生效口径 | 改一项即生效或明示重启；重开持久化 | 设置 worker | 已合并 | PR #39，`artifacts/settings-full/` |
| VISUAL-AUDIT | 边距（4/8/12/16/24）、16px 图标五态、28/32px 按钮、100/125/150/200% 缩放、浅深主题、空态/错误态；含 27 条交互态取证（菜单展开、图标五态、hover、圆角阴影） | 实测像素表进 docs/ui-parity-plan.md §5；错位/模糊/裁切即退回 | 随各批 | 未销账：§5 成表缺失，27 条 PASS 13 / FAIL 5 / 未验证 9（2026-12-09 核） | `artifacts/ui-settings/pixel-measurements.md`、`artifacts/ui-datasource/pixel-measurements.md`、`artifacts/parity-diff/pixel-diff.md`；缺口项见 `docs/remaining-work.md` P2-1~P2-7 |
| ARC-3 | `Desktop/Shell`（81）拆 8 子目录（Chrome/Editor/SelfChecks/Settings/Navigation/Windows/Documents/Grid） | 纯搬移 101 rename、`split_partials=0`、无悬空 using；白名单移出 Shell | 结构 worker | 已合并 | PR #37，`artifacts/arc3/arc3-report.md` |
| ARC-4 | `Desktop/Workspace`（35）、`Desktop/Connections`（32）、`Core/Schema`（23）拆分 | 同上；白名单三条全删，不调大上限 | 结构 worker | 已完成（2026-12-09 核） | 顶层 `.cs`：Workspace 4 / Connections 0 / Core/Schema 0（阈值 20 未动，`tests/DataSurf.Architecture.Tests/DirectorySizeGuardTests.cs:11`）；ARC-4 三条已移出 `dirs-allowed-over-limit.txt`（余 3 条属 SELFCHECK-2）；无悬空 using |
| THEME-EDIT | 窗口材质三态 + 编辑器行为消费侧 + 语言热刷新 | 材质回退矩阵、逐项改前改后截图、切换同帧截图 | i18n worker | 未销账：代码与 60 张产物在 main，自检仅 7 条底板断言（2026-12-09 核） | `artifacts/theme-edit/`（58 PNG + 脚本 + 报告）；`Shell/Chrome/MaterialSupport.cs`、`ShellWindow.Material.cs`、`SelfChecks/Shell/ThemeEditSelfCheck.cs`；缺口见 `docs/remaining-work.md` P2-9/P2-10 |
| SMOKE2-FIX | 四库 UI 冒烟 5 缺陷：探针 schema 预置、SQLite 表数据页重载不回收行 | 四库 `SMOKE2 … fail=0`；`run-regression.ps1` 四步整链串行复核一次 | 网格 worker | 已合并 | PR #46（四库 `total=35 pass=35 fail=0`、68 张截图）；2026-12-09 整链复核 `ALL GREEN` 见 §9，`artifacts/ui-smoke2/smoke2-report.md`、`artifacts/ui-smoke2/20261209-1151/` |
| CONSOLE-FINISH | 计划树面板、结果对比三色三图标、历史清空/重跑、`select *` 展开、代价着色图例、重构 diff 预览 | 四库计划树节点数；对比度 ≥4.5:1；六项自检全 1 | 结构 worker | 未销账：功能 6/6 在 main，取证 0/33 入库（2026-12-09 核） | 代码 `Core/Console/PlanTreeParser.cs`、`Grid/Export/DiffColors.cs`、`Core/Console/SqlRefactor.cs`、`Core/Console/RefactorPreview.cs`；自检 `ConsoleFinishSelfCheck.cs`；对比度离线复算 5.127 ≥ 4.5；`artifacts/ui-console-finish/` 仅存 `console-finish-evidence.md`，33 张截图与 `plan-parse.log` 未入库（见 `docs/remaining-work.md` P2-8） |
| DGREF | DataGrip 2026.3 活基准参考图补拍（23 场景） | 需主桌面控制权限 | 主 agent/用户 | 受阻 | `artifacts/datagrip-ref/capture-checklist.md` |

## 5. 派发队列

1. 已合并：#2–#46。
2. 在跑：CORE-EDGE（`wt/core-edge`，控制台探针）；CONSOLE-FINISH 收尾 rebase。
3. 每批交付必须含：单测、真实库输出、界面点击路径、截图；不做项写理由与证据。
4. 合并前 build / test / format 三绿，UI 冒烟 fail>0 不合。
5. 合并一律 squash；BEHIND 先 `gh pr update-branch --rebase`，冲突在本地 worktree 手工 rebase 后 `push --force-with-lease`。
6. 受阻：DGREF 23 场景参考图需主桌面控制权限（`artifacts/datagrip-ref/capture-checklist.md`）；PARITY-DIFF 38 格渲染实测、SMOKE2 四库桌面复跑同样需桌面空闲。

### 5.1 D 系列差异 backlog（`docs/datagrip-doc-deltas.md` 二次取证，2026-12-07）

来源为官方文档 2026.3 两篇原文（`tables-sort.html`、`settings-tools-database-data-views.html`）与 DataGrip 右键列头实拍；逐条判定见 `docs/datagrip-doc-deltas.md` 第四节。

| 编号 | 范围 | 落点 | 状态 |
| --- | --- | --- | --- |
| D19 | 排序标记四态：未排序上下双箭头 / 升 / 降 / 带级别；2026-12-08 实拍改口径——单键只画箭头、无数字，键数 ≥ 2 才 `∧ 1` / `∧ 2`，数字紧贴箭头右侧、同字号 | `ResultGridView.Rendering.cs` + `Core/Results/GridParity/SortOrderList.cs` | 已合并 #102；编号规则改 #119 |
| D20 | 列头拆两热区：列名区选列、图标区裸点排序、Alt+点图标叠加 | `ResultGridView.HeaderGesture.cs`、`Core/Results/GridParity/HeaderGesture.cs` | 已合并 #102 |
| D21 | ORDER BY 条内联输入（不写 `ORDER BY` 关键字）+ Enter 生效 + 清除；叠加排序用逗号分隔列名 | 结果视图 ORDER BY 条 | 已合并 #106；#155 接 WHERE 条补全；#257 落地结果网格本地筛选框补全（P2-11）；条件对话框值框列名补全落地（`GridCriteriaDialog.cs`，复用 `FilterCompletionBox`，5 条无头断言）；D21 二期全局谓词「列 运算符 值」+ AND/OR；三期条件对话框接谓词引擎与值样本前 20（6 条断言）；剩余会话历史、对话框 AND/OR 多条件拼接与列名下拉 |
| D22 | `Alt+↓` 打开筛选历史；容量取设置项「筛选历史大小」（默认 10）；2026-12-08 实拍：单条即完整条件串、无表头无图标、空态「没有数据」 | 筛选浮层 + `UiSettings` | 已合并 #106；浮层形态 #118 |
| D23 | 分页位置四选（网格底部 / 左下角 / 右下角浮动 / 数据编辑器工具栏）；每页预设 1 / 4 / 10 / 100 / 500 / 1,000 / All / Custom…；底部 `Change Default: 500`；2026-12-08 实拍显示串为 `网格底部(浮动)`（slug `gridBottom`），右下角常显 `N 行 ▾ ⋮` 药丸；分页动作按官方键补齐（开关 / 首末上下 / Reload / 改页大小） | 分页线 + `UiSettings` + `Grid/Paging/GridPagingBar.cs` | 已合并 #107（默认每页 100→500）、#121 显示串、#123 药丸、#128 分页动作 |
| D24 | 布尔「文本」模式真值白点区分 `true` / `false`；编辑期 Space 切换与 `f`/`t`/`d`/`n` 作弊键；`g`/`c` 按生成列状态生效 | 网格编辑器线 + `Core/Editing/ColumnEditPolicy` | 已合并 #105；g/c 建模已合并 #115 |
| D25 | 设置页三组：数据排序（通过 ORDER BY 排序 / 按数字主键排序表 升·降 / 添加列到排序中 Alt+点击）、数据修改（立即提交更改 ☐ / JOIN 编辑 ☑ / DML 预览 ☑）、自定义日期时间格式（7 类 + 日期模式链接，带时区用 Java `Z` 无冒号偏移）；时区输入默认空 | `Shell/Settings/Pages/` + `UiSettings` + `Core/Values/TemporalDisplay.cs` | 已合并 #108；timetz / 时区两类 #114；`Z` 口径 #117；默认值 #121 |
| D27 | 列头菜单：2026-12-08 实拍 **15 条 + 2 分组标题**，五项（使列适应窗口 / 重置列宽 / 清除排序 / 设置本地筛选器 / 设置高亮显示语言）由推测转实拍确认；Alt+单击=添加升序、Alt+双击=降序；菜单已按实名重建，`PivotValues` 官方资源查无已移除；「管理列…」已接通 | `Core/Results/GridParity/ColumnHeaderMenu.cs` + `ResultGridView.HeaderMenu.cs` | 已合并 #113 / #120 / #125；「更改显示类型 ▸」子菜单与本地筛选器变体在 D27 分支接通（二进制 十六进制/Base64、UUID 标准/无连字符/大写；筛选变体 等于/包含/自定义） |

D26（自定义数字格式默认值 `.` / 空 / `Infinity` / `NaN`）与实拍一致，不改，仅留档。

### 5.2 已决定不做（不排期）

| 项 | 决定 | 依据 |
| --- | --- | --- |
| 从 DataGrip / 其他 IDE 导入配置（设置、键位、配色、数据源） | 不做 | 用户 2026-12-08 拍板；台账 `ImportSettings` 记「不做（边界）」（`docs/datagrip-coverage.md:2250`），矩阵状态 `N/A（用户决定不做）` |

### 5.3 发布阻塞

| 项 | 状态 | 说明 |
| --- | --- | --- |
| Windows 代码签名 | 阻塞项（待采购证书） | 证书类型、签名对象、时间戳、CI 接入位见 `docs/release-checklist.md`“Windows 签名”；未签名前不分发 Windows 产物 |


## 6. 统计

- 支持范围：PostgreSQL / MySQL / SQL Server / SQLite / Redis 五库；Oracle / DB2 / Snowflake / H2 等按「后续实现」排除，不计入未完成
- 台账部分：0 条
- 台账未实现：0 条
- 台账已实现：501 条 / 不做（边界）2365 条 = 2866 行
- 数据库核心域：479 / 539 = 88.9%；全量 17.5%
- 界面批次进行中：**0 条**（2026-12-09 核账结论）—— ARC-4 已完成销账；D21 网格筛选框补全（#257）与条件对话框值框补全（本批）已落地，剩表达式语法 / AND-OR 组合 / 会话历史 / 值样本候选；VISUAL-AUDIT、CONSOLE-FINISH、THEME-EDIT 功能代码均在 main，欠的是验收证据与断言，逐项拆入 `docs/remaining-work.md` P2 段；SMOKE2-FIX 已收口（#46 + 2026-12-09 整链复核，见 §9）
- 已合并 PR：#2–#99（#66 并入 #76 后关闭；#51–#62、#63–#99 逐条见 `gh pr list --state merged`）；2026-12-08 追加 #112–#135
- 测试基线：1239（Arch 12 / Contract 50 / Core 671 / MySql 25 / SqlServer 22 / Sql.Structure 62 / Ui 266 / Headless 131），main `ed661788` 本机实测 0 失败、build 0 错（180 条 CS1591 既有告警）、format exit 0，整链明细见 §9

## 7. 桌面占用中断（2026-12-07，用户要用桌面）

用户要求立刻停掉一切开窗口的任务，只保留 build / 非 UI 单测 / format / git / PR。以下为各 worktree 的续做点，**不要 reset、不要丢弃未提交改动**：

| worktree | 分支 / HEAD | 状态 | 续做点 |
| --- | --- | --- | --- |
| `C:\ds-wt-console-finish` | `wt/console-finish` | 已合并（#41 / #50） | 无 |
| `C:\ds-wt-smoke2` | `wt/smoke2` | 已合并（#46 / #51），四库 `total=35 pass=35 fail=0`、68 张截图 | 无；2026-12-09 已补四步整链串行复核（`ALL GREEN`，见 §9） |
| `C:\ds-wt-theme-edit` | `wt/theme-edit` | 已合并（#43 / #48 / #53），28/28 PASS、58 张库内 PNG | 无；作用是范围 7 条断言全 PASS |
| `C:\ds-wt-parity` | `wt/parity` | 已合并（#45 / #52），34 阈值 PASS 7 / FAIL 0 / N/A 27 | 27 条交互态已由 #90 落自检钩子并逐条判定（2026-12-09 核）：PASS 13 / FAIL 5 / 未验证 9；FAIL 五条（#1/#2/#3/#9/#10）待修，未验证九条挂人工开窗（`docs/remaining-work.md` P1-3/P1-4、P2-3） |
| `C:\ds-wt-aot` | `wt/core-edge` | #47 / #49 已合并；**UI 16 条取证本轮被打断** | 续做：`capture-ui-matrix.ps1 -Case lob|binary|concurrency|error|nullvis` 逐 Case 跑，已跑部分按实填，其余标 `待补拍（桌面暂停）` |
| 主工作区 | `main` / 本地 `a05e48d`（含 DGREF 42 张） | origin/main `40c4c04`；推送时 GitHub 502，待重试 | DGREF 42 张参考图已入库待推 |

**桌面暂停（2026-12-07 第二轮）**：用户要用电脑，全部 UI/桌面任务已停；`DataSurf` / `testhost` / `vstest` / `MSBuild` / `VBCSCompiler` / `dotnet` 进程均清至 0。恢复条件：用户确认桌面可用后再按 PARITY 交互态 → CORE-EDGE 16 条 → DGREF 23 场景顺序推进。

**本轮已合并**：#43 窗口材质四档（767 测试）、#45 PARITY-DIFF（7 条样式常量）、#46 SMOKE2-FIX（四库 `total=35 pass=35 fail=0`、空 schema 退化、探针会话守卫）、#47 CORE-EDGE（115 格：92 PASS / 11 LIMIT / 12 SKIP / 0 FAIL，修 CSV NULL 占位与 MSSQL 156 语法错映射）、#48 THEME SHOT-PREP（21 场景脚本、28 行四档×快照矩阵、7 条作用范围断言）、#49 CORE-EDGE UI 清单（16 条 + 采集脚本）、#50 CONSOLE 取证（MySQL JSON 回落 6 节点、SQLite 节点名取 detail、星号展开自检兜底）。测试基线 767 → 787。

**桌面取证已完成**：控制台四库计划树面板节点数 = 解析值（PG 5 / MySQL 6 / MSSQL 2 / SQLite 4 = 17），`CONSOLEFIN plan_tree=17 compare_contrast=5.13 history_clear=1 rerun=1 star_expand=1 cost_legend=1 refactor_diff=1 checked=22`；截图 `artifacts/ui-console-finish/plan-*-light-100.png` + `selfcheck/` 5 张。

**UI 队列剩余（串行单窗口）**：以 `docs/remaining-work.md` P1/P2 两段为准。原队列里的 PARITY 34 阈值与 THEME 18 行已于 #90/#48 落钩子，剩余为 FAIL 五条修复、9 条人工开窗复核、125% 档与深色高缩放档补拍、CONSOLE-FINISH 截图重出、DGREF 23 场景（主会话接手）。


## 8. Arch 测试主机崩溃（2026-12-07 排查并修复）

### 现象

本机 `dotnet test tests/DataSurf.Architecture.Tests` 时，`NamingGuardTests`、`DirectorySizeGuardTests`、`FileSizeGuardTests` 三个守卫通过后，testhost 长时间无响应并被测试运行器中止，`DependencyDirectionTests` 的 4 个用例（并发运行的还有 `SelfCheckIsolationTests.Desktop_生产层_不得引用_自检程序集`）未跑完；`dotnet test` 退出码 1（testhost 被上报为异常退出）。同一套 Arch 测试在 CI（ubuntu-24.04，内存充足）上为绿，仅在本机紧张内存 + 多任务并发争用下复现。

### 复现命令

```
dotnet test tests/DataSurf.Architecture.Tests/DataSurf.Architecture.Tests.csproj -c Debug --blame-crash --blame-crash-dump-type mini --blame-hang-timeout 5m
```

### 根因证据（异常码 / 关键帧）

- 崩溃类型判定：**不是** AccessViolation（0xC0000005）、**不是** StackOverflow（0xC00000FD）、**不是**进程内 OOM。
  - `--blame-crash` 未产出崩溃转储；留存的是 `--blame-hang-timeout` 触发的 hangdump；Application 日志无 1000/1001 应用错误与 .NET Runtime 1026 致命异常记录。
  - hangdump 托管堆仅约 13.5 MB，堆上无已抛出的业务异常对象（OOM/StackOverflow/ExecutionEngine 各 1 个为运行时缓存的异常单例，非实例化抛出）。
- 两份独立 hangdump 的托管栈关键帧一致，两个测试线程均停在：
  - `DataSurf.Architecture.Tests.RepositoryModel.ReadUsings(ProjectInfo)`
  - `System.Text.RegularExpressions.Regex.Match(System.String)`
  - `DynamicClass.Regex*_Scan(RegexRunner, ReadOnlySpan<Char>)` / `Regex*_TryMatchAtCurrentPosition(...)`
- 已排除的方向：Arch 测试程序集不反射加载、不 `Assembly.Load`、不用 `MetadataLoadContext`，testhost 输出目录不含任何产品程序集，不存在 testhost 与 Desktop/Avalonia 静态初始化冲突；源码扫描范围 613 个 .cs、约 10.1 万行。
- 直接诱因：`ReadUsings` 对**每一行源码**都 `new Regex(..., Compiled)`（逐行编译正则，基准实测单次编译约为共享实例 Match 的 13 倍），且每个守卫用例都重新读一遍全量源码；扫描在本机紧张内存、多进程并发下被拉长为挂起，宿主长时间无响应后被运行器中止，对外表现为「测试主机崩溃 / 意外退出」。

### 修复

仅改动 `tests/DataSurf.Architecture.Tests/`，未动产品代码，未加大超时、未跳过任何用例：

1. 正则提升为静态共享 `Regex` 实例，整仓只编译一次，不再逐行构造。
2. using 清单在 `LoadProjects` 阶段一次性提取并缓存进 `ProjectInfo.Usings`，各守卫用例复用缓存结果，不再重复读盘、重复跑正则。
3. 新增程序集级 `[assembly: CollectionBehavior(DisableTestParallelization = true)]`，Arch 守卫串行执行，避免多个用例线程并发扫同一棵源码树、放大本机 CPU/内存争用。

### 验证方式

- 修复后本机 Arch 测试：**11/11 通过，总耗时约 9.6 s，退出码 0**（修复前在 3 个守卫通过后中止）。
- 全量 `dotnet test DataSurf.slnx -c Debug --no-build`：**867 通过、0 失败、0 跳过**（Arch 11 / Core 489 / Ui 229 / Contract 37 / Sql.Structure 62 / MySql 17 / SqlServer 15 / Ui.Headless 7）。
- `dotnet build DataSurf.slnx -c Debug`：0 错误；现存 380 条 CS1591 为 Abstractions/Core 既有文档注释告警（基线既有，Core 已降级为非错误），本次改动的 Arch 测试项目 0 告警。
- `dotnet format DataSurf.slnx --verify-no-changes`：干净，退出码 0。

### 后续预防

- Arch 守卫保持纯静态扫描（读 csproj 与源码文本），不得反射加载或 `Assembly.Load` 被测程序集。
- 后续新增 Arch 守卫如需解析源码，复用 `RepositoryModel` 已缓存的 `Usings`/`SourceFiles`，不要各自读盘或各自构造正则。
- CI 在 Linux 充足内存环境串行/并行均可通过；本机保留串行兜底，避免紧张内存下并发扫树再次挂起。

## 9. 合并前四步整链复核（2026-12-09，SMOKE2-FIX 收尾）

### 执行口径

- 代码：main 头 `ed661788`；临时 worktree `C:\ds-wt-regress`（分支 `chore/regression-chain-20261209`），桌面无残留 `DataSurf` / `testhost` 进程后执行。
- 命令：`pwsh tools/run-regression.ps1`（Debug、PG 探针、smoke 超时 120s），四步同一 wrapper 内串行，任一步非零即中止。

### 每步实测

| 步 | 命令 | 结果 |
| --- | --- | --- |
| 1/4 | `dotnet build DataSurf.slnx -c Debug` | 0 错误；180 条 CS1591 既有文档注释告警 |
| 2/4 | `dotnet test DataSurf.slnx -c Debug` | 1239 通过 / 0 失败 / 0 跳过（Arch 12 / Sql.Structure 62 / MySql 25 / SqlServer 22 / Core 671 / Contract 50 / Ui 266 / Headless 131） |
| 3/4 | `dotnet format --verify-no-changes` | exit 0，无差异 |
| 4/4 | `run-ui-smoke2.ps1`（`provider=postgres`） | `SMOKE2 total=35 pass=35 fail=0 provider=postgres` |

- 整链耗时 303 秒（11:48:30 → 11:53:33），末行 `[regression] ALL GREEN`。
- 产物：`artifacts/ui-smoke2/20261209-1151/`（17 张 png、`smoke2-result.txt`、`desktop-stdout.log`、整链 `chain-final.log`）。

### 首跑暴露的偶发失败（已修）

- **现象**：首次整链在 2/4 步失败 1 条 —— `DataSurf.Core.Tests.Results.GridHeaderOrderRuleTests.ORDERBY条无排序隐藏单列与多列按追加次序渲染`，`Expected: "ORDER BY amount, amount DESC"`、`Actual: "ORDER BY amount, amount [[DËSCŵx]]"`；单独跑该类 19/19 通过，全量 Core 连跑 3 次不复现。
- **根因**：`LocalizationServiceTests.PseudoLocalizerWrapsAndElongates` 断言前把进程级单例 `LocalizationService.Instance` 切到 `Languages.Pseudo`，断言后才还原；xUnit 不同测试类并行，`GridHeaderOrderRuleTests` / `GridParityTests` 恰落在该窗口内读 `Locale.Get("Grid Order By Descending Token")`，于是拿到伪本地化串。
- **改法**：只动测试，不碰产品代码 —— 新增 `tests/DataSurf.Core.Tests/Results/GlobalLocalizationStateCollection.cs`（集合定义，`DisableParallelization = true`），把 `LocalizationServiceTests`、`GridHeaderOrderRuleTests`、`GridParityTests` 收进同一串行集合。修后 Core 全量连跑 8 次均 671/671、整链一次 `ALL GREEN`。
