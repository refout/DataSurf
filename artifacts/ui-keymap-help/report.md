# KEYMAP-HELP 快捷键帮助与状态反馈收口批次报告（wt/keymap-help → main）

## 1. 结果口径

| 指标 | 值 |
| --- | --- |
| 帮助条目（entries） | 22（与 `KeymapCatalog.Actions` 逐条一致） |
| 分组（groups） | 5（文件 / 编辑 / 导航 / 执行 / 工具窗；网格、调试预留空组） |
| 已接瞬时反馈（feedback） | 17 处调用点，全部走状态栏通道，无模态弹窗 |
| 截断条目（clipped） | 0（伪本地化 100%/150%/200% 下复测） |
| 测量文案条数（checked） | 22 |
| 资源键（en / zh） | 853 / 853，键集严格对齐；rebase 并入 #32 的 817 键后，本批净新增 36 键（另有 6 键与 #32 同名同值，已并集去重） |
| 全量测试 | 712 通过 / 0 失败（Core 391、Ui 183、Sql.Structure 62、Contract 37、Architecture 7、MySql 17、SqlServer 15） |
| 截图 | 20 张（见 §5） |

## 2. 自检输出原文

```
KEYMAPHELP entries=22 groups=5 feedback=17 clipped=0 checked=22
SHOT=.../keymap-help-light-100.png keymap-help
SHOT=.../smoke-main.png 1000x620
UI_SHOT=PASS
```

各主题 / 缩放 / 语言组合输出口径一致：`entries=22 groups=5 feedback=17 clipped=0 checked=22`。

## 3. 接线范围

### 3.1 快捷键帮助窗（新）

- 新增 `Shell/KeymapHelpWindow.cs`：「帮助 → 键盘快捷键」只读窗，三列 **动作 / 快捷键 / 分组**；
  快捷键列只读（编辑仍走设置页键位表），顶部搜索框按动作名 / 快捷键 / 分组实时过滤。
- 条目复用 `KeymapCatalog` 目录，快捷键按当前键位方案（default / idea / vscode）与用户覆盖解析，
  不另维护第二份绑定表；分组按目录顺序（文件 → 编辑 → 导航 → 执行 → 网格 → 工具窗 → 调试）展示。
- `KeymapCatalog` 条目补 `Group` 分组资源键；`Resolve` 对方案默认快捷键同样做归一化（两字母修饰键大写，如 `Alt+UP`）。
- 帮助入口由原 27 行硬编码中文 `InfoWindow` 替换为新帮助窗。

### 3.2 菜单瞬时反馈（17 处，状态栏通道）

统一走 `SetStatus` 状态栏消息通道并接线资源，不弹模态框：

| 资源键 | 反馈口径 |
| --- | --- |
| Baseline Cleared | 已清除比较基准 |
| Unique Values Copied | 已复制唯一值 |
| Non-Null Values Copied | 已复制非空值 |
| Null Row Numbers Copied | 已复制 NULL 行号 |
| Current Column Pinned | 已固定当前列 |
| No Column To Pin | 没有可固定的列 |
| All Columns Unpinned | 已取消列固定 |
| Column Names And Types Copied | 已复制列名与类型 |
| Result Query Copied | 已复制结果查询 |
| No Paging Sql | 当前没有分页 SQL |
| Paging Sql Copied | 已复制分页 SQL |
| No Statement Running | 当前没有正在执行的语句 |
| Stopping Execution | 正在停止执行… |
| Data Source List Refreshed | 数据库列表已刷新 |
| Not Connected Server Status | 尚未连接，无法查看服务器状态 |
| Not Connected Server Catalog | 尚未连接，无法读取服务器目录 |
| Connect A Data Source First | 先连接一个数据源 |

### 3.3 筛选 / 摘要拼接（占位符格式串）

- `Filter Summary`：`筛选“{0}”：{1} 项` / `Filtered "{0}": {1} item(s)`。
- `Filter Cleared`：已清除筛选（筛选清空、清除筛选两处复用）。
- `All Modes Shown`：已显示全部模式。
- 结果查询 / 分页 SQL 两个只读窗：标题、说明、空态（`No Execution Record` / `No Paging Sql`）均入资源；英文资源不含中文。

### 3.4 工具提示

- 编辑器页签关闭按钮 tooltip 接线 `Close`（`DockTabStrip.cs`）。
- 视图选项按钮 tooltip 接线 `View Options`。
- 结构树节点 tooltip 位于 `Schema/**`，按边界未改动（归属 ARC-2 / STRUCT-TOOLS 批次）。

### 3.5 自检与测试

- 新增 `Shell/KeymapHelpSelfCheck.cs`，gate `DS_UI_KEYMAPHELP=1`，支持
  `DS_UI_KEYMAPHELP_THEME` / `DS_UI_KEYMAPHELP_SCALE` / `DS_UI_KEYMAPHELP_SHOT` /
  `DS_UI_KEYMAPHELP_STATUS_SHOT` / `DS_UI_KEYMAPHELP_MENU_SHOT`。
- 新增 `tests/DataSurf.Ui.Tests/KeymapHelpTests.cs`：
  - 目录动作名 / 分组资源键 en、zh 均存在；
  - 三套方案默认快捷键非空；
  - 解析回落方案默认、用户覆盖优先；
  - 帮助条目数与目录一致、分组均在保留清单内。
- `I18nAlignmentTests` 把帮助窗加入硬编码 CJK 扫描清单；资源对齐 / 英文无中文 / 引用键存在既有断言保持通过。

## 4. 构建与格式

