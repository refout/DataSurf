# 菜单子菜单交互收口与勾选态 / 内边距复核证据（#66）

## 1. 范围与基线

- 分支：`feat/menu-submenu-states`；基线 `origin/main` = `b7e51e8d172f9507853001c4f1ea4bb4c5c3b414`。
- 本批只动菜单相关代码与取证产物：`src/DataSurf.Desktop/Shell/Chrome/MenuStyles.cs`、菜单无头测试、`src/DataSurf.Desktop.SelfChecks/Shell/MenuSubmenu/` 自检、`tools/run-menu-submenu.ps1`、`tools/measure_menu_submenu.py`、`artifacts/menu-submenu/`、本文与台账。
- 未触碰：`Settings/Pages/*`、`SettingsWindow*`、`ButtonStyles` / `TabStyles` / `SplitterStyles` / `SpacingStyles`、`SchemaTree*`、`ConnectDialog.TestHooks.cs`；`Tokens.cs`、`Palette.cs` 既有声明色值未改。

## 2. 口径来源

| 项 | 口径 | 出处 |
| --- | --- | --- |
| 子菜单项高 | 24 DIP | `docs/ui-parity-plan.md` §5.6 菜单 #1；`MenuStyles.ItemHeight=24.0` |
| 左右内边距 | 8,0,8,0 | `docs/ui-parity-plan.md` §5.6 菜单 #1；`MenuStyles.ItemHorizontalPadding=8.0` |
| 字号 | 12（`Tokens.FontSmall`） | `docs/ui-parity-plan.md` §5.6 菜单 #3 |
| 常态 / 勾选前景 | `#C5C8CE`（`Palette.Text`） | `docs/pixel-review-final.md` §2.2 菜单表 |
| 浮层容器底色 | `#1E1F23`（`Palette.SurfaceAlt`，深色） | 既有 QuickDoc / 分割条浮层口径 |
| 浮层圆角 | 4 DIP（`Tokens.RadiusBrand`） | 既有浮层口径 |
| 浮层投影 | OffsetY=4 / Blur=12 / 黑 A=90 | 复用 `SplitterStyles.ShadowOffsetY` / `ShadowBlur` / `ShadowColor` |
| 分隔线颜色 / 高度 | **无 DataGrip 明确口径** | 不取自创值，按 Fluent 主题默认保留，列入第 6 节待确认 |

子菜单条目与顶层条目走同一条 `OfType<MenuItem>()` 基类布局样式，没有另造一套几何口径；二级弹出容器的底色 / 边框消费 `MenuFlyoutPresenterBackground` / `MenuFlyoutPresenterBorderBrush` 资源键，与顶层 presenter 同一套解析链。

## 3. 接线落点

`src/DataSurf.Desktop/Shell/Chrome/MenuStyles.cs`：

1. **条目几何 / 前景（既有，本批复核沿用）**：`MinHeight=24`、`FontSize=Tokens.FontSmall`、`Foreground=Palette.Text`、`Padding=8,0,8,0`，对所有 `MenuItem` 生效，二级子菜单条目继承同一套。
2. **浮层容器底色 / 边框**：注入资源键 `MenuFlyoutPresenterBackground=Palette.SurfaceAlt`、`MenuFlyoutPresenterBorderBrush=Palette.Border`；顶层 presenter 与 `MenuItem` 模板内二级弹出 Border 都消费这两个键。
3. **浮层圆角**：`MenuFlyoutPresenter` 样式挂 `CornerRadius=Tokens.RadiusBrand`（4）。
4. **浮层投影**：样式定位模板根 `Border#LayoutRoot`，挂 `BoxShadow`（OffsetY=0,X / OffsetY=4 / Blur=12 / `SplitterStyles.ShadowColor`）。
5. **勾选态前景**：Fluent `MenuItem` 模板里对勾 `Path.Fill` 绑定 `$parent[MenuItem].Foreground`；条目前景由第 1 步接 `Palette.Text`，对勾随条目前景走，没有独立的对勾资源键需要新增。勾选标记列与图标列同为 16 宽（模板 `ToggleIcon` / `MenuItemIcon` 共享尺寸组）。

## 4. 回读实测值（geometry.txt → measurements.txt）

取证产物：`artifacts/menu-submenu/geometry.txt`、`artifacts/menu-submenu/measurements.txt`。

