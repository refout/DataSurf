# P2-6 错误态多维帧矩阵（`artifacts/error-states/`）

本批一条 PR 收口 P2-6「错误态只有一维」：把连接失败态从四方言浅色单维扩到浅色 100/150/200、深色 150/200；新采网格执行失败（relation 缺失）与类型/值错误（非法字面量转换）浅深 100% 帧；新采编辑器静态诊断错误态浅深 100% 帧。第二批补 MySQL / SQL Server / SQLite / Redis 各浅深 100% 连接失败帧，以及 PG 浅色网格 150% / 200% 的 relation 缺失与类型错误帧。第三批补 MySQL / SQL Server 网格执行错误（表不存在 + 类型/语法）浅深 100% 帧、SQLite 网格缺表错误浅深 100% 帧、PG 深色网格 150% / 200% relation 与类型错误帧；Redis 为命令控制台、无关系型 SQL 执行链路，判定不适用、不采帧。每帧登记错误文案全文、错误前景/背景实测色、墨框与状态条红点；采不到的项如实登记，不用空网格或正常帧充数。

## 1. 帧清单

| 帧 | 分组 | 主题 | 缩放 | 触发 SQL / 场景 | 错误文案（帧内可见） |
| --- | --- | --- | --- | --- | --- |
| `failure-light-100.png` | 连接失败弹窗 | 浅色 | 100% | PG 探针库错密码测试连接 | `password authentication failed for user "postgres"` |
| `failure-light-150.png` | 连接失败弹窗 | 浅色 | 150% | 同上 | `password authentication failed for user "postgres"` |
| `failure-light-200.png` | 连接失败弹窗 | 浅色 | 200% | 同上 | `password authentication failed for user "postgres"` |
| `failure-dark-150.png` | 连接失败弹窗 | 深色 | 150% | 同上 | `password authentication failed for user "postgres"` |
| `failure-dark-200.png` | 连接失败弹窗 | 深色 | 200% | 同上 | `password authentication failed for user "postgres"` |
| `failure-mysql-light-100.png` | 连接失败弹窗 | 浅色 | 100% | MySQL 探针错口令测试连接 | `Access denied for user 'root'@'10.0.0.25' (using password: YES)` |
| `failure-mysql-dark-100.png` | 连接失败弹窗 | 深色 | 100% | 同上 | `Access denied for user 'root'@'10.0.0.25' (using password: YES)` |
| `failure-sqlserver-light-100.png` | 连接失败弹窗 | 浅色 | 100% | SQL Server 探针错口令测试连接 | `Login failed for user 'sa'.` |
| `failure-sqlserver-dark-100.png` | 连接失败弹窗 | 深色 | 100% | 同上 | `Login failed for user 'sa'.` |
| `failure-sqlite-light-100.png` | 连接失败弹窗 | 浅色 | 100% | SQLite 指向不存在的目录路径 | `SQLite Error 14: 'unable to open database file'.` |
| `failure-sqlite-dark-100.png` | 连接失败弹窗 | 深色 | 100% | 同上 | `SQLite Error 14: 'unable to open database file'.` |
| `failure-redis-light-100.png` | 连接失败弹窗 | 浅色 | 100% | Redis 探针未开口令，指向关闭端口触发不可达 | `It was not possible to connect to the redis server(s). Error connecting right now. To allow this multiplexer to continue retrying until it's able to connect, use abortConnect=false in your connection string or AbortOnConnectFail=false; in your code.` |
| `failure-redis-dark-100.png` | 连接失败弹窗 | 深色 | 100% | 同上 | `It was not possible to connect to the redis server(s). Error connecting right now. To allow this multiplexer to continue retrying until it's able to connect, use abortConnect=false in your connection string or AbortOnConnectFail=false; in your code.` |
| `grid-rel-light-100.png` | 网格执行失败 | 浅色 | 100% | `select * from p26_no_such_table_xyz` | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-rel-dark-100.png` | 网格执行失败 | 深色 | 100% | 同上 | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-type-light-100.png` | 网格类型/值错误 | 浅色 | 100% | `select 'abc'::integer` | `invalid input syntax for type integer: "abc"` |
| `grid-type-dark-100.png` | 网格类型/值错误 | 深色 | 100% | 同上 | `invalid input syntax for type integer: "abc"` |
| `grid-rel-light-150.png` | 网格执行失败 | 浅色 | 150% | `select * from p26_no_such_table_xyz` | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-rel-light-200.png` | 网格执行失败 | 浅色 | 200% | 同上 | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-type-light-150.png` | 网格类型/值错误 | 浅色 | 150% | `select 'abc'::integer` | `invalid input syntax for type integer: "abc"` |
| `grid-type-light-200.png` | 网格类型/值错误 | 浅色 | 200% | 同上 | `invalid input syntax for type integer: "abc"` |
| `grid-rel-dark-150.png` | 网格执行失败 | 深色 | 150% | `select * from p26_no_such_table_xyz` | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-rel-dark-200.png` | 网格执行失败 | 深色 | 200% | 同上 | `relation "p26_no_such_table_xyz" does not exist` |
| `grid-type-dark-150.png` | 网格类型/值错误 | 深色 | 150% | `select 'abc'::integer` | `invalid input syntax for type integer: "abc"` |
| `grid-type-dark-200.png` | 网格类型/值错误 | 深色 | 200% | 同上 | `invalid input syntax for type integer: "abc"` |
| `grid-rel-mysql-light-100.png` | 网格执行失败 | 浅色 | 100% | `select * from p26_no_such_table_xyz` | `Table 'datasurf_probe.p26_no_such_table_xyz' doesn't exist` |
| `grid-rel-mysql-dark-100.png` | 网格执行失败 | 深色 | 100% | 同上 | `Table 'datasurf_probe.p26_no_such_table_xyz' doesn't exist` |
| `grid-type-mysql-light-100.png` | 网格类型/语法错误 | 浅色 | 100% | `select * from p26_no_such_table_xyz where` | `You have an error in your SQL syntax; check the manual that corresponds to your MySQL server version for the right syntax to use near '' at line 1` |
| `grid-type-mysql-dark-100.png` | 网格类型/语法错误 | 深色 | 100% | 同上 | `You have an error in your SQL syntax; check the manual that corresponds to your MySQL server version for the right syntax to use near '' at line 1` |
| `grid-rel-sqlserver-light-100.png` | 网格执行失败 | 浅色 | 100% | `select * from p26_no_such_table_xyz` | `Invalid object name 'p26_no_such_table_xyz'.` |
| `grid-rel-sqlserver-dark-100.png` | 网格执行失败 | 深色 | 100% | 同上 | `Invalid object name 'p26_no_such_table_xyz'.` |
| `grid-type-sqlserver-light-100.png` | 网格类型/值错误 | 浅色 | 100% | `select cast('abc' as int)` | `Conversion failed when converting the varchar value 'abc' to data type int.` |
| `grid-type-sqlserver-dark-100.png` | 网格类型/值错误 | 深色 | 100% | 同上 | `Conversion failed when converting the varchar value 'abc' to data type int.` |
| `grid-rel-sqlite-light-100.png` | 网格执行失败 | 浅色 | 100% | `select * from p26_no_such_table_xyz` | `SQLite Error 1: 'no such table: p26_no_such_table_xyz'.` |
| `grid-rel-sqlite-dark-100.png` | 网格执行失败 | 深色 | 100% | 同上 | `SQLite Error 1: 'no such table: p26_no_such_table_xyz'.` |
| `editor-diag-light-100.png` | 编辑器诊断 | 浅色 | 100% | `select * from p26_no_such_table_xyz`（不执行，静态诊断） | `当前连接里没有这个表`（气泡次行 `Ctrl+Alt+H 忽略此条`） |
| `editor-diag-dark-100.png` | 编辑器诊断 | 深色 | 100% | 同上 | `当前连接里没有这个表`（气泡次行 `Ctrl+Alt+H 忽略此条`） |

