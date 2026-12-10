# P1-2 状态栏锁形开关越界 1px —— 复核证据

复核日期：2026-12-11；复核工作树基线 `6c2e5bf`，提交经 rebase 落地于 main `9ea7858`（产品代码未变）。

## 结论

**已修复（间隙 ≥0 且无裁切）。**

- 锁形 `statusIcon` ToggleButton 复核回读：`at=964.0,876.0 size=24.0,24.0`，`bottom=900.0`，`overBottom=0.0px`；不在 RenderBand 越界清单内。
- 图标墨框完全落在状态栏 24px 内容区（y=876..899），上边框行（875）与客户区末行（899）均无裁切墨点。
- #180（`a445ce8`）把状态栏 Border 总高 24→25（1px 上边框 + 24px 内容区），24×24 按钮吃满内容区；旧记录 bottom=901 / overBottom=1.0 的 1px 垂直越界已消除。

## 文件清单

| 文件 | 内容 |
| --- | --- |
| `final-shell.png` | smoke2 全链路（sqlite，35/35 PASS）深色主题整帧，1000×900 |
| `renderband-window.png` | RenderBand 自检自渲染整帧（浅色主题），1000×900 |
| `status-band-dark.png` / `status-band-light.png` | 状态栏整条带裁片（上边框行 + 24px 内容区） |
| `lock-zoom-dark.png` / `lock-zoom-light.png` | 锁形按钮 4× 最近邻放大裁片 |
| `measurements.txt` | 采集链路、RB 回读、像素实测、间隙量测与结论 |
| `geometry.txt` | 源码常量、坐标算式、#180 前后对照 |
| `measure-lock.ps1` | 只读像素量测与裁片脚本，可复跑 |
| `smoke2/` | smoke2 运行日志、步骤截图与 `smoke2-result.txt` |
| `renderband-stdout.txt` | RenderBand 自检标准输出（RB-METRIC / RB-OOB / RB-BUTTON 回读） |

## 环境限制

- 远程桌面工作区宽度受限，窗口 client 宽被钳到 1000（Height=900 正常保留）。状态栏底部停靠、高度固定 25px，垂直位置与高度不受宽度钳制影响；本次复核判定的是垂直方向 1px 越界。
- RB-OOB 中 11 条 `GridPagingBar` 后代为宽度钳制导致的横向溢出，属网格分页条布局议题，不在 P1-2 范围。
