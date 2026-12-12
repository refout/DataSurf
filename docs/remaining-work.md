# DataSurf 剩余工作清单（2026-12-09 核账）

本文回答一个问题：**除了已归档的「不做」与「后续实现」之外，到底还剩什么没做。** 全文按代码与产物实测判定，不采信任何文档的状态列；每项给出可复现的落点与验收方式。

基线：`main` @ `8424a3be`（`origin/main` 同 SHA），工作树干净，`git rev-list --count HEAD` = 121，历史根为 `7fc7a355`（#61）。**这个根提交把此前所有分支的成果一次性导入，0 rename、1505 文件**，因此台账里写的 PR 号一律无法用 `merge-base --is-ancestor` 追溯，只能核 main 树里的代码与产物。凡下文出现「PR 不可追溯」都是这个原因，不再逐条重复。

## 1. 结论先行

- **功能层基本清空**：数据库核心域台账 501 已实现 / 0 部分 / 0 未实现 / 2365 不做（合计 2866），`docs/replication-backlog.md` 记的「剩余 0 条」属实。
- **「界面批次进行中」那 5 条不是 5 件事，是 1 件半**：ARC-4 已完成；D21 已完成；VISUAL-AUDIT、CONSOLE-FINISH、THEME-EDIT 三项功能代码都在 main，欠的是**验收证据与断言**，不是功能。
- **真正的欠账集中在三类**：①用户可感知缺陷——P1-1 折叠开关即时生效、P1-2 锁形开关越界、P1-3 菜单三条、P1-4 树两条在 main 已修且有复核帧/无头断言；P1-5 库名三方言候选已真机比对闭环。②界面批次取证缺失（§5 像素表未回填、125% 档全缺；CONSOLE-FINISH 旧口径 33 张截图中 9 张已重生成入库，差额帧现有门控不可追溯）；③台账与文档口径债（生成器已失效、覆盖台账 §4 与总计自相矛盾、全量文档路径仍是旧分层）。
- 四份文档里的「未完成标记」合计约 220 处，**按代码核对后属于真欠账的不到 20 处**，其余是记账滞后（「我们的实现」列写「未记录」）、归档噪音与「源码无常量、不该写死」的口径问题。逐类归并见第 4 节。

## 2. 五条「界面批次进行中」的逐条判定

| 批次 | 台账原文 | 实测判定 | 依据 |
| --- | --- | --- | --- |
| ARC-4 | 界面批次进行中／证据 — | **已完成，可销账** ✅ 2026-12-11 对账（基线 `6c2e5bf`）复核仍成立，见 `docs/backlog-reconcile.md` §一 | 三处顶层 `.cs`：`Workspace` 4、`Connections` 0、`Core/Schema` 0（阈值 20 未调大，`DirectorySizeGuardTests.cs:11`）；ARC-4 三条已从 `dirs-allowed-over-limit.txt` 移出（余 3 条属 SELFCHECK-2）；全仓无悬空 using |
| D21 | 界面批次进行中（WHERE 字段与本地搜索框补全） | **已完成 ✅（对账，2026-12-11）**：ORDER BY 内联、Enter、清除、逗号叠加、WHERE 内联条补全、网格筛选框补全与条件对话框值框补全已落地；二期全局筛选框谓词「列 运算符 值」+ AND/OR 组合；三期条件对话框接入共享谓词引擎、值位去重样本前 20；四期条件对话框多行谓词（AND/OR 连接、上限 8、删行归位）与筛选表达式会话历史（内存、去重、上限 20、↑/↓ 回填并执行，全局框与对话框共享一份，不落盘）；五期全局筛选框值位接入公共值样本提供者 `ValueSampleProvider`（去重前 20、前缀过滤、长值写回原值、0 行不出浮层），与条件对话框同一来源、同列同前缀候选集一致；六期表达式引擎支持成对括号分组与 `NOT` 取反（括号 > 比较 / IS > `NOT` > `AND` > `OR`），深度上限 16，不配对 / 多右括号 / 超深判无效不退子串。谓词覆盖列选已满足列选择，未单列对话框内列名下拉控件 | ORDER BY 内联输入、Enter 生效、清除、逗号叠加均落地并有测试；WHERE 内联条补全已接（`SqlInlineAssistant`）；网格筛选框补全见 P2-11（#257）；条件对话框复用 `FilterCompletionBox`；谓词引擎 / AND-OR 组合见 `docs/d21-expression-filter.md`；三期 6 条、四期 10 条、五期 5 条、六期 10 条断言见 `docs/d21-expression-filter.md` §10、§11、§12 与 `docs/d21-condition-dialog-completion.md` §7 |
| CONSOLE-FINISH | 界面批次进行中（#41 收尾合并） | **部分完成**（对账）：功能 6/6；2026-12-11 重生成入库 9 张帧 + `plan-parse.log`（四库 5/6/2/4，`plan_tree=17`），剩余 `final-shell.png` 主窗网格重跑帧与旧口径差额帧 | 六项生产代码与自检钩子齐备、非常量打点；2026-12-11 重跑 `DS_UI_CONSOLEFIN=1` 落帧入库，`.gitignore` 全局 `*.log` 收窄、`artifacts/**` 默认可入库（`docs/p28-console-finish.md`、`artifacts/ui-console-finish/`）；旧「33 张」差额帧现有门控不可追溯，未伪造 |
| THEME-EDIT | 界面批次进行中／证据 — | **部分完成**（对账）：代码与 58 张帧在；断言已加固，剩余深色、高缩放与语言同帧采集缺帧 | 材质策略、编辑器外观、语言事件均真实接线；本批把自检 7 条底板改 token ARGB 对照、编辑器 6 项读消费侧真实属性、语言 2 帧断 resx 等值，并补 12 条无头断言（`docs/p29-assertions.md`）；剩余帧矩阵采集缺口见 P2-9，归采集线 |
| VISUAL-AUDIT | 界面批次进行中 | **部分完成**（对账）：剩余 DG 桌面对照像素、125% 主窗/设置页/弹窗帧、9 条指针交互态人工复核；菜单勾选态条目级对勾墨框已离屏闭环（U2，9×6 px，`docs/menu-check-ink.md`），弹出层容器与真实窗帧前景墨色并入 U1/U12 | `docs/ui-parity-plan.md` §5 实测列仍「待采集／待复测」；交互态按 §5.6 口径 PASS 18 / FAIL 0 / 未验证 9；125% 档仍仅 6 张网格与零散帧（2026-12-11 复核） |

