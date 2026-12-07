# PARITY-DIFF 主窗视觉差分收口 — 交付报告

- 分支：`wt/parity`（worktree `C:\ds-wt-parity`），PR base `main`
- 远端：`https://github.com/refout/DataSurf.git`
- 基线：已 rebase 到 origin/main 顶端 `6e54fcf`（#43 材质四档 / 编辑器样式 / 语言热刷新已合入）；材质四档与作用范围矩阵沿用 #43 口径，未回退。
- 参考基准：`artifacts/datagrip-ref/dg2026.3_main_window_light_100.png`（DataGrip 2026.3 Islands Light，656×448 虚拟坐标）；量测明细见 `pixel-diff.md`。

## 门禁

| 门禁 | 结果 |
| --- | --- |
| `dotnet build DataSurf.slnx` | 0 警告 0 错误 |
| `dotnet test DataSurf.slnx` | **767 通过 / 0 失败**（基线 767，未减少）：Core 417、Ui 212、Contract 37、Structure 62、MySql 17、SqlServer 15、Arch 7 |
| `dotnet format --verify-no-changes` | 干净（exit 0） |

测试工程均为 headless/模型级，未弹窗；无中途停用项。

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

## 测点回填情况

- 八区域共 **46** 个测点；**46** 格的代码常量（MinHeight/Width、Padding/Spacing、画刷十六进制、分隔线厚度、字号）已静态回填 `pixel-diff.md`「实机（代码值/实测）」列。
- **38** 格的渲染实测值需开窗/交互触发，留空并标 `待桌面空闲补测`；**8** 格为纯结构记录（无对照偏差）。

## 待桌面空闲补测（9 类）

1. 菜单展开态：下拉项高、菜单图标渲染尺寸、快捷键右对齐基线。
2. 图标五态：普通/悬停/按下/选中/禁用实际底色与笔画色。
3. 导航选中态：选中行底色、左侧高亮条有无与宽度、多级缩进步长。
4. 页签交互：活动页签上下边距、关闭按钮热区、溢出下拉。
5. 编辑器正文：行号栏宽与底色、当前行高亮、折叠标记位置、缩进参考线、光标颜色。
6. 结果网格：选中/悬停/失焦三态实测、空态文案位置、表头与行高物理复核（需在线结果集）。
7. 状态栏：右对齐指标水平位置、分段视觉复核。
8. 整体框架：系统标题栏高度、窗口圆角、分割条 hover 变色、阴影/边框。
9. 缩放线性：150% / 200% 各一张主窗验证线性无错位；深色八区域分裁补全。

## 截图清单（`artifacts/parity-diff/`）

- `shots-light/main-light-100.png`：浅色 100% 主窗（改后）；`shots-light/regions/r1…r8.png`：浅色八区域离线裁切。
- `shots-dark/main-dark-100.png`：深色 100% 主窗（改后）；`shots-dark/regions/r1…r8.png`：深色八区域离线裁切。
- `shots-light/_baseline-light.png`、`shots-dark/_baseline-dark.png`：改前基线对照。
- `tools/analyze_ref.py`、`tools/analyze_ours.py`：参考图/实机带高与采样分析脚本；`tools/crop_regions.py`：区域裁切脚本。
- 待补：150% / 200% 主窗各一张；在线结果集网格三态截图。
- 时效说明：现有 light/dark 主窗与区域截图是 rebase 到 #43 之前的二进制所采；#43 编辑器设置接线与样式改动后的实机复核，列入待补第 5/9 类，桌面空闲后重拍。

## 边界与禁区

- 未改 `Schema/**`、`Connections/**`、`Shell/SettingsWindow*`；`Workspace/**`、`Core/Schema` 正被其他批次拆目录，本批未驱赶，冲突项留待后续 rebase。
- 未提取/临摹 JetBrains 专有图标；图标对照只记语义动作与 Fluent 近似名。
- 深色等价值沿用既有实测基线，未按浅色反推；参考通道未采集的 23 个交互场景（弹窗/设置页/排序三态/筛选浮层/右键菜单等）见 `capture-checklist.md`，本轮不纳入实测。