- 全量 `dotnet build DataSurf.slnx` 0 警告 0 错误。
- `dotnet format style --verify-no-changes`：本批新增 / 修改文件无未用 using；
  `DirectorySizeGuardTests.cs` 经反射核验 `ITestOutputHelper` 位于 `Xunit.Abstractions` 命名空间，
  该 using 被实际使用，`dotnet format style --diagnostics IDE0005` 不产生任何改动，
  故无单独 `style:` commit（IDE 报出的 IDE0005 为 stale analyzer 误报）。

### 4.1 rebase 冲突解决（ onto #32 / i18n3 合入后的 main）

- 8 个冲突文件按「两侧并存」口径解决：
  - `ui.resx` / `ui.zh-CN.resx`：两边键并集，以 #32 的 817 键为底并入本批独有 36 键，未丢任何一方键；
    同键值冲突 0 处；清完由 `tools/gen-i18n-resources.ps1` 重新生成 `I18nResources.g.cs`（未手改生成文件）。
  - `SettingsWindow.KeymapModel.cs` / `SettingsWindow.Keymap.cs`：保留 #32 的 `Ui.T` 取串改造 +
    本批的 `Group` 分组字段、`GroupOrder` 与行标题包装；搜索标签保留英文关键词（中文标签不入源码，避免硬编码 CJK）。
  - `ShellWindow.Menus.cs`：保留 #32 静态菜单取串 + 本批帮助窗入口、状态栏反馈、占位符格式串与 tooltip。
  - `FileSizeGuardTests.cs` / `I18nAlignmentTests.cs`：保留 main 侧新增断言（Generated/obj 豁免、18 个 Workspace 扫描文件）
    + 本批新增断言（`KeymapHelpWindow.cs` 入硬编码 CJK 扫描清单）。
- rebase 后复验：build 0 警告 0 错误、全量 712 测试通过、`dotnet format` 改动文件干净。
- 既有 2 条 IDE0005 在 `src/DataSurf.Agent/CliRunner.cs`、`CliRunner.Perf.cs`，属越界目录，按边界未动，列入遗留。
- `FileSizeGuardTests` 豁免 `**/Generated/**` 自动生成文件（资源字典由脚本一次性生成，不计入手写 1000 行上限）。

## 5. 截图清单（artifacts/ui-keymap-help/）

帮助窗矩阵：浅 / 深 × 100% / 150% / 200%，各两份（zh-CN 基线 + qps-ploc 伪本地化）。

| 文件 | 主题 / 缩放 / 语言 | 内容 |
| --- | --- | --- |
| keymap-help-light-100.png / -150 / -200 | 浅色 / 100·150·200 / zh-CN | 帮助窗 |
| keymap-help-dark-100.png / -150 / -200 | 深色 / 100·150·200 / zh-CN | 帮助窗 |
| keymap-help-light-100-pseudo.png / -150 / -200 | 浅色 / 100·150·200 / qps-ploc | 帮助窗伪本地化 |
| keymap-help-dark-100-pseudo.png / -150 / -200 | 深色 / 100·150·200 / qps-ploc | 帮助窗伪本地化 |
| keymap-help-status-light-100.png / -dark-100 | 明暗 / 100% / zh-CN | 主窗状态栏反馈 |
| keymap-help-light-100-pseudo-status.png / -dark-100-pseudo-status | 明暗 / 100% / qps-ploc | 状态栏伪本地化 |
| keymap-help-menu-light-100.png / -menu-dark-100 | 明暗 / 100% / zh-CN | 主窗（菜单弹出层见 §7 说明） |
| keymap-help-light-100-pseudo-menu.png / -dark-100-pseudo-menu | 明暗 / 100% / qps-ploc | 主窗伪本地化 |

## 6. 边界遵守

未改动 `Grid/**`、`Schema/**`、`Connections/**`、`Editors/**`、`Shell/SettingsWindow*` 页面逻辑。
设置页键位表仅做最小接线：行标题与搜索标签经 `Ui.T(action.Title)` 取当前语言文案，未改布局、编辑与冲突判定逻辑。

## 7. 未接线 / 遗留项

| 遗留项 | 位置 | 归属 |
| --- | --- | --- |
| 主菜单 / 工具窗 / 书签 / 页签 / 树筛选 / SQL 模板等静态菜单标题仍为中文字面量 | `ShellWindow.Menus.cs` | 后续 i18n 菜单批次 |
| 「关于 DataSurf」说明窗正文硬编码中文 | `ShellWindow.Menus.cs` About 项 | 后续文案批次 |
| 结构树节点 tooltip / 类型名 / 右键菜单 | `Schema/**` | ARC-2 / STRUCT-TOOLS 批次 |
| 结果网格表头 / 筛选 / 右键 / 分页文案 | `Grid/**` | ARC-1 / GRID-PERF 批次 |
| 编辑器页签完整 tooltip（标题镜像）、SQL 模板 / 文本变换目录标题 | `Editors/**`、catalog 来源 | 编辑器批次 |
| Agent 目录 2 条 IDE0005 未用 using | `src/DataSurf.Agent/**` | 越界，随 Agent 批次处理 |
| 菜单 Flyout 弹出层在离屏 `RenderTargetBitmap` 渲染时不进入主窗视觉树，菜单展开截图为外壳主窗帧；弹出层展开态需桌面级截屏另行取证 | 菜单自检 | 视觉批次 |
| 网格、调试分组暂无目录动作，帮助窗保留空组位，待对应键位接入后自动出现 | `KeymapCatalog.GroupOrder` | 后续键位补充 |
