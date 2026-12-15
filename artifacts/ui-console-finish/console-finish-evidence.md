# CONSOLE-FINISH 桌面 UI 取证报告

采集时间：2026-12-07（Asia/Shanghai）
Worktree：`C:\ds-wt-console-finish`；对齐 main `4d3ac75`（PR #41 已 squash 合入）。
运行方式：隐藏启动 `DataSurf.exe`，env `DS_UI_CONSOLEFIN=1`，`DS_UI_HOLD=1`，主探针会话 PG `10.0.0.10:54321/datasurf_probe`。
本轮未开窗人工点按；所有面板/弹窗由自检钩子构造后离屏渲染 PNG。

## 1. 四库计划树：面板渲染节点数 vs 解析节点数

| 数据源 | 计划格式（取证口径） | 解析节点数 | 面板实际渲染节点数 | 一致 | 截图 |
| --- | --- | --- | --- | --- | --- |
| PostgreSQL | EXPLAIN FORMAT=TEXT | 5 | 5（Sort / Hash Join / Seq Scan ds_fin_order / Hash / Seq Scan ds_fin_cust） | ✅ | `plan-pg-light-100.png` |
| MySQL | EXPLAIN FORMAT=JSON | 6 | 6（Query Block select#1 / Sort / Query Block / ALL o / Query Block / eq_ref c） | ✅ | `plan-mysql-light-100.png` |
| SQL Server | SHOWPLAN_ALL | 2 | 2（Statement / Nested Loops） | ✅ | `plan-mssql-light-100.png` |
| SQLite | EXPLAIN QUERY PLAN | 4 | 4（Query Plan / SCAN o / SEARCH c / USE TEMP） | ✅ | `plan-sqlite-light-100.png` |

canonical 合计：5 + 6 + 2 + 4 = **17**（与命令行探针 PlanProbe 口径一致）。
面板可见字段：节点操作名、对象名、cost、rows、占比条；底部高/中/低代价图例均可见。

## 2. 其余五项场景截图（`selfcheck/`）

| 场景 | 文件名 | 证据要点 |
| --- | --- | --- |
| 结果集对比 三色三图标 | `selfcheck/compare-three-icons-light-100.png` | 删除（红）/ 新增（绿）/ 修改（琥珀）三行同屏，图标+颜色+文字三重标识 |
| 历史清空确认弹窗 | `selfcheck/history-clear-confirm-light-100.png` | 标题“确认清空全部执行历史？”、明细、Cancel / 清空按钮 |
| 历史重跑新页签 | 主窗 `final-shell.png`（状态栏“已在新页签重跑：select 1”） | `rerun=1`，页签数增加；未单独截结果网格 |
| `select *` 展开 前/后 | `selfcheck/star-expand-before-light-100.png`、`selfcheck/star-expand-after-light-100.png` | 前：`select * from ds_fin_star where cid > 0 order by cid`；后：`select cid, cname, active from ds_fin_star ...`；状态栏“已展开 3 列” |
| 重构 diff 预览窗 | `selfcheck/refactor-preview-light-100.png` | 左原文 / 右重构后，“拒绝”“接受”按钮可见 |

## 3. 整轮自检末行（原文）

```
CONSOLEFIN plan_tree=17 compare_contrast=5.13 history_clear=1 rerun=1 star_expand=1 cost_legend=1 refactor_diff=1 checked=22
```

配套证据行：
- `STAR star=ok columns=3 before=select * from ds_fin_star where cid > 0 order by cid after=select cid, cname, active from ds_fin_star where cid > 0 order by cid`
- 四库 `PLANDB` 行：pg=5、mysql=6、mssql=2、sqlite=4，均 `parsed=1`。

## 4. 门禁

- `dotnet build DataSurf.slnx -c Debug`：0 警告 0 错误。
- `dotnet test`：通过 786，失败 0（Core 432 / Ui 216 / Structure 62 / Contract 37 / MySql 17 / SqlServer 15 / Arch 7）；基线 781，未减少。
- `dotnet format --verify-no-changes`：干净（exit 0）。

## 5. 本轮修掉的问题

