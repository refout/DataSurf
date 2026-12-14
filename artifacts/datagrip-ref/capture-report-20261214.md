# 2026-12-14 DGREF 补拍记录

## 通道

宿主 Windows 上两路并用：`PrintWindow` 抓单个窗口（`WM_PRINT`，能拿到被遮挡的主窗与独立 `SunAwtDialog`），`GetDC(NULL)` + `BitBlt` 抓整个屏幕（弹出菜单、Find Action 浮层只能这样拿到）。两者在 1920×1080、100% 缩放下像素一一对应；DataGrip 窗口矩形为 `40,40–1970,1082`，设置对话框为 `555,211–1455,911`。

早期结论「屏幕截屏不可用」只在 `CopyFromScreen` 这一条路径上成立：它报句柄无效，但同一桌面用 GDI `BitBlt` 正常。后续补拍都走这两条通道，不再需要人工开窗。

## 本次入库

- `dg2026.3_settings_data_editor_dark_100.png`（900×700）：数据库 › 数据编辑器和查看器，显示「控制自定义 / 网格分页控件的位置 / 数据表示」三段。
- `dg2026.3_settings_editor_general_dark_100.png`（900×700）：编辑器 › 常规，深色。
- `dg2026.3_settings_dirty_reset_dark_100.png`（900×700）：在编辑器 › 常规取消「对换行的片段使用原始行的缩进」后未 Apply 的状态。页头出现「还原更改」，被改行橙色高亮，`应用` 由灰变蓝。
- `dg2026.3_help_diagnostics_actions_dark_100.png`（640×548）：Find Action 里「诊断工具」动作组，含调试日志设置、活动监视器、分析索引编制、转储线程、打开索引诊断、CPU 使用率分析、异步分析器、内存转储、捕获内存快照。
- `dg2026.3_ds_test_success_sqlite_dark_100.png`（996×757）：数据源对话框内 SQLite 3.51.1 测试成功结果面板。驱动 SQLite JDBC 需先在对话框点「下载」；文件指向 `artifacts/hier-wizard/ds-hier-wizard-evidence/probe.db`。面板 x235–546、y517–664。
- `dg2026.3_ds_test_failure_postgres_dark_100.png`（996×757）：原 `postgres@10.0.0.10:54321` 不可达时的失败面板，红字 `已失败`，正文为连接拒绝原文。

## 测试连接两态的取法

数据源对话框用键盘开：`Alt+F` 后向下 7 项回车进「数据源和驱动程序」。对话框矩形 `507,182–1503,939`，左侧 `+` 在 `582,279`；弹出的驱动列表是独立 `SunAwtWindow`（243×529），列表项不响应鼠标合成点击，改用方向键在弹层内移动、回车确认。SQLite 排在「完全支持」组第 28 项；选中后名称自动变 `identifier.sqlite`，把 `文件` 改成 probe.db，驱动行点「下载」，再按 `Shift+Tab` 到「测试连接」按空格执行。成功/失败面板随结果出现，同一 `SunAwtDialog` 用 PrintWindow 抓。

## 与清单口径的差异

- 设置页 Grid：DataGrip 2026.3 没有独立页。网格分页、快速操作工具栏、数据表示都在「数据库 › 数据编辑器和查看器」页，场景 #14 按这一页记录。
- 设置页 Diagnostics：没有设置页。诊断入口在 Help › 诊断工具 动作组，场景 #15 按动作清单图记录，不再按「设置页」找。
- 改动标记 + Reset to Default：设置页没有页级 Reset 按钮。改动一项后页头出现「还原更改」链接（蓝色文字，位于面包屑末尾），行内控件橙色高亮；点「还原更改」撤掉本页改动。深色已拍，浅色待补。

## 复现

1. 启动 `C:\Users\hale\AppData\Local\Programs\DataGrip\bin\datagrip64.exe`，等待 `SunAwtFrame` 窗口出现。
2. `Ctrl+Alt+S` 打开设置；设置是独立 `SunAwtDialog`，主窗 PrintWindow 拍不到它。
3. 左侧搜索框输入页名（中文界面用中文），结果树点中页；右侧滚动截全页。
4. 全屏用 `GetDC(NULL)`+`BitBlt`，窗口用 `PrintWindow(hwnd, hdc, 2)`。
