# 清理日志

每次清理单独提交，记录：删了什么、为什么、查过哪些引用、影响。

## 2026-12-07 第一轮

### 1. 已完成 worktree 回收（7 个）

已合入 main 的批次 worktree 一律删除，删除前把证据目录复制到主工作区 `artifacts/`，避免随 worktree 消失：

| worktree | 分支 | 合并依据 | 证据去向 |
| --- | --- | --- | --- |
| `C:\ds-wt-b1` | `wt/p3-b1` | PR #6 | `artifacts/b1/`（原已存在，跳过复制） |
| `C:\ds-wt-b2` | `wt/p3-b2` | PR #8 | `artifacts/b2/` |
| `C:\ds-wt-b3` | `wt/p3-b3` | PR #4 | `artifacts/b3/` |
| `C:\ds-wt-b4` | `wt/p3-b4` | PR #5 | `artifacts/b4/` |
| `C:\ds-wt-b5` | `wt/p3-b5` | PR #7 | `artifacts/b5/` |
| `C:\ds-wt-b7` | `wt/p3-b7` | PR #15 | `artifacts/b7/` |
| `C:\ds-wt-b8` | `wt/p3-b8` | PR #11 | `artifacts/b8/` |

同时把未合并批次的证据先行归档：`artifacts/b6/`（PR #10）、`artifacts/b9/`（PR #13）。

保留未删：`C:\ds-wt-b6`、`C:\ds-wt-b9`（PR 未合）、`C:\ds-wt-b5b`、`C:\ds-wt-gridfix`、`C:\ds-wt-i18n`、`C:\ds-wt-p4map`、`C:\ds-wt-smoke`（worker 在跑）、`C:\ds-wt-p4map`（测绘分支待合）。

### 2. 已合并分支清理（55 个）

判定依据 `git branch --merged origin/main`，排除当前在用的 11 个分支（main、try/fluentavalonia、wt/p3-b5b、wt/p3-b6、wt/p3-b7、wt/p3-b9、wt/p3-gridfix、wt/p3-smoke、wt/p4-i18n、wt/p4-map、wt/p4-plan）。

删除：`wt/actions2`、`wt/actions3`、`wt/alter`、`wt/comments`、`wt/comments-d`、`wt/conn3`、`wt/console-rest`、`wt/console-rest2`、`wt/coverage-ledger`、`wt/dbedit`、`wt/dialect`、`wt/docs2`、`wt/dsdlg`、`wt/grid-actions`、`wt/grid-rest`、`wt/grid3`、`wt/grid4`、`wt/hierarchy`、`wt/ledger`、`wt/ledger2`、`wt/nav-rest2`、`wt/p2ddl`、`wt/p2grid2`、`wt/p2nav`、`wt/p2tree`、`wt/p3-b1`、`wt/p3-b2`、`wt/p3-b3`、`wt/p3-b5`、`wt/p3-b8`、`wt/p3-plan`、`wt/projectview`、`wt/provider-mssql`、`wt/provider-mysql`、`wt/query-paging`、`wt/schema-actions`、`wt/search-rest`、`wt/settings`、`wt/split-app`、`wt/split-connect`、`wt/split-grid`、`wt/split-grid2`、`wt/split-shell`、`wt/split-tabledoc`、`wt/split-tableeditor`、`wt/split-tree`、`wt/sqlite-referencing`、`wt/tree-rest`、`wt/tree-rest2`、`wt/treep2`、`wt/triage`、`wt/ui2`、`wt/usage`、`wt/ws4`、`wt/p3-b7`。

保留（内容已通过 PR 合入但本地分支有 rebase 残留提交，按「不 rewrite 历史」原则留着）：`wt/p2grid`、`wt/p3-b4`、`wt/p3-ledger1`、`wt/p3-ledger2`。这些不影响 main，也不再往上开发。

### 3. 构建缓存

- 主工作区 `bin/`、`obj/` 全量清理：**1359 MB**。
- `%TEMP%\dsbuild` 清理。
- C 盘可用空间 23.5 GB → **32.9 GB**。

未动：`%TEMP%\ds-coverage\recompute-coverage.ps1`（台账复算脚本，仍在使用）、各自定义 `artifacts/` 证据、`probe/` 下 CI 引用的探针（`EditorProbe`、`RedisProbe`、`SshProbe`、`probe/ssh/Dockerfile`）。

### 4. 引用核查方式

- worktree 删除前用 `git worktree list` 确认无进程占用，`--force` 仅用于已合入批次。
- 分支删除统一 `git branch -D`（已合并，无 -f 推送，不改历史）。
- `bin/obj` 与 `%TEMP%` 属可再生缓存，未做 rg 引用检查（不在版本控制内）。

## 2026-12-07 第二轮：文档归档、索引建立与证据归位

