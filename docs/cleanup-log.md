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
