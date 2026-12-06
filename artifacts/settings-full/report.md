# SETTINGS-FULL 设置项实效核验批次报告（wt/settings-full → main）

## 1. 门禁与自检口径

| 指标 | 值 |
| --- | --- |
| 构建 | `dotnet build DataSurf.slnx` 0 警告 0 错误 |
| 全量测试 | 734 通过 / 0 失败（Core 408、Ui 188、Sql.Structure 62、Contract 37、Architecture 7、MySql 17、SqlServer 15） |
| 格式 | `dotnet format style/whitespace --verify-no-changes` 改动文件干净 |
| 新增单测 | 5 条（替代建议 3、冲突携带建议 1、外观重置持久化 1） |
| 截图 | 8 张设置页截图 + 2 份配置取证 JSON（见 §5） |

自检门 `DS_UI_SETTINGS1=1` 输出口径（节选）：

```
SETTINGS1 step=resetPage ok=1
SETTINGS1 step=keymapConflict ok=1
SETTINGS1 loaded theme=dark uiFontSize=12 language=zh-CN gridRowHeight=28 keymap=default
```

## 2. 逐项生效方式核验表

生效口径分三类：**即时**（Apply 后当前进程内刷新到控件）、**新开页生效**（已有页/已开会话不变，新开对象读取设置）、**重启后生效**（落盘持久化，需重启进程重载）、**未接线**（模型/界面/落盘已通，消费侧未读取，归属对应边界批次）。

### 2.1 材质（纯色默认 / Mica / Acrylic 范围）

| 设置项 | 模型/界面 | 生效口径 | 实测方式 | 备注 |
| --- | --- | --- | --- | --- |
| 窗口材质：纯色（默认） | 无独立字段，当前全部纯色底板 | 即时（当前实现即纯色） | 全仓检索 `Mica`/`Acrylic`/`Backdrop` 无命中；设置页截图为纯色底板 | §4.3 默认纯色口径已满足 |
| Mica（Win11 主窗背景） | 未落地 | 未接线 | 同上检索无消费代码 | 归属后续材质批次，本批不做 |
| Acrylic（菜单/浮层/弹窗） | 未落地 | 未接线 | 同上检索无消费代码 | 归属后续材质批次，本批不做 |

### 2.2 主题（浅色 / 深色 / 跟随系统）

| 设置项 | 模型/界面 | 生效口径 | 实测方式 | 备注 |
| --- | --- | --- | --- | --- |
| 主题 system / dark / light | `UiSettings.ThemeMode`，外观页下拉 | **即时**：下拉切换即时预览（按草稿口径 `ThemeManager.Apply`）；Apply 落盘后 `ThemeManager.Apply(_settings)` 全窗刷新 | 明暗两套外观页截图；自检 Apply→Save→Reload 主题模式一致；单测草稿往返 | 跟随系统在 `ThemeManager.ResolveDark` 解析 |

### 2.3 编辑器行为

| 设置项 | 模型/界面 | 生效口径 | 实测方式 | 备注 |
| --- | --- | --- | --- | --- |
| 字体族 | `EditorFontFamily`，编辑器页文本框 | **未接线**：Shell 布局硬编码 `Palette.MonoFont`，编辑器控件未读该字段 | 走查 `_editor.FontFamily` 赋值点；仅 `ShellWindow.Layout.cs:711` 硬编码 | 消费侧归属 `Editors/**` 批次，本批边界未动 |
| 字号 | `EditorFontSize` | **即时**：Apply 后 `ApplySettings` 刷新 `_editor.FontSize` | `ApplySettings()` 走查；编辑器页截图 | 落盘重启保留 |
| 行高 | `EditorLineHeight` | **未接线**：编辑器未读取 | 走查编辑器控件属性赋值无 `LineHeight` 消费 | 归属 `Editors/**` 批次 |
| 连字 | `EditorLigatures` | **未接线** | 走查无消费代码 | 归属 `Editors/**` 批次 |
| 光标样式 / 闪烁 | `CursorStyle` / `CursorBlink` | **未接线** | 走查无消费代码 | 归属 `Editors/**` 批次 |
| 折叠 | `FoldingEnabled` | **未接线** | 走查无消费代码 | 归属 `Editors/**` 批次 |
| 智能键：补全 / 括号 / 引号 | `SmartCompletion` / `SmartBrackets` / `SmartQuotes` | **未接线** | 走查无消费代码 | 归属 `Editors/**` 批次 |
| 行号显示 | `ShowLineNumbers` | **即时**：Apply 后 `ApplySettings` 刷新 `_editor.ShowLineNumbers` | `ApplySettings()` 走查 | 落盘重启保留 |
| 错误 / 警告检查 | `CheckErrors` / `CheckWarnings` | **即时**：Apply 后 `RunDiagnostics(silent: true)` 重跑诊断 | `ApplySettings()` 走查；`EditorCaret` 按开关取检查级别 | 落盘重启保留 |

