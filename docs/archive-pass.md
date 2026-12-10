# A 批文档归档整理清单（2026-12-11）

- 基线：`origin/main` = `11b937f1`
- 范围：只核对并移动 `docs/`；未改 `src/`、`tests/`、`artifacts/`、`tools/`、`.github/`。不删除任何文档，只做 `git mv` 与路径引用修正；不合并同名不同主题的文档内容。
- 方法：全量盘点 `docs/` 下 60 份 Markdown（根目录 42 份、`decompile/` 10 份、既有 `archive/` 8 份含 README），按「现行 / 被取代 / 纯历史快照」三分；每份核对被谁引用、是否仍挂开放项。

## 1. 结论计数

| 桶 | 数量 | 说明 |
| --- | --- | --- |
| 本批新归档 | 0 份 | 未发现「明确被取代」或「纯历史快照」且无现行开放项的根目录文档；拿不准的一律留原处，见 §4 |
| 现行留存 | 52 份 | 含现行规则 / 台账 / 计划、仍被引用的批次证据与反编译取证基础 |
| 引用修正 | 11 处 / 5 个文件 | 指向既有归档区旧路径的现行引用，已改为 `docs/archive/...` |
| 待人工确认 | 2 份 | 无现行文档引用、取代关系不明，留原处待 owner 判定 |

## 2. 现行留存清单（root）

### 2.1 规则 / 规范 / 台账 / 计划（现行权威口径，留原处）

`docs/ui-parity-plan.md`、`docs/ui-tokens.md`、`docs/remaining-work.md`、`docs/parity-consistency-pass2.md`、`docs/p61-comment-ssh-persistence-audit.md`、`docs/branch-cleanup-audit-20261210.md`、`docs/toolchain-encoding.md`、`docs/i18n-key-audit.md`、`docs/code-layout.md`、`docs/comment-conventions.md`、`docs/datagrip-coverage.md`、`docs/replication-backlog.md`、`docs/perf-baseline.md`、`docs/ui-acceptance.md`、`docs/dev-environment.md`、`docs/i18n-plan.md`、`docs/architecture-review.md`、`docs/cleanup-log.md`、`docs/index.md`、`docs/datagrip-doc-feature-matrix.md`、`docs/datagrip-doc-deltas.md`、`docs/datagrip-ledger-gaps.md`、`docs/datagrip-window-checklist.md`、`docs/quality-audit-20261207.md`、`docs/render-band-audit.md`、`docs/cs1591-plan.md`、`docs/release-checklist.md`、`docs/credential-storage.md`、`docs/task47-acceptance-20261210.md`、`docs/pixel-review-final.md`。

### 2.2 批次证据（被现行计划 / 台账引用为实测依据，留原处）

`docs/evidence-button-splitter-bands.md`、`docs/evidence-button-minwidth.md`、`docs/evidence-button-tristate.md`、`docs/evidence-menu-submenu.md`。

- `pixel-review-final.md` §1 声明取代 `artifacts/pixel-review-38/review.md`（旧复核表在 `artifacts/`，本轮按约束不改）；四份证据文档是该对账与 `ui-parity-plan.md`、`ui-tokens.md` 引用的批次实测来源，仍属现行依据，未归档。

### 2.3 开放缺口对照与反编译取证基础（被现行台账引用，留原处）

- `docs/connect-dialog-parity-table.md`、`docs/connect-dialog-parity-implementation.md`、`docs/connect-dialog-interaction-states.md`：`remaining-work.md` §4 仍以三份为真实差距来源，含未裁决项（P3-6 等），不属已收口批次。
- `docs/datagrip-grid-actions-20261208.md`：`datagrip-doc-deltas.md`、`ui-parity-plan.md` 仍引用其动作实名与未证实项。
- `docs/parity-measure-20261209.md`：`ui-parity-plan.md` §5 引用其树缩进 / 行高对照，表内仍有「待同状态重拍」开放项。
- `docs/decompile/` 10 份（`advanced.md`、`copy-and-icons.md`、`driver-auth.md`、`footer-actions.md`、`general.md`、`icons.md`、`options.md`、`platform.md`、`schemas.md`、`ssh-ssl.md`）：`p61-comment-ssh-persistence-audit.md`、连接对话对照文档将其作为反编译取证基础。

## 3. 引用修正点（旧路径 → `docs/archive/`）

既有归档区 7 份在上一轮（2026-12-07）移入；本轮发现现行文档仍有 11 处指向旧路径，已逐个改为归档路径。

