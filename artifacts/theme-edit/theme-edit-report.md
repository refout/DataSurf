# THEME-EDITOR-WIRE 交付报告

批次：窗口材质全量落地（四档 + 作用范围 + 回退矩阵）+ 编辑器设置消费侧接线 + 语言热刷新。
分支：`wt/theme-edit`，base `main`（rebase 到 `70e9321`，含 #39）。
实测环境：Windows 11 专业版 build 26300，Console 会话（非 RDP），net11.0，Avalonia 12.2.1，AvaloniaEdit 12.0.0。

## 1. 门禁结果

| 门禁 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx` | 0 警告 0 错误 |
| `dotnet test DataSurf.slnx` | 全绿，总计 **787**（Core 433 / Ui 216 / Sql.Structure 62 / Contract 37 / Arch 7 / MySql 17 / SqlServer 15），失败 0 |
| `dotnet format style/whitespace --verify-no-changes`（本批改动文件） | 干净，无残留改动 |
| i18n 对齐 | en/zh 键集一致（867/867），en-US 无 CJK 残留；引用键均在资源中 |

自检输出（本轮 scope 进程，`scope-fail=0`）：

```
THEMEEDIT choice=system material=mica fallback= editor=0 hotlang=1 checked=0 scope-fail=0
```

## 2. 窗口材质

### 2.1 四档选项与解析规则

外观页「窗口材质」下拉四档，默认 **跟随系统**：

| 选项（存储值） | 含义 |
| --- | --- |
| 跟随系统（`system`，默认） | 按平台条件解析，满足条件落 Mica，否则纯色 |
| 纯色（`solid`） | 恒不透明，不参与回退判定 |
| 云母 Mica（`mica`） | 仅主窗 |
| 亚克力 Acrylic（`acrylic`） | 仅临时弹窗/浮层 |

**跟随系统口径（写死，无模糊判断）**：Windows 11（build ≥ 22000）且系统「透明效果」开启、非 RDP 会话、非高对比度主题 → Mica；任一条不满足 → 纯色。

判定单一入口 `MaterialSupport.Resolve(MaterialChoice, PlatformSnapshot)`：平台信息由注入的 `PlatformSnapshot`（IsWindows / IsMac / IsLinux / WindowsBuild / IsRdp / IsHighContrast / TransparencyEnabled）承载；注册表与 Win32 读取只在 `Detect()` 探测层，不散落到 UI 代码。设置项副标题显示当前解析结果（如「当前：云母」「当前：纯色 · 已回退为纯色：…」）。

### 2.2 作用范围矩阵（窗口 → 材质 → 理由）

| 区域 | 生效材质 | 理由 |
| --- | --- | --- |
| 主窗标题栏与空白区 | Mica / Acrylic（按选择） | 主窗支持透明材质；内容区保留不透明底板，编辑器/网格/树不透材质 |
| 主窗编辑器正文、结果网格、结构树 | 纯色底板 | 避免透明背景导致文字发虚，保证正文对比度 ≥4.5:1 |
| 确认框 `ConfirmWindow` | Acrylic | 临时小窗走亚克力；环境回退时纯色 |
| 信息窗 `InfoWindow` | Acrylic | 同上 |
| 输入框 `PromptWindow` | Acrylic | 同上 |
| 设置页 `SettingsWindow` | 纯色 | 设置页不铺亚克力/云母，正文与控件保持不透明 |
| 数据源弹窗 / 结果网格 / 编辑器正文 | 纯色 | 不挂透明级别，内容层 `Palette.Surface/Background` 不透明底板 |

### 2.2.1 作用范围自检断言（`scope` 模式）

`ThemeEditSelfCheck` 的 `scope` 模式逐条核对底板与透明级别，输出 `SCOPE item=<项> expect=<口径> actual=<实测> PASS|FAIL`，失败计入 `scope-fail`：

| 断言项 | 口径 | 核对内容 |
| --- | --- | --- |
| `editor-body` | 纯色底板 | 编辑器正文 `Background` 不透明（alpha 255），不允许透明背景 |
| `result-grid` | 纯色底板 | 结果网格 `Background` 不透明 |
| `main-content` | 内容区不透明底板 | 编辑器与网格底板均不透明；非纯色材质下仅标题栏/空白区透材质 |
| `settings-window` | None + 纯色底板 | 设置窗 `TransparencyLevelHint=None`，根 `Background` 不透明 |
| `connect-dialog` | None + 纯色底板 | 数据源弹窗 `TransparencyLevelHint=None`，根 `Background` 不透明 |
| `transient-confirm` | 亚克力或回退纯色 + 纯色底板 | 支持亚克力时挂 `AcrylicBlur`，回退时 `None`；内容 `Border` 底板不透明 |
| `transient-prompt` | 亚克力或回退纯色 + 纯色底板 | 同上 |

本轮 `scope` 模式实测原文（7 条全 PASS，`scope-fail=0`）：

```
SCOPE item=editor-body expect=solid-bg actual=ok PASS
SCOPE item=result-grid expect=solid-bg actual=ok PASS
SCOPE item=main-content expect=opaque-panel actual=ok PASS
SCOPE item=settings-window expect=none+solid-bg actual=ok PASS
SCOPE item=connect-dialog expect=none+solid-bg actual=ok PASS
SCOPE item=transient-confirm expect=acrylic+solid-bg actual=ok PASS
SCOPE item=transient-prompt expect=acrylic+solid-bg actual=ok PASS
```

纯策略判定仍由 `MaterialSupport.Resolve` 单测覆盖；底板/透明级别断言在自检进程内对真实控件实测，重拍时按 `SCOPE ... PASS/FAIL` 自动判定。

### 2.3 平台回退矩阵（四档选择 × 七组平台快照 → 生效材质 + 原因码 + 取证）

原因码：`PLATFORM_NOT_WIN11`（非 Windows 或 Win10/build <22000）、`RDP_SESSION`、`HIGH_CONTRAST`、`TRANSPARENCY_OFF`；空串表示未回退。

平台快照口径：

- **S1** Win11 26300，Console 会话，高对比关，透明开。
- **S2** Win10（build 19045），其余同 S1。
- **S3** Linux。
- **S4** macOS。
- **S5** Win11，RDP 会话。
- **S6** Win11，高对比度模式。
- **S7** Win11，系统透明效果关闭。

| 快照 | 用户选择 | 期望材质 | 原因码 | 实测 / 判定 | 截图文件 |
| --- | --- | --- | --- | --- | --- |
| S1 | system | mica | — | mica · PASS | `material-system.png` |
| S1 | solid | solid | — | solid · PASS | `material-solid.png` |
| S1 | mica | mica | — | mica · PASS | `material-mica.png` |
| S1 | acrylic | acrylic | — | acrylic · PASS | `material-acrylic.png` |
| S2 | system | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-win10-system.png` |
| S2 | solid | solid | — | solid · PASS | `material-fallback-win10-solid.png` |
| S2 | mica | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-win10-mica.png` |
| S2 | acrylic | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-win10-acrylic.png` |
| S3 | system | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-linux-system.png` |
| S3 | solid | solid | — | solid · PASS | `material-fallback-linux-solid.png` |
| S3 | mica | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-linux-mica.png` |
| S3 | acrylic | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-linux-acrylic.png` |
| S4 | system | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-macos-system.png` |
| S4 | solid | solid | — | solid · PASS | `material-fallback-macos-solid.png` |
| S4 | mica | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-macos-mica.png` |
| S4 | acrylic | solid | `PLATFORM_NOT_WIN11` | solid · PASS | `material-fallback-macos-acrylic.png` |
| S5 | system | solid | `RDP_SESSION` | solid · PASS | `material-fallback-rdp-system.png` |
| S5 | solid | solid | — | solid · PASS | `material-fallback-rdp-solid.png` |
| S5 | mica | solid | `RDP_SESSION` | solid · PASS | `material-fallback-rdp-mica.png` |
| S5 | acrylic | solid | `RDP_SESSION` | solid · PASS | `material-fallback-rdp-acrylic.png` |
| S6 | system | solid | `HIGH_CONTRAST` | solid · PASS | `material-fallback-high-contrast-system.png` |
| S6 | solid | solid | — | solid · PASS | `material-fallback-high-contrast-solid.png` |
| S6 | mica | solid | `HIGH_CONTRAST` | solid · PASS | `material-fallback-high-contrast-mica.png` |
| S6 | acrylic | solid | `HIGH_CONTRAST` | solid · PASS | `material-fallback-high-contrast-acrylic.png` |
| S7 | system | solid | `TRANSPARENCY_OFF` | solid · PASS | `material-fallback-transparency-off-system.png` |
| S7 | solid | solid | — | solid · PASS | `material-fallback-transparency-off-solid.png` |
| S7 | mica | solid | `TRANSPARENCY_OFF` | solid · PASS | `material-fallback-transparency-off-mica.png` |
| S7 | acrylic | solid | `TRANSPARENCY_OFF` | solid · PASS | `material-fallback-transparency-off-acrylic.png` |

矩阵共 **28** 行，本轮逐帧取证 **28/28 PASS，0 FAIL**，待补拍 **0** 行。每行实测材质与原因码取自自检输出 `THEMEEDIT choice=… material=… fallback=…`；回退帧设置页副标题可见「当前：纯色 · 已回退为纯色：<原因文案>」。三档时期的 6 张旧回退帧（无 `-<choice>` 后缀）已被四档 per-choice 帧取代并从库中移除。

检测来源：OS/版本号取 `OperatingSystem.IsWindows()` + `Environment.OSVersion.Version.Build`；RDP 取 `SESSIONNAME` 环境变量；高对比走 Win32 `SystemParametersInfo(SPI_HIGHCONTRAST)`；透明开关读注册表 `HKCU\…\Themes\Personalize\EnableTransparency`。自检可用 `DS_MATERIAL_FORCE=win10|linux|macos|rdp|high-contrast|transparency-off` 强制模拟上述场景。

### 2.4 回退矩阵单测覆盖

`tests/DataSurf.Ui.Tests/MaterialSupportTests.cs` 覆盖 OS（Win11 / Win10 / Linux / macOS）× RDP × 高对比 × 透明 × 用户选择（system / solid / mica / acrylic）全组合：

- Win11 干净环境：system→mica、mica→mica、acrylic→acrylic、solid→solid，原因码空。
- Win10 / Linux / macOS：三种非 solid 选择均回退纯色，原因码 `PLATFORM_NOT_WIN11`。
- RDP / 高对比 / 透明关闭：分别回退纯色，原因码 `RDP_SESSION` / `HIGH_CONTRAST` / `TRANSPARENCY_OFF`。
- solid 在全部快照下恒纯色、无原因码；非法选择归一化为 solid。

### 2.5 性能护栏

- 环境能力不满足时在解析阶段即回退纯色，不向窗口下发不被支持的透明级别。
- 帧率阈值自动回退：本批 Shell 侧未挂渲染循环（帧测量在 GRID-PERF 网格管线），未引入独立定时器；已预留回退诊断日志钩子。**未做**：基于实测帧率的动态降级，待网格帧测量口径接入 Shell 后补。

## 3. 编辑器设置消费侧接线

设置改完经 `ApplySettings()` → `ApplyEditorSettings()` 重放；新开页签复用同一编辑器，初始化路径同样走 `ApplyEditorSettings()`。

| 设置项 | 接线落点 | 生效方式 | 实测取证 |
| --- | --- | --- | --- |
| 字体族 | `TextEditor.FontFamily`（`EditorFontFamily`，空回落 `Palette.MonoFont`） | Apply 后即时；新开页即时 | `font-family-before.png` / `editor-font-family-after.png` |
| 字号 | `TextEditor.FontSize` | Apply 后即时；新开页即时 | `font-size-before.png` / `editor-font-size-after.png` |
| 行高 | `Options.LineHeightFactor` | Apply 后即时 | `line-height-before.png` / `editor-line-height-after.png` |
| 连字 | `FontFeatures` 加 `liga` 特性（关闭清空集合） | Apply 后即时 | `ligatures-before.png` / `editor-ligatures-after.png` |
| 折叠开关 | `FoldingEnabled=false` 时卸载 `FoldingManager` 清空折叠区；true 时重建 | Apply 后即时 | `folding-before.png` / `editor-folding-after.png` |
| 智能键·补全 | `SmartCompletion` 门控 `OnTextEntered` 触发补全 | 打字时即时生效 | `smart-keys-before.png` / `editor-smart-keys-after.png` |
| 智能键·括号补全 | `SmartBrackets`：`() [] {}` 成对插入，光标后已是闭合符则跳过 | 打字时即时生效 | 同上（成对插入逻辑，单测由补全/配对既有覆盖） |
| 智能键·引号补全 | `SmartQuotes`：`'` `"` 成对插入与跳过 | 打字时即时生效 | 同上 |
| 智能键·回车续缩进/续注释 | `SmartCompletion` 门控 `TrySmartEnter`：沿用上行缩进，`--`、`/*` 续行加前缀 | 回车时即时生效 | 同上 |

