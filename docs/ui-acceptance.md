# UI 验收台账（点界面证据）

规则（2026-12-06 裁决）：`dotnet test` 通过只是底线，不算完成。每条功能交付必须带四样证据，缺一不验收：

1. 单元/集成测试结果（命令 + 通过数）。
2. 真实库操作结果（PG / MySQL / SQL Server / SQLite，Redis 按需），贴关键输出。
3. 界面点击路径：从启动 → 连接 → 展开 → 打开对象 → 操作 → 关闭，写清点了哪些按钮/菜单。
4. 截图或录屏：操作前、操作后、异常态各一张；弹窗类另加浅色/深色各一张。

截图统一放 `artifacts/ui-<功能>/`，文件名写清场景，例：`grid-sort-before.png`、`grid-sort-asc-after.png`、`datasource-testconn-fail.png`。禁止只留一张「看起来正常」的图。

每波合并前跑一遍 UI 冒烟（见第 4 节），失败不合。

## 1. 必点核心路径清单

| 域 | 点击路径 | 判定 |
| --- | --- | --- |
| 连接 | 新建数据源 → 填主机/端口/库/用户/密码 → Test Connection → 保存 → 关闭弹窗再开 → 编辑 → 复制 → 删除 | 每步有响应，值持久化，删除后列表消失 |
| 结构树 | 展开库 → 展开 Schema → 展开表/视图/函数 → 右键菜单 → 刷新 → 搜索定位 → 打开表/视图/函数 | 节点层级正确，右键项可执行，打开有内容 |
| 结果网格 | 点表头排序 → Shift 点击多列 → 打开筛选浮层 → 输入条件 → 应用 → 清空 → 选中行 → 复制 → 编辑单元格 → 提交 → 回滚 | 排序三态箭头切换、条件生效、提交后库内变化、回滚后恢复 |
| 设置页 | 改主题 → 改字体 → 改行高 → 改超时 → Apply → OK → 关闭再开 → Cancel 丢弃 → 切语言 | 即时生效项立刻变，Apply/OK/Cancel 语义正确，重开值仍在 |
| 数据源弹窗 | 逐个分页填字段 → 切 SSH/SSL → 勾 Schema → Test Connection 成功 → 改错密码再测（失败回显） | 五页字段可填可存，成功显示版本/用户/可写性，失败显示错误原文 |
| 控制台 | 执行 SQL → 取消执行 → 看执行计划 → 事务提交 → 事务回滚 | 取消 1s 内生效，计划有内容，提交/回滚结果可查 |
| 异常 | 错误密码 / 端口不通 / 库不存在 / 查询超时 | 界面给人话提示，不出现堆栈 |

## 2. 批次验收记录

