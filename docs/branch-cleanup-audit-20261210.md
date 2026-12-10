# A 批远端历史分支清理前置审计（2026-12-10）

- 审计时间：2026-12-10（本地会话，UTC+8）
- 基线：`origin/main` = `78e0b806e9eccfb3fb223d2087fddab97d6ed63a`
- 取证方式：`git ls-remote --heads origin` 取全量远端头；`gh pr list --state all -L 500` 取 PR 状态、合并时间与 mergeCommit；`gh api repos/refout/DataSurf/branches/<b>` 取待人工判分支的末次提交元数据。
- **性质：只读前置审计。本审计不删除任何远端分支、不 push 删除命令；执行删除须另行授权。**

## 1. 结论概览

| 分桶 | 数量 | 判定口径 |
| --- | --- | --- |
| 可删（MERGED 候选） | 212 | 对应 PR 状态为 MERGED，且已登记 mergeCommit；执行删除前仍需在 PR 页逐条复核无遗留提交 |
| 保留 | 0 | 快照内无 OPEN PR，也无带未关闭 PR 的分支 |
| 待人工判 | 5 | 4 条 CLOSED 未合并 PR + 1 条无对应 PR 的历史分支；见第 4 节 |
| 排除基线 | 1 | 受保护主干 `main`，不参与任何删除分桶 |
| **远端头总数** | **218** | 可删 212 + 待人工判 5 = 217，另加 `main` 1 条 |

## 2. 前缀分组计数

| 前缀 | 可删（MERGED） | CLOSED | 无 PR | 小计 |
| --- | --- | --- | --- | --- |
| `chore` | 3 | 0 | 0 | 3 |
| `docs` | 40 | 1 | 0 | 41 |
| `feat` | 61 | 0 | 0 | 61 |
| `fix` | 39 | 2 | 0 | 41 |
| `perf` | 1 | 0 | 0 | 1 |
| `qg` | 7 | 0 | 0 | 7 |
| `refactor` | 10 | 1 | 0 | 11 |
| `test` | 6 | 0 | 0 | 6 |
| `try` | 1 | 0 | 0 | 1 |
| `wt` | 44 | 0 | 1 | 45 |
| `other` | 0 | 0 | 1 | 1 |

## 3. 可删清单（MERGED 候选，共 212 条）

> 仓库采用 squash 合并：PR 合并后，原分支提交不会成为 `origin/main` 的祖先，因此 `git branch --merged` / ahead 计数不能单独判定已合并。下表以 GitHub **PR 状态 = MERGED** 与登记的 **mergeCommit** 为准；`ahead` 列为该分支相对 `origin/main` 的未入祖提交数，squash 场景下 `ahead > 0` 属预期，不代表有未合并改动。
> 执行删除前，建议逐条打开 PR 页复核：分支头无合并后新推送、无未关闭评论或阻塞项。

### `chore/*`（3 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `chore/icon30-tail` | #228 | `78e0b806e9` | 1 |
| `chore/main-window-shot-20261208` | #149 | `658abddc32` | 1 |
| `chore/regression-chain-20261209` | #177 | `8424a3be00` | 2 |

