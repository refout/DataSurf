# 浅色主题视觉批次取证证据（按钮三态 / 浮层容器 / 结构树三态）

- 基线：`origin/main` = `dc22d22`；分支 `evidence/light-theme-batch`。
- 采集时间：2026-12-11；浅色主题（自检内 `ApplyLightThemeForTest()` 强制）；100% 缩放。
- 背景：深色口径此前已收口（按钮三态、最小宽 72、浮层阴影见 `artifacts/button-28-minwidth/` 与 `docs/evidence-button-splitter-bands.md`）；浅色侧此前只有一张浮层阴影采样，按钮三态与结构树选中态在浅色下从未采集。本批在浅色 Palette 下一次性补采这三组样本，实例回读画刷 / 几何 / 阴影常数，并与代码浅色声明口径逐项对照。

## 声明口径（浅色 Palette）

出处：`src/DataSurf.Desktop/Shell/Chrome/Palette.cs` 的 `Light` Scheme（145–178 行）；几何常数出自 `Tokens.cs`。

| 组别 | 态 | 声明值（键） |
| --- | --- | --- |
| 按钮 | 常态前景 | `Text #2B2F36`（`Palette.cs:152`） |
| 按钮 | 悬停 | 底 `RowHover #F2F6FC`（`Palette.cs:166`）、前景 `TextStrong #16191D`（`Palette.cs:153`） |
| 按钮 | 按下 | 底 `RowSelectedUnfocused #EAF3FF`（`Palette.cs:165`）、前景 `TextStrong #16191D` |
| 按钮 | 禁用前景 | `Muted #5F6672`（`Palette.cs:154`） |
| 浮层 | body / 边框 / 圆角 / 投影 | body `SurfaceAlt #F6F7F9`（`Palette.cs:148`）、边框 `Border #DDE1E6`（`Palette.cs:150`）1px、圆角 `OverlayRadius=4`、投影 OffsetX=0 / OffsetY=4 / Blur=12 / 黑 A=90 |
| 结构树 | 焦点选中 | `RowSelected #A6D2FF`（`Palette.cs:164`） |
| 结构树 | 失焦选中 | `RowSelectedUnfocused #EAF3FF`（`Palette.cs:165`） |
| 结构树 | 悬停 | `RowHover #F2F6FC`（`Palette.cs:166`） |

- 浮层圆角与投影常数：`SplitterStyles.OverlayRadius=Tokens.RadiusBrand=4`、`ShadowOffsetY=Tokens.Space2=4`、`ShadowBlur=Tokens.Space5=12`（`SplitterStyles.cs:20,23,26,86-93`）；阴影为固定黑色，不随主题切换。
- 树三态落点：`src/DataSurf.Desktop/Schema/Tree/SchemaTree.RowState.cs` 的 `ApplyRowState`——选中且持焦点刷 `RowSelected`，选中失焦刷 `RowSelectedUnfocused`，未选中悬停刷 `RowHover`。

## 采集方式与帧来源

- 自检 harness：`src/DataSurf.Desktop.SelfChecks/Shell/Evidence/LightThemeEvidenceSelfCheck.cs`，门控 `DS_UI_LIGHT_BATCH=1`；样本控件挂在真实开窗上，几何、画刷实例、阴影常数回读到 `geometry.txt`。
- 启动与量测：`tools/run-light-batch.ps1`（清 bin/obj → 构建 → 开窗 → 截屏 → 调量测脚本）、`tools/measure_light_batch.py`（对帧像素扫描，几何定位取自 `geometry.txt` 回读，不把声明值当实测值）。
- 帧来源标记在 `geometry.txt` 的 `capture=` 行：
  - `capture=screen`：OS 层 `CopyFromScreen` 真实截屏（首选链路）。
  - `capture=offscreen-rtb`：本轮会话屏幕 DC 取不到（`GetDC(NULL)` 句柄无效、`CopyFromScreen` 返回句柄错误，3 次重试均失败），harness 用 `RenderTargetBitmap` 把真实开窗渲成兜底帧。离屏帧取不到外延阴影，本轮只量控件本体色带；presenter 底色与字形前景在该帧内正常落盘。
