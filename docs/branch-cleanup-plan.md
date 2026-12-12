# 远端历史分支清理方案（清单 + 脚本，待授权执行）

- 生成时间：2026-12-12 21:47 (UTC+8)
- 基线：`origin/main` = b06afb52f2652a9db109f8f26ab90125263aaef1
- 仓库：`refout/DataSurf`
- **性质：只读前置产物。本批不删除任何远端分支、不改动任何 PR 状态；真正删除须经用户明确授权后执行。**
- 机读清单：`artifacts/branch-cleanup/branches.json`、`artifacts/branch-cleanup/branches.tsv`
- 删除脚本：`tools/prune-remote-branches.ps1`（默认 DryRun）

## 1. 四桶定义与计数

| 分桶 | 定义 | 处置 | 数量 |
| --- | --- | --- | --- |
| 桶 0 | 受保护主干（main），不参与任何删除分桶 | 禁止删除 | 1 |
| 桶 1 | 已落地 main 且对应 PR 为 MERGED | 可删 | 229 |
| 桶 2 | 已落地 main 但无对应 PR（本地遗留 / 直推） | 可删，需标注 | 1 |
| 桶 3 | 未落地 main 且对应 PR 为 CLOSED 未合并 | 需人工确认 | 4 |
| 桶 4 | 其余保守保留项（未落地 / 无 PR 的活跃或遗留分支） | 不删 | 0 |

**远端头总数：235；桶 1+2 合计可删 230 个；桶 3 需人工确认 4 个。**

## 2. 判定口径

### 2.1 落地判定（不盲信 GitHub merged 标记）

分支是否已安全落地 main，同时用本地 git 复核两个条件之一成立即判落地：

- **条件 A**：分支头提交是 `origin/main` 的祖先（`git merge-base --is-ancestor <head> origin/main` 退出码 0，对应线性 / 合并提交保留链）；
- **条件 B**：对应 PR 的合并提交（`merge_commit_sha`）已是 `origin/main` 祖先，且分支头未超前于该合并提交（squash / rebase 落地，合并后未再推新提交）。

若 PR 已合并但分支头在合并点之后又有新提交，或合并提交不在 main 上，均不判落地，保守归入保留项。

### 2.2 squash 合并说明

本仓库收口采用 squash 合并：PR 合并后，分支原始提交不会成为 `origin/main` 的祖先，因此 `git branch --merged`、ahead 计数不能单独作为已合并依据。本清单以本地落地复核（条件 A / B）为准，GitHub PR 状态仅作交叉参照。

### 2.3 分支名形态分组

| 前缀 | 桶 1 | 桶 2 | 小计 |
| --- | --- | --- | --- |
| `chore` | 8 | 0 | 8 |
| `docs` | 45 | 0 | 45 |
| `evidence` | 2 | 0 | 2 |
| `feat` | 63 | 0 | 63 |
| `fix` | 41 | 0 | 41 |
| `perf` | 1 | 0 | 1 |
| `qg` | 7 | 0 | 7 |
| `refactor` | 10 | 0 | 10 |
| `test` | 7 | 0 | 7 |
| `try` | 1 | 0 | 1 |
| `wt` | 44 | 1 | 45 |

## 3. 桶 1 + 桶 2 可删清单（共 230 条）

> 下表「合入 commit」：桶 1 取 PR 合并提交（squash commit）；桶 2 取分支头提交（无 PR）。删除前建议逐条打开对应 PR 复核：分支头无合并后新推送、无未关闭评论或阻塞项。

### `chore/*`（8 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `chore/ci-pr-lite` | #291 | `6afd435149` | 2026-12-11T21:04:17+08:00 | hale |
| `chore/cs1591-pass5` | #255 | `252fc9a526` | 2026-12-11T08:23:26+08:00 | refout |
| `chore/i18n-key-audit` | #242 | `dc22d2241f` | 2026-12-11T05:14:15+08:00 | refout |
| `chore/icon30-tail` | #228 | `78e0b806e9` | 2026-12-10T23:18:13+08:00 | refout |
| `chore/main-window-shot-20261208` | #149 | `658abddc32` | 2026-12-08T21:04:52+08:00 | refout |
| `chore/regression-chain-20261209` | #177 | `8424a3be00` | 2026-12-09T11:55:48+08:00 | refout |
| `chore/toolchain-encoding` | #236 | `949288ae54` | 2026-12-11T03:45:58+08:00 | refout |
| `chore/xml-doc-core` | #247 | `6c2e5bf40c` | 2026-12-11T06:32:31+08:00 | refout |

