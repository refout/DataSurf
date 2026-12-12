# backlog 台账对账（`remaining-work.md` / `ui-parity-plan.md` 待办收口）

- 基线：`origin/main` = `6c2e5bf`（`chore(xml): 补全 DataSurf.Core 公共 API 中文 XML 注释（CS1591 首批收口） (#247)`）；分支 `docs/backlog-reconcile`。
- 对账时间：2026-12-11。本批只动 `docs/`，不构建、不开窗、不跑测试；源码与产物均为只读核对。
- 方法：先拉 `git log --oneline origin/main -60` 与已合并 PR 清单（`gh pr list --state merged --limit 40`），再逐条核 `docs/remaining-work.md`、`docs/ui-parity-plan.md` 待办条目在 main 树里的代码落点、产物入库情况与无头断言，给出四选一判定。

## 判定口径

每条只落四档之一，不写含糊状态：

- **已完成**：代码落地、断言或产物齐备，剩余项不再是开发/取证欠账。
- **部分完成**：主体已落地，但仍有明确剩余范围（新功能、断言、像素证据或复核帧）；表内写清剩下什么。
- **未开始**：main 上代码 / 产物 / 断言均无对应落点，受环境限制未能取证的也归此档并写明卡点。
- **口径已变更**：原条目描述的前提已被后续批次改变，需按新口径重写或销账；写清新口径与依据。

每条附可核对出处：PR 号 / merge commit / 文档行号 / 源码文件:行号。判定不把「部分完成」写成「已完成」。

## 一、`remaining-work.md` 逐条对账

### 1. 五条「界面批次进行中」（原 §2）

| 条目 | 原状态 | 新状态 | 依据与剩余范围 |
| --- | --- | --- | --- |
| ARC-4 架构守卫 / 目录超标 | 已完成，可销账 | **已完成** | 三处顶层 `.cs` 计数在阈值内，ARC-4 三条已从 `dirs-allowed-over-limit.txt` 移出；全仓无悬空 using。架构守卫后续由 #242 i18n 对账守卫、#236 编码守卫延续。落点 `tests/DataSurf.Architecture.Tests/DirectorySizeGuardTests.cs:11`；台账 `remaining-work.md:18`。 |
| D21 WHERE 字段与本地搜索框补全 | 4 完成 / 2 部分 / 1 未做 | **已完成** | 已落地：ORDER BY 内联输入、Enter 生效、清除、逗号叠加；WHERE 内联条补全已接 `SqlInlineAssistant`；结果网格本地筛选框列名补全见 P2-11（#257）；条件对话框值框列名补全（复用 `FilterCompletionBox`）。**D21 二期**：全局筛选框谓词引擎落地「列 运算符 值」+ AND/OR 组合，11 条断言。**D21 三期**：条件对话框接入共享表达式引擎（谓词覆盖列选）、值位去重样本前 20。**D21 四期**：条件对话框多行谓词（行间 AND/OR，上限 8，删行连接符归位）；筛选表达式会话历史（内存、去重、上限 20、↑/↓ 回填并执行，全局筛选框与条件对话框共享一份，不落盘）。**D21 五期**：全局筛选框值位接入公共值样本提供者 `ValueSampleProvider`（去重前 20、前缀过滤、长值写回原值、0 行不出浮层），与条件对话框同一来源、同列同前缀候选集一致；5 条无头断言，口径见 `docs/d21-expression-filter.md` §11。**D21 六期**：表达式引擎支持成对括号分组与 `NOT` 取反，标准优先级括号 > 比较 / IS > `NOT` > `AND` > `OR`；深度上限 16，不配对 / 多右括号 / 超深判无效不退子串；10 条引擎断言，口径见 `docs/d21-expression-filter.md` §12。10 条无头 / 引擎断言 + 五期 5 条 + 六期 10 条，口径见 `docs/d21-expression-filter.md` §10、§11、§12 与 `docs/d21-condition-dialog-completion.md` §7。谓词覆盖列选已满足列选择；未单列对话框内列名下拉切换控件。 |
| CONSOLE-FINISH（#41 收尾合并） | 功能 6/6，证据 0/33，不能销账 | **部分完成** | 六项生产代码与自检钩子齐备、非常量打点。2026-12-11 重生成入库 9 张帧 + `plan-parse.log`（四库节点 5/6/2/4，`plan_tree=17`，对比度 5.13，明细 `docs/p28-console-finish.md`、`artifacts/ui-console-finish/`）；`.gitignore` 全局 `*.log` 已收窄，`artifacts/**` 取证产物默认可入库。**剩余**：`final-shell.png` 主窗结果网格重跑帧未单独采集；旧口径「33 张」差额帧现有门控无法追溯复现，未伪造。 |
| THEME-EDIT 主题编辑验收链 | 代码与产物在，验收链不完整，不能全额销账 | **部分完成** | 材质策略、编辑器外观、语言事件已真实接线；`artifacts/theme-edit/` 入库 58 张 PNG。**断言已加固（本批）**：自检 7 条底板改 token ARGB 对照、编辑器 6 项读消费侧真实属性、语言 2 帧断 resx 等值，另补 12 条无头断言（见 `docs/p29-assertions.md`）。**剩余**：帧矩阵采集缺口——深色 100%（system/solid）、150/200（mica/acrylic/solid）、深色 150/200、语言同帧对照，归采集线；行号栏底色 / 选区画笔未直读。落点 `DataSurf.Desktop.SelfChecks/Shell/ThemeEditSelfCheck.cs`、`tests/DataSurf.Ui.Headless.Tests/ThemeEditAssertionHeadlessTests.cs`。 |
| VISUAL-AUDIT 视觉审计 | 不能销账 | **部分完成** | `ui-parity-plan.md` §5 实测列仍「待采集 / 待复测」；交互态按 §5.6 口径 PASS 18 / FAIL 0 / 未验证 9。菜单勾选态条目级对勾墨框已离屏闭环（U2，9×6 px，明细 `docs/menu-check-ink.md`）。**剩余**：DataGrip 桌面对照像素（本环境未装 DataGrip，子代理无输入注入通道）；125% 档主窗 / 设置页 / 弹窗帧；9 条指针交互态人工开窗复核；菜单弹出层容器与真实窗帧前景墨色（并入 U1 / U12）。 |

