# UiFontSize 界面字号悬空项裁定（设计不适用）

## 1. 背景与判定

`docs/ui-parity-plan.md:490` 登记「界面字号」为缺失项：设置草稿与持久化里有 `UiFontSize` 旋钮，但主窗与数据区没有任何一处把它应用到真实控件字号。本批按 `docs/zoom-percent-wiring.md` 同一套方法复核现有 token 体系与全部消费方，结论为 **设计不适用（非缺陷）**：

> **界面字号在本设计内没有合法的在域消费方。** 网格单元格字号归 `GridFontSize`，编辑器字号归 `EditorFontSize`；外壳 chrome、结构树标签与徽标字号固定在 11/12/13 token 体系，且已被 ZoomPercent 裁定锁为固定边界。`UiFontSize` 候选落点全部落入「已有专用旋钮」或「固定边界」，不再单独接线。

本批不新增字号接线路径，只把无生效路径的设置入口移除，并把字段 / 草稿往返与持久化保留为向前兼容。

## 2. 根因一句话

`UiSettings.UiFontSize`（默认 12，`UiSettings.cs:168`）读取时钳制到 9–20（`:608`）、落盘写 `uiFontSize`（`:941`），`Draft` 往返齐备（`Draft.cs:13,152,224`）；但全仓检索不到任何控件消费该字段——网格、编辑器、外壳、树、徽标的字号来源都已被专用旋钮或固定 token 占住，因此它是一条只做了往返、没有生效路径的悬空旋钮，不是漏接的接线。

## 3. 判定依据（仓库内既有记录，逐条可核）

1. **网格单元格字号已由 `GridFontSize` 独占**：字段默认 12（`UiSettings.cs:60`）；构造期落到静态口径 `ResultGridView.CellFontSize = _settings.GridFontSize`（`ShellWindow.cs:421`），`ApplySettings()` 重放（`ShellWindow.Tree.cs:78`）。UiFontSize 再作用于网格即重复旋钮。
2. **编辑器字号已由 `EditorFontSize` 独占**：字段默认 13（`UiSettings.cs:102`）；`ApplySettings()` 写 `_editor.FontSize = _settings.EditorFontSize`（`ShellWindow.Tree.cs:101`）。
3. **外壳 / 结构树 / 徽标字号固定在 token 三档体系**：`Tokens.cs:9-11` 仅 `FontTiny=11`、`FontSmall=12`、`FontBase=13`；结构树标签 `UiScale.Apply(13, ZoomPercent)`、计数 `Apply(11, ZoomPercent)`（`SchemaTree.Nodes.cs:884,897`），筛选徽标、失败行、重试按钮固定 12（`:460,804,814`）。ZoomPercent 裁定已把「外壳与对话框字号固定」锁为设计约束（`docs/zoom-percent-wiring.md:7,13,20`），UiFontSize 的自然落点（外壳 chrome / 导航文字）在这条边界之外。
4. **token 体系不允许体系外字号，且字号与行高是一套比例**：`docs/ui-tokens.md:38` 字号允许值仅 11 / 12 / 13；`:54` 写明字号与高度配套、单独改字号会立刻失衡。`UiFontSize` 下拉档位为 10 / 11 / 12 / 13 / 14 / 16，含体系外值；结构树行高固定 `BaseRowHeight=24`（`SchemaTree.cs:40`），不随字号档位联动，放大字号只会挤在固定行高里。
5. **计划口径把两者分列**：`docs/ui-parity-plan.md:20` Appearance 含「界面字号」，`:23` Data Editor 含「网格字体」，本就是两个独立设置项；网格字体已有专用旋钮，界面字号在现有 token 边界内没有第二处可落的目标。

## 4. 字段 / 控件处置

- **保留** `UiSettings.UiFontSize` 字段、`Draft` 往返与持久化落盘：向前兼容，后续若做工具窗字体 / 界面字体体系再启用；不删字段、不改 `ui.json` 既有键名。
- **移除设置页入口**：Appearance 页「界面字号」下拉行、对应 `SetUiFontSizeForTest` 自检钩子与档位映射已从 `AppearancePage.cs`、`SettingsWindow.TestHooks.cs` 删除；不再暴露一个没有生效路径的控件。
- **字段级往返覆盖保留**：`Settings1PersistenceTests`、`SettingsWindowTests`、`Settings1KeymapTests` 直接读写字段，验证持久化 / Cancel 丢弃 / Reset 复原，不因入口移除而失效。
- 残留的 i18n 词条（`Interface Font Size` / `Ui Font Hint`）暂不删 resx，避免键名清退牵动其它批次；后续 i18n 对账批次按死键流程处置。

## 5. 既有边界回归断言

外壳与对话框字号固定这条边界，仍由 `ZoomWiringBoundaryHeadlessTests` 既有断言守住：弹窗只读框 12.0、设置窗标题 18.0、描述 12.0、导航搜索 12.0，两档相等；本裁定不改这些口径，也不新增跨边界字号生效路径。

## 6. 门禁记录

- Release 构建：0 错误 / 0 警告。
- 全量 `dotnet test -c Release`：**1534 通过 / 0 失败**（Core 725、Redis 4、Ui.Tests 267、Ui.Headless 365、Sql.Structure 62、MySql 25、SqlServer 24、Contract 50、Architecture 12）。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 跑完复核真实 `%APPDATA%\DataSurf\ui.json`：4668 B，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，与接手前一致；测试 / 取证均走 `DS_DATASURF_DATA_ROOT` 临时根隔离，未写真实偏好文件。