既有引用（不重复采集）：四方言浅色连接失败帧见 `artifacts/core-edge/ui-matrix-20261207/error/`（`error-mysql-light` / `error-postgres-light` / `error-sqlite-light` / `error-sqlserver-light`）；深色 100% 既有 `artifacts/ui-datasource/test-failure-dark-100.png`。

## 2. 采集口径

- 门控变量：弹窗组 `DS_UI_DLG2=1`、`DS_UI_DLG2_STATE=failure`、`DS_UI_DLG2_SHOT`、`DS_UI_DLG2_SCALE`；网格组 `DS_UI_RUN=1`、`DS_UI_SQL`、`DS_UI_OUTPUT_TAB=1`；编辑器组 `DS_UI_DIAGNOSTIC=1`（不执行 SQL）；公共 `DS_PROVIDER=postgres`、`DS_CONN` 指向 PG 探针库 `10.0.0.10:54321/datasurf_probe`、`DS_THEME=light|dark`、`DS_LANGUAGE=zh-CN`、`DS_UI_SKIP_RECOVERY=1`。
- 帧落盘：`DS_UI_SHOT` 指向各帧目标路径，宿主窗 / 弹窗离屏 `RenderTargetBitmap`（`capture=offscreen-rtb`，本机屏幕 DC 句柄不可用）。弹窗组宿主兜底帧落到临时 `_host-<name>.png`，`finally` 删除，避免覆盖弹窗位图。
- 缩放档：`ui.json` 副本 `zoomPercent` 落 100/150/200；主题由 `DS_THEME` 覆盖。150% / 200% 弹窗帧另用 `DS_UI_DLG2_SCALE` 控制弹窗位图缩放。
- 隔离：`DS_DATASURF_DATA_ROOT` 指向 `%TEMP%` 下的临时数据根，偏好 / 连接 / 历史 / 日志全部落临时目录，真实 `%APPDATA%\DataSurf\ui.json` 与 `connections.json` 不读不写；采集后校验临时根内确有 `ui.json` 落盘（证明开关生效），真实偏好文件按字节数与 SHA256 复核未变。
- 并发：同一时刻只跑一个 `DataSurf.exe`，不与其他线抢构建端口或探针连接；进程等自退，超时才强杀。
- 采集脚本：`tools/capture-error-states.ps1`；量测脚本：`tools/measure_error_states.py`；产物：`artifacts/error-states/{*.png,measurements.txt,geometry.txt,messages.txt,capture.txt}`。

