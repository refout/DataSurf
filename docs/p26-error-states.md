# P2-6 错误态多维帧矩阵（`artifacts/error-states/`）

本批一条 PR 收口 P2-6「错误态只有一维」：把连接失败态从四方言浅色单维扩到浅色 100/150/200、深色 150/200；新采网格执行失败（relation 缺失）与类型/值错误（非法字面量转换）浅深 100% 帧；新采编辑器静态诊断错误态浅深 100% 帧。每帧登记错误文案全文、错误前景/背景实测色、墨框与状态条红点；采不到的项如实登记，不用空网格或正常帧充数。

## 1. 帧清单

| 帧 | 分组 | 主题 | 缩放 | 触发 SQL / 场景 | 错误文案（帧内可见） |
| --- | --- | --- | --- | --- | --- |
| `failure-light-100.png` | 连接失败弹窗 | 浅色 | 100% | PG 探针库错密码测试连接 | `password authentication failed for user "postgres"` |
| `failure-light-150.png` | 连接失败弹窗 | 浅色 | 150% | 同上 | `password authentication failed for user "postgres"` |
| `failure-light-200.png` | 连接失败弹窗 | 浅色 | 200% | 同上 | `password authentication failed for user "postgres"` |
| `failure-dark-150.png` | 连接失败弹窗 | 深色 | 150% | 同上 | `password authentication failed for user "postgres"` |
| `failure-dark-200.png` | 连接失败弹窗 | 深色 | 200% | 同上 | `password authentication failed for user "postgres"` |
| `grid-rel-light-100.png` | 网格执行失败 | 浅色 | 100% | `select * from p26_no_such_table_xyz` | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-rel-dark-100.png` | 网格执行失败 | 深色 | 100% | 同上 | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-type-light-100.png` | 网格类型/值错误 | 浅色 | 100% | `select 'abc'::integer` | `invalid input syntax for type integer: "abc"` |
| `grid-type-dark-100.png` | 网格类型/值错误 | 深色 | 100% | 同上 | `invalid input syntax for type integer: "abc"` |
| `editor-diag-light-100.png` | 编辑器诊断 | 浅色 | 100% | `select * from p26_no_such_table_xyz`（不执行，静态诊断） | `当前连接里没有这个表`（气泡次行 `Ctrl+Alt+H 忽略此条`） |
| `editor-diag-dark-100.png` | 编辑器诊断 | 深色 | 100% | 同上 | `当前连接里没有这个表`（气泡次行 `Ctrl+Alt+H 忽略此条`） |

既有引用（不重复采集）：四方言浅色连接失败帧见 `artifacts/core-edge/ui-matrix-20261207/error/`（`error-mysql-light` / `error-postgres-light` / `error-sqlite-light` / `error-sqlserver-light`）；深色 100% 既有 `artifacts/ui-datasource/test-failure-dark-100.png`。

## 2. 采集口径

- 门控变量：弹窗组 `DS_UI_DLG2=1`、`DS_UI_DLG2_STATE=failure`、`DS_UI_DLG2_SHOT`、`DS_UI_DLG2_SCALE`；网格组 `DS_UI_RUN=1`、`DS_UI_SQL`、`DS_UI_OUTPUT_TAB=1`；编辑器组 `DS_UI_DIAGNOSTIC=1`（不执行 SQL）；公共 `DS_PROVIDER=postgres`、`DS_CONN` 指向 PG 探针库 `10.0.0.10:54321/datasurf_probe`、`DS_THEME=light|dark`、`DS_LANGUAGE=zh-CN`、`DS_UI_SKIP_RECOVERY=1`。
- 帧落盘：`DS_UI_SHOT` 指向各帧目标路径，宿主窗 / 弹窗离屏 `RenderTargetBitmap`（`capture=offscreen-rtb`，本机屏幕 DC 句柄不可用）。弹窗组宿主兜底帧落到临时 `_host-<name>.png`，`finally` 删除，避免覆盖弹窗位图。
- 缩放档：`ui.json` 副本 `zoomPercent` 落 100/150/200；主题由 `DS_THEME` 覆盖。150% / 200% 弹窗帧另用 `DS_UI_DLG2_SCALE` 控制弹窗位图缩放。
- 隔离：真实 `%APPDATA%\DataSurf\ui.json` 与 `connections.json` 运行前备份到 `%TEMP%`，`finally` 原样还原；未改名、未移动、未持久覆盖。采集后按字节数与 SHA256 复核。
- 并发：同一时刻只跑一个 `DataSurf.exe`，不与其他线抢构建端口或探针连接；进程等自退，超时才强杀。
- 采集脚本：`tools/capture-error-states.ps1`；量测脚本：`tools/measure_error_states.py`；产物：`artifacts/error-states/{*.png,measurements.txt,geometry.txt,messages.txt,capture.txt}`。

## 3. 实测色值与墨框（px 实测 / base-100 DIP）

