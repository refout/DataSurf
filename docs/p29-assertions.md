# P2-9 THEME-EDIT 断言加固（2026-12-11）

- 基线：`origin/main` = `549973b`（#263 已合，全量测试基线 1416）。
- 范围：P2-9「THEME-EDIT 断言与帧矩阵不足」中的**断言加固**部分——把三处只计数 / 只断不透明 / 只出图不断文案的伪断言换成读运行期具体值；帧矩阵缺口属另一条采集线，本批只在第 5 节列清并指向，不做采集。
- 对账口径：`docs/backlog-reconcile.md` §4 P2-9 原判「部分完成」——自检 7 条只断底板不透明、编辑器 6 项只 `count++`、语言 2 帧无文案断言；本批把这三处换成真实值对照，帧矩阵缺口保留在未覆盖项。

## 1. 改前现状（三处伪断言）

源码：`src/DataSurf.Desktop.SelfChecks/Shell/ThemeEditSelfCheck.cs`。

| 位置 | 旧口径（伪断言） | 问题 |
| --- | --- | --- |
| `CaptureScopeAsync`（7 条作用范围） | `IsOpaque(brush)` 只判 `Color.A >= 255`；非纯色画刷也被放过 | 任何不透明色都能过，不断底板是否与 `Palette` 登记 token 同色 |
| `CaptureEditorPairsAsync`（6 对编辑器项） | 每项只 `count++`，不回读消费侧真实属性 | 字体族 / 字号 / 行高 / 连字 / 折叠 / 智能键是否真落到编辑器，不判定 |
| `CaptureLanguageAsync`（en / zh 两帧） | 只截图，不回读控件文案是否随语言变化 | 两帧文字是否等于 resx 值，不判定 |

## 2. 实现

### 2.1 自检探测改成读具体值

- **作用范围**：新增 `CompareToken(IBrush?, SolidColorBrush token)`，要求画刷是纯色画刷且 ARGB 与 token 完全相等；非纯色 / 颜色不一致一律记 FAIL，并在 `SCOPE` 行带实际 ARGB 十六进制，不再写笼统的 `ok`。底板 token 对照口径：

  | 作用范围项 | 对照 token | 深色实测 | 浅色实测 |
  | --- | --- | --- | --- |
  | `editor-body` | `Palette.Background` | `#FF191A1C` | `#FFFFFFFF` |
  | `result-grid` | `Palette.SurfaceAlt` | `#FF1E1F23` | `#FFF6F7F9` |
  | `main-content` | 编辑器正文 + 结果网格两项同时命中 | 两项同色 | 两项同色 |
  | `settings-window` | `Palette.Background` | `#FF191A1C` | `#FFFFFFFF` |
  | `connect-dialog` | `Palette.Surface` | `#FF191A1C` | `#FFFFFFFF` |
  | `transient-confirm` / `transient-prompt` | `Palette.Surface` | `#FF191A1C` | `#FFFFFFFF` |

  提示级别（None / AcrylicBlur）检查保留；临时小窗支持亚克力时挂 AcrylicBlur、回退 None，内容 Border 底板仍对照 `Palette.Surface`。

- **编辑器六项**：新增 `ReadEditorProbe(ShellWindow, string, UiSettings)`，按项回读消费侧真实属性并与期望口径对照，仅当实测命中才计入通过项：

  | 项 | 回读属性 | 期望口径 |
  | --- | --- | --- |
  | `font-family` | `EditorForTest.FontFamily.ToString()` | 含 `Consolas` |
  | `font-size` | `EditorForTest.FontSize` | ≈ 18 |
  | `line-height` | `EditorForTest.Options.LineHeightFactor` | ≈ 2.2 |
  | `ligatures` | `EditorForTest.FontFeatures?.Count` | 开 = 1，关 = 0 |
  | `folding` | `IsFoldingInstalledForTest` | 关折叠后未安装 |
  | `smart-keys` | 三个智能键设置回读 | 括号 / 引号 / 补全均为 false |

- **语言两帧**：`ReportLanguage` 回读 `HistoryPanelTitleForTest`，与 `LocalizationService.Instance.Get("Execution History")` 在同线程同语言下取 resx 值做等值对照，输出 `LANG lang=... actual=... PASS|FAIL`。

### 2.2 新增无头真断言

测试工程：`tests/DataSurf.Ui.Headless.Tests`，会话与布局触发沿用既有外壳测试套路；挂进不并行的 `ShellWindowStaticStateCollection`，避免与网格 / 树用例互踩全局主题与语言口径。画刷 `.Color` 与 `Palette.*.Color` 一律在 `Dispatch` 线程内读取并对照，避免跨线程访问画刷样式属性。

## 3. 无头断言逐条（12 条）

测试文件：`tests/DataSurf.Ui.Headless.Tests/ThemeEditAssertionHeadlessTests.cs`。

