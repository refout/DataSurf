# EDIT-ADV SQL 编辑器增强 — 交付报告

- 批次：EDIT-ADV（SQL 编辑器增强）
- worktree：`C:\ds-wt-edit-adv`
- 分支：`wt/edit-adv`，PR base：`main`
- 范围：`src/DataSurf.Desktop/Editors/**` 为主；纯逻辑落 `DataSurf.Sql.Structure` / `DataSurf.Editor`；`Core/SchemaSnapshot.cs` 仅追加对齐的列类型字典。未改 `Grid/**`、`Schema/**`、`Connections/**`、`Shell/SettingsWindow*`。

## 自检证据

触发环境变量 `DS_UI_EDITADV=1`，截图目录 `DS_UI_EDITADV_SHOT_DIR`。无人值守实跑证据行：

```
EDITADV alias=1 bracket=1 complete=1 fold=1 lint=1 multicursor=0 replaceregex=2 snippet=3 checked=10
UI_SHOT=PASS
```

字段口径：

| 字段 | 含义 | 取值 |
| --- | --- | --- |
| complete | 未连接降级时补全非空（关键字/函数） | 1 |
| alias | 别名限定后 `u.` 只出该表列（命中 email、排除 orders 列） | 1 |
| bracket | 光标落括号上可取到闭合对 | 1 |
| fold | CASE/END 块被识别为折叠区 | 1 |
| multicursor | 多光标（本批不做，理由见下） | 0 |
| replaceregex | 正则 `a\d` 命中 `a1`、`a2` 两处 | 2 |
| lint | 未闭合引号被诊断标出 | 1 |
| snippet | `sel` 展开后占位符数（column_list/table_name/condition） | 3 |
| checked | 各计数求和 | 10 |

## 测试结果

rebase 到最新 main 后解决方案全量离线测试通过：

| 测试工程 | 通过 |
| --- | --- |
| DataSurf.Core.Tests | 380 |
| DataSurf.Ui.Tests | 176 |
| DataSurf.Sql.Structure.Tests | 62 |
| DataSurf.ContractTests | 30 |
| DataSurf.Architecture.Tests | 7 |
| DataSurf.Providers.MySql.Tests | 11 |
| DataSurf.Providers.SqlServer.Tests | 10 |
| **合计** | **676**（失败 0，跳过 0） |

本批新增/补单测 37 例：

- `SqlPairMatcherTests`（9）：`() [] {} '' "" $$` 配对、未闭合、多余右半、光标两侧取值。
- `SqlFoldRegionsTests`（6）：括号块、BEGIN/END、CASE/END、WITH 块、有序区间。
- `SqlPairDiagnosticTests`（3）：未闭合引号/方括号/美元引用诊断消息。
- `EditorSearchTests`（10）：正则/字面量、大小写、全字、选区过滤、全部替换、分组引用 `$1`、无效正则、超时保护。
- `SqlSnippetTests`（5）：前缀匹配、展开文本、占位符区间、重复占位符、初始光标。
- `SqlCompletionTests` 追加 4 例：别名解析、CTE 名、未连接降级、列类型名进 Detail。

## 截图清单与点击路径

截图目录：`artifacts/edit-adv/`。深色状态 6 张 + 深色主窗 1 张 + 浅色主窗 1 张，另存整窗落幅 `shell-main.png`。

| 文件 | 对应能力 | 手动点击路径 |
| --- | --- | --- |
| `01-completion-popup.png` | 补全触发态（别名限定 `u.`） | 启动 DataSurf → 主窗查询编辑器 → 输入 `select * from users u where u.` → 光标停在点号后，补全浮层按上下文弹出 |
| `02-pair-highlight.png` | 括号/引号配对高亮 | 输入 `select (id, name) from users where name = 'active'` → 光标停左括号，配对括号与引号同步高亮；未闭合项标红 |
| `03-folding.png` | 折叠区与行号槽三角 | 输入 WITH CTE + CASE 语句 → 行号槽出现折叠三角；点击三角折叠/展开；切换页签再切回，折叠态保留 |
| `04-find-replace.png` | 查找替换浮层 | `Ctrl+F` / `Ctrl+H` 打开浮层 → 正则、区分大小写（Aa）、全词、选区勾选齐备；「替换」单处、「全部」批量 |
| `05-lint.png` | 实时语法检查 | 输入 `select nsme from users where name = 'abc` → 停顿 400ms 后未闭合引号在编辑器标记；问题汇总在底部问题条 |
| `06-snippet.png` | 模板展开与占位符跳转 | 编辑器输入 `sel` → 按 Tab 展开 Select 模板 → Tab 在各占位符间循环跳转 |
| `07-main-dark.png` | 深色主窗整体 | 默认深色主题下编辑器/树/结果区整体落幅 |
| `08-main-light.png` | 浅色主窗整体 | 切浅色主题后编辑器/树/结果区整体落幅 |
| `shell-main.png` | 自检整窗落幅 | 无人值守整窗渲染备份 |

## 七项能力落地情况

