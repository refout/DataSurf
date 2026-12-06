# I18N-3 收尾批次报告（wt/i18n3 → main）

## 1. 结果口径

| 指标 | 值 |
| --- | --- |
| 资源键（en / zh） | 817 / 817，键集严格对齐 |
| 相对 main 新增键 | 351 |
| 弹窗级伪本地化自检 | `i18n3 pseudo=1 clipped=1 checked=113` |
| 截断条目 | 1（数据源列表 provider 名 `PostgreSQL`，归属 Connections / P4-2 批次） |
| 全量测试 | 628 通过 / 0 失败（Sql.Structure 44、MySql 11、Ui 157、SqlServer 10、Contract 30、Core 369、Architecture 7） |
| 截图 | 9 张（见 §5） |

## 2. 自检输出原文

```
SHOT=.../confirm-pseudo.png 560x300 i18n3-confirm
i18n3 pseudo=1 clipped=1 checked=113
i18n3 clipped: TextBlock text="PostgreSQL" desired=78.0 bounds=65.0
SHOT=.../settings-pseudo.png 920x660 settings
SHOT=.../connect-pseudo.png 880x640 connect-dialog
SHOT=.../main-pseudo.png 1000x620
UI_SHOT=PASS
```

唯一截断项为 provider 展示名（数据派生标签，非本批资源键），在 Connections（P4-2）批次随连接弹窗一并处理；本批覆盖的静态标签 / 按钮 / 表头 / 弹窗标题在伪本地化下 `clipped=0`。

## 3. 接线范围

- **菜单**：`ShellWindow.Menus.cs` 剩余静态菜单 / 右键叶子项标题与快捷键；主菜单订阅 `LocalizationService.Changed`，切语言后重建工具条与按钮提示，无需重开应用。
- **设置页**：七个分部（Appearance / Editor / Data Sources / SQL Execution / Grid and Export / Keymap / Diagnostics）字段标签、说明、搜索关键词；只替换字符串，未改布局，未动 Reset 与改动标记逻辑。
- **Workspace**：历史 / 审计 / 变更集 / 收藏 / 数据源历史 / 文件历史 / 本地历史 / 书签类型 / 命中列表 / 助记书签 / 用法树 / 切换器 / 书签列表 / 项目视图 / 搜索面板 / 用法结果面板的标题、按钮、空态、摘要与种类标签。
- **状态条**：未连接 / 就绪 / 生产 / 事务开始·提交·回滚 / 只读模式 / 数据源选择器等静态标签；协议回执 `OK` / `ERR` 保持字面量，不本地化。
- **弹窗自检**：`DS_UI_I18N3=1` 依次打开设置窗、数据源弹窗、确认框，逐窗测量截断并汇总。

## 4. 点击路径

启动（PG 探针 `10.0.0.10:54321/datasurf_probe`）→ 连接 → 控制台 → 工具窗（项目视图 / 历史·审计·变更集）→ 设置页 → 数据源弹窗 → 确认框 → 切换界面语言，工具条与菜单即时重建（不重启）→ 切回 zh-CN。

## 5. 截图清单（artifacts/ui-i18n3/）

| 文件 | 语言 / 主题 | 内容 |
| --- | --- | --- |
| main-en.png | en-US 浅色 | 主窗整体 |
| main-pseudo.png | qps-ploc | 主窗伪本地化 |
| settings-en.png | en-US 浅色 | 设置页 Appearance 分部 |
| settings-pseudo.png | qps-ploc | 设置窗伪本地化 |
| connect-en.png | en-US 浅色 | 数据源弹窗（Connections 边界，文案随 P4-2 批次） |
| connect-pseudo.png | qps-ploc | 数据源弹窗伪本地化 |
| confirm-pseudo.png | qps-ploc | 确认框伪本地化 |
| projview-en.png | en-US 浅色 | Workspace 项目视图面板 |
| ws4-en.png | en-US 浅色 | Workspace 历史 / 审计 / 变更集面板帧 |

## 6. 菜单剩余盘点

`ShellWindow.Menus.cs` 内静态菜单 / 右键叶子标题已全部接线（剩余静态叶子 0）。文件内残留 50 处中文字面量均非静态菜单标题：

- 17 处：菜单动作回调里的瞬时反馈（已复制 / 已固定 / 已清除筛选等），归状态栏 / 动作反馈批次；
- 27 处：快捷键帮助对话框正文（键位 + 动作名），归 Keymap / Help 批次；
- 6 处：筛选摘要拼接片段，归筛选 / 网格批次。

## 7. 未接线清单（按边界保留，归属后续批次）

| 遗留项 | 位置 | 归属 |
| --- | --- | --- |
| 菜单回调瞬时反馈文案（17 处） | `ShellWindow.Menus.cs`、`ShellWindow.Status.cs` | 状态栏 / 动作反馈批次 |
| 快捷键帮助对话框正文（27 行） | `ShellWindow.Menus.cs` 帮助菜单 | Keymap / Help 批次 |
| 内置书签类型种子名（书签 / 待办 / 重要）与默认分组 | `Workspace/BookmarkTypeModel.cs` | 书签批次（随模型数据处理） |
| 连接弹窗 provider 展示名截断 1 处 | `Shell/SettingsWindow.DataSources.cs` | Connections（P4-2）批次 |
| 结构树节点类型名 / 右键菜单 / Schema 选择器 | `Schema/**` | STRUCT-TOOLS 批次 |
| 结果网格表头 / 筛选 / 右键菜单 / 分页文案 | `Grid/**` | ARC-1 网格批次 |
| 连接管理弹窗分页字段 / 校验提示 / Test Connection 结果 | `Connections/**` | P4-2 批次 |
| 编辑器页签 tooltip、SQL 模板 / 文本变换目录标题 | `Editors/**`、catalog 目录来源 | 编辑器批次 |
| 深色主题与 150% / 200% 缩放截图矩阵 | — | 视觉批次补拍 |

## 8. format 状态

`dotnet format DataSurf.slnx --verify-no-changes` 仍报 1 条，为**本批未改动的既有文件**：

```
tests/DataSurf.Architecture.Tests/DirectorySizeGuardTests.cs(1,1): error IDE0005: Using 指令是不需要的。
```

本批新增 / 修改文件的未用 using 已在本提交内清理；剩余 1 条既有告警留给本机补跑 `dotnet format` 时以单独 commit 处理。