### `docs/*`（45 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `docs/archive-pass` | #244 | `d9cfd25334` | 2026-12-11T05:54:28+08:00 | refout |
| `docs/backfill-d24-d25-113-115` | #116 | `ad12d5d5e3` | 2026-12-08T12:56:11+08:00 | refout |
| `docs/backlog-reconcile` | #248 | `9ea7858ae3` | 2026-12-11T06:49:45+08:00 | refout |
| `docs/capture-20261208-checkpoint` | #127 | `324669b4ac` | 2026-12-08T15:49:33+08:00 | refout |
| `docs/cleanup-archive` | #67 | `ca395f5212` | 2026-12-07T20:40:58+08:00 | refout |
| `docs/cs1591-connections-20261208` | #131 | `099d4ba821` | 2026-12-08T16:25:37+08:00 | refout |
| `docs/cs1591-core-phase2` | #95 | `033fe1f5ba` | 2026-12-07T23:38:49+08:00 | refout |
| `docs/cs1591-phased-plan` | #91 | `793c80d78b` | 2026-12-07T23:04:46+08:00 | refout |
| `docs/cs1591-tunneling-20261208` | #130 | `db9dbd5ef0` | 2026-12-08T16:18:58+08:00 | refout |
| `docs/d19d20-landed` | #104 | `7b945e245b` | 2026-12-08T00:32:04+08:00 | refout |
| `docs/d21d22d24-landed` | #109 | `c26d393263` | 2026-12-08T01:25:11+08:00 | refout |
| `docs/d23-landed` | #110 | `7ea76cf0a7` | 2026-12-08T01:38:56+08:00 | refout |
| `docs/d25-landed` | #111 | `1e7b9ddc57` | 2026-12-08T02:16:37+08:00 | refout |
| `docs/datagrip-deltas-r2` | #99 | `2b4d4097a5` | 2026-12-07T23:55:32+08:00 | refout |
| `docs/datagrip-feature-matrix` | #65 | `23a63a88dc` | 2026-12-07T19:55:05+08:00 | refout |
| `docs/datagrip-feature-matrix-r2` | #79 | `3f02469639` | 2026-12-07T21:07:03+08:00 | refout |
| `docs/datagrip-matrix-r3` | #97 | `628e0b18b9` | 2026-12-07T23:50:12+08:00 | refout |
| `docs/decompile-remaining-20261208` | #143 | `2cf6b5b833` | 2026-12-08T18:56:57+08:00 | refout |
| `docs/decompile-schemas-icons-20261208` | #142 | `72ebe3ee16` | 2026-12-08T18:56:27+08:00 | refout |
| `docs/dg-config-editor-evidence-20261208` | #137 | `1ca53168f7` | 2026-12-08T18:26:01+08:00 | refout |
| `docs/dg-copy-icons-evidence` | #150 | `37a76ebdc4` | 2026-12-08T21:09:05+08:00 | refout |
| `docs/dg-deltas-backlog` | #100 | `a99d9c5f58` | 2026-12-07T23:58:13+08:00 | refout |
| `docs/dg-parity-evidence-round2` | #141 | `00c7850c8e` | 2026-12-08T18:55:45+08:00 | refout |
| `docs/dg-platform-evidence-round2` | #151 | `8d09ed783b` | 2026-12-08T21:13:31+08:00 | refout |
| `docs/dg-settings-facts` | #103 | `5dd5e66691` | 2026-12-08T00:40:20+08:00 | refout |
| `docs/dialog-interaction-audit-20261209` | #169 | `74278d38bd` | 2026-12-09T01:51:15+08:00 | refout |
| `docs/dialog-zoom-audit-20261209` | #174 | `3354446ab9` | 2026-12-09T02:28:36+08:00 | refout |
| `docs/evidence-34-38-41-42` | #219 | `7356d06a36` | 2026-12-10T21:29:01+08:00 | refout |
| `docs/evidence-batch-d` | #196 | `8339c3eb8b` | 2026-12-10T12:11:05+08:00 | refout |
| `docs/index-sync` | #89 | `ec836d18a7` | 2026-12-07T22:49:30+08:00 | refout |
| `docs/keymap-resource-audit` | #122 | `9d9098ff5a` | 2026-12-08T15:09:49+08:00 | refout |
| `docs/paging-actions-ledger-20261208` | #129 | `1d691072b4` | 2026-12-08T16:04:21+08:00 | refout |
| `docs/parity-2026-findings` | #61 | `7fc7a355d5` | 2026-12-07T18:50:18+08:00 | refout |
| `docs/parity-5-6-backfill` | #188 | `18716fd1b5` | 2026-12-09T23:56:49+08:00 | refout |
| `docs/parity-5-6-menu-columns` | #192 | `c0978d750a` | 2026-12-10T01:24:23+08:00 | refout |
| `docs/parity-consistency-pass2` | #232 | `9284d96643` | 2026-12-11T01:28:41+08:00 | refout |
| `docs/pixel-review-final` | #235 | `2b70bda1bf` | 2026-12-11T02:49:17+08:00 | refout |
| `docs/quality-audit` | #78 | `5d7ea1692d` | 2026-12-07T21:04:23+08:00 | refout |
| `docs/remaining-work-20261209` | #178 | `72336f2a79` | 2026-12-09T13:33:46+08:00 | DataSurf Bot |
| `docs/render-band-audit-20261209` | #176 | `ed661788c3` | 2026-12-09T10:24:53+08:00 | refout |
| `docs/row-height-conflicts` | #240 | `38ea1d422f` | 2026-12-11T04:36:18+08:00 | refout |
| `docs/support-scope-20261208` | #136 | `453dd3ac3e` | 2026-12-08T18:09:01+08:00 | refout |
| `docs/task47-acceptance-20261210` | #204 | `29a0b610c0` | 2026-12-10T14:28:55+08:00 | refout |
| `docs/ui-design-tokens-20261208` | #126 | `54cdb428b1` | 2026-12-08T15:39:32+08:00 | refout |
| `docs/windows-signing-na-decisions` | #112 | `4811207de7` | 2026-12-08T12:05:54+08:00 | refout |