1. **MySQL 面板只出 3 节点**：桌面 `ExplainPlanRawAsync` 默认走传统口径；取证链路在 MySQL 分支显式 `explain format=json`，面板回落到 JSON 6 节点，与探针口径对齐。
2. **SQLite 面板节点名显示为数字（216/46/0）**：QP 行为 `id / parent / notused / detail`，自检与探针原先误取第 3 列（notused）当 detail；改为第 4 列，节点动作（SCAN/SEARCH/USE TEMP）可读。
3. **星号展开自检 `star=disconnected`**：外壳自动连接未在自检前就绪时，按 `DS_PROVIDER/DS_CONN` 开临时会话并 `Struct2BindSession` 兜底，真实取列展开成功（3 列）。
4. 截图命名对齐“场景+主题+缩放”口径：`plan-<db>-light-100.png`，场景图落 `selfcheck/`。

## 6. 残留项

- 历史“重跑后新页签结果”仅以主窗状态栏 + `rerun=1` 佐证，未单独截结果网格。
- SQLite QP 计划本身不提供 cost/rows/耗时，对应指标列留空（非缺陷）。
- 第三次干净 UI 冒烟运行仍待桌面空闲后补；此前 `tree` 步骤偶发 9/10 为树懒加载等待窗口的既有时序竞态，非本批引入。
- 截图二进制在 `artifacts/`，未纳入提交；仅报告文本与必要修复代码入库。

## 7. 2026-12-11 重生成入库（P2-8 收口）

- 基线 `1ad7327`；运行脚本 `tools/run-console-finish.ps1`，门控 `DS_UI_CONSOLEFIN=1`，帧目录 `DS_UI_CONSOLEFIN_SHOT`，采集方式 `capture=offscreen-rtb`（本机屏幕 DC 不可用，`CopyFromScreen` 句柄无效）。
- 本批落盘入库 9 张帧：四库计划帧 `plan-pg/plan-mysql/plan-mssql/plan-sqlite-light-100.png`；场景帧 `selfcheck/compare-three-icons-light-100.png`、`history-clear-confirm-light-100.png`、`star-expand-before/after-light-100.png`、`refactor-preview-light-100.png`；证据行见 `plan-parse.log`，帧清单与未采集项见 `capture.txt`。
- 复核汇总：`CONSOLEFIN plan_tree=17 compare_contrast=5.13 history_clear=1 rerun=1 star_expand=1 cost_legend=1 refactor_diff=1 checked=22`；四库节点数 5 / 6 / 2 / 4 与 §1 一致。
- ~~仍未采集：`final-shell.png` 主窗结果网格重跑帧~~（已由 §8 三批复跑落帧，本条历史口径作废）；旧台账「33 张」口径中超出当前自检可产出的差额帧，现有门控无法追溯复现，未伪造。
- 配套修复：`.gitignore` 全局 `*.log` 收窄为根与 `tools/` 临时日志，`artifacts/**` 取证产物默认可入库；规则对比与探针实测见 `docs/p28-console-finish.md` §4。

## 8. 2026-12-14 三批复跑（#41 收尾）

- 复跑命令 `pwsh tools/run-console-finish.ps1`，门控 `DS_UI_CONSOLEFIN=1`（帧目录 `DS_UI_CONSOLEFIN_SHOT`）；Debug 构建 0 错误。
- `final-shell.png` 已落帧：自检收尾 `CaptureMainShellAsync` 离屏渲染主 `ShellWindow` 控制树（左侧资源管理器树、重跑新页签 `查询 2`、底部执行计划页签与 Query Plan 节点、左下状态栏文案、右下锁形开关同框），非离屏多面板拼图；远端不可达时结果网格无会话数据，仅主窗框架与执行计划页签。
- 远端仍不可达：PG `54321` / MySQL `33306` / SQL Server `31433` TCP 拒绝连接；`PLANDB` 三条记 `FAIL`，`plan_tree=4` 仅来自本地 SQLite 临时库；`STAR star=disconnected`、`star_expand=0`。仓库内 PG/MySQL/MSSQL 计划帧为前次可达留存，本轮未刷新。
- 旧台账差额裁定：33 张口径当前门控可追溯 10 张；其余 23 张分两类登记——活库计划树 / 活库结果网格数据帧受远端不可达阻塞（当前门控不可产出，待网络恢复后按同脚本复采）；旧台账未枚举差额帧无对应自检场景与门控脚本（无对应场景），不补帧、不套算、不拿别的帧充数。
- 外壳几何无头断言：`ParityMeasureHeadlessTests.ShellChrome_Measure_RealLayout`，回读报告 `artifacts/ui-parity-measure/shell-chrome-measure.json`（主工具条 35.0 / 页签条 29.0 / 状态栏 25.0 DIP、状态栏字号 12.0）。