### 2.4 网格行为

| 设置项 | 模型/界面 | 生效口径 | 实测方式 | 备注 |
| --- | --- | --- | --- | --- |
| 行高 | `GridRowHeight`，网格导出页下拉 | **即时**：Apply 后 `ApplySettings` 刷新 `ResultGridView.RowHeight` | `ApplySettings()` 走查；网格页截图 | 外观页密度下拉联动同一字段 |
| 网格字号 | `GridFontSize` | **即时**：Apply 后刷新 `ResultGridView.CellFontSize` | `ApplySettings()` 走查 | — |
| 交替行色 | 无设置项、无消费代码 | **未接线（缺项）** | 全仓检索 `alternat` 无命中 | 归属 `Grid/**` 批次，本批边界未动 |
| NULL 显示文本 | `NullDisplay`，值编辑器页文本框 | **未接线**：模型/界面/落盘已通，网格/值编辑器消费侧未读取 | 走查 Shell 无 `NullDisplay` 消费点 | 归属 `Grid/**` 批次 |
| 二进制显示 hex/base64/decimal | `BinaryDisplay` | **未接线**：同上 | 走查无消费点 | 归属 `Grid/**` 批次 |
| MaxRows（默认行数上限） | `DefaultRowLimit`，SQL 执行页下拉 | **新开页生效**：新建 `TableDocument` 读取；已打开页不变 | `ShellWindow.Documents.cs:45` 走查 | 口径与字段注释一致 |

### 2.5 事务控制

| 设置项 | 模型/界面 | 生效口径 | 实测方式 | 备注 |
| --- | --- | --- | --- | --- |
| 自动提交 / 手动提交 | `TransactionMode`，SQL 执行页下拉 | **未接线**：模型/界面/落盘已通，执行会话 `RelationalSession` 未读取该模式 | 走查会话/管线无 `TransactionMode` 消费点；自检仅验落盘往返 | 归属执行/Console 批次，本批边界未动 |
| 执行前确认 | `ConfirmBeforeExecute` | 模型/界面/落盘已通；消费侧归属执行批次 | 自检落盘往返 | — |

### 2.6 语言切换

| 设置项 | 模型/界面 | 生效口径 | 实测方式 | 备注 |
| --- | --- | --- | --- | --- |
| 界面语言 zh-CN / en-US / 伪本地化 | `Language`，外观页下拉 | **重启后生效**：Apply 落盘到 `ui.json`；`CommitDraft` 不在内存内重载语言，控件也未订阅 `LocalizationService.Changed` 做文案刷新 | 走查 `CommitDraft` 无 `LocalizationService.Apply` 调用；启动流程 `App.Theme.cs:24` 启动时加载一次 | 内存内语言热刷新归属 i18n 批次 |

### 2.7 键位映射

| 设置项 | 模型/界面 | 生效口径 | 实测方式 | 备注 |
| --- | --- | --- | --- | --- |
| 三套方案：默认 / VS Code / IntelliJ | `Keymap`，键位页下拉 | Apply 后落盘；键位表、帮助窗与 `Resolve` 按当前方案解析；已打开编辑器内已绑定的加速键重扫归属 `Editors/**` 批次 | 键位页截图；`Resolve` 方案回落单测 | 方案默认三套见 `KeymapCatalog.Actions` |
| 冲突检测 + 替代建议 | `KeymapCatalog.FindConflicts` / `SuggestFree` | 键位表打开时按当前方案实时检测；本批新增空闲替代建议 | 单测 4 条；自检 `keymapConflict` 步骤；冲突截图见 §5 | 候选顺序：加 Shift → Ctrl 换 Alt → 加 Alt → Alt 换 Shift；全占用返回空串 |

### 2.8 Reset to Default

| 范围 | 生效口径 | 实测方式 |
| --- | --- | --- |
| 七页（外观 / 编辑器 / 数据源 / SQL 执行 / 网格导出 / 键位 / 诊断）逐项恢复出厂默认 | 当前页草稿先恢复默认，Apply 后写回 `UiSettings` 并落盘；本批补齐外观页遗漏的 `ThemeMode` 重置 | 单测 `ResetAppearancePersistsDefaultsAfterApply`：重置草稿 → Apply → 落盘 → 重读配置，主题/字号/语言/行高回到默认；自检 `resetPage` 步骤含落盘重读 |
| 持久化后重开校验 | 两次真实进程：进程 1 加载非默认配置（`config-before.json`），进程 2 加载重置落盘后的默认配置（`config-after.json`），重启后读取默认值 | 前后截图对照（§5）；进程启动日志打印 `SETTINGS1 loaded theme=… uiFontSize=… language=… gridRowHeight=… keymap=…` |