`docs/replication-backlog.md` 自身还有两处矛盾必须在本次回填里消掉：第 56 行记 THEME-EDIT「证据 —」而第 119 行记「已合并、28/28 PASS、58 张 PNG」；第 107 行把 5 条并作一句「进行中」。回填后该文件以本文第 2 节的口径为准。

## 3. 按优先级排序的剩余清单

排序标准：先用户能看见的缺陷，再发布阻塞，再验收证据，最后台账债。P0 是用户决策项，不是开发任务。

### P0 发布阻塞（需用户拍板，非代码工作）

| # | 项 | 现象 | 落点 | 验收方式 | 证据缺口 | 五库 |
| --- | --- | --- | --- | --- | --- | --- |
| P0-1 | Windows 代码签名 | **未开始（对账）**：2026-12-09 定为「暂缓，先不考虑证书」；未签名产物对外分发会被 SmartScreen 拦一次 | `docs/release-checklist.md:5-9` | 恢复时按该文第 11-34 行执行：OV 证书 + 云 HSM，`aot-gate.yml` 的 publish job 插签名步骤，`signtool verify /pa /v` 留日志 | 无证书、无 CI 接入位、无验证记录 | 无关 |
| P0-2 | 分发通道未定 | **未开始（对账）**：文档给了三条路（Store 首发 / 内网自签名 / 开源免费签名），但没有选定记录；Store 上架是否做、MSIX 打包形态是否采用，均无结论 | `docs/release-checklist.md:22-25` | 拍板后在 `release-checklist.md` 落一行「选定方案 + 日期 + 影响面」 | 无决策记录；MSIX/MSI 打包尚未在仓库出现 | 无关 |

### P1 用户可感知缺陷（建议下一批就做）

| # | 项 | 现象 | 落点 | 验收方式 | 证据缺口 | 五库 |
| --- | --- | --- | --- | --- | --- | --- |
| P1-1 | 折叠开关不即时生效 | **已修（代码 + 无头断言）** ✅ 2026-12-11 对账（基线 `6c2e5bf`）判已完成，见 `docs/backlog-reconcile.md` §一。`ApplySettings()` 收尾调 `ApplyFoldingSettings()`，后者检测到变化后立即 `RebuildEditorFoldings()`，不等重开文档或诊断定时器 | 调用点 `Shell/Navigation/ShellWindow.Tree.cs:107`；实现 `Shell/Editor/ShellWindow.EditorFolding.cs:28-37`（变化即重建）、`:40-63`（`RebuildEditorFoldings`）；无头断言 `EditorFoldingApplyHeadlessTests.TogglingFoldingSettingRebuildsImmediately` | 改设置后不重开文档，折叠块立即出现/消失；无头断言已读 `FoldingManager` 安装状态 | 无头用例 2026-12-10 实跑通过（见 §7 命令与 `artifacts/evidence-batch-d/headless-test-20261210.log`）；尚无桌面帧截图佐证 | 无关 |
| P1-2 | 右下角锁形开关底边越界 1.0px | **已修（#180，2026-12-11 复核帧）** ✅ 2026-12-11 对账判已完成，见 `docs/backlog-reconcile.md` §一。状态栏 Border 总高 24→25（1px 上边框 + 24px 内容区），24×24 锁形开关吃满内容区，底边由 901 收到 900；复核回读 `ToggleButton at=964,876 24×24 bottom=900.0`，不在越界清单内，图标墨框落在状态栏内容区内、无裁切 | 状态栏容器 `Shell/Chrome/ShellWindow.Layout.cs:506-510`；`.statusIcon` 样式 `App.axaml:55-62`；复核链路 `tools/run-ui-smoke2.ps1` + `DS_UI_RENDERBAND` | 复跑 `DS_UI_RENDERBAND` 自检，越界清单不含锁形开关；2026-12-11 实测 `bottom=900.0`、`overBottom=0.0px` | 复核整帧、状态栏裁片与量测记录已入库 `artifacts/p12-lock-recheck/`；窗口宽受远程桌面钳到 1000（高 900 未变），垂直越界判定不受影响 | 无关 |
| P1-3 | 菜单三条阈值 FAIL | **已修（PR #190，代码 + 无头断言）** ✅ 2026-12-11 对账判已完成（基线 `6c2e5bf`），见 `docs/backlog-reconcile.md` §一。菜单项三列骨架：固定 16×16 图标列（无图标同宽占位）、标题列、间距 28 的独立右对齐快捷键列，项高 24 | 代码 `Shell/Chrome/ShellWindow.MenuItems.cs:17`（`MenuIconColumnSize=16`）、`:20`（`MenuHotkeyGap=28`）、`:50-57`（图标列占位）、`:77-87`（快捷键独立右对齐列）、`:104-109`（`CreateSkeletonMenuItem` `MinHeight=24`）；无头断言 `MenuItemsHeadlessTests` 两条 | 按阈值复测落 PASS：项高 24±1、图标列等宽、快捷键右对齐；2026-12-10 无头批次 10/10 通过（`artifacts/evidence-batch-d/headless-test-20261210.log`） | 无本轮新桌面帧；旧 `menu-open-*.detail.txt` 的 minHeight=28 / iconCount=0 为 #190 之前口径，已作废 | 无关 |
| P1-4 | 树两条阈值 FAIL | **已修（代码 + 无头断言）** ✅ 2026-12-11 对账判已完成（基线 `6c2e5bf`），见 `docs/backlog-reconcile.md` §一。选中行左缘 3px 高亮条随选中态显隐；多级缩进每级 18px，箭头/图标/文本整体平移，背景不挂缩进 | 代码 `Schema/Tree/SchemaTree.Nodes.cs:102`（`SelectionBarKey`）、`:113`（`Width=3`）、`:115-116`（`Left`、随 `IsSelected` 显隐）、`:123`；`Schema/Tree/SchemaTree.cs:43`（`IndentPerLevel=18`）；无头断言 `TreeRowIndentHeadlessTests` 三条、`TreeRowHighlightFullBleedHeadlessTests` 三条 | 缩进每级 18±1、左缘高亮条宽度 2–4px；2026-12-10 无头批次 10/10 通过（同日志） | 无本轮新桌面帧；旧 `tree-probe` 明细 `paddingLeft=0.0` / 无左缘条为 #180/#184 之前口径，已作废 | 无关 |
| P1-5 | 库名候选只做了 PostgreSQL | **已完成（对账）** ✅ 2026-12-11 对账判已完成，见 `docs/backlog-reconcile.md` §一。`DatabaseListSql` 已覆盖 postgres / mysql / sqlserver 三方言；SQLite / Redis 回落空串。旧口径「MySQL / SQL Server 走 `_ => string.Empty`」已过期 | 查询构造 `Shell/Documents/ShellWindow.Sessions.cs:85-97`（三方言分支）；装载 `:99-119`；MySQL 侧 `information_schema.schemata` 查询 `Providers/DataSurf.Providers.MySql/MySqlProviderFactory.cs:130`；无头断言 `DatabaseListSqlTests`（10 条方言 SQL 文本）；真机证据测试 `DatabaseCandidateEvidenceHeadlessTests`（3 方言 Fact + 2 点 Theory）；回落链路测试 `DatabaseCandidateFallbackHeadlessTests`（10 条 Fact） | 三方言探针库候选集合与独立目录查询真实清单双向子集相等，含 `datasurf_probe`，系统库过滤干净 | 真机成功路径已比对（PG `datasurf_cmp / datasurf_probe / postgres`，MySQL `datasurf_probe / datasurf_probe2`，SQL Server `datasurf_it / datasurf_probe`）；失败 / 低权限回落链路已真机闭环：错口令 / 不存在库 / 端口不通 / 低权限四类场景断言归类、回落当前库、不含明文密码、10s 内返回；MySQL 受限账号候选裁剪已验，PG / SQL Server 库名公共可见不可裁剪（原因见 `docs/p15-db-candidates.md` §7.4）；剩余本机无 CLI 旁路复算 | **是**（MySQL / SQL Server / SQLite；Redis 无库概念） |

