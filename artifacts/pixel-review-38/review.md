# #38 视觉口径独立像素复核表

- 复核时间：2026-12-10（本地会话）
- 基线：`origin/main` = `1ab11c1`
- 方式：只读复核既有归档证据（各 `artifacts/<spec>/measurements.txt`、`*.detail.txt`、无头回读 JSON），未改产品/测试代码，未重新渲染控件。
- 结论分级：
  - **已复核（像素）**：离屏/真实帧位图上采到了对应色带或尺寸，实测值与口径一致。
  - **已复核（无头回读）**：像素带未采到，但 Measure/Arrange Bounds 或样式属性由无头断言锁定，实测回读值与口径一致。
  - **未采集**：像素证据缺失，仅有无头回读或完全未采；缺口与补采条件见 `artifacts/evidence-debt-41/debt.md`。

## 复核明细

| # | 口径项 | 期望口径 | 结论 | 证据路径 | 实测值 / 说明 |
| --- | --- | --- | --- | --- | --- |
| 1 | 菜单项高 | 24px | 已复核（像素） | `artifacts/menu-states-27/measurements.txt` | hover / pressed 填充带 rows 2-25，band_height=24px；无头回读 MinHeight=24 |
| 2 | 菜单内边距 | 8,0,8,0 | 已复核（无头回读） | `artifacts/menu-states-27/measurements.txt`、`menu-states.detail.txt` | ItemHorizontalPadding=8，padding=8,0,8,0；像素内边距未单独扫带 |
| 3 | 菜单悬停背景 | `#232528` | 已复核（像素） | `artifacts/menu-states-27/menu-hover.png` | 采样 rgb(35,37,40) `#232528` A=255，background match PASS；前景 `#DFE1E5` PASS |
| 4 | 菜单按下背景 | `#26303D` | 已复核（像素） | `artifacts/menu-states-27/menu-pressed.png` | 采样 rgb(38,48,61) `#26303D` A=255，background match PASS；前景 `#DFE1E5` PASS |
| 5 | 按钮高度 | 28px | **未采集**（像素带） | `artifacts/button-spec-29/measurements.txt` | 无头 Bounds 锁定 28.0；离屏未绘模板根背景，状态带 NOT_MEASURED，文本按钮 passed=0/4；像素色带待真实窗帧补采（A1） |
| 6 | 纯图标按钮尺寸 | 28×28 | **未采集**（像素带） | `artifacts/button-spec-29/measurements.txt` | 无头 Bounds 锁定 28×28；像素带 NOT_MEASURED，图标按钮 passed=0/4；待真实窗帧补采（A2） |
| 7 | 图标尺寸 | 16px | 已复核（无头 Bounds） | `artifacts/icon-size-30/measurements.txt`、`icon30.detail.txt` | 7 个图标 boxW/boxH=16.0，box/center 均 PASS；墨框 w 12–15、h 10–16；slot 随缩放档位的栅格复测见债务 A8 |
| 8 | 页签行高 | 28px | 已复核（像素） | `artifacts/tab-spec-31/measurements.txt` | strip-normal 采样 rowHeight=28.0px，PASS |
| 9 | 页签关闭热区 | 16×16 | 已复核（无头 Bounds + 墨框） | `artifacts/tab-spec-31/measurements.txt` | 热区 16×16 PASS；关闭图标墨框 12.0×12.0（图标墨框，非热区） |
| 10 | 溢出下拉条目高 | 24px | 已复核（像素） | `artifacts/tab-spec-31/measurements.txt` | overflow-item itemHeight=24.0px，PASS；隐藏 11 / 下拉条目 11 |
| 11 | 分割条热区 | 4px | 已复核（像素） | `artifacts/splitter-32/measurements.txt` | 常态/悬停热区 band_height=4（rows 0-3），PASS |
| 12 | 分割条常态色 | `#2F3136` | 已复核（像素） | `artifacts/splitter-32/splitter-normal.png` | 采样 rgb(47,49,54) `#2F3136` A=255，PASS |
| 13 | 分割条悬停色 | `#232528` | 已复核（像素） | `artifacts/splitter-32/splitter-hover.png` | 采样 rgb(35,37,40) `#232528` A=255，PASS |
| 14 | 浮层圆角 | 4px | 已复核（代理像素） | `artifacts/splitter-32/measure.json`、`overlay-search.png`、`overlay-switcher.png` | 浮层 body `#1E1F23` PASS；圆角代理：顶行首个不透明 x=3、左列首个不透明 y=3，首个全不透明 x/y=5，radius=4 PASS |
| 15 | 浮层阴影 | OffsetY=4 / Blur=12 / A=90 | **未采集**（投影带） | `artifacts/splitter-32/measure.json`、`measurements.txt` | 离屏裁剪到控件边界，外投影 pixels=0、max_alpha=0；阴影参数由无头属性回读锁定 OffsetY=4、Blur=12、black A=90；真实投影待补采（A3） |
| 16 | 树焦点选中 | `#214283` | 已复核（像素） | `artifacts/tree-states-26/measurements.txt` | focused-selected 采样 rgb(33,66,131) `#214283`，bandHeight=24px |
| 17 | 树失焦选中 | `#26303D` | 已复核（像素） | `artifacts/tree-states-26/measurements.txt` | unfocused-selected 采样 rgb(38,48,61) `#26303D`，bandHeight=24px |
| 18 | 树悬停 | `#232528` | 已复核（像素） | `artifacts/tree-states-26/measurements.txt` | hover 采样 rgb(35,37,40) `#232528`，bandHeight=24px |
| 19 | 树行高 | 24px | 已复核（像素 + #34 帧复测） | `artifacts/tree-states-26/measurements.txt`；`artifacts/zoom-34/measurements.txt` | 三态 bandHeight=24px；#34 100% 帧实测树行中位间距 24.2px |

## 汇总

- 复核条目合计：**19 项**。
- 已复核（像素 / 无头回读 / 代理像素）：**16 项**。
- **未采集：3 项** —— #5 按钮高 28 像素带、#6 纯图标 28×28 像素带、#15 浮层外投影带。
- 另有 1 项（#2 菜单内边距 8,0,8,0）仅有无头回读锁定，像素内边距未单独扫带，不记入「未采集」计数。
- 未采集项的缺口原因与补采条件，逐条登记在 `artifacts/evidence-debt-41/debt.md` A1/A2/A3。
- 复核边界：本轮未重跑渲染、未改产品或测试代码；#34 四档缩放实测尺寸另见 `artifacts/zoom-34/measurements.txt`。