- 产物目录：`artifacts/light-theme-batch/`。

## 产物清单

| 文件 | 内容 |
| --- | --- |
| `artifacts/light-theme-batch/evidence-window.png` | 取证开窗整帧（本轮为 RTB 兜底帧，760×720） |
| `artifacts/light-theme-batch/btn-normal.png` | 常态文本按钮裁片 |
| `artifacts/light-theme-batch/btn-hover.png` | 悬停文本按钮裁片 |
| `artifacts/light-theme-batch/btn-pressed.png` | 按下文本按钮裁片 |
| `artifacts/light-theme-batch/btn-disabled.png` | 禁用文本按钮裁片 |
| `artifacts/light-theme-batch/overlay-shadow-light.png` | 浮层容器裁片（外延阴影未采，见下） |
| `artifacts/light-theme-batch/tree-focused.png` | 树焦点选中分态帧 |
| `artifacts/light-theme-batch/tree-unfocused.png` | 树失焦选中分态帧 |
| `artifacts/light-theme-batch/tree-hover.png` | 树悬停分态帧 |
| `artifacts/light-theme-batch/geometry.txt` | 控件屏幕 / 窗口相对坐标、实例与 presenter 画刷、阴影常数回读、浅色声明值 |
| `artifacts/light-theme-batch/measurements.txt` | 像素扫描结果与逐项判定（OVERALL=PASS） |

## 实测值（浅色）

### 按钮三态

| 态 | 样本 | 实测值 | 声明值 | 最大通道差 | 判定 |
| --- | --- | --- | --- | --- | --- |
| 常态 | `OK` | 前景 `#2B2F36` | `Text #2B2F36` | 0 | PASS（容差 8） |
| 悬停 | `Apply` | presenter 填充 `#F2F6FC`；前景 `#1E1E1F` | 底 `RowHover #F2F6FC`、前景 `TextStrong #16191D` | 底 0 / 前景 8 | PASS（前景 Δ8 临界，见下） |
| 按下 | `Apply` | presenter 填充 `#EAF3FF`；前景 `#1D1E1F` | 底 `RowSelectedUnfocused #EAF3FF`、前景 `TextStrong #16191D` | 底 0 / 前景 7 | PASS（容差 8） |
| 禁用 | `Disabled` | 字形前景 `#5F6672`；根 / presenter / TextBlock 前景回读均 `#5F6672 A=255`，不透明度 1.0 | `Muted #5F6672` | 0 | PASS（容差 8） |

- 悬停 / 按下前景实测略偏亮（Δ8 / Δ7），落在容差 8 临界；实例回读前景为 `#16191D A=255`（`TextStrong` 单例），偏差来自离屏帧字形抗锯齿边缘取色，不记为口径差异。
- 回读交叉印证：悬停 / 按下 presenter 底色实例、禁用根 / presenter / TextBlock 前景实例均为对应 `Palette` 单例，非主题默认画刷。

### 浮层容器

| 项目 | 实测 / 回读 | 声明值 | 差 | 判定 |
| --- | --- | --- | --- | --- |
| body 底色 | 填充 `#F6F7F9` A=255 | `SurfaceAlt #F6F7F9` | 0 | PASS（容差 8） |
| 边框 | `#DDE1E6` A=255，厚度 1.0,1.0,1.0,1.0 | `Border #DDE1E6`，1px | 0 | 回读一致 |
| 圆角 | `4.0` | `OverlayRadius=4` | 0 | 回读一致 |
| 投影常数 | OffsetX=0.0 / OffsetY=4.0 / Blur=12.0 / 黑 `#000000` A=90 | 0 / 4 / 12 / 黑 A=90 | 0 | 回读一致 |
| 外延羽化阴影 | 未测量（`capture=offscreen-rtb`；离屏 RTB 不画羽化外圈） | OffsetY=4 / Blur=12 / A=90 | — | 仍未采集（离屏帧限制，理由见下） |