1. **补全增强**
   - 候选：表/视图名、表列（带类型名，类型缺失时 Detail 回退表名）、CTE 名、关键字、函数（Detail 带 `()` 后缀提示）。
   - 别名推断：`FROM t x` 后 `x.` 只解析到 t 的列，不出其他表列。
   - 未连接：快照为空时降级为关键字与函数，不出空列表；状态栏提示「未连接：仅关键字与函数补全」。
   - 数据来源：已打开连接的 `SchemaSnapshot`（新增与 Tables 同序的 `ColumnTypes` 对齐字典）。

2. **括号匹配与高亮**
   - 覆盖 `()`、`[]`、`{}`、`''`、`""`、`$$`；光标在开/闭符旁高亮配对项；未闭合项标红。
   - 词法层先剥除字符串/注释内符号，避免注释里的括号被误配。

3. **折叠**
   - 折叠区：`BEGIN/END`、括号块、`CASE/END`、CTE `WITH` 块；行号槽显示折叠三角。
   - 折叠状态按页签持久化（`QueryDocument.ClosedFoldLines`），切走再切回保留；400ms 定时器与初始加载/重载时重建。

4. **多光标**：**本批不做**（理由见下）。

5. **查找替换**
   - `Ctrl+F` / `Ctrl+H` 浮层；正则、区分大小写、全字匹配、全部替换、当前选区范围内替换。
   - 替换串支持正则分组引用 `$1`；正则 1s 超时保护，无效正则返回空命中。

6. **实时语法检查**
   - 编辑停顿 400ms 后跑轻量校验：括号/引号未闭合、明显拼写错误的方言关键字；不做服务端 prepare，不连库。
   - 问题显示在行号槽 + 底部问题条；快照为空时只保留配对类诊断，表/列/拼写检查待有元数据后再跑。

7. **格式化与 Snippet**
   - 格式化：`Ctrl+Alt+L` 绑定与 `FormatSql` 既有，本批接入确认，未改格式化逻辑。
   - 10 条模板：`sel/ins/upd/del/cte/join/case/tx/idx/fn`；Tab 触发展开，`${1:默认值}` 占位符 Tab 循环跳转；重复占位符（cte 的 `cte_name` 两处）全部保留。

## 不做项及理由

### 多光标（Alt+Click 加光标、Ctrl+Alt+↑/↓ 列选择、多光标同步输入删除）— 不做

- **理由**：本仓库编辑器基于 AvaloniaEdit 12.0.0。反射 `AvaloniaEdit.dll` 核实：`TextArea` 仅持有单个 `Caret` 与单个 `Selection`，程序集内不存在 `MultipleSelection` / `MultiSelection` / `AddCaret` / 多光标相关类型与成员；`RectangleSelection` 类型虽存在但未在 TextArea 接线。AvaloniaEdit 12 未开放多光标 API，在不 fork 编辑器控件、不自绘整套光标/选区层的前提下无法落地。
- **处置**：flag `multicursor=0`，不留占位 UI、不留空方法。后续若升级到提供多光标的编辑器版本，或在 TextArea 之上自绘多光标层，再补本项。

### 函数参数签名占位提示 — 部分落地

- 函数候选目前只给函数名 + `()` 后缀提示；未做 `count(${1:expression})` 形式的参数签名占位（参数名/类型/可选标记）。原因：元数据快照未携带函数签名目录，纯词法层无法推断参数清单。

### 补全浮层的离屏位图截图 — 限制说明

- AvaloniaEdit 的 `CompletionWindow` 是独立顶层 Window；无人值守截图管线用 `RenderTargetBitmap` 渲染主窗，不布局、不渲染脱离主窗视觉树的顶层窗口（手动 Measure/Arrange 后内容仍为空）。`01-completion-popup.png` 覆盖编辑器触发态；候选内容由 `SqlCompletionTests` 等单测与自检计数覆盖。真实屏幕环境上浮层随 `Show()` 正常弹出，此限制只影响自动化截图，不影响产品行为。

## 其他已知限制

- 表/视图未单独标注 kind：names-only 快照不区分 table/view；列类型名依赖 `ColumnTypes`，Level1 快照或读列失败时类型名为 null，Detail 回退表名。
- 本批自检离线跑通；真实库连接后菜单/状态栏/编辑器文案的点按核验未纳入本批范围。
- 历史遗留：控件在构造时捕获 `Palette` 静态画刷，运行中切主题后已建好的部分控件不随画刷改色重绘（仓库既有行为，非本批编辑器范围引入）；`08-main-light.png` 为直接应用浅色变体后的落幅。

## 边界与合规自查

- `App.SelfChecks.Schema.cs`：仅追加 `DS_UI_EDITADV` → `EditAdvSelfCheck.RunAsync` 一个块，未改动既有分支。
- 单文件 ≤1000 行、方法 ≤80 行；架构守卫 7 例通过。
- 未使用 `new Avalonia.Data.Binding` / `new Binding(...)`。
- 未触碰 `Grid/**`、`Schema/**`、`Connections/**`、`Shell/SettingsWindow*`。
- 源码按功能分目录：纯逻辑在 `DataSurf.Sql.Structure` / `DataSurf.Editor`，桌面接线在 `Editors/` 与 `Shell/` 分部文件。
