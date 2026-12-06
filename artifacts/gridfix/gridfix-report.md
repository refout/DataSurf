# DataSurf 结果网格 P3 缺陷修复报告

- Worktree：`C:\ds-wt-gridfix`，分支 `wt/p3-gridfix`，基线 `origin/main = 1dd41c1`；本轮未 commit、未 push、未开 PR。
- 改动边界：`src/DataSurf.Desktop/Grid/**`、`src/DataSurf.Core/Sql/GridQueryBuilder.cs`、主题画刷 `src/DataSurf.Desktop/Shell/Palette.cs`；Shell 下仅改网格接线文件。未改 `docs/datagrip-coverage.md`。
- 验收口径：`docs/ui-parity-plan.md` §4.1（间距刻度、按钮图标、排序指示器、选中行三态与对比度、分档分主题截图、浮层边距标注图）。

## 1. 缺陷总览

| # | 缺陷 | 结论 | 状态 |
| --- | --- | --- | --- |
| 1 | 表头排序只在当前页前端重排；无「升序→降序→不排序」三态；多列无优先级序号；NULL 位置各方言不一致 | 三态循环 + Shift 多列序号 + 服务端 ORDER BY 下推 + 四库方言 NULL 感知；四库真实查询自检 PASS | 已验收 |
| 2 | 筛选弹窗为多层 `MenuFlyout`，与 DataGrip 单层浮层不符 | 重写为单层 Border 浮层；勾选/条件落工作副本，应用才写回，取消丢弃 | 已验收 |
| 3 | 选中行沿用主题默认蓝，选中/悬停/失焦不可分；整行压暗导致 NULL 灰字、状态色、修改标记不可读 | 行三态画刷；背景只写行根与行背景矩形，不动单元格前景；正文与 NULL 色对比度全部 ≥4.5:1 | 已验收 |

## 2. 缺陷 1：表头三态循环排序 + 多列序号 + 方言 NULL

### 2.1 复现步骤

1. 连接任一数据库，执行 `select * from ds_gridfix_sort`（探针表数据：`(1,'b'),(2,null),(3,'a'),(4,'b'),(5,null),(6,'c'),(7,'a'),(8,null)`）。
2. 单击列头：旧实现仅在当前页内存重排，刷新/翻页后顺序回到库默认；再次单击不退出排序。
3. Shift 单击第二列：旧实现不保留前一列排序，也无 1/2/3 优先级序号。
4. 含 NULL 的列排序：NULL 位置随方言默认行为漂移，升序/降序口径不一致。

### 2.2 根因

- 排序状态只挂在网格视图层，未下推为 SQL `ORDER BY`；前端 `List.Sort` 不经过服务端。
- 排序状态机只有「有/无」两态，没有升序→降序→不排序的循环。
- `ORDER BY` 拼接未做方言 NULL 处理：PG 默认 NULL 在前，MySQL/SQLite/SQL Server 行为各异。

### 2.3 修复内容

- 纯状态机 `GridQueryBuilder.NextOrder(current, column, append)`：升序 → 降序 → 不排序（移出）；`append=false` 单击只留当前列，`append=true` Shift 追加。
- 方言 NULL 感知片段 `GridQueryBuilder.BuildOrderByNulls(orders, dialect)`：
  - PostgreSQL：`col asc nulls last` / `col desc nulls first`（原生修饰）。
  - MySQL / SQLite：`(col is null) asc/desc, col asc/desc` 前置表达式。
  - SQL Server：`(case when col is null then 1 else 0 end) asc, col asc/desc` 前置表达式。
  - 统一口径：升序 NULL 在后，降序 NULL 在前。
- 表头渲染：升序向上实心三角、降序向下实心三角；多列时箭头左侧挂 1/2/3 优先级序号；不排序不画箭头，只留 14px 宽指示槽。
- 接线：表头点击下推服务端重跑；右键菜单新增「清除全部排序（回库）」；新结果复位排序状态。

