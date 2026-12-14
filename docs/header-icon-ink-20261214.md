# 表头图标墨迹实测（2026-12-14）

表头类型标记、漏斗、排序箭头、未排序槽与分页条六钮，两侧都用真实像素量，不看控件声明的宽度高度。

## 取证方式

- **DataGrip 侧**：`artifacts/datagrip-ref/dg2026.3_grid_sort_none_light_100.png`（1564×777，浅色 100%）。
  列头带 y148–176 按亮度 <230 取前景，八连通聚成连通域，逐域回读外接框与最低合成灰度。
- **DataSurf 侧**：可运行宿主里的自检 `DS_UI_HEADER_INK=1`（`Shell/Grid/HeaderIconInkSelfCheck.cs`）。
  跑真实 Skia 后端把 `ResultGridView` 离屏渲成 `grid-header-100.png`，按控件在窗口内的实测矩形裁出
  九个图标小图（`header-type-glyph` / `header-funnel` / `header-sort-arrow` / `header-sort-idle` / `paging-0..5`），
  再由 `tools/measure_header_icon_ink.py` 按像素阈值量外接框并断言。

复现：

```powershell
$env:DS_UI_SHOT='artifacts/header-icon-ink/shell.png'; $env:DS_UI_HEADER_INK='1'
src\DataSurf\bin\Debug\net11.0\DataSurf.exe
python tools\measure_header_icon_ink.py --report artifacts\header-icon-ink\ink-bbox.md
```

## 量测结果（浅色 100%，合成灰度）

| 元素 | DataGrip 实测 | DataSurf 改前 | DataSurf 改后 |
| --- | --- | --- | --- |
| 列类型标记 | 16×14，灰度 111 | 6×7，灰度 145 | 10×10，灰度 101 |
| 漏斗（未激活） | 12×13，灰度 112.4 | 12×8，灰度 174 | 12×8，灰度 114.5 |
| 排序箭头（已排序） | — | 8×12，灰度 106 | 8×12，灰度 106 |
| 未排序槽 | 两段各 6×3，合计 6×11，灰度 110 | 2×10，灰度 193 | 2×10，灰度 112.1 |
| 分页条六钮 | — | 10–16px 高 | 10–16px 高，全部 ≥10px |

## 落值

- `HeaderIconMetrics.IdleOpacity` 0.30 → **0.81**：`Palette.Text`（#2B2F36）叠 0.81 后合成灰度 110，与 DG 同坐标一致。
- `HeaderIconMetrics.FunnelIdleOpacity` 0.50 → **0.93**：`Palette.Muted`（#5F6672）叠 0.93 后合成 111，对齐 DG 112.4。
- `HeaderIconMetrics.FunnelHoverOpacity` 0.90 → **1.0**：未激活态已到 0.93，悬停不能再比它淡；悬停的可见反馈靠圆角浅底。
- `ResultGridView.BaseTypeGlyphFontSize` 9 → **16**、类型标记方框 12 → **16**：墨迹高度 7px → 10px，达到表头 ≥10px 口径。

## 仍存在的形状差（转 #57）

两侧灰度已对齐，剩下的差是**字形本身**，属 §4.2 图标映射缺口，不在本项里改：

- DG 类型标记是 16×14 的品类图标（表/列形状），本侧仍是 `#/A/•` 字符，墨迹 10×10。
- DG 漏斗是描边三角 12×13，本侧 Fluent `filter` 为三横线，墨迹 12×8。
- DG 未排序标记是 6 宽双横段，本侧是 2 宽的双箭头，墨迹宽 2 对 6。

2026-12-14 补：这三条形状差还没改。§4.2 的另外五个图标已经按 DataGrip 原始资源定形（`docs/icon-map-20261214.md`）；
表头这里的类型标记、漏斗、未排序槽属于同一套资源，下一步按 `icons/col.svg`、`icons/funnel-gray.svg`、`icons/sortedSet.svg` 换形。
