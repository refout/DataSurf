# 主窗渲染带审计：右缘竖带与底部横带

**结论**：在 1440×900、浅色、scaling=1.0 的自渲染位图里，窗口客户区内既没有右缘竖向文字残影，也没有底部横带。用户截图上那两条带落在客户区之外，取景范围包含了窗口背后的桌面与终端窗口。

- 审计日期：2026-12-09
- 基线提交：`0ec1d5b3`（#175 之后）
- 取证环境：Windows，`dotnet build DataSurf.slnx` Debug，96 DPI

## 1. 现象与来路

用户截图报告两处视觉异常：

1. 编辑器右侧出现竖向文字残影；
2. 窗口底部有一条被裁掉的自检横幅。

两条现象最初只在口头与小节记录里出现过，没有留存可复核的像素剖面，因此本轮把自检工具、量测脚本和结论一并入库，后续复跑不必重建环境。

## 2. 运行口径

自检门控在 `SelfCheckRunner.Entry.cs`：环境变量 `DS_UI_RENDERBAND` 非空时转交 `RenderBandSelfCheck.RunAsync`，记录窗口度量、遍历视觉树找越界控件、再把窗口自身渲染成 PNG。

```
dotnet build DataSurf.slnx
# 产物 src\DataSurf\bin\Debug\net11.0\DataSurf.exe
DS_UI_RENDERBAND=1
DS_UI_SHOT=<main-window.png 绝对路径>
DS_UI_DSRC2=1
DS_THEME=light
```

启动脚本见 `artifacts/renderbands/run-selfcheck.ps1`，量测脚本见同目录 `analyze-renderbands.ps1`、`analyze-crops.ps1`、`analyze-edge-profile.ps1`。

## 3. 窗口与位图尺寸

| 项 | 数值 |
|---|---|
| bounds | 0.0, 0.0, 1440.0, 900.0 |
| client | 1440.0 × 900.0 |
| scaling | 1.0 |
| frame dx / dy | 0.0 / 0.0 |
| 自渲染位图 | 1440 × 900 |

frame dx/dy 为 0，位图不含非客户区边框，量测坐标可以直接当客户区像素用。

位图整体：平均 RGB(251, 251, 252)，深色像素 1820 个，占 0.1%；四角均为 `#E9EAEE` 且 A=255，中心 `#FFFFFF`。四角不透明，说明内容层自带不透明底板，不存在材质把背后窗口透出来的情况。

## 4. 竖带与横带扫描

判据：亮度 L = 0.299R + 0.587G + 0.114B，深色取 L < 60；某列（行）在 ≥95% 的行（列）上同为深色，才算成带。

| 扫描 | 结果 | 峰值参照 |
|---|---|---|
| 逐列，整幅位图 | 无满足条件的连续竖列区间 | 单列深色占比最高 3.1%，落在 x=301（编辑器左沟槽） |
| 逐行，底部 y≥800 | 无满足条件的连续横行区间 | 单行深色占比最高 8.3%，落在 y=112（编辑器文本行） |

单列、单行峰值都在 10% 以下，且位置与编辑器内容有关，不是边缘带。

## 5. 编辑器右缘最后 40 列

| 列区间 | 深色行数 | 边缘交替次数 | 平均亮度 |
|---|---|---|---|
| x=1400..1431 | 0–4 | 0–8 | 250.4–252.7 |
| x=1432..1439 | 28 | 2 | 244.5 |

x=1432..1439 这 8 列的低亮度来自右下角锁形开关本身（`ToggleButton` 位于 1404,877，24×24），形状是方形控件，不是竖排字形的重复边缘。其余列没有成片的字形交替，竖向文字残影不成立。

## 6. 越界控件复核

越界判据：right > client.Width + 0.5 或 bottom > client.Height + 0.5。命中 2 条，属同一控件对：

