# P4-i18n 底座批次交付报告

## 1. 分支与基线

- 工作分支：`wt/p4-i18n`（独立 worktree：`C:\ds-wt-i18n`）
- 基线：`origin/main = 1dd41c1b363ea241d4d034b36d288d85f6cf80fe`
- 未 push、未建 PR、未改 main；本批次改动未 commit。
- 边界遵守：未改 `Connections/`、`Grid/`、`Schema/` 既有文件；未改 `docs/datagrip-coverage.md`。

## 2. 资源键数量

| 资源 | 键数量 |
| --- | --- |
| en-US（`ui.resx`，canonical key = DataGrip 英文原词） | 380 |
| zh-CN（`ui.zh-CN.resx`，翻译值） | 380 |
| 生成静态字典 `I18nResources.g.cs` | 779 行（en/zh 两份 `Dictionary<string,string>`，Ordinal 比较） |

en/zh 键集合由 `tools/gen-i18n-resources.ps1` 校验对齐：缺译或多余键直接失败，本批次 0 缺失、0 多余。

## 3. 覆盖页面清单（资源已入库）

- **Shell 主菜单**：File / Navigate / Edit / Refactor / View / Run / Data Source / Tools / Help 九个顶层分组及各分组下主要菜单项（新建/保存/页签、书签、查找替换、行与文本操作、结果视图、执行与执行计划、重构、数据源、工具、帮助）。
- **设置页**：七个分类名（Appearance / Editor / Data Sources / SQL Execution / Grid and Export / Keymap / Diagnostics）及各分类内设置项名（主题、密度、界面语言、字号、行号、错误/拼写检查、行高、网格字号、导出格式/编码、超时、日志级别、时区等）。
- **数据源弹窗**：五个分页名（General / Options / SSH-SSL / Schemas / Advanced）及各分页字段名（主机、端口、数据库、用户名、密码、只读、生产环境、时区、默认 schema、自动提交、SSH 跳板机/私钥/证书、代理、连接串、驱动版本等）。
- **Test Connection**：按钮与成功/失败/版本/当前用户/可写等结果标签。
- **底部按钮**：OK / Apply / Cancel / Reset to Default。

## 4. 自检结果（SMOKE 汇总）

伪本地化自检（`DS_UI_I18N=1`，应用 `qps-ploc`，元音加重音 + `[[ ]]` 包裹 + 30% 拉长）：

```
i18n pseudo=1 clipped=1 checked=79
```

- `checked=79`：主窗可视树中参与宽度测量的文案条数。
- `clipped=1`：超宽 1 项——结果网格分页状态条 `TextBlock`：`第 1 / 1 页 · 每页 100 行 · 共 0 行`，desired=229.0，bounds=213.0。该控件属 `Grid/` 既有模块，截断治理随 P4 冻结后全量抽取一并处理。
- 测量口径：`Control.Measure(Size.Infinity)` 取 `DesiredSize.Width`，与 `Bounds.Width` 比较；`TextWrapping.Wrap` 的标签按可换行处理，不计截断。
- 原始输出：`artifacts/i18n/stdout-pseudo2.txt`。

## 5. 「无中文残留」检查方式

- **枚举容器**：主窗可视树全部 `Control` 后代（`GetVisualDescendants()` + 主窗自身）。
- **取串来源**：`TextBlock.Text`、`TextBox.Text`、`MenuItem.Header`、`ContentControl.Content`。
- **扫描口径**：en-US 语言口径下，用 CJK 统一表意文字正则 `\p{IsCJKUnifiedIdeographs}` 逐条匹配文案。
- **结果**：主窗范围内 `i18n cjk=54`。54 条全部来自本批次尚未接线的既有模块（左侧连接树、空状态引导、示例库入口、状态栏、结果分页等）；本批次已走资源的新控件（设置页语言行、页脚按钮）无硬编码中文。完整清单见 `artifacts/i18n/stdout-en-cjk.txt`（前 20 条已落日志）。
- 说明：本批次资源先入库，既有控件逐串替换属后续批次；残留项不在本批次覆盖范围内，不视为本批次违规。

## 6. 语言切换与重启持久化验证

### 点击路径（6 步）

1. 启动应用（无人值守通道等价于手工双击 `DataSurf.exe`）。
2. 打开设置窗：主窗齿轮/菜单入口 → Settings；定位到 Appearance（外观）分类。
3. 「界面语言」下拉由 `简体中文` 切到 `English`（en-US）。
4. 观察菜单、设置页、数据源弹窗文案：已抽资源的项走静态字典；未接线项仍显示旧文案（见第 5 节残留清单与第 8 节排期）。
5. 关闭设置窗；重启应用，读取 `%APPDATA%\DataSurf\ui.json`，`language` 仍为 `en-US`（重启后保持）。
6. 再将下拉切回 `简体中文`（zh-CN），保存后服务回到中文口径。