### P2 验收证据缺口（不补不能销账）

| # | 项 | 现象 | 落点 | 验收方式 | 证据缺口 | 五库 |
| --- | --- | --- | --- | --- | --- | --- |
| P2-1 | §5 实测像素表未回填 | **部分完成（对账，2026-12-12）**：DataSurf 侧已无头实测并锁 9 条断言（`ParityMeasureHeadlessTests`）：弹窗分页按钮高 32、图标 16×16、图标-文字 8、标签字号 12，Rail 按钮高 28、间距 4，列表行 / 向导行图标 16×16，向导 footer MinWidth 88/96；§5 主表 / §5.2 / §5.3 已回填，明细与不可测项见 `docs/p51-pixel-backfill.md` | `docs/ui-parity-plan.md:250-305`；`docs/p51-pixel-backfill.md` | §5 逐控件列实测像素并与 DataGrip 同位对照；错位/模糊/裁切即退回 | 2026-12-12 复核：DG 实测列仍未采——本环境未装 DataGrip、子代理无输入注入通道；设置窗卡片内边距 / 标签列宽 / 徽标内边距、弹窗外边距 / 分组间距等为代码声明值，未无头直测，待开窗帧复核。向导 footer 按钮高走主题默认 29.0，与弹窗 footer 显式 28 差 1 DIP，已并列登记。§6.8 代码属性基线 40 测点已逐条复核回改（一致 10 / 过时 18 / 部分过时 11 / 无对应实现 1），对照与判定见 `docs/p68-baseline-audit.md`；本地守卫 `tools/check-parity-baseline.ps1` 已接 CI 阻断（见 P3-9、`docs/ci-doc-guards.md`） | 无关 |
| P2-2 | 125% 缩放档整体缺失 | **部分完成（对账）**：2026-12-11 补 `artifacts/zoom-125/` 10 帧——主窗真实 zoom 档 125（`main-window-125.png`，树行高中位 30.0 px）、7 个设置页 + 2 个弹窗页 RTB scale=1.25（设置窗 1150×825、弹窗 1245×799）；旧记「设置页、弹窗、主窗 125% 仍无」已部分收口 | `artifacts/zoom-125/`；采集脚本 `capture-zoom125.ps1`、量测 `measure-zoom125.py`；说明 `docs/p22-zoom-125.md`；作用域裁定 `docs/zoom-percent-wiring.md` | 四档逐档出图并量测线性，误差 ≤1 逻辑像素 | 2026-12-11 复核：设置页 / 弹窗控件未接 `ZoomPercent` 重排一项经 `docs/zoom-percent-wiring.md` 核实为**设计约束**（ZoomPercent 作用域限网格 + 树，外壳与对话框字号固定），非待修债；该两类 125% 帧为 RTB 位图放大属既有口径。剩余：弹窗 Advanced / Security / Schemas 三页 125% 帧缺；控件逻辑 Bounds 未回读；DG 2026.3 外部对照缺。DLG2 `general/advanced`、SETTINGS1 `dbQuery` 未通过项为离线 / 语言既有判定，非本批引入 | 无关 |
| P2-3 | 9 条交互态未验证 | **部分完成（2026-12-11 补无头断言）**：代码接线多已修（图标 16px、树三态、页签热区/溢出下拉、折叠三态、光标色、分割条 hover）；本批补 8 条无头 Fact：图标常态透明底与悬停/按下可区分、树选择模型回写与选中优先悬停、关闭钮图标热区内居中、溢出下拉条目顺序、分割条常态/悬停画刷可区分、光标画刷归属 Accent（明细 `docs/p23-interaction-assertions.md`）。**剩余**：#7 禁用笔画 ≤40% 透明度未实现（Muted 全 alpha，待裁决）；#19 折叠标记行中线对齐、#32 系统装饰圆角阴影无头不可验；五态墨色与真实指针触发态仍需开窗帧复核 | `docs/datagrip-window-checklist.md` §四 W-PAR-5/7/8/14/15/19/21/31/32 | 人工开窗逐态触发，回填 PASS/FAIL 与实测值 | 2026-12-11 复核：无头可回读的状态/画刷/几何已断言；依赖实际墨色、透明度、真实指针与系统装饰的条目未硬凑。现有离线脚本不产出悬停/按压/失焦/系统装饰态，本轮 smoke2 明细只回读计数与文本，不覆盖这些视觉态 | 无关 |
| P2-4 | 网格 100% 基线缺失 | **部分完成（对账）**：`zoom-100.png` 拍到的是缩放设置页，不含网格；`artifacts/grid-baseline/` 已采 open-table 同框帧，表头/行高/药丸 100% 绝对值部分可测；类型图标与三档密度由 `grid-density/` 续批补齐 | `artifacts/parity-diff/zoom-measure-20261208.md` §6 | 100% 同框重拍（表头+数据行+右下药丸），与 150/200 对齐 | 2026-12-11 复核：部分闭环——`artifacts/grid-baseline/` 已采 PG 探针库 open-table 同框帧，数据行内高 28.0px、表头回读 26.0、表头字形 12×8、行号数字 7×10；本批 `artifacts/grid-raster/` 再补浅色 100% 带数据 + 首行选中 + 表头类型图标帧，行内高 base-DIP 28.0，明细 `docs/p24-grid-raster.md`；正文类型图标 / 密度档行高已由 `grid-density/` 覆盖，DG 2026.3 外部对照仍缺 | 无关 |
| P2-5 | 深色 150/200 不全 | **部分完成（对账）**：主窗深色高缩放档与五设置页深色 150/200 本批已补（14 帧，`artifacts/zoom-dark-hi/`）；深色结果网格 100/150/200 栅格本批已补（`artifacts/grid-raster/`）；剩余真实 Win11 材质对照、字段级行距回读 | `artifacts/parity-diff/`、`artifacts/ui-settings/pixel-measurements.md:65-72`、`artifacts/zoom-dark-hi/`、`artifacts/grid-raster/` | 浅深 × 四档矩阵闭环，深色下不残留黑图标 | 2026-12-11 复核：补主窗 solid 100/150/200 + system 100 对照、editor/data-sources/sql-execution/grid-export/diagnostics 五设置页深色 150/200 共 14 帧；树行高中位 24.5/36.0/47.75 px（DIP 24.5/24.0/23.88）；本批深色网格 100/150/200 行内高 28/42/56 px、base-DIP 28.0，明细 `docs/p24-grid-raster.md`；RDP 会话 system/solid 回退纯色不可区分，真实材质对照与字段级行距回读仍缺 | 无关 |
| P2-6 | 错误态只有一维 | **部分完成（2026-12-11 补多维帧 + 修 R1/R2/R4 + 补方言/高缩放帧 + 第三批网格错误态帧）**：`artifacts/error-states/` 已含弹窗失败多档、网格 relation/类型错误、编辑器诊断，MySQL/SQL Server/SQLite/Redis 浅深 100% 连接失败帧、PG 浅色与深色网格 150/200% 错误帧，以及 MySQL/SQL Server/SQLite 网格浅深 100% 执行错误帧；错误文案全文与实测色值见 `docs/p26-error-states.md`。R1 失败态粘滞、R2 失败行 `Palette.Error` 前景、R4 Redis 不可达快速失败与复用器释放已修并配断言；第三批 5 条无头断言锁错误前景色与文案进模型；R3 失败详情仅在 Flyout 未修。原记：四方言浅色连接失败帧已采，深色仅 `test-failure-dark-100.png` 一张 | `artifacts/error-states/`、`artifacts/ui-datasource/test-failure-dark-100.png`、`docs/p26-error-states.md`、`docs/redis-connect-timeout.md` | 错误态给人话提示 + 可点处理入口，浅深/缩放覆盖，原文不被吞 | 2026-12-11 复核：SQLite 网格缺表错误帧已采（浅深 100%，临时库走真 SQL 链路）；Redis 命令控制台无关系型执行链路、判定不适用不采帧；剩余 MySQL/SQL Server/SQLite 网格 150/200% 错误态、Redis 认证失败帧（探针未开口令）；错误横幅与可点入口产品代码尚无；R3 内联错误区是否常态承载失败文案待产品裁决。注：`artifacts/ui-smoke*/**/*-error.png`、`core-edge/.../error-*.png` 属流程失败帧，与本验收态不是同一类，不计入错误态覆盖 | 无关 |
| P2-7 | token 与批次设计值打架 | **已裁定（几何口径）**：`BlockGap=24`、`ToolbarRowHeight=32` 维持代码常量；`ui-tokens.md` 间距表补 24、控件高表补 32，原「30 编辑器工具条」更正为 32；栅格层 24 / 32 未复现，补帧需求见 `docs/token-conflicts.md` §3；图标已统一 16px（#228），不在本项冲突内 | `docs/ui-tokens.md:39-40`；`docs/token-conflicts.md` | token 层已收口；栅格复现待补帧 | 2026-12-12 裁定：几何回读 + 无头断言互锁，不改代码常量与既有断言；2 / 6 / 26 允许值遗留待核 | 无关 |
| P2-8 | CONSOLE-FINISH 取证产物未入库 | **部分完成（对账）**：9 张帧 + `plan-parse.log` 已入库；`.gitignore` 系统性漏洞已修；剩余 `final-shell.png` 主窗网格重跑帧与旧口径差额帧 | 该目录；取证报告 `console-finish-evidence.md` §7 | 已重跑 `DS_UI_CONSOLEFIN=1` 出图入库；日志忽略规则按路径收窄并加 `artifacts/**` 例外 | 2026-12-11 复核：`artifacts/ui-console-finish/` 入库 4 张计划帧 + 5 张场景帧 + `plan-parse.log` + `capture.txt`；`desktop-*.log`、`connections.bak.json`、`host-placeholder.png` 为本地备份/转储，重新忽略。SQLite 4 节点由自检种子数据生成；旧「33 张」差额帧不可追溯，本批未凭空造产物。明细 `docs/p28-console-finish.md` | **是**（四库计划树节点数为验收项） |
| P2-9 | THEME-EDIT 断言与帧矩阵不足 | **部分完成（对账）**：断言部分已加固——底板 7 条改 token ARGB 对照、编辑器 6 项读消费侧真实属性、语言 2 帧断 resx 等值，12 条无头断言；仍缺帧矩阵采集：深色 100%（system/solid）、150/200（mica/acrylic/solid）、深色 150/200、语言同帧对照；58 张 PNG 已入库 | `DataSurf.Desktop.SelfChecks/Shell/ThemeEditSelfCheck.cs`、`tests/DataSurf.Ui.Headless.Tests/ThemeEditAssertionHeadlessTests.cs` | 底板 token / 编辑器属性 / 文案等值无头断言已落地；剩余按采集线补同帧图与缺帧 | 2026-12-11 复核：旧只计数 / 只断不透明 / 只出图口径已替换，实测画刷与登记 token 一致、无偏差；未直读项：行号栏底色（边栏渲染铺色）、选区画笔；帧矩阵缺口清单见 `docs/p29-assertions.md` §5，归采集线；测试侧读取本机 `ui.json` 的假红灯已隔离（`docs/test-isolation.md`）；第二批诊断/恢复四组件落盘根已补隔离用例，真实 125% 偏好在位复跑全量 1447 通过、`ui.json` 4668 B 与 SHA 前缀 `E4453C0EC92C6436` 未变（`docs/test-isolation.md` §3.1/§4.1/§5.1） | 无关 |
| P2-10 | 语言热刷新鲜有订阅者 | **部分完成（2026-12-11 收口）**：空态三处、查询页签标题前缀、历史/审计/大纲三工具窗标题切语言后即时刷新，3 条无头断言。第一批把 Object/QuickDoc 副标题与按钮、表文档按钮抽 resx 并热刷新（10 新键、4 条断言，见 `docs/i18n-hardcoded-debt.md`）。第二批把 ObjectPanel / QuickDocPanel / TableDocument / TableEditorWindow 固定文案抽 resx 并热刷新（86 新键、4 条断言 / 12 条真读控件文本，见 `docs/i18n-hardcoded-debt2.md`）。剩余：树分组标签（未连库不渲染、无头不可回读）、网格列头（数据不译）、TableDocument 组合 summary 串与 Editing/Grid4/StructurePage 内文、TableEditorWindow 表单列头与校验文案未覆盖。66 个 resx 死键已逐条分类（已被替代 38 / 真死历史残留 28，动态拼接 / 间接资源字典 / 测试桩工具各 0），差集 / 空值 / 生成物同步 / 引用缺失 / 规范违例均 0，见 `docs/i18n-deadkeys-audit.md` §5/§6；本批只审计不删，清理待产品确认另开批次 | `Shell/Chrome/ShellWindow.I18n.cs`；清单 `docs/p210-i18n-hot-refresh.md`、`docs/i18n-hardcoded-debt.md`、`docs/i18n-hardcoded-debt2.md`、`docs/i18n-deadkeys-audit.md` | 切语言后已覆盖位置即时变中文/英文；逐处断言；死键分类待产品确认是否删除 | 3 条 P2-10 无头断言（`I18nHotRefreshHeadlessTests`）+ 4 条第一批硬编码债断言（`I18nDebtHeadlessTests`）+ 4 条第二批断言（`I18nDebt2HeadlessTests`）；Release 0 错误、全量 test 1526 通过 0 失败、format / encoding / i18n 审计退出 0；未覆盖项见三份文档 §8 / §7 / §5 与死键审计 §9 | 无关 |
| P2-11 | 结果网格本地筛选框补全 | **已完成 ✅（对账，2026-12-11）**：筛选框已接当前结果集列名前缀补全，Enter/Tab 接受写回、Esc 关闭保留已键入文本；0 列或单列不出浮层；候选集 / 接受 / 关闭共 6 条无头断言。D21 二期已补谓词「列 运算符 值」+ AND/OR 组合（`docs/d21-expression-filter.md`，11 条引擎断言）；D21 三期条件对话框已接谓词引擎与值样本前 20（`docs/d21-condition-dialog-completion.md` §6）；D21 四期筛选表达式会话历史已落共享桶（内存、去重、上限 20，↑/↓ 回填并执行）；D21 五期全局筛选框值位已挂单元格值样本候选，与条件对话框共用 `ValueSampleProvider`，同列同前缀候选集一致（`docs/d21-expression-filter.md` §11）；D21 六期表达式引擎支持括号分组与 `NOT` 优先级，深度上限 16，不配对 / 多右括号 / 超深判无效（`docs/d21-expression-filter.md` §12） | `Schema/Editor/Table/TableDocument.cs:41,137-154`；公共值样本提供者 `Grid/Filtering/ValueSampleProvider.cs`；共享补全框 `Schema/Tree/Completion/FilterCompletionBox.cs`；谓词引擎 `Core/Results/GridParity/ExpressionFilter.cs` | 键入弹列名候选；Enter/Tab 写回落地筛选；Esc 关闭不改筛选；至少 1 条候选集断言；值位样本去重前 20、前缀过滤、长值写回原值、0 行不出浮层；括号分组按优先级求值 | 6 条筛选框补全断言（`GridFilterCompletionHeadlessTests`）+ 11 条引擎断言（`ExpressionFilterTests`）+ 三期 6 条对话框断言（`GridCriteriaCompletionHeadlessTests`）+ 四期会话历史 3 条（`FilterExpressionHistoryTests`）+ 多条件对话框 7 条（`GridCriteriaMultiConditionHeadlessTests`）+ 五期 5 条全局框值样本断言（`GridFilterValueCandidatesHeadlessTests`）+ 六期 10 条括号 / NOT 断言（`ExpressionFilterTests`）；Release 0 错误、全量 test 1526 通过 0 失败、format / encoding / i18n 退出 0；对话框 AND-OR 拼接未下推 WHERE 属既有口径 | **是**（网格能力，五库通用） |
| P2-12 | 远端历史分支清理 | **清单与脚本已就绪，待授权执行**（2026-12-12）：235 个远端头按四桶分类——桶 1 已落地 main 且 PR MERGED 229、桶 2 已落地无 PR 1、桶 3 未落地且 PR CLOSED 4、桶 4 保留 0；桶 1+2 合计可删 230 个。桶 3 四条已逐条裁定，全部「已被替代」（替代 PR #148 / #202 / #165 / #76，均已入 main），无仍缺项、无需迁移。删除脚本 `tools/prune-remote-branches.ps1` 默认 DryRun，真正执行须 `-Execute -ConfirmBucket <桶>` 并交互确认；本批未删任何远端分支、未改任何 PR 状态 | `docs/branch-cleanup-plan.md`；桶 3 裁定 `docs/branch-cleanup-triaged.md`；机读清单 `artifacts/branch-cleanup/branches.tsv`、`branches.json`；DryRun 输出 `artifacts/branch-cleanup/dryrun-<timestamp>.txt` | 授权后按脚本删除桶 1+2；桶 3 四条已裁定可一并并入可删范围；DryRun 候选与 TSV 一致 | 四条 CLOSED 分支虽已裁定已被替代，但删除仍不可逆，须用户单独授权 | 无关 |