| 控件 | 坐标 | 尺寸 | right | bottom | 水平越界 | 垂直越界 |
|---|---|---|---|---|---|---|
| `ToggleButton`（classes: unchecked statusIcon） | 1404.0, 877.0 | 24.0 × 24.0 | 1428.0 | 901.0 | −12.0（在客户区内） | +1.0 px |
| `PART_ContentPresenter` | 1404.0, 877.0 | 24.0 × 24.0 | 1428.0 | 901.0 | −12.0（在客户区内） | +1.0 px |

水平方向距右缘 12px，在客户区内；垂直方向底边超出 1.0px。这是亚像素级布局越界，宽度只有一个像素，画不出可见横带。若后续要清零，改状态栏这一行的垂直对齐即可，不必动布局主体。

## 7. 参考裁片与自渲染的同口径剖面对比

参考裁片取自用户截图（`artifacts/renderbands/ref/`），自渲染裁片取自本轮位图（`artifacts/renderbands/crops/`）。

| 区域 | 参考图 | 参考深色占比 / 平均亮度 | 自渲染深色占比 / 平均亮度 |
|---|---|---|---|
| 右缘 60px | `orig-right-strip.png`（60×2700） | 23.1% / 187.2 | 0.5% / 250.4 |
| 底部 32px | `orig-bottom-strip.png`（2880×32） | 28.5% / 156.7 | 0.0% / 235.5 |
| 角部 210×68 | `orig-corner.png`（420×135） | 19.5% / 192.3 | 2.1% / 235.6 |

参考图的深色占比 19.5%–28.5%，同一区域自渲染只有 0.0%–2.1%，两者不是同一画面的同一位置。

参考裁片里能认出的内容：

- 右缘竖条：上段浅色面板上有红色 o、i、r 与黑色 5；下段深藏青底上竖排重复白色 S 类字形。
- 底部横条：一行浅色底上写着提交信息“fix(grid): 就地单元格编辑器候选与编辑框同行排布，消除叠字重影 (#158)”，末段可见“Database · dsrc2 batch-a · memory> main”，深色横带压在这行文字下方。
- 角部：浅面板上有“emory: > main”与锁形图标，深藏青竖带位于裁片右缘、横带位于裁片底缘。

底部横条里的文字是终端里的 git log 输出，提交号 #158 属于本仓库历史；应用界面里没有任何横幅控件（`git grep banner` 在 `src` 下零命中）。

## 8. 归因

两条带都落在窗口客户区之外，成因是截图取景范围比窗口大，把窗口后面的桌面与终端拍进了画面。材质透出不成立：位图四角不透明，内容层自带底板。

这一条与 2026-12-09 早先的口述结论一致，本轮补上了可复核的数字与裁片，结论不再依赖单次肉眼观察。

## 9. 复跑步骤

1. `dotnet build DataSurf.slnx`；
2. 设第 2 节的四个环境变量，用 `artifacts/renderbands/run-selfcheck.ps1` 启动并等待进程退出；
3. `pwsh artifacts/renderbands/analyze-renderbands.ps1 -Png <位图路径>`，输出竖带、横带、右缘 40 列与越界控件；
4. 需要对比参考裁片时再跑 `analyze-crops.ps1`、`analyze-edge-profile.ps1`。

自检只读窗口状态，不改设置、不写连接配置；跑完进程自行退出。

## 10. 产物清单

| 路径 | 内容 |
|---|---|
| `artifacts/renderbands/main-window.png` | 本轮自渲染主窗 1440×900 |
| `artifacts/renderbands/desktop-stdout.txt` | 完整 RB-* 控制台日志 |
| `artifacts/renderbands/analysis.json` | 结构化量测结果（尺寸、扫描、40 列、越界、对比） |
| `artifacts/renderbands/summary.md` | 本轮取证小结 |
| `artifacts/renderbands/crops/self-*.png` | 自渲染右缘、底部、角部裁片 |
| `artifacts/renderbands/ref/orig-*.png` | 用户截图对应裁片 |
| `artifacts/renderbands/*.ps1` | 采集与量测脚本 |

## 11. 变更记录

- 2026-12-09：首次入库。自检类 `RenderBandSelfCheck` 与入口门控此前只存在于本地 stash，本轮连同证据一起提交；结论为窗口外取景，未改产品代码。