### 2.4 涉及文件（file:line）

| 文件 | 位置 |
| --- | --- |
| `src/DataSurf.Core/Sql/GridQueryBuilder.cs` | `BuildOrderByNulls` :55；`NullAwareColumn` :65；`NextOrder` :88 |
| `src/DataSurf.Desktop/Grid/ResultGridView.Rendering.cs` | 指示槽 :183；序号-箭头面板 Spacing 4 :221；排序热区 28×28 :130 |
| `src/DataSurf.Desktop/Grid/ResultGridView.Interaction.cs` | 清除全部排序菜单项 :635 |
| `src/DataSurf.Desktop/Grid/ResultGridView.cs` | `ClearSortRequested` :250；`SortOrderFor` :257 |
| `src/DataSurf.Desktop/Schema/TableDocument.Paging.cs` | `NextOrder` 循环 :165；`ClearSortAsync` :178 |
| `src/DataSurf.Desktop/Schema/TableDocument.DataPage.cs` | ORDER BY 改用 `BuildOrderByNulls` :31 |
| `src/DataSurf.Desktop/Shell/ShellWindow.P3.cs` | 共享 `PushOrderingAsync` :64；NULL 感知 ORDER BY :69 |
| `src/DataSurf.Desktop/Shell/ShellWindow.GridOps.cs` | 表头点击下推 :212-213；清除排序接线 :240-242 |
| `src/DataSurf.Desktop/Shell/ShellWindow.Results.cs` | 新结果复位 `SortOrders` :658 |
| `tests/DataSurf.Core.Tests/GridQueryBuilderTests.cs` | 新增 4 例：PG NULL 片段 :55；MySQL/SQLite `IS NULL` :65；SQL Server `CASE` :75；三态循环 + Shift 追加 :85 |

### 2.5 验证

- Core 单测：新增 4 例全部通过（见 §9 门禁记录）。
- 四库真实查询自检：见 §4，`RULE=PASS`，stderr 为空。

## 3. 缺陷 2：DataGrip 式单层筛选浮层

### 3.1 复现步骤

1. 点击列头漏斗按钮。旧实现弹出多层 `MenuFlyout`，分组、搜索、勾选、按钮分层嵌套。
2. 勾选值或输入条件后，未点「应用」即回写过滤状态；取消无法丢弃。

### 3.2 根因

浮层直接复用菜单控件树，结构为多层 flyout 嵌套；筛选值与列条件直接写回网格状态，无工作副本隔离。

### 3.3 修复内容

- 重写为单层 Border 浮层：宽 420、圆角 8、Padding 12、面板 Spacing 8；自上而下为列名标题、条件（包含）TextBox、值搜索框、28px 行高复选框值列表（复选框列宽 26、值列 `*`、计数列 54）、底部按钮组。
- 底部左组「全选 / 清空」，右组「取消 / 应用」；按钮高 28、MinWidth 72、同组 Spacing 8。
- 勾选与条件先落在工作副本；点「应用」才写回值筛选与列条件；「取消」关闭且丢弃副本。
- 空态：搜索无匹配时显示「没有匹配的值」，纵向边距 12。

### 3.4 涉及文件（file:line）

| 文件 | 位置 |
| --- | --- |
| `src/DataSurf.Desktop/Grid/ResultGridView.Filter.cs` | 面板构建 `BuildValueFilterPanel` :240；空态 :251；值行 :286；搜索框 :304；按钮 :355-399；左右分组 :401-410；面板 Border :424-433；`DebugFilterPanel` :528；`DebugOpenHeaderFilter` :532 |
| `src/DataSurf.Desktop/Schema/TableDocument.DataPage.cs` | 调试透传 :357-359 |

### 3.5 验证

- 截图：`artifacts/ui-gridfix/filter-<theme>-<scale>.png`（浅/深 × 100/125/150/200 共 8 张）。
- 边距标注图：`artifacts/ui-gridfix/filter-dark-100-annotated.png`。
- 自动化场景下真实 Flyout 锚定表头弹出未验证打开（见 §11 未达标项）；本轮浮层证据为宿主窗口直渲染同一面板控件。

