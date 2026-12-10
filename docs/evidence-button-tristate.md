# 文本按钮悬停 / 按下 / 禁用三态画刷接线证据

- 基线：`origin/main` = `8249554`；分支 `fix/button-tristate-brushes`。
- 采集时间：2026-12-11；深色主题（自检内 `ApplyDarkThemeForTest()` 强制）；100% 缩放。
- 背景：#234 取证量出文本按钮链未绑态画刷——按下填充实测 `#272729` vs 声明 `#26303D`（通道差 20），禁用前景实测 `#6E6770` vs 声明 `#9A9EA6`（通道差 55），当时走 Fluent 主题默认色。本批把这两态连同悬停态在 `ButtonStyles` 文本链上真接线并重采像素。

## 接线落点

- 文件：`src/DataSurf.Desktop/Shell/Chrome/ButtonStyles.cs`。
- 文本按钮基类选择器（`OfType<Button>`，不带 `icon` 类）补齐三态：
  - 悬停：底色 `Palette.RowHover #232528`、前景 `Palette.TextStrong`；模板根 `Background` 与 `PART_ContentPresenter.Background` 同时刷。
  - 按下：底色 `Palette.RowSelectedUnfocused #26303D`、前景 `Palette.TextStrong`；模板根与 presenter 同时刷。
  - 禁用：前景 `Palette.Muted #9A9EA6`；除按钮根 `Foreground` 外，presenter 与内容 `TextBlock` 前景一并接 Muted。
- 纯图标按钮既有 `.icon` 态选择器更具体，画刷取同一批 `Palette` 实例，未改其几何与让位。
- 对话框 `dlg-link` 悬停显式重置透明底色 / 透明 presenter 底，避免全局悬停浅底漏到链接按钮（`ConnectDialog.Form.cs`）。
- 禁用态根因记录：主题在模板 presenter / `TextBlock` 上挂了半透明白前景 `#FFFFFF A=93`，只设按钮根 `Foreground` 透不下去；回读诊断显示根前景已是 Muted 而 presenter / TextBlock 仍是 `#FFFFFF A=93`，补 presenter 与 TextBlock 前景接线后字形才落到 Muted。

## 采集方式与帧来源

- 自检 harness：`src/DataSurf.Desktop.SelfChecks/Shell/Evidence/ButtonTristateEvidenceSelfCheck.cs`，门控 `DS_UI_TRISTATE=1`；样本控件挂在真实开窗上，几何与画刷实例回读到 `geometry.txt`。
- 启动与量测：`tools/run-button-tristate.ps1`（清 bin/obj → 构建 → 开窗 → 截屏 → 调量测脚本）、`tools/measure_button_tristate.py`（对帧像素扫描，几何定位取自 `geometry.txt` 回读，不把声明值当实测值）。
- 帧来源标记在 `geometry.txt` 的 `capture=` 行：
  - `capture=screen`：OS 层 `CopyFromScreen` 真实截屏（首选链路）。
  - `capture=offscreen-rtb`：本轮会话屏幕 DC 取不到（`GetDC(NULL)` 句柄无效、`CopyFromScreen` 返回句柄错误，3 次重试均失败），harness 用 `RenderTargetBitmap` 把真实开窗渲成兜底帧。离屏帧取不到外延阴影，本轮只量按钮色带；presenter 底色与字形前景在该帧内正常落盘。
- 产物目录：`artifacts/button-tristate/`。

## 产物清单

| 文件 | 内容 |
| --- | --- |
| `artifacts/button-tristate/evidence-window.png` | 取证开窗整帧（本轮为 RTB 兜底帧，716×560） |
| `artifacts/button-tristate/text-normal.png` | 常态文本按钮裁片（基线参照） |
| `artifacts/button-tristate/text-hover.png` | 悬停文本按钮裁片 |
| `artifacts/button-tristate/text-pressed.png` | 按下文本按钮裁片 |
| `artifacts/button-tristate/text-disabled.png` | 禁用文本按钮裁片 |
| `artifacts/button-tristate/geometry.txt` | 控件屏幕 / 窗口相对坐标、实例与 presenter 画刷、不透明度回读 |
| `artifacts/button-tristate/measurements.txt` | 像素扫描结果与逐项判定（OVERALL=PASS） |

## 实测值（深色）

| 态 | 样本 | 实测值 | 声明值 | 最大通道差 | 判定 |
| --- | --- | --- | --- | --- | --- |
| 常态 | `OK` | 填充 `#272729`（基线参照，未对声明填充比对）；前景 `#BBC8C3` | 前景 `Text #C5C8CE` | — | REVIEWED（基线记录） |
| 悬停 | `Apply` | presenter 填充 `#232528` | `RowHover #232528` | 0 | PASS（容差 8） |
| 按下 | `Apply` | presenter 填充 `#26303D` | `RowSelectedUnfocused #26303D` | 0 | PASS（容差 8） |
| 禁用 | `Disabled` | 字形前景 `#9A9EA6`（75 分位取字形核心像素）；根 / presenter / TextBlock 前景回读均 `#9A9EA6 A=255`，不透明度 1.0 | `Muted #9A9EA6` | 0 | PASS（容差 8） |

- 量测口径：填充取按钮区域内剔宿主背景与浅色字形后的中位色；禁用字形取亮度 70–175 灰带内 75 分位色，避免抗锯齿边缘把中位色拉向深色填充。
- 回读交叉印证：悬停 / 按下 presenter 底色实例、禁用根 / presenter / TextBlock 前景实例均为对应 `Palette` 单例（非主题默认画刷）。

## 无头回归

- `tests/DataSurf.Ui.Headless.Tests/ButtonSpecHeadlessTests.cs`：
  - 文本按钮悬停：presenter 底色引用等同 `Palette.RowHover`、前景 `TextStrong`。
  - 文本按钮按下：presenter 底色引用等同 `Palette.RowSelectedUnfocused`、前景 `TextStrong`。
  - 文本按钮禁用：根前景与 presenter 前景引用等同 `Palette.Muted`。
- 画刷实例引用断言只覆盖样式链落点；运行时像素态以本批真实帧为准。

## 复跑步骤

```powershell
# 仓库根目录；同一时刻只允许一个 smoke/构建在跑
pwsh -NoProfile -File tools/run-button-tristate.ps1
# 产物落在 artifacts/button-tristate/，measurements.txt 末尾 OVERALL=PASS/FAIL
```

前置条件：Debug 构建出 `src/DataSurf/bin/Debug/net11.0/DataSurf.exe`；门控变量 `DS_UI_SHOT`（自检入口）、`DS_UI_TRISTATE=1`、`DS_UI_HOLD=1`、`DS_UI_TRISTATE_OUT` 由脚本自动设置。量测脚本可单独复跑：`python tools/measure_button_tristate.py --outdir artifacts/button-tristate`。

## 边界与未做项

- 本轮只采深色主题；浅色文本按钮悬停 / 按下 / 禁用三态未重复采样。
- 选中态（`:checked` / 选中柔选底）未在本轮接线或采样。
- 常态按钮填充归属（Fluent 默认 vs `Palette` 指定画刷）未在本轮裁决；常态填充 `#272729` 仅作基线记录。
- 文本按钮最小宽 72 地板属另一在途 PR（#234），本批不改该几何口径；本批三态样式与其落地后互不冲突。
- 未触碰：`Settings/Pages/*`、`SettingsWindow*`、`MenuStyles`/`TabStyles`/`SplitterStyles`/`SpacingStyles`、`Tokens.cs`、`SchemaTree*`、`ConnectDialog.TestHooks.cs`。