### `evidence/*`（2 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `evidence/grid-density-icons` | #245 | `475fae0447` | 2026-12-11T06:03:22+08:00 | refout |
| `evidence/zoom-200-and-icon-slot` | #238 | `b3a2161569` | 2026-12-11T04:18:04+08:00 | refout |

### `feat/*`（63 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `feat/69-smoke2-redis` | #197 | `e34c234983` | 2026-12-10T12:22:37+08:00 | oo w |
| `feat/c27-menu-states` | #209 | `d103d662e3` | 2026-12-10T16:23:49+08:00 | refout |
| `feat/c28-cursor-fold` | #211 | `b49d290290` | 2026-12-10T17:30:53+08:00 | refout |
| `feat/c29-button-spec` | #212 | `82856ccc45` | 2026-12-10T17:49:41+08:00 | refout |
| `feat/c30-icon-size` | #214 | `f671d7cc07` | 2026-12-10T18:42:06+08:00 | refout |
| `feat/c31-tab-spec` | #216 | `8a1241a0e8` | 2026-12-10T19:41:32+08:00 | refout |
| `feat/c32-splitter` | #217 | `1ab11c16c2` | 2026-12-10T20:17:43+08:00 | refout |
| `feat/c33-spacing` | #222 | `92a517fc42` | 2026-12-10T21:48:41+08:00 | refout |
| `feat/col-manage` | #113 | `b662f36730` | 2026-12-08T12:27:19+08:00 | refout |
| `feat/completion-no-preselect` | #58 | `a91e320fcb` | 2026-12-07T18:04:51+08:00 | refout |
| `feat/connect-dialog-advanced-20261208` | #156 | `2bb1986b36` | 2026-12-08T22:22:06+08:00 | refout |
| `feat/connect-dialog-layout-fix-20261208` | #146 | `20d8867597` | 2026-12-08T20:19:55+08:00 | refout |
| `feat/connect-dialog-ssh-ssl-20261208` | #154 | `16a184963b` | 2026-12-08T22:32:38+08:00 | refout |
| `feat/connect-dialog-structure-20261208` | #140 | `2400f36507` | 2026-12-08T18:48:48+08:00 | refout |
| `feat/connection-metadata-20261209` | #167 | `640ccb974b` | 2026-12-09T01:28:33+08:00 | refout |
| `feat/d21-d22-sort-filter-history` | #106 | `fddac5555f` | 2026-12-08T01:07:28+08:00 | refout |
| `feat/d21-local-search-completion-20261209` | #171 | `4d03d9f02b` | 2026-12-09T02:00:00+08:00 | refout |
| `feat/d23-paging-position-presets` | #107 | `361fb8da7b` | 2026-12-08T01:36:33+08:00 | refout |
| `feat/d24-bool-dot-keys` | #105 | `986d0f6245` | 2026-12-08T00:56:28+08:00 | refout |
| `feat/d25-data-editor-settings` | #108 | `a7141e2293` | 2026-12-08T02:09:27+08:00 | refout |
| `feat/d27-display-type-filter-20261209` | #172 | `54bd7ec879` | 2026-12-09T02:07:26+08:00 | refout |
| `feat/editable-db-driver-label-20261208` | #153 | `cb51b1505a` | 2026-12-08T21:50:37+08:00 | refout |
| `feat/filter-history-popup` | #118 | `6bf6aeec54` | 2026-12-08T14:05:51+08:00 | refout |
| `feat/fluenticons-unify-20261209` | #166 | `702bdf7125` | 2026-12-09T00:58:33+08:00 | refout |
| `feat/generated-columns` | #115 | `50576ca589` | 2026-12-08T12:46:09+08:00 | refout |
| `feat/grid-action-realnames` | #125 | `05b96e0f0f` | 2026-12-08T15:26:57+08:00 | refout |
| `feat/grid-sort-indicator-hotzone` | #102 | `399b8f11aa` | 2026-12-08T00:21:17+08:00 | refout |
| `feat/headermenu-capture-20261208` | #120 | `02e9031b72` | 2026-12-08T14:22:44+08:00 | refout |
| `feat/i18n-grid-2026` | #82 | `f1228bc6a1` | 2026-12-07T21:35:07+08:00 | refout |
| `feat/i18n-grid-batch2` | #94 | `2057f390e3` | 2026-12-07T23:31:29+08:00 | refout |
| `feat/ide-zoom-scale` | #124 | `b073089d5b` | 2026-12-08T15:19:07+08:00 | refout |
| `feat/jdbc-url-expand-button-20261208` | #157 | `303495d8a2` | 2026-12-08T22:27:49+08:00 | refout |
| `feat/menu-submenu-states` | #239 | `52cf37af1a` | 2026-12-11T04:21:04+08:00 | refout |
| `feat/options-page-parity-20261208` | #152 | `c76c0717f4` | 2026-12-08T21:21:57+08:00 | refout |
| `feat/options-persistence-20261208` | #161 | `2f83b76897` | 2026-12-09T00:09:17+08:00 | refout |
| `feat/p41-appearance` | #199 | `ba5e09fdd7` | 2026-12-10T11:46:21+08:00 | refout |
| `feat/p41-data-editor` | #213 | `ce373f1a6f` | 2026-12-10T18:11:44+08:00 | refout |
| `feat/p41-database` | #223 | `667b66f34c` | 2026-12-10T21:49:21+08:00 | refout |
| `feat/p41-diagnostics` | #208 | `0741ec38de` | 2026-12-10T15:20:33+08:00 | refout |
| `feat/p41-editor` | #201 | `560fd91d61` | 2026-12-10T12:26:42+08:00 | oo w |
| `feat/p41-editor-extras` | #221 | `696d7ec3e8` | 2026-12-10T21:38:37+08:00 | refout |
| `feat/p41-keymap` | #205 | `47bb4cf765` | 2026-12-10T14:49:59+08:00 | refout |
| `feat/p41-reset-defaults` | #225 | `5d78d10710` | 2026-12-10T22:26:55+08:00 | refout |
| `feat/p41-sql-execution` | #210 | `485f2329eb` | 2026-12-10T17:10:29+08:00 | refout |
| `feat/p42-advanced` | #218 | `52a67aa9a0` | 2026-12-10T21:17:26+08:00 | DataSurf Bot |
| `feat/p42-general` | #195 | `4dca8493d6` | 2026-12-10T11:46:06+08:00 | refout |
| `feat/p42-general-fields` | #220 | `583d814be5` | 2026-12-10T21:54:58+08:00 | refout |
| `feat/p42-options` | #198 | `05972ce056` | 2026-12-10T12:22:43+08:00 | oo w |
| `feat/p42-options-fields` | #226 | `c33d316574` | 2026-12-10T22:34:12+08:00 | refout |
| `feat/p42-reorder-driverinfo` | #227 | `afcdc0208e` | 2026-12-10T23:33:04+08:00 | refout |
| `feat/p42-schemas` | #215 | `3200823312` | 2026-12-10T18:55:51+08:00 | refout |
| `feat/p42-ssh-ssl` | #200 | `8221ef280d` | 2026-12-10T12:22:45+08:00 | oo w |
| `feat/p42-sshssl-fields` | #224 | `57718116a2` | 2026-12-10T22:25:44+08:00 | refout |
| `feat/row-count-pill` | #128 | `df36c06ba0` | 2026-12-08T15:59:28+08:00 | refout |
| `feat/schemas-page-capture-20261208` | #134 | `87a76b0ec4` | 2026-12-08T17:56:40+08:00 | refout |
| `feat/secret-store-20261209` | #164 | `26d4361139` | 2026-12-09T00:29:02+08:00 | refout |
| `feat/settings-capture-20261208` | #121 | `6414895fe9` | 2026-12-08T14:41:36+08:00 | refout |
| `feat/sort-level-numbers` | #119 | `82e6855607` | 2026-12-08T14:17:37+08:00 | refout |
| `feat/time-format-z-offset` | #117 | `d8a435bbd7` | 2026-12-08T13:54:35+08:00 | refout |
| `feat/timetz-zone-display` | #114 | `93d7399304` | 2026-12-08T12:37:31+08:00 | refout |
| `feat/tree-schema-filter-20261209` | #168 | `6dd2c711d3` | 2026-12-09T01:33:40+08:00 | refout |
| `feat/ui-scale-125` | #189 | `5812afcaed` | 2026-12-10T00:05:30+08:00 | refout |
| `feat/ui-zoom-90-tier` | #233 | `8249554db8` | 2026-12-11T01:47:20+08:00 | refout |

