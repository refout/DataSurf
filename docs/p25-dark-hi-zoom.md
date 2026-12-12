# P2-5 深色高缩放档补帧矩阵

## 1. 任务与基线

- 任务：收口 P2-5「深色 150/200 不全」——补深色主窗高缩放档帧，以及设置五页深色 150/200 帧。
- 基线：`origin/main` `8042e45`；合并上游 `41fb91b`（#271 缩放作用域边界断言）与 `65873b7`（#272 落盘根隔离）。
- 工作树：`DataSurf-wt2/p25-dark-hi`；分支 `evidence/p25-dark-hi-zoom`。
- 复用链路：`artifacts/zoom-125/`（#268）采集 / 量测口径；主窗走 `DS_UI_SMOKE2` sqlite 链，设置页走 `DS_UI_SETTINGS1` 链。未另造 UI 组合。

## 2. 采集口径

- 采集来源：`capture=offscreen-rtb`（RenderTargetBitmap 离屏渲染；本机屏幕 DC 长期不可用，`CopyFromScreen` 句柄无效，RDP 重定向桌面无法截屏）。
- 主窗帧：真实 `zoomPercent=100/150/200`，底板 `windowMaterial=solid`；另采一张 `system` 底板 100% 对照。
- 设置页帧：`RenderTargetBitmap` 分辨率放大，`DS_UI_SETTINGS1_SCALE=1.5/2.0`；控件按 100% 逻辑尺寸排版，位图放大口径（设置窗 / 对话框不接 `ZoomPercent` 重排，属设计约束，见 `docs/zoom-percent-wiring.md`）。
- 门控变量、未采集项与校验记录：`artifacts/zoom-dark-hi/capture.txt`。

## 3. 已采帧清单（14 张）

### 3.1 主窗（1440×900，真实 zoomPercent）

| 帧 | zoomPercent | 底板 | 树节点行 | 行距中位 px | 行距中位 DIP | 标签墨框中位 px |
| --- | --- | --- | --- | --- | --- | --- |
| `main-dark-solid-100.png` | 100 | solid | 10 | 24.5 | 24.5 | 12.0 |
| `main-dark-solid-150.png` | 150 | solid | 10 | 36.0 | 24.0 | 18.0 |
| `main-dark-solid-200.png` | 200 | solid | 11 | 47.75 | 23.88 | 22 |
| `main-dark-system-100.png` | 100 | system | 10 | 24.5 | 24.5 | 12.0 |

- 行距随缩放档线性放大：100→150 系数 1.47、100→200 系数 1.95；换算回 DIP 后三档均落在 24 DIP 附近，与 #34 树行高代码基线 `BaseRowHeight=24` 一致。
- 标签墨框：100% 12.0 px，150% 18.0 px，200% 22 px，随系数放大；200% 末行存在 2 px 噪声簇（空态提示文字碎片），中位已排除主导行。
- `system` 与 `solid` 两张 100% 帧行距、墨框中位数完全一致：本会话为 RDP 重定向桌面，Mica/Acrylic 不可用，`system` 回退为纯色，逐像素不可区分。

### 3.2 设置五页（RTB 放大，深色）

| 帧 | RTB 档 | 尺寸 | 标签行距中位 px | 行距中位 DIP | 标签墨框中位 px |
| --- | --- | --- | --- | --- | --- |
| `settings-editor-dark-150.png` | 1.5 | 1380×990 | 69.0 | 46.0 | 20 |
| `settings-data-sources-dark-150.png` | 1.5 | 1380×990 | 71.5 | 47.67 | 20.0 |
| `settings-sql-execution-dark-150.png` | 1.5 | 1380×990 | 75.75 | 50.5 | 20 |
| `settings-grid-export-dark-150.png` | 1.5 | 1380×990 | 75.0 | 50.0 | 19 |
| `settings-diagnostics-dark-150.png` | 1.5 | 1380×990 | 73.25 | 48.83 | 20 |
| `settings-editor-dark-200.png` | 2.0 | 1840×1320 | 104.0 | 52.0 | 23 |
| `settings-data-sources-dark-200.png` | 2.0 | 1840×1320 | 74.5 | 37.25 | 23.0 |
| `settings-sql-execution-dark-200.png` | 2.0 | 1840×1320 | 101.5 | 50.75 | 23 |
| `settings-grid-export-dark-200.png` | 2.0 | 1840×1320 | 98.5 | 49.25 | 23.0 |
| `settings-diagnostics-dark-200.png` | 2.0 | 1840×1320 | 93.5 | 46.75 | 23.0 |

- 设置页行距簇把分组标题、副标题、字段标签混在一起，表中中位是混合行间距，不是纯字段标签行距；字段级纯行距需控件逻辑 Bounds 回读，本批未做。
- 墨框：150% 中位 19–20 px，200% 中位 23 px，约为 100% 墨框 11–12 px 的位图放大结果，与设置页字号固定、不按 `ZoomPercent` 重排的口径一致。
- 逐簇坐标与行距清单：`artifacts/zoom-dark-hi/geometry.txt`；逐页像素统计：`measurements.txt`。

## 4. 未采集项与原因

1. **连接弹窗深色 150/200**：本批未重采。库内既有帧已覆盖 `artifacts/ui-datasource/` 五页（general / options / advanced / schemas / security）dark-150 / dark-200。
2. **system / solid 可区分材质对照**：本 RDP 会话回退纯色，两帧不可区分；可区分的 Mica/Acrylic 对照需真实 Win11 会话。
3. **深色结果网格 150/200 绝对像素**：smoke2 链结果区为空（无打开的查询 / 结果集），未采网格行高、表头与图标槽帧；主窗树行高已量，网格栅格绝对像素仍缺。
4. **appearance / keymap 两页深色 150/200**：既有帧在 `artifacts/ui-settings/`，本批不重复。

## 5. 真实偏好文件校验

采集前后对 `%APPDATA%\DataSurf\ui.json` 做字节与 SHA256 校验：

- 采集前 / 采集后：4668 字节，SHA256 前缀 `E4453C0EC92C6436299B6FF6A95728...`。
- 未改名、未移动、未覆盖；临时备份仅存于 `%TEMP%`，跑完即删。

## 6. 门禁结果（合并 #271 后实测）

- Release 构建：0 错 0 警。
- `dotnet test DataSurf.slnx -c Release`：1453 通过 / 0 失败 / 0 跳过。
- `dotnet format DataSurf.slnx --verify-no-changes`：exit 0。
- `pwsh tools/check-encoding.ps1`：0 违规，exit 0。

## 7. 边界与遗留

- 本批未改产品样式、生产逻辑与既有测试，未新增无头断言。
- 剩余：深色结果网格 150/200 绝对像素、真实 Win11 会话材质对照、设置页字段级纯行距 Bounds 回读；DG 2026.3 网格外部对照仍缺（并入 P2-1 / §5.5）。