### P3 台账与文档债（本次部分处理，其余登记待办）

| # | 项 | 现象 | 落点 | 验收方式 | 证据缺口 | 五库 |
| --- | --- | --- | --- | --- | --- | --- |
| P3-1 | 台账生成器已失效 | **已完成 ✅（对账，2026-12-11）**：方案 B——停用脚本、台账口径改手维护。`tools/gen-replication-backlog.ps1` 开头已加停用声明与原因；`replication-backlog.md:3,5` 头部改为「全文手工维护，不设脚本生成段」。未修脚本的依据：归档 `docs/archive/datagrip-gap-plan.md` 的 203 条已由 B1–B12 逐条吸收、旧口径不参与现行依据；现行 coverage 明细为四列格式、部分 / 未实现均为 0，脚本三列正则取不到行；脚本整份覆写 §1–§6 旧版「待派」骨架，按现行结构分段重写改造量超过 40 行，产出即历史口径 | 脚本头注；`replication-backlog.md:3,5` | 脚本不得执行；台账正文手维护，条目增减直接改文档 | 无 | 无关 |
| P3-2 | 覆盖台账 §4 与总计矛盾 | **已完成 ✅（对账）**：`datagrip-coverage.md:52` 合计未实现 0；§4（524 行起）标题已标「历史快照，不作为现状」，见 `docs/backlog-reconcile.md` §一 | 该文第 117 行与第 524-531 行 | §4 改标为历史快照或删除；复算脚本输出与正文一致 | 同一文件两个事实 | 无关 |
| P3-3 | 全量参考覆盖率两个值 | **已完成 ✅（对账）**：`replication-backlog.md:29,110` 统一为 17.5%（501/2866=17.48%），见 `docs/backlog-reconcile.md` §一 | `replication-backlog.md:25`、`:106` | 统一为 17.5% | 无 | 无关 |
| P3-4 | 文档路径整体滞后于代码分层 | **部分完成（对账，2026-12-11）**：`code-layout.md:7-28` 已记录新分层目录（Grid/Schema/Shell/Editors/Connections/Workspace + SelfChecks）；本批对全 `docs/` 旧路径逐条核对，141 个 main 已不存在的旧路径已改写为现行位置（二级归类补齐到 Chrome / Editor / Documents / Grid / Navigation / Tree / Editor/Table / Dialog / Profiles / Wizard / Search / Bookmarks / History / ProjectView / Changeset / Model / Dependency / Diff 等现行目录），163 个现行存在路径保留，`docs/archive/` 374 处历史快照原样保留；明细与行号抽查见 `docs/p34-path-audit.md`。**剩余**：带行号引用未逐条按现行文件重算（抽查 15 条：对齐 9、差 1 行 3、错位 / 失效 3）；精确定位按现行符号名检索。2026-12-11 晚批（`docs/p34-line-refs.md`）：行号引用守卫 `tools/check-doc-line-refs.ps1` 全量分类 2425（Present 1479 / OutOfRange 156 / MissingFile 0 / Ambiguous 0 / Uncommitted 2 / Archived 788），短名路径补全后 MissingFile、Ambiguous 清零；OutOfRange 156 条为旧聚合文件拆分漂移，逐条重定位留后续批次，Present 条目仅机器校验。 | 全 `docs/` | 按新分层批量替换；`code-layout.md` 同步目录记录 | 旧路径在 main 上已不存在；行号按历史基线记录 | 无关 |
| P3-5 | 「97 条回填」不可复算 | **已完成 ✅（对账）**：归档 gap-plan §1/§2 分项复算合计 69 条（B2 22 + B6 17 + B7 8 + B8 13 + B9 2 + B10 4 + B11 1 + B12 2），B13 复核回填 21 条另计（`artifacts/b13/ids-b13.txt`）；旧记「97 条」无分项依据、差额 28 查无来源，已按 69 剔除 97，未反推 28 | `replication-backlog.md:22-24`；`docs/archive/datagrip-gap-plan.md` §2 | 给出可复算计数口径，或改成「分批回填见 B 系列 PR」 | 差 28 条无对账依据，未反推 | 无关 |
| P3-6 | #169 文档内部口径冲突 | **已完成 ✅（对账）**：7 条（#2/#4/#6/#13/#18/#19/#23）逐条回代码复核，`dlg-row`/`dlg-icon`/`dlg-link`/`dlg-segment` 悬停样式与 `TimedToggle` 联动禁用均在位；§4 已改为历史缺口清单并加口径声明，以 §3 为准。#12/#16 焦点环仍「未证实」：本机无 DG 桌面帧、无输入注入通道，离屏 `Focus()` 不触发 `:focus-visible` 焦点环 | `docs/connect-dialog-interaction-states.md` §3、§4 | 两表对齐，注明以哪份为准 | #12/#16 焦点环仍「未证实」，待真实键盘复核 | 无关 |
| P3-7 | 编码守卫不查行尾形态 | **已完成 ✅（对账，2026-12-11）**：`tools/check-encoding.ps1` 补三类行尾判定——CRCRLF 残缺序列（报字节偏移）、文件尾 ≥2 个连续行尾序列、工程文件 `git ls-files --eol` 索引 none / attr `-text` 判定；三次反向验证均违规 exit≠0、还原后 0 违规 exit 0；基线 32 个文件尾多余空行已归一化 | `tools/check-encoding.ps1`；规则与实测见 `docs/eol-guard.md` | 全仓 0 违规；CI 编码门禁自动带上；行尾违规人工归一化后复跑 | 无 | 无关 |
| P3-8 | 取证跑 exe 无安全数据根开关 | **已完成 ✅（2026-12-11）**：`DS_DATASURF_DATA_ROOT` 产品级覆盖落地，集中解析 `DataSurfRoot.cs`；优先级 internal 覆盖 > 环境变量 > 默认；空串 / 非法字符 / 指向文件回退默认并记警告，不抛崩；设置 / 连接 / 历史 / 日志 / 崩溃 / 恢复 / 审计全部跟随临时根。7 条无头断言：默认路径、env 落地 ui.json 在内、不存在目录自动创建、internal 优先于 env、端到端写读回真实 ui.json 字节与 SHA 不变、空串兜底、指向文件兜底。第三批（2026-12-11，`docs/dataroot-pure-resolve.md`）：解析与建目录拆职责，纯解析不建目录/不写盘/不回环日志，显式 `EnsureRoot` 由写路径调用；9 个调用点落盘行为不变，补 4 条回归断言，全量 1530 通过 0 失败 | `src/DataSurf.Core/Settings/DataSurfRoot.cs`；断言 `tests/DataSurf.Core.Tests/DataRootOverrideTests.cs`、`tests/DataSurf.Core.Tests/DataRootPureResolveTests.cs`；口径见 `docs/data-root-override.md`、`docs/dataroot-pure-resolve.md` | 取证 / 便携 / CI 跑应用前设环境变量指向临时目录；未设置时行为与现状一致；非法根回退默认（纯解析不再落警告日志） | 无；便携相对根解析与配置迁移未展开（见 `docs/data-root-override.md` §8）；纯解析异常路径告警暂未补偿（见 `docs/dataroot-pure-resolve.md` §7） | 无关 |
| P3-9 | 文档守卫未接 CI | **已完成 ✅（2026-12-13）**：`check-parity-baseline.ps1`（§6.8 28 项常量对齐）与 `check-doc-line-refs.ps1`（docs 行号引用漂移）接入独立 CI job `docs-guards`，PR 与 main 触发即跑；line-refs 以 `-Strict` 阻断基线外新漂移，历史存量 156 条 OutOfRange 登记 `tools/doc-line-refs-baseline.json` 基线，只随存量清理 `-UpdateBaseline` 收紧。本批顺手修掉 #298 复核文档引入的 15 条裸名简写（`Form.cs` / `Host.cs` / `List.cs` / `TestConnection.cs` / `Tree.cs` / `Parity.cs` → 完整分部路径），MissingFile / Ambiguous 回到 0。口径见 `docs/ci-doc-guards.md` | 两个守卫脚本 + 基线 JSON | 基线外新漂移 / parity 任一 FAIL 阻断；存量清理后收紧基线 | 156 条历史 OutOfRange 待后续批次按符号名重定位 | 无关 |