宿主窗离屏 RTB 按 96 DPI 渲染，1 渲染 px = 1 逻辑 px；base-100 DIP = 实测 px ÷ 缩放系数（100→1.0、150→1.5、200→2.0）。红墨判定取与声明 Error 色距离 ≤40 的像素，橙色语法高亮不计入错误墨。

### 3.1 错误前景 / 背景色（ARGB 实测）

| 帧 | 组 | 主题 | 缩放 | 错误前景 RGB（实测） | 声明 Error RGB | 表面背景 RGB（实测） | 红墨像素数 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| failure-light-100 | dialog | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 243 |
| failure-light-150 | dialog | light | 150% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 559 |
| failure-light-200 | dialog | light | 200% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 1176 |
| failure-dark-150 | dialog | dark | 150% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 848 |
| failure-dark-200 | dialog | dark | 200% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 1674 |
| grid-rel-light-100 | grid | light | 100% | (194, 67, 54) | (192, 57, 43) | (255, 255, 255) | 217 |
| grid-rel-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 345 |
| grid-type-light-100 | grid | light | 100% | 未检出（0 像素） | (192, 57, 43) | (255, 255, 255) | 0 |
| grid-type-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 298 |
| editor-diag-light-100 | editor | light | 100% | (198, 75, 62) | (192, 57, 43) | (255, 255, 255) | 341 |
| editor-diag-dark-100 | editor | dark | 100% | (188, 81, 81) | (219, 92, 92) | (25, 26, 28) | 654 |

### 3.2 主墨簇墨框与状态条红点

| 帧 | 主墨簇 bbox (x0,x1,y0,y1) | 墨宽 px | 墨高 px | 墨高 DIP | 状态条红点 bbox |
| --- | --- | --- | --- | --- | --- |
| failure-light-100 | (17, 252, 580, 589) | 236 | 10 | 10.0 | — |
| failure-light-150 | (615, 743, 167, 579) | 129 | 413 | 275.3 | — |
| failure-light-200 | (34, 1884, 404, 1235) | 1851 | 832 | 416.0 | — |
| failure-dark-150 | (26, 379, 870, 885) | 354 | 16 | 10.7 | — |
| failure-dark-200 | (34, 514, 1160, 1180) | 481 | 21 | 10.5 | — |
| grid-rel-light-100 | (12, 70, 883, 893) | 59 | 11 | 11.0 | (12, 70, 883, 893) |
| grid-rel-dark-100 | (352, 616, 107, 121) | 265 | 15 | 15.0 | (12, 70, 883, 893) |
| grid-type-light-100 | 无红墨簇 | — | — | — | 无 |
| grid-type-dark-100 | (12, 241, 884, 895) | 230 | 12 | 12.0 | (12, 241, 884, 895) |
| editor-diag-light-100 | (457, 614, 120, 166) | 158 | 47 | 47.0 | — |
| editor-diag-dark-100 | (352, 616, 107, 166) | 265 | 60 | 60.0 | — |

### 3.3 错误控件现状（代码口径）

- 弹窗内联错误 `_error`：`FontSize=11`、`Foreground=Palette.Error`，初始 `IsVisible=false`（`Connections/Dialog/ConnectDialog.cs:226`）。失败详情在测试连接详情 Flyout 的 `_detailRows`（「错误」行），离屏 RTB 捕不到 Flyout 弹出体。
- 编辑器诊断气泡：背景 `Palette.Surface`、圆角 4、1px 边框 `Palette.Error`（警告态用 `Palette.Muted`）；正文 `FormattedText` 11.5 / `Palette.Text`，操作提示行 10.5 / `Palette.Faint`；错误锯齿下划线 `Palette.Error` 1.2px，警告虚线 `Palette.Muted`（`Editors/SqlDiagnosticOverlay.cs:70,112-144`）。
- 状态条：错误态 `_status.Foreground=Palette.Error`、`_statusDot.Fill=Palette.Error`；非错误态 `Palette.Muted` / `Palette.Success`（`Shell/Chrome/ShellWindow.Status.cs:418-422`）。
- 输出日志失败行：`失败：<message>` 整行走正文 Muted 色，未对「失败：」前缀或整行做错误色强调。

## 4. 与声明色对照偏差

| 项 | 声明 | 实测 | 偏差判定 |
| --- | --- | --- | --- |
| 弹窗错误前景（浅色） | `#C0392B` (192,57,43) | 三档 100/150/200 众数 (192,57,43) | 一致，无偏差 |
| 弹窗错误前景（深色） | `#DB5C5C` (219,92,92) | 150/200 众数 (219,92,92) | 一致，无偏差 |
| 网格错误前景（浅 rel） | (192,57,43) | (194,67,54)，Δ≈(2,10,11) | 抗锯齿混合偏差，非声明色偏离 |
| 网格错误前景（深 rel/type） | (219,92,92) | (219,92,92) | 一致 |
| 编辑器气泡错误前景 | (192,57,43) / (219,92,92) | 浅 (198,75,62)、深 (188,81,81) | 采样自边框/锯齿红墨与 Surface/Text 底色 AA 混合；气泡正文本身是 `Palette.Text`，错误色只落边框与下划线，不记为声明色偏差 |
| 错误带背景 | 产品代码无独立错误横幅填充 | 帧内表面众数色：浅 `#FFFFFF`、深 `#191A1C` | 观察项，见 §5；无独立横幅背景可测 |
| 错误带边框色 | 产品代码无独立错误横幅描边 | 未检出横幅边框 | 观察项；仅编辑器气泡有 1px Error 边框 |

