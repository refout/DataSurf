# 文档索引（INDEX）

本页是 `docs/` 的入口：每份现行文档一行，标注用途、状态、唯一权威范围与最后更新日期；归档区单列在文末。口径冲突时，以「唯一权威范围」列指定的文档为准，归档文档不作为开发依据。

## 现行文档（active）

| 文档 | 用途 | 唯一权威范围 | 最后更新 |
| --- | --- | --- | --- |
| `docs/ui-parity-plan.md` | UI 对齐计划（P4 设置页 / 数据源弹窗 / 外壳审计 / 结果网格）与 DataGrip 实测对照、未验证缺口 | **UI 对齐唯一口径**；网格、设置页、弹窗的验收只认本文 | 2026-12-10 |
| `docs/p61-comment-ssh-persistence-audit.md` | #61 注释与 SSH 持久化收口核查：comment 落盘回填、`<id>:sshKeyPass` 凭据隔离往返、其余 SSH/连接字段逐项取证 | 本核查结论唯一依据；持久化缺口与未接线项以本文证据为准 | 2026-12-11 |
| `docs/code-layout.md` | 工程目录摆放规则、分层边界、文件规模与命名门槛、拆分记录 | **目录结构、分层边界、行数与方法门槛的唯一依据**；其它文档不得自写行数/方法数字 | 2026-12-07 |
| `docs/comment-conventions.md` | 注释写法与 `#region` 使用规则 | 注释与 region 规范唯一依据 | 2026-12-06 |
| `docs/datagrip-coverage.md` | DataGrip 内置 action 覆盖台账（数据库核心域 539 条 / 全量 2866 条基线映射） | **action 实现状态主口径**；未实现 / 部分 / 已实现的判定以本台账为准 | 2026-12-07 |
| `docs/replication-backlog.md` | 复刻批次台账（全文手工维护；生成脚本 `tools/gen-replication-backlog.ps1` 已于 2026-12-11 停用，禁止执行） | 批次排期、回填状态唯一台账；条目增减直接改正文 | 2026-12-11 |
| `docs/remaining-work.md` | 剩余工作清单：五条「界面批次进行中」逐条判定、P0–P3 排期明细、四份文档未完成标记的归并、边界项排除 | **「还剩什么没做」的唯一回答**；批次状态存疑时先看本文 | 2026-12-11 |
| `docs/connect-dialog-interaction-states.md` | 数据源对话框 27 条交互态审计：悬停 / 按下 / 禁用 / 焦点环 / 选中 / 只读对照、取证手法与历史缺口清单 | 对话框交互态判定与取证口径依据；§4 为历史缺口，条目状态以 §3 对照表为准 | 2026-12-11 |
| `docs/backlog-reconcile.md` | backlog 台账对账：`remaining-work.md` 与 `ui-parity-plan.md` 待办按 main 实际完成情况逐条收口（已完成 / 部分完成 / 未开始 / 口径已变更四档判定，附 PR 号、merge SHA 或文档行号依据） | 本批台账状态收口的对账依据；条目新状态与剩余范围以本文为准，历史条目在原文档保留 | 2026-12-11 |
| `docs/perf-baseline.md` | 性能与交付基线阈值、采集环境；冷启动 / 三方言连接 / 树加载 / 网格渲染 / 滚动帧耗时五项实测基线（中位 + P95）与可比性说明 | 性能报警阈值与后续优化对照唯一依据；换机器或升级 SDK 后重采刷新 | 2026-12-12 |
| `docs/aot-size-coldstart.md` | #44 AOT 体积与冷启动基线：本机缺 MSVC C++ 工具链致 AOT 链接阻塞（失败日志留证）；Release 自包含 IL 代理体积分项（主机 / 自有程序集 / 第三方与运行时、含 / 剔除 PDB）与冷启动 5 轮中位 3447.0 ms、体积瓶颈清单、未覆盖项与复现命令 | AOT 体积 / 冷启动阻塞结论与 IL 代理基线唯一归档；IL 数字不冒充 AOT，AOT 待工具链环境补采 | 2026-12-14 |
| `docs/grid-null-sumnull.md` | #45 网格取证：SQLite 多列 ORDER BY 的 NULL 落点（ASC/DESC 行序表），匹配数与 SUM 摘要串空集 / 千分位 / 小数三态本侧真实渲染文本；远端 PG 19.0 / MySQL 8.4.13 / SQL Server 16.00.4315.2 新端口实测 NULL 落点（PG 默认 NULLS LAST/FIRST，MySQL/MSSQL 视 NULL 为最小值），DG 同框对照缺；断言落点与复现命令 | B9 NULL 落点与 B10 摘要串结论唯一归档；远端方言已在新端口真机补采，不用 SQLite 外推 DG 显示值 | 2026-12-15 |
| `docs/header-icon-ink-20261214.md` | 表头类型标记 / 漏斗 / 排序箭头 / 未排序槽 / 分页条六钮两侧真实像素量测：DG 列头带连通域实测值、DS 宿主自检 `DS_UI_HEADER_INK` 出图回读值、落值与复现命令 | 表头图标尺寸与灰度口径的唯一实测归档；两侧灰度已对齐，形状差归 #57 | 2026-12-14 |
| `docs/column-layout-persistence-20261214.md` | 表数据页列布局持久化：DataGrip `TableFileEditorState$Column` 字节码字段、可见列/顺序/固定的落盘键与编码、已覆盖与未覆盖项 | 列布局持久化行为与实现口径的唯一依据；列宽与显示类型未覆盖项以本文为准 | 2026-12-14 |
| `docs/test-connection-details-20261214.md` | #37 测试连接结果区：DataGrip 2026.3 成功/失败面板实拍、边框与文字墨迹行列量测、DataSurf Flyout 对齐值与长错误折行、类型下拉选中项复用残留 | 测试连接结果区几何与成功/失败两态证据的唯一归档 | 2026-12-14 |
| `docs/grid-perf-20261214-100k.md` | 10 万行结果网格装载实测：改前 30.8s 的根因（订阅状态下逐行 Add、每行重建类型名数组）、改后 0.51s、内存与容器数；5000 表库连接 21s / 树 42s 的实测与「瓶颈不在 SQL」的定位 | 10 万行网格装载与 5000 表结构加载的性能口径依据；滚动 60fps 与结构树按需物化两项未收口，以本文为准 | 2026-12-14 |
| `docs/icon-map-20261214.md` | §4.2 五个无 Fluent 近似的图标：DataGrip 原始 SVG 条目、动作到图标的字节码常量、16×16 几何与外接框、颜色映射、代码落点与复算命令 | 五个图标形状与来源的唯一依据；`artifacts/dg-icons/` 与 `tools/measure_dg_icons.py` 配套 | 2026-12-14 |
| `docs/ui-acceptance.md` | 功能交付验收台账（测试 / 真实库 / 点击路径 / 截图四样证据） | 界面与功能交付的验收依据；`dotnet test` 通过不算完成 | 2026-12-07 |
| `docs/ui-tokens.md` | 界面颜色、字号、间距、控件高度数值与三层 token 结构；实拍实测值与主题/图标资源设计值分列并存 | **界面像素数值唯一出处**；控件里不另写裸数字；设计值不等于实拍值，冲突项待裁决 | 2026-12-12 |
| `docs/token-conflicts.md` | P2-7 token 与设计值冲突裁定：BlockGap=24、ToolbarRowHeight=32 逐项对照（旧口径 / 几何回读 / 栅格实测 / 定案值 / 依据帧 / 代码落点）、推导与未解冲突补帧需求 | 本轮间距 / 行高冲突定案唯一归档；栅格复现待补帧，现行源码落点以仓库实际位置为准 | 2026-12-12 |
| `docs/dev-environment.md` | 本机开发环境、取证工具位置与限制 | 环境与工具位置依据；换机时重写本页 | 2026-12-03 |
| `docs/i18n-plan.md` | 国际化基础设施规则与文案抽取排期 | i18n 底座与抽取批次依据 | 2026-12-07 |
| `docs/datagrip-actions.txt` | DataGrip 2026.3 内置 action id 基线清单（2866 条） | `datagrip-coverage.md` 台账的基线输入，不单独判定状态 | 2026-12-05 |
| `docs/architecture-review.md` | 架构盘点、超标目录与拆分批次、分层落地检查项 | 目录拆分批次与分层检查项依据；行数 / 方法门槛以 `code-layout.md` 为准 | 2026-12-07 |
| `docs/cleanup-log.md` | 历次文档、分支、缓存与证据归位的清理记录 | 清理动作与去向的追溯记录 | 2026-12-07 |
| `docs/index.md` | 官方文档功能矩阵的三个入口与覆盖统计 | 文档驱动复刻的阅读顺序 | 2026-12-07 |
| `docs/datagrip-doc-feature-matrix.md` | DataGrip 2026.3 官方文档 11 个主题 × 我们侧实现状态的 5 列矩阵（254 行） | **官方文档口径的唯一映射表**；判定与代码落点以本文为准 | 2026-12-07 |
| `docs/datagrip-doc-deltas.md` | 官方文档与我们侧实现的硬冲突差异（D1–D18） | 文档语义与实现分歧的唯一清单；修复或放弃必须在此登记 | 2026-12-07 |
| `docs/datagrip-ledger-gaps.md` | 文档有、539 条 action 台账未登记的遗漏清单（39 条，含建议登记形态） | 台账补登的来源清单；落地后回填 `datagrip-coverage.md` | 2026-12-07 |
| `docs/datagrip-window-checklist.md` | 必须开窗人工验证的条目（W1–W25） | 开窗取证任务清单依据 | 2026-12-07 |
| `docs/quality-audit-20261207.md` | 只读代码质量审计（Q-01–Q-15，含实测证据） | 代码质量整改项的来源清单；修完逐条销账 | 2026-12-07 |
| `docs/render-band-audit.md` | 主窗右缘竖带与底部横带的像素级审计：度量、扫描判据、越界控件、参考裁片对比与复跑步骤 | **渲染带结论唯一依据**；再报同类现象先按本文口径复跑 | 2026-12-09 |
| `docs/cs1591-plan.md` | CS1591 缺 XML 注释缺口的分期收口计划、每期范围与计数闸门 | CS1591 分期范围、计数基线与防回退门槛唯一依据；注释文风仍以 `comment-conventions.md` 为准 | 2026-12-07 |
| `docs/cs1591-gate.md` | CS1591 编译门禁收口：Core 升级为阻断、各工程缺口探测表、反向验证记录与后续补齐顺序 | 门禁加固口径与待补齐工程清单唯一依据；具体注释写法仍以 `comment-conventions.md` 为准 | 2026-12-11 |
| `docs/release-checklist.md` | 发布前置条件：Windows 代码签名（证书类型 / 签名对象 / 时间戳 / CI 接入位）与其他平台签名现状 | **发布阻塞项唯一清单**；未勾完成的项不得分发对应平台产物 | 2026-12-08 |
| `docs/credential-storage.md` | 密码落盘后端、密文格式、旧配置迁移、不可用降级路径与日志 / 诊断包脱敏约束 | **凭据存储口径唯一依据**；后端选型、格式与降级判定以本文为准 | 2026-12-08 |
| `docs/task47-acceptance-20261210.md` | 任务 #47 验收证据归档：构建 / 测试 / 格式 / 三平台 Release / 五库冒烟 / Redis 探针 / 截图复核的实测数值与产物清单 | #47 验收结论与对应证据路径的唯一归档；数值以本文登记的实测日志与截图为准 | 2026-12-10 |
| `artifacts/zoom-34/measurements.txt` | #34 四档缩放（90/100/125/150）主窗真实帧与树行高、图标墨框实测像素 | 实测像素来自 DS_UI_SHOT 渲染帧，不做套算；90 档被代码钳到 100，口径冲突见 `artifacts/evidence-debt-41/debt.md` C1 | 2026-12-10 |
| `artifacts/pixel-review-38/review.md` | #38 菜单 / 按钮 / 图标 / 页签 / 分割条 / 浮层 / 树三态视觉口径独立复核表 | 19 项：16 项已复核、3 项未采集；证据路径与实测值逐项登记 | 2026-12-10 |
| `docs/evidence-button-splitter-bands.md` | #38 残留三项（文本按钮高/内边距/最小宽、纯图标 28×28、浮层外投影）真实开窗像素补采证据：截图、量测方法、实测值与声明差异、结论 | 本批三项像素带实测值与差异登记的唯一归档；与 `ui-tokens.md` 口径冲突时以实测为准并保留差异标注 | 2026-12-11 |
| `docs/evidence-button-tristate.md` | 文本按钮悬停 `#232528` / 按下 `#26303D` / 禁用前景 `#9A9EA6` 三态画刷接线复核：样式落点、presenter/TextBlock 前景根因、帧来源标记、逐项实测值与无头断言 | 三态画刷归属与像素复核的唯一归档；离屏 RTB 兜底帧的适用边界以本文为准 | 2026-12-11 |
| `docs/evidence-button-minwidth.md` | 文本按钮最小宽 72 接线复核：常态/按下/禁用三态色带实测、浅色浮层外阴影补采、窄控件让位口径与实测差异登记 | 最小宽 72 落地结论与本批色带实测值唯一归档；态画刷归属差异以本文登记为准 | 2026-12-11 |
| `docs/evidence-light-theme.md` | 浅色主题视觉批次取证：按钮常态 / 悬停 / 按下 / 禁用、浮层 body / 边框 / 圆角 / 投影、结构树焦点 / 失焦 / 悬停三态浅色画刷接线复核；实例回读与离屏帧实测逐项对照、外延阴影与树帧受限标注、既有无头断言覆盖 | 浅色按钮三态 / 浮层容器 / 树三态口径与本批实测值唯一归档；离屏帧受限项以本文标注为准 | 2026-12-11 |
| `docs/evidence-menu-submenu.md` | #66 菜单子菜单交互收口：子菜单行几何 / 前景对齐顶层口径、浮层容器底色 / 圆角 / 投影接线、勾选态前景绑定链；收口批补二级弹出 Border 同口径投影、分隔线无口径裁定、回读实测值与 detached 弹窗像素残留登记 | 子菜单口径与勾选态接线复核唯一归档；二级投影回读在 `artifacts/menu-popup/`，弹出层像素带未采项以本文第 5、6 节残留为准 | 2026-12-11 |
| `docs/evidence-display-type-20261214.md` | #66 更改显示类型子菜单与本地筛选器变体：grid-plugin 描述文件的子菜单结构、ChangeColumnDisplayTypeAction 字节码的二进制 7 项 / 数值 4 项、DataGridBundle 中英文实名、我方枚举与渲染支、UUID 交换字节序与时间戳三档解释 | 显示类型与本地筛选器菜单的取证与判定依据 | 2026-12-14 |
| `docs/parity-consistency-pass2.md` | 第二波 parity 文档与实测结论一致性核查：图标 16px 收口、按钮最小宽 72 未强制、浮层阴影带实测、缩放 90 档待回改标记的逐条判定 | 本批口径回改与遗留项的核查依据；`artifacts/` 台账状态以另线回填为准 | 2026-12-11 |
| `docs/archive-pass.md` | A 批文档归档整理：全量盘点三分判定、现行留存清单、既有归档区引用路径修正点与待人工确认清单 | 本轮归档判定与悬空引用修正的依据；待确认文档未归档，留 root 待 owner 判定 | 2026-12-11 |
| `artifacts/evidence-debt-41/debt.md` | #41 证据债台账：未采集项的缺口、原因与补采条件 | A 类 8 项、B 类 11 项、C 类 1 项口径冲突；补采条件逐项写明 | 2026-12-10 |
| `artifacts/worktree-audit-42/audit.md` | #42 工作树与分支只读核对：在途 / 可清 / 本地分支状态 | 只读核对，未移除或修改任何 worktree；squash 合并状态需在 GitHub 复核 | 2026-12-10 |
| `docs/branch-cleanup-audit-20261210.md` | A 批远端历史分支只读清理前置审计：218 个远端头三桶分类（可删 / 保留 / 待人工判）、可删清单与待人工判证据 | 远端分支清理前置核对依据；本审计不删除任何分支，执行删除须另行授权 | 2026-12-10 |
| `docs/branch-cleanup-plan.md` | 远端历史分支清理方案：235 个远端头四桶分类（可删 / 可删标注 / 人工确认 / 不删）、桶 1+2 可删清单、桶 3 人工确认清单、默认 DryRun 删除脚本用法与授权前置 | 分支清理清单与脚本口径唯一依据；本批不删除任何分支，真正执行须用户另行授权 | 2026-12-12 |
| `docs/branch-cleanup-triaged.md` | 桶 3 四条 CLOSED 未合并分支逐条裁定：改动内容、main 等价实现证据、PR 关闭原因与替代 PR、已被替代 / 仍缺 / 不再需要结论 | 桶 3 分支取舍与清理依据；本批只读，不删分支、不改 PR | 2026-12-12 |
| `artifacts/evidence-34-38-41-42/three-green.md` | 证据批三绿记录：构建 0 错误、格式无差异、测试免跑理由与改动范围核对 | 闸门退出码与范围核对的唯一记录；未改产品/测试/工具代码 | 2026-12-10 |
| `docs/pixel-review-final.md` | #38 整体像素复核收官：全仓已采证据与声明值逐项对账总表（四态：一致 50 / 有差异登记 4 / 未采集 8 / 口径冲突 0）、未采集清单与冲突清单；取代 `artifacts/pixel-review-38/review.md`；U6 图标 slot 线性、U11 200% 档行高、X2 树行高文档口径、X3 网格行高语境裁定已闭环；U12 菜单浮层外延羽化带待真实屏帧；B11 网格基线、六类类型图标与四档密度已闭环，仅余 DG 2026.3 外部对照（外部不具备环境、不反推） | 本轮视觉像素对账结论与差异登记的唯一汇总；旧复核表仅作历史快照，数值以本文为准 | 2026-12-11 |
| `docs/toolchain-encoding.md` | 工具链编码口径根治：BOM / 行尾 / UTF-8 / 二进制判定口径、校验脚本与 CI 阻断守卫、存量违规清单 | 编码与 BOM 口径唯一依据；ps1 带 BOM、其余文本无 BOM 的规则以本文为准 | 2026-12-11 |
| `docs/eol-guard.md` | 行尾形态守卫：CRCRLF 残缺序列、文件尾多余空行、工程文件 git 二进制 / 索引判定三类规则、三次反向验证实测与存量修复清单 | 行尾形态判定口径与未覆盖项依据；脚本见 `tools/check-encoding.ps1` | 2026-12-11 |
| `docs/ci-doc-guards.md` | 文档守卫 CI：§6.8 常量基线对齐 + docs 行号引用漂移阻断；基线豁免口径、本地复跑、故意违规验证记录与误报处理 | 文档守卫接入与基线维护唯一依据；脚本见 `tools/check-parity-baseline.ps1`、`tools/check-doc-line-refs.ps1` | 2026-12-13 |
| `artifacts/zoom-200-iconslot/measurements.txt` | #34 后续：200% 档树行高帧（pitch 47.0px）与 90/100/150/200 树节点图标墨框、顶部工具栏固定参考带实测 | 实测像素来自 DS_UI_SHOT 渲染帧，不做套算；slot 布局盒未栅格观测，盒尺寸以代码路径与 100% 无头回读为准 | 2026-12-11 |
| `artifacts/row-height-conflicts/measurements.txt` | X2/X3 行高口径裁定取证：树 `BaseRowHeight=24` 与网格 `RowHeight=28` 代码路径、既有回读与 2026.2 DG 历史基线出处；X2 文档错已回改，X3 语境不同、代码无真错，DG 目标 24 转 B11 挂账 | 行高口径裁定的代码行号与实测出处唯一归档；网格 100% 同框基线待 B11 批次，禁止按 24 反推代码 | 2026-12-11 |
| `docs/i18n-key-audit.md` | i18n 中英词条全量对账：en/zh 差集、空值、resx↔g.cs 同步、引用缺失、死键、键名规范六类结果与待确认死键清单 | 词条完整性对账结论与死键待确认清单唯一依据；死键未经产品确认不得删除 | 2026-12-11 |
| `docs/i18n-deadkeys-audit.md` | 66 个死键逐条分类审计：已被替代 38 / 真死历史残留 28 / 动态拼接 0 / 间接资源字典 0 / 测试桩工具 0，逐条依据与建议；差集、空值、中文硬编码核对结果 | 死键分类与待确认删除清单唯一归档；本批只审计不删键，清理须产品确认另开批次 | 2026-12-11 |
| `artifacts/grid-baseline/measurements.txt` | B11 网格 100% 同框基线帧：PG 探针库 open-table 帧，数据行内高中位 28.0px / pitch 27.5px、表头回读 26.0、表头排序/漏斗字形墨框 12×8、行号数字 7×10；类型图标与密度档缺口由 `grid-density/` 续批补齐 | 本批网格基线实测值归档；声明值不填成实测值，DG 2026.3 绝对像素另挂比对批 | 2026-12-11 |
| `artifacts/grid-density/measurements.txt` | B11 续批：类型样本表 `public.demo_event` / `public.users` 与两条投影查询帧的表头类型字形墨框（中位 5.5–6×7，声明字号 9 / 槽 12）；四档密度 24/28/32/36 行内高实测与声明差 0、单元格墨高恒 10px；采集方式 offscreen-rtb | 五类类型图标与四档密度实测值归档；槽未上漆栅格不可见，bytea 字形样本由 `grid-bytea/` 收尾批补齐，DG 2026.3 绝对像素仍挂外部对照 | 2026-12-11 |
| `artifacts/grid-bytea/measurements.txt` | B11 收尾批：临时表 `ds_probe_bytea`（id bigint / label text / payload bytea / created_at timestamptz，2 行，采集后已 drop）表文档帧与 SQL 帧；bytea `▣` 字形墨框 6×5px 两帧一致；DDL 与查询见 `capture.txt`；采集方式 offscreen-rtb | bytea 类型图标实测唯一归档；声明字号 9 / 槽 12，槽未上漆栅格不可见；DG 2026.3 绝对像素外部对照外部不具备、不反推 | 2026-12-11 |
| `artifacts/grid-raster/measurements.txt` | P2-4 / P2-5 网格栅格矩阵：浅色 100% 带数据 + 首行选中帧、深色网格 100/150/200 帧；行内高 28/42/56 px（base-DIP 均 28.0）、pitch 29/43/57、选中行底色浅色 (165,210,255) / 深色 (32,65,130)；采集方式 offscreen-rtb | 本批网格三档行高与选中态实测唯一归档；表头净高 / 类型药丸 / 水平内边距未取到，DG 2026.3 外部对照缺 | 2026-12-11 |
| `artifacts/p12-lock-recheck/measurements.txt` | P1-2 复核：状态栏锁形 `statusIcon` ToggleButton 越界 1px 复采；RenderBand 回读 `at=964,876 24×24 bottom=900.0`、`overBottom=0.0px`，越界清单不含锁形开关；深色/浅色状态栏裁片与图标放大帧归档 | 本批复核结论唯一归档；#180 之前旧读数（bottom=901、overBottom=1.0）见 `artifacts/renderbands/analysis.json` 历史快照，不作当前判据 | 2026-12-11 |
| `docs/p211-grid-filter-completion.md` | P2-11 结果网格本地筛选框列名补全：现状、共享补全框复用链路、6 条无头断言、门禁实测与未覆盖项（表达式语法 / AND-OR 组合 / 历史 / 值样本） | 本批网格筛选框补全结论与未覆盖项唯一归档；候选行为以代码落点 `TableDocument.cs:137-154` 与 `FilterCompletionBox.cs` 为准 | 2026-12-11 |
| `docs/d21-condition-dialog-completion.md` | D21 条件对话框值框补全：复用 `FilterCompletionBox`；三期接入谓词「列 运算符 值」覆盖列选、值位去重样本前 20；四期多行谓词（AND/OR、上限 8、删行归位）与共享筛选表达式历史；断言、门禁实测与未覆盖项 | 本批条件对话框补全结论与未覆盖项唯一归档；候选行为以代码落点 `GridCriteriaDialog.cs` 与 `FilterCompletionBox.cs` 为准 | 2026-12-11 |
| `docs/d21-expression-filter.md` | D21 二 / 三 / 四 / 五 / 六期本地结果集谓词筛选：列 运算符 值、AND/OR 组合、类型比较口径、列名不存在行为、补全触发点；三期条件对话框接入 + 值样本前 20；四期多行条件 + 会话内筛选历史（内存、去重、上限 20、共享回填）；五期全局筛选框值位接入公共值样本提供者 `ValueSampleProvider`，与条件对话框同来源、同列同前缀候选集一致；六期括号分组 + `NOT` 优先级（括号>比较>NOT>AND>OR）、深度上限 16、不配对 / 多右括号 / 超深判无效；42 条断言、门禁实测与未覆盖项（函数 / 聚合 / 下推） | 本批谓词引擎与补全上下文结论唯一归档；谓词判定以 `ExpressionFilter.cs` 与 `ResultGridView.Filter.cs` 为准 | 2026-12-11 |
| `docs/p29-assertions.md` | P2-9 THEME-EDIT 断言加固：底板 token ARGB 对照、编辑器六项读消费侧真实属性、语言 resx 等值，12 条无头断言；帧矩阵缺口指向采集线 | 本批断言加固结论与未覆盖项唯一归档；底板对照值以 `Palette.cs` 登记 token 为准 | 2026-12-11 |
| `docs/test-isolation.md` | 测试偏好文件根隔离：修 `CreateDefault()` 隐式读取本机 `ui.json` 的假红灯，internal 覆盖根指向临时目录；第二批补 Log/CrashReporter/SessionRecovery/DiagnosticsPackage 落盘根隔离，并在真实 125% 偏好下复跑全量 1447 | 本批测试卫生改造与隔离结论唯一归档；覆盖根为 internal 接缝，默认生产行为不变 | 2026-12-11 |
| `docs/diag-export-isolation.md` | 诊断包导出测试并行竞态修复：旧断言扫全局 `%TEMP%` 误判并行对手暂存目录；补 internal `TestTempRootOverride` 接缝指到独立根，断言只查独立根与真实 AppData；旧口径 6 轮 4 红、新口径 5 轮全绿的反向验证记录 | 本批导出暂存根隔离口径与竞态证据唯一归档；接缝 internal，生产默认行为不变 | 2026-12-12 |
| `docs/data-root-override.md` | 数据根环境变量覆盖：`DS_DATASURF_DATA_ROOT` 整体改到临时根（设置/连接/历史/日志/崩溃/恢复/审计），优先级 internal 覆盖 > 环境变量 > 默认，非法根回退默认并记警告；7 条无头断言、取证强制要求与门禁实测 | 数据根覆盖口径、优先级与兜底行为唯一归档；解析点 `DataSurfRoot.cs`，未设置时行为与现状一致 | 2026-12-11 |
| `docs/dataroot-pure-resolve.md` | 数据根纯解析与显式建目录：拆离「问路径即建目录」副作用，纯解析不建目录/不写盘/不回环日志，建目录由写路径显式负责；9 个调用点核对、4 条回归断言与 CI 偶发红解释 | 纯解析口径与各存储落盘建目录落点唯一归档；解析点 `DataSurfRoot.cs`，落盘行为与改造前一致 | 2026-12-11 |
| `docs/p210-i18n-hot-refresh.md` | P2-10 语言热刷新订阅点补齐：空态三处、查询页签前缀、历史/审计/大纲三标题切语言即时刷新，3 条无头断言，附未覆盖项与依据 | 本批热刷新落点、已覆盖位置与未覆盖项唯一依据 | 2026-12-11 |
| `docs/i18n-hardcoded-debt.md` | P2-10 遗留硬编码债：Object/QuickDoc 副标题与按钮、表文档按钮抽 resx 并随语言热刷新，10 个新键、4 条无头断言，附未覆盖项与依据 | 本批三处按钮/副标题接线落点、已覆盖位置与未覆盖项唯一依据 | 2026-12-11 |
| `docs/i18n-hardcoded-debt2.md` | i18n 硬编码第二批：ObjectPanel / QuickDocPanel / TableDocument / TableEditorWindow 固定文案抽 resx 并随语言热刷新，86 个新键、4 条无头断言，附数据派生文案处理与未覆盖项 | 第二批四控件接线落点、已覆盖位置与未覆盖项唯一依据 | 2026-12-11 |
| `docs/p22-zoom-125.md` | P2-2 125% 缩放档证据批次：主窗真实 zoom 档 125 帧 + 7 设置页 + 2 弹窗页 RTB 1.25 帧共 10 张，实测行距/墨框、采集口径、未采集项与缺陷处置 | 本批 125% 帧清单、实测值与未覆盖项唯一归档；设置/弹窗不接 zoom 重排已裁定为设计约束（见 `zoom-percent-wiring.md`），弹窗后三页缺帧、DG 外部对照缺 | 2026-12-11 |
| `docs/zoom-percent-wiring.md` | ZoomPercent 缩放作用域接线核查：裁定设置窗 / 弹窗不接缩放档属设计约束（作用域限网格 + 树），只读钩子与边界回归断言、真实 125% 偏好下全量测试记录 | 缩放作用域边界与「外壳固定 / 数据区按系数换算」口径唯一依据；界面字号项已由 `ui-font-size-ruling.md` 独立裁定 | 2026-12-11 |
| `docs/ui-font-size-ruling.md` | UiFontSize 界面字号悬空项裁定：网格单元格归 `GridFontSize`、编辑器归 `EditorFontSize`、外壳与树标签固定 token 三档，现有设计内无在域落点，判定不适用（非缺陷）；设置页下拉入口移除、字段保留向前兼容 | 界面字号旋钮不接线的结论与处置唯一依据；外壳 / 树固定边界口径仍以 `zoom-percent-wiring.md` 为准 | 2026-12-11 |
| `docs/p15-db-candidates.md` | P1-5 库名候选三方言真机证据：三方言探针库候选集合与独立目录查询真实清单相等、系统库过滤口径、SQLite/Redis 空口径；失败 / 低权限回落链路（错口令 / 不存在库 / 端口不通 / 受限账号）归类与回落断言、未覆盖项 | 本批三方言候选真机比对结论与回落链路唯一归档；候选行为以 `ShellWindow.Sessions.cs:85-119` 与 `DatabaseCandidateEvidenceHeadlessTests` / `DatabaseCandidateFallbackHeadlessTests` 为准 | 2026-12-11 |
| `artifacts/zoom-125/measurements.txt` | P2-2 125% 批次光栅实测：主窗树行高中位 30.0 px（24.0 DIP）、弹窗字段行距 55.0 px（44.0 DIP）、标签墨框 13 px；采集方式 offscreen-rtb，控件 Bounds 未回读 | 本批 125% 像素实测唯一归档；与 `zoom-90-tier` / `zoom-34` 既有 125% 基线 29.5 px 对照；声明尺寸未冒充实测像素 | 2026-12-11 |
| `docs/p23-interaction-assertions.md` | P2-3 九条 W-PAR 交互态无头断言补强：逐条可断言性判定、8 条新增 Fact 断言值、禁用透明度/折叠行中线/系统装饰等卡点与未覆盖项 | 九条交互态无头覆盖结论与卡点唯一归档；墨色/系统装饰未闭环项以本文为准 | 2026-12-11 |
| `docs/menu-check-ink.md` | U2（#44）菜单勾选态墨框取证：条目级对勾墨框离屏 RTB 实测值（9×6 px 墨框、基线偏移）、未勾选布局观察、弹出层容器与真实窗帧卡点及后续条件 | 菜单勾选态条目级墨框结论与卡点唯一归档；弹出层残留并入 U1/U12，不把控件声明尺寸冒充实测像素 | 2026-12-11 |
| `docs/p28-console-finish.md` | P2-8 CONSOLE-FINISH 取证产物入库收口：四库计划树与场景帧可重生成性判定、10 张帧（含主窗 `final-shell.png`）与 `plan-parse.log` 清单、`.gitignore` 全局 `*.log` 收窄与 `artifacts/**` 白名单例外、探针实测、旧台账 23 张差额裁定 | CONSOLE-FINISH 产物入库状态与忽略规则改动唯一归档；未采集帧以 `capture.txt` 为准，不把旧口径差额帧冒充已采 | 2026-12-14 |
| `artifacts/ui-parity-measure/shell-chrome-measure.json` | #41 外壳主窗无头几何回读报告：主工具条 35.0 / 页签条 29.0 / 状态栏 25.0 DIP、状态栏字号 12.0，来自 `ShellChrome_Measure_RealLayout` 真实布局 Bounds | 外壳工具条 / 页签条 / 状态栏几何实测值归档；DG 同框对照缺，不反推代码值 | 2026-12-14 |
| `docs/p25-dark-hi-zoom.md` | P2-5 深色高缩放档补帧矩阵：主窗 solid 100/150/200 + system 100 对照、五设置页深色 150/200 共 14 帧，树行高/墨框实测、未采集项与真实偏好文件校验 | 本批深色高缩放帧清单与实测值唯一归档；未采集项以 `artifacts/zoom-dark-hi/capture.txt` 为准 | 2026-12-11 |
| `docs/p24-grid-raster.md` | P2-4 / P2-5 结果网格栅格矩阵：浅色 100% 带数据 + 首行选中帧、深色网格 100/150/200 帧，行高/表头/选中态/类型字形实测对照、需修与观察项、未采集项、自检钩子落点与偏好文件校验 | 本批网格栅格实测结论与未采集项唯一归档；量测值不向 token 靠拢，声明值不改实测值 | 2026-12-11 |
| `docs/p26-error-states.md` | P2-6 错误态多维帧矩阵：连接失败弹窗浅深 × 缩放档、网格执行失败/类型错误、编辑器诊断，含 MySQL/SQL Server/SQLite/Redis 浅深 100% 连接失败帧、PG 浅色与深色网格 150/200% 错误帧、MySQL/SQL Server/SQLite 网格浅深 100% 执行错误帧，共 37 帧；错误文案全文、前景/背景实测色、墨框与状态条红点；R1 失败态粘滞、R2 失败行 Error 前景、R4 Redis 不可达快速失败与复用器释放已修并配断言，第三批 5 条网格错误态无头断言锁错误前景色与文案进模型，R3 失败详情仅在 Flyout 未修；未采集项、自检钩子落点 | 本批错误态实测结论与未采集项唯一归档；错误文案以帧内回读为准，量测值不向 token 靠拢 | 2026-12-11 |
| `docs/p51-pixel-backfill.md` | P2-1 §5 实测像素表 DataSurf 侧无头回填：弹窗 / 向导 / 外壳主窗真实构造后 Measure/Arrange 回读 Bounds/FontSize/MinWidth，13 条无头断言；逐项实测表、与证据帧交叉校验及差异、不可测项与建议采法、§6.8 旧值纠正登记；DG 侧因环境不具备统一标外部对照缺 | §5 表 DataSurf 侧基线与断言落点唯一归档；几何以无头实测为准，声明值不冒充实测像素，DG 对照待主桌面环境 | 2026-12-14 |
| `docs/p68-baseline-audit.md` | §6.8 代码属性基线全表复核：40 测点三态判定（一致 / 过时 / 部分过时 / 无对应实现）、逐条旧值→现行值与 file:line 对照、非刻度间距族与按钮高度 / 图标尺寸归纳复核、本地守卫脚本说明 | §6.8 基线回改与三态判定唯一依据；现行源码落点以仓库实际位置为准，实测值见 §5 | 2026-12-12 |
| `docs/redis-connect-timeout.md` | Redis 不可达超时与复用器释放：根因（重试叠加 + 失败路径泄漏多路复用器）、连接配置口径（5s 封顶、ConnectRetry=1）、失败关闭 Dispose、4 条断言实测与未覆盖项 | Redis 连接超时/释放口径与未覆盖项唯一归档；参数值以 `RedisProviderFactory.cs` 为准 | 2026-12-11 |
| `artifacts/zoom-dark-hi/measurements.txt` | P2-5 深色高缩放光栅实测：主窗树行高中位 24.5/36.0/47.75 px（DIP 24.5/24.0/23.88）、设置页混合行距与墨框中位；offscreen-rtb，控件 Bounds 未回读 | 本批深色像素实测唯一归档；混合行距非纯字段标签行距，声明尺寸未冒充实测像素 | 2026-12-11 |
| `artifacts/error-states/measurements.txt` | P2-6 错误态光栅实测：弹窗/网格/编辑器三类错误帧错误前景众数色、表面背景色、红墨像素数、主墨簇墨框与状态条红点；offscreen-rtb | 本批错误态色值与墨框实测唯一归档；编辑器气泡正文为 Text 色、错误色仅落边框与下划线，图标墨框/字号 em 未回读 | 2026-12-11 |
| `docs/xml-doc-pass1.md` | CS1591 第一批收口：`DataSurf.Core` 180 个公共成员中文 XML 注释补全，前后计数、逐文件清单、语义难点、建议降可见性边界项与后续批次计划 | 本批 Core 注释收口结果与计数口径唯一归档；注释文风仍以 `comment-conventions.md` 为准，分期基线以 `cs1591-plan.md` 为准 | 2026-12-11 |
| `docs/cs1591-pass2.md` | CS1591 第二批收口：`DataSurf.Sql.Structure` 40、`DataSurf.Providers.Sql.Common` 32 个公共成员中文 XML 注释补齐，两工程升级 CS1591 编译阻断，前后计数、逐文件清单、反向验证与剩余工程计划 | 本批两工程注释收口与门禁加固结果唯一归档；注释文风以 `comment-conventions.md` 为准，分期基线以 `cs1591-plan.md` 为准 | 2026-12-11 |
| `docs/cs1591-pass5.md` | CS1591 第五批收口：五个 Provider 共 45 成员中文注释补齐；Postgres / Sqlite / Redis 升级 CS1591 阻断，MySql / SqlServer 注释已补、csproj 门禁暂缓；含前后计数、逐工程清单、反向验证与暂缓原因 | 本批 Provider 注释收口与加固状态唯一归档；门禁口径以 `cs1591-gate.md` 为准，注释文风以 `comment-conventions.md` 为准 | 2026-12-11 |
| `docs/cs1591-pass6.md` | CS1591 第六批收口：`DataSurf.Desktop` 11 成员中文注释补齐并升级阻断，另修 9 处 CS1574、2 处 CS1573；含前后计数、逐文件清单、反向验证与剩余工程计划 | 本批 Desktop 收口结果与计数口径唯一归档；门禁口径以 `cs1591-gate.md` 为准，注释文风以 `comment-conventions.md` 为准 | 2026-12-11 |
| `docs/cs1591-gate.md` | CS1591 门禁台账：各工程加固状态、门禁配置口径、待补齐工程缺口计数与后续加固顺序 | 工程门禁加固状态与待补齐清单唯一台账；缺口计数当期以构建日志实测为准 | 2026-12-11 |
| `docs/cs1591-csproj-eol.md` | MySql / SqlServer csproj 行尾归一化：根因为索引存 CRLF + 一枚 CRCRLF 残缺行尾被判 `-text`，`git add --renormalize` 归一为索引 LF / 检出 CRLF 后补 CS1591 门禁；含字节实测、反向验证与未覆盖项 | 两 Provider csproj 行尾形态与门禁补充收口的唯一依据；其它文件是否存同类形态未全仓扫描 | 2026-12-11 |
| `docs/cs1591-pass3.md` | CS1591 第三批收口：`DataSurf.Workspace` 33、`DataSurf.Agent` 26 个公共成员中文 XML 注释补齐，两工程升级 CS1591 编译阻断，前后计数、逐文件清单、反向验证与剩余工程计划 | 本批两工程注释收口与门禁加固结果唯一归档；注释文风以 `comment-conventions.md` 为准，分期基线以 `cs1591-plan.md` 为准 | 2026-12-11 |
| `docs/cs1591-pass4.md` | CS1591 第四批收口：`DataSurf.Editor` 20 成员、`DataSurf.Grid` 6 成员中文 XML 注释补全并升级阻断，前后计数、逐文件清单、反向验证与剩余工程计划 | 本批 Editor/Grid 收口结果与计数口径唯一归档；门禁口径以 `cs1591-gate.md` 为准，注释文风以 `comment-conventions.md` 为准 | 2026-12-11 |
| `docs/p34-path-audit.md` | P3-4 文档路径滞后核对：现行 docs 旧路径逐条判定（已改 / 保留 / 归档引用 / 历史产物），141 条改写清单、163 条保留、374 处归档快照与 15 条行号抽查结果 | 本批路径对齐与行号抽查结论唯一归档；现行源码落点以仓库实际位置为准，行号按历史基线记录 | 2026-12-11 |
| `docs/p34-line-refs.md` | P3-4 行号引用重算守卫：全量 docs 内 `文件:行号` 引用机器六分类（Present / OutOfRange / MissingFile / Ambiguous / Uncommitted / Archived），短名路径补全、漂移分布、处置边界、脚本用法与遗留项 | 行号引用机器核对结果与处置口径唯一归档；语义对齐逐条重定位列入后续批次，现行源码落点以仓库实际位置为准 | 2026-12-11 |
| `docs/cancel-timeout-assertions.md` | #43 取消 / 超时与 UI 线程断言：会话层链接令牌 + 命令级 `Cancel()` 中断在飞语句，契约断言覆盖取消中断、会话可复用、重复取消不抛、超时不挂死，无头断言覆盖回调回 UI 线程与忙碌态复位；远端 PG 19.0 / MySQL 8.4.13 / SQL Server 16.00.4315.2 新端口实测中途 Cancel 与命令超时，PG/MSSQL 数十毫秒中断且连接可复用，MySQL 取消 / 超时未抛驱动异常列为待复核；含 SQLite 不强制超时等未覆盖项与复现命令 | 取消 / 超时 / UI 线程编排结论与未覆盖项唯一归档；远端驱动路径已在新端口真机复核，MySQL 中断 / 超时根因待稳定负载复测，不据此推断生产行为 | 2026-12-15 |
| `docs/plan-tree-remote.md` | #45-C 三方言活库计划树 EXPLAIN 采集：PG `EXPLAIN (FORMAT JSON)`、MySQL `EXPLAIN FORMAT=JSON`、MSSQL `SET SHOWPLAN_XML ON` 各采一次；记录方言 / 版本 / 端口 / 原始 SQL / 返回字节数 / 原始节点数 / 复解析节点数 / 操作链；PG/MySQL 复解析口径一致，MSSQL 内层 Table Scan 嵌套在 Sort 元素下未被现有解析器挂载，记为口径差异 | 活库计划树采集与解析差异唯一归档；MSSQL 嵌套 RelOp 下钻缺口应在解析器内改，不在采集证据层补挂父子关系 | 2026-12-15 |

