# P4-1 设置页界面点击路径

入口：主菜单 `工具 → 设置…`；快捷键 `Ctrl+,`（`ShellWindow.Keyboard.cs`）。
设置窗构造：`SettingsWindow.ShowAsync(owner, settings, ApplySettings, connections, editConnection, addConnection)`。

## 路径清单（共 9 条）

| # | 路径 | 预期结果 | 验证方式 |
|---|------|----------|----------|
| 1 | 启动 `DataSurf.exe`（desktop 模式）→ 数据源面板选择已保存连接 → 连接 | 会话打开，结构树与结果页可用 | CLI `selftest` 四库 `SELECT 1` 全部 PASS |
| 2 | 主菜单 `工具 → 设置…`（或 `Ctrl+,`）| 设置窗打开，左树七类、右侧当前页 | 截图 `appearance-dark-100.png` |
| 3 | 左树依次点 Appearance / Editor / Data Sources / SQL Execution / Grid & Export / Keymap / Diagnostics | 右侧切换对应卡片；标题与说明随页切换，树与表单不跳位 | 七页 dark/light 截图 |
| 4 | 任意页修改下拉 / 文本框 / 复选框 / 键位表 | 行首出现改动竖条；`Apply` 按钮由禁用点亮 | 自检 `draftCapture` 系列；标记条见各页截图 |
| 5 | 点 `Apply` | 草稿落盘 `ui.json`，窗口保持打开，改动标记清除 | 自检 24 项落盘回读 `ok=1` |
| 6 | 点 `OK` | 落盘并关窗；点 `Cancel` 丢弃草稿、还原主题预览后关窗 | 自检 `cancelDiscard ok=1` |
| 7 | 关闭后再次打开设置 | 回读落盘文件，上一轮 Apply 的值仍在 | 自检逐项 `UiSettings.Load` 回读比对 |
| 8 | Appearance → 主题 `跟随系统 / 深色 / 浅色` → Apply | 选择即时预览当前窗；落盘后重开保持 | `appearance-dark-100.png` / `appearance-light-100.png` |
| 9 | Appearance → 界面语言 → Apply | 语言项落盘；重开保持（当前仅简体中文项，i18n 由并行底座负责） | 自检 `language` 往返 |

## 弹窗与专项路径

| # | 路径 | 预期结果 | 截图 |
|---|------|----------|------|
| 10 | 任意页 → `恢复默认` | 二次确认弹窗：标题「恢复默认」、正文「将当前页的设置恢复为默认值？」、详情为当前页名；`取消` 关闭弹窗不改值，`恢复默认` 把当前页草稿回到出厂值 | `reset-confirm-dark-100.png` |
| 11 | Keymap 页 → 把两个动作改成同一快捷键 | 顶部红色冲突提示「冲突：… 被多个动作占用」；冲突行出现「冲突」徽标 | `keymap-dark-100-conflict.png` |
| 12 | Keymap 页 → `恢复默认键位` | 清空当前方案全部用户覆盖，回到方案默认键位 | 自检 `keymapConflict`；表见 `keymap-*-100.png` |

## 按钮语义

- `Apply`：草稿写回 `UiSettings` → 策略覆盖 → 落盘 → 回调宿主刷新；不关窗。
- `OK`：同上落盘后关窗。
- `Cancel`：不落盘，还原开窗前主题口径，关窗。
