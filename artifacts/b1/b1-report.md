# DataSurf B1 批次验收报告

- 分支：`wt/p3-b1`（worktree `C:\ds-wt-b1`，基线 `origin/main=8985d37`）
- 批次来源：`docs/datagrip-gap-plan.md` 第 2 节 B1 行（W1-PENDING）
- 自检门控：`DS_UI_B1=1`，配合 `DS_PROVIDER`、`DS_CONN`、`DS_UI_SHOT`、`DS_UI_SKIP_RECOVERY=1`；调度入口 `App.axaml.cs:73` → `App.SelfChecks.B1.cs:13` → `Workspace/B1SelfCheck.cs:20`
- 门禁：`dotnet build src\DataSurf\DataSurf.csproj` 0 警告 0 错误；`dotnet test DataSurf.slnx` 通过 455 / 失败 0（基线 455，无减少）；`dotnet format DataSurf.slnx --verify-no-changes` 通过（EXIT=0）

## 三库连接串

| Provider | 连接串 |
| --- | --- |
| postgres | `Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe` |
| mysql | `Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe` |
| sqlserver | `Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional` |

## 动作清单

| Action ID | 状态 | 入口 file:line | 本体 file:line | DS_UI 开关 | 实测输出摘要（三库一致） | 截图 |
| --- | --- | --- | --- | --- | --- | --- |
| `DatabaseView.Tools.SubmitChanges` | 已实现 | `src/DataSurf.Desktop/Workspace/ChangesetPanel.cs:64`（提交按钮）→ 回调接线 `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:121` | `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:23` `SubmitPendingAsync`；表数据页提交链路 `src/DataSurf.Desktop/Schema/TableDocument.Editing.cs:264` `CommitAsync` / `:344` `DebugCommitAsync`；UPDATE 计划 `src/DataSurf.Core/Editing/UpdatePlanner.cs:20` | `DS_UI_B1=1` | PG/MySQL/MSSQL：`SUBMIT before=b1-original pendingBefore=1 pendingAfter=0 count=1->2 readback=b1-submitted inserted=b1-inserted grid=b1-submitted ok=True`。改一格造出 1 条 pending，另经文档插入链路补一行（id=2, label=`b1-inserted`）；提交后回查库 id=1 标签由 `b1-original` 变为 `b1-submitted`，网格回显同值，行数 1→2，pending 归零。 | `artifacts/b1/shots/pg.png`、`artifacts/b1/shots/mysql.png`、`artifacts/b1/shots/mssql.png` |
| `DatabaseView.Tools.RevertChanges` | 已实现 | `src/DataSurf.Desktop/Workspace/ChangesetPanel.cs:65`（撤销选中）→ 回调接线 `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:122` | `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:47` `RevertPendingRecord` | `DS_UI_B1=1` | PG/MySQL/MSSQL：`REVERT before=b1-original pendingBefore=1 pendingAfter=0 readback=b1-original grid=b1-original ok=True`。拍改一格后撤销，回查库标签保持 `b1-original` 未被写回，网格回滚到原值，pending 归零。 | 同上三库截图 |
| `DataSource.History.Restore.Missing` | 已实现 | `src/DataSurf.Desktop/Workspace/DataSourceHistoryPanel.cs:79`（还原缺失/已删对象到新页）；缺失识别 `:136`；当前文档按钮禁用 `:211`；缺失兜底路由 `:235`-`:253` | `src/DataSurf.Desktop/Workspace/ShellWindow.Ws4.cs:144` `RestoreHistoryAsNewAsync` | `DS_UI_B1=1` | PG/MySQL/MSSQL：`RESTORE_MISSING versions=1 missing=True currentEnabled=False newEnabled=True path=new tabs=4->5 title=历史还原 · history connected=True overCurrent=0`。快照对应的源文件删除后，当前文档还原按钮禁用，仅新页签路径可用；还原后页签 4→5，新页签标题前缀「历史还原」，内容为快照 SQL，未覆盖当前页（overCurrent=0）。 | 同上三库截图 |
| `Schema.TableDocument.Grid4.Dump` | 已实现 | 工具条按钮 `src/DataSurf.Desktop/Schema/TableDocument.cs:358`；菜单项 `src/DataSurf.Desktop/Schema/TableDocument.Grid4.cs:24`；触发 `src/DataSurf.Desktop/Grid/ResultGridView.Grid4.cs:140` `RequestDump`；右键菜单 `:192`；表文档事件订阅 `src/DataSurf.Desktop/Shell/ShellWindow.Documents.cs:52` | `src/DataSurf.Desktop/Shell/ShellWindow.Grid4.cs:10` `OpenGridDumpAsync`（复用 `GridDumpDialog.BuildStatements`，与控制台结果网格同一实现） | `DS_UI_B1=1` | 三库 `GRID4TABLE wired=True dump=1`：选中行导出 1 条 INSERT 语句，语句含目标表名，按会话方言引用标识符。 | 同上三库截图 |
| `Schema.TableDocument.Grid4.AddColumn` | 已实现 | 菜单项 `src/DataSurf.Desktop/Schema/TableDocument.Grid4.cs:22`；触发 `ResultGridView.Grid4.cs:143` `RequestAddColumn`；右键菜单 `:190`；订阅 `ShellWindow.Documents.cs:53` | `src/DataSurf.Desktop/Shell/ShellWindow.Grid4.cs:34` `OpenGridAddColumnAsync`（复用 `GridAddColumnDialog` + `AddColumnDdlBuilder`，DDL 按方言生成） | `DS_UI_B1=1` | 三库 `addcol_note=x`：`note` 列经 `ALTER TABLE` 加入后回查库值为 `x`，加列成功后重载表文档。 | 同上三库截图 |
| `Schema.TableDocument.Grid4.ImportCsv` | 已实现 | 菜单项 `src/DataSurf.Desktop/Schema/TableDocument.Grid4.cs:20`；触发 `ResultGridView.Grid4.cs:146` `RequestImportCsv`；右键菜单 `:188`；订阅 `ShellWindow.Documents.cs:54` | `src/DataSurf.Desktop/Shell/ShellWindow.Grid4.cs:74` `OpenGridCsvImportAsync`（复用 `GridCsvImporter`，列清单优先 `grid.TargetColumns`） | `DS_UI_B1=1` | 三库 `imported=1 count=2 error=none`：CSV 一行（id=2, label=`beta`）导入成功，行数 1→2，导入后重载表文档。 | 同上三库截图 |
| `Schema.TableDocument.Grid4.ColumnOptions` | 已实现 | 菜单项 `src/DataSurf.Desktop/Schema/TableDocument.Grid4.cs:18`；触发 `ResultGridView.Grid4.cs:149` `RequestColumnOptions`；右键菜单 `:186`；订阅 `ShellWindow.Documents.cs:55` | `src/DataSurf.Desktop/Shell/ShellWindow.Grid4.cs:137` `OpenGridColumnOptionsAsync`（复用 `ResultColumnOptionsWindow` 策略） | `DS_UI_B1=1` | 三库 `colopt=computed:True,generated:True`：跳过计算列/生成列策略可读取并生效。 | 同上三库截图 |

