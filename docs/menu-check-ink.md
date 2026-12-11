# U2 菜单勾选态墨框取证（#44）

- 编号：旧缺口台账 #44；像素复核总表 U2（`docs/pixel-review-final.md` §2.2、§3）。
- 基线：`origin/main` = `6080edc`；工作树 `DataSurf-wt2/u2-menu-check`；分支 `evidence/u2-menu-check-ink`。
- 主题：深色；离屏 `RenderTargetBitmap` 帧，96 DPI，缩放档 1.0。
- 取证目录：`artifacts/menu-check-ink/`。

## 1. 结论先行

**部分能采。** 可勾选 `MenuItem` 自身的切换栏、对勾笔画与标题呈现器视觉树自包含，挂在离屏宿主窗口里即可经 `RenderTargetBitmap` 渲帧，对勾墨框外接矩形已量出。

采不到的是**弹出层容器**：菜单背景、边框、圆角、阴影与左右留白像素带属独立 `Popup` 顶层，未挂入宿主视觉树，宿主 RTB 不画弹出体；同时本会话屏幕 DC 不可用（`CopyFromScreen` 句柄无效），真实开窗帧这一轮仍拿不到。这部分与既有 U1（菜单内边距像素带）、U12（菜单浮层外延羽化带）同源卡点，不在本批冒充实测像素。

条目级对勾墨框已闭环；弹出层容器与真实窗帧前景墨色保留未验证，卡点见第 4 节。

## 2. 可行性判定过程

取证前先通读既有菜单自检与取证链路，确认可渲染层级：

- `src/DataSurf.Desktop.SelfChecks/Shell/MenuStates/MenuStatesSelfCheck.cs`：已用离屏窗口承载单个 detached `MenuItem`，按五态 RTB 落帧；`menu-checked.png` 中对勾可见。
- `src/DataSurf.Desktop.SelfChecks/Shell/MenuSubmenu/MenuSubmenuEvidenceSelfCheck.cs`：geometry 回读与兜底帧模式。
- 无头断言 `MenuStatesHeadlessTests.Checked_TogglePresenterVisible_CheckmarkFollowsForeground`：锁定切换标记可见、对勾 `Path.Fill` 引用条目前景。
- `artifacts/menu-popup/capture-notes.txt`：历史三次重探屏幕 DC 均报句柄无效，RDP 重定向桌面表面不可捕。

按层级判定：

| 层级 | 能否离屏渲染 | 依据 |
| --- | --- | --- |
| 条目切换栏 / 对勾 Shape / 标题呈现器 | 能 | 部件在 detached `MenuItem` 视觉树内，RTB 可渲可量 |
| 弹出层背景 / 边框 / 圆角 / 阴影 / 左右留白 | 不能 | 属独立 `Popup` 顶层，宿主视觉树不包含，宿主 RTB 不画弹出体 |
| 真实开窗帧前景墨色 | 不能（本会话） | 屏幕 DC 句柄无效，无真实消息循环下的开窗表面可捕 |

## 3. 已采证据与实测值

帧规格：260×28，`capture=offscreen-rtb`，`scale=1.0`，深色主题。前景判定：alpha≥128 且合成白底亮度 < 230；墨迹外接框按可见笔画范围，不等同字号 em。

### 3.1 勾选态（`checked`）

| 量测项 | 实测值 | 出处 |
| --- | --- | --- |
| 对勾墨框外接矩形 | bbox=(15,11)-(23,16)，size **9×6 px**，center=(19.0,13.5) | `measurements.txt`、`checked-item.png`、`checked-checkmark-4x.png` |
| 标题文字墨框 | bbox=(24,10)-(68,21)，size 45×12，center=(46.0,15.5) | `measurements.txt` |
| 对勾中心相对文字中心纵向偏移 | **-2.0 px**（对勾中心略高于文字中心） | `measurements.txt` |
| 对勾右缘到文字左缘间距 | 1 px | `measurements.txt` |
| 左切换栏墨迹跨度 | 9 px | `measurements.txt` |
| 切换栏回读几何 | `toggle.bounds=0.0,4.0,16.0,16.0` | `geometry.txt` |
| 标题呈现器回读几何 | `header.bounds=28.0,4.0,184.0,16.0` | `geometry.txt` |
| 条目前景回读 | `#C5C8CE A=255` | `geometry.txt` |

### 3.2 未勾选态（`unchecked`）