### 结构树三态

| 态 | 实测 / 回读 | 声明值 | 最大通道差 | 判定 |
| --- | --- | --- | --- | --- |
| 焦点选中 | 行画刷 `#A6D2FF` A=255 | `RowSelected #A6D2FF` | 0 | 回读一致（像素旁证受限，见下） |
| 失焦选中 | 行画刷 `#EAF3FF` A=255 | `RowSelectedUnfocused #EAF3FF` | 0 | 回读一致（像素旁证受限） |
| 悬停 | 行画刷 `#F2F6FC` A=255 | `RowHover #F2F6FC` | 0 | 回读一致（像素旁证受限） |

## 像素帧受限说明（如实标注，未伪造）

- 本轮 OS 截屏链路不可用，全部帧来自离屏 `RenderTargetBitmap`。控件本体（按钮色带、浮层 body、树行画刷）可在该帧内落盘并回读；外延羽化阴影离屏 RTB 不绘制外圈，故未采像素外延，仅回读投影常数。
- 树分态帧由独立开窗渲染，在无头会话中按内容 Measure 尺寸落位（帧 700×56），分态行坐标与帧内布局对应不完整；悬停行（第三行）存在越界。因此树三态结论以 `geometry.txt` 的实例画刷回读为准，离屏分态帧只作旁证，不据此下独立像素结论。
- 悬停 / 按下前景的临界通道差取自离屏帧字形边缘，实例回读前景为 `TextStrong` 单例；如需像素级前景复核，待屏幕 DC 可用后重采真实屏帧。

## 样式冲突与修正登记

- 扫描范围：`ButtonStyles.cs`、`SchemaTree.RowState.cs`、`SplitterStyles.cs`、`MenuStyles.cs`。裸 hex 只出现在 `Palette.cs`（主题数值定义处）；按钮 / 树 / 浮层样式链均绑 `Palette` 键，未发现写死深色 hex 而非 `Palette` 键的冲突项。
- 本批**未改任何产品样式画刷**，不存在「把写死 hex 换成 `Palette` 键」的改前 / 改后变更；也未把声明色值改成实测色值。
- 既有无头断言继续覆盖画刷引用：`ButtonSpecHeadlessTests.cs`（悬停 `RowHover`、按下 `RowSelectedUnfocused`、禁用 `Muted`）、`TreeRowStatesHeadlessTests.cs`（焦点选中 / 失焦选中 / 悬停三态画刷引用一致且互异）、`SplitterStylesHeadlessTests.cs`（浮层圆角与投影常数）。这些断言引用 `Palette` 单例，主题切到浅色后实例即浅色值；本批未新增无头断言。

## 复跑步骤

```powershell
# 仓库根目录；同一时刻只允许一个 smoke/构建在跑
pwsh -NoProfile -File tools/run-light-batch.ps1
# 产物落在 artifacts/light-theme-batch/，measurements.txt 末尾 OVERALL=PASS/FAIL
```

前置条件：Debug 构建出 `src/DataSurf/bin/Debug/net11.0/DataSurf.exe`；门控变量 `DS_UI_SHOT`（自检入口）、`DS_UI_LIGHT_BATCH=1`、`DS_UI_HOLD=1`、`DS_UI_LIGHT_BATCH_OUT` 由脚本自动设置。量测脚本可单独复跑：`python tools/measure_light_batch.py --outdir artifacts/light-theme-batch`。

## 边界与未做项

- 本轮只采浅色主题；深色三态 / 树态以既有批次归档为准，本批不重复采集。
- 浅色浮层外延羽化阴影像素带未采（离屏 RTB 限制）；树三态离屏分态帧布局未完整落位，像素旁证受限。
- 常态按钮填充归属、选中态（`:checked` / 柔选底）未在本轮接线或采样。
- 未触碰：`Settings/Pages/*` 业务逻辑、`SettingsWindow*`、`SchemaTree*` 结构逻辑（树选中色属样式可动范围，本批仅回读未改色）、`ConnectDialog.TestHooks.cs`。