### `fix/*`（41 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `fix/26-tree-selection-states` | #207 | `5ace3857a2` | 2026-12-10T15:09:20+08:00 | refout |
| `fix/67-sqlserver-column-ordinals` | #194 | `5be9f18832` | 2026-12-10T10:46:24+08:00 | refout |
| `fix/68-smoke2-dialog-shot` | #193 | `2e5115c0e6` | 2026-12-10T10:34:56+08:00 | refout |
| `fix/audit-q01-q02-q03` | #88 | `04527bd3fd` | 2026-12-07T22:48:39+08:00 | DataSurf-Bot |
| `fix/button-min-width` | #234 | `fd249e962f` | 2026-12-11T02:12:45+08:00 | refout |
| `fix/button-tristate-brushes` | #237 | `b7e51e8d17` | 2026-12-11T03:32:48+08:00 | refout |
| `fix/cell-edit-overlay-20261208` | #158 | `0003c358d2` | 2026-12-08T23:06:12+08:00 | refout |
| `fix/completion-highlight-first` | #63 | `c4f010da08` | 2026-12-07T19:26:24+08:00 | refout |
| `fix/connect-dialog-ssh-ssl-proxy-group-20261208` | #159 | `fcbeebed59` | 2026-12-08T23:09:43+08:00 | refout |
| `fix/datasource-entry-noconnect-20261209` | #185 | `92dc6f8c17` | 2026-12-09T22:10:52+08:00 | refout |
| `fix/dialog-states-and-options-layout-20261209` | #175 | `0ec1d5b3c2` | 2026-12-09T03:22:50+08:00 | refout |
| `fix/ds-conn-ui-text` | #64 | `004c7477d6` | 2026-12-07T20:51:44+08:00 | refout |
| `fix/filter-bar-completion-20261208` | #155 | `8dd82c02e9` | 2026-12-08T22:06:01+08:00 | refout |
| `fix/header-glyph-vector-icons-20261208` | #135 | `81e77a371a` | 2026-12-08T22:23:55+08:00 | refout |
| `fix/header-icon-ink-20261209` | #187 | `ef59f2bc0e` | 2026-12-09T22:09:49+08:00 | refout |
| `fix/header-menu-parity` | #62 | `e6c590aef5` | 2026-12-07T19:09:50+08:00 | refout |
| `fix/menu-icon-hotkey-column` | #190 | `2410a5dc9d` | 2026-12-10T00:59:13+08:00 | refout |
| `fix/mssql-rowversion-readonly` | #86 | `e6c317717a` | 2026-12-07T22:18:34+08:00 | refout |
| `fix/newds-badge-and-connect-20261209` | #183 | `a147ff59c0` | 2026-12-09T22:54:51+08:00 | refout |
| `fix/p1-logic-20261209` | #179 | `752179a573` | 2026-12-09T15:11:10+08:00 | refout |
| `fix/p1-visual-20261209` | #180 | `a445ce8eb2` | 2026-12-09T16:10:14+08:00 | refout |
| `fix/paging-dock-legacy-position` | #148 | `3ddf66abd8` | 2026-12-08T21:02:12+08:00 | refout |
| `fix/parity-editor-gutter` | #101 | `c790151143` | 2026-12-08T00:08:47+08:00 | refout |
| `fix/pg-char-text-projection-20261208` | #132 | `6de307df89` | 2026-12-08T17:22:28+08:00 | refout |
| `fix/result-area-no-bottom-band-20261208` | #133 | `da3f186eba` | 2026-12-08T17:51:24+08:00 | refout |
| `fix/result-band-rework-20261208` | #139 | `274b5ca9d2` | 2026-12-08T18:58:31+08:00 | refout |
| `fix/result-paging-cluster-right-20261208` | #145 | `d2775db623` | 2026-12-08T19:31:13+08:00 | refout |
| `fix/secret-store-linux-tests-20261209` | #173 | `1250a0f27b` | 2026-12-09T02:17:49+08:00 | refout |
| `fix/session-gate-dispose-20261209` | #163 | `43ed58582a` | 2026-12-09T00:29:48+08:00 | refout |
| `fix/sort-toggle` | #60 | `4c0fabaf80` | 2026-12-07T18:34:43+08:00 | refout |
| `fix/ssh-config-editor-entity-20261209` | #170 | `d621834827` | 2026-12-09T02:35:25+08:00 | refout |
| `fix/ssh-ssl-page-per-reference-20261209` | #165 | `0831159c37` | 2026-12-09T00:57:04+08:00 | refout |
| `fix/ssh-template-null-20261209` | #181 | `ac72aab9f8` | 2026-12-09T17:54:32+08:00 | refout |
| `fix/test-headless-parallelism` | #202 | `ad3c651983` | 2026-12-10T11:40:46+08:00 | refout |
| `fix/toolbar-row-32-20261209` | #186 | `8d0a45c0cd` | 2026-12-09T22:10:00+08:00 | refout |
| `fix/toolchain-pwsh-bootstrap` | #206 | `bf3d2a0e28` | 2026-12-10T15:01:42+08:00 | refout |
| `fix/tree-arrow-icon-gap` | #191 | `532c2b04ed` | 2026-12-10T00:19:33+08:00 | refout |
| `fix/tree-dblclick-open-20261208` | #138 | `e87e43e6ea` | 2026-12-08T18:58:27+08:00 | refout |
| `fix/tree-indent-18px-20261209` | #184 | `3de277cd74` | 2026-12-09T22:09:35+08:00 | refout |
| `fix/tree-indent-20261209` | #182 | `3930f6a59a` | 2026-12-09T19:10:09+08:00 | refout |
| `fix/tree-row-highlight-full-bleed-20261208` | #144 | `d27d55b878` | 2026-12-08T18:58:34+08:00 | refout |

