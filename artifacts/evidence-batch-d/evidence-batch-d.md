# D 批验收证据回填取证记录（2026-12-10）

- 工作树：`C:\Users\hale\IdeaProjects\DataSurf-wt2\dB-evidence`
- 分支：`docs/evidence-batch-d`，基线 `main @ c0978d75`（与 `origin/main` 同 SHA，`git fetch --no-write-fetch-head` 后确认）。
- 红线执行：本批只改 `docs/**` 与 `artifacts/**`；`src/**`、`tests/**`、`tools/**` 既有文件未改。产品代码仅只读核对。
- 时间基准：北京时间（UTC+8）。所有取值均来自命令真实输出或真实截图；无估算、无沿用旧数。

## 1. 环境连通性

- SDK：`dotnet --version` = 11.0.100。
- 探针端口（`Test-NetConnection -InformationLevel Quiet`）：PostgreSQL `10.0.0.10:54321`、MySQL `10.0.0.10:33306`、SQL Server `10.0.0.10:31433`、Redis `10.0.0.10:63791` 均通；本机未安装 `psql` / `mysql` / `sqlcmd` CLI，仅 `sqlite3.exe` 可用。

## 2. 无头测试实跑结果

### 2.1 命令

```powershell
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj `
  -c Debug --nologo --filter "FullyQualifiedName~EditorFoldingApplyHeadlessTests|FullyQualifiedName~DatabaseListSqlTests"
```

### 2.2 结果（首次运行）

- 汇总行：`已通过! - 失败: 0，通过: 11，已跳过: 0，总计: 11，持续时间: 9 s`。
- 覆盖用例：`EditorFoldingApplyHeadlessTests.TogglingFoldingSettingRebuildsImmediately`（1 条）；`DatabaseListSqlTests`（10 条，PG/MySQL/SQLite/SQL Server 方言 SQL 文本断言）。
- 输出日志：`artifacts/evidence-batch-d/headless-test-20261210.log`。
- 取证时间：2026-12-10 10:45:06 +08:00。

### 2.3 命令（菜单 / 树）

```powershell
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj `
  -c Debug --nologo --no-build `
  --filter "FullyQualifiedName~MenuItemsHeadlessTests|FullyQualifiedName~TreeRowIndentHeadlessTests|FullyQualifiedName~TreeRowHighlightFullBleedHeadlessTests"
```

### 2.4 结果（第二次运行）

- 汇总行：`已通过! - 失败: 0，通过: 10，已跳过: 0，总计: 10，持续时间: 16 s`。
- 覆盖用例：菜单骨架 2 条（图标列固定占位、快捷键右对齐、项高 24、标题无制表符）；树缩进 3 条（每级 18px、背景铺满、高亮条 3px 左对齐）；树选中态铺满 3 类。
- 输出日志：同 `artifacts/evidence-batch-d/headless-test-20261210.log`（二次运行段追加在同一文件尾部）。

## 3. PG 链路 smoke2 复跑结果

### 3.1 命令

```powershell
tools/run-ui-smoke2.ps1 -Provider postgres -OutDir artifacts/evidence-batch-d/smoke2-pg
```

脚本流程：清理 `src/probe/tests` 下 `bin/obj` → `dotnet build DataSurf.slnx (Debug)` → 隐藏窗启动宿主（`DS_UI_SMOKE2=1`）→ 跑完即退出，再回写结果文件。

### 3.2 结果

- 汇总行（`smoke2-result.txt:36`）：`SMOKE2 total=35 pass=35 fail=0 provider=postgres`。
- 关键明细（`smoke2-result.txt:1-35`）：
  - step=2 connect-ok：`provider=postgres schema=demo`；step=5 tree-refresh：`objects=68`；
  - step=11 open-table：`rows=4 cols=2`；step=13 grid-filter：`total=4 filtered=1 restored=4`；
  - step=27 history：`history=32`；step=30 settings-persist：`rowHeight=34 connectTimeout=30`；
  - step=33 language-switch：`en=1 zh=1`；step=34 help-shortcuts：`entries=40`；step=35 close-all：`docs=0`。
- 产物目录：`artifacts/evidence-batch-d/smoke2-pg/`，含 `smoke2-result.txt`（2639 B，2026-12-10 10:50:08 +08:00）、`final-shell.png`（70795 B，2026-12-10 10:50:09 +08:00）、16 张步骤 after/edge 帧、`desktop-stdout.log`（5022 B）、`desktop-stderr.log`（0 B）。
- 脚本运行包装日志：`artifacts/evidence-batch-d/smoke2-pg-run.log`。
- 取证时间：2026-12-10 10:49:25 启动，10:50:09 收尾 +08:00。
- 口径：本轮只跑 PG；MySQL / SQL Server / Redis / SQLite 链路未在本批复跑。
- 入库说明：`*.log` 被 `.gitignore:6` 忽略，本批 `headless-test-20261210.log`、`smoke2-pg-run.log`、`smoke2-pg/desktop-*.log` 均不随提交入库；测试与 smoke2 汇总数值已抄录在本文件第 2、3 节，可据此复跑复核。

## 4. 静态代码核对落点（main 树只读）

| 项 | 核对结论 | 落点 |
| --- | --- | --- |
| P1-1 折叠开关即时生效 | 已修。`ApplySettings()` 调 `ApplyFoldingSettings()`；后者在设置值变化时立即 `RebuildEditorFoldings()` | `src/DataSurf.Desktop/Shell/Navigation/ShellWindow.Tree.cs:107`；`src/DataSurf.Desktop/Shell/Editor/ShellWindow.EditorFolding.cs:28-37`、`:40-63` |
| P1-3 菜单三条阈值 | 已修。三列骨架：16×16 图标列、标题列、间距 28 的右对齐快捷键列，项高 24 | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.MenuItems.cs:17`、`:20`、`:50-57`、`:77-87`、`:104-109` |
| P1-4 树两条阈值 | 已修。左缘 3px 高亮条随选中显隐；每级缩进 18px | `src/DataSurf.Desktop/Schema/Tree/SchemaTree.Nodes.cs:102`、`:113`、`:115-116`、`:123`；`src/DataSurf.Desktop/Schema/Tree/SchemaTree.cs:43` |
| P1-5 库名候选 | 代码 / SQL 层已修：postgres / mysql / sqlserver 三方言均有库名查询；SQLite / Redis 仍为空串。实时下拉证据未取 | `src/DataSurf.Desktop/Shell/Documents/ShellWindow.Sessions.cs:85-97`、`:99-119` |
| P2-10 语言热刷新 | 全仓 `LocalizationService.Instance.Changed +=` 仅 1 处订阅，只重建工具条与已开面板 | `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.I18n.cs:41`、`:11-43` |

