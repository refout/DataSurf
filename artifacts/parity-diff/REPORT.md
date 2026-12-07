# PARITY-DIFF 主窗视觉差分收口 — 交付报告

- 分支：`wt/parity`（worktree `C:\ds-wt-parity`），PR base `main`
- 远端：`https://github.com/refout/DataSurf.git`
- 基线：origin/main 顶端 `9395b49`（SMOKE2-UI-FINAL #51，787 测试 0 失败）；材质四档与作用范围矩阵沿用 #43 口径，未回退。
- 参考基准：`artifacts/datagrip-ref/dg2026.3_main_window_light_100.png`（DataGrip 2026.3 Islands Light，656×448 虚拟坐标）；量测明细见 `pixel-diff.md`。

## 门禁（本轮复跑）

| 门禁 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx` | 0 警告 0 错误 |
| `dotnet test DataSurf.slnx` | **787 通过 / 0 失败**（基线 787，未减少）：Core 433、Ui 216、Contract 37、Structure 62、MySql 17、SqlServer 15、Arch 7 |
| `dotnet format --verify-no-changes` | 干净（exit 0） |

测试工程均为 headless/模型级，未弹窗；无中途停用项。

## 本轮 PARITY-DIFF-SHOTS 补拍结论

- 截图：浅色 100% 九区域裁切 + 浅色 150%/200% 全窗；深色 100% 九区域裁切，共 **20** 张交付截图（另存全窗临时位图于 `tools/_tmp/`，不入库）。
- 34 条阈值判定：**PASS 7 / FAIL 0 / N/A 27**。
  - PASS：页签高度、活动页签指示条、状态栏高度、状态栏分段无竖线、分割条宽度、缩放尺寸线性、缩放布局无错位。
  - N/A：菜单展开态、图标五态/禁用态、导航选中态/高亮条/缩进、页签关闭热区/溢出下拉、编辑器行号栏/当前行/折叠/缩进线/光标、网格表头/行高/行头/三态/空态文案、状态栏右对齐位置、分割条 hover、系统圆角阴影——均需交互触发或在线结果集，空态/静态普通态无法取样。
- 本轮未改 UI 布局/画刷常量；仅在截图自检链接入 `DS_UI_SHOT_SCALE` 环境变量（`App.axaml.cs`），供缩放档按 DPI 渲全窗位图，沿用 `ThemeEditSelfCheck.CaptureAsync` 的 scale 先例。
- 退回重拍：0 条。

### 待复核疑点

- 编辑器当前行高亮：单行示例 SQL 下无相邻非当前行可比；浅色 `SurfaceAlt #F6F7F9` vs 白 `#FFFFFF` 通道差 9、深色 `#1E1F23` vs `#191A1C` 通道差 5，均低于 16 色阶阈值。待多行内容编辑器截图复核，若仍不可辨再评估专用高亮画刷。
- 在线结果集（探针 DSN 见连接配置）未用于补拍网格三态/表头行高/树结构；空态截图不能判定这些测点。

## 已修偏差（7 条，均为布局/样式常量）

未改布局结构、未加整体透明度、未临摹专有图标。

| # | 区域 | 测点 | 改前 | 改后 | 落点 |
| --- | --- | --- | --- | --- | --- |
| 1 | 主工具栏 | 图标按钮点击区 | 24×24 | 28×28 | `App.axaml` `.icon` |
| 2 | 导航区 | 树行样式 MinHeight | 24 | 28 | `App.axaml` `TreeViewItem` |
| 3 | 结果网格 | 列表头 MinHeight | 30 | 26 | `App.axaml` `DataGridColumnHeader` |
| 4 | 结果网格 | 表头高度 | 32 | 26 | `Grid/View/ResultGridView.cs` |
| 5 | 结果网格 | 行号栏宽 | 34 | 44 | `Grid/View/ResultGridView.cs` |
| 6 | 编辑器页签条 | 页签 MinHeight | 30 | 28 | `Shell/Chrome/DockTabStrip.cs` |
| 7 | 状态栏 | 高度 / 浅色背景 | Padding 4 撑高 ≈32；`#F2F3F5` | Height 24、Padding 0；`#E9EAEE` | `Shell/Chrome/ShellWindow.Layout.cs`、`Shell/Chrome/Palette.cs` |

第 7 条颜色对齐参考采样点 `(200,436) #E9EAEE`；高度对齐 `docs/ui-tokens.md` 既有实测基线（状态栏 24、页签 28、树行 28、表头 26、行号栏 44）。

## 待桌面空闲补测（9 类，沿用 pixel-diff.md）

1. 菜单展开态：下拉项高、菜单图标渲染尺寸、快捷键右对齐基线。
2. 图标五态：普通/悬停/按下/选中/禁用实际底色与笔画色。
3. 导航选中态：选中行底色、左侧高亮条有无与宽度、多级缩进步长。
4. 页签交互：活动页签上下边距、关闭按钮热区、溢出下拉。
5. 编辑器正文：行号栏宽与底色、当前行高亮复核、折叠标记位置、缩进参考线、光标颜色。
6. 结果网格：选中/悬停/失焦三态实测、空态文案位置、表头与行高物理复核（需在线结果集）。
7. 状态栏：右对齐指标水平位置、分段视觉复核。
8. 整体框架：系统标题栏高度、窗口圆角、分割条 hover 变色、阴影/边框。
9. （已部分完成）缩放 150%/200% 主窗已拍；深色八区域 100% 已拍；余在线结果集三态截图待补。

## 截图清单（`artifacts/parity-diff/`）

- `shots-light/`：浅色 100% 区域裁切 `r1-icons`、`r1-menu`、`r2-tree`、`r3-tree`、`r4-tabs`、`r5-editor`、`r6-grid`、`r7-status`、`r8-frame`；缩放 `r8-zoom-light-150.png`（2160×1350）、`r8-zoom-light-200.png`（2880×1800）。
- `shots-dark/`：深色 100% 区域裁切 `r1-icons`、`r1-menu`、`r2-tree`、`r3-tree`、`r4-tabs`、`r5-editor`、`r6-grid`、`r7-status`、`r8-frame`。
- `shots-light/_baseline-light.png`、`shots-dark/_baseline-dark.png`：#45 改前历史对照，不参与 PASS/FAIL 判定。
- `tools/analyze_ref.py`、`tools/analyze_ours.py`：参考图/实机带高与采样分析；`tools/capture-regions.ps1`：分区取证脚本；`tools/crop_one.py`、`tools/measure_editor.py`：离线裁切与编辑器量测。

## 边界与禁区

- 未改 `Schema/**`、`Connections/**`、`Shell/SettingsWindow*`；`Workspace/**`、`Core/Schema` 正被其他批次拆目录，本批未驱赶，冲突项留待后续 rebase。
- 未提取/临摹 JetBrains 专有图标；图标对照只记语义动作与 Fluent 近似名。
- 深色等价值沿用既有实测基线，未按浅色反推；参考通道未采集的 23 个交互场景（弹窗/设置页/排序三态/筛选浮层/右键菜单等）见 `capture-checklist.md`，本轮不纳入实测。