### `docs/*`（40 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `docs/backfill-d24-d25-113-115` | #116 | `ad12d5d5e3` | 1 |
| `docs/capture-20261208-checkpoint` | #127 | `324669b4ac` | 1 |
| `docs/cleanup-archive` | #67 | `ca395f5212` | 2 |
| `docs/cs1591-connections-20261208` | #131 | `099d4ba821` | 1 |
| `docs/cs1591-core-phase2` | #95 | `033fe1f5ba` | 1 |
| `docs/cs1591-phased-plan` | #91 | `793c80d78b` | 1 |
| `docs/cs1591-tunneling-20261208` | #130 | `db9dbd5ef0` | 1 |
| `docs/d19d20-landed` | #104 | `7b945e245b` | 1 |
| `docs/d21d22d24-landed` | #109 | `c26d393263` | 1 |
| `docs/d23-landed` | #110 | `7ea76cf0a7` | 1 |
| `docs/d25-landed` | #111 | `1e7b9ddc57` | 1 |
| `docs/datagrip-deltas-r2` | #99 | `2b4d4097a5` | 1 |
| `docs/datagrip-feature-matrix` | #65 | `23a63a88dc` | 1 |
| `docs/datagrip-feature-matrix-r2` | #79 | `3f02469639` | 1 |
| `docs/datagrip-matrix-r3` | #97 | `628e0b18b9` | 1 |
| `docs/decompile-remaining-20261208` | #143 | `2cf6b5b833` | 1 |
| `docs/decompile-schemas-icons-20261208` | #142 | `72ebe3ee16` | 1 |
| `docs/dg-config-editor-evidence-20261208` | #137 | `1ca53168f7` | 1 |
| `docs/dg-copy-icons-evidence` | #150 | `37a76ebdc4` | 1 |
| `docs/dg-deltas-backlog` | #100 | `a99d9c5f58` | 1 |
| `docs/dg-parity-evidence-round2` | #141 | `00c7850c8e` | 1 |
| `docs/dg-platform-evidence-round2` | #151 | `8d09ed783b` | 1 |
| `docs/dg-settings-facts` | #103 | `5dd5e66691` | 1 |
| `docs/dialog-interaction-audit-20261209` | #169 | `74278d38bd` | 2 |
| `docs/dialog-zoom-audit-20261209` | #174 | `3354446ab9` | 1 |
| `docs/evidence-34-38-41-42` | #219 | `7356d06a36` | 1 |
| `docs/evidence-batch-d` | #196 | `8339c3eb8b` | 2 |
| `docs/index-sync` | #89 | `ec836d18a7` | 1 |
| `docs/keymap-resource-audit` | #122 | `9d9098ff5a` | 1 |
| `docs/paging-actions-ledger-20261208` | #129 | `1d691072b4` | 1 |
| `docs/parity-2026-findings` | #61 | `7fc7a355d5` | 1 |
| `docs/parity-5-6-backfill` | #188 | `18716fd1b5` | 1 |
| `docs/parity-5-6-menu-columns` | #192 | `c0978d750a` | 1 |
| `docs/quality-audit` | #78 | `5d7ea1692d` | 1 |
| `docs/remaining-work-20261209` | #178 | `72336f2a79` | 1 |
| `docs/render-band-audit-20261209` | #176 | `ed661788c3` | 1 |
| `docs/support-scope-20261208` | #136 | `453dd3ac3e` | 1 |
| `docs/task47-acceptance-20261210` | #204 | `29a0b610c0` | 1 |
| `docs/ui-design-tokens-20261208` | #126 | `54cdb428b1` | 1 |
| `docs/windows-signing-na-decisions` | #112 | `4811207de7` | 1 |