## 归档区（archived，只读）

归档文档存于 `docs/archive/`，**不参与开发依据**；查现行口径请按「替代文档」回到上表现行文档。归档区说明见 `docs/archive/README.md`。

| 归档文档 | 原主题 | 替代文档 | 归档日期 |
| --- | --- | --- | --- |
| `docs/archive/architecture.md` | 早期架构设计（边界 / 选型 / 里程碑） | `docs/code-layout.md`、`docs/dev-environment.md`、`docs/datagrip-coverage.md` | 2026-12-07 |
| `docs/archive/features.md` | F01–F45 功能规格与验收断言总纲 | `docs/datagrip-coverage.md`、`docs/replication-backlog.md` | 2026-12-07 |
| `docs/archive/datagrip-gap-plan.md` | 旧「剩余 203 条」缺口排期 | `docs/datagrip-coverage.md`、`docs/replication-backlog.md` | 2026-12-07 |
| `docs/archive/datagrip-gap-triage.md` | A/B/C 缺口分诊（230 / 89 基数） | `docs/datagrip-coverage.md` | 2026-12-07 |
| `docs/archive/ui-handoff.md` | v1.1 / 40 屏界面交接说明 | `docs/ui-parity-plan.md` | 2026-12-07 |
| `docs/archive/ui-coverage.md` | v1.1 / 40 屏功能-屏幕覆盖矩阵 | `docs/ui-parity-plan.md` | 2026-12-07 |
| `docs/archive/ui-spec.md` | 早期原型界面规范（栅格 / 配色 / 组件 / 40 屏） | `docs/ui-tokens.md`、`docs/ui-parity-plan.md` | 2026-12-07 |