## 3. 本批代码改动

- **键位替代建议**（`SettingsWindow.KeymapModel.cs`）：
  - `KeymapConflict` 增加 `Suggestion` 字段；`FindConflicts` 汇总已占用组合并为每组冲突取首个空闲替代。
  - `SuggestFree(shortcut, taken)` 纯逻辑：按「加 Shift → Ctrl 换 Alt → 加 Alt → Alt 换 Shift」生成候选，避让已占用与原组合；无空闲候选返回空串。
  - 冲突行文案接线新资源键 `Conflict Suggestion`（en `suggested: {0}` / zh `建议：{0}`）。
- **重置补全**（`SettingsWindow.cs`）：
  - 外观页重置补齐 `ThemeMode`；抽出可离屏单测的静态 `RestorePageDefaults(Draft, pageKey)`，编辑器/网格默认值复制一并静态化。
- **自检钩子**（`Settings1SelfCheck.cs`）：
  - `DS_UI_SETTINGS1_CONFIG` 指定取证配置路径；截图前打印已加载口径；重置步骤增加主题默认与落盘重读断言；冲突步骤断言替代建议为 `Ctrl+Shift+E`。
- **测试**：`Settings1KeymapTests` 替代建议 3 条 + 冲突携带建议 1 条；`SettingsWindowTests` 外观重置持久化 1 条。

## 4. 边界遵守

未改动 `Grid/**`、`Schema/**`、`Connections/**`、`Editors/**`、`Shell/SettingsWindow*` 页面布局与既有交互；设置页仅做重置补全、冲突建议接线与自检钩子。

## 5. 截图与取证清单（artifacts/settings-full/）

| 文件 | 主题 / 口径 | 内容 |
| --- | --- | --- |
| `settings-appearance-before-light-100.png` | 浅色 / 非默认配置（进程 1） | 外观页：主题浅色、界面字号 16、密度宽松、语言 en-US、行高 36、方案 idea |
| `settings-appearance-dark-100.png` | 深色 / 默认配置 | 外观页默认口径 |
| `settings-editor-dark-100.png` | 深色 / 默认 | 编辑器页：字体族/字号/行高/连字/光标/闪烁/折叠 |
| `settings-grid-dark-100.png` | 深色 / 默认 | 网格导出页：行高/字号/换行/最大行数/NULL 显示 |
| `settings-sql-execution-dark-100.png` | 深色 / 默认 | SQL 执行页：行数上限/超时/事务控制 |
| `settings-keymap-conflict-dark-100.png` | 深色 / 默认 + 冲突 | 键位页：`Ctrl+K` 撞键，冲突行展示「建议：Alt+K」 |
| `settings-reset-confirm-dark-100.png` | 深色 / 默认 | 恢复默认确认弹窗 |
| `settings-appearance-after-restart-dark-100.png` | 深色 / 默认配置（进程 2 重开） | 外观页：主题深色、字号 12、密度标准、语言 zh-CN、行高 28、方案 default |
| `config-before.json` | 进程 1 加载的非默认配置取证 | 与 `settings-appearance-before-light-100.png` 对应 |
| `config-after.json` | 进程 2 加载的重置默认配置取证 | 与 `settings-appearance-after-restart-dark-100.png` 对应 |
| `capture-settings-full.ps1` | 采集脚本 | 两次进程重启取证 + 各页截图复现步骤 |

## 6. 未做项 / 遗留

| 遗留项 | 位置 | 归属 |
| --- | --- | --- |
| Mica / Acrylic 材质落地与回退降级（高对比度/远程桌面/系统透明关闭） | Shell 窗口背景层 | 后续材质批次 |
| 编辑器字体族/行高/连字/光标/折叠/智能键消费侧接线 | `Editors/**` | EDIT-ADV / 编辑器批次 |
| 网格 NULL 显示 / 二进制显示 / 交替行色消费侧接线 | `Grid/**` | GRID/DATAEDIT 批次 |
| 事务模式在执行会话内的实际提交/回滚行为接线 | 执行会话 / Console | 执行批次 |
| 内存内语言热刷新（控件订阅 `LocalizationService.Changed` 刷新文案） | 桌面控件层 | i18n 批次 |
| 已打开编辑器加速键随键位方案/覆盖即时重扫 | `Editors/**` | 编辑器批次 |