### 2. P0 发布阻塞（需用户拍板，非代码工作）

| 条目 | 原状态 | 新状态 | 依据与剩余范围 |
| --- | --- | --- | --- |
| P0-1 Windows 代码签名 | 暂缓，先不考虑证书 | **未开始** | `docs/release-checklist.md:5-9` 仍记暂缓；无证书、无 CI 接入位、无验证记录。恢复时按该文 11-34 行执行 OV 证书 + 云 HSM，`aot-gate.yml` publish job 插签名步骤并留 `signtool verify /pa /v` 日志。 |
| P0-2 分发通道未定 | 三条路未选定 | **未开始** | `docs/release-checklist.md:22-25` 无选定记录；Store 上架是否做、MSIX 打包形态是否采用均无结论；MSIX/MSI 打包尚未在仓库出现。需拍板后落一行「选定方案 + 日期 + 影响面」。 |

### 3. P1 用户可感知缺陷

| 条目 | 原状态 | 新状态 | 依据与剩余范围 |
| --- | --- | --- | --- |
| P1-1 折叠开关即时生效 | 已修（代码 + 无头断言） | **已完成** | `ApplySettings()` 收尾调 `ApplyFoldingSettings()`，变化即 `RebuildEditorFoldings()`；无头断言 `EditorFoldingApplyHeadlessTests.TogglingFoldingSettingRebuildsImmediately`。落点 `Shell/Navigation/ShellWindow.Tree.cs:107`、`Shell/Editor/ShellWindow.EditorFolding.cs:28-63`。缺桌面帧截图佐证，但功能与断言在，不构成新欠账。 |
| P1-2 右下角锁形开关底边越界 1.0px | 只有审计结论，未修 | **已完成** | #180（`a445ce8`）把状态栏 Border 总高 24→25（1px 上边框 + 24px 内容区），24×24 `.statusIcon` 按钮吃满内容区。2026-12-11 复采 `DS_UI_RENDERBAND` 复核帧：`ToggleButton at=964,876 24×24 bottom=900.0`，`overBottom=0.0px`，不在越界清单内；图标墨框落在 24px 内容区内、无裁切。旧 `artifacts/renderbands/analysis.json` 的 bottom=901 / overBottom=1.0 为 #176 时点旧结论，已作废。证据与量测见 `artifacts/p12-lock-recheck/`（`measurements.txt`、`geometry.txt`）。 |
| P1-3 菜单三条阈值 FAIL | 已修（PR #190，代码 + 无头断言） | **已完成** | 三列骨架：固定 16×16 图标列、标题列、间距 28 独立右对齐快捷键列，项高 24。无头 `MenuItemsHeadlessTests` 两条；2026-12-10 无头批次 10/10 通过。落点 `Shell/Chrome/ShellWindow.MenuItems.cs:17,20,50-57,77-87,104-109`。 |
| P1-4 树两条阈值 FAIL | 已修（代码 + 无头断言） | **已完成** | 选中行左缘 3px 高亮条随选中态显隐；多级缩进每级 18px，箭头/图标/文本整体平移，背景不挂缩进。无头 `TreeRowIndentHeadlessTests`、`TreeRowHighlightFullBleedHeadlessTests` 各三条。落点 `Schema/Tree/SchemaTree.Nodes.cs:102,113,115-123`、`Schema/Tree/SchemaTree.cs:43`。 |
| P1-5 库名候选只做了 PostgreSQL | 三方言真机候选证据已入库 | **已完成** | `DatabaseListSql` 已覆盖 postgres / mysql / sqlserver 三方言；SQLite / Redis 回落空串。三方言连探针库真机比对：候选集合与独立目录查询真实清单双向子集相等（PG `datasurf_cmp / datasurf_probe / postgres`，MySQL `datasurf_probe / datasurf_probe2`，SQL Server `datasurf_it / datasurf_probe`），系统库过滤干净、未发现缺陷；SQLite / Redis 空串口径锁定。第二批闭环失败 / 低权限回落链路：错口令 / 不存在库 / 端口不通 / 低权限四类场景真机断言异常归类、回落当前库、不含明文密码、10s 内返回（测试 `DatabaseCandidateFallbackHeadlessTests`，10 条 Fact；MySQL 受限账号候选裁剪已验，PG / SQL Server 库名公共可见不可裁剪，已登记原因）。证据与未覆盖项见 `docs/p15-db-candidates.md`；测试 `DatabaseCandidateEvidenceHeadlessTests`（3 真机 Fact + 2 点 Theory）。落点 `Shell/Documents/ShellWindow.Sessions.cs:85-119`。 |