### `perf/*`（1 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `perf/grid-2026-baseline` | #59 | `1090f1945b` | 2026-12-07T18:09:01+08:00 | refout |

### `qg/*`（7 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `qg/quality-gates-docs-ci` | #74 | `aa67e17bfc` | 2026-12-07T20:43:24+08:00 | refout |
| `qg/scan-changelog` | #68 | `be2410055f` | 2026-12-07T20:41:31+08:00 | refout |
| `qg/scan-comment-banned` | #70 | `a6cc33d135` | 2026-12-07T20:42:04+08:00 | refout |
| `qg/scan-empty-catch` | #73 | `dd482dd70c` | 2026-12-07T20:42:54+08:00 | refout |
| `qg/scan-size-limits` | #72 | `49f265a990` | 2026-12-07T20:42:37+08:00 | refout |
| `qg/scan-ui-hardcoded-zh` | #71 | `af22a7864f` | 2026-12-07T20:42:20+08:00 | refout |
| `qg/verify-comment-only-diff` | #69 | `a2d6a55afb` | 2026-12-07T20:41:47+08:00 | refout |

### `refactor/*`（10 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `refactor/comments-core-humanizer` | #85 | `c13baee491` | 2026-12-07T22:06:45+08:00 | refout |
| `refactor/comments-desktop-batch1` | #92 | `91fa6bd3f7` | 2026-12-07T23:14:20+08:00 | refout |
| `refactor/comments-providers` | #96 | `a2a4162611` | 2026-12-07T23:42:28+08:00 | refout |
| `refactor/move-selfcheck-assets-rest` | #84 | `2caed5bb7f` | 2026-12-07T22:03:05+08:00 | refout |
| `refactor/move-smoke2-to-selfchecks` | #75 | `eb35d0467e` | 2026-12-07T20:48:35+08:00 | refout |
| `refactor/settings-n1-move-types` | #81 | `c1cb297957` | 2026-12-07T21:30:43+08:00 | refout |
| `refactor/settings-n2-2-appearance` | #98 | `b127f18670` | 2026-12-07T23:56:19+08:00 | refout |
| `refactor/settings-n2-page-samples` | #93 | `d18db9c696` | 2026-12-07T23:30:45+08:00 | refout |
| `refactor/test-hooks-shell` | #76 | `61c2e25033` | 2026-12-07T20:50:08+08:00 | refout |
| `refactor/ui-snapshot-sink` | #83 | `af7f138533` | 2026-12-07T21:43:55+08:00 | refout |

