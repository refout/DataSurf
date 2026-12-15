# P2-8 CONSOLE-FINISH 取证产物入库收口

- 关联：旧台账 #41 收尾合并；对账条目 P2-8、CONSOLE-FINISH（`docs/backlog-reconcile.md` §一/§4）。
- 基线：`origin/main` = `1ad7327`；合并上游 `0a8d58b`（#269 测试偏好隔离）；工作树 `DataSurf-wt2/p28-console-finish`；分支 `evidence/p28-console-finish`。
- 取证目录：`artifacts/ui-console-finish/`。

## 1. 结论先行

**可重生成性：能（本地 SQLite 计划树 + 5 张场景帧 + 1 张主窗帧）。** 自检钩子 `ConsoleFinishSelfCheck` 与生产接线仍在 main 上；首轮收口时三个远端探针库 TCP 可达，四库计划树节点数 5 / 6 / 2 / 4（合计 17）。2026-12-14 两次复跑时远端三端口 TCP 拒绝连接，仅本地 SQLite 计划树可产帧；当前门控可产出 10 张离屏 RTB 帧（4 计划 + 5 场景 + 1 主窗）与 `plan-parse.log`，均已落盘入库。

残留未采集：旧台账记的「33 张截图」超出当前自检可产出的 10 张，差额 23 张逐项核对后登记「当前门控不可产出 / 无对应场景」，现有门控/脚本下无法追溯复现，本批不凭空造帧、不拿别的帧充数。

## 1.1 2026-12-14 二次回填（#41 收口）

- **主窗帧已补齐**：自检收尾离屏渲染主 `ShellWindow`（重跑新页签 `查询 2` 与底部执行计划页签同框），落 `artifacts/ui-console-finish/final-shell.png`；捕获钩子 `CaptureMainShellAsync`，随 `DS_UI_CONSOLEFIN=1` 触发，帧目录 `DS_UI_CONSOLEFIN_SHOT`。
- **远端探针不可达**：本轮对 `10.0.0.10` 的 PG `54321` / MySQL `33306` / SQL Server `31433` 做 TCP 预检，三端口均拒绝连接（ICMP 可达，TCP 不通）；自检内三条远端 `PLANDB` 如实记 `FAIL`，`plan_tree=4` 仅来自本地 SQLite 临时库。仓库内既有的 PG/MySQL/MSSQL 计划帧为前次可达时留存，本轮未刷新，不冒充本轮实测。
- **星号展开降级**：兜底会话同样连不上远端，`STAR star=disconnected`、`star_expand=0`；未伪造表结构与展开结果。
- **旧差额帧**：除计划帧 / 场景帧 / 主窗帧外的旧台账差额，登记「当前门控不可产出」，无旧帧可比对，不用别的帧充数。
- **DataGrip 外部对照缺**：本机无 DataGrip 桌面与输入注入通道，主窗几何/配色无 DG 同框实测；代理证据为既有无头 `Bounds`/`FontSize` 断言与 `artifacts/grid-raster/`、`artifacts/grid-density/` 栅格帧（见 `docs/ui-parity-plan.md` §5），DG 绝对像素外部对照不反推代码值。

## 1.2 2026-12-14 三批复跑（#41 收尾）

- **复跑命令**：`pwsh tools/run-console-finish.ps1`，门控变量 `DS_UI_CONSOLEFIN=1`（帧目录 `DS_UI_CONSOLEFIN_SHOT`）；Debug 构建 0 错误，桌面进程离屏跑自检汇总行后退出。
- **产出复核**：`plan frames=4、final-shell=1、selfcheck frames=5`，共 10 张；`final-shell.png` 为真实主 `ShellWindow` 控制树离屏 RTB 渲染帧（左侧资源管理器树、重跑新页签 `查询 2`、底部执行计划页签与 Query Plan 节点、左下状态栏文案、右下锁形开关同框），非离屏多面板拼图。远端不可达时结果网格无会话数据，仅主窗框架与执行计划页签，不冒充活库网格帧。
- **远端仍不可达**：PG `54321` / MySQL `33306` / SQL Server `31433` TCP 拒绝连接；自检三条远端 `PLANDB` 记 `FAIL`，`plan_tree=4` 仅来自本地 SQLite 临时库；`STAR star=disconnected`、`star_expand=0`。仓库内 PG/MySQL/MSSQL 计划帧为前次可达留存，本轮未刷新。
- **旧台账差额裁定**：33 张口径中当前门控可追溯 10 张；其余 23 张逐项核对分两类登记——①活库计划树 / 活库结果网格数据帧：远端探针不可达，当前门控不可产出，待网络恢复后按同脚本复采；②旧台账未枚举的差额帧：无对应自检场景与门控脚本，无旧帧可比对，登记「无对应场景」，不补帧、不套算。

