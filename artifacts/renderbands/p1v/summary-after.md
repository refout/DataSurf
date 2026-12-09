# RenderBand 取证小结：主窗 1440×900 浅色自渲染实测

## 一、运行口径

- worktree：`C:\ds-wt-rb-20261209`，分支 `chore/renderband-evidence-20261209`，基线 `0ec1d5b3`。
- 门控环境变量：`DS_UI_RENDERBAND=1`、`DS_UI_SHOT=<main-window.png 绝对路径>`、`DS_UI_DSRC2=1`、`DS_THEME=light`。
- 编译：`dotnet build DataSurf.slnx`（Debug），产物 `src\DataSurf\bin\Debug\net11.0\DataSurf.exe`。
- 自检代码取自 `stash@{4}^3`，`SelfCheckRunner.Entry.cs` 在 `await Task.Delay(1500);` 前插入 6 行门控；未提交、未推送，改动仅留在本 worktree。

## 二、窗口与位图尺寸（RB-METRIC / RB-FRAME）

| 项 | 数值 |
|---|---|
| bounds | 0.0,0.0,1440.0,900.0 |
| client | 1440.0,900.0 |
| scaling | 1.0 |
| frame dx / dy | 0.0 / 0.0 |
| 自渲染位图 | 1440×900（RB-SHOT 确认） |

frame dx/dy 均为 0：位图不含非客户区边框，位图尺寸与 client 完全一致，量测坐标直接对应客户区像素。

位图基础统计：平均 RGB(251,251,252)，`#FBFBFC`；深色像素 1820，占比 0.1%；四角采样 `#E9EAEE`（A=255 不透明），中心 `#FFFFFF`。

## 三、竖带 / 横带扫描判据与结果

判据：亮度 L = 0.299R + 0.587G + 0.114B，深色阈值 L<60。

### 竖带（逐列，整幅位图）
- 条件：某列在 ≥95% 行上为同一深色。
- 结果：**无满足条件的连续竖列区间**。
- 参照峰值：全图单列深色占比峰值 3.1%，出现在 x=301（编辑器左沟槽区域）。

### 横带（逐行，底部 y≥800）
- 条件：某行在 ≥95% 列上为同一深色。
- 结果：**无满足条件的连续横行区间**。
- 参照峰值：全图单行深色占比峰值 8.3%，出现在 y=112（编辑器文本行）。

## 四、编辑器右缘最后 40 列（x=1400..1439）字形边缘代理指标

除右下角锁形开关按钮区域外，右缘列无高频竖向字形边缘：

- x=1400..1431：深色行 0–4 行，边缘交替 0–8 次，平均亮度 250.4–252.7。
- x=1432..1439：深色行 28 行，边缘交替 2 次，平均亮度 244.5；该 8 列对应右下角锁形开关（RB-BUTTON ToggleButton at=1404,877，24×24）。

结论：右缘不存在成片竖向字形残影；唯一深色集中区是右下角锁按钮本身。

## 五、RB-OOB 逐条复核（client=1440×900）

自检越界判据：right > client.Width+0.5 或 bottom > client.Height+0.5。共 2 条，属同一控件对：

| 控件 | 坐标 at | 尺寸 size | right | bottom | 水平越界 | 垂直越界 | 判定 |
|---|---|---|---|---|---|---|---|
| ToggleButton（statusIcon） | 1404.0,877.0 | 24.0×24.0 | 1428.0 | 901.0 | -12.0（在内） | +1.0 px | 仅底边超 1.0px |
| ContentPresenter（PART_ContentPresenter） | 1404.0,877.0 | 24.0×24.0 | 1428.0 | 901.0 | -12.0（在内） | +1.0 px | 随父控件 |

两条均为右下角锁形开关按钮及其内容呈现器。水平方向 right=1428，距 client 右缘 12px，在客户区内；垂直方向 bottom=901，仅超 client 底边 1.0px，属亚像素级布局越界，不构成可见横带。

## 六、stash 参考裁剪 vs 自渲染同口径剖面

| 区域 | 参考图（stash） | 参考深色占比 / 平均亮度 | 自渲染对应区 | 自渲染深色占比 / 平均亮度 |
|---|---|---|---|---|
| 右缘 60px | orig-right-strip.png 60×2700 | 23.1% / 187.2 | self-right-strip 60px 全高 | 0.5% / 250.4 |
| 底部 32px | orig-bottom-strip.png 2880×32 | 28.5% / 156.7 | self-bottom-strip 全宽 32px | 0.0% / 235.5 |
| 角部 210×68 | orig-corner.png 420×135 | 19.5% / 192.3 | self-corner 210×68 | 2.1% / 235.6 |

参考图深色占比 19.5%–28.5%，自渲染对应区深色占比 0.0%–2.1%，剖面差异显著。

### 参考裁片内可辨字符（如实记录）

- 右缘竖条（orig-right-strip）：上段浅色面板内可见红色 o、i、r 与黑色 5；下段深藏青底上叠排白色类 S 字形，竖排重复。
- 底部横条（orig-bottom-strip）：浅色行内可辨提交信息「fix(grid): 就地单元格编辑器候选与编辑框同行排布，消除叠字重影 (#158)」；末段可见「Database · dsrc2 batch-a · memory> main」；深色横带位于提交信息行下方。
- 角部（orig-corner）：浅面板内可见「emory: > main」与锁形图标；深藏青竖带在裁片右缘、横带在裁片底缘。

## 七、结论与归因

1. **编辑器右侧竖向文字残影**：自渲染位图右缘最后 40 列无成片深色竖带，也无高频竖向字形边缘；深色仅集中在右下角锁形开关按钮（x=1432..1439，28 行）。窗口自身渲染范围内**不存在**该竖向残影。
2. **窗口底部被裁的自检横幅**：main 上不存在任何 banner/横幅 控件（git grep banner 零命中）；自渲染底部 32px 深色占比 0.0%。窗口自身渲染范围内**不存在**该横带。
3. **现象归因**：两条带落在窗口客户区之外，属于**窗口外取景**（原始截图取景范围包含窗口外的桌面/终端背景），不是应用自身渲染范围内的真实缺陷。材质透出不成立：自渲染位图四角为不透明浅灰 `#E9EAEE`、内容层自带不透明底板。
4. 唯一越界项为右下角锁形开关按钮及其 ContentPresenter，底边超 client 1.0px，水平方向在客户区内，属亚像素级布局越界，不构成可见横/竖带。

## 八、产物清单（worktree 内绝对路径）

- 自渲染截图：`C:\ds-wt-rb-20261209\artifacts\renderbands\main-window.png`
- 控制台日志：`C:\ds-wt-rb-20261209\artifacts\renderbands\desktop-stdout.log`（stderr 为空文件）
- 采集脚本：`C:\ds-wt-rb-20261209\artifacts\renderbands\run-selfcheck.ps1`
- 量测脚本：`analyze-renderbands.ps1`、`analyze-crops.ps1`、`analyze-edge-profile.ps1`
- 结构化数字：`analysis.json`
- 剖面裁剪：`crops\self-right-strip.png`、`crops\self-bottom-strip.png`、`crops\self-corner.png`
- 参考裁片与放大分段：`ref\`、`ref-self\`、`ref-zoom\`
