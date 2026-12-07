# THEME-EDITOR-WIRE 交付报告

批次：窗口材质全量落地 + 编辑器设置消费侧接线 + 语言热刷新。
分支：`wt/theme-edit`，base `main`（rebase 到 `70e9321`，含 #39）。
实测环境：Windows 11 专业版 build 26300，Console 会话（非 RDP），net11.0，Avalonia 12.2.1，AvaloniaEdit 12.0.0。

## 1. 门禁结果

| 门禁 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx` | 0 警告 0 错误 |
| `dotnet test DataSurf.slnx` | 全绿，总计 **742**（Core 409 / Ui 195 / Sql.Structure 62 / Contract 37 / Arch 7 / MySql 17 / SqlServer 15），失败 0 |
| `dotnet format style/whitespace --verify-no-changes`（本批改动文件） | 干净，无残留改动 |
| i18n 对齐 | en/zh 键集一致（865/865），en-US 无 CJK 残留；引用键均在资源中 |

自检输出（编辑器组进程）：

```
THEMEEDIT material=solid fallback= editor=6 hotlang=1 checked=6
```

## 2. 窗口材质

### 2.1 落地口径

- 设置项：外观页「窗口材质」下拉，选项 纯色 / 云母 Mica / 亚克力 Acrylic，默认**纯色**。
- Mica 仅主窗；Acrylic 仅临时弹窗/浮层（`PromptWindow` / `ConfirmWindow` / `InfoWindow`），弹窗统一走亚克力，不在浮层上使用云母。
- 内容层保留不透明底板：主窗编辑器/网格/树为纯色底板，材质只透标题栏与空白区；弹窗内容包一层 `Palette.Surface` 底板，保证正文对比度 ≥4.5:1。
- 回退不在弹窗报错：设置项旁以内联说明行给出回退原因；主窗回退记 `Log.Warn("material","fallback",…)`。

### 2.2 回退矩阵（环境 → 生效材质 → 原因码）

| # | 环境/前提 | 请求材质 | 生效材质 | 原因码 | 取证 |
| --- | --- | --- | --- | --- | --- |
| 1 | Win11 26300，Console，高对比关，透明开 | solid | solid | — | `material-solid.png` |
| 2 | 同上 | mica | mica | — | `material-mica.png` |
| 3 | 同上 | acrylic | acrylic | — | `material-acrylic.png` |
| 4 | 非 Windows | mica / acrylic | solid | `non-windows` | 单测覆盖（无对应 OS 截图） |
| 5 | RDP 会话（SESSIONNAME 以 RDP 开头） | mica | solid | `rdp` | 单测覆盖 |
| 6 | 高对比度模式 | acrylic | solid | `high-contrast` | `material-fallback-high-contrast.png`（设置页内联「已回退为纯色：处于高对比度模式」） |
| 7 | 系统透明效果关闭 | mica | solid | `transparency-off` | `material-fallback-transparency-off.png`（设置页内联「已回退为纯色：系统已关闭透明效果」） |
| 8 | Win10（build < 22000） | mica | solid | `win10` | 单测覆盖 |

检测来源：OS/版本号取 `OperatingSystem.IsWindows()` + `Environment.OSVersion.Version.Build`；RDP 取 `SESSIONNAME` 环境变量；高对比走 Win32 `SystemParametersInfo(SPI_HIGHCONTRAST)`；透明开关读注册表 `HKCU\…\Themes\Personalize\EnableTransparency`。自检可用 `DS_MATERIAL_FORCE=non-windows|rdp|high-contrast|transparency-off|win10` 强制模拟上述场景。

### 2.3 性能护栏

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

## 6. 截图清单（25 张，不含 `smoke-main.png` 兜底帧）

材质三态 3：`material-solid.png`、`material-mica.png`、`material-acrylic.png`。
回退说明 2：`material-fallback-transparency-off.png`、`material-fallback-high-contrast.png`。
编辑器前后对照 12：字体族/字号/行高/连字/折叠/智能键 各 1 对。
语言热刷新 2：`lang-en-main.png`、`lang-zh-main.png`。
伪本地化矩阵 6：见 §4.3。