### `feat/*`（61 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `feat/69-smoke2-redis` | #197 | `e34c234983` | 3 |
| `feat/c27-menu-states` | #209 | `d103d662e3` | 1 |
| `feat/c28-cursor-fold` | #211 | `b49d290290` | 1 |
| `feat/c29-button-spec` | #212 | `82856ccc45` | 1 |
| `feat/c30-icon-size` | #214 | `f671d7cc07` | 2 |
| `feat/c31-tab-spec` | #216 | `8a1241a0e8` | 1 |
| `feat/c32-splitter` | #217 | `1ab11c16c2` | 1 |
| `feat/c33-spacing` | #222 | `92a517fc42` | 1 |
| `feat/col-manage` | #113 | `b662f36730` | 1 |
| `feat/completion-no-preselect` | #58 | `a91e320fcb` | 1 |
| `feat/connect-dialog-advanced-20261208` | #156 | `2bb1986b36` | 1 |
| `feat/connect-dialog-layout-fix-20261208` | #146 | `20d8867597` | 2 |
| `feat/connect-dialog-ssh-ssl-20261208` | #154 | `16a184963b` | 3 |
| `feat/connect-dialog-structure-20261208` | #140 | `2400f36507` | 1 |
| `feat/connection-metadata-20261209` | #167 | `640ccb974b` | 1 |
| `feat/d21-d22-sort-filter-history` | #106 | `fddac5555f` | 1 |
| `feat/d21-local-search-completion-20261209` | #171 | `4d03d9f02b` | 1 |
| `feat/d23-paging-position-presets` | #107 | `361fb8da7b` | 2 |
| `feat/d24-bool-dot-keys` | #105 | `986d0f6245` | 1 |
| `feat/d25-data-editor-settings` | #108 | `a7141e2293` | 2 |
| `feat/d27-display-type-filter-20261209` | #172 | `54bd7ec879` | 1 |
| `feat/editable-db-driver-label-20261208` | #153 | `cb51b1505a` | 1 |
| `feat/filter-history-popup` | #118 | `6bf6aeec54` | 1 |
| `feat/fluenticons-unify-20261209` | #166 | `702bdf7125` | 1 |
| `feat/generated-columns` | #115 | `50576ca589` | 1 |
| `feat/grid-action-realnames` | #125 | `05b96e0f0f` | 1 |
| `feat/grid-sort-indicator-hotzone` | #102 | `399b8f11aa` | 1 |
| `feat/headermenu-capture-20261208` | #120 | `02e9031b72` | 1 |
| `feat/i18n-grid-2026` | #82 | `f1228bc6a1` | 1 |
| `feat/i18n-grid-batch2` | #94 | `2057f390e3` | 1 |
| `feat/ide-zoom-scale` | #124 | `b073089d5b` | 1 |
| `feat/jdbc-url-expand-button-20261208` | #157 | `303495d8a2` | 1 |
| `feat/options-page-parity-20261208` | #152 | `c76c0717f4` | 1 |
| `feat/options-persistence-20261208` | #161 | `2f83b76897` | 1 |
| `feat/p41-appearance` | #199 | `ba5e09fdd7` | 1 |
| `feat/p41-database` | #223 | `667b66f34c` | 1 |
| `feat/p41-data-editor` | #213 | `ce373f1a6f` | 1 |
| `feat/p41-diagnostics` | #208 | `0741ec38de` | 1 |
| `feat/p41-editor` | #201 | `560fd91d61` | 2 |
| `feat/p41-editor-extras` | #221 | `696d7ec3e8` | 1 |
| `feat/p41-keymap` | #205 | `47bb4cf765` | 1 |
| `feat/p41-reset-defaults` | #225 | `5d78d10710` | 1 |
| `feat/p41-sql-execution` | #210 | `485f2329eb` | 1 |
| `feat/p42-advanced` | #218 | `52a67aa9a0` | 2 |
| `feat/p42-general` | #195 | `4dca8493d6` | 1 |
| `feat/p42-general-fields` | #220 | `583d814be5` | 1 |
| `feat/p42-options` | #198 | `05972ce056` | 2 |
| `feat/p42-options-fields` | #226 | `c33d316574` | 1 |
| `feat/p42-reorder-driverinfo` | #227 | `afcdc0208e` | 1 |
| `feat/p42-schemas` | #215 | `3200823312` | 2 |
| `feat/p42-ssh-ssl` | #200 | `8221ef280d` | 2 |
| `feat/p42-sshssl-fields` | #224 | `57718116a2` | 1 |
| `feat/row-count-pill` | #123 | `dbbc46bc83` | 1 |
| `feat/schemas-page-capture-20261208` | #134 | `87a76b0ec4` | 1 |
| `feat/secret-store-20261209` | #164 | `26d4361139` | 1 |
| `feat/settings-capture-20261208` | #121 | `6414895fe9` | 1 |
| `feat/sort-level-numbers` | #119 | `82e6855607` | 1 |
| `feat/time-format-z-offset` | #117 | `d8a435bbd7` | 1 |
| `feat/timetz-zone-display` | #114 | `93d7399304` | 1 |
| `feat/tree-schema-filter-20261209` | #168 | `6dd2c711d3` | 1 |
| `feat/ui-scale-125` | #189 | `5812afcaed` | 1 |