## 4. 四份文档未完成标记的归并

| 文档 | 命中 | 归并结果 |
| --- | --- | --- |
| `docs/archive/datagrip-gap-plan.md` | 97 | **归档噪音。** 该文已被 `DOC-INDEX.md` 标为归档、不参与开发依据；203 行清单（109 部分 + 94 未实现）已由 B1–B12 批次吸收，其中 C-REFACTOR 17 条与 C-DIAG 20 条是判定「不做」。不产生新欠账 |
| `docs/connect-dialog-parity-table.md` | 75 | **绝大多数是「我们侧未记录」，不是功能缺口。** 该表「差异」列写 TODO 的行，多为「DataGrip 值已取证、我们的实现写『未记录』」，实际代码早已落地（例：窗口尺寸现为 996×639 / Min 996×639，满足源码 ≥980×600，而表里还记着 880×640 / 760×520）。真正待办的只有两类：①注释链接缺左 16 右 3 内边距；②§11.2 SSH·SSL 页三档复核因 #170 合入已过期，需重拍 |
| `docs/connect-dialog-parity-implementation.md` | 26 | **8 处已过期、6 处仍是真差距。** 已落地：URL 提示行 4px 上边距（`Note()` 的 `Margin=0,4,0,0`）、架构页 1px 顶部分隔线（`ConnectDialog.Schemas.cs:66`）、悬停态（`dlg-icon:pointerover`，随 #175 收口）、三按钮 88×32。仍是差距：列表项图标内边距（源码 15/3，现 8）、注释链接 16/3、认证区 2×6 网格与 4/2 列划分、高级页属性表行高/斑马纹/选中态（待反编译 `DriverPropertiesComponent`）、选项页三个平台面板（连接前步骤 / 会话模板 / 事务复合控件）、库名探测仅 PG |
| `docs/datagrip-coverage.md` | 24 | **20 处是口径释义噪音**（正文解释「未实现」这个状态名怎么定义），只有 §4 那 4 行长段是真问题 —— 见 P3-2。另有第 7 行支持范围说明，属有意排除，不是欠账 |