| # | 文件 | 行 | 旧引用 | 修正后 |
| --- | --- | --- | --- | --- |
| 1 | `docs/architecture-review.md` | 108 | `docs/datagrip-gap-plan.md` | `docs/archive/datagrip-gap-plan.md` |
| 2 | `docs/datagrip-coverage.md` | 61 | `docs/features.md` | `docs/archive/features.md` |
| 3 | `docs/datagrip-coverage.md` | 142 | `docs/features.md` | `docs/archive/features.md` |
| 4 | `docs/datagrip-coverage.md` | 179 | `features.md F05-238` | `docs/archive/features.md F05-238` |
| 5 | `docs/datagrip-coverage.md` | 199 | `features.md F05-254` | `docs/archive/features.md F05-254` |
| 6 | `docs/datagrip-coverage.md` | 219 | `features.md 附录B F04-1969` | `docs/archive/features.md 附录B F04-1969` |
| 7 | `docs/datagrip-coverage.md` | 220 | `features.md 附录B F04-1970` | `docs/archive/features.md 附录B F04-1970` |
| 8 | `docs/datagrip-coverage.md` | 571 | `docs/features.md` | `docs/archive/features.md` |
| 9 | `docs/datagrip-coverage.md` | 572 | `docs/features.md` | `docs/archive/features.md` |
| 10 | `docs/remaining-work.md` | 67 | `docs/datagrip-gap-plan.md` | `docs/archive/datagrip-gap-plan.md` |
| 11 | `docs/replication-backlog.md` | 5 | `docs/datagrip-gap-plan.md` | `docs/archive/datagrip-gap-plan.md` |

`docs/cleanup-log.md` 内的旧→新路径对照表是上一轮归档记录本身，按「归档记录不回改」规则保留；`DOC-INDEX.md` 归档区表路径已是 `docs/archive/...`，无需改。

## 4. 待人工确认清单（留原处，未归档）

| 文档 | 现状 | 判据 | 待确认点 |
| --- | --- | --- | --- |
| `docs/datagrip-feature-catalog.md` | 全仓无现行文档引用；2026-12-08 入库，sitemap 功能 / 页面清单（164+ 条） | 与现行 `datagrip-doc-feature-matrix.md`（11 主题 × 实现状态 254 行）、`datagrip-coverage.md`（action 台账）轴线不同；无法直接判定已被覆盖 | 该清单是否仍作为「不在范围」分类依据保留；若已被矩阵 / 台账吸收，可下一轮归档 |
| `docs/dg-config-editor-evidence.md` | 无现行内容引用；2026-12-09 反编译会话记录（外壳图标栏 / 页签 / splitter / 按钮区读到的常量） | 部分结论已进 `connect-dialog-parity-table.md`，但外壳层抽取在 `decompile/` 内无对应篇目，存在独有信息 | 外壳常量是否已全部由连接对话表承接；确认无独有信息后可归档 |

## 5. 既有归档区（上一轮移入，本轮未改动）

| 归档文档 | 原主题 | 替代文档 | 归档日期 |
| --- | --- | --- | --- |
| `docs/archive/architecture.md` | 早期架构设计（边界 / 选型 / 里程碑） | `docs/code-layout.md`、`docs/dev-environment.md`、`docs/datagrip-coverage.md` | 2026-12-07 |
| `docs/archive/features.md` | F01–F45 功能规格与验收断言总纲 | `docs/datagrip-coverage.md`、`docs/replication-backlog.md` | 2026-12-07 |
| `docs/archive/datagrip-gap-plan.md` | 旧「剩余 203 条」缺口排期 | `docs/datagrip-coverage.md`、`docs/replication-backlog.md` | 2026-12-07 |
| `docs/archive/datagrip-gap-triage.md` | A/B/C 缺口分诊（230 / 89 基数） | `docs/datagrip-coverage.md` | 2026-12-07 |
| `docs/archive/ui-handoff.md` | v1.1 / 40 屏界面交接说明 | `docs/ui-parity-plan.md` | 2026-12-07 |
| `docs/archive/ui-coverage.md` | v1.1 / 40 屏功能-屏幕覆盖矩阵 | `docs/ui-parity-plan.md` | 2026-12-07 |
| `docs/archive/ui-spec.md` | 早期原型界面规范（栅格 / 配色 / 组件 / 40 屏） | `docs/ui-tokens.md`、`docs/ui-parity-plan.md` | 2026-12-07 |

## 6. 遗留与约束

- `artifacts/` 内旧复核表、证据债台账本轮按约束未改；现行文档引用到的 artifacts 文档均已核对存在，无悬空引用。
- 待确认两份未归档，保留在 root；下一轮 owner 判定后再 `git mv` 并同步引用路径。
- 本轮未跑构建、未开窗；docs-only 改动。