### `fix/*`（39 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `fix/26-tree-selection-states` | #207 | `5ace3857a2` | 1 |
| `fix/67-sqlserver-column-ordinals` | #194 | `5be9f18832` | 1 |
| `fix/68-smoke2-dialog-shot` | #193 | `2e5115c0e6` | 1 |
| `fix/audit-q01-q02-q03` | #88 | `04527bd3fd` | 1 |
| `fix/cell-edit-overlay-20261208` | #158 | `0003c358d2` | 1 |
| `fix/completion-highlight-first` | #63 | `c4f010da08` | 1 |
| `fix/connect-dialog-ssh-ssl-proxy-group-20261208` | #159 | `fcbeebed59` | 1 |
| `fix/datasource-entry-noconnect-20261209` | #185 | `92dc6f8c17` | 1 |
| `fix/dialog-states-and-options-layout-20261209` | #175 | `0ec1d5b3c2` | 1 |
| `fix/ds-conn-ui-text` | #64 | `004c7477d6` | 1 |
| `fix/filter-bar-completion-20261208` | #155 | `8dd82c02e9` | 1 |
| `fix/header-glyph-vector-icons-20261208` | #135 | `81e77a371a` | 2 |
| `fix/header-icon-ink-20261209` | #187 | `ef59f2bc0e` | 1 |
| `fix/header-menu-parity` | #62 | `e6c590aef5` | 1 |
| `fix/menu-icon-hotkey-column` | #190 | `2410a5dc9d` | 2 |
| `fix/mssql-rowversion-readonly` | #86 | `e6c317717a` | 2 |
| `fix/newds-badge-and-connect-20261209` | #183 | `a147ff59c0` | 1 |
| `fix/p1-logic-20261209` | #179 | `752179a573` | 1 |
| `fix/p1-visual-20261209` | #180 | `a445ce8eb2` | 2 |
| `fix/paging-dock-legacy-position` | #148 | `3ddf66abd8` | 2 |
| `fix/parity-editor-gutter` | #101 | `c790151143` | 1 |
| `fix/pg-char-text-projection-20261208` | #132 | `6de307df89` | 1 |
| `fix/result-area-no-bottom-band-20261208` | #133 | `da3f186eba` | 1 |
| `fix/result-band-rework-20261208` | #139 | `274b5ca9d2` | 1 |
| `fix/result-paging-cluster-right-20261208` | #145 | `d2775db623` | 1 |
| `fix/secret-store-linux-tests-20261209` | #173 | `1250a0f27b` | 1 |
| `fix/session-gate-dispose-20261209` | #163 | `43ed58582a` | 1 |
| `fix/sort-toggle` | #60 | `4c0fabaf80` | 1 |
| `fix/ssh-config-editor-entity-20261209` | #170 | `d621834827` | 4 |
| `fix/ssh-ssl-page-per-reference-20261209` | #165 | `0831159c37` | 1 |
| `fix/ssh-template-null-20261209` | #181 | `ac72aab9f8` | 2 |
| `fix/test-headless-parallelism` | #202 | `ad3c651983` | 1 |
| `fix/toolbar-row-32-20261209` | #186 | `8d0a45c0cd` | 1 |
| `fix/toolchain-pwsh-bootstrap` | #206 | `bf3d2a0e28` | 1 |
| `fix/tree-arrow-icon-gap` | #191 | `532c2b04ed` | 1 |
| `fix/tree-dblclick-open-20261208` | #138 | `e87e43e6ea` | 1 |
| `fix/tree-indent-18px-20261209` | #184 | `3de277cd74` | 1 |
| `fix/tree-indent-20261209` | #182 | `3930f6a59a` | 3 |
| `fix/tree-row-highlight-full-bleed-20261208` | #144 | `d27d55b878` | 1 |

### `perf/*`（1 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `perf/grid-2026-baseline` | #59 | `1090f1945b` | 1 |

### `qg/*`（7 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `qg/quality-gates-docs-ci` | #74 | `aa67e17bfc` | 1 |
| `qg/scan-changelog` | #68 | `be2410055f` | 1 |
| `qg/scan-comment-banned` | #70 | `a6cc33d135` | 1 |
| `qg/scan-empty-catch` | #73 | `dd482dd70c` | 1 |
| `qg/scan-size-limits` | #72 | `49f265a990` | 2 |
| `qg/scan-ui-hardcoded-zh` | #71 | `af22a7864f` | 1 |
| `qg/verify-comment-only-diff` | #69 | `a2d6a55afb` | 1 |