| # | 测试方法 | 场景 | 断言（读运行期值） |
| --- | --- | --- | --- |
| 1 | `EditorFontFamilyPropagatesToRunningEditor` | 设 `Consolas` 后应用 | 编辑器字体族回读含 `Consolas` |
| 2 | `EditorFontSizePropagatesToRunningEditor` | 设字号 18 后应用 | `FontSize` ≈ 18 |
| 3 | `EditorLineHeightPropagatesToRunningEditor` | 设行高 2.2 后应用 | `Options.LineHeightFactor` ≈ 2.2 |
| 4 | `EditorLigaturesPropagateToRunningEditor` | 连字开 / 关各应用一次 | 开 `FontFeatures.Count` = 1，关 = 0 |
| 5 | `EditorSmartKeysPersistToAppliedSettings` | 三个智能键置 false 后应用 | 括号 / 引号 / 补全回读均为 false |
| 6 | `EditorBodyBackgroundMatchesBackgroundToken_Dark` | 深色主题 | 编辑器正文纯色画刷 `Color == Palette.Background.Color`（深 `#FF191A1C`） |
| 7 | `EditorBodyBackgroundMatchesBackgroundToken_Light` | 浅色主题 | 同上，浅色 `#FFFFFFFF` |
| 8 | `CaretBrushMatchesAccentToken` | 应用编辑器设置 | 光标画刷 `Color == Palette.Accent.Color`（深 `#FF3574F0` / 浅 `#FF2F6FEB`） |
| 9 | `CurrentLineBackgroundMatchesToken` | 构造外壳 | 当前行背景画刷 `Color == Palette.CurrentLineBackground.Color`（深 `#FF1E1F23` / 浅 `#FFEBF0F6`） |
| 10 | `IndentGuideRendererAttachedAndUsesToken` | 构造外壳 | 缩进参考线渲染器已挂载；`Palette.IndentGuide.Color.A` = 255（深 `#FF2F3136` / 浅 `#FFDDE1E6`） |
| 11 | `EnglishFrameStringMatchesResx` | 切 en-US | 空态标题回读 == resx `Empty State Title`（en） |
| 12 | `ChineseFrameStringMatchesResx` | 切 zh-CN | 空态标题回读 == resx `Empty State Title`（zh） |

### 3.1 旧伪断言 → 新断言对照

| 旧伪断言 | 处置 | 承接的新断言 / 探测项 |
| --- | --- | --- |
| 底板 7 条只断 `A >= 255` | 删旧口径，改 token ARGB 对照 | 无头 #6/#7/#8/#9/#10；探测 `CaptureScopeAsync` 七条 `CompareToken` |
| 编辑器 6 项只 `count++` | 删 `count++`，改读消费侧属性 | 无头 #1–#5；折叠由既有 `EditorFoldingApplyHeadlessTests` 覆盖；探测 `ReadEditorProbe` 六项 |
| 语言 2 帧只截图 | 删只出图口径，改 resx 等值 | 无头 #11/#12；探测 `ReportLanguage` en / zh |

## 4. 门禁实测（2026-12-11）

- Release 构建：0 错误、0 警告。
- `dotnet test`（Release，全量，干净偏好环境）：1440 通过、0 失败、0 跳过；其中 `DataSurf.Ui.Headless.Tests` 314 条（含本批新增 12 条）。
- `dotnet format --verify-no-changes`（不带 `--nologo`）：退出码 0。
- `tools/check-encoding.ps1`（pwsh）：退出码 0，0 条违规。
- 已知本地环境敏感项（非本批引入）：`AppearanceZoomHeadlessTests` 经 `UiSettings.CreateDefault()` 读取本机持久化 `%APPDATA%\DataSurf\ui.json`；当本机存 `zoomPercent=125` 时，该用例断言默认 100% 索引会失败。干净偏好环境（含 CI 容器）下通过；本批不改该用例断言，也不放宽口径。

## 5. 未覆盖项（如实登记）

- **帧矩阵缺口（采集线负责，本批不采）**：深色 100%（system / solid）、150 / 200（mica / acrylic / solid）、深色 150 / 200、语言同帧对照截图仍缺；属取证采集，另线在 125% 与帧矩阵采集，本批只列清单，不反推像素。
- **行号栏背景 / 选区画笔未直读**：行号栏底色在 `GutterLineNumberMargin` 渲染时铺 `Palette.GutterBackground`，边栏本身无画刷属性可直读；编辑器选区画笔沿用 AvaloniaEdit 默认，未在本批挂专用 token。两项现由既有 `ParityEditorStateForTest` 明细与其它测试间接覆盖，本批无头断言未直接回读。
- **缩进参考线只断挂载与 token 透明度**：渲染器直接画 `Palette.IndentGuide`，无头侧不逐像素读其画线色；挂载存在与 token alpha 已断言，画线颜色未做像素级回读。
- **语言断言只覆盖空态标题 / 历史面板标题**：其它 i18n 位置的热刷新由 P2-10 与 `docs/i18n-hardcoded-debt.md` 覆盖，本批不重复。
- **未改任何 token 取值**：实测画刷与 `ui-tokens.md` 登记 token 一致，未发现实现与 token 偏差；若后续出现偏差，先判实现 bug 或列待裁定项，不为变绿去放宽断言或改 token。