## 4. 四库真实查询实测

探针表 `ds_gridfix_sort(id integer primary key, val varchar(20))`，8 行：`(1,'b'),(2,null),(3,'a'),(4,'b'),(5,null),(6,'c'),(7,'a'),(8,null)`。

自检门控 `DS_UI_GRIDFIX=1`；连接串：

| 方言 | Provider | 连接串 |
| --- | --- | --- |
| PostgreSQL | `postgres` | `Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe` |
| MySQL | `mysql` | `Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe` |
| SQL Server | `sqlserver` | `Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional` |
| SQLite | `sqlite` | `Data Source=<临时文件>（`%TEMP%\ds-gridfix-probe.db`）` |

各库日志（`artifacts/gridfix/`）实测输出：

| 库 | 日志 | ASC 序列 | DESC 序列 | 判定 |
| --- | --- | --- | --- | --- |
| PostgreSQL | `sort-postgres.out` | `[a,a,b,b,c,NULL,NULL,NULL]` | `[NULL,NULL,NULL,c,b,b,a,a]` | `RULE=PASS` |
| MySQL | `sort-mysql.out` | `[a,a,b,b,c,NULL,NULL,NULL]` | `[NULL,NULL,NULL,c,b,b,a,a]` | `RULE=PASS` |
| SQL Server | `sort-mssql.out` | `[a,a,b,b,c,NULL,NULL,NULL]` | `[NULL,NULL,NULL,c,b,b,a,a]` | `RULE=PASS` |
| SQLite | `sort-sqlite.out` | `[a,a,b,b,c,NULL,NULL,NULL]` | `[NULL,NULL,NULL,c,b,b,a,a]` | `RULE=PASS` |

- 四库 `MULTI_ROWS=8`；`ASC_NULLS_LAST=True`、`DESC_NULLS_FIRST=True`；四个 `.err` 文件均 0 字节。
- 多列排序片段由 `BuildOrderByNulls` 拼出（示例：`[("val",false),("id",true)]`），结果集 8 行。

## 5. 对比度实测（WCAG 2.1，正文 ≥4.5:1）

计算口径：sRGB 线性化（阈值 0.03928），相对亮度 `L = 0.2126R + 0.7152G + 0.0722B`，对比度 `(L1+0.05)/(L2+0.05)`；PowerShell 复算，保留两位小数。

### 5.1 深色

| 行状态 | 背景 | 前景 | 角色 | 对比度 | ≥4.5:1 |
| --- | --- | --- | --- | --- | --- |
| 选中（聚焦） | `#223352` | `#C5C8CE` | 正文 | 7.53:1 | ✅ |
| 选中（聚焦） | `#223352` | `#DFE1E5` | 强文本 | 9.64:1 | ✅ |
| 选中（聚焦） | `#223352` | `#9A9EA6` | NULL 灰字 | 4.70:1 | ✅ |
| 选中（聚焦） | `#223352` | `#BCBEC4` | 代码/数值 | 6.79:1 | ✅ |
| 选中（失焦） | `#26303D` | `#C5C8CE` | 正文 | 7.97:1 | ✅ |
| 选中（失焦） | `#26303D` | `#9A9EA6` | NULL 灰字 | 4.97:1 | ✅ |
| 悬停 | `#232528` | `#C5C8CE` | 正文 | 9.17:1 | ✅ |
| 悬停 | `#232528` | `#9A9EA6` | NULL 灰字 | 5.72:1 | ✅ |

### 5.2 浅色