| 分区 | 实测回读 | 声明值 | 差 | 判定 |
| --- | --- | --- | --- | --- |
| 浮层容器底色 | `#1E1F23 A=255` | `#1E1F23` | 通道差 0 | 一致 |
| 浮层圆角 | 4.0 DIP | 4 | 0 | 一致 |
| 浮层投影条数 | 1 | 1 | — | 一致 |
| 投影 OffsetY | 4.0 | 4 | 0 | 一致 |
| 投影 Blur | 12.0 | 12 | 0 | 一致 |
| 投影 Alpha | 90 | 90 | 0 | 一致 |
| 子菜单项高 | 24.0 | 24 | 0 | 一致 |
| 子菜单内边距 | `8,0,8,0` | `8,0,8,0` | 0 | 一致 |
| 子菜单字号 | 12.0 | 12 | 0 | 一致 |
| 子菜单前景 | `#C5C8CE A=255` | `#C5C8CE` | 通道差 0 | 一致 |
| 勾选项前景 | `#C5C8CE A=255` | `#C5C8CE` | 通道差 0 | 一致 |
| 勾选切换标记可见 | `true` | 可见 | — | 一致 |
| 勾对勾填充回读 | `none`（ detached 会话未物模板 Shape，见第 5 节） | 随条目前景 `#C5C8CE` | 非像素差 | 接线由无头断言锁定 |

样本离屏帧：`submenu-child.png`、`menu-checked.png`、`menu-separator.png`；样本条目字形前景百分位读数 `#C5C8CE`，与声明一致。

## 5. 像素证据与残留

- **帧来源**：`capture=offscreen-rtb`。本会话屏幕 DC 不可用（`CopyFromScreen` 三次均失败），宿主窗口由 `RenderTargetBitmap` 渲兜底帧 `evidence-window.png`；弹出菜单是 detached 顶层，不画进宿主 RTB 帧。
- **未采到的像素带**（不伪造 screen 采集）：
  - 子菜单行左右留白像素带（文字左缘 / 右缘到项边界）；
  - 勾选项在真实附着弹窗里的前景像素与对勾墨框；
  - 浮层外延阴影的屏幕像素带（实例回读已确认投影挂上，外延羽化像素未采）。
- **补采条件**：在会话未休眠、屏幕 DC 可用的真实开窗环境里展开主菜单与二级子菜单，按 `geometry.txt` 坐标在屏帧邻域扫左右留白、勾选墨框与阴影羽化带。
- 离屏单条目帧沿用既有已知限制：CJK 字形光栅化碎通道，只作前景百分位兜底，不作为布局像素结论。

## 6. 待确认 / 无口径项

| 项 | 现状 | 处理 |
| --- | --- | --- |
| 分隔线颜色 / 高度 | 代码与 `docs/` 均无 DataGrip 明确口径；保留 Fluent 默认 `Separator` 模板 | 列待确认，不自创色值；样本帧 `menu-separator.png` 仅记录默认外观 |
| 二级弹出 Border 投影 | `MenuItem` 模板内 `PART_Popup` Border 未绑 `BoxShadow`，`WindowManagerAddShadowHint=False`；本批投影只挂顶层 `MenuFlyoutPresenter.LayoutRoot` | 二级弹窗阴影沿用主题默认；若需同口径投影，需模板级改造，另线处理 |
| 浅色主题浮层 | 本批只采深色；浅色 `SurfaceAlt=#F6F7F9` 由 `Palette.Apply` 切换，未单独采帧 | 随浅色主题批次补采 |

## 7. 无头断言

`tests/DataSurf.Ui.Headless.Tests/MenuItemsHeadlessTests.cs`：

- `SubmenuChildren_ShareTopLevelHeightPaddingFont_ForegroundText`：二级条目 `MinHeight=24`、`Padding=8,0,8,0`、`FontSize=12`、前景引用 `Palette.Text`，项高 ≥23.5。
- `MenuPresenter_UsesOverlaySurfaceAlt_Radius4_Shadow`：presenter 背景引用 `Palette.SurfaceAlt`、圆角 ≈4、`LayoutRoot` 投影 OffsetY=4 / Blur=12 / Alpha=90。

`tests/DataSurf.Ui.Headless.Tests/MenuStatesHeadlessTests.cs`：

- `Checked_TogglePresenterVisible_CheckmarkFollowsForeground`：勾选标记可见，对勾填充引用条目前景；本批补锁条目前景引用 `Palette.Text`。

## 8. 复跑方式

```powershell
pwsh -NoProfile -File tools/run-menu-submenu.ps1
python tools/measure_menu_submenu.py --outdir artifacts/menu-submenu
```

门控：`DS_UI_MENU_SUBMENU=1`；产物目录可用 `DS_UI_MENU_SUBMENU_OUT` 覆盖。
