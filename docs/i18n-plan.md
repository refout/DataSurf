# DataSurf i18n 规则与抽取计划

本批次（P4-i18n 底座）只搭国际化基础设施，不重写既有业务界面；既有界面文案的全量抽取在 P4 功能冻结后按本文排期执行。

## 1. 目录结构

```
src/DataSurf.Core/Localization/
├── Languages.cs                       # 语言口径常量与归一化（zh-CN / en-US / qps-ploc）
├── PseudoLocalizer.cs                 # 伪本地化变换（重音 + 方括号 + 30% 拉长）
├── LocalizationService.cs             # CurrentLanguage / Apply / Get / Changed，静态字典查表
├── Resources/
│   ├── ui.resx                        # en-US 规范文案（唯一真源之一）
│   └── ui.zh-CN.resx                  # zh-CN 翻译文案（唯一真源之一）
└── Generated/
    └── I18nResources.g.cs             # 生成的强类型静态字典，禁止手改
src/DataSurf.Desktop/Localization/
└── I18nSelfCheck.cs                   # 伪本地化截断自检与中文残留扫描
tools/
└── gen-i18n-resources.ps1             # resx → 静态字典 C# 的生成脚本
```

## 2. canonical key 规则

1. key 一律取 DataGrip 英文原词，短语用空格分隔，例如 `File`、`Data Sources and Drivers`、`Schemas`、`Options`、`Test Connection`。
2. `ui.resx`（en-US）的 `name` 与 `value` 同为英文原词；`ui.zh-CN.resx` 的 `name` 与 en-US 完全一致，`value` 为简体中文翻译。
3. 两个 resx 的 key 集合必须严格对齐；生成脚本会在缺译或多余键时直接失败。
4. 带占位参数的文案保留 `{0}` 形式，抽取时在代码侧用 `string.Format` 补参；本批次资源不含未替换的 `{0}`。
5. 键名不复用不同语义：同一英文词在两个语境下含义不同时，拆成两个键，不得共用。

## 3. 维护流程

1. 新增或修改界面文案：先改对应 `.resx`（en-US 加规范词，zh-CN 加翻译）。
2. 重跑生成脚本刷新静态字典：

   ```pwsh
   pwsh -File tools/gen-i18n-resources.ps1
   ```

3. 代码侧通过 `LocalizationService.Instance.Get("<canonical key>")` 取串；已渲染界面订阅 `Changed` 事件后刷新。
4. 不允许手改 `Generated/I18nResources.g.cs`；它是生成物，重新生成即覆盖。

## 4. 硬规则

1. **禁止硬编码中文**：新增按钮、菜单、标签、表头、对话框标题、状态栏文案必须走资源；代码里出现面向用户的中文字面量视为违规。
2. **禁止运行时反射取串**：NativeAOT 下不得使用资源管理器反射路径；运行时只查 `I18nResources` 静态字典，不触发 IL2026/IL3050。`src` 全量 grep 下列模式必须零命中：
   `ResourceManager`、`Activator.CreateInstance`、`GetConstructors`、`Type.GetType`、`new Avalonia.Data.Binding(`。
3. **禁止占位假切换**：语言切换必须落到 `LocalizationService.Apply` 并触发 `Changed`；只弹提示不刷新文案不接受。确实需要重启才能生效的项，在设置页标注「重启后生效」。
4. 单文件不超过 1000 行；新增代码遵守仓库 `.editorconfig` 与 Microsoft C# 代码约定。

## 5. 语言口径与持久化

- 受支持口径：`zh-CN`（默认）、`en-US`、`qps-ploc`（伪本地化，仅自检）。
- 偏好落盘在 `UiSettings.Language`（`%APPDATA%\DataSurf\ui.json`）；读取时归一化，未知值回退 `zh-CN`。
- 启动时 `CreateSettingsAndApplyTheme` 把落盘语言应用到 `LocalizationService`；重启后语言保持。
- 设置页「界面语言」下拉三选；保存后即时应用到服务，已订阅界面随 `Changed` 刷新。

## 6. 伪本地化自检

环境变量驱动，无人值守启动：