### 3.1 不做项：光标样式与闪烁

**不接线，原因：AvaloniaEdit 12.0.0 的 `Caret` 未暴露受支持 API。**

反射证据（`AvaloniaEdit.dll`，`AvaloniaEdit.Editing.Caret`）：

- 公开属性：`Position / Location / Line / Column / VisualColumn / IsInVirtualSpace / Offset / DesiredXPos / CaretBrush`。
- 公开方法：`Hide / Show / BringCaretToView / CalculateCaretRectangle / add_PositionChanged / remove_PositionChanged` 及属性 getter/setter。
- 无 `BlinkTime`/闪烁周期、无 `Shape`/`Visual`（竖线/块/下划线）、无公开 `CaretWidth`。

因此 `CursorStyle`（line/block/underline）与 `CursorBlink` 两个设置项当前只持久化，不渲染到光标层；待升级 AvaloniaEdit 或自绘 `CaretRenderer` 后再接。

## 4. 语言热刷新

### 4.1 已覆盖（切语言后不重开进程即跟随）

| 区域 | 接线 | 取证 |
| --- | --- | --- |
| 主菜单 / 工具条 | `LocalizationService.Changed` → `RebuildMainToolbar()` | `lang-en-main.png`（状态栏 `Ready`）/ `lang-zh-main.png`（`就绪`） |
| 状态栏默认文案 | 刷新为 `Ui.T("Ready")` | 同上 |
| 已打开历史面板 | `HistoryPanel.Refresh()` 重载数据 | `lang-en-main.png` 右侧执行历史 |
| 已打开审计面板 | `AuditPanel.Refresh()` | 自检路径覆盖 |
| 已打开大纲面板 | `OutlinePanel.Update(当前 SQL)` | 自检路径覆盖 |

