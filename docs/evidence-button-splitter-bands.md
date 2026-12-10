# 按钮 / 纯图标按钮 / 浮层阴影残留像素带补采证据（#38 A1/A2/A3）

- 基线：`origin/main` = `78e0b80`；分支 `evidence/button-splitter-pixel-bands`。
- 采集时间：2026-12-11；深色主题（自检内 `ApplyDarkThemeForTest()` 强制）；100% 缩放。
- 采集方式：**真实开窗 + OS 层截屏**（`System.Drawing.CopyFromScreen`），不是离屏 `RenderTargetBitmap`。离屏宿主不画按钮模板根背景、外延阴影被控件 Bounds 裁掉、也没有真实指针注入，这三项此前在离帧上取不到色带（见 `artifacts/evidence-debt-41/debt.md` A1/A2/A3、`artifacts/pixel-review-38/review.md` #5/#6/#15）。
- 自检 harness：`src/DataSurf.Desktop.SelfChecks/Shell/Evidence/ButtonBandEvidenceSelfCheck.cs`，门控 `DS_UI_BUTTON_BAND=1`；只装配样本控件、开窗保活并回读几何，不写产品逻辑。
- 启动与量测：`tools/run-evidence-bands.ps1`（清 bin/obj → 构建 → 开窗 → 截屏 → 调量测脚本）、`tools/measure_evidence_bands.py`（对截屏像素扫描，几何定位取自 `geometry.txt` 回读，不把声明值当实测值）。
- 产物目录：`artifacts/evidence-buttons/`。

## 产物清单

| 文件 | 内容 |
| --- | --- |
| `artifacts/evidence-buttons/evidence-window.png` | 取证真实窗整帧 760×600（宿主背景 `#191A1C`） |
| `artifacts/evidence-buttons/text-button.png` | 文本按钮样本裁片 |
| `artifacts/evidence-buttons/icon-button-normal.png` | 纯图标按钮常态样本裁片 |
| `artifacts/evidence-buttons/icon-button-hover.png` | 纯图标按钮悬停样本裁片（露出 28×28 外框填充） |
| `artifacts/evidence-buttons/overlay-shadow.png` | 浮层 body 与外延阴影裁片（四周留 30px 余量） |
| `artifacts/evidence-buttons/geometry.txt` | 控件屏幕坐标 / 实例属性 / 画刷与阴影参数回读 |
| `artifacts/evidence-buttons/measurements.txt` | 像素扫描结果与逐项判定（OVERALL=PASS） |

## 1. 文本按钮像素带（复核 #5 / 债务 A1）

- 样本：`Content="OK"` 的默认 `Button`，走 `ButtonStyles` 文本按钮样式链；未在样本上覆写高度或宽度。
- 截图：`text-button.png`（整帧 `evidence-window.png`）。
- 量测方法：在回读边界邻域内扫描按钮填充外接框（深灰填充，区别于宿主背景与浅色字形）；字形墨框取浅色像素；内边距 = 墨框左/右缘到填充边的距离。
- 实测值：
  - 按钮填充外接框 **45×28 px**；高度 **28 px**（含上下边界像素），与声明 `Tokens.ButtonHeight=28` 一致（±1px）。
  - 横向内边距 左 **14 px** / 右 **13 px**，与声明 `Tokens.ButtonHorizontalPadding=12` 差 +2/+1，在 ±2px 容差内。
  - 实测宽 **45 px**，**小于**声明最小宽 `Tokens.ButtonMinWidth=72`。
- 与声明值差异：
  - 实例回读 `MinWidth=0.0`：`ButtonStyles.Register` 文本样式只挂了 `MinHeight=28`、`Padding=12,0`、`Foreground=Text` 三个 setter，**没有挂 `MinWidthProperty`**；`ButtonStyles.MinWidth` / `Tokens.ButtonMinWidth=72` 只是常量与设计口径，样式链路未强制。短标签样本因此按主题默认宽度铺开（45 px），未到 72 地板。
  - 连接对话框 footer 按钮另在 `ConnectDialog.cs` 显式 `MinWidth=88`、`Height=28`，属覆写路径，不在本样本内。
  - 按钮常态填充为 Fluent 主题默认深灰（采样 `#272729`），未取 `Palette` 内指定画刷；本轮只量几何，不判底色归属。
