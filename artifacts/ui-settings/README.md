# P4-1 设置页重构交付物

- `click-paths.md`：界面点击路径清单（12 条）。
- `pixel-measurements.md`：实测像素表与非刻度值处置。
- `db-probe.md`：四库真实连接探针记录。
- `capture-settings1.ps1`：截图采集脚本（仓库根目录执行 `pwsh -File artifacts\ui-settings\capture-settings1.ps1`）。
- `*.png`：浅/深 × 100%/150%/200% 截图，七页切换、Reset 二次确认、Keymap 冲突提示。

## 截图矩阵（24 张）

| 分类 | 文件 |
|------|------|
| 七页深色 100% | `appearance-dark-100`、`editor-dark-100`、`data-sources-dark-100`、`sql-execution-dark-100`、`grid-export-dark-100`、`keymap-dark-100`、`diagnostics-dark-100` |
| 其余页浅色 100% | `editor-light-100`、`data-sources-light-100`、`sql-execution-light-100`、`grid-export-light-100`、`diagnostics-light-100` |
| Appearance 全矩阵 | `appearance-dark-150`、`appearance-dark-200`、`appearance-light-100`、`appearance-light-150`、`appearance-light-200` |
| Keymap 全矩阵 | `keymap-dark-150`、`keymap-dark-200`、`keymap-light-100`、`keymap-light-150`、`keymap-light-200` |
| 弹窗与专项 | `reset-confirm-dark-100`（Reset 二次确认）、`keymap-dark-100-conflict`（冲突提示） |

## 自检

环境变量 `DS_UI_SETTINGS1=1` 触发；输出 `SETTINGS1 step=<name> ok=<0/1>`，末行 `SETTINGS1 total=28 pass=27`（无头无会话时 `dbQuery` 记 0，四库连通以 `db-probe.md` CLI 探针为准）。