## 3. 实测色值与墨框（px 实测 / base-100 DIP）

宿主窗离屏 RTB 按 96 DPI 渲染，1 渲染 px = 1 逻辑 px；base-100 DIP = 实测 px ÷ 缩放系数（100→1.0、150→1.5、200→2.0）。红墨判定取与声明 Error 色距离 ≤40 的像素，橙色语法高亮不计入错误墨。

### 3.1 错误前景 / 背景色（ARGB 实测）

| 帧 | 组 | 主题 | 缩放 | 错误前景 RGB（实测） | 声明 Error RGB | 表面背景 RGB（实测） | 红墨像素数 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| failure-light-100 | dialog | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 243 |
| failure-light-150 | dialog | light | 150% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 561 |
| failure-light-200 | dialog | light | 200% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 1177 |
| failure-dark-150 | dialog | dark | 150% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 848 |
| failure-dark-200 | dialog | dark | 200% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 1674 |
| grid-rel-light-100 | grid | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 533 |
| grid-rel-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 858 |
| grid-type-light-100 | grid | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 402 |
| grid-type-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 752 |
| editor-diag-light-100 | editor | light | 100% | (198, 75, 62) | (192, 57, 43) | (255, 255, 255) | 341 |
| editor-diag-dark-100 | editor | dark | 100% | (188, 81, 81) | (219, 92, 92) | (25, 26, 28) | 654 |
| failure-mysql-light-100 | dialog | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 274 |
| failure-mysql-dark-100 | dialog | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 349 |
| failure-sqlserver-light-100 | dialog | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 74 |
| failure-sqlserver-dark-100 | dialog | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 98 |
| failure-sqlite-light-100 | dialog | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 228 |
| failure-sqlite-dark-100 | dialog | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 290 |
| failure-redis-light-100 | dialog | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 614 |
| failure-redis-dark-100 | dialog | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 807 |
| grid-rel-light-150 | grid | light | 150% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 536 |
| grid-rel-light-200 | grid | light | 200% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 539 |
| grid-type-light-150 | grid | light | 150% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 408 |
| grid-type-light-200 | grid | light | 200% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 408 |
| grid-rel-dark-150 | grid | dark | 150% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 853 |
| grid-rel-dark-200 | grid | dark | 200% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 860 |
| grid-type-dark-150 | grid | dark | 150% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 752 |
| grid-type-dark-200 | grid | dark | 200% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 753 |
| grid-rel-mysql-light-100 | grid | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 588 |
| grid-rel-mysql-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 955 |
| grid-type-mysql-light-100 | grid | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 874 |
| grid-type-mysql-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 1546 |
| grid-rel-sqlserver-light-100 | grid | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 497 |
| grid-rel-sqlserver-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 841 |
| grid-type-sqlserver-light-100 | grid | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 620 |
| grid-type-sqlserver-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 1166 |
| grid-rel-sqlite-light-100 | grid | light | 100% | (192, 57, 43) | (192, 57, 43) | (255, 255, 255) | 505 |
| grid-rel-sqlite-dark-100 | grid | dark | 100% | (219, 92, 92) | (219, 92, 92) | (25, 26, 28) | 957 |