### `refactor/*`（10 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `refactor/comments-core-humanizer` | #85 | `c13baee491` | 2 |
| `refactor/comments-desktop-batch1` | #92 | `91fa6bd3f7` | 2 |
| `refactor/comments-providers` | #96 | `a2a4162611` | 3 |
| `refactor/move-selfcheck-assets-rest` | #84 | `2caed5bb7f` | 1 |
| `refactor/move-smoke2-to-selfchecks` | #75 | `eb35d0467e` | 1 |
| `refactor/settings-n1-move-types` | #81 | `c1cb297957` | 1 |
| `refactor/settings-n2-2-appearance` | #98 | `b127f18670` | 1 |
| `refactor/settings-n2-page-samples` | #93 | `d18db9c696` | 1 |
| `refactor/test-hooks-shell` | #76 | `61c2e25033` | 3 |
| `refactor/ui-snapshot-sink` | #83 | `af7f138533` | 1 |

### `test/*`（6 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `test/arch-host-crash` | #87 | `51541b4603` | 1 |
| `test/core-edge-ui-evidence` | #80 | `cf80ca0624` | 1 |
| `test/grid-header-rules` | #57 | `20b928880e` | 1 |
| `test/parity-interaction-evidence` | #90 | `852b98aded` | 1 |
| `test/selfcheck-arch-gate` | #77 | `a63e740a65` | 1 |
| `test/ssh-tunnel-e2e-20261209` | #162 | `46544d4291` | 1 |

### `try/*`（1 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `try/fluentavalonia` | #1 | `21fd6e6563` | 0 |

### `wt/*`（44 条）

| 分支 | PR | merge commit | ahead |
| --- | --- | --- | --- |
| `wt/arc0` | #21 | `33bbe1f857` | 0 |
| `wt/arc1` | #30 | `0877f4a49b` | 1 |
| `wt/arc2` | #33 | `46d3efbed5` | 1 |
| `wt/arc3` | #37 | `b9a792b8cf` | 2 |
| `wt/arc4` | #44 | `6cbfa8da2d` | 1 |
| `wt/console-adv` | #25 | `e700caf8f4` | 1 |
| `wt/console-finish` | #41 | `4d3ac75d0e` | 1 |
| `wt/core-edge` | #47 | `8233ebe45a` | 1 |
| `wt/dataedit-adv` | #38 | `b1f33c1361` | 1 |
| `wt/dsrc-sec` | #31 | `cc767e6268` | 2 |
| `wt/edit-adv` | #34 | `45eb1de50e` | 1 |
| `wt/gridperf` | #35 | `976689fdf3` | 1 |
| `wt/i18n2` | #26 | `baea2aba0e` | 1 |
| `wt/i18n3` | #32 | `4213273628` | 1 |
| `wt/keymap-help` | #36 | `2c82833b5d` | 1 |
| `wt/p3-b1` | #6 | `86ad7b5f62` | 0 |
| `wt/p3-b13` | #22 | `8168a51ec5` | 0 |
| `wt/p3-b2` | #8 | `192e9074d6` | 0 |
| `wt/p3-b3` | #4 | `4fcd77b1e7` | 0 |
| `wt/p3-b4` | #5 | `1fdb06e57e` | 0 |
| `wt/p3-b5` | #7 | `4b1809c36a` | 0 |
| `wt/p3-b5b` | #18 | `92ccb39a19` | 0 |
| `wt/p3-b6` | #10 | `51a47c478b` | 0 |
| `wt/p3-b7` | #15 | `6690e00b22` | 0 |
| `wt/p3-b8` | #11 | `81a75a67ad` | 0 |
| `wt/p3-b9` | #13 | `ab4cc585fb` | 0 |
| `wt/p3-gridfix` | #23 | `7df36cb039` | 0 |
| `wt/p3-ledger1` | #9 | `2622a0bebf` | 0 |
| `wt/p3-ledger2` | #12 | `1dd41c1b36` | 0 |
| `wt/p3-mem` | #24 | `f1e209350f` | 1 |
| `wt/p3-plan` | #3 | `1b394323a2` | 0 |
| `wt/p3-smoke` | #19 | `a74d9ea985` | 0 |
| `wt/p4-dialog` | #27 | `0e5a61995b` | 1 |
| `wt/p4-i18n` | #17 | `9397161c25` | 0 |
| `wt/p4-map` | #16 | `af141aa509` | 0 |
| `wt/p4-plan` | #14 | `c7440c617c` | 0 |
| `wt/p4-settings1` | #20 | `d4f2108a2d` | 0 |
| `wt/parity` | #45 | `79af587cb9` | 1 |
| `wt/perf` | #29 | `0766f8378b` | 1 |
| `wt/selfcheck` | #56 | `24e03ec53a` | 1 |
| `wt/settings-full` | #39 | `b2630d8dfa` | 1 |
| `wt/smoke2` | #46 | `dbb609625f` | 3 |
| `wt/struct-tools` | #28 | `ef61337861` | 1 |
| `wt/theme-edit` | #43 | `6e54fcfd98` | 2 |

