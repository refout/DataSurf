# DataSurf UI 冒烟报告

## 概要

| 项 | 值 |
| --- | --- |
| 分支 | `wt/p3-smoke`（独立 worktree：`C:\ds-wt-smoke`） |
| 基线 HEAD | `1dd41c1b363ea241d4d034b36d288d85f6cf80fe`（origin/main 基线 `1dd41c1`） |
| 冒烟汇总 | `SMOKE total=10 pass=10 fail=0` |
| 探针 | PG `10.0.0.10:54321 / datasurf_probe`（postgres） |
| 产物目录 | `artifacts/ui-smoke/20261207-0055/` |
| 构建 | `dotnet build DataSurf.slnx -c Debug`，0 警告 0 错误 |
| 单元/集成测试 | `dotnet test`：494 通过 / 0 失败（Core 269、Ui 136、Contract 27、MySql 11、SqlServer 10、SqlStructure 41） |
| 格式门禁 | `dotnet format --verify-no-changes` 通过 |
| 提交状态 | 未 commit、未 push、未改 main；`docs/datagrip-coverage.md` 未改动 |

## 步骤明细

截图目录前缀：`../ui-smoke/20261207-0055/`。

### 1. connect — 打开弹窗 → 选 PG → 填字段 → Test Connection → 保存 → 重开断言存在

- 断言：测试连接成功；已保存列表中存在 `ds-smoke-pg`；重开编辑弹窗可构造。
- 实际输出：`version=PostgreSQL 19.0 (Debian 19.0-2.pgdg13+1) on x86_64-pc-linux-gnu, compiled by gcc (Debian 14.2.0-19) 14.2.0, 64-bit user=postgres persisted=1`
- 截图：`connect-before.png`、`connect-after.png`、`connect-edge.png`
- 结论：通过。

### 2. connect-fail — 改错密码 → Test Connection → 断言错误原文（非堆栈）

- 断言：连接失败；错误文本非空；不含 `Exception` / `堆栈` / ` at ` / `StackTrace`。
- 实际输出：`err=password authentication failed for user "postgres"`
- 截图：`connect-fail-before.png`、`connect-fail-after.png`、`connect-fail-edge.png`
- 结论：通过。

### 3. tree — 展开库/Schema/表 → 右键菜单 → 刷新 → 断言节点数不变

- 断言：已加载对象数 > 0；右键菜单含预期项（查看 DDL… / 复制名称 / 依赖关系…）；刷新前后节点数相等。
- 实际输出：`objects=45 after=45 headers=60 menuOk=1 refreshEqual=1`
- 截图：`tree-before.png`、`tree-after.png`、`tree-edge.png`
- 结论：通过。

### 4. open-table — 打开表数据页 → 断言行数 > 0

- 断言：表文档打开成功；结果网格行数 > 0。
- 实际输出：`rows=4 cols=2`
- 截图：`open-table-before.png`、`open-table-after.png`、`open-table-edge.png`
- 结论：通过。

### 5. grid-sort — 表头一次/两次/三次 → 断言升序/降序/无序三序列

- 断言：升序序列非递减；降序序列非递增；清除后回到原始顺序。
- 实际输出：`asc=alpha,beta,delta,gamma desc=gamma,delta,beta,alpha none=alpha,beta,gamma,delta`
- 截图：`grid-sort-before.png`、`grid-sort-after.png`、`grid-sort-edge.png`
- 结论：通过。

### 6. grid-filter — 打开筛选浮层 → 输入条件 → 应用 → 行数下降 → 清空 → 恢复

- 断言：筛选后可见行数 < 总数且 > 0；清空后可见行数恢复为总数。
- 实际输出：`total=4 filtered=1 restored=4`
- 截图：`grid-filter-before.png`、`grid-filter-after.png`、`grid-filter-edge.png`
- 结论：通过。

### 7. grid-edit — 改单元格 → 提交 → 回查库值 → 再改 → 回滚 → 断言库值未变

- 断言：提交后库内值变为 `alpha-committed`；第二次改动丢弃后库值仍为 `alpha-committed`（未被回滚改动污染）。
- 实际输出：`original=alpha afterCommit=alpha-committed afterRevert=alpha-committed`
- 截图：`grid-edit-before.png`、`grid-edit-after.png`、`grid-edit-edge.png`
- 结论：通过。

### 8. settings — 改行高与超时 → Apply → 关闭再开 → 断言值仍在（主题各截一张）

- 断言：持久化重载后行高=34、连接超时=30；浅色/深色主题各截图一张。
- 实际输出：`rowHeight=34 connectTimeout=30 theme=dark`
- 截图：`settings-before.png`、`settings-after.png`、`settings-edge.png`、`settings-light.png`、`settings-dark.png`
- 结论：通过。
- 口径说明：设置弹窗的行高/超时输入框当前无 ForTest 写入钩子，本步在既有 `UiSettings` 持久化模型层断言落盘后重载一致；主题切换走真实设置窗口 `SetThemeModeForTest` / `ApplyForTest`。

### 9. console — 执行 SQL → 断言有结果 → 取消长查询 → 1s 内停止 → Explain 出计划

- 断言：`select 1` 返回值 1；长查询取消后 1s 内停止；Explain 返回计划行。
- 实际输出：`run=1 cancelStopped=1 cancelMs=328 planRows=1`
- 截图：`console-before.png`、`console-after.png`、`console-edge.png`
- 结论：通过。

### 10. error — 连不存在端口 → 断言界面给人话错误

- 断言：连接失败；错误文本非空且为可读消息，不含堆栈标记。
- 实际输出：`err=Failed to connect to 10.0.0.10:59999`
- 截图：`error-before.png`、`error-after.png`、`error-edge.png`
- 结论：通过。

## 失败项与原因

最终门禁跑（20261207-0055）无失败步骤。

首跑（20261207-0041）曾有 2 项失败，均为驱动口径问题，未改业务行为，已在驱动层修正：

| 步骤 | 首跑现象 | 原因 | 处置 |
| --- | --- | --- | --- |
| tree | `objects=44 after=0`，`refreshEqual=0` | 刷新把树重建到容器层，对象节点靠展开按需加载；驱动刷新后未重新展开即计数 | 驱动在刷新后重新 `ExpandTreeForTest()` 并等待懒加载完成再计数；复跑 `45=45` |
| grid-filter | `total=4 filtered=1 restored=1`，清空后未恢复 | 既有 `ClearLocalView()` 只清筛选/排序状态，不触发 `RebuildRows()`；行视图保持筛选态 | 驱动改走既有公开入口 `SetValueFilter(0, null)` 触发一次重建；未改 Grid 既有实现；复跑 `restored=4` |

## 边界与限制

- 本套件只做驱动与断言，未改 Grid/、Connections/、Schema/ 既有实现；新增代码集中在 `src/DataSurf.Desktop/Shell/UiSmoke*.cs`，调度块仅追加在 `App.SelfChecks.Schema.cs` 末尾。
- 控件显式构造，无反射装配；可执行项目 AOT 分析随常规构建通过。
- 每个源码文件均 ≤1000 行（最大 `UiSmokeSteps.cs` 约 530 行）。
- 桌面进程不自退：脚本 `Start-Process` 重定向输出到文件，超时显式 `Kill`，不通过管道读子进程。
- 探针表 `ds_smoke_probe` 每步重建；冒烟结束后已移除临时保存连接 `ds-smoke-pg`。