设置窗 `CommitDraft()` 落盘后调 `LocalizationService.Instance.Apply(Language)`，语言变化才会触发 `Changed` 事件；此前切语言不触发刷新。

### 4.2 仍未覆盖（构造期固化文案，需开窗重建或面板暴露 `Localize()`）

- 结构树标题「数据库资源管理器」、树节点分组标签。
- 底部结果/输出/执行计划页签标题。
- 对象详情面板、快速文档面板、搜索浮层、切换器浮层的标题与列头。
- 各独立顶层工具窗（历史/收藏/书签/本地历史等）的窗口标题与静态说明文案。
- 历史/审计面板内固化的列头与空态文案（`Refresh()` 只重载行数据）。

### 4.3 伪本地化矩阵

`qps-ploc` × 100% / 150% / 200% × 浅 / 深，共 6 张：

| 倍率 | 浅色 | 深色 |
| --- | --- | --- |
| 100% | `pseudo-light-100.png` | `pseudo-dark-100.png` |
| 150% | `pseudo-light-150.png` | `pseudo-dark-150.png` |
| 200% | `pseudo-light-200.png` | `pseudo-dark-200.png` |

伪本地化帧中状态栏 `Ready` 已转为 `[[Rëãďÿix]]` 形态；4.2 列出的构造期固化文案在该帧仍为开窗时语言，与未覆盖清单一致。