### `test/*`（7 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `test/arch-host-crash` | #87 | `51541b4603` | 2026-12-07T22:39:05+08:00 | refout |
| `test/core-edge-ui-evidence` | #80 | `cf80ca0624` | 2026-12-07T21:14:03+08:00 | refout |
| `test/grid-header-rules` | #57 | `20b928880e` | 2026-12-07T17:48:53+08:00 | refout |
| `test/isolate-diagnostics-roots` | #272 | `65873b7774` | 2026-12-11T14:20:43+08:00 | oo w |
| `test/parity-interaction-evidence` | #90 | `852b98aded` | 2026-12-07T22:55:56+08:00 | refout |
| `test/selfcheck-arch-gate` | #77 | `a63e740a65` | 2026-12-07T21:08:57+08:00 | refout |
| `test/ssh-tunnel-e2e-20261209` | #162 | `46544d4291` | 2026-12-09T00:32:28+08:00 | refout |

### `try/*`（1 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `try/fluentavalonia` | #2 | `8985d3717b` | 2026-12-06T22:07:10+08:00 | refout |

### `wt/*`（45 条）

| 分支 | PR | 合入 commit | 末次提交 | 作者 |
| --- | --- | --- | --- | --- |
| `wt/arc0` | #21 | `33bbe1f857` | 2026-12-07T01:47:52+08:00 | refout |
| `wt/arc1` | #30 | `0877f4a49b` | 2026-12-07T03:15:45+08:00 | refout |
| `wt/arc2` | #33 | `46d3efbed5` | 2026-12-07T04:01:43+08:00 | refout |
| `wt/arc3` | #37 | `b9a792b8cf` | 2026-12-07T08:06:12+08:00 | xizxi |
| `wt/arc4` | #44 | `6cbfa8da2d` | 2026-12-07T09:07:08+08:00 | refout |
| `wt/console-adv` | #25 | `e700caf8f4` | 2026-12-07T02:25:17+08:00 | refout |
| `wt/console-finish` | #50 | `343420b339` | 2026-12-07T12:24:50+08:00 | refout |
| `wt/core-edge` | #54 | `dd61fb17a0` | 2026-12-07T14:00:29+08:00 | refout |
| `wt/dataedit-adv` | #42 | `39d31a1d8f` | 2026-12-07T08:53:15+08:00 | refout |
| `wt/dsrc-sec` | #31 | `cc767e6268` | 2026-12-07T04:14:18+08:00 | refout |
| `wt/edit-adv` | #34 | `45eb1de50e` | 2026-12-07T04:07:58+08:00 | refout |
| `wt/gridperf` | #35 | `976689fdf3` | 2026-12-07T05:03:28+08:00 | xizxi |
| `wt/i18n2` | #26 | `baea2aba0e` | 2026-12-07T02:17:12+08:00 | refout |
| `wt/i18n3` | #32 | `4213273628` | 2026-12-07T03:29:23+08:00 | refout |
| `wt/keymap-help` | #36 | `2c82833b5d` | 2026-12-07T04:57:24+08:00 | refout |
| `wt/p2grid2` | — | `e865bd59a4` | 2026-12-06T18:56:41+08:00 | refout |
| `wt/p3-b1` | #6 | `86ad7b5f62` | 2026-12-06T23:14:03+08:00 | refout |
| `wt/p3-b13` | #22 | `8168a51ec5` | 2026-12-07T01:56:42+08:00 | refout |
| `wt/p3-b2` | #8 | `192e9074d6` | 2026-12-06T23:27:09+08:00 | xizxi |
| `wt/p3-b3` | #4 | `4fcd77b1e7` | 2026-12-06T23:00:45+08:00 | xizxi |
| `wt/p3-b4` | #5 | `1fdb06e57e` | 2026-12-06T23:21:32+08:00 | xizxi |
| `wt/p3-b5` | #7 | `4b1809c36a` | 2026-12-06T23:21:05+08:00 | xizxi |
| `wt/p3-b5b` | #18 | `92ccb39a19` | 2026-12-07T01:09:02+08:00 | refout |
| `wt/p3-b6` | #10 | `51a47c478b` | 2026-12-07T00:23:11+08:00 | xizxi |
| `wt/p3-b7` | #15 | `6690e00b22` | 2026-12-07T00:13:48+08:00 | xizxi |
| `wt/p3-b8` | #11 | `81a75a67ad` | 2026-12-06T23:52:32+08:00 | xizxi |
| `wt/p3-b9` | #13 | `ab4cc585fb` | 2026-12-07T00:29:06+08:00 | xizxi |
| `wt/p3-gridfix` | #23 | `7df36cb039` | 2026-12-07T02:02:10+08:00 | refout |
| `wt/p3-ledger1` | #9 | `2622a0bebf` | 2026-12-06T23:37:22+08:00 | xizxi |
| `wt/p3-ledger2` | #12 | `1dd41c1b36` | 2026-12-07T00:02:21+08:00 | xizxi |
| `wt/p3-mem` | #24 | `f1e209350f` | 2026-12-07T02:32:53+08:00 | refout |
| `wt/p3-plan` | #3 | `1b394323a2` | 2026-12-06T23:03:09+08:00 | xizxi |
| `wt/p3-smoke` | #19 | `a74d9ea985` | 2026-12-07T01:26:50+08:00 | refout |
| `wt/p4-dialog` | #27 | `0e5a61995b` | 2026-12-07T02:42:28+08:00 | refout |
| `wt/p4-i18n` | #17 | `9397161c25` | 2026-12-07T01:00:53+08:00 | xizxi |
| `wt/p4-map` | #16 | `af141aa509` | 2026-12-07T00:54:28+08:00 | xizxi |
| `wt/p4-plan` | #14 | `c7440c617c` | 2026-12-07T00:38:56+08:00 | xizxi |
| `wt/p4-settings1` | #20 | `d4f2108a2d` | 2026-12-07T01:41:28+08:00 | refout |
| `wt/parity` | #52 | `f622145891` | 2026-12-07T13:01:42+08:00 | refout |
| `wt/perf` | #29 | `0766f8378b` | 2026-12-07T02:50:38+08:00 | refout |
| `wt/selfcheck` | #56 | `24e03ec53a` | 2026-12-07T17:09:02+08:00 | refout |
| `wt/settings-full` | #39 | `b2630d8dfa` | 2026-12-07T05:25:37+08:00 | refout |
| `wt/smoke2` | #55 | `043643c2df` | 2026-12-07T15:50:02+08:00 | refout |
| `wt/struct-tools` | #28 | `ef61337861` | 2026-12-07T03:05:51+08:00 | refout |
| `wt/theme-edit` | #53 | `40c4c04a06` | 2026-12-07T13:49:33+08:00 | refout |

