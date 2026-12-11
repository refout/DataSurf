# P2-4 / P2-5 结果网格栅格矩阵（`artifacts/grid-raster/`）

本批一条 PR 同时收口 P2-4「网格 100% 基线缺失」与 P2-5 剩余的「深色结果网格 150/200 栅格绝对像素」。复刻 #249 已跑通的带数据网格采集链路，在 PG 探针库 `public.demo_event`（120 行）上补采浅色 100%、深色 100/150/200% 四帧，量测行高、表头、选中行底色与类型字形墨框；未采集项如实登记，不伪造。

## 1. 帧清单

| 帧 | 主题 | 缩放 | 场景 | 选中行 | 来源 |
| --- | --- | --- | --- | --- | --- |
| `light-100.png` | 浅色 | 100% | `public.demo_event` 120 行，含表头类型图标 | 首行 | 本批新采 |
| `dark-100.png` | 深色 | 100% | 同上 | 首行 | 本批新采 |
| `dark-150.png` | 深色 | 150% | 同上 | 首行 | 本批新采 |
| `dark-200.png` | 深色 | 200% | 同上，视口装下 11 行 | 首行 | 本批新采 |

既有引用（不重复采集）：类型图标与四档密度 24/28/32/36 见 `artifacts/grid-density/`；bytea `▣` 字形见 `artifacts/grid-bytea/`；100% 开放式基线帧见 `artifacts/grid-baseline/`。

## 2. 采集口径

- 门控变量：`DS_UI_RUN=1`、`DS_UI_OPEN=public/demo_event`、`DS_PROVIDER=postgres`、`DS_CONN` 指向 PG 探针库 `10.0.0.10:54321/datasurf_probe`、`DS_THEME=light|dark`、`DS_UI_OPEN_SELECT=1`（开窗落格后选中首行）、`DS_LANGUAGE=zh-CN`、`DS_UI_SKIP_RECOVERY=1`。
- 帧落盘：`DS_UI_SHOT` 指向各帧目标路径，宿主窗离屏 `RenderTargetBitmap`（`capture=offscreen-rtb`，本机屏幕 DC 句柄长期无效）。
- 缩放档：`ui.json` 的 `zoomPercent` 落 100/150/200；主题由 `DS_THEME` 覆盖。
- 隔离：真实 `%APPDATA%\DataSurf\ui.json` 与 `connections.json` 运行前备份到 `%TEMP%`，`finally` 原样还原；未改名、未移动、未持久覆盖。`connections.json` 备份-还原口径同既有网格链。
- 并发：同一时刻只跑一个 `DataSurf.exe`，不与其他线抢构建端口或探针连接；进程等自退，超时才强杀。
- 采集脚本：`tools/capture-grid-raster.ps1`；量测脚本：`tools/measure_grid_raster.py`；产物：`artifacts/grid-raster/{*.png,measurements.txt,geometry.txt,capture.txt}`。

## 3. 实测值（px 实测 / base-100 DIP 实测）

宿主窗离屏 RTB 按 96 DPI 渲染，1 渲染 px = 1 逻辑 px；base-100 DIP = 实测 px ÷ 缩放系数（100→1.0、150→1.5、200→2.0）。

| 帧 | 缩放 | 行内高 px | pitch px | 行内高 DIP | 声明行高 DIP | 表头标签墨高 px | 单元格墨高 px | 选中行底色 RGB |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| light-100 | 100% | 28.0 | 29.0 | 28.0 | 28 | 11.0 | 10.0 | (165, 210, 255) |
| dark-100 | 100% | 28.0 | 29.0 | 28.0 | 28 | 11.0 | 10.0 | (32, 65, 130) |
| dark-150 | 150% | 42.0 | 43.0 | 28.0 | 28 | 15.0 | 10.0 | (32, 65, 130) |
| dark-200 | 200% | 56.0 | 57.0 | 28.0 | 28 | 16.5 | 10.0 | (32, 65, 130) |

补充读数：