分支：`docs/cleanup-archive`（基于 `main`，未建 worktree）。范围仅限 `docs/` 与 `artifacts/`；未改 `src/`、`tests/`、`.github/`，未跑 build / 测试，未开窗。

### 1. 归档文档（7 份，`git mv` 进 `docs/archive/`，文件头加归档说明）

| 原路径 | 归档路径 | 理由 | 替代文档 |
| --- | --- | --- | --- |
| `docs/architecture.md` | `docs/archive/architecture.md` | 头部「M1 后端已实现，界面待启动」已失真；边界 / 选型由结构与环境文档承接 | `docs/code-layout.md`、`docs/dev-environment.md`、`docs/datagrip-coverage.md` |
| `docs/features.md` | `docs/archive/features.md` | 「待界面」旧状态；F01–F45 验收与台账大量重叠 | `docs/datagrip-coverage.md`、`docs/replication-backlog.md` |
| `docs/datagrip-gap-plan.md` | `docs/archive/datagrip-gap-plan.md` | 「剩余 203 条」口径与主口径（未实现 230 / 部分 89）冲突 | `docs/datagrip-coverage.md`、`docs/replication-backlog.md` |
| `docs/datagrip-gap-triage.md` | `docs/archive/datagrip-gap-triage.md` | 同上口径冲突，分诊基数已并入台账 | `docs/datagrip-coverage.md` |
| `docs/ui-handoff.md` | `docs/archive/ui-handoff.md` | 停在 v1.1 / 40 屏交接说明，已被对齐计划取代 | `docs/ui-parity-plan.md` |
| `docs/ui-coverage.md` | `docs/archive/ui-coverage.md` | 停在 v1.1 / 40 屏覆盖矩阵，已被对齐计划取代 | `docs/ui-parity-plan.md` |
| `docs/ui-spec.md` | `docs/archive/ui-spec.md` | 经判断无独立现行价值：视觉数值已由 `ui-tokens.md` 实测口径取代且旧值失真，40 屏原型已移除，组件 / 硬规则未被现行活文档引用 | `docs/ui-tokens.md`、`docs/ui-parity-plan.md` |

归档文档正文旧状态、旧批次记录均未回改，只在文件头标注归档日期与替代文档；归档区规则见 `docs/archive/README.md`。

### 2. 改写文档（1 份，不归档）

- `docs/architecture-review.md`：删掉自写的旧口径「单文件 ≤1000 行、方法 ≤80 行」（含落地检查项中的对应数字），改为「行数与方法门槛以 `docs/code-layout.md` 为准」，未复制任何行数 / 方法数字。

### 3. 根目录证据归位（5 处，移入 `artifacts/` 主题子目录）

这些产物原均为**未跟踪文件**，未产生 git 历史 rename，按文件系统移动；旧路径已不存在，新路径如下。

| 旧路径（根目录） | 新路径（artifacts/） | 主题 |
| --- | --- | --- |
| `ds-hier-wizard-report.md` | `artifacts/hier-wizard/ds-hier-wizard-report.md` | 层次视图 + 新建数据源向导批次回报 |
| `ds-hier-wizard-evidence/` | `artifacts/hier-wizard/ds-hier-wizard-evidence/` | 上述批次三库输出 / 截图 / 探针库 / 复跑脚本 |
| `ds-p2grid-report.md` | `artifacts/p2grid/ds-p2grid-report.md` | 结果网格第二批（P2Grid）回报 |
| `probe-dialect/` | `artifacts/probe-dialect/` | 三库 + 冒烟方言探针输出 |
| `runs/` | `artifacts/runs/` | alter 批次三库日志与截图（`runs/alter/`）；其中 `*.log` 受 `.gitignore` 的 `*.log` 规则忽略，未纳入版本控制，文件保留在工作区 |

### 4. 索引与产出

- 新增 `docs/DOC-INDEX.md`：现行文档用途 / 状态 / 唯一权威范围 / 最后更新日期，归档区单列对照。
- 新增 `docs/archive/README.md`：归档区只读、不参与开发依据、按替代文档查活口径。
- 本日志追加本轮记录。

### 5. 删除清单

本轮**无删除项**。默认只归档不删：归档文档含历史批次记录与取证过程，非被完全覆盖；如后续确认某份内容已被完全覆盖且 `diff` 无独有信息，再列清单经确认后处理。

### 6. 未动项

- 禁碰文档：`docs/datagrip-doc-feature-matrix.md`、`docs/datagrip-doc-deltas.md`（本轮工作区未出现，未触碰）。
- 根目录其余未跟踪 / 既有目录（`ds-grid3/`、`tools/`、`probe/`、`logs/`、`brand/` 及 `artifacts/` 既有证据目录）不在本轮清单，保持原样。