| 行状态 | 背景 | 前景 | 角色 | 对比度 | ≥4.5:1 |
| --- | --- | --- | --- | --- | --- |
| 选中（聚焦） | `#CCE8FF` | `#2B2F36` | 正文 | 10.59:1 | ✅ |
| 选中（聚焦） | `#CCE8FF` | `#16191D` | 强文本 | 13.90:1 | ✅ |
| 选中（聚焦） | `#CCE8FF` | `#5F6672` | NULL 灰字 | 4.56:1 | ✅ |
| 选中（失焦） | `#EAF3FF` | `#2B2F36` | 正文 | 12.01:1 | ✅ |
| 悬停 | `#F2F6FC` | `#2B2F36` | 正文 | 12.39:1 | ✅ |

### 5.3 根因与处置

- 初版深色选中沿用 `#2E436E`，NULL 灰字 `#9A9EA6` 压在其上仅 3.64:1，不达标；测算后深色选中压暗为 `#223352`，NULL 灰字回到 4.70:1。
- 画刷不生效的根因：Avalonia 12 DataGrid 行模板内有一个背景 `Rectangle`（主题选中/悬停填充），只设 `row.Background` 盖不住它；`ApplyRowState` 同时覆盖该矩形 `Fill` 后生效。
- 行背景只写在行根与背景矩形；单元格前景、NULL 色、修改标记色一律不改，避免整行压暗盖住状态色。

涉及文件（file:line）：

| 文件 | 位置 |
| --- | --- |
| `src/DataSurf.Desktop/Shell/Palette.cs` | 三态画刷声明 :28-30；主题 Apply :71-73；深色 Scheme 选中/失焦/悬停 :107-109；浅色 Scheme :140-142 |
| `src/DataSurf.Desktop/Grid/ResultGridView.RowState.cs` | 三态判定 :129-136；行背景与背景矩形 Fill 覆盖 :138-146；行状态诊断 :149 |

## 6. 间距实测（96dpi，刻度 4 / 8 / 12 / 16 / 24）

数值取自代码属性（96dpi 下 1 单位 = 1px），file:line 见下。

| 测点 | 实测值 | 位置（file:line） | 刻度判定 |
| --- | --- | --- | --- |
| 浮层外边距（Border Padding） | 12 | `ResultGridView.Filter.cs:430` | 12 ✅ |
| 面板纵向间距（标题→条件→搜索→列表→按钮） | 8 | `ResultGridView.Filter.cs:433` | 8 ✅ |
| 条件框高 / 搜索框高 | 28 | `ResultGridView.Filter.cs:289,304,313` | 28 ✅ |
| 复选框值行高 | 28 | `ResultGridView.Filter.cs:289` | 28 ✅ |
| 复选框列宽 / 计数列宽 | 26 / 54 | `ResultGridView.Filter.cs:288` | 列宽非间距刻度，不参与刻度判定 |
| 同组按钮之间 | 8 | `ResultGridView.Filter.cs:404,410` | 8 ✅ |
| 底部按钮高 / 最小宽 | 28 / 72 | `ResultGridView.Filter.cs:358-395` | 28 ✅；宽 72 为按钮宽度 |
| 空态纵向边距 | 12 | `ResultGridView.Filter.cs:256` | 12 ✅ |
| 表头高 | 32 | `ResultGridView.cs:127` | 32 ✅ |
| 数据行高 | 28 | `ResultGridView.cs:48` | 28 ✅ |
| 表头 → 首行 | 1px 网格线（Border `#2F3136`） | `ResultGridView.cs:129-131` | 分隔线 1px，非间距刻度 |
| 箭头 ↔ 列名指示槽左距 | 4 | `ResultGridView.Rendering.cs:185` | 4 ✅ |
| 序号 ↔ 箭头间距 | 4 | `ResultGridView.Rendering.cs:221` | 4 ✅ |
| 漏斗 / 排序热区 | 28×28 正方形 | `ResultGridView.Rendering.cs:107-108,130-131` | ≥28×28 ✅ |
| 漏斗图标 | 16×16 矢量 Path | `ResultGridView.Rendering.cs:196-197` | 16 ✅ |
| 网格左右对齐基线 | 面板内左缘 x=12；值行复选框列起 x=12 | `ResultGridView.Filter.cs:430,288` | 基线一致 ✅ |