### 3.2 主墨簇墨框与状态条红点

| 帧 | 主墨簇 bbox (x0,x1,y0,y1) | 墨宽 px | 墨高 px | 墨高 DIP | 状态条红点 bbox |
| --- | --- | --- | --- | --- | --- |
| failure-light-100 | (17, 252, 580, 589) | 236 | 10 | 10.0 | — |
| failure-light-150 | (615, 743, 167, 579) | 129 | 413 | 275.3 | — |
| failure-light-200 | (34, 1884, 404, 1235) | 1851 | 832 | 416.0 | — |
| failure-dark-150 | (26, 379, 870, 885) | 354 | 16 | 10.7 | — |
| failure-dark-200 | (34, 514, 1160, 1180) | 481 | 21 | 10.5 | — |
| grid-rel-light-100 | (314, 639, 120, 618) | 326 | 499 | 499.0 | (12, 70, 883, 893) |
| grid-rel-dark-100 | (314, 639, 107, 620) | 326 | 514 | 514.0 | (12, 70, 883, 893) |
| grid-type-light-100 | (314, 719, 609, 620) | 406 | 12 | 12.0 | (12, 241, 884, 895) |
| grid-type-dark-100 | (352, 487, 111, 618) | 136 | 508 | 508.0 | (12, 241, 884, 895) |
| editor-diag-light-100 | (457, 614, 120, 166) | 158 | 47 | 47.0 | — |
| editor-diag-dark-100 | (352, 616, 107, 166) | 265 | 60 | 60.0 | — |
| failure-mysql-light-100 | (17, 314, 580, 589) | 298 | 10 | 10.0 | — |
| failure-mysql-dark-100 | (30, 314, 580, 589) | 285 | 10 | 10.0 | — |
| failure-sqlserver-light-100 | (17, 126, 580, 589) | 110 | 10 | 10.0 | — |
| failure-sqlserver-dark-100 | (17, 126, 580, 589) | 110 | 10 | 10.0 | — |
| failure-sqlite-light-100 | (32, 233, 580, 587) | 202 | 8 | 8.0 | — |
| failure-sqlite-dark-100 | (39, 233, 580, 587) | 195 | 8 | 8.0 | — |
| failure-redis-light-100 | (20, 979, 532, 589) | 960 | 58 | 58.0 | — |
| failure-redis-dark-100 | (20, 979, 532, 589) | 960 | 58 | 58.0 | — |
| grid-rel-light-150 | (89, 639, 120, 618) | 551 | 499 | 332.7 | (12, 70, 883, 893) |
| grid-rel-light-200 | (97, 639, 120, 618) | 543 | 499 | 249.5 | (12, 70, 883, 893) |
| grid-type-light-150 | (82, 114, 232, 892) | 33 | 661 | 440.7 | (12, 241, 884, 895) |
| grid-type-light-200 | (96, 157, 208, 895) | 62 | 688 | 344.0 | (12, 241, 884, 895) |
| grid-rel-dark-150 | (314, 639, 107, 620) | 326 | 514 | 342.7 | (12, 70, 883, 893) |
| grid-rel-dark-200 | (314, 639, 107, 620) | 326 | 514 | 257.0 | (12, 70, 883, 893) |
| grid-type-dark-150 | (352, 487, 111, 618) | 136 | 508 | 338.7 | (12, 241, 884, 895) |
| grid-type-dark-200 | (352, 487, 111, 618) | 136 | 508 | 254.0 | (12, 241, 884, 895) |
| grid-rel-mysql-light-100 | (314, 824, 120, 636) | 511 | 517 | 517.0 | (12, 70, 883, 893) |
| grid-rel-mysql-dark-100 | (352, 621, 107, 636) | 270 | 530 | 530.0 | (12, 70, 883, 893) |
| grid-type-mysql-light-100 | (384, 614, 120, 634) | 231 | 515 | 515.0 | (12, 70, 883, 893) |
| grid-type-mysql-dark-100 | (352, 669, 110, 636) | 318 | 527 | 527.0 | (12, 70, 883, 893) |
| grid-rel-sqlserver-light-100 | (12, 712, 120, 893) | 701 | 774 | 774.0 | (12, 70, 883, 893) |
| grid-rel-sqlserver-dark-100 | (35, 677, 107, 893) | 643 | 787 | 787.0 | (12, 70, 883, 893) |
| grid-type-sqlserver-light-100 | (12, 937, 625, 895) | 926 | 271 | 271.0 | (12, 413, 884, 895) |
| grid-type-sqlserver-dark-100 | (35, 572, 110, 895) | 538 | 786 | 786.0 | (12, 413, 884, 895) |
| grid-rel-sqlite-light-100 | (314, 802, 625, 634) | 489 | 10 | 10.0 | (12, 304, 884, 895) |
| grid-rel-sqlite-dark-100 | (352, 452, 107, 635) | 101 | 529 | 529.0 | (12, 304, 884, 895) |

