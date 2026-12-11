# P2-3 九条交互态无头断言补强

## 1. 背景

对应 backlog 条目 P2-3 / `ui-parity-plan.md` §5.4：`docs/datagrip-window-checklist.md` §四列出的九条 W-PAR 交互态，此前代码接线多已修，但停在「代码看着对、没断言」的状态。本批逐条判定能否无头断言：可回读行为 / 状态 / 画刷 / 几何的写进 `tests/` 工程并真读 `Assert.Equal` / `ReferenceEquals` 具体值；只能读实际墨色或依赖真实指针、系统装饰的，不硬凑，在第 4 节写明卡点与后续取证路径。

九条编号以 `docs/datagrip-window-checklist.md` §四（W-PAR-5/7/8/14/15/19/21/31/32）为准；与 `docs/connect-dialog-interaction-states.md` 的 27 条对话框交互态是两套编号，不混用。

## 2. 既有覆盖（本批之前已存在的无头断言）

下列状态在本批之前已有断言，本批不重复铺，仅在其基础上补缺口：

- 图标按钮悬停 / 按下 / 禁用画刷：`ButtonSpecHeadlessTests.IconHover_AppliesRowHoverBackground`、`IconPressed_AppliesRowSelectedUnfocusedBackground`、`IconDisabled_MutedForeground`；菜单态见 `MenuStatesHeadlessTests`。
- 树三态画刷：`TreeRowStatesHeadlessTests.FocusedSelected_UsesRowSelectedBrush`（`#214283`）、`UnfocusedSelected_UsesRowSelectedUnfocusedBrush`（`#26303D`）、`Hover_UsesRowHoverBrush_AndThreeStatesAreDistinct`（`#232528`）。
- 页签关闭钮热区与图标：`TabSpecHeadlessTests.TabRowHeight_Is28_CloseHotAreaAtLeast16_Icon12Centered`；溢出下拉条目数与项高：`Overflow_HiddenTabsListedInFlyout_ItemHeight24`。
- 折叠标记槽位与三态画刷：`EditorCaretFoldHeadlessTests.FoldMarker_IsCenteredInFixedSlot_WithHitBounds`；光标色两套主题：`DarkTheme_CaretAndFoldMarkersMapToPalette`、`LightTheme_CaretAndFoldMarkersMapToPalette`。
- 分割条常态 / 悬停与热区：`SplitterStylesHeadlessTests.DetachedResultSplitter_HotZoneHeight4_NormalBorderBrush`、`DetachedSplitter_PointerOver_AppliesRowHoverBrush`、`ShellWindow_ResultSplitter_HotZone4_NormalBorder`。

## 3. 本批新增断言（8 条 Fact）

| # | 断言名 | 断言值 / 回读口径 |
| --- | --- | --- |
| W-PAR-5 | `ButtonSpecHeadlessTests.IconButtonNormal_TransparentBackground_TextForeground` | 常态图标按钮 `Background` 为 `Brushes.Transparent`；`Foreground` 为 `Palette.Text`（`ReferenceEquals` 实例比对）。 |
| W-PAR-5 | `ButtonSpecHeadlessTests.IconHover_AndPressed_BackgroundsAreDistinct` | 悬停底色 `Palette.RowHover`、按下底色 `Palette.RowSelectedUnfocused`，两画刷实例 `NotEqual`，可区分。 |
| W-PAR-8 | `TreeRowStatesHeadlessTests.SelectionModel_SelectingRow_SetsSelectedItemAndIsSelected` | 选中行回写 `TreeView.SelectedItem` 且 `IsSelected == true`；聚焦选中行底色 `#214283`。 |
| W-PAR-8 | `TreeRowStatesHeadlessTests.SelectedRow_KeepsSelectedBrush_WhenHoveringOtherRow` | 悬停另一行时，选中行仍取 `#214283`，被悬停行取 `#232528`，两色 `NotEqual`（选中态优先于悬停）。 |
| W-PAR-14 | `TabSpecHeadlessTests.CloseHotArea_MeetsHotSize_IconCenteredWithinHotArea` | 关闭钮宽 / 高 ≥ `Tokens.TabCloseHotSize`（16）；关闭图标在热区内水平、垂直居中（中心偏移 ≤0.5）。 |
| W-PAR-15 | `TabSpecHeadlessTests.OverflowFlyout_HeadersFollowHiddenOrder` | 溢出下拉条目数 == `HiddenCount`；下拉标题序列与隐藏页签在条带内的顺序一致（`Assert.Equal` 序列比对）。 |
| W-PAR-31 | `SplitterStylesHeadlessTests.NormalBorder_AndHoverRowHover_AreDistinctBrushes` | 常态底色 `Palette.Border`、悬停底色 `Palette.RowHover`，两画刷实例 `NotEqual`。 |
| W-PAR-21 | `EditorCaretFoldHeadlessTests.CaretBrush_IsPaletteAccent_AndDiffersBodyCode` | `CaretBrush` 与 `Palette.Accent` 同一实例；光标色 hex 不等于正文 `Palette.Code` hex。 |

