# P2-7 token 与设计值冲突裁定

> 基线 `dd07b5d`。本线把 `docs` 内自相矛盾的间距 / 行高取值逐条收敛为一个数字 + 一个依据；证据分层为「无头 Bounds 几何回读」与「真实帧栅格探测」，栅格量不到的项记 `NOT_MEASURED`，不伪造像素值。量测脚本 `tools/measure_token_conflicts.py`，机读结果 `artifacts/token-conflicts/measurements.txt`。

## §1 结论表

| 冲突项 | 旧口径（打架的两侧） | 几何回读（无头 Bounds） | 栅格实测（真实帧） | 定案值 | 依据 | 代码落点 |
| --- | --- | --- | --- | --- | --- | --- |
| BlockGap 页面级大区块间距 | 代码 `BlockGap=24`；`ui-tokens.md` 间距表原列 2/4/6/8/12/16，漏 24；`ui-parity-plan.md` 间距刻度含 24 | spacing-33 `block-24` measuredGap=24.0 | 设置页卡片间隔中位 14px（SectionGap=16 量级）；24 未被真实页面消费 | **24**（第五档预留刻度，几何锁定） | `artifacts/spacing-33/spacing33.detail.txt`；`SpacingHeadlessTests:29` 写死 24 校验 | `Tokens.cs:87` `BlockGap`；`SpacingStyles.cs:28` `BlockGapKey` / `:50` 注册 |
| ToolbarRowHeight 工具条整行高 | 代码 `ToolbarRowHeight=32`；`ui-tokens.md` 原写「30 编辑器工具条」，漏 32；`ui-parity-plan.md` 含 32 | toolbar-32 barHeight=32、chipHeight=24、上 / 下留白 4/4、中心线差 0；table.rowHeight=32 | `NOT_MEASURED`（仅 open-table-after 单帧候选 28px，背景融合、边界不可辨） | **32**（整行；内嵌控件 24，上下各留 4px） | `artifacts/toolbar-32/measure.json`；`ButtonSpecHeadlessTests:175` 绑定常量 | `Tokens.cs:59` `ToolbarRowHeight`、`:62` `ToolbarControlHeight`；`TableDocument.cs:294`、`ShellWindow.Layout.cs:276` |

## §2 逐项推导

### 2.1 BlockGap = 24

- **两侧口径**：代码 `Tokens.BlockGap=24`（`Tokens.cs:87`），经 `SpacingStyles` 注册为 `DSSpace24` 资源；`ui-parity-plan.md:76` 与 `:832` 间距刻度均写 4/8/12/16/24；`ui-tokens.md:39` 间距允许值表原列 2/4/6/8/12/16，未收录 24。
- **几何回读**：`artifacts/spacing-33/spacing33.detail.txt` 的 `block-24` 记录 `declared=24.0 measuredGap=24.0`，由自检底板两个 32px `Border` 经 Measure/Arrange 后 `second.Bounds.Top - first.Bounds.Bottom` 回读；`SpacingHeadlessTests:29` 以 `Assert.Equal(24, Tokens.BlockGap)` 写死校验该常量。
- **栅格探测**：11 帧设置页（`ui-settings/*-100.png`、`settings-full/*`）卡片间隔中位 14px，落在 SectionGap=16 量级（边界取整 ±2）；现有真实页面布局尚未消费 BlockGap=24，未观测到 24 的大区块间隔。
- **裁定**：代码常量与无头断言、Bounds 回读三者互锁，无栅格证据证明代码错；24 作为第五档「大区块」预留刻度维持。`ui-tokens.md` 间距允许值表补录 24，对齐代码刻度 4/8/12/16/24。

### 2.2 ToolbarRowHeight = 32

- **两侧口径**：代码 `Tokens.ToolbarRowHeight=32`（`Tokens.cs:59`），内嵌 `ToolbarControlHeight=24`（`:62`）；落点 `TableDocument.cs:294`（表数据页工具行，`SurfaceAlt` 底）与 `ShellWindow.Layout.cs:276`（编辑器工具行，`Background` 底）。`ui-parity-plan.md:83` 写「按钮高度 28 或 32px」；`ui-tokens.md:40` 控件高表原列 24/26/28/30，说明「30 编辑器工具条」，漏 32。
- **几何回读**：`artifacts/toolbar-32/measure.json` 记录 `shell.barTop=64 / barBottom=96 / barHeight=32`，`chipHeight=24`，`marginTop/marginBottom=4`，`centerDiff=0`；`table.rowHeight=32`。`ButtonSpecHeadlessTests:175` 以 `Assert.Equal(Tokens.ToolbarRowHeight, report.BarHeight)` 绑定常量。
- **栅格探测**：5 帧主窗 / 表数据页候选（`open-table-after`、`renderbands/main-window`、`ui-shell-final`、`zoom-125/main-window-125`、`connect-dialog-parity/main-window-1440x900`）中，仅 open-table-after 给出单帧候选 28px，工具条背景与相邻区融合、上下边界不可稳定自动判定；其余帧背景融合或落在标题 / 页签条区间，未计入样本。按证据不足口径记 `NOT_MEASURED`。
- **裁定**：32 为工具条整行高，内嵌控件 24、上下各留 4px；`ui-tokens.md` 控件高表补录 32，原「30 编辑器工具条」笔误更正为 32；`ui-parity-plan.md:83` 澄清「图标按钮 28、工具条整行 32」，避免把 32 误读成按钮高。

### 2.3 为何本轮不改代码常量

- 两个常量已与无头断言、自检 Bounds 回读互锁；现有栅格证据既未复现 24 也未复现 32，不构成「代码与实测不一致」的依据。
- 若改 `BlockGap` 值，`SpacingHeadlessTests:29` 的写死 24 校验会随之失败；改 `ToolbarRowHeight` 虽为常量绑定，但同样缺栅格支撑。
- 故本轮只对齐文档口径，不动 `Tokens` 常量与既有无头断言。

## §3 未解冲突与补帧需求

- **工具条整行高 32 缺栅格复现**：现有真实帧工具条背景与相邻区融合，承载条上下边界不可辨。需补 96dpi 1:1、工具条上下边界清晰的主窗 / 表数据页整帧与 4× 裁片，便于逐边量 `barTop` / `barBottom`；补帧前 32 以几何回读 + 无头断言为准。
- **块间距 24 未被真实页面消费**：设置卡片间隔实测为 SectionGap=16 量级，24 目前是第五档预留刻度。若 24 用于某个大区块布局，需补该状态整帧；在补帧前不按 24 反推现有页面间距。
- **允许值表遗留核对项**：`ui-tokens.md` 间距 / 控件高表中 2 / 6 / 26 未在 `Tokens` 常量中找到对应值，本轮不删，留待后续批次与主题默认值一并核对。