## 4. 桶 3 需人工确认清单（4 条）

以下分支对应 CLOSED 未合并 PR，改动尚未落地 main，**不得自动删除**。四条已逐条裁定，结论与证据见 `docs/branch-cleanup-triaged.md`；均为「已被替代」，无仍缺项，可在授权后并入可删范围。

| 分支 | PR | 末次提交 | 作者 | 裁定 | 依据 |
| --- | --- | --- | --- | --- | --- |
| `docs/dg-platform-evidence` | #147 | 2026-12-08T21:02:12+08:00 | refout | 已被替代（#148） | 见 `branch-cleanup-triaged.md` §2 |
| `fix/headless-static-state-indent` | #203 | 2026-12-10T11:40:39+08:00 | refout | 已被替代（#202） | 见 `branch-cleanup-triaged.md` §3 |
| `fix/ssh-config-dropdown-transitional-20261208` | #160 | 2026-12-08T23:59:54+08:00 | refout | 已被替代（#165） | 见 `branch-cleanup-triaged.md` §4 |
| `refactor/test-hooks` | #66 | 2026-12-07T20:16:47+08:00 | refout | 已被替代（#76） | 见 `branch-cleanup-triaged.md` §5 |

## 5. 删除脚本用法与参数

脚本路径：`tools/prune-remote-branches.ps1`