### 3.3 错误控件现状（代码口径）

- 弹窗内联错误 `_error`：`FontSize=11`、`Foreground=Palette.Error`，初始 `IsVisible=false`（`Connections/Dialog/ConnectDialog.cs:226`）。失败详情在测试连接详情 Flyout 的 `_detailRows`（「错误」行），离屏 RTB 捕不到 Flyout 弹出体。
- 编辑器诊断气泡：背景 `Palette.Surface`、圆角 4、1px 边框 `Palette.Error`（警告态用 `Palette.Muted`）；正文 `FormattedText` 11.5 / `Palette.Text`，操作提示行 10.5 / `Palette.Faint`；错误锯齿下划线 `Palette.Error` 1.2px，警告虚线 `Palette.Muted`（`Editors/SqlDiagnosticOverlay.cs:70,112-144`）。
- 状态条：错误态 `_status.Foreground=Palette.Error`、`_statusDot.Fill=Palette.Error`；非错误态 `Palette.Muted` / `Palette.Success`。本线修复后错误态粘滞（见 §5 R1），异步就绪/刷新提示不覆盖。
- 输出日志失败行：`失败：<message>` 整行在本线修复后走 `Palette.Error` 前景（见 §5 R2）；成功/信息行保持 `Palette.Muted`。