### 4. P2 验收证据缺口

| 条目 | 原状态 | 新状态 | 依据与剩余范围 |
| --- | --- | --- | --- |
| P2-1 §5 实测像素表未回填 | 待采集 / 待复测 | **部分完成** | DataSurf 侧已无头实测并锁 9 条断言（`ParityMeasureHeadlessTests`）：弹窗分页按钮高 32、图标 16×16、图标-文字 8、标签字号 12，Rail 按钮高 28、间距 4，列表行 / 向导行图标 16×16，向导 footer MinWidth 88/96；明细与不可测项见 `docs/p51-pixel-backfill.md`，§5 表已回填。**剩余**：DG 实测列仍未采（本环境未装 DataGrip、无输入注入通道）；设置窗卡片 / 标签列宽 / 徽标内边距等无头未直测项待开窗帧复核。卡点见 §5.7。 |
| P2-2 125% 缩放档整体缺失 | 125% 仅 4 张网格截图 | **部分完成** | 2026-12-11 补 `artifacts/zoom-125/` 10 帧：主窗真实 zoom 档 125（`main-window-125.png` 1440×900，树行高中位 30.0 px）、7 个设置页 + 2 个弹窗页 RTB scale=1.25（设置窗 1150×825、弹窗 1245×799）。**本批复核（`docs/zoom-percent-wiring.md`）**：原记「设置页 / 弹窗控件未接 `ZoomPercent` 字体 / 行高重排」核实为**设计约束而非缺陷**——`ZoomPercent` 作用域限网格 + 结构树，外壳与对话框字号固定；该两类 125% 帧为 RTB 位图放大属既有口径，不再作为待修债。**剩余采集项**：弹窗 Advanced / Security / Schemas 三页 125% 帧缺；控件逻辑 Bounds 未回读；四档逐档出图量测线性、误差 ≤1 逻辑像素的矩阵未闭环；DG 2026.3 网格绝对像素外部对照缺。明细见 `docs/p22-zoom-125.md`、`artifacts/zoom-125/`。 |
| P2-3 9 条交互态未验证 | 9 条未取证 | **部分完成** | 代码接线大多已修：图标 16px 收口（#214）、树三态可区分（#207）、页签热区与溢出下拉（#216）、折叠三态画刷（#211）、光标色取 Accent（#211）、分割条 hover（#217）。2026-12-11 本批补 8 条无头断言：图标常态透明底与悬停/按下可区分、树选择模型回写与选中优先悬停、关闭钮图标热区内居中、溢出下拉条目顺序、分割条常态/悬停画刷可区分、光标画刷归属 Accent（明细 `docs/p23-interaction-assertions.md`）。**剩余**：#7 禁用笔画 ≤40% 透明度未实现（Muted 全 alpha，待裁决）；#19 折叠标记行中线对齐、#32 系统装饰圆角阴影无头不可验；五态墨色/真实指针触发态仍需开窗帧复核。清单见 `docs/datagrip-window-checklist.md` §四 W-PAR-*。 |
| P2-4 网格 100% 基线缺失 | 部分闭环 | **部分完成** | `artifacts/grid-baseline/` 已采 PG 探针库 open-table 同框帧：数据行内高 28.0px、表头回读 26.0、表头字形 12×8、行号数字 7×10（#243）；续批 `artifacts/grid-density/` 类型图标与四档密度 24/28/32/36 行内高差 0（#245）。2026-12-11 本批补 `artifacts/grid-raster/` 浅色 100% 带数据 + 首行选中 + 表头类型图标帧（深色 100% 由既有基线 / 密度帧覆盖）：三档行内高 28/42/56 px、base-DIP 均 28.0，选中行底色浅色 (165,210,255) / 深色 (32,65,130)，明细 `docs/p24-grid-raster.md`。**剩余**：DG 2026.3 网格绝对像素外部对照（外部不具备环境，不反推）；bytea 字形样本已由 `grid-bytea/` 闭环。 |
| P2-5 深色 150/200 不全 | 设置页两页有高缩放，深色主窗缺 | **部分完成** | `ui-settings/` 内 appearance、keymap 两页已有浅深 150/200。2026-12-11 补 `artifacts/zoom-dark-hi/` 14 帧：深色主窗 solid 100/150/200 + system 100 对照（树行高中位 24.5 / 36.0 / 47.75 px，DIP 24.5 / 24.0 / 23.88，墨框中位 12.0 / 18.0 / 22 px）；editor / data-sources / sql-execution / grid-export / diagnostics 五页深色 150/200 共 10 帧（RTB 放大口径，墨框中位 150% 19–20 px、200% 23 px）。2026-12-11 本批再补 `artifacts/grid-raster/` 深色结果网格 100/150/200 栅格帧：行内高 28/42/56 px、base-DIP 均 28.0，选中行底色 (32,65,130)，明细 `docs/p24-grid-raster.md`。**剩余**：真实 Win11 会话 system/solid 材质对照（本 RDP 会话回退纯色不可区分）；设置页字段级纯行距 Bounds 回读；深色下不残留黑图标仍需复核。明细 `docs/p25-dark-hi-zoom.md`、`artifacts/zoom-dark-hi/`、`artifacts/grid-raster/`。 |
| P2-6 错误态只有一维 | 仅一张深色 100% | **部分完成** | 原记：四方言浅色连接失败帧 `error-mysql-light` / `error-postgres-light` / `error-sqlite-light` / `error-sqlserver-light`；深色仍仅 `test-failure-dark-100.png` 一张。2026-12-11 二批补 `artifacts/error-states/` 11 帧：弹窗失败浅色 100/150/200 + 深色 150/200、网格 relation 失败浅深 100、网格类型错误浅深 100、编辑器诊断浅深 100；错误文案全文、前景/背景实测色、墨框与状态条红点见 `docs/p26-error-states.md`。2026-12-11 三批修 R1（失败态粘滞，不被异步就绪/刷新提示覆盖）与 R2（失败行走 `Palette.Error` 前景），各配无头回归断言；R3（弹窗失败详情仅在 Flyout）未修，留产品裁决。2026-12-11 四批补 MySQL/SQL Server/SQLite/Redis 各浅深 100% 连接失败帧 + PG 浅色网格 150/200% relation/类型错误帧；Redis 工厂改不可达快速失败。2026-12-11 五批修 R4：Redis 不可达连接只试一次、超时封顶 5s、失败关闭并 Dispose 多路复用器，补 Provider 集成断言，见 `docs/redis-connect-timeout.md`。2026-12-11 六批补 MySQL/SQL Server/SQLite 网格浅深 100% 执行错误帧 + PG 深色网格 150/200% relation/类型错误帧共 14 帧，新增 5 条无头断言锁错误前景色与文案进模型；SQLite 走真 SQL 链路已采，Redis 为命令控制台、无关系型执行链路，判定不适用不采帧。**剩余**：MySQL/SQL Server/SQLite 网格 150/200% 错误态、Redis 认证失败帧（探针未开口令）；错误横幅与可点处理入口产品代码尚未提供；R3 内联错误区是否常态承载失败文案待裁决。 |
| P2-7 token 与批次设计值打架 | 间距 / 高度两套数值并存，未裁决 | **部分完成** | 图标已收口 16px（#228）。**剩余**：源码 `Tokens.cs` 间距 `BlockGap=24`（`:87`）未进 `ui-tokens.md:39` 允许值（2/4/6/8/12/16）；高度 `ToolbarRowHeight=32`（`:59`）未进 `ui-tokens.md:40` 允许值（24/26/28/30）。两套数值仍未裁决对齐，本批未改 token 取值。2026-12-12 裁定（`docs/token-conflicts.md`）：`BlockGap=24`、`ToolbarRowHeight=32` 维持代码常量，几何回读 + 无头断言互锁；`ui-tokens.md` 间距表补 24、控件高表补 32，原「30 编辑器工具条」笔误更正为 32；不改代码常量与既有断言。栅格层 24 / 32 未复现，补帧需求见台账 §3。 |
| P2-8 CONSOLE-FINISH 取证产物未入库 | 仅证据 md，33 张截图零命中 | **部分完成** | 与 §2 CONSOLE-FINISH 同一项。2026-12-11 重跑 `DS_UI_CONSOLEFIN=1`：9 张帧（四库计划帧 + 5 场景帧）与 `plan-parse.log` 已入库；`.gitignore` 全局 `*.log` 收窄为根/`tools/` 临时日志，`artifacts/**` 证据产物白名单例外并重新排除 bin/obj/*.user 与本地备份，探针实测通过（`docs/p28-console-finish.md` §4）。**剩余**：`final-shell.png` 主窗网格重跑帧未采；旧「33 张」差额帧不可追溯。 |
| P2-9 THEME-EDIT 断言与帧矩阵不足 | 断言缺、缺帧 | **部分完成** | 与 §2 THEME-EDIT 同一项；58 张 PNG 在。**断言部分已加固（本批）**：底板 7 条改 token ARGB 对照、编辑器 6 项读消费侧真实属性、语言 2 帧断 resx 等值，12 条无头断言（`docs/p29-assertions.md`）；实测画刷与登记 token 一致，未发现实现与 token 偏差。**剩余**：帧矩阵采集缺口（深色 100% system/solid、150/200 mica/acrylic/solid、深色 150/200、语言同帧对照）归采集线；行号栏底色 / 选区画笔未直读。测试侧读取本机 `ui.json` 的假红灯已隔离（`docs/test-isolation.md`）。第二批：Log/CrashReporter/SessionRecovery/DiagnosticsPackage 落盘根已补隔离用例，真实 125% 偏好在位复跑全量 1447 通过、`ui.json` 字节数与 SHA 未变（`docs/test-isolation.md` §3.1/§4.1/§5.1）。落点 `ThemeEditSelfCheck.cs`、`ThemeEditAssertionHeadlessTests.cs`。 |
| P2-10 语言热刷新鲜有订阅者 | 订阅点仅 1 处 | **部分完成** | 本批在 `OnLanguageChanged` 收口刷新空态三处、查询页签标题前缀、History/Audit/Outline 三工具窗标题，并补 3 条无头断言；订阅跟随窗口生命周期，关闭即退订。第一批已把 Object/QuickDoc 副标题与按钮、表文档按钮抽 resx 并热刷新，新增 10 键、4 条无头断言，见 `docs/i18n-hardcoded-debt.md`。**第二批**：ObjectPanel / QuickDocPanel / TableDocument / TableEditorWindow 固定文案抽 resx 并热刷新，新增 86 键、4 条无头断言（12 条真读控件文本），见 `docs/i18n-hardcoded-debt2.md`。**剩余**：树分组标签（未连库不渲染、无头不可回读）；网格列头是结果集数据不译；固化列头现状无静态文案；TableDocument 组合 summary 串、`Editing.cs` / `Grid4.cs` / `StructurePage.cs` 内文、TableEditorWindow 表单列头与提交校验文案仍未抽；错误文案全文归 P2-6 采集线。**死键**：66 个 resx 死键已逐条分类（已被替代 38 / 真死历史残留 28，动态拼接 / 间接资源字典 / 测试桩工具各 0），差集、空值、生成物同步、引用缺失、规范违例均 0，见 `docs/i18n-deadkeys-audit.md` §5/§6；本批只审计不删，清理待产品确认另开批次。P2-10 落点清单见 `docs/p210-i18n-hot-refresh.md`，第一批依据见 `docs/i18n-hardcoded-debt.md`，第二批依据见 `docs/i18n-hardcoded-debt2.md`。 |
| P2-11 结果网格本地筛选框补全 | 0 条补全断言 | **已完成** | `TableDocument.cs:41,137-154` 筛选框已接当前结果集列名前缀补全，复用既有 `CompletionAcceptPolicy` / `CompletionSelection` / `CompletionInsertSuffix`；Enter/Tab 接受写回、Esc 关闭保留已键入文本；0 列或单列不出浮层；6 条无头断言（候选集 / Enter / Tab / Esc / 单列 / 空结果）。D21 二期补谓词「列 运算符 值」+ AND/OR 组合，11 条引擎断言，见 `docs/d21-expression-filter.md`。D21 三期条件对话框已接谓词引擎与值样本前 20（见 `docs/d21-condition-dialog-completion.md` §6）；D21 四期筛选表达式会话历史已落共享桶（内存、去重、上限 20，↑/↓ 回填并执行）。**D21 五期**：全局筛选框值位已挂单元格值样本候选，与条件对话框共用 `ValueSampleProvider`，同列同前缀候选集一致，5 条无头断言（含两处一致性断言），见 `docs/d21-expression-filter.md` §11。**D21 六期**：表达式引擎支持括号分组与 `NOT` 优先级，深度上限 16，不配对 / 多右括号 / 超深判无效，10 条引擎断言，见 `docs/d21-expression-filter.md` §12。 |

### 5. P3 台账与文档债

| 条目 | 原状态 | 新状态 | 依据与剩余范围 |
| --- | --- | --- | --- |
| P3-1 台账生成器已失效 | 脚本读已归档路径，头部口径矛盾 | **已完成** | 方案 B（2026-12-11）：`tools/gen-replication-backlog.ps1` 开头加停用声明，不再修复、禁止执行；`replication-backlog.md:3,5` 头部改为「全文手工维护，不设脚本生成段」。放弃修脚本的依据：归档 `docs/archive/datagrip-gap-plan.md` 203 条已由 B1–B12 逐条吸收、旧口径不参与现行依据；现行 coverage 明细为四列格式、部分 / 未实现均为 0，脚本三列正则取不到行；脚本整份覆写 §1–§6 旧版「待派」骨架，分段重写改造量超过 40 行且产出即历史口径。 |
| P3-2 覆盖台账 §4 与总计矛盾 | §4 仍列 114 条未实现 | **已完成** | `docs/datagrip-coverage.md:52` 合计「未实现 0」；`§4`（524 行起）标题已改「未实现清单（历史快照，2026-12-07 前口径）」，526 行注明「本节只作追溯，不作为现状……数字不再与总计相加」。两处事实已对齐，矛盾消掉。 |
| P3-3 全量参考覆盖率两个值 | 17.7% / 17.5% 并存 | **已完成** | `replication-backlog.md:29,110` 均统一为 17.5%（501/2866 = 17.48% 取 17.5%）；无 17.7% 残留。 |
| P3-4 文档路径整体滞后代码分层 | 文档仍写旧 `src\DataSurf\Desktop\...` | **部分完成** | 2026-12-11 本批：全 `docs/` 旧路径逐条核对，141 个 main 已不存在的旧路径改写为现行位置（二级归类补齐到现行子目录），163 个现行存在路径保留，`docs/archive/` 374 处历史快照原样保留；行号抽查 15 条（对齐 9、差 1 行 3、错位 / 失效 3）。明细见 `docs/p34-path-audit.md`。**剩余**：带行号引用未逐条按现行文件重算；精确定位按现行符号名检索。`code-layout.md` 目录记录已同步，无需再补。2026-12-11 晚批（`docs/p34-line-refs.md`）：行号引用守卫 `tools/check-doc-line-refs.ps1` 全量分类 2425（Present 1479 / OutOfRange 156 / MissingFile 0 / Ambiguous 0 / Uncommitted 2 / Archived 788）；短名简写已补全现行完整路径，MissingFile、Ambiguous 清零；OutOfRange 156 条为旧聚合文件拆分后的行号漂移，逐条按现行符号名重定位留后续批次，Present 条目仅通过机器校验。 |
| P3-5 「97 条回填」不可复算 | 归档分项合计 69，差 28 无依据 | **已完成** | 归档 gap-plan §1/§2 分项复算合计 69 条（B2 22 + B6 17 + B7 8 + B8 13 + B9 2 + B10 4 + B11 1 + B12 2），B13 复核回填 21 条另计（`artifacts/b13/ids-b13.txt` 逐条可查）；旧记「97 条」无分项依据、差额 28 查无来源，已按 69 剔除 97，未反推 28。口径见 `replication-backlog.md:22-24`。 |
| P3-6 #169 文档内部口径冲突 | §3 记 7 条已修，§4 仍列同 7 条缺口 | **已完成** | 7 条（#2/#4/#6/#13/#18/#19/#23）逐条回代码复核：`dlg-row`/`dlg-icon`/`dlg-link`/`dlg-segment` 悬停样式与 `TimedToggle` 联动禁用接线均在位；§4 已改为「历史缺口清单（2026-12-11 复核对齐，均已修）」并加口径声明，以 §3 为准。#12/#16 焦点环仍「未证实」：本机无 DG 桌面帧、对话框无输入注入通道，离屏 `Focus()` 不触发 `:focus-visible` 焦点环，留真实键盘交互复核。 |
| P3-7 编码守卫不查行尾形态 | 只查 BOM/UTF-8，残缺行尾与二进制翻转靠事后实测 | **已完成** | 2026-12-11：`tools/check-encoding.ps1` 新增 CRCRLF、TRAILING_BLANK_LINES、EOL_INDEX_NONE / EOL_ATTR_BINARY 三类判定；三次反向验证均见违规 exit≠0、还原后 0 违规 exit 0；基线 32 个文件尾多余空行已归一化。规则、实测与未覆盖项见 `docs/eol-guard.md`。 |
| P3-8 取证跑 exe 无安全数据根开关 | 仅 internal 测试覆盖根，取证跑 Debug/Release 会回写真实 `ui.json`（p26 曾把 4668 B 写成 4406 B、zoom 125→100） | **已完成** | 2026-12-11：`DS_DATASURF_DATA_ROOT` 产品级覆盖落地，集中解析点 `DataSurfRoot.cs`；优先级 internal 覆盖 > 环境变量 > 默认；空串 / 非法字符 / 指向文件回退默认并记警告；设置 / 连接 / 历史 / 日志 / 崩溃 / 恢复 / 审计全部跟随。7 条无头断言（默认路径、env 落地、目录自动创建、internal 优先、端到端写读回真实 ui.json 不变、空串兜底、指向文件兜底），见 `docs/data-root-override.md`。第三批（2026-12-11，`docs/dataroot-pure-resolve.md`）：拆离「问路径即建目录」副作用——`ResolveRoot` / `ResolveLogRoot` / `ResolveSubFolder` 改纯解析，不建目录、不写盘、不回环日志；新增显式 `EnsureRoot`，建目录只由写文件路径负责；9 个调用点逐一核对落盘行为不变，补 4 条回归断言（纯解析不建目录且真实根不变、EnsureRoot 建目录、端到端写设置与导出诊断包落临时根、诊断包导出不碰真实根），复跑全量 1530 通过 0 失败。 |

## 二、`ui-parity-plan.md` 缺口段对账

| 缺口段 | 原状态 | 新状态 | 依据与剩余范围 |
| --- | --- | --- | --- |
| §5.1 主表四行：Settings / Data Sources and Drivers / New Data Source 向导 / Test Connection 结果区 | 待采集，未开始 | **部分完成** | `ui-parity-plan.md:254-257` 已回填 DataSurf 侧现状：弹窗 / 向导几何无头实测并锁断言，Settings 与 Test Connection 结果区为声明值未直测；DG 实测列仍「未采：本机无 DataGrip 桌面与输入注入通道」，卡点为 DG 桌面帧缺（§5.7），本轮无 DataGrip 实拍。明细 `docs/p51-pixel-backfill.md`。 |
| §5.2 主窗七测点：标题/页签条高、状态栏高、树行高、内容区背景、状态栏背景、分隔线、图标笔画 | 待复测 | **部分完成** | 树行高代码侧 PASS（#11，`BaseRowHeight=24`，100% 实测 24.2px，`:271`）；图标已统一 16px（`:275`）。**剩余**：标题/状态栏高、浅深背景、分隔线、图标笔画高的 DG 物理像素复测仍缺；主题分列不可直比。 |
| §5.3 弹窗与设置页十三测点：外边距 / 分组间距 / 标签-输入 / 输入-按钮 / 按钮间距 / 列表内边距 / 表头-首行 / 按钮高 / 图标尺寸间距 / 分页标签高 / 卡片内边距行距 / 标签列宽 / 徽标内边距 | 待复测 | **部分完成** | `ui-parity-plan.md:291-305` 已回填 DataSurf 侧：弹窗分页按钮高 32、图标 16、图标-文字 8、标签字号 12，Rail 按钮高 28、间距 4，列表行 / 向导行图标 16，向导 footer MinWidth 88/96 为无头实测；外边距 / 分组间距 / 卡片内边距 / 标签列宽 / 徽标内边距等为代码声明值未直测。DG 实测列仍「未采：本机无 DataGrip 桌面与输入注入通道」；不可测项与建议采法见 `docs/p51-pixel-backfill.md` §5。 |
| §5.4 九条未验证交互态：#5/#7/#8/#14/#15/#19/#21/#31/#32 | 未验证 9 | **部分完成** | 代码接线多已修（见 P2-3）；2026-12-11 补 8 条无头断言覆盖图标常态/悬停/按下、树选中/失焦/悬停与选择模型、页签热区与溢出顺序、分割条常态/悬停、光标画刷归属（`docs/p23-interaction-assertions.md`）。**剩余**：#7 禁用透明度压淡未实现待裁决；#19 折叠行中线对齐、#32 系统装饰无头不可验；真实指针悬停/按压/失焦/禁用态墨色像素复核仍未做，清单挂 `docs/datagrip-window-checklist.md` §四。 |
| §5.5 缩放档位缺口：网格 100% 同框基线 + 表头/行高/图标三档 | 缺口收窄为网格基线与三档 | **部分完成** | #243 网格 100% 同框基线帧、#233 90 档放行（`Levels=[90,100,125,150,200]`）、#238 200% 档行高与图标 slot 已补；#245 类型图标与四档密度闭环；2026-12-11 本批 `artifacts/grid-raster/` 补浅色 100% 带数据帧与深色网格 100/150/200 栅格矩阵，行内高 base-DIP 均 28.0，明细 `docs/p24-grid-raster.md`。**剩余**：DG 2026.3 网格绝对像素外部对照；bytea 字形样本已由 `grid-bytea/` 闭环。 |
| §6.2 Appearance 页「界面字号」 | 登记缺失，无控件消费 | **口径已变更** | 2026-12-11 独立批次裁定为设计不适用（非缺陷）：网格单元格字号归 `GridFontSize`、编辑器字号归 `EditorFontSize`、外壳与结构树标签固定 token 三档，现有设计内没有第二处可落的在域落点；`UiFontSize` 字段 / `Draft` 往返 / 持久化保留向前兼容，设置页下拉入口与自检钩子移除。依据 `docs/ui-font-size-ruling.md`；`ui-parity-plan.md:490` 已结清。 |
| §9.4 缩放 90 档「待回改」注释（`ui-parity-plan.md:849`） | 另一 PR 进行中，代码 `Levels=[100,125,150,200]`、90 钳到 100 | **口径已变更** | 该 PR 已合入：#233（`8249554`，`feat(ui): 缩放档位纳入 90% 档并放行 0.9 系数`），源码 `UiScale.cs:16,25,30` 为 `MinPercent=90`、`Levels=[90,100,125,150,200]`、90→0.9 系数；§4.1（`:86`）与 §5.5（`:363`）已按五档回改。849 行旧注释描述的「90 钳到 100」前提已不成立，应删除或更新为本批口径。 |

## 三、计数汇总（基线 `6c2e5bf`）

| 判定档 | remaining-work 条目 | ui-parity-plan 缺口段 | 合计 |
| --- | --- | --- | --- |
| 已完成 | 15（ARC-4、P1-1、P1-2、P1-3、P1-4、P1-5、D21、P2-11、P3-1、P3-2、P3-3、P3-5、P3-6、P3-7、P3-8） | 0 | **15** |
| 部分完成 | 14（CONSOLE-FINISH、THEME-EDIT、VISUAL-AUDIT、P2-1、P2-2、P2-3、P2-4、P2-5、P2-6、P2-7、P2-8、P2-9、P2-10、P3-4） | 5（§5.1、§5.2、§5.3、§5.4、§5.5） | **19** |
| 未开始 | 2（P0-1、P0-2） | 0 | **2** |
| 口径已变更 | 0 | 2（§6.2 界面字号、§9.4 90 档注释） | **2** |

> 说明：CONSOLE-FINISH / THEME-EDIT 在 remaining-work §2 与 P2-8 / P2-9 是同一项的两处记录，上表按条目去重计数，不重复累加。
>
> 2026-12-11 本批（`docs/p24-grid-raster.md`）：P2-4、P2-5 剩余范围收窄，但仍各有外部对照 / 真实会话材质等未闭环项，均维持「部分完成」，计数未变（部分完成 16、合计 19）。
>
> 2026-12-11 二批（`docs/p26-error-states.md`）：P2-6 覆盖扩到弹窗多档 + 网格/编辑器错误态 11 帧，但仍缺其余方言与浅色网格高缩放帧、错误横幅入口，维持「部分完成」，计数未变（部分完成 15、合计 18）。
>
> 2026-12-11 三批（`docs/p26-error-states.md`）：P2-6 的 R1 失败态粘滞、R2 失败行错误色已修并配无头断言；R3 失败详情仅在 Flyout 未修，方言帧与高缩放帧仍缺，维持「部分完成」，计数未变（部分完成 15、合计 18）。
>
> 2026-12-11 四批（`docs/p26-error-states.md`）：P2-6 补 MySQL/SQL Server/SQLite/Redis 浅深 100% 连接失败帧与 PG 浅色网格 150/200% 错误帧；仍缺 SQLite/Redis 网格错误帧、其余方言网格高缩放帧、Redis 认证失败帧与错误横幅入口，维持「部分完成」；D21 收口后汇总为部分完成 14、合计 17。
>
> 2026-12-11 五批（`docs/redis-connect-timeout.md`）：P2-6 关联缺陷 R4 修复——Redis 不可达快速失败（ConnectRetry=1、超时 5s 封顶）并释放失败路径多路复用器，补 4 条 Provider 集成断言；P2-6 状态不变，维持「部分完成」，汇总计数未变（部分完成 14、合计 17）。
>
> 2026-12-11 六批（`docs/p26-error-states.md`）：P2-6 补 MySQL/SQL Server/SQLite 网格浅深 100% 执行错误帧与 PG 深色网格 150/200% 错误帧共 14 帧，新增 5 条无头断言锁错误前景色与文案进模型；SQLite 走真 SQL 链路已采，Redis 为命令控制台、无关系型执行链路，判定不适用不采帧；仍缺 MySQL/SQL Server/SQLite 网格高缩放帧、Redis 认证失败帧与错误横幅入口，维持「部分完成」，计数未变（已完成 15、部分完成 14、合计 19）。
>
> 2026-12-11 三批（`docs/p34-path-audit.md`）：P3-4 旧路径引用已逐条核对并改写为现行位置（141 已改 / 163 保留 / 374 归档快照），但带行号引用未逐条按现行重算，仍维持「部分完成」，计数未变。
> 2026-12-11 晚批（`docs/p34-line-refs.md`）：行号引用守卫 `tools/check-doc-line-refs.ps1` 全量分类 2425（Present 1479 / OutOfRange 156 / MissingFile 0 / Ambiguous 0 / Uncommitted 2 / Archived 788）；短名路径补全后 MissingFile、Ambiguous 清零；OutOfRange 156 条逐条按现行符号名重定位留后续批次，仍维持「部分完成」。
>
> 2026-12-11 四批（`docs/d21-expression-filter.md` §10）：D21 多行条件与筛选表达式会话历史收口，判「已完成」；部分完成 14、合计 17。
>
> 2026-12-11 五批（`docs/d21-expression-filter.md` §11）：全局筛选框值样本候选收口，P2-11 由「部分完成」改判「已完成」；已完成 15、部分完成 13、合计 16。
>
> 2026-12-11 六批（`docs/d21-expression-filter.md` §12）：表达式引擎括号分组与 `NOT` 优先级收口，仍属 D21 / P2-11 已完成范围；计数未变（已完成 15、部分完成 13、合计 16）。
>
> 2026-12-11 七批（`docs/i18n-deadkeys-audit.md`）：66 个 i18n 死键逐条分类审计——已被替代 38、真死历史残留 28、动态拼接 / 间接资源字典 / 测试桩工具各 0；差集 / 空值 / 生成物同步 / 引用缺失 / 规范违例均 0，无中文硬编码入 en 侧。本批只审计不删键，清理须产品确认另开批次；P2-10 仍维持「部分完成」，计数未变（已完成 15、部分完成 13、合计 16）。
>
> 2026-12-11（`docs/ui-font-size-ruling.md`）：§6.2「界面字号」裁定为设计不适用（非缺陷），字段 / 持久化保留、设置页下拉入口移除；该项原未计入 P0/P1/P2/P3 待办条目，口径已变更 1→2，合计 17。
>
> 2026-12-12（`docs/p51-pixel-backfill.md`）：P2-1 由「未开始」改判「部分完成」——DataSurf 侧弹窗 / 向导几何无头实测并锁 9 条断言，§5 主表 / §5.2 / §5.3 已回填；DG 侧因环境不具备仍未采，设置窗卡片 / 标签列宽 / 徽标内边距等未直测项待开窗帧复核。汇总：已完成 15、部分完成 14（含 P2-1）、未开始 2、口径已变更 2，缺口段部分完成 5、未开始 0。
>
> 2026-12-12（`docs/p68-baseline-audit.md`）：§6.8 代码属性基线 40 测点逐条复核并回改——一致 10、过时 18、部分过时 11、无对应实现 1；新增本地守卫 `tools/check-parity-baseline.ps1`（退出 0/1，未接 CI 阻断）。无头未直测项仍归 P2-1 既有缺口，本批不新开任务；P2-1 仍维持「部分完成」，计数未变。
>
> 2026-12-12（`docs/diag-export-isolation.md`）：诊断包导出隔离测试并行竞态修复——补 internal `DiagnosticsPackage.TestTempRootOverride` 接缝（生产默认 `null`、行为不变），暂存目录指到用例独立根，断言只查独立根与真实 AppData，不再扫全局临时目录；旧全局扫描口径 6 轮 4 红、新独立根口径 5 轮全绿的反向验证留证。属测试稳定性缺陷修复，不改变功能台账计数；无新增待办，全量 1543 通过 0 失败。
>
> 2026-12-13（`docs/perf-baseline.md` §10）：对象树加载 N+1 批量修复——快照段按容器批量取列/索引/外键，树侧复用快照明细，单次往返 235→4 趟；探针口径中位 2875.6→1455.3ms（-49.4%）、P95 4403.6→1934.0ms（-56.1%），补 3 条探针门控断言。属性能优化，不改变功能台账计数；服务端目录查询残留成本留后续专项。
>
> 2026-12-13（`docs/perf-baseline.md` §11）：PG 列目录查询由 `information_schema` 改写为 `pg_catalog` 直连——主键一次 `pg_index` 展开、注释直取 `col_description`、类型 `format_type`；服务端列计划 129.4→4.5ms，直测列 SQL 中位 137.4→9.9ms，快照 total 中位 1455.3→33.1ms；新旧实现逐字段 diff=0。顺带修复 PG 批量方法未绑定 `IDbSession` 槽位、静默回退逐条循环的缺陷。MySQL/SQL Server/SQLite/Redis 未动，同手法可后移。属性能优化，不改变功能台账计数。

## 四、本批未触碰范围

- 源码仅补自检 / 测试链路钩子（`App.SelfChecks.Grid.cs`、`Dlg2SelfCheck.cs`、`ConnectDialog.TestHooks.cs`、`ShellWindow.Status.cs`、`ShellWindow.TestHooks.cs`），产品代码不调用，不改变生产行为；新增采集/量测脚本在 `tools/`。
- 未把任何「部分完成」判成「已完成」，也未把声明色值 / 阈值改成实测值。
- 历史条目全部保留，仅在其后追加新状态与依据；已闭环项不删除原记录。