判定口径：一条算「真欠账」的条件是代码里确实没有、或不满足已取证的源码/阈值；「未记录」「待采集」「源码无常量」都不算功能未做，只算记账或口径债。

## 5. 不算未做的项（避免再次混入清单）

- **后续实现方言**：Oracle、DB2、Snowflake、H2。属 `replication-backlog.md` §1.1 明确排除，不计数。
- **不做（边界）**：导入 DataGrip/其它 IDE 配置（用户 2026-12-08 拍板）；Java 专属项（VM options、JBR 运行时、工作目录、专家参数）；光标形状与闪烁（AvaloniaEdit 12 `Caret` 无公开 API）；C-REFACTOR 17 条、C-DIAG 20 条。
- **平台能力类 2327 条**：版本控制、调试器、终端、AI 助手等整模块在 DataSurf 定位外，已记「不做（边界）」。
- **DGREF 23 场景参考图**：受阻于桌面控制权限，不是欠开发，是欠一次人工开窗。
- **界面字号（`UiFontSize`）旋钮**：2026-12-11 裁定设计不适用（非缺陷）。网格单元格字号归 `GridFontSize`、编辑器字号归 `EditorFontSize`、外壳与结构树标签固定 token 三档，现有设计内没有第二处可落的在域落点；`UiFontSize` 字段 / 草稿往返 / 持久化保留向前兼容，设置页下拉入口与自检钩子移除。依据 `docs/ui-font-size-ruling.md`，`ui-parity-plan.md:490` 已结清。

