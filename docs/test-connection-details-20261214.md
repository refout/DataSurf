# 测试连接结果区几何实测（#37）

## 取证

DataGrip 2026.3，Islands Dark，100% 缩放，数据源对话框 996×757。
成功态：新建 SQLite 数据源，文件为 `artifacts/hier-wizard/ds-hier-wizard-evidence/probe.db`，驱动 SQLite JDBC 3.51.1，点「测试连接」后出现绿色对勾与结果面板，面板正文 `DBMS: SQLite (版本 3.51.1)`、`区分大小写: 普通形式=mixed, 分隔形式=mixed`、`驱动程序: SQLite JDBC (版本 3.51.1.0, JDBC4.2)`、`Ping: 54 毫秒`。
失败态：原 `postgres@10.0.0.10:54321` 不可达，面板红字 `已失败`，正文原文 `Connection to 10.0.0.10:54321 refused. Check that the hostname and port are correct and that the postmaster is accepting TCP/IP connections.`。

图：

- `artifacts/datagrip-ref/dg2026.3_ds_test_success_sqlite_dark_100.png`
- `artifacts/datagrip-ref/dg2026.3_ds_test_failure_postgres_dark_100.png`
- `artifacts/test-connection/ds_testconn_success_dark_100.png`
- `artifacts/test-connection/ds_testconn_details_success_dark_100.png`
- `artifacts/test-connection/ds_testconn_failure_dark_100.png`
- `artifacts/test-connection/ds_testconn_details_failure_dark_100.png`

## 量值

DataGrip 结果面板在对话框内：左边界 x=235，右边界 x=546，上边界 y=517，下边界 y=664，外框 312×148（含 1px 边框）。内容左起 x=251，值列 x=294，标签列宽 43。行墨迹 y=564–576、582–592、599–609，行距 18。面板底色与对话框同 `#191A1C`，边框 `#33353B`，正文 `#D1D3D9`，`已成功` `#98D2A0`。标题行 y=536–546，`复制` 右对齐 x=497–520。

DataSurf 详情 Flyout 为独立弹窗，锚在状态文字西北。成功态 312×87，行墨迹 y=19–30、37–48、55–66，行距 18，内容左起 x=17，值列 x=61，标签列宽 44，底色 `#F9F9F9`，正文 12px。失败态 312×66，错误文本在值列宽 234 处折行。

| 量项 | DataGrip 2026.3 | DataSurf 收口后 | 差 |
| --- | --- | --- | --- |
| 面板/弹窗宽 | 312 | 312 | 0 |
| 左内边距 | 16 | 17 | +1 |
| 标签列宽 | 43 | 44 | +1 |
| 行距（墨迹起点差） | 18 | 18 | 0 |
| 正文字号 | 12px | 12px | 0 |
| 长错误折行 | 面板定宽内折行 | 值列 234 定宽折行，弹窗外宽仍 312 | 0 |

DataGrip 该面板不含「当前用户」「可写」两行；2026.3 的成功结果只有 DBMS 版本、区分大小写、驱动版本、Ping。DataSurf 的三行（版本/当前用户/可写）是按产品口径增加的字段，几何按上表对齐，内容不冒充 DataGrip 原样。

## 偏差收口

- `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.TestConnection.cs`：Flyout 内容 `MinWidth` 240→278，配 Flyout 左右内边距 17，外宽落在 312；标签列 `Width` 80→44，值列起点与 DG 的 43px 差 1；行 `Spacing` 6→1，墨迹行距 23→18；长值 `MaxWidth=234`，避免错误文本把弹窗撑到 323。
- `src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.cs`：类型下拉的 `ItemTemplate` 关掉 `supportsRecycling`。切换 provider 后选中框曾继续显示上一项（标题与字段已是 sqlite，框内仍是 SQL Server），关掉复用后同步刷新。

## 复算

截屏用 `PrintWindow(hwnd, hdc, 2)` 抓独立窗口，弹层用整屏 `GetDC(NULL)`+`BitBlt`。像素读法：`System.Drawing.Bitmap.GetPixel`，逐行统计与背景色差 >30 的像素数定位文字墨迹，逐列统计同一阈值定位标签与值列起点。DataGrip 面板区域 x=230–560、y=500–680；DataSurf Flyout 直接按其窗口位图全幅扫描。

## 常规页与测试连接位置收口

图：`artifacts/test-connection/ds_connect_dialog_sqlite_light_100.png`（996×639，浅色，100%）。

- 左栏「数据源」标题右侧原有两个 `chevron-right` 图标按钮，无点击行为，视觉上被读成折叠开关；已删除，列表分组仍按 DBMS 折叠，和 DataGrip 一致。
- 页签从 `ToggleButton` 换成 `Button`。Fluent 主题的 `:checked` 模板会把选中段刷成 `#2459C4` 并保留近黑字；换普通按钮后由 `PageTabStrip.ApplyVisual` 独占底色与前景：浅色 `#E3EBFE` 底 + `#000000` 字 + `#3383D8` 图标，深色 `#2459C4` 底 + `#FFFFFF` 字。
- 测试连接从根 `DockPanel` 的 `Bottom` 移到右栏 `rightPane` 的 `Bottom`，插在 `pageHost` 之前以保住 `LastChildFill`。链接左缘 = 左栏 293 + 内边距 16 = x309；DataGrip 为 235 + 16 = 251，内边距一致，差异来自左栏总宽。
- SQLite 常规页只留名称、类型、连接类型、数据库文件、驱动；身份验证、用户名、密码 + 保存、数据库、URL 行隐藏。Redis 只留主机/端口、密码、库号，不显示服务器账户与数据库名。
- URL 行只在「仅 URL」连接类型显示；默认类型不显示空的 JDBC URL。文案键 `Connect Dialog Jdbc Url` 值改为 `URL`。
- 驱动详情节只在程序集已加载时拼版本、文件路径、内置来源；全空时只显示驱动名，不再输出 `未知 · 未知 · 未知`。