| 变量 | 作用 |
| --- | --- |
| `DS_UI_I18N=1` | 应用 `qps-ploc`，遍历按钮 / 标签 / 分页 / 表头，测量 `DesiredSize.Width` 与 `Bounds.Width`，输出截断清单 |
| `DS_UI_I18N_SHOT=<path>` | 自检后把主窗渲染为 PNG 截图 |

输出行格式：

```
i18n pseudo=1 clipped=<截断数> checked=<测量文案条数>
```

伪本地化变换：元音加重音、外层 `[[ ]]` 包裹、按约 30% 拉长；用来暴露固定宽度与文案截断。自检进程不自退，由外部 `Start-Process` 重定向输出 → `Start-Sleep` → `Kill` → 读文件。

## 7. 本批次已覆盖资源范围

- Shell 主菜单：九个顶层分组及 File / Navigate / Edit / Refactor / View / Run / Data Source / Tools / Help 下的主要菜单项。
- 设置页：七个分类名（Appearance / Editor / Data Sources / SQL Execution / Grid and Export / Keymap / Diagnostics）与各分类内设置项名。
- 数据源弹窗：五个分页名（General / Options / SSH-SSL / Schemas / Advanced）及 General / Options / SSH-SSL / Schemas / Advanced 内字段名。
- Test Connection 及其结果标签；底部 OK / Apply / Cancel / Reset to Default。

> 说明：本批次资源先入库；既有界面控件的逐串替换随下一节排期进行。资源已就位但控件尚未改走 `Get(key)` 的界面，仍显示旧文案，不属于本批次覆盖范围。

## 8. 未覆盖模块与排期（P4 冻结后全量抽取）

以下模块在 P4 功能冻结后统一抽取，本批次不改动其既有文件：

| 模块 | 位置 | 抽取内容 | 排期 |
| --- | --- | --- | --- |
| 连接管理 | `Connections/` | 新建/编辑数据源弹窗全部分页字段、校验提示、Test Connection 结果文案 | P4 冻结后第 1 批 |
| 结果网格 | `Grid/` | 表头、筛选行、右键菜单、记录/图表/转置视图、分页与 DML 预览文案 | P4 冻结后第 1 批 |
| 结构树与 Schema | `Schema/` | 节点类型名、右键菜单、Schema 选择器、对象详情与大纲文案 | P4 冻结后第 2 批 |
| 编辑器 | `Editors/`、`Editor/` | 行号占位、错误/拼写提示、折叠与大纲标注 | P4 冻结后第 2 批 |
| 菜单剩余叶子项 | `Shell/ShellWindow.Menus.cs` | 本批次未枚举到的次级菜单项、动态目录（SQL 模板/历史/书签）文案 | P4 冻结后第 2 批 |
| 对话框与提示 | 各 `Dialog` / 确认框 / 状态栏 | 确认弹窗、错误提示、空状态、状态栏与 tooltip | P4 冻结后第 3 批 |
| 快捷键与帮助 | `Keymap`、Help 页 | 键位方案名、快捷键表、关于页文案 | P4 冻结后第 3 批 |
| 控制台高级能力 | `Shell/ConsoleAdvActions.cs`、`Core/Console/SqlRefactor.cs` | 重构状态栏提示（光标不在可重构语句上、别名移除 / CTE 提取 / 星号展开说明） | P4 冻结后第 3 批 |

### 8.1 CONSOLE-ADV 待登记键位（本批次新增，尚未入 resx）

| canonical key | zh-CN 草稿 | 出处 |
| --- | --- | --- |
| Statement not on caret | 光标不在可重构的语句上 | `ApplyStatementRefactor` 空态提示 |
| Alias removed; column references not rewritten | 已移除表引用后的别名；列引用里的 别名.列 未自动回退为 表.列 | `SqlRefactor.RemoveAlias` 说明 |
| Subquery lifted to CTE | 子查询已提为 CTE | `SqlRefactor.LiftSubqueryToCte` 说明 |
| Column list missing; star preserved | 未提供列清单，星号保留原样；请先刷新表结构再展开 | `SqlRefactor.ExpandStar` 说明 |

每批抽取完成后跑 `DS_UI_I18N=1` 伪本地化自检与 en-US 中文残留扫描，`clipped=0` 且覆盖范围内无 CJK 残留方可合入。