### 5.1 默认行为（DryRun）

不带任何开关运行即为 DryRun：只读取本地清单，打印将删除的分支与分桶计数，**不调用任何 DELETE 接口、不改 PR 状态**；DryRun 输出落盘到 `artifacts/branch-cleanup/dryrun-<timestamp>.txt`。

```powershell
pwsh tools/prune-remote-branches.ps1
```

### 5.2 真正执行（须经授权 + 交互确认）

真正删除必须显式传入 `-Execute`，并用 `-ConfirmBucket` 指定允许删除的桶（`1`、`2` 或 `1,2`）。执行前脚本打印「将删除 N 个远端分支，不可恢复」，并要求控制台输入 `YES` 二次确认；未确认即中止，不删除任何分支。

```powershell
# 仅删桶 1（已落地且 PR MERGED）
pwsh tools/prune-remote-branches.ps1 -Execute -ConfirmBucket 1

# 删桶 1 + 桶 2
pwsh tools/prune-remote-branches.ps1 -Execute -ConfirmBucket 1,2
```

### 5.3 参数

| 参数 | 说明 |
| --- | --- |
| `-Execute` | 真正执行删除；缺省为 DryRun（只展示，不删除）。 |
| `-ConfirmBucket` | 允许删除的桶，取值 1、2 或 1,2；仅在 `-Execute` 时必填。 |
| `-Exclude` | 逗号分隔的正则表达式，命中分支名的候选将被排除（不删除）。例如 `wt/.*,docs/.*`。 |
| `-Inventory` | 分支清单 TSV 路径，默认 `artifacts/branch-cleanup/branches.tsv`。 |
| `-Repo` | 远端仓库，默认 `refout/DataSurf`。 |
| `-LogDir` | 执行日志目录，默认 `artifacts/branch-cleanup`。 |

### 5.4 删除通道与日志

- 删除通道：`gh api -X DELETE /repos/<Repo>/git/refs/heads/<branch>`。
- 执行日志：`artifacts/branch-cleanup/prune-<timestamp>.log`，逐条记录 OK / FAIL。
- 单个分支失败不中断；执行结束汇总成功与失败清单，存在失败时脚本退出码为 1。
- 保护分支（桶 0，`main`）永不参与删除；桶 3、桶 4 一律不在删除范围。

## 6. 执行前置条件（授权要求）

1. **用户明确授权**：远端分支删除不可逆，必须由用户单独授权后才可执行 `-Execute`；本批产物仅为清单与脚本，不构成已执行删除。
2. **清单复核**：执行前确认 `branches.tsv` 为最新；桶 1+2 候选与 DryRun 输出一致。
3. **保护分支与在途分支**：`main` 不删；当前仍在开发、在途工作树对应的分支不在本清单删除范围。
4. **桶 3 先人工确认**：4 条 CLOSED 未合并分支须先逐条核对，不得并入自动删除。
5. **失败可追溯**：删除后若有失败项，按 `prune-<timestamp>.log` 失败清单另行处理；已删除分支不在远端恢复，需从本地留存或其他分支找回。

## 7. 本批产物清单

| 产物 | 说明 |
| --- | --- |
| `artifacts/branch-cleanup/branches.json` | 全量分支机读判定结果（合入状态、PR 号 / 状态、末次提交、作者、分桶）。 |
| `artifacts/branch-cleanup/branches.tsv` | 同上清单的表格形态，供脚本与人工核对。 |
| `artifacts/branch-cleanup/dryrun-<timestamp>.txt` | 最近一次 DryRun 落盘输出，证明脚本可用且桶 1+2 清单与 TSV 一致。 |
| `tools/prune-remote-branches.ps1` | 默认 DryRun 的删除脚本，含授权确认、排除规则、失败汇总与日志。 |
| `artifacts/branch-cleanup/prune-<timestamp>.log` | 实际执行删除时的日志；本批未触发，不存在删除记录。 |