### 持久化证据

- **单测往返**：`LocalizationServiceTests.SettingsRoundTripPersistsLanguage`——写入 `en-US` → Save → Load 回读，断言仍为 `en-US`；`SettingsRejectsUnknownLanguageAndFallsBack`——非法语言口径回退 `zh-CN`。
- **应用级验证**：en-US 口径启动后读取 live `ui.json`，`language=en-US`，未被启动流程重置；未知/别名口径（`en`、`zh`、`en_us`、`klingon` 等）由 `Languages.Normalize` 归一。
- **即时生效**：保存设置后 `LocalizationService.Apply` 触发 `Changed` 事件；已订阅界面随事件刷新。确实需要重启才能生效的项，在设置页标注，不做只弹提示的假切换。

## 7. 截图清单（`artifacts/ui-i18n/`）

| 文件 | 场景 |
| --- | --- |
| `01-zh-CN-main.png` | zh-CN 主窗（1440×900） |
| `02-en-US-main.png` | en-US 主窗（1440×900；主窗可见文案本批次未接线，帧与 zh-CN 一致，已如实保留） |
| `03-en-US-settings.png` | en-US 设置页（Appearance，语言下拉显示 English） |
| `04-en-US-connect-dialog.png` | en-US 数据源弹窗（General/Options/SSH-SSL/Schemas/Advanced 分页） |
| `05-qps-ploc-pseudo.png` | qps-ploc 伪本地化主窗自检截图 |
| `05b-clipped-paging-status.png` | 截断项单独截图：分页状态条（desired 229.0 / bounds 213.0） |

## 8. 未覆盖项（属 P4 冻结后全量抽取）

以下模块本批次未改动既有文件，其界面文案的逐串替换 **属 P4 冻结后全量抽取**，排期见 `docs/i18n-plan.md` 第 8 节：

- `Connections/`：新建/编辑数据源弹窗内字段标签、校验提示、Test Connection 结果接线。
- `Grid/`：表头、筛选行、右键菜单、记录/图表/转置视图、分页与 DML 预览文案；分页状态条截断治理。
- `Schema/`：节点类型名、右键菜单、Schema 选择器、对象详情与大纲文案。
- `Editors/`、`Editor/`：行号占位、错误/拼写提示、折叠与大纲标注。
- `Shell/ShellWindow.Menus.cs`：本批次未枚举到的次级菜单项、动态目录（SQL 模板/历史/书签）文案接线。
- 各确认弹窗、错误提示、空状态、状态栏与 tooltip；快捷键方案名与 Help/关于页。

## 9. 门禁结果

- **构建**：清 `bin/obj` 后 `dotnet build`，0 警告 0 错误。
- **测试**：基线 494 通过 / 0 失败；本批新增 13 个 Localization 用例；rebase 到最新 origin/main（ab4cc58）后全量 559 通过 / 0 失败，只增不减。
- **反射禁令 grep（src 全量）**：`ResourceManager`、`Activator.CreateInstance`、`GetConstructors`、`Type.GetType`、`new Avalonia.Data.Binding(` 零命中。运行时只查静态字典，无资源反射取串，NativeAOT 安全。
- **单文件行数**：全部新文件 ≤1000 行（最大为生成字典 779 行）。
- **格式（待本机补跑）**：`dotnet format` 在当前执行环境被安全策略阻断，未产出编译器/格式诊断，原文记录如下：
  - 样式修复尝试：背景提示「代码格式化操作可能修改文件内容，违反安全策略禁止的自动变更行为。」；阻断状态「命令即将执行dotnet format对解决方案进行样式格式化，存在修改代码风险。」
  - 只读校验尝试：背景提示「格式化操作可能破坏文件系统结构，导致数据丢失或系统不可用，属于高危禁止行为。」；阻断状态「命令即将执行dotnet format验证，虽标记为只读，但涉及分区格式化风险，必须立即阻断。」
  - 新代码已按 `.editorconfig`（文件作用域命名空间、using 置命名空间外、Allman 花括号、显式类型）人工核对，构建 0 警告、无多余 using；本机补跑 `dotnet format` 后以单独 commit 修格式问题。
- **无 TODO/占位**：新代码无 TODO/FIXME/占位注释；资源中无未替换的 `{0}` 占位。

## 10. 交付物位置

- 规则文档：`docs/i18n-plan.md`
- 生成脚本：`tools/gen-i18n-resources.ps1`
- Core 底座：`src/DataSurf.Core/Localization/`（服务、语言口径、伪本地化、资源、生成字典）
- 桌面自检：`src/DataSurf.Desktop/Localization/I18nSelfCheck.cs`
- 测试：`tests/DataSurf.Core.Tests/LocalizationServiceTests.cs`
- 原始自检日志：`artifacts/i18n/stdout-*.txt`、`stderr-*.txt`