量测值全部来自栅格红墨像素与表面众数色，未向 token 取值靠拢；声明值未被改成实测值。

## 5. 需修 / 观察项

### 需修（候选，本批未改生产行为，留待裁决）

1. **失败状态被异步就绪提示覆盖的时序窗口**：`grid-type-light-100` 帧实测执行失败后状态条回到绿色就绪提示（「已连接 · 打字即检查…」），错误文案只留在输出日志；对照同批 rel 帧与 type-dark 帧错误态保持住。建议失败态置位后不被后续会话就绪提示冲刷，或就绪提示不覆盖未消除的错误。
2. **输出日志失败行无错误色强调**：失败行整行 Muted，错误原文在日志里不显眼；对应 P2-6 原文「原文不被吞」。建议「失败：」前缀或整行走错误前景，长消息不被截断。
3. **弹窗失败详情仅在 Flyout**：内联错误区初始仅校验路径可见，失败详情依赖点开 Flyout；离屏 / 窄窗或 Flyout 未展开时用户看不到错误原文。是否让内联错误区常态承载失败文案，待产品裁决。

### 观察项

1. Flyout 离屏不可见：本批弹窗帧内联错误文案由自检钩子 `ShowInlineErrorForTest` 写入，属取证专用；产品失败详情仍在弹窗内 Flyout。
2. 当前 UI 无独立错误横幅（填充条 + 描边 + 操作按钮），错误带背景色、边框色没有可测对象；可点处理入口（重试 / 改连接 / 忽略）产品代码尚未提供。
3. 错误提示图标（感叹号）未在帧内检出独立绘制；状态条仅一枚圆点，弹窗错误区前无图标。
4. 字号差：弹窗内联错误 11、气泡正文 11.5 / 提示行 10.5；栅格墨高受抗锯齿影响，字号 em 未做字段级回读。
5. 高缩放弹窗帧主墨簇聚类可能混入侧边栏红色 UI 图标，bbox 仅作参考；可靠读数为前景/背景众数色与网格状态条红点。

## 6. 未采集项与原因

- 浅色网格 150% / 200% 错误态：不在本批范围。
- MySQL / SQL Server / SQLite / Redis 错误态帧：本批仅连 PG 探针库，其余方言探针错误链路未跑。
- 错误横幅与可点操作入口：产品代码尚无此控件，无帧可采。
- DG 2026.3 错误态像素外部对照：外部不具备 DataGrip 2026.3 环境，不反推代码值。
- 真实 Win11 会话 system/solid 材质对照：本 RDP 会话回退纯色、不可区分，留待真实桌面会话。

## 7. 落点与自检钩子

- `src/DataSurf.Desktop.SelfChecks/App/App.SelfChecks.Grid.cs`：`DS_UI_OUTPUT_TAB=1` 执行失败后切输出页签，回读 `ERR_STATUS=` / `ERR_OUTPUT=`；`DS_UI_DIAGNOSTIC=1` 先等会话与元数据快照落格，再跑 `RunDiagnosticsForTest()`、`ShowFirstDiagnosticTipForTest()`，回读 `DIAG_ERRORS=` / `DIAG_MSG=`。
- `src/DataSurf.Desktop/Shell/Editor/ShellWindow.TestHooks.cs`：`ShowFirstDiagnosticTipForTest()`（展开第一条诊断气泡）、`FirstErrorDiagnosticMessageForTest()`（取第一条 Error 诊断文案）。
- `src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Status.cs`：`StatusTextForTest` 回读状态栏文案。
- `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.TestHooks.cs`：`OpenDetailFlyoutForTest()`、`ShowInlineErrorForTest(string)`。
- `src/DataSurf.Desktop.SelfChecks/Connections/Dlg2SelfCheck.cs`：failure 分支取 `RunTestConnectionForTestAsync()` 结果，把 `failure.Error` 写入内联错误区入帧。
- 以上钩子均为自检 / 测试链路专用，产品代码不调用，不改变生产行为。

## 8. 门禁与偏好文件校验

- Release 构建：0 错误 0 警告。
- `dotnet test` 全量：1485 通过，0 失败（合并 #277 / #278 后；Core 701 / Ui.Tests 267 / Ui.Headless 344 / Contract 50 / Architecture 12 / SqlStructure 62 / MySql 25 / SqlServer 24；较本线起步基线 1469 增 16 条，均为他线并入的无头断言）。
- `dotnet format --verify-no-changes`：退出 0。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 真实 `ui.json`：4668 字节，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，采集前后复核未变。
