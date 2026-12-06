# DataSurf UI 对齐计划（P4）与长线（P5/P6）

口径：设置页与数据源管理弹窗要按 DataGrip 原样重构，不接受在现状上打补丁；每个控件必须有绑定 + 持久化 + 生效验证；「能用」不算完成，「四不像」退回重做。

状态只写四档：`未开始` / `测绘中` / `实现中` / `已验收`。每完成一项回填本表，不写「进行中」。

## 1. 文件边界（两条线互斥）

| 线 | 独占目录/文件 | 可对外依赖 |
| --- | --- | --- |
| P4-1 设置页 | `src/DataSurf.Desktop/Shell/SettingsWindow*.cs`、新建 `Shell/Settings/*.cs` | `Core/Settings/UiSettings`、`SettingsBridge` |
| P4-2 数据源弹窗 | `src/DataSurf.Desktop/Connections/ConnectDialog*.cs`、`Connections/DataSourceSettingsPage.cs`、新建 `Connections/DataSourceDialog/*.cs` | 设置页读取连接默认值一律走 `DataSourceSettingsPage` 暴露的模型，不直接改设置页文件 |

## 2. P4-1 设置页（Settings / Preferences）

目标结构（DataGrip 原样）：模态窗 + 左侧可折叠分类树 + 顶部搜索 + 右侧分组卡片 + 底部 `Apply` / `OK` / `Cancel` + `Reset to Default` + 改动标记（未保存项左侧竖条/星号）。

| 分类 | 必须包含的设置项 | 状态 |
| --- | --- | --- |
| Appearance & Behavior | 主题（Light/Dark/跟随系统）、界面字号、紧凑模式、工具窗字体 | 未开始 |
| Editor | 字体族/字号/行高、连字、光标样式与闪烁、代码折叠默认、智能键（补全/括号/引号） | 未开始 |
| Database | 数据源列表入口、驱动目录、Schema 默认、SQL 方言默认、解析作用域（schema 搜索路径） | 未开始 |
| Data Editor and Viewer | 网格字体、行高、值编辑器（自动换行/最大行数）、NULL 显示、二进制显示 | 未开始 |
| SQL Execution | 语句超时、事务控制（自动提交/手动）、结果行数上限、执行前确认 | 未开始 |
| Keymap | 键位表（动作 id → 快捷键），冲突检测、恢复默认 | 未开始 |
| Diagnostics / Logs | 日志级别、日志目录、诊断信息导出 | 未开始 |

验收口径：

1. 每个控件真正绑定到偏好对象并落盘（`UiSettings` 或新设置分区），关闭再开值仍在。
2. 即时生效项（主题、字体、行高）改完立刻反映到主窗与网格；按 `Apply` 生效项在点 `Apply` 后生效，`Cancel` 丢弃未应用改动。
3. 锁定项置灰并显示来源（「由策略控制：数据源默认」等），不允许静默禁用。
4. 搜索框定位到具体设置项（不是只过滤分类）：输入「行高」直接跳到 Data Editor 卡片并高亮该行。
5. `Reset to Default` 只重置当前页，二次确认。

## 3. P4-2 数据源管理弹窗（Data Sources and Drivers）

左侧连接列表：分组（可折叠）、颜色点、只读/生产标记、复制、删除、拖拽排序。
右侧分页：General / Options / SSH-SSL / Schemas / Advanced；底部独立 `Test Connection` 结果区（版本、当前用户、可写性、错误原文）。

| 分页 | 必须包含的字段 | 状态 |
| --- | --- | --- |
| General | 名称、主机、端口、数据库、认证方式（用户/密码、Kerberos、IAM）、用户、密码、JDBC URL；底部一行只读「驱动：<名称> <版本>」 | 未开始 |
| Options | 只读、自动提交、启动脚本、内省范围（默认/Schema/全部）、自动断开（空闲秒数） | 未开始 |
| SSH/SSL | 跳板机主机/端口/用户、认证（密钥/口令）、私钥路径与口令、SSL 模式、证书链/信任库 | 未开始 |
| Schemas | 内省 schema 勾选树（按数据源加载真实 schema 列表） | 未开始 |
| Advanced | 连接属性键值表（增删改）、VM options | 未开始 |