## 2. 可重生成性判定过程

### 2.1 代码与门控落点

- 自检：`src/DataSurf.Desktop.SelfChecks/Shell/Finish/ConsoleFinishSelfCheck.cs`。
- 入口分支：`src/DataSurf.Desktop.SelfChecks/App/App.SelfChecks.Schema.cs:70`，环境变量 `DS_UI_CONSOLEFIN=1` 触发；回调挂载前提是 `DS_UI_SHOT` 非空。
- 帧目录环境变量：`DS_UI_CONSOLEFIN_SHOT`；计划帧落根目录，场景帧落 `selfcheck/`。
- 探针连接口径（自检内硬编码）：PG `10.0.0.10:54321`、MySQL `10.0.0.10:33306`、SQL Server `10.0.0.10,31433`、SQLite 临时文件库。

### 2.2 依赖可达性

首轮收口前三远端探针端口 TCP 可达；2026-12-14 二次回填时三端口（54321 / 33306 / 31433）TCP 拒绝连接，仅 ICMP 可达。SQLite 为本地临时文件，无网络依赖。

### 2.3 判定分层

| 层级 | 能否重生成 | 依据 |
| --- | --- | --- |
| 四库计划树面板（PG/MySQL/MSSQL/SQLite） | 能 | 自检连真实探针库跑 JOIN+过滤+排序，回读解析节点数并 RTB 落帧 |
| 结果对比三色三图标 / 历史清空弹窗 / 星号展开前后 / 重构 diff 预览 | 能 | 自检在离屏窗口内构造 `DiffResult` / 确认窗 / 星号展开 / 预览窗并 RTB 落帧 |
| 主窗 `final-shell.png`（重跑新页签结果网格） | 首轮未产出；二次回填落帧；2026-12-14 三批复跑复核通过（主窗 RTB，重跑新页签同框） | 自检收尾 `CaptureMainShellAsync` 离屏渲染主 `ShellWindow`；远端不可达时结果网格无会话数据，仅主窗框架与执行计划页签 |
| 旧口径剩余 23 张帧 | 不能追溯 | 活库计划树 / 网格帧受远端探针不可达阻塞，当前门控不可产出；其余差额帧无对应自检场景与门控脚本，无旧帧可比对，按未采集登记「当前门控不可产出 / 无对应场景」 |

## 3. 本轮重生成清单

运行脚本：`tools/run-console-finish.ps1`（Debug 构建 → 起桌面进程 → 等待 `CONSOLEFIN` 汇总行 → 提取证据行写 `plan-parse.log` → 写 `capture.txt`）。

### 3.1 计划帧（根目录，浅色 100%）

| 文件 | 方言 | 解析节点数 | 节点（与旧报告一致） |
| --- | --- | --- | --- |
| `plan-pg-light-100.png` | PostgreSQL | 5 | Sort / Hash Join / Seq Scan ds_fin_order / Hash / Seq Scan ds_fin_cust |
| `plan-mysql-light-100.png` | MySQL | 6 | Query Block select#1 / Sort / Query Block / ALL o / Query Block / eq_ref c |
| `plan-mssql-light-100.png` | SQL Server | 2 | Statement / Nested Loops |
| `plan-sqlite-light-100.png` | SQLite | 4 | Query Plan / SCAN o / SEARCH c / USE TEMP |

> PG/MySQL/MSSQL 三帧为前次探针可达时留存，2026-12-14 复跑三远端 TCP 拒绝、未刷新帧；表内节点数为首轮可达口径，不冒充本轮实测。

### 3.2 场景帧（`selfcheck/`）

| 文件 | 证据要点 |
| --- | --- |
| `compare-three-icons-light-100.png` | 删除（红）/ 新增（绿）/ 修改（琥珀）三行同屏，图标 + 颜色 + 文字三重标识 |
| `history-clear-confirm-light-100.png` | 标题「确认清空全部执行历史？」、明细、Cancel / 清空按钮 |
| `star-expand-before-light-100.png` | 展开前 `select * from ds_fin_star where cid > 0 order by cid` |
| `star-expand-after-light-100.png` | 展开后 `select cid, cname, active from ds_fin_star ...`；状态栏「已展开 3 列」 |
| `refactor-preview-light-100.png` | 左原文 / 右重构后，拒绝 / 接受按钮可见 |

