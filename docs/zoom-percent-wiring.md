# ZoomPercent 缩放作用域接线核查（设计不适用裁定）

## 1. 背景与判定

P2-2 125% 证据批次（`docs/p22-zoom-125.md`）登记过一条遗留项：「设置页 / 弹窗控件尚未把 `ZoomPercent` 接到字体 / 行高重排，现有 125% 帧为 RTB 位图放大」。本批先核这条究竟是真缺陷还是设计边界，结论为 **设计不适用**：

> **ZoomPercent 作用域 = 网格行高 / 表头 / 字号 / 列宽 + 结构树行高；外壳与对话框字号固定，属设计约束，不是缺陷。**

本批不接接线代码、不把缩放扩到设置窗与连接弹窗，只补只读测试钩子与边界回归断言，锁死「外壳固定、数据区按系数换算、切回 100% 复位」三条既有口径。

## 2. 根因一句话

主窗把 `ZoomPercent` 落到 `ResultGridView` / `SchemaTree` 两个数据区静态槽，渲染时按 `UiScale.Apply` 换算；设置窗与弹窗只把 `ZoomPercent` 当草稿字段往返，既无缩放槽，也未在任何控件上调用 `UiScale.Apply`，故字号 / 行高不随档位变化——这是仓库内设计记录划定的作用域边界，不是漏接线。

## 3. 判定依据（仓库内既有记录，逐条可核）

1. `src/DataSurf.Core/Settings/UiSettings.cs:62` 字段注释：`ZoomPercent`「按系数重排版网格与结构树，不做整树位图缩放」。
2. `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.IdeZoom.cs:6-7`：IDE 缩放作用对象枚举为网格行高、表头、字形 / 排序标记字号、列宽估算与结构树行高；`ChangeIdeZoom` 只更新两个数据区静态槽并触发 `ApplyDensity` / `ApplyZoom` 重排。
3. `docs/datagrip-doc-deltas.md:401`：IDE 缩放「值 × 系数」贯通行高、表头、字号、树行高（数据区）。
4. 主窗外壳字号全部硬编码、无一处消费 `ZoomPercent`：文档标签、工具条、状态摘要、页签标题、查找工具条字号固定 11 / 12；编辑器字号走独立 `EditorFontSize` 旋钮。外壳固定是贯穿全局的一致模式，不是弹窗漏接。
5. `docs/connect-dialog-parity-table.md:219`：既有弹窗 150% / 200% 帧口径为「逻辑尺寸 996×639 完成布局，再以 96×scale DPI 位图放大」，控件逻辑尺寸不按系数重排；与「弹窗不接 ZoomPercent」一致。
6. 设置窗 / 弹窗目录检索无 `ZoomPercent` / `UiScale` 引用；`UiScale.Apply` 未在设置窗、弹窗调用。

## 4. 改动点（只读钩子 + 测试，无产品行为变更）

- `src/DataSurf.Desktop/Shell/Settings/SettingsWindow.TestHooks.cs`：新增只读回读钩子 `PageTitleFontSizeForTest` / `PageDescriptionFontSizeForTest` / `NavSearchFontSizeForTest`，回读外壳标题块固定字号。
- `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.TestHooks.cs`：新增只读回读钩子 `ReadOnlyCheckboxFontSizeForTest`，回读只读连接复选框固定字号。
- `tests/DataSurf.Ui.Headless.Tests/ZoomWiringBoundaryHeadlessTests.cs`：新增 4 个边界回归测试（6 个 xunit 用例）。

未改动 `UiSettings` 加载路径，未改任何产品行为；测试偏好根隔离沿用 #269 落地的 `UiSettings.TestAppDataRootOverride` 临时覆盖根。

## 5. 回归断言与实测值

实测在无头会话内回读真实控件属性，100% 与高档档对照如下（DIP）。

| 断言 | 档位 | 实测值 | 说明 |
| --- | --- | --- | --- |
| `ShellControlsKeepFixedFontSizeAcrossZoom` | 100% vs 150% | 弹窗只读框 12.0；设置窗标题 18.0、描述 12.0、导航搜索 12.0；两档相等 | 外壳字号固定，不随静态缩放槽变化 |
| `GridRowHeightScalesByFactor` | 100% / 125% | 28.0 / 35.0 | 网格数据行高按系数 1.00 / 1.25 换算（基准 `RowHeight=28`） |
| `TreeRowHeightScalesByFactor` | 100% / 125% | 24.0 / 30.0 | 结构树节点行高按系数 1.00 / 1.25 换算（基准 `BaseRowHeight=24`） |
| `ZoomResetTo100RestoresBaseline` | 100% → 125% → 100% | 网格 28.0 → 35.0 → 28.0；树 24.0 → 30.0 → 24.0 | 切回 100% 后不残留高档系数 |

## 6. 真实 125% 偏好下全量测试

合并基线 `0a8d58b`（#269 测试偏好根隔离已合入）后，在本机真实 `ui.json` 存在且 `zoomPercent=125` 的状态下跑全量 `dotnet test -c Release`：

- 全量 **1449 通过 / 0 失败**（基线 1440，本批新增 6 个边界用例）；`DataSurf.Ui.Headless.Tests` 323 通过。
- 跑完核对 `%APPDATA%\DataSurf\ui.json`：4668 B，SHA256 前缀 `E4453C0EC92C6436`，`zoomPercent=125`，与接手前一致；隔离覆盖根生效，测试未写真实偏好文件。

## 7. 独立缺失项（不在本批范围）

- **界面字号（`UiFontSize` 旋钮）**：与 `ZoomPercent` 并列的独立旋钮，本批不顺手做；后续已由独立批次裁定为**设计不适用（非缺陷）**，结论与字段 / 控件处置见 `docs/ui-font-size-ruling.md`，`docs/ui-parity-plan.md:490` 已结清。
- 弹窗 Advanced / Security / Schemas 三页 125% 帧、控件级逻辑 Bounds 回读钩子、DG 2026.3 网格绝对像素外部对照，仍归 P2-2 既有采集缺口，见 `docs/p22-zoom-125.md` 第 5 节。

## 8. 门禁记录

- Release 构建：0 错误 / 0 警告。
- 全量 `dotnet test -c Release`：1449 通过 / 0 失败。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0。
- `pwsh tools/check-encoding.ps1`：退出 0。