## 4. 与声明色对照偏差

| 项 | 声明 | 实测 | 偏差判定 |
| --- | --- | --- | --- |
| 弹窗错误前景（浅色） | `#C0392B` (192,57,43) | 三档 100/150/200 众数 (192,57,43) | 一致，无偏差 |
| 弹窗错误前景（深色） | `#DB5C5C` (219,92,92) | 150/200 众数 (219,92,92) | 一致，无偏差 |
| 网格错误前景（浅 rel） | (192,57,43) | (192,57,43) | 一致，无偏差 |
| 网格错误前景（深 rel/type） | (219,92,92) | (219,92,92) | 一致 |
| 编辑器气泡错误前景 | (192,57,43) / (219,92,92) | 浅 (198,75,62)、深 (188,81,81) | 采样自边框/锯齿红墨与 Surface/Text 底色 AA 混合；气泡正文本身是 `Palette.Text`，错误色只落边框与下划线，不记为声明色偏差 |
| 错误带背景 | 产品代码无独立错误横幅填充 | 帧内表面众数色：浅 `#FFFFFF`、深 `#191A1C` | 观察项，见 §5；无独立横幅背景可测 |
| 错误带边框色 | 产品代码无独立错误横幅描边 | 未检出横幅边框 | 观察项；仅编辑器气泡有 1px Error 边框 |

量测值全部来自栅格红墨像素与表面众数色，未向 token 取值靠拢；声明值未被改成实测值。

## 5. 需修 / 观察项

### 已修（本线 PR，无头断言回归锁）

1. **R1｜失败态被异步就绪提示冲刷 —— 已修**。原现象：`grid-type-light-100` 帧执行失败后状态条回到绿色就绪提示（「已连接 · 打字即检查…」），错误文案只留在输出日志。修法（语义化，不靠延时/忽略后到事件）：`SetStatus` 增加粘滞标记 `_statusErrorSticky`；`error=true` 置位粘滞并写 Error 前景/圆点；粘滞期间所有 `error=false` 的就绪/刷新/信息提示直接拦截，不覆盖错误文案；只有下一次主动执行成功走 `SetStatusSuccess` 解除粘滞并写就绪态。
   - 回归断言（`tests/DataSurf.Ui.Headless.Tests/StatusStickyHeadlessTests.cs`）：
     - `FailureStatus_SetsErrorAndSticky`：失败后状态文本=失败文案、Error 语义、粘滞为真。
     - `ReadyEvent_AfterFailure_DoesNotOverwriteStickyError`：失败后紧接一次就绪/刷新提示，状态文本仍是失败文案、Error 与粘滞保持（R1 主回归锁）。
     - `SuccessfulExecution_ClearsStickyError`：下一次成功执行后粘滞解除、状态回到成功/就绪文本，证明不会永久卡死。
2. **R2｜失败行无错误色 —— 已修**。原现象：输出日志 `失败：…` 整行 Muted，错误原文不显眼。修法：`AppendOutput` 按 `失败：` 前缀分段写 `Run` 段落，失败行前景取既有 `Palette.Error` token（浅 `#C0392B` / 深 `#DB5C5C`），未新造颜色；成功/信息行仍为 `Palette.Muted`。
   - 回归断言：
     - `FailureRow_UsesErrorBrush_KeepsOriginalMessage`：最后一段前景画刷 `ReferenceEquals(Palette.Error)`，段落文本保留原始错误消息（未被截断/吞掉）。
     - `SuccessRow_KeepsMutedBrush`：成功行前景不是 Error 画刷，防误伤。