## 6. 复现本文结论的命令

```powershell
$r = 'C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat'
git -C $r rev-list --count HEAD                      # 121
git -C $r rev-list --max-parents=0 HEAD              # 7fc7a355（#61，大 squash 根）
# ARC-4 三处顶层 .cs
'DataSurf.Desktop/Workspace','DataSurf.Desktop/Connections','DataSurf.Core/Schema' |
  ForEach-Object { "{0} = {1}" -f $_, (Get-ChildItem "$r\src\$_" -File -Filter *.cs).Count }
# 台账状态分布
Select-String -Path "$r\docs\datagrip-coverage.md" -Pattern '^\| [^|]+ \| [^|]+ \| (已实现|部分|未实现|不做（边界）) \|$' |
  ForEach-Object { ($_.Line -split '\|')[3].Trim() } | Group-Object | Select-Object Name,Count
# CONSOLE-FINISH 产物
git -C $r ls-files artifacts/ui-console-finish        # 只有 console-finish-evidence.md
# THEME-EDIT 产物
(git -C $r ls-files artifacts/theme-edit).Count       # 60
```

## 7. D 批回填取证记录（2026-12-10，原基线 `c0978d75`，rebase 后基于 `origin/main @ ad3c6519`）

本批只改 `docs/**` 与 `artifacts/**`，产品代码只读核对。取证明细与卡点见 `artifacts/evidence-batch-d/evidence-batch-d.md`。