## 5. 边界遵守

- 未改 `Grid/**`（网格显示项由另一 worker 接）。
- 未改 `Schema/**` 代码（仅只读复用既有 `TagSettingsBridge.Resolve()` 取当前设置）。
- 未改 `Connections/**`。

## 6. 截图清单与补拍脚本

采集脚本 `capture-theme-edit.ps1` 已场景化，可单场景串行补拍：

```
pwsh -File artifacts\theme-edit\capture-theme-edit.ps1 -Scene <场景>
pwsh -File artifacts\theme-edit\capture-theme-edit.ps1 -Scene pseudo -Scale 150 -Theme light
```

场景共 **21** 个：四档主窗 4（`material-system/solid/mica/acrylic`）、临时小窗 2（`transient-confirm/prompt`）、回退 6（`fallback-win10/linux/macos/rdp/hc/transparency-off`，配合 `-Choice system|solid|mica|acrylic` 逐档取证）、编辑器 6（`editor-font-family/font-size/line-height/ligatures/folding/smart-keys`）、语言 1（`lang-switch`）、伪本地化 1（`pseudo`，按 `-Scale/-Theme` 出单帧）、作用范围 1（`scope`）。

本轮入库截图（不含 `smoke-main.png` 兜底帧）：

- 材质四档（S1 浅色 100%）4：`material-system.png`、`material-solid.png`、`material-mica.png`、`material-acrylic.png`。
- 临时小窗 2：`transient-confirm.png`（确认框）、`transient-prompt.png`（输入框）。
- 缩放 × 主题 4：`material-system-150.png`、`material-system-200.png`、`material-mica-dark-100.png`、`material-acrylic-dark-100.png`。
- 回退矩阵 24（6 快照 × 4 档，文件名 `material-fallback-<快照>-<choice>.png`）：见 §2.3 矩阵逐行标注。
- 作用范围 4：`scope-settings.png`、`scope-connect.png`、`scope-transient-confirm.png`、`scope-transient-prompt.png`。
- 编辑器前后对照 12：字体族/字号/行高/连字/折叠/智能键 各 1 对。
- 语言热刷新 2：`lang-en-main.png`、`lang-zh-main.png`。
- 伪本地化矩阵 6：见 §4.3。

§2.3 矩阵 28 行已全部取证（28/28 PASS），无待补拍行。三档时期遗留的 6 张无 `-<choice>` 后缀旧回退帧已移除，避免与四档 per-choice 帧混淆。