### 3.3 汇总证据行（`plan-parse.log` 原文，2026-12-14 三批复跑）

```
PLANDB pg FAIL=ProviderException:Failed to connect to 10.0.0.10:54321
PLANDB mysql FAIL=ProviderException:Unable to connect to any of the specified MySQL hosts.
PLANDB mssql FAIL=ProviderException:在与 SQL Server 建立连接时出现与网络相关的或特定于实例的错误。未找到或无法访问服务器。请验证实例名称是否正确并且 SQL Server 已配置为允许远程连接。 (provider: TCP 提供程序, error: 0 - 远程计算机拒绝网络连接。)
PLANDB sqlite nodes=4 parsed=1 note= query=select c.cname, o.amount from ds_fin_cust c join ds_fin_order o on c.cid = o.cid where o.amount > 0 order by o.amount
STAR star=disconnected reason=Failed to connect to 10.0.0.10:54321
CONSOLEFIN plan_tree=4 compare_contrast=5.13 history_clear=1 rerun=1 star_expand=0 cost_legend=1 refactor_diff=1 checked=8
```

- `plan_tree=4` 仅来自本地 SQLite 临时库；首轮可达时四库合计 17（5 + 6 + 2 + 4），历史节点数见 §1。
- `compare_contrast=5.13`，≥ 4.5:1 对比度门槛。
- 未采集帧与原因见 `capture.txt`。

## 4. `.gitignore` 系统性漏洞修复

### 4.1 改动前问题

旧规则第 6 行全局 `*.log`：artifacts 下新取证日志默认进不了库；现存 41 个 `*.log` 均为早年 `git add -f` 强制入库。以后每批证据都可能重犯「帧在盘上、索引里没有」。

### 4.2 改动后规则

- 全局 `*.log` 收窄为只忽略仓库根与 `tools/` 下的临时日志：`/*.log`、`tools/*.log`；`artifacts/**` 下取证日志默认可入库。
- 新增 `artifacts/**` 证据产物白名单例外 `!artifacts/**/`，随后重新排除构建产物与本地噪声：`artifacts/**/bin/`、`artifacts/**/obj/`、`artifacts/**/*.user`、`artifacts/**/host-placeholder.png`、`artifacts/**/connections.bak.json`、`artifacts/**/desktop-stdout.log`、`artifacts/**/desktop-stderr.log`。
- `bin/`、`obj/`、`*.user`、`.vs/`、`.idea/`、`*.sqlite`、`publish/` 全局忽略保持不变；未放开任何构建产物。

### 4.3 探针实测（收口当场跑）

- 临时造 `artifacts/_probe/x.log` 与 `artifacts/_probe/x.png`：`git status` 均显示为未跟踪（`??`），未被忽略；`git check-ignore` 无命中。
- 临时造 `src/_probe/bin`、`src/_probe/obj`：`git check-ignore` 分别命中 `.gitignore:1 bin/`、`.gitignore:2 obj/`，仍被忽略。
- 探针文件与目录已删除，未入库。

## 5. 本地基线观察（与本批改动无关）

全量测试在本机曾受共享持久化设置文件污染：`%APPDATA%\DataSurf\ui.json` 被前序 125% 取证写成 `zoomPercent=125`，导致 `AppearanceZoomHeadlessTests.ZoomDropdownListsFourLevelsInOrderAndWritesDraft` 断默认选中索引失败（Expected 1 / Actual 2）。该隐式依赖已由 #269 在测试侧隔离：`UiSettings.TestAppDataRootOverride` 指向临时根（`docs/test-isolation.md`），无头用例不再读本机真实偏好文件。真实 `ui.json` 已从备份还原（4668 B，`zoomPercent=125`），本轮不改名、不移动、不覆盖。

## 6. 边界与未改项

- 本批未改产品样式与生产逻辑；仅补三个 internal 测试回读接缝（`MainToolbarBorderForTest` / `StatusBarBorderForTest` / `StatusTextBlockForTest`）与一条无头几何断言 `ShellChrome_Measure_RealLayout`，既有测试未改。
- `desktop-stdout.log` / `desktop-stderr.log` / `connections.bak.json` 为本次运行本地备份与原始转储，已重新忽略，不入库。
- 本批帧均为离屏 RTB 兜底帧；本机屏幕 DC 不可用（`CopyFromScreen` 句柄无效），未采集真实开窗表面像素。
- SQLite QP 计划本身不提供 cost/rows/耗时，对应指标列留空（非缺陷）。