3. **R4｜Redis 不可达时连接/会话长挂，进程不退 —— 已修**。原现象：失败帧采到文案，但采集进程被 150s 超时强杀；自检日志显示检查已跑完、位图已落盘，进程却不退。根因有两层：① 初始连接默认 `ConnectRetry=3`，每次尝试按 `ConnectTimeout` 等待，不可达下重试叠加拉长挂起；② 连接抛错后工厂未持有/释放内部 `ConnectionMultiplexer`，其后台重连与心跳线程继续驻留进程。修法：`ConnectRetry=1`、`ConnectTimeout/SyncTimeout/AsyncTimeout=5000`、`AbortOnConnectFail=true`；失败路径 `CloseAsync()` 后 `Dispose()` 释放多路复用器的定时器与线程。实测：关闭端口 `127.0.0.1:1` 2.13s 抛 `Unreachable`，不可达地址 `10.0.0.10:63999` 2.52s 抛 `Unreachable`；详见 `docs/redis-connect-timeout.md`。
   - 回归断言（`tests/DataSurf.Providers.Redis.Tests/RedisProviderTests.cs`）：
     - `Descriptor_UsesRedisId_SoDialectResolves`：描述符标识/显示名/能力位静态契约。
     - `ClosedPort_FailsWithinTimeout_PrintsMeasuredElapsed`：关闭端口在 8s 阈值内抛错，实测耗时打印并断言上限。
     - `ClosedPort_ClassifiedUnreachable_InnerIsRedisConnectionException_AndHidesPassword`：归类 `Unreachable`、内层 `RedisConnectionException`、文案（含 ToString）不含明文口令。
     - `RealInstance_ConnectsAndPings_WhenConnectionProvided`：探针 `63791` 连接与 Ping 不受新超时配置影响（`DS_REDIS_CONN` 门控，未设则跳过）。

### 第三批｜网格错误态无头断言（取证锁，不改产品逻辑）

`tests/DataSurf.Ui.Headless.Tests/GridErrorStatesHeadlessTests.cs` 5 条 Fact，经 `HeadlessFixture.Session.Dispatch` 在内存模型回读：把帧内实测错误文案经 `AppendOutputForTest("失败：" + message)` 写入，断言原文保留进模型、失败行画刷 `ReferenceEquals(Palette.Error)`，并实测浅色 Error RGB `(192,57,43)`、深色 `(219,92,92)`；用例不连探针库。

- `MysqlMissingTable_UsesErrorBrush_KeepsMessage`：MySQL 缺表 `Table 'datasurf_probe.p26_no_such_table_xyz' doesn't exist`。
- `MysqlSyntaxError_UsesErrorBrush_KeepsMessage`：MySQL 1064 语法错误。探针非严格模式下 `select 1/0` 返回 NULL、cast 非数字回 0，不抛类型错误，故第二类以语法错误 `select * from p26_no_such_table_xyz where` 复现。
- `SqlServerInvalidObject_UsesErrorBrush_KeepsMessage`：SQL Server 缺表 `Invalid object name 'p26_no_such_table_xyz'.`。
- `SqlServerCastFailure_UsesErrorBrush_KeepsMessage`：SQL Server 类型转换 `Conversion failed when converting the varchar value 'abc' to data type int.`。
- `SqliteNoSuchTable_UsesErrorBrush_KeepsMessage`：SQLite 缺表 `SQLite Error 1: 'no such table: p26_no_such_table_xyz'.`。

### 未修（R3，留待产品裁决）

3. **R3｜弹窗失败详情仅在 Flyout —— 本线不动**。内联错误区初始仅校验路径可见，失败详情依赖点开 Flyout；离屏 / 窄窗或 Flyout 未展开时用户看不到错误原文。是否让内联错误区常态承载失败文案、是否补错误横幅与可点处理入口（重试 / 改连接 / 忽略），待产品设计裁决，本线只登记现状。

### 观察项