## 验收命令与期望输出

通用启动器：`C:\ds-wt-b1\artifacts\b1\run-check.ps1`（参数 `-Provider` `-Conn` `-Label` `-Seconds`；进程不自退，`Start-Process -RedirectStandardOutput/Error` → 等待 → Kill → 读日志）。

```powershell
# PostgreSQL（等待 60s）
powershell -File C:\ds-wt-b1\artifacts\b1\run-check.ps1 -Provider postgres `
  -Conn 'Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe' -Label pg -Seconds 60

# MySQL（等待 90s）
powershell -File C:\ds-wt-b1\artifacts\b1\run-check.ps1 -Provider mysql `
  -Conn 'Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe' -Label mysql -Seconds 90

# SQL Server（等待 90s）
powershell -File C:\ds-wt-b1\artifacts\b1\run-check.ps1 -Provider sqlserver `
  -Conn 'Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional' -Label mssql -Seconds 90
```

期望输出（三库 stdout 末段一致，日志中文受控制台代码页影响为乱码，ASCII 指标可读）：

```text
B1 SUBMIT before=b1-original pendingBefore=1 pendingAfter=0 count=2->2 readback=b1-submitted inserted=b1-inserted grid=b1-submitted ok=True
B1 REVERT before=b1-original pendingBefore=1 pendingAfter=0 readback=b1-original grid=b1-original ok=True
B1 GRID4TABLE wired=True dump=1 addcol_note=x imported=1 count=2 colopt=computed:True,generated:True error=none
B1 RESTORE_MISSING versions=1 missing=True currentEnabled=False newEnabled=True path=new tabs=4->5 title=历史还原 · history connected=True overCurrent=0
B1=PASS
UI_SHOT=PASS
```

原始日志：`artifacts/b1/pg.stdout.log`、`artifacts/b1/mysql.stdout.log`、`artifacts/b1/mssql.stdout.log`（对应 `.stderr.log` 均为空）。

## 实现要点与约束核对

- 写操作均在 PG/MySQL/SQL Server 真库执行并回查：提交后再 `select` 回读库值，撤销后回读确认未变；加列/导入后回查列值与行数。
- 表数据页网格四事件与控制台结果网格共用同一组外壳处理器（`ShellWindow.Grid4.cs`），仅通过事件订阅接线，未复制第二套实现。
- DML 标识符引用按方言生成：PG/SQLite 双引号、MySQL 反引号、SQL Server 方括号；`UpdatePlanner`/`InsertPlanner` 增加可选 `SqlDialect` 参数，默认 Postgres 兼容既有单测与 Agent/CLI 调用方。
- 无 `Type.GetType` / `Activator.CreateInstance` / 反射装配 UI；无占位/TODO/仅弹提示的实现。
- 单文件均 ≤1000 行；IDE0005 由 `dotnet format style DataSurf.slnx` 自动修复，未手删 using。
- 未改动 `docs/datagrip-coverage.md`（台账由负责人统一回填）。