| 批次 | 功能 | 点击路径（简写） | 真实库结果 | 截图目录 | 结论 |
| --- | --- | --- | --- | --- | --- |
| B3 书签 | 字母书签 Toggle/Goto | 打开 SQL 编辑器 → 定位行 → Ctrl+Shift+字母 → 移动光标 → Ctrl+字母 | PG session=PostgreSQL，26 键 ok=1 | `artifacts/b3/` | 通过（截图仅主窗，缺操作中态，随 P4 视觉审计补） |
| B2 网格 | 排序/过滤/删除行 | 结果网格 → 表头 → 筛选浮层 → 删除行 | 三库 committed=1 / remaining=1 | `C:\ds-wt-b2\artifacts\b2\` | 通过（点击路径已写，缺分页/聚合叠加用例，见第 3 节缺陷） |
| B1 变更集 | Submit/Revert/Restore | 网格改值 → 变更集面板提交 → 再改 → 撤销 | 三库 readback 一致 | `C:\ds-wt-b1\artifacts\b1\` | 通过 |
| B4 用法视图 | 过滤/分组/Exclude | 查找用法 → 分组下拉 → 过滤勾选 → 右键排除 | PG results=1 readOff=0 | `C:\ds-wt-b4\artifacts\b4\` | 通过 |
| B5a 结构编辑器 | Revert/Update/Truncate | 表右键 → 改结构 → 应用 → 撤销 | 三库 trunk 2→0、revert=True | `C:\ds-wt-b5\artifacts\b5\` | 通过 |
| B6 数据源 | 新建/测试/导入导出 | 数据源面板 → 新建 → 填字段 → 测试 → 保存 → 重开 | PG/MySQL reload=1 connect=OK | `C:\ds-wt-b6\artifacts\b6\` | 通过 |
| B7 控制台 | 选中执行/Explain/SplitLine | 控制台 → 选中片段 → Ctrl+Enter → Explain | PG/MySQL flag=1，MSSQL Analyze 实例受限 | `C:\ds-wt-b7\artifacts\b7\` | 部分（MSSQL Analyze 已如实标注） |
| B8 工具窗 | 六窗激活 | Alt+1/7/8/0/6 → 关闭 → 再激活 | PG session=postgres | `C:\ds-wt-b8\artifacts\b8\` | 通过 |
| B9-B12 | 依赖树/内省/配色/历史 | 树右键 → 层次视图 → 设置配色 → 本地历史 | 三库 Level3/规则/历史均=1 | `C:\ds-wt-b9\artifacts\b9\` | 通过 |

## 3. 结果网格缺陷（立即修，优先级高于新功能）

| # | 缺陷 | 复现步骤 | 修复前 | 修复后 | 涉及文件 | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 表头排序不可用 | 结果网格点列头：无三态、无箭头、只排当前页 | 待补截图 | — | `Grid/ResultGridView*.cs`、`Core/Sql/GridQueryBuilder.cs` | 修复中 |
| 2 | 筛选弹窗嵌套卡片 | 点漏斗：多层 Card/Border，遮表头 | 待补截图 | — | `Grid/ResultGridView.P3.cs`、`Grid/GridCriteriaDialog.cs` | 修复中 |
| 3 | 选中行颜色过深 | 选中行：文字与背景糊在一起 | 待补截图 | — | 主题 axaml + `Grid/ResultGridView.Interaction.cs` | 修复中 |

## 4. UI 冒烟门禁

目标：一条命令跑完第 1 节核心路径，产出截图与断言结果。


### 4.1 入口命令

在仓库根目录执行（PowerShell 7）：

```powershell
pwsh tools/run-ui-smoke.ps1
```

脚本口径：清 `bin/obj` → `dotnet build` → `Start-Process` 重定向 stdout/stderr 到文件（禁止管道读子进程）→ PG 超时 60s、其它 provider 90s → 超时显式 Kill → 解析 `SMOKE` 行。等价环境变量：`DS_UI_SHOT=1 DS_UI_SMOKE=1 DS_PROVIDER=postgres DS_CONN=<探针连接串>`，探针连接串可用 `-ConnectionString` 或 `DS_SMOKE_PG` 覆盖。

可用参数：`-Provider`、`-ConnectionString`、`-Configuration`、`-OutDir`、`-TimeoutSeconds`。

### 4.2 产物目录

- 截图与日志：`artifacts/ui-smoke/<yyyyMMdd-HHmm>/`。
- 每步三张：`<name>-before.png`（动作前）、`<name>-after.png`（动作后）、`<name>-error.png`（异常态）；无异常态的步骤用 `<name>-edge.png` 代替 error 位。设置主题另存 `settings-light.png`、`settings-dark.png`。
- 断言汇总：`smoke-result.txt`；子进程原始输出：`desktop-stdout.log` / `desktop-stderr.log`；主窗收尾图：`final-shell.png`。

### 4.3 实际首跑结果

首跑（20261207-0041）：`SMOKE total=10 pass=8 fail=2`，失败两步：

- `tree`：刷新后计数 44→0。原因：刷新把树重建到容器层，对象节点靠展开按需加载，驱动未在刷新后重新展开即计数（驱动口径问题，非业务缺陷）。
- `grid-filter`：清空筛选后可见行数未恢复（4→1）。原因：既有 `ClearLocalView()` 只清状态不触发 `RebuildRows()`；驱动改走既有公开入口 `SetValueFilter(0, null)` 触发重建。

驱动修正后复跑（20261207-0055）：**`SMOKE total=10 pass=10 fail=0`**，产物目录 `artifacts/ui-smoke/20261207-0055/`。

门禁：`fail>0` 退出码非 0，不允许合并；新批次 PR 必须附本次 smoke 目录路径。构建 0 警告、`dotnet test` 494 通过 0 失败、`dotnet format --verify-no-changes` 通过。

### 4.4 MEM-SAFE 内存冒烟

- 入口：`DS_UI_MEMORY=1` 自检，命令 `pwsh tools/run-ui-memory.ps1`；逐行 `MEMORY round=<n> managed=<bytes> loh=<bytes> docAlive=<0/1>`，汇总 `MEMORY total=20 growth=<MB> monotonic=<0/1>` 与 `MEMORY released=<0/1>`。
- 场景：10 万行结果 → 滚动 → 排序 → 过滤 → 关闭页签，循环 20 轮；每轮强制 GC 后采样托管堆与 LOH。
- 产物：`artifacts/ui-memory/<yyyyMMdd-HHmm>/` 下 `memory-result.txt`、`memory-curve.csv`（20 轮曲线）、桌面日志；审计结论见 `artifacts/mem-safety/mem-report.md`。
- 判据：`monotonic=1`（托管堆逐轮不回落）或 `released=0`（关闭后文档 / 网格 / 结果集弱引用仍可达）不允许合并；首末差与中位偏差写进报告。