- 表头底边线 y：100% 帧 178，150% 帧 191，200% 帧 204。
- 表头标签墨高 base-DIP：100% 11.0、150% 10.0、200% 8.25；该值为笔画外接墨高，不等同字号 em。
- 行内高三档线性：28 → 42 → 56 px，对应系数 1.0 / 1.5 / 2.0；pitch = 行内高 + 1 px 边框。
- 选中行底色：浅色 `(165,210,255)`，深色 `(32,65,130)`，取首行带众数色。

## 4. 与 token / 代码声明对照

| 项 | 声明 DIP | 实测 | 对照结论 |
| --- | --- | --- | --- |
| 数据行高 | 28（`ResultGridView.RowHeight`） | 三档 base-DIP 均 28.0 | 一致，无偏差 |
| 表头高 | 26（`ResultGridView.BaseHeaderHeight`） | 表头整段边框到边框高度未做全自动边界识别；实测仅登记标签墨高 | 栅格净高未独立界定，不记差异 |
| 单元格字号 | 12（`ResultGridView.CellFontSize`） | 单元格墨高恒 10 px（三档检测带内） | 观察项，见 §5 |
| 类型字形字号 | 9（`BaseTypeGlyphFontSize`） | 五类字形墨框中位 5.5–6×7 px（`grid-density/` 既有结论）；本批 100% 帧小簇检测受漏斗字形干扰 | 槽未上漆、栅格不可见；墨框为笔画范围，不等同字号 em |
| 类型图标槽 | 12（`HeaderIconMetrics.IconBoxSize`） | 槽只定点击热区、不上漆 | 栅格不可见，与既有结论一致 |

量测值全部来自栅格边界线、墨带与墨框，未向 token 取值靠拢；声明值未被改成实测值。

## 5. 需修 / 观察项

### 需修

本批未发现必须改代码的网格几何偏差。行高三档线性、无半像素发虚，选中行底色在浅深两主题均正常落格。

### 观察项

1. 单元格墨高在三档检测带内恒为 10 px，未见随系数放大；疑为检测带纵向裁切所致，需字段级 Bounds 回读复核，暂不判为缺陷。
2. 150% / 200% 帧表头类型字形墨框自动聚类未收敛，混入排序漏斗竖线；高缩放档字形墨框待更稳的分割判据。100% 帧字形口径以 `grid-density/` 五类样本为准。
3. 表头整段边框到边框高度未独立界定；本批仅登记标签墨高，表头净高仍依赖既有无头回读 26.0。
4. 类型药丸（类型标签 chip）在附件网格本体未渲染，宽高未取到；单元格水平内边距未在本批做稳定墨量测量。

## 6. 未采集项与原因

- 三档密度（紧凑 / 默认 / 宽松）帧：既有 `grid-density/` 已覆盖深色 100% 四档 24/28/32/36，本批不重复采。
- 浅色 150% / 200% 网格帧：不在本批范围。
- 连接弹窗内网格帧：不在本批范围。
- DG 2026.3 网格绝对像素外部对照：外部不具备环境，不反推代码值。
- 真实 Win11 会话 system/solid 材质对照：本 RDP 会话回退纯色、不可区分，留待真实桌面会话。

## 7. 落点与自检钩子

- 自检链路新增 `DS_UI_OPEN_SELECT=1` 门控：开窗落格后取当前文档的 `ActiveGrid`（`table.Grid`），等待首行落格后选中首行，便于整行选中态入帧。落点 `src/DataSurf.Desktop.SelfChecks/App/App.SelfChecks.Grid.cs`；仅自检链路调用，不影响生产行为。
- 修复要点：外壳壳层 `_grid` 是空壳，真实可见网格在 `table.Grid`；早期 `DebugGoToRow` 作用于壳层 `_grid`，选中态不落格，故钩子改走 `CurrentGridForTest`（`ActiveGrid`）。

## 8. 门禁与偏好文件校验

- Release 构建：0 错误 0 警告。
- `dotnet test` 全量：1453 通过，0 失败（基线 1453 一致）。
- `dotnet format --verify-no-changes`：退出 0。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 真实 `ui.json`：4668 字节，SHA256 前缀 `E4453C0EC92C6436`，采集前后复核未变。
