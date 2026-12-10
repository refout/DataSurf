# #42 工作树与分支只读核对

- 核对时间：2026-12-10（本地会话）
- 基线：`origin/main` = `1ab11c1`（`#217 docs(chrome): 分割条热区/常态/悬停/圆角/阴影收口 #32`）
- 方式：`git worktree list`、`git worktree list --porcelain`、`git branch --merged/--no-merged origin/main`，全部为只读命令。
- 约束：本次核对**未移除、未修改任何工作树**，未执行 `git worktree remove`；在途工作树一律保留。

## 1. 工作树清单

| # | 工作树路径 | 分支 | 尖端 SHA | 提交摘要 | 合并状态（git 祖先） | 处置判断 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | `C:/Users/hale/IdeaProjects/DataSurf` | `main` | `d103d66` | 本地 main，落后 `origin/main` 8 个提交，为其祖先 | 已并入（祖先） | 主检出，保留；本地 main 需后续快进，不可删 |
| 2 | `DataSurf-wt2/p41-database` | `feat/p41-database` | `1ab11c1` | 尖端即 `origin/main` | 已并入（尖端=main） | PR 关闭后可清理 |
| 3 | `DataSurf-wt2/p41-settings` | `feat/p41-editor-extras` | `1ab11c1` | 尖端即 `origin/main` | 已并入（尖端=main） | PR 关闭后可清理 |
| 4 | `DataSurf-wt2/p42-advanced` | `feat/p42-advanced` | `385545e` | P4-2 Advanced 页属性键值表落盘往返与重复键校验 | 未并入 | 在途，禁止改动/移除 |
| 5 | `DataSurf-wt2/p42-dialogs` | `feat/p42-options` | `ae51a88` | P4-2 Options 页选项字段重开往返无头回归 | 未并入 | 在途，禁止改动/移除 |
| 6 | `DataSurf-wt2/p42-general` | `feat/p42-general-fields` | `1ab11c1` | 尖端即 `origin/main` | 已并入（尖端=main） | PR 关闭后可清理；porcelain 未见 `locked` 标记 |
| 7 | `DataSurf-wt2/p42-schemas` | `feat/p42-schemas` | `dbcc6db` | P4-2 Schemas 页驱动能力分支与落盘往返回归 | 未并入 | 在途，禁止改动/移除 |
| 8 | `DataSurf-wt3/a-toolchain` | `fix/toolchain-pwsh-bootstrap` | `b24d616` | 回归脚本在 PowerShell 5.1 下自动自举 pwsh 7 | 未并入 | 在途，禁止改动/移除 |
| 9 | `DataSurf-wt3/a47-archive` | `docs/task47-acceptance-20261210` | `67e564a` | 归档任务 #47 验收证据（日志、截图、索引文档） | 未并入 | 在途（docs PR），禁止改动/移除 |
| 10 | `DataSurf-wt3/b26-tree-states` | `fix/26-tree-selection-states` | `eb57d2d` | 结构树选中三态可区分（#26） | 未并入（祖先） | 待核 GitHub PR 状态；squash 合并后祖先不指向 main，不能据此判定已合 |
| 11 | `DataSurf-wt3/c30-icons` | `feat/c30-icon-size` | `ad43092` | 同步图标 token 口径到 16px（#30） | 未并入（祖先） | 待核 GitHub PR 状态 |
| 12 | `DataSurf-wt3/c31-tabs` | `feat/c31-tab-spec` | `88c0f63` | 页签关闭钮 16×16 热区、标题截断与溢出下拉（#31） | 未并入（祖先） | 待核 GitHub PR 状态 |
| 13 | `DataSurf-wt3/c33-spacing` | `feat/c33-spacing` | `1ab11c1` | 间距体系（#33） | 已并入（尖端=main） | PR 关闭后可清理 |
| 14 | `DataSurf-wt3/e-evidence` | `docs/evidence-34-38-41-42` | `1ab11c1` | 本证据批 #34/#38/#41/#42 | 本批工作树 | 保留至本批 PR 合并后再清理 |

## 2. 未挂工作树的本地分支

| 分支 | 合并状态（祖先） | 说明 |
| --- | --- | --- |
| `feat/p41-settings-pages` | 已并入（祖先） | 本地分支，无工作树；清理前核对 PR |
| `feat/p42-datasource-dialogs` | 已并入（祖先） | 本地分支，无工作树；清理前核对 PR |
| `docs/parity-5-6-backfill` | 未并入 | 本地分支，无工作树，在途 |
| `feat/p41-editor` | 未并入 | 本地分支，无工作树，在途 |

## 3. 核对结论与注意事项

1. **在途工作树（禁止动）**：#4 `feat/p42-advanced`、#5 `feat/p42-options`、#7 `feat/p42-schemas`、#8 `fix/toolchain-pwsh-bootstrap`、#9 `docs/task47-acceptance-20261210`，以及 #10/#11/#12 三个待核 PR 分支。这些工作树对应仍在推进的任务，本轮未做任何移除或改档。
2. **尖端已在 main 的工作树**：#2、#3、#6、#13 分支尖端等于 `1ab11c1`，可在对应 PR 确认关闭后清理；本轮未代为清理。
3. **祖先判断 ≠ PR 关闭状态**：仓库使用 squash 合并，PR 关闭后其分支提交不会成为 `origin/main` 的祖先，`git branch --merged` 看不到。#10/#11/#12 是否可清，必须先在 GitHub 核对 PR 已合并，不能只看本地祖先。
4. **锁定标记**：`git worktree list --porcelain` 输出中未出现 `locked` 行；此前记录为锁定的 `p42-general` 在本次快照中同样未见锁定字段。
5. **主检出**：#1 本地 `main` 落后 `origin/main` 8 个提交，属待快进状态；本轮未切换、未重置。