驱动区（范围已收窄，2026-12-06 裁决）：

1. 只显示两项：驱动名称 + 版本，随内置包版本走，只读一行，不占版面。示例：
   - PG：`Npgsql 10.x`
   - MySQL：`MySqlConnector x.x`
   - SQL Server：`Microsoft.Data.SqlClient x.x`
   - SQLite：`Microsoft.Data.Sqlite x.x`
   - Redis：`StackExchange.Redis x.x`
2. 版本号必须从程序集实际版本读取，不许手写常量；读不到就显示「未知」，不伪造。
3. 不做（本轮明确排除，避免假按钮）：驱动下载、检查更新、缺失驱动安装入口、Drivers 下载页；驱动若后期独立成模块再单开需求。

连接测试：

1. `Test Connection` 对 PG / MySQL / SQL Server / SQLite 各跑一次，成功显示服务端版本 + 当前用户 + 可写性，失败显示错误原文。
2. 所有字段落盘到 `ConnectionStore`，重开弹窗值仍在。

## 4. P4-3 外壳与对话框视觉审计

对照对象：PG / MySQL / SQL Server / SQLite / Redis 五个真实连接。
审计维度：窗口尺寸、标题栏、按钮高度、分页标签、间距、字体、图标位置、禁用态、错误态。

每个弹窗交付「改前 / 改后」截图各一张，差异与结论写进本文件第 5 节对照表。判定为「四不像」的退回重做，不接受微调收工。

## 5. 对照记录

| 弹窗 | 改前截图 | 改后截图 | 差异结论 | 状态 |
| --- | --- | --- | --- | --- |
| Settings | 待采集 | — | — | 未开始 |
| Data Sources and Drivers | 待采集 | — | — | 未开始 |
| New Data Source 向导 | 待采集 | — | — | 未开始 |
| Test Connection 结果区 | 待采集 | — | — | 未开始 |

## 6. 现状测绘（代码侧）

| 现状文件 | 行数级 | 现状 | 目标 |
| --- | --- | --- | --- |
| `Shell/SettingsWindow.cs` 及 7 个分部 | 见测绘结果 | 仅数据模型可用，布局未按 DataGrip 重排 | 按第 2 节重排，缺项补齐 |
| `Connections/ConnectDialog*.cs` | 见测绘结果 | 字段不全、分页不全 | 按第 3 节补齐 |
| `Connections/DataSourceSettingsPage.cs` | 见测绘结果 | 表单可用但不是 DataGrip 分页结构 | 作为两条线唯一接口，内部重排 |

测绘结果由 P4 测绘批次回填（逐项 字段 → 现有 file:line → 缺失项）。

## 7. P5 性能与可靠性（待排期）

| 项 | 判定口径 | 状态 |
| --- | --- | --- |
| 大库结构加载 | 5000 表库首次加载 ≤ 8s，滚动不卡顿 | 未开始 |
| 10 万行网格 | 打开 ≤ 3s，滚动 60fps，内存增量 ≤ 200MB | 未开始 |
| 取消/超时 | 语句取消 1s 内生效，超时按设置中断并留结果 | 未开始 |
| 内存占用 | 空闲 ≤ 300MB，10 万行后 ≤ 600MB | 未开始 |
| AOT 产物体积与启动 | win-x64 单文件 ≤ 60MB，冷启动 ≤ 2s | 未开始 |

## 8. P6 交付（待排期）

| 项 | 交付物 | 状态 |
| --- | --- | --- |
| 安装包/单文件 | win-x64 / linux-x64 / osx-arm64 单文件 + 校验和 | 未开始 |
| CLI / MCP 冒烟 | 连接、查询、导出三条命令的可重复脚本 | 未开始 |
| 539 条验收矩阵 | 每条 已实现/不做 + 证据，导出 CSV | 未开始 |
| 文档与发布说明 | README、变更说明、已知限制 | 未开始 |