- 结论：**高度 28、横向内边距 12 已复核（像素）**；本批取证时**最小宽 72 未落地**（实测 45 px，差异如实登记，未把 72 填成实测值）。该待裁决项已由后续批次 `docs/evidence-button-minwidth.md` 裁定并接线：基文本按钮样式补挂 `MinWidthProperty=Tokens.ButtonMinWidth`，复测短标签样本外框 **72×28 px**、实例回读 `MinWidth=72.0`。

## 2. 纯图标按钮 28×28 像素带（复核 #6 / 债务 A2）

- 样本：`Class("icon")`，内容 `Icons.View("search", 16, Palette.Muted)`；另起一个同样本强制 `:pointerover` 伪类，用悬停填充露出外框。
- 截图：`icon-button-normal.png`、`icon-button-hover.png`。
- 量测方法：常态样本取图标墨框（`Palette.Muted` 灰字形）；悬停样本扫描 `RowHover #232528` 填充外接框作为外框。
- 实测值：
  - 悬停外框填充外接框 **28×28 px**，与声明 `Tokens.ButtonIconSquare=28` 一致（±1px）。
  - 图标布局盒回读 **16×16 px**，与声明 `Tokens.Icon=16` 一致；墨框 **11×11 px**（观察值：字形笔画外接框，不是 16px 占位盒，两者不混用）。
- 与声明值差异：外框方形、图标 slot 尺寸均一致；墨框小于 slot 属字形正常收缩，不记差异。
- 结论：**外框 28×28、图标 slot 16×16 已复核（像素 + 布局回读）**。

## 3. 浮层外延投影像素带（复核 #15 / 债务 A3）

- 样本：`SwitcherOverlay` 实例置 `IsVisible=true`，四周留 24px 余量，避免阴影贴窗缘被裁。
- 截图：`overlay-shadow.png`。
- 量测方法：先定位 body 内框（`#1E1F23`），再在 body 外接框之外扫描相对宿主背景变暗的像素；按上 / 左 / 右 / 下四个方向分别量外延连续带宽度。
- 实测值：
  - body 内框 **558×31 px**（回读 body `#1E1F23` A=255；readback 外框 560×33，差值为 1px 边框/圆角抗锯齿）。
  - 外延阴影：**上 0 px、左 5 px、右 5 px、下 9 px**；body 外阴影像素 4668；相对宿主背景 `#191A1C` 最大通道差 **8**。
- 与声明值对照：
  - 声明：body `#1E1F23`、圆角 4、阴影 `OffsetY=4`、`Blur=12`、黑 `A=90`（`SplitterStyles.ApplyOverlay` / `Tokens`）。
  - 阴影向下偏移（下 9 > 左右 5 > 上 0）与 `OffsetY=4` 的向下方向一致；`Blur=12` 的渐变在深色底上快速并入背景，侧/顶外延只量到 5px 以内，属暗底低对比衰减，不是阴影缺失。
  - 圆角 4 由样式回读锁定；本轮未单独对圆角做像素量角，沿用 #38 #14 的代理像素结论。
- 结论：**外延投影带已复核（像素）**——离屏时 `pixels=0 / max_alpha=0` 的裁剪问题在真实帧上不复现；四向外延宽度与最大对比度差如上，未按声明模糊半径反推像素宽度。

## 复跑步骤

```powershell
# 仓库根目录；同一时刻只允许一个 smoke/构建在跑
pwsh -NoProfile -File tools/run-evidence-bands.ps1
# 产物落在 artifacts/evidence-buttons/，measurements.txt 末尾 OVERALL=PASS/FAIL
```

前置条件：Debug 构建出 `src/DataSurf/bin/Debug/net11.0/DataSurf.exe`；门控变量 `DS_UI_SHOT`（自检入口）、`DS_UI_BUTTON_BAND=1`、`DS_UI_HOLD=1`、`DS_UI_BUTTON_BAND_OUT` 由脚本自动设置。量测脚本可单独复跑：`python tools/measure_evidence_bands.py --outdir artifacts/evidence-buttons`。

## 边界与未做项

- 本轮只采深色主题；浅色主题浮层阴影已在后续批次补采，见 `docs/evidence-button-minwidth.md` §4。
- 文本按钮常态底色归属（Fluent 默认 vs `Palette`）未在本轮判定；按下 / 禁用态色带已在后续批次实测并登记映射差异，见 `docs/evidence-button-minwidth.md` §2/§3。
- 未改 `src/` 产品代码：新增内容仅限 SelfChecks 门控自检类与其入口分支；`Settings/Pages/*`、`SettingsWindow*`、各 `*Styles.cs`、`Tokens.cs`、`SchemaTree*`、`ConnectDialog.TestHooks.cs` 均未触碰。