## 4. 待人工判清单（共 5 条）

| 分支 | PR | 末次提交 SHA | 作者 | 末次提交时间（UTC） | 判定理由 |
| --- | --- | --- | --- | --- | --- |
| `wt/p2grid2` | none | `e865bd59a4` | refout | 2026-12-06T10:56:41Z | no-PR (historical branch) |
| `fix/headless-static-state-indent` | #203 CLOSED | `c2a40811f3` | refout | 2026-12-10T03:40:39Z | CLOSED-not-merged (mergedAt empty, no mergeCommit) |
| `fix/ssh-config-dropdown-transitional-20261208` | #160 CLOSED | `580571028d` | refout | 2026-12-08T15:59:54Z | CLOSED-not-merged (mergedAt empty, no mergeCommit) |
| `docs/dg-platform-evidence` | #147 CLOSED | `b16cbbfffa` | refout | 2026-12-08T13:02:12Z | CLOSED-not-merged (mergedAt empty, no mergeCommit) |
| `refactor/test-hooks` | #66 CLOSED | `a13944788a` | refout | 2026-12-07T12:16:47Z | CLOSED-not-merged (mergedAt empty, no mergeCommit) |

判定理由补充：

- `#203` `#160` `#147` `#66` 四个 PR 均为 CLOSED 且未合并（`mergedAt` 为空、无 mergeCommit），改动未入 main；删除前需确认是丢弃还是重新提交。
- `wt/p2grid2` 无对应 PR，属历史分支，需人工判断是否仍有保留价值。

## 5. 排除项

- `main`：受保护主干，基线分支，不参与删除分桶，任何清理动作均不得触碰。

## 6. 批量删除推荐命令（仅登记，本 PR 未执行）

> 下列命令仅作为授权后的操作参考；**本次审计未运行、未推送任何删除**。执行前须：① 另行授权；② 从第 3 节清单逐条复核 PR 状态；③ 确认无人仍在对应工作树推进。

```powershell
# 1. 把第 3 节复核通过的分支名写入一个文件（每行一条），例如 delete-branches.txt
# 2. 逐条删除（先小批量，确认无回退再继续）：
# Get-Content delete-branches.txt | ForEach-Object { git push origin --delete $_ }

# 也可先在 GitHub 页面按 PR 状态批量关闭/清理；删除远端分支不影响本地分支与工作树。
```

## 7. 判定规则（三分桶）

1. **可删**：PR `state = MERGED`，`mergedAt` 非空，且登记表内有 mergeCommit。squash 合并后祖先不指向 main 属预期，不得仅凭 `--merged` 判定。
2. **保留**：PR `state = OPEN`，或存在未关闭 PR，或分支上有明确不在 main 的在途提交。本快照中无此类分支。
3. **待人工判**：无对应 PR 的历史分支，或 PR 已 CLOSED 但未合并（改动未入 main）；保留末次提交日期、作者与 SHA 供人工复核。

## 8. 复核取证命令（只读）

```powershell
# 全量远端头
git ls-remote --heads origin

# 全量 PR 状态（gh pr list 无 --paginate，用 -L 提高上限）
gh pr list --state all -L 500 --json number,state,headRefName,mergedAt,mergeCommit,title

# 单分支末次提交元数据
gh api repos/refout/DataSurf/branches/<branch>
```

## 9. 已知限制

- 本审计基于 2026-12-10 的远端快照；快照之后新推送的提交、新开闭的 PR 需重新取证。
- squash 提交树与分支 tip 树在「合并 main 后再同步」的分支上可能不一致，未以树相等作为删除闸门；删除闸门以 GitHub MERGED 状态为准。
- 文档只登记结论与命令，未执行任何远端写操作。