| 量测项 | 实测值 | 出处 |
| --- | --- | --- |
| 标题文字墨框 | bbox=(12,10)-(40,21)，size 29×12，左缘 x=12 | `measurements.txt`、`unchecked-item.png` |
| 对勾是否渲染 | 回读 `checkmark.bounds=n/a`，未渲染对勾 | `geometry.txt` |
| 切换栏回读几何 | `toggle.bounds=0.0,0.0,0.0,0.0`（未预留切换栏） | `geometry.txt` |
| 标题呈现器回读几何 | `header.bounds=0.0,4.0,212.0,16.0`（标题整体左移到左缘） | `geometry.txt` |

布局观察：未勾选态不预留切换栏，标题相对勾选态左移（勾选态标题左缘回读 x=28，未勾选 x=0）；未勾选左缘内边距空白带裁片见 `unchecked-toggle-4x.png`。

### 3.3 证据清单

- `checked-item.png`：勾选态整条目帧 260×28。
- `unchecked-item.png`：未勾选态整条目帧 260×28。
- `checked-checkmark-4x.png`：对勾 4× 放大裁片。
- `unchecked-toggle-4x.png`：未勾选左缘空白带 4× 裁片。
- `measurements.txt`：像素墨框、基线关系与回读几何汇总。
- `geometry.txt`：自检回读的 DIP 几何与画刷实例。
- `capture.txt`：实际取证方式、屏幕 DC 失败原因与弹出层卡点标注。

### 3.4 回读限制说明

在 detached 离屏宿主内，自检未取到对勾 `Shape` 的填充实例（`checkmark.fill=none`、`checkmark.bounds=n/a`）；对勾填充跟随条目前景这一接线关系已由既有无头断言 `Checked_TogglePresenterVisible_CheckmarkFollowsForeground` 锁定（`ReferenceEquals` 比较画刷引用），本批不重复断言。条目级墨色以第 3.1 节像素帧为准。

## 4. 未采层卡点

### 4.1 卡点在哪一层

- **弹出层容器**：菜单背景、边框、圆角、阴影、左右留白像素带在独立 `Popup` 顶层；宿主 RTB 只渲染挂入自身视觉树的部件，不画弹出体。离屏宿主拿不到弹出层可视树。
- **真实窗帧**：本会话屏幕 DC 不可用，`CopyFromScreen` 抛「句柄无效」，RDP 重定向桌面表面不可捕；离屏 RTB 是兜底帧，不含真实开窗表面的合成前景与阴影。

### 4.2 已经试过什么

- 离屏单条目 `MenuItem` RTB 渲帧（本批链路）：条目级对勾笔画可采。
- 屏幕截图兜底（`tools/run-menu-check-ink.ps1` 内 `CopyFromScreen`）：句柄无效，失败后落 `capture.txt` 标注。
- 历史批次（`artifacts/menu-popup/`）三次重探屏幕 DC：同样句柄无效，记录在 `capture-notes.txt`。

### 4.3 后续采到需要什么条件

- 真实屏幕会话（非 RDP 重定向、屏幕 DC 句柄有效）下展开带勾选项的菜单，在 Bounds 邻域量文字左缘 / 右缘到项边界的像素距离，并采弹出层背景、边框、圆角与阴影羽化带。
- 有 DataGrip 2026.3 桌面对照帧时，同位比对勾墨框尺寸与基线关系；当前环境未装 DataGrip，不反推 DG 像素值。

## 5. 复现命令

```powershell
# 门控：DS_UI_SHOT 为自检回调挂载前提；DS_UI_MENU_CHECK=1 进入本自检。
$env:DS_UI_MENU_CHECK = "1"
pwsh tools/run-menu-check-ink.ps1 -OutDir artifacts/menu-check-ink
```

脚本先 Debug 构建，启动一次桌面应用渲染勾选 / 未勾选两态，兜底屏幕截图失败后写 `capture.txt`，再调 `tools/measure_menu_check_ink.py` 对落盘 PNG 量墨框并出 4× 裁片。

## 6. 边界与未改项

- 本批未改产品样式画刷、未改既有测试代码，未新增无头断言；新增自检、门控分支与量测 / 运行脚本各一份。
- 只采深色主题；浅色勾选态墨框不在本批范围。
- 离屏条目帧上的标题文字为 ASCII `Open`（离屏 CJK 碎通道），文字墨框仅作基线关系旁证，不做字形笔画判定。
- 弹出层容器与真实窗帧前景墨色按第 4 节卡点保留未验证，未把控件声明尺寸或回读几何冒充实测像素。