## 5. 卡点清单（本批未能取证）

1. **DataGrip 对照像素**：本环境未安装 DataGrip 桌面，`§5` 主表 4 行改前截图、§5.2 / §5.3 的 DG 实测列无法采集；现有 `artifacts/datagrip-ref/` 为 2026-12-07/08 历史快照，不沿用为新读数。
2. **三方言实时库名下拉**：无头断言只覆盖 SQL 文本；MySQL / SQL Server 连接后的下拉候选需要开窗链路，本批未开窗验证；本机无 `psql/mysql/sqlcmd` CLI 可旁路直连复算。
3. **9 条交互态**（W-PAR-5/7/8/14/15/19/21/31/32）：依赖真实指针悬停 / 按压 / 失焦或系统装饰取样，现有离线脚本不产出这类状态；smoke2 明细只回读计数与文本，不覆盖这些视觉态。
4. **125% / 深色 150·200 / 网格 100% 基线 / 错误态矩阵**：现有帧矩阵不闭环；重拍需要对应自检钩子连跑多档，本批未产出新帧。
5. **CONSOLE-FINISH 原始产物**：33 张截图与 `plan-parse.log` 磁盘与索引均零命中，无法回填像素或文案断言；只能按台账登记缺口与补救口径，不凭空造产物。

## 6. Rebase 与门禁复核（2026-12-10，main `ad3c6519`）

- 分支 `docs/evidence-batch-d` rebase 到 `origin/main @ ad3c6519`（含 #194 `5be9f18`、#202 无头测试串行化）；无文件级冲突。
- 门禁结果：
  - `dotnet build DataSurf.slnx -c Debug`：0 错误（180 个既有 XML 注释警告）。
  - `dotnet test DataSurf.slnx -c Debug`：0 失败；8 个程序集合计 1284 通过（Architecture 12 / Contract 50 / Sql.Structure 62 / Core 674 / MySql 25 / SqlServer 24 / Ui 266 / Ui.Headless 171）；日志 `artifacts/evidence-batch-d/rebase-test-20261210.log`。
  - `dotnet format DataSurf.slnx --verify-no-changes`：通过，无格式差异。
- **#194 已修落地**：SQL Server 列元数据序号错位修复（PR #194，提交 `5be9f18`）。落点 `src/Providers/DataSurf.Providers.SqlServer/SqlServerProviderFactory.cs:256`（`Column()` 映射）；回归测试 `tests/DataSurf.Providers.SqlServer.Tests/SqlServerColumnOrdinalTests.cs`（2 条理论用例，覆盖空注释 / 空默认值列不抛异常、`is_computed` 与 `IsGenerated` 一致）。台账此前未将该项记为在途，本次补记已修。
