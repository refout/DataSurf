# Parity 文档与实测结论一致性核查（第二波，2026-12-11）

- 基线：`origin/main` = `bb2ab150`
- 范围：只核对并回改 `docs/`；未改 `src/`、`tests/`、`artifacts/`。
- 方法：全仓 Grep 旧结论（`14px` / `15px`、`最小宽 72`、`待采集` / `未采集`、`Bytes` / `字节级一致`、分割条浮层阴影、缩放档位），逐条对照代码行号与 `artifacts/*/measurements.txt` 现状，判定「已过时 → 回改」「仍成立 → 保留」「不确定 → 标注待确认」。

## 1. 结论计数

- **回改：5 处**（涉及 4 个判定项，分布在 3 份现行文档）。
- **保留 / 待确认：2 类**（DataGrip 侧实测待采集行；`artifacts/` 台账待另线回填）。
- **未改结论：1 项**（缩放 90 档）——代码正在另一 PR 调整，本文只留「待该 PR 合入后回改」标记，不自造结论。

## 2. 逐条判定

| # | 旧表述（位置） | 现状依据（代码 / 实测） | 处理 |
| --- | --- | --- | --- |
| 1 | 图标仍记 14/15 站点：`ui-tokens.md` 差异表「树节点图标 15」；`remaining-work.md` P2-7 前提「图标 14/15（非 16）」 | `Tokens.cs:27` `IconSize = 16`；`SchemaTree.Nodes.cs:877` `Icons.View(icon, UiScale.Apply(Tokens.IconSize, ZoomPercent), …)`；#228（`78e0b80`）已把 Schemas 页三处 14px 图标统一到 `Tokens.IconSize`。`ui-parity-plan.md` §5.2 行 275、§5.3 行 291、§6.8 行 691 / 709 / 726 / 760 / 764 复核均已是「统一 16px、无 14/15 站点」口径，一致 | **回改**：`ui-tokens.md:108` 树节点图标基值改为 16、状态记已对齐 16×16；`remaining-work.md:57` P2-7 删去过时的图标 14/15 从句，图标移出本项冲突，保留间距 / 高度未裁决项 |
| 2 | 按钮最小宽记为现状 72：`ui-parity-plan.md` §9.3 行 830「底部按钮高 / 最小宽 28 / 72」；`ui-tokens.md` 设计值行 72 易被读作我方已强制 | `ButtonStyles.cs:44-52` 文本按钮样式 setter 仅挂 `MinHeightProperty`、`PaddingProperty`、`ForegroundProperty`，**未挂 `MinWidthProperty`**；`artifacts/evidence-buttons/measurements.txt` §1 实测文本按钮 45×28、实例回读 `MinWidth=0.0`，72 仅 `Tokens.ButtonMinWidth` 常量 / 设计口径。覆写路径另设：连接弹窗 / 向导按钮 MinWidth 88 / 96，筛选浮层自定义按钮 88（`ResultGridView.Filter.cs:433`） | **回改**：§9.3 行 830 改为事实口径（高 28 已复核；最小宽 72 未被样式链强制，实测 45px，覆写 / 自定义按钮另设 88/96）；`ui-tokens.md:72` 补注我方样式链未强制 72、实测 45px，并指向 `evidence-button-splitter-bands.md` §1 |
| 3 | 浮层阴影外延带仍记未采集：`artifacts/pixel-review-38/review.md` #15、`artifacts/evidence-debt-41/debt.md` A3 / A7 | `artifacts/evidence-buttons/measurements.txt` §3 已实测外投影外延 **上 0 / 左 5 / 右 5 / 下 9**（深色底，主体外阴影像素 4668，最大通道差 8）；`docs/evidence-button-splitter-bands.md` §3 已登记该实测值与差异 | **保留并标注**：现行 `docs/` 内无独立「待采集」阴影带行，无需回改；`artifacts/` 台账按本次约束不改，#15 / A3 / A7 的阴影带记录与 §3 实测并存，待另线回填 |
| 4 | 缩放档位：文档档位矩阵记 100 / 125 / 150 / 200；90 档口径待产品侧确认 | `UiScale.cs:15` `MinPercent = 100`、`:24` `Levels = [100, 125, 150, 200]`、`:27` `Clamp` 夹到 100–200；`artifacts/zoom-34/measurements.txt` 实证 `zoom-90` 与 `zoom-100` 帧字节数 / 树行中心间距一致，90 被钳到 100。补 90 档的代码在另一 PR 进行中 | **不改结论，留待回改标记**：`ui-parity-plan.md` §9.4 末尾加注——当前 Levels 与钳制现状如此，待该代码 PR 合入后按新 Levels 回填档位矩阵与 §4.1「四档」表述；口径冲突见 `evidence-debt-41/debt.md` C1 |
| 5 | `Bytes` / `字节级一致` 类旧结论 | 现行文档无 parity 逐字节一致结论；`task47-acceptance-20261210.md` 的「字节数 / SHA256 一致」是独立截图归档验收记录，与本批口径无关 | **保留**，不改 |
| 6 | §5.3 弹窗 / 设置页测点、§5.7 卡点表的 DataGrip 实测列「待采集 / 待复测」 | 本环境未安装 DataGrip 桌面、子代理无输入注入通道（§5.1 受限说明），DG 侧物理像素仍未采；DataSurf 现状引自 §6.8 代码基线 | **保留**：属仍成立的缺口，不把未采集项写成已确定；后续补 DG 实拍后再回填 |
| 7 | `ui-tokens.md:90` SVG 少见画布「12 / 13 / 14 / 19 …」 | 这是 jar 内 SVG 画布尺寸扫描直方图（设计值），不是我方图标站点尺寸 | **保留**，不改 |

## 3. 本次改动文件

| 文件 | 改动 |
| --- | --- |
| `docs/ui-tokens.md` | 2 行：树节点图标基值 15 → 16 并记已对齐；按钮设计值行补注我方未强制 72 |
| `docs/remaining-work.md` | 1 行：P2-7 删去过时的图标 14/15 冲突从句，图标移出本项 |
| `docs/ui-parity-plan.md` | 2 行：§9.3 按钮最小宽现状改为事实口径；§9.4 末加缩放 90 档待回改标记 |
| `docs/parity-consistency-pass2.md` | 本核查记录 |

## 4. 待确认 / 遗留

- `artifacts/pixel-review-38/review.md` #15、`artifacts/evidence-debt-41/debt.md` A3 / A7 仍记浮层阴影带未采集，已被 `artifacts/evidence-buttons/measurements.txt` §3 实测覆盖；`artifacts/` 按约束未改，待另线回填台账状态。
- 缩放 90 档代码 PR 合入后，需回改：`ui-parity-plan.md` §9.4 档位矩阵、§4.1「四档」表述，以及 `evidence-debt-41/debt.md` C1 的状态。
- 本轮未重跑构建 / 无头测试：本 PR 无代码改动，仅文档与口径核查。