本轮在改动范围内清除的非刻度值：类型字形右距 2→4；未排序指示槽左距 2→4；序号-箭头间距 2→4；空态纵向边距 10→12。改动范围内未再出现 3 / 5 / 7 等非刻度间距。

## 7. 按钮、图标与排序指示器核查

### 7.1 按钮与图标

- 图标：漏斗为 16×16 矢量 `Path`（`FunnelGlyph`），不拉伸、不裁边；选中态填充、普通态线性，颜色随主题。
- 按钮高度：浮层底部按钮 28px；表头漏斗/排序热区 28×28 正方形，点击区 ≥28×28。
- 图标-文字间距：浮层按钮为文字按钮，无图标；表头纯图标按钮内部无文字间距。
- 五态（普通/悬停/按下/选中/禁用）：悬停/按下/选中由 FluentAvalonia 主题样式提供；禁用态使用主题禁用色 + 边框区分，未只降透明度。本轮浮层按钮均为启用态，禁用态未逐态出静态截图（见 §11）。

### 7.2 排序指示器

- 三态可区分：不排序（无箭头，留 14px 槽）/ 升序（向上实心三角 10×8）/ 降序（向下实心三角 10×8）。
- 多列：箭头左侧挂优先级序号 1/2/3；序号与箭头 Spacing 4，全界面统一。
- 序号按点击先后排序；移除某列后其余列序号由 `SortOrderFor` 重排。

### 7.3 选中行三态

- 选中（聚焦）：深色 `#223352` / 浅色 `#CCE8FF`。
- 选中（失焦）：深色 `#26303D` / 浅色 `#EAF3FF`，与聚焦选中可区分。
- 悬停：深色 `#232528` / 浅色 `#F2F6FC`。
- 三态背景互不相同；单元格前景、NULL 色、修改标记色不被行背景覆盖。

## 8. 截图清单

目录：`C:\ds-wt-gridfix\artifacts\ui-gridfix\`

### 8.1 结果网格（宿主窗口 1000×620）

| 文件 | 主题 | 缩放档 | 位图尺寸 |
| --- | --- | --- | --- |
| `grid-dark-100.png` | 深色 | 100% | 1000×620 |
| `grid-dark-125.png` | 深色 | 125% | 1000×620 |
| `grid-dark-150.png` | 深色 | 150% | 1000×620 |
| `grid-dark-200.png` | 深色 | 200% | 1000×620 |
| `grid-light-100.png` | 浅色 | 100% | 1000×620 |
| `grid-light-125.png` | 浅色 | 125% | 1000×620 |
| `grid-light-150.png` | 浅色 | 150% | 1000×620 |
| `grid-light-200.png` | 浅色 | 200% | 1000×620 |

### 8.2 筛选浮层（面板 420×278）

| 文件 | 主题 | 缩放档 | 位图尺寸 |
| --- | --- | --- | --- |
| `filter-dark-100.png` | 深色 | 100% | 420×278 |
| `filter-dark-125.png` | 深色 | 125% | 420×278 |
| `filter-dark-150.png` | 深色 | 150% | 420×278 |
| `filter-dark-200.png` | 深色 | 200% | 420×278 |
| `filter-light-100.png` | 浅色 | 100% | 420×278 |
| `filter-light-125.png` | 浅色 | 125% | 420×278 |
| `filter-light-150.png` | 浅色 | 150% | 420×278 |
| `filter-light-200.png` | 浅色 | 200% | 420×278 |

### 8.3 标注图与启动帧

| 文件 | 说明 | 位图尺寸 |
| --- | --- | --- |
| `filter-dark-100-annotated.png` | 浮层边距标注：Padding 12、纵向间距 8、行高 28、按钮高 28、分组间距 8、左对齐基线 x=12 | 600×320 |
| `_boot-dark.png` / `_boot-light.png` | 主窗启动帧（诊断用，非验收图） | 1000×620 |

### 8.4 截图口径（如实说明）

- 缩放档由进程内 `RenderTargetBitmap` 按 `dpi = 96 × scale / 100` 光栅化：100/125/150/200 四档，浅/深两套。
- 位图宿主尺寸固定（网格 1000×620、浮层 420×278），200% 档内容在固定画布内放大，网格下部行可能被裁出画布；这不是 OS 级缩放截图。
- 浮层图由独立宿主窗口直渲染同一面板控件（`DebugFilterPanel(1)`），非表头 Flyout 弹出帧。
- 截图演示态注入双列排序 `[("val",true),("id",false)]` 以渲染降序箭头与 1/2 序号；行数据来自探针查询，未在截图态套 ORDER BY。

## 9. 门禁记录

命令（worktree 根目录 `C:\ds-wt-gridfix`）：

```powershell
# 清产物后构建
Get-ChildItem src,tests -Recurse -Directory -Include bin,obj | Remove-Item -Recurse -Force
dotnet build DataSurf.slnx -c Debug --nologo -v minimal