```powershell
# 无头测试：P1-1 折叠即时生效 + P1-5 三方言库名 SQL
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj -c Debug --nologo `
  --filter "FullyQualifiedName~EditorFoldingApplyHeadlessTests|FullyQualifiedName~DatabaseListSqlTests"
# 无头测试：P1-3 菜单骨架 + P1-4 树缩进/高亮条
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj -c Debug --nologo --no-build `
  --filter "FullyQualifiedName~MenuItemsHeadlessTests|FullyQualifiedName~TreeRowIndentHeadlessTests|FullyQualifiedName~TreeRowHighlightFullBleedHeadlessTests"
# PG 链路 smoke2 复跑
tools/run-ui-smoke2.ps1 -Provider postgres -OutDir artifacts/evidence-batch-d/smoke2-pg
```

- 无头两批次：11/11、10/10 通过（0 失败、0 跳过）；日志 `artifacts/evidence-batch-d/headless-test-20261210.log`。
- smoke2：`SMOKE2 total=35 pass=35 fail=0 provider=postgres`；结果 `artifacts/evidence-batch-d/smoke2-pg/smoke2-result.txt`，主窗帧 `artifacts/evidence-batch-d/smoke2-pg/final-shell.png`。
- **#194 已修（已合入 main，`5be9f18`）**：SQL Server 列元数据序号错位修复，空默认值 / 空注释列映射不再抛空值异常。落点 `src/Providers/DataSurf.Providers.SqlServer/SqlServerProviderFactory.cs:256`（`Column()` 映射）；回归测试 `tests/DataSurf.Providers.SqlServer.Tests/SqlServerColumnOrdinalTests.cs`（2 条理论用例）。本批台账此前未把该项记为「在途未合并」，此处补记为已修。
- rebase 至 `origin/main @ ad3c6519` 后门禁：`dotnet build DataSurf.slnx -c Debug` 0 错误；`dotnet test DataSurf.slnx -c Debug` 0 失败（8 个程序集合计 1284 通过）；`dotnet format DataSurf.slnx --verify-no-changes` 通过无差异。测试日志 `artifacts/evidence-batch-d/rebase-test-20261210.log`。
- 未取证卡点：DG 桌面对照像素、三方言真实下拉、9 条指针交互态、缩放/错误态帧矩阵、CONSOLE-FINISH 原始产物，详见证据底稿第 5 节。
- **诊断包导出隔离测试并行竞态已修（2026-12-12）**：旧断言扫全局 `%TEMP%` 的 `datasurf-diag-*`，把并行对手尚未清理的打包暂存目录误判为本用例残留，反复把 CI 打红。补 internal `DiagnosticsPackage.TestTempRootOverride` 接缝（生产默认 `null`、行为不变），暂存目录指到用例独立根，断言只查独立根与真实 AppData；反向验证旧全局扫描口径 6 轮 4 红、新独立根口径 5 轮全绿。全量 1543 通过 0 失败，无遗留待办。明细 `docs/diag-export-isolation.md`，口径见 `docs/test-isolation.md` §4.3。

## 8. 性能基线（2026-12-12，已落首批可回归数字）

- **已完成首批实测基线**：冷启动、三方言连接（PG / MySQL / SQL Server）、PG 库对象树加载、结果集渲染（120 行 jsonb + 1000 行）、1000 行滚动帧耗时，每项 N=5，取中位数与 P95；口径、落点文件:行、可比性 / 不可测因素见 `docs/perf-baseline.md` §9。
- **后续优化对照基线**：任何「启动慢、打开表慢」的改动，回归对照一律以 §9 数值为准；换机器或升级 SDK 后需重采刷新，不沿用旧机器数字。
- **冷启动拆解（perf/cold-start，2026-12-13）**：env 门控分段打点（`StartupTrace`，`DS_PERF_STARTUP=1`）定位稳定最大头为主窗构造（首屏编辑器/网格/结构树视觉树）与全局 Fluent/XAML 主题加载，二者均为首屏必需，不宜在 ctor 内延迟；非首屏浮层面板实测仅约 25ms。唯一低风险改动：用法高亮控制器改为首次访问惰性构造，移出启动同步路径。同口径 N=5：中位 4082.2→3904.4ms（-4.4%，落在抖动内），P95 5908.0→4453.7ms（-24.6%，含优化前单轮离群）；70% 拉伸目标（≤3653ms）未达到，真正大头留待 AOT / 单文件裁剪 / 程序集懒加载。拆解明细与逐轮样本见 `artifacts/perf-startup/timebreakdown.txt`。
- 复现：`pwsh tools/measure-performance.ps1 -Runs 5 -OutDir artifacts/perf-baseline/baseline-20261211`；原始样本与汇总 CSV、逐轮日志落该目录。
- **仍未覆盖**：10 万行全量网格渲染、掉帧定位（整表重绘 / 行对象重复创建）、Release / AOT 冷启动耗时；离屏渲染与真实屏幕合成口径不可直接对照，本环境无 DataGrip 对照。
