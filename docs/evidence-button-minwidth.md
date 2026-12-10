# 文本按钮最小宽 72 接线复核与遗留色带补采证据

- 基线：`origin/main` = `bb2ab15`；分支 `fix/button-min-width`。
- 采集时间：2026-12-11；深色 / 浅色两进程分开采（避免切换主题污染深色采样）；100% 缩放。
- 采集方式：**真实开窗 + OS 层截屏**（`System.Drawing.CopyFromScreen`），不是离屏 `RenderTargetBitmap`。几何定位取自 `geometry*.txt` 回读，像素带只对截屏扫描；实测值与声明值不一致时以实测为准并登记差异，未把声明值填成实测值。
- 自检 harness：`src/DataSurf.Desktop.SelfChecks/Shell/Evidence/ButtonMinWidthEvidenceSelfCheck.cs`，门控 `DS_UI_MINWIDTH=1`，主题由 `DS_UI_MINWIDTH_THEME=dark|light` 选择；只装配样本控件、开窗保活并回读几何，不写产品逻辑。
- 启动与量测：`tools/run-button-minwidth.ps1`（清 bin/obj → 构建 → 深色开窗截屏 → 浅色开窗截屏 → 调量测脚本）、`tools/measure_button_minwidth.py`（对两张截屏像素扫描）。
- 产物目录：`artifacts/button-28-minwidth/`。

## 背景与裁定

上一批 `docs/evidence-button-splitter-bands.md` §1 取证发现：`ButtonStyles` 文本按钮样式只挂了 `MinHeight=28`、`Padding=12,0`、`Foreground=Text`，**未挂 `MinWidthProperty`**；实例回读 `MinWidth=0`，短标签样本实测宽 45 px，而 `Tokens.ButtonMinWidth=72` 只是常量、样式链路未强制。该条留作待裁决。

本批裁定：**72 应当作为标准文本按钮的硬最小宽落地**。依据：

- `Tokens.ButtonMinWidth=72` 与 `ui-parity-plan.md` §9.3「底部按钮高 / 最小宽 28 / 72」是既定设计口径，不是可选建议；
- 未发现「靠内边距撑开即可、不需要最小宽」的反证；短标签按钮在低信息量文案下仍应保持 footer 动作按钮的统一可点宽度。

接线方式：在 `ButtonStyles` 基文本按钮样式上补 `Button.MinWidthProperty = Tokens.ButtonMinWidth`。窄控件在各自口径上让位，不继承该地板：

- `Class("icon")` 纯图标按钮：类样式早已 `MinWidth=0`；
- `Class("dlg-icon")` 对话框图标钮：类样式 `MinWidth=0`，栏内图标钮另在实例上显式 `MinWidth=32`（本地值优先于样式 setter）；
- `Class("dlg-link")` 对话框链接钮：类样式补 `MinWidth=0`，链接不占按钮宽度地板；
- 记忆键键帽（`MnemonicBookmarkWindow`）：实例 `Width=44`，探针实测 `MinWidth` 会把显式宽度夹到 72，故实例补 `MinWidth=0` 让位。

## 产物清单

| 文件 | 内容 |
| --- | --- |
| `artifacts/button-28-minwidth/evidence-window.png` | 深色取证窗整帧 716×560（宿主背景 `#191A1C`） |
| `artifacts/button-28-minwidth/evidence-window-light.png` | 浅色取证窗整帧 716×560（宿主背景 `#FFFFFF`） |
| `artifacts/button-28-minwidth/text-normal.png` | 常态文本按钮裁片 |
| `artifacts/button-28-minwidth/text-pressed.png` | 按下文本按钮裁片（强制 `:pressed` 伪类） |
| `artifacts/button-28-minwidth/text-disabled.png` | 禁用文本按钮裁片 |
| `artifacts/button-28-minwidth/overlay-shadow-light.png` | 浅色浮层 body 与外延阴影裁片 |
| `artifacts/button-28-minwidth/geometry.txt` / `geometry-light.txt` | 控件屏幕坐标 / 实例属性 / 画刷与阴影参数回读 |
| `artifacts/button-28-minwidth/measurements.txt` | 像素扫描结果与逐项判定（OVERALL=PASS） |

## 1. 文本按钮最小宽与常态像素带

- 样本：`Content="OK"` 的默认 `Button`，走 `ButtonStyles` 文本按钮样式链；未在样本上覆写高度或宽度。
- 截图：`text-normal.png`（整帧 `evidence-window.png`）。
- 量测方法：在回读边界邻域内扫描按钮填充外接框（深灰填充，区别于宿主背景与浅色字形）；宽度取填充外接框横向像素数，高度取纵向像素数。
- 实测值：
  - 填充外接框 **72×28 px**；实例回读 `MinWidth=72.0`、`MinHeight=28.0`、`Padding=12.0,0.0,12.0,0.0`。
  - 宽度 **72 px**，达到声明最小宽 72（上一批同口径样本为 45 px）；高度 **28 px**，与声明 `Tokens.ButtonHeight=28` 一致（±1px）。
  - 常态填充实测 **`#272729`**，对照声明参考 `#232528`（RowHover），最大通道差 **4**。