1. Flyout 离屏不可见：本批弹窗帧内联错误文案由自检钩子 `ShowInlineErrorForTest` 写入，属取证专用；产品失败详情仍在弹窗内 Flyout。
2. 当前 UI 无独立错误横幅（填充条 + 描边 + 操作按钮），错误带背景色、边框色没有可测对象；可点处理入口（重试 / 改连接 / 忽略）产品代码尚未提供。
3. 错误提示图标（感叹号）未在帧内检出独立绘制；状态条仅一枚圆点，弹窗错误区前无图标。
4. 字号差：弹窗内联错误 11、气泡正文 11.5 / 提示行 10.5；栅格墨高受抗锯齿影响，字号 em 未做字段级回读。
5. 高缩放弹窗帧主墨簇聚类可能混入侧边栏红色 UI 图标，bbox 仅作参考；可靠读数为前景/背景众数色与网格状态条红点。
6. Redis 不可达快速失败已随 R4 修复（见 §5 已修 R4）：连接只试一次、超时封顶 5s，失败释放多路复用器；实测耗时见 `docs/redis-connect-timeout.md`。
7. Redis 探针未开口令：错口令被服务端忽略，无法复现认证失败帧；本批 Redis 帧为不可达失败。弹窗类型下拉在离屏取证渲染中不随内部 provider 刷新显示名（MySQL / SQL Server / SQLite 同现象），属自检离屏渲染限制，内部会话与驱动均按对应方言建立。

## 6. 未采集项与原因

- SQLite 网格缺表错误帧已采（浅深 100%，临时库走真 SQL 链路）；Redis 为命令控制台、无关系型 SQL 执行 / 类型错误链路，把 SQL 误解析为 Redis 命令返回 `ERR wrong number of arguments for 'select' command`，属命令参数错误，判定链路不适用，不采帧。
- MySQL / SQL Server / SQLite 网格 150% / 200% 错误态仍缺；本批高缩放帧仅补 PG 浅色与深色网格。Redis 高缩放网格帧同样不适用。
- Redis 认证失败帧：探针未开口令，错口令被服务端忽略、连接可建立，复现不了认证失败；本批 Redis 帧指向关闭端口触发不可达失败（见 §5 观察项 R4）。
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
- 本线 R1/R2 生产改动：`src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Status.cs`（粘滞标记、`SetStatusSuccess`、失败行 Error 段落）、`src/DataSurf.Desktop/Shell/Editor/ConsoleActions.cs`（直跑 / 管道执行成功分支改走 `SetStatusSuccess`）；测试回读钩子在 `Shell/Chrome/ShellWindow.TestHooks.cs`（`StatusErrorStickyForTest`、`LastOutputBrushForTest`、`LastOutputTextForTest`、`SetStatusErrorForTest`、`SetStatusReadyForTest`、`SetStatusSuccessForTest`、`AppendOutputForTest`）。
- 第二批采集链路：`src/Providers/DataSurf.Providers.Redis/RedisProviderFactory.cs`（`AbortOnConnectFail=true` 不可达快速失败）；`src/DataSurf.Desktop.SelfChecks/Connections/Dlg2SelfCheck.cs`（`PrefillFailureForTest` 按方言回填失败连接：网络方言错口令、SQLite 不存在目录路径、Redis 关闭端口）。
- 第三批采集 / 量测：`tools/capture-error-states.ps1` 新增 SQLite 临时库连接与 14 条 grid 采集项（PG 深色高缩放、MySQL / SQL Server 浅深 100%、SQLite 浅深 100%）；`tools/measure_error_states.py` 的 `FRAMES` 字典同步补 14 条；文案落 `artifacts/error-states/messages.txt`，色值 / 墨框落 `artifacts/error-states/measurements.txt`。

## 8. 门禁与偏好文件校验

- Release 构建：0 错误 0 警告。
- `dotnet test` 全量：1548 通过，0 失败（Core 725 / Ui.Tests 267 / Ui.Headless 379 / Contract 50 / Architecture 12 / SqlStructure 62 / MySql 25 / SqlServer 24 / Redis 4；本批新增网格错误态无头断言 5 条，R1/R2 回归锁沿用既有无头用例）。
- `dotnet format --verify-no-changes`：退出 0。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 真实 `ui.json`：4668 字节，SHA256 `E4453C0EC92C6436299B6FF6A957280016AEEC1C6E131AD762FBC1748696521B`，采集前后复核未变。