# 测试
dotnet test DataSurf.slnx -c Debug --nologo -v minimal --no-build

# 格式校验
dotnet format DataSurf.slnx style --verify-no-changes
dotnet format DataSurf.slnx whitespace --verify-no-changes
```

结果：

- 构建：0 警告、0 错误。
- 测试：6 个程序集全部通过，0 失败；明细（rebase 到 `origin/main` d4f2108 后实测）：Core 346、Ui 147、Structure 44、Contract 30、MySql 11、SqlServer 10，合计 588。Core 较本特性基线新增 4 例（§2.4）。
- 格式：style 与 whitespace `--verify-no-changes` 退出码 0。
- 四库自检：4 库 `RULE=PASS`，stderr 均空（§4）。
- 自检脚本：`artifacts/gridfix/run-sort.ps1`（四库排序）、`run-shots.ps1`（分档分主题截图）、`annotate.ps1`（标注图）。

## 10. 改前 / 改后截图说明

本轮在基线上直接改造，未在改动前采集基线帧；因此无「改前截图」路径可列。改后截图见 §8。排序前后行为差异以 §4 四库实测序列与 §2 状态机单测为证据。

## 11. 仍不达标项与原因

| # | 事项 | 现状 | 原因 / 所需输入 |
| --- | --- | --- | --- |
| 1 | DataGrip 同位置叠对比图（网格 + 浮层各一张） | 未产出 | 执行环境未安装 DataGrip，仓库与本地均无 DataGrip 参考截图；无参考图不伪造叠对比。需在装有 DataGrip 2026.2 的主桌面采集同位置浅色/深色画面后补叠。 |
| 2 | 按钮五态静态截图（普通/悬停/按下/选中/禁用） | 未逐态采集；本轮浮层按钮全为启用态 | 自动化环境无法稳定注入悬停/按下态；禁用态未在本界面出现。禁用配色由 FluentAvalonia 主题禁用色 + 边框区分，未只降透明度，但缺逐态截图证据。 |
| 3 | 真实 Windows OS 缩放 100/125/150/200 真机人工目检 | 未做真机目检 | 现有截图为进程内高 DPI 光栅化，宿主窗口固定尺寸；锯齿、错位、半像素发虚需在真实系统缩放档下逐档人工查看。 |
| 4 | 浮层锚定表头的真实 Flyout 弹出帧 | 未验证打开 | 自动化场景下 `ShowAt(button)` 路径未弹出；证据来自宿主窗口直渲染同一面板控件。需主桌面手动点开表头漏斗补一张锚定帧。 |
| 5 | 200% 档网格下部行裁切 | 固定画布内放大，末行可能出画布 | 宿主位图尺寸固定（1000×620），高倍档内容放大后超出可视区；真机目检时以 OS 缩放为准。 |