测试钩子：`ShellWindow.TestHooks.cs` 新增只读内部访问器 `CaretBrushForTest`，回读 `_editor.TextArea.Caret.CaretBrush`，不替产品改状态。

## 4. 九条逐条结论与卡点

| W-PAR | 核对项 | 无头结论 | 卡点 / 后续取证路径 |
| --- | --- | --- | --- |
| W-PAR-5 | 图标五态（普通 / 悬停 / 按下 / 选中 / 禁用）可区分 | 常态、悬停、按下、禁用四态已有接线与断言；本批补常态透明底、悬停 / 按下底色可区分。「选中」态：本外壳纯图标按钮没有 checkable / selected 状态（选中高亮属页签 pill，已由页签链路覆盖），不另设选中断言。 | 五态逐态取样的墨色 / 底色色差 ≥2 色阶需真实开窗帧；离屏会话读不到实际墨色，本机无 DataGrip 对照帧。 |
| W-PAR-7 | 图标禁用态笔画透明度 ≤40% | 禁用态接线无头可验：禁用前景取 `Palette.Muted`（既有 `IconDisabled_MutedForeground`）。 | 现存 `Palette.Muted` 为全 alpha（`#9A9EA6`，A=255），并未实现 ≤40% 透明度压淡；透明度 / 墨色取样需真实屏 DC，无头不可验。登记为待裁决项：是否把禁用图标改为半透明笔刷。不把断言改成通过。 |
| W-PAR-8 | 导航选中行底色（选中 / 未选 / 失焦两两可辨） | 已无头断言三色 `#214283` / `#26303D` / `#232528` 两两可辨；本批补选择模型回写与选中优先于悬停。 | 失焦伪类在离屏 `Focus()` 下不触发 `:focus-visible`；真实键盘 / 指针失焦复核仍需开窗帧。 |
| W-PAR-14 | 页签关闭按钮热区 ≥16×16 px | 已无头断言热区 ≥16×16、图标 12×12 居中；本批补图标在热区内居中。 | 真实指针悬停 / 按压命中热区未采；需真实指针量测热区与命中反馈。 |
| W-PAR-15 | 页签溢出下拉（超宽出现溢出入口） | 已无头断言窄宽下 `HiddenCount > 0`、下拉条目数一致、项高 ≥24；本批补条目顺序跟随隐藏顺序。 | 溢出入口触发态真机帧未采；多页签撑出下拉后的浮层形态需真实帧复核。 |
| W-PAR-19 | 编辑器折叠标记位置（行号栏右缘对齐行中线） | 既有断言折叠槽位 `Tokens.EditorFoldingMarginWidth`（13）见方、三态框线 / 底色画刷。 | 标记「对齐行中线 / 贴行号栏右缘」的纵向几何，无头会话拿不到对应行的行高 / 行框作对照，未硬凑；需真实开窗帧按行中线复核。 |
| W-PAR-21 | 编辑器光标颜色（与正文色差 ≥3 色阶，1 px 竖线） | 已无头断言 `CaretBrush == Palette.Accent`（深色 `#3574F0` / 浅色 `#2F6FEB`），与正文 `Code` 色不同。 | 1 px 竖线形状：AvaloniaEdit 12.0 光标宽度由库固定（约 0.5 DIP），未暴露公开宽度 setter，无头不可验；闪烁与墨色需真实帧。旧台账记「CaretBrush 未显式赋值」已过时——`ShellWindow.EditorStyle.cs:23` 已显式赋值 `Palette.Accent`。 |
| W-PAR-31 | 分割条 hover 变色（hover 前后色差 ≥2 色阶） | 已无头断言常态 `Palette.Border`、悬停 `Palette.RowHover`、热区 4px；本批补常态 / 悬停画刷可区分。 | 真实指针悬停前后的墨色 / 底色色差需开窗帧；拖曳过程态未采。 |
| W-PAR-32 | 窗口圆角 / 阴影（系统装饰实测） | 不可无头断言。 | 圆角半径与阴影边宽属系统窗口装饰，无头会话读不到系统边框；本机无 DataGrip 对照帧。保留「未验证」，待真实桌面环境实测。 |

## 5. 未覆盖项与边界

- 只覆盖仓库内 tracked 文件；不查子模块，不统计未纳入索引的本地文件。
- 无头断言回读的是产品控件状态 / 画刷实例 / Measure-Arrange 后的 Bounds，不通过截图墨色判定；凡依赖实际像素墨色、透明度或系统装饰的条目，均留在第 4 节卡点内，未计入已闭环。
- 本批未顺手改组件样式；若后续断言暴露真实缺陷，按最小改动修复并单独登记改了哪行、为什么。

## 6. 门禁结果

- Release 构建：0 错误 0 警告。
- 全量测试：1428 通过 / 0 失败 / 0 跳过（本批分支基线 1411，新增 8 条无头 Fact；合并 #263/#264 后合并树为 1428）。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0。
- `tools/check-encoding.ps1`：0 违规。
