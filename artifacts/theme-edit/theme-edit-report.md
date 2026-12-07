# THEME-EDITOR-WIRE 交付报告

批次：窗口材质全量落地（四档 + 作用范围 + 回退矩阵）+ 编辑器设置消费侧接线 + 语言热刷新。
分支：`wt/theme-edit`，base `main`（rebase 到 `70e9321`，含 #39）。
实测环境：Windows 11 专业版 build 26300，Console 会话（非 RDP），net11.0，Avalonia 12.2.1，AvaloniaEdit 12.0.0。

## 1. 门禁结果

| 门禁 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx` | 0 警告 0 错误 |
| `dotnet test DataSurf.slnx` | 全绿，总计 **759**（Core 409 / Ui 212 / Sql.Structure 62 / Contract 37 / Arch 7 / MySql 17 / SqlServer 15），失败 0 |
| `dotnet format style/whitespace --verify-no-changes`（本批改动文件） | 干净，无残留改动 |
| i18n 对齐 | en/zh 键集一致（867/867），en-US 无 CJK 残留；引用键均在资源中 |

自检输出（编辑器组进程）：

```
THEMEEDIT choice=system material=mica fallback= editor=6 hotlang=1 checked=6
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

### 2.3 平台回退矩阵（解析结果 + 原因码 + 取证）

原因码：`PLATFORM_NOT_WIN11`（非 Windows 或 Win10/build <22000）、`RDP_SESSION`、`HIGH_CONTRAST`、`TRANSPARENCY_OFF`；空串表示未回退。

| # | 平台/前提 | 用户选择 | 生效材质 | 原因码 | 截图文件 |
| --- | --- | --- | --- | --- | --- |
| 1 | Win11 26300，Console，高对比关，透明开 | system | mica | — | `material-system.png` |
| 2 | 同上 | solid | solid | — | `material-solid.png` |
| 3 | 同上 | mica | mica | — | `material-mica.png` |
| 4 | 同上 | acrylic | acrylic | — | `material-acrylic.png` |
| 5 | Win10（build 19045） | system / mica / acrylic | solid | `PLATFORM_NOT_WIN11` | `material-fallback-win10.png` |
| 6 | Linux | system / mica / acrylic | solid | `PLATFORM_NOT_WIN11` | `material-fallback-linux.png` |
| 7 | macOS | system / mica / acrylic | solid | `PLATFORM_NOT_WIN11` | `material-fallback-macos.png` |
| 8 | Win11，RDP 会话 | system / mica / acrylic | solid | `RDP_SESSION` | `material-fallback-rdp.png` |
| 9 | Win11，高对比度模式 | system / mica / acrylic | solid | `HIGH_CONTRAST` | `material-fallback-high-contrast.png` |
| 10 | Win11，系统透明效果关闭 | system / mica / acrylic | solid | `TRANSPARENCY_OFF` | `material-fallback-transparency-off.png` |
| 11 | 任意平台 | solid | solid | — | 恒纯色，无回退 |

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

## 6. 截图清单（32 张，不含 `smoke-main.png` 兜底帧）

材质四档 4：`material-system.png`、`material-solid.png`、`material-mica.png`、`material-acrylic.png`。
临时小窗 2：`transient-confirm.png`（确认框）、`transient-prompt.png`（输入框）。
回退矩阵 6：`material-fallback-win10.png`、`material-fallback-linux.png`、`material-fallback-macos.png`、`material-fallback-rdp.png`、`material-fallback-high-contrast.png`、`material-fallback-transparency-off.png`。
编辑器前后对照 12：字体族/字号/行高/连字/折叠/智能键 各 1 对。
语言热刷新 2：`lang-en-main.png`、`lang-zh-main.png`。
伪本地化矩阵 6：见 §4.3。