- 与声明值差异：常态填充仍取 Fluent 主题默认深灰，未绑定 `Palette` 指定画刷；色差 4 在低对比深灰区间内，归属问题继续挂起，本轮不判底色归属。
- 结论：**最小宽 72 已接线并像素复核**；高度 28 复核一致。

## 2. 文本按钮按下态色带

- 样本：`Content="Apply"`，自检内反射强制 `:pressed` 伪类。
- 截图：`text-pressed.png`。
- 量测方法：同常态，取填充区中位色。
- 实测值：按下填充实测 **`#272729`**，对照声明参考 `#26303D`（RowSelectedUnfocused），最大通道差 **20**。
- 与声明值差异：`ButtonStyles` 文本按钮链**没有绑定按下画刷**（悬停 / 按下 / 选中 / 禁用态覆盖只作用于纯图标按钮）；实测是 Fluent 主题按下默认色，与图标态 `#26303D` 不是同一支画刷。该映射缺口如实登记，本批未新增文本按钮态色绑定。
- 结论：**按下填充已实测**；与图标态参考色的归属差异登记在案。

## 3. 文本按钮禁用态前景色带

- 样本：`IsEnabled=false` 的 `Content="Disabled"` 按钮。
- 截图：`text-disabled.png`。
- 量测方法：在按钮区域内取中灰字形带（填充约 `#272729`、宿主背景 `#191A1C` 低于 70 亮度，活动文本高于 150 亮度；禁用字形落在 70–150 中灰带），取中位色。
- 实测值：禁用前景实测 **`#6E6770`**，对照声明参考 `#9A9EA6`（Muted），最大通道差 **55**。实例回读 `Foreground=#C5C8CE`（活动文本画刷未被样式改写），运行时禁用态由 Fluent 主题另行压暗。
- 与声明值差异：文本按钮样式未绑定禁用前景画刷，实测禁用色比 Muted 更暗；是否应改绑 `Palette.Muted` 属按钮态色归属裁决，本批只登记实测，不改动态色。
- 结论：**禁用前景已实测**；与 Muted 的映射差异登记在案。

## 4. 浅色主题浮层外延阴影

- 样本：`SwitcherOverlay` 实例置 `IsVisible=true`，浅色主题（`ApplyLightThemeForTest()`），四周留 18px 余量。
- 截图：`overlay-shadow-light.png`（整帧 `evidence-window-light.png`）。
- 量测方法：body 框以几何回读边界锚定（避免边缘抗锯齿把阴影行并进 body 框）；body 内取 `#F6F7F9` 中位色；body 框之外、相对白色宿主背景差异 ≥2 且亮度 150–252 的浅灰带记为阴影；亮度低于 150 的深色像素判为背后其他窗口污染，剔除并单独计数。
- 实测值：
  - body **560×33 px**，body 色 **`#F6F7F9`** A=255，圆角回读 4。
  - 外延阴影：**上 3 px、左 7 px、右 0 px、下 11 px**；body 外阴影像素 **6754**；剔除深色污染像素 **1683**；相对宿主背景最大通道差 **62**。
- 与声明值对照：声明 `OffsetY=4`、`Blur=12`、黑 `A=90`（`SplitterStyles.ApplyOverlay`）。阴影向下延伸最多（下 11 > 上 3），与 `OffsetY=4` 向下方向一致；浅色底对比高于深色底，外延带比深色帧更宽、更易辨认。右侧 0 px 受样本浮层宽度接近宿主可用宽度限制，不代表右侧无阴影。
- 结论：**浅色浮层外延投影带已复核（像素）**。

## 复跑步骤

```powershell
# 仓库根目录；同一时刻只允许一个 smoke/构建在跑
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-button-minwidth.ps1 -TimeoutSeconds 60
# 产物落在 artifacts/button-28-minwidth/，measurements.txt 末尾 OVERALL=PASS/FAIL
```

量测脚本可单独复跑：`python tools/measure_button_minwidth.py --outdir artifacts/button-28-minwidth`。前置条件：Debug 构建出 `src/DataSurf/bin/Debug/net11.0/DataSurf.exe`；门控变量 `DS_UI_SHOT`、`DS_UI_MINWIDTH=1`、`DS_UI_HOLD=1`、`DS_UI_MINWIDTH_THEME`、`DS_UI_MINWIDTH_OUT` 由脚本自动设置。

## 边界与未做项

- 文本按钮常态 / 按下 / 禁用三态的画刷归属（Fluent 默认 vs `Palette` 指定色）未在本批改绑；差异数值已逐项登记，留待按钮态色批次裁决。
- 选中态、悬停态文本按钮色带未采；浅色文本按钮三态未重复采样。
- 浅色浮层圆角 4 本轮仍未单独像素量角，沿用回读锁定与 #38 #14 代理结论。
- 本批改动范围：`ButtonStyles` 基文本按钮补 `MinWidthProperty`；`ConnectDialog.Form.cs` 的 `dlg-icon` / `dlg-link` 类样式让位 `MinWidth=0`；`MnemonicBookmarkWindow` 键帽实例 `MinWidth=0`；对应无头回归断言；自检 harness、启动 / 量测脚本与本证据文档。`Settings/Pages/*`、`SettingsWindow*`、`MenuStyles` / `TabStyles` / `SplitterStyles` / `SpacingStyles`、`Tokens.cs`、`SchemaTree*`、`ConnectDialog.TestHooks.cs` 均未触碰。
