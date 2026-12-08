# 底部动作区取证（测试连接 / 版本灰字 / 确定·取消·应用）

口径：本表只填在 DataGrip 反编译源码里读到的值；取不到的项标「TODO(evidence)」，不拿截图量值反填源码。证据格式：`类全名 · 方法/字段 · 反编译文件:行号` + evidence id。反编译产物目录 `C:\ds-vf\footer\out`，外部类路径挂 DataGrip `lib` 与 `plugins/DatabaseTools/lib/modules`。

## 1. 底部公共条结构

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 底部条容器 | Kotlin UI DSL 单 `row` 面板（`DialogPanel`） | `com.intellij.database.dataSource.ui.DataSourceTestConnectionComponent` · 构造器 · `DataSourceTestConnectionComponent.kt:50-61` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |
| 底部条边框 | `DriverInstantiateComponent.topPanelBorder` | `DataSourceTestConnectionComponent` · 构造器 · `DataSourceTestConnectionComponent.kt:66` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |

## 2. 测试连接入口与状态图标

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 测试连接链接 | 词条 `DataSourceTestConnectionPanel.test.connection`；链接右小间距 `RightGap.SMALL`；点击启动协程重连 | `DataSourceTestConnectionComponent` · `lambda$0$0`/`lambda$0$0$0` · `DataSourceTestConnectionComponent.kt:137-138,109-116` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |
| 状态图标 | 默认 `RunConfigurations.TestPassed`；实际图标取 `info.getIcon()`；图标右小间距 `RightGap.SMALL` | `DataSourceTestConnectionComponent` · `update`/`lambda$0$0` · `DataSourceTestConnectionComponent.kt:82,139-142` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |
| 详情弹窗 | 点状态文字在其西北方位弹出详情 | `DataSourceTestConnectionComponent` · `showDetails` · `DataSourceTestConnectionComponent.kt:74-78,125-127` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |

## 3. 驱动版本灰字

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 版本文字内容 | DBMS 显示名 + 精确版本；DBMS 未知/空时取数据库版本名；`Version.ZERO` 版本显示为空串 | `DataSourceTestConnectionComponent` · `update` · `DataSourceTestConnectionComponent.kt:80-102` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |
| 灰字颜色 | `GrayLabel`：常规/不可用色 `Label.disabledForeground(false)`，悬停 `Label.foreground()`；可聚焦 | `DataSourceTestConnectionComponent.GrayLabel` · `getActive/getNormal/getHover/getVisited` · `DataSourceTestConnectionComponent.kt:163-185` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |

## 4. 右侧动作工具栏（回滚）

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 工具栏装配 | `DefaultActionGroup` 放入控制器创建的回滚动作；`ActionToolbar` 横向、mini 模式；目标组件为可聚焦组件；单元格右对齐 | `DataSourceTestConnectionComponent` · `lambda$0$0` · `DataSourceTestConnectionComponent.kt:149-159` | ev_399987e635ff89a7db2a0edebb114faf2598a910939debdfe412bb942c2ef28d | 已证实 |
| 回滚动作构建 | `DumbAwareAction`，词条 `database.config.rollback.changes`，图标 `Actions.Rollback`；`ActionUpdateThread.EDT` | `com.intellij.database.view.ui.DatabaseConfigEditorImpl` · `createResetAction` · `DatabaseConfigEditorImpl.java:1047-1066` | ev_b6989cb56bc29a058a9554380a8a87f130402bf52548745535e1762c6a89a2bb | 已证实 |
| 回滚启用判据 | `update()` 中 `setEnabledAndVisible(item.isModified())`；触发动作 `configurable.reset()` | `DatabaseConfigEditorImpl` · `createResetAction` · `DatabaseConfigEditorImpl.java:1068-1074` | ev_b6989cb56bc29a058a9554380a8a87f130402bf52548745535e1762c6a89a2bb | 已证实 |

## 5. 确定 / 取消 / 应用(A) 启用链

数据库侧改动状态判据链（自下而上）：

| 环节 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 数据源可配置基类判据 | `isModified()` = `isNewDataSource()` | `com.intellij.database.dataSource.AbstractDataSourceConfigurable` · `isModified` · `AbstractDataSourceConfigurable.java:37-38` | ev_56b90f51ed99b932df52b0d2460f0849c63c0a9a2b588be9c47bbcbb0b3fb8b9 | 已证实 |
| 数据源配置判据 | 新建数据源 → `true`；名称不等 → `true`；`equalConfiguration` 不等 → `true`；否则 `isPasswordChanged() || myNameComponent.isModified()` | `com.intellij.database.dataSource.DataSourceConfigurable` · `isModified` · `DataSourceConfigurable.java:663-675` | ev_407d863000d1c7df7ec913cf8db30db955e63bbdeaa712f0f811ab8140212291 | 已证实 |
| 密码改动判据 | `isPasswordChanged()` = 主密码改 || SSL 口令改 | `DataSourceConfigurable` · `isPasswordChanged` · `DataSourceConfigurable.java:678-679` | ev_407d863000d1c7df7ec913cf8db30db955e63bbdeaa712f0f811ab8140212291 | 已证实 |
| 改动计数与监听 | `AbstractDatabaseConfigurable` 实现 `Configurable` + `ModificationTracker`；`fireChanged()`  bump 自身 tracker 并运行 watcher；`getModificationCount()` = 自身 tracker + 控制器 tracker；`UserActivityWatcher` 监听组件用户活动 → `fireChanged`，列表选中不跟踪 | `com.intellij.database.dataSource.AbstractDatabaseConfigurable` · `fireChanged`/`getModificationCount`/`registerWatcher` · `AbstractDatabaseConfigurable.java:23,79-88,91-93,102-118` | ev_da59851e30c3ae0b18cb792cf9a5ec6dd9754c0d44b6b6c701c227976cc4c20a | 已证实 |
| 编辑器聚合判据 | `isAnyEditorModified()` 在侧栏页签中查找任一编辑器已改动；`getModificationTracker()` 返回 `SimpleModificationTracker`；`clearModifiedCache()` bump tracker 并逐项 `resetModifiedCache` | `DatabaseConfigEditorImpl` · `isAnyEditorModified`/`getModificationTracker`/`clearModifiedCache` · `DatabaseConfigEditorImpl.java:535-536,832-833,395-401` | ev_b6989cb56bc29a058a9554380a8a87f130402bf52548745535e1762c6a89a2bb | 已证实 |
| 用户活动触发 | 选中可配置后经 `onUserActivity()` 触发重评 | `DatabaseConfigEditorImpl` · 侧栏选中处理 · `DatabaseConfigEditorImpl.java:347,370` | ev_b6989cb56bc29a058a9554380a8a87f130402bf52548745535e1762c6a89a2bb | 已证实 |
| 平台 dialog 刷新 Apply 启用 | 确定/取消/应用(A) 按钮本体在平台对话框封装内（`DatabaseConfigEditorImpl extends SettingsEditor<...>`，`DatabaseConfigEditorImpl.java:161`）；平台层在 action update 线程读取 `Configurable.isModified()` / `ModificationTracker` 刷新按钮启用 | 数据库侧已定位入口；平台 dialog wrapper 类未在本轮反编译 | ev_b6989cb56bc29a058a9554380a8a87f130402bf52548745535e1762c6a89a2bb | TODO(evidence)：平台订阅链与刷新方法待平台层取证 |

## 6. 快捷键绑定与按钮尺寸来源

| 控件/结构 | DataGrip 值 | 源码类名+方法+文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| 应用(A) 等按钮快捷键 | 数据库插件代码未绑定对话框按钮快捷键；`Alt+A` 一类绑定属平台 dialog 动作定义 | — | — | TODO(evidence)：平台层快捷键映射待取证 |
| 三按钮尺寸 | 按钮尺寸由平台 dialog wrapper / 平台按钮外观决定，数据库代码未写死按钮宽高 | — | — | TODO(evidence)：平台层尺寸常量待取证 |
| 回滚动作图标 | `Actions.Rollback`（平台图标常量，清单见对照表 §8） | `DatabaseConfigEditorImpl` · `createResetAction` · `DatabaseConfigEditorImpl.java:1062` | ev_b6989cb56bc29a058a9554380a8a87f130402bf52548745535e1762c6a89a2bb | 已证实 |

## 7. 未证实 / TODO

1. 平台对话框封装类（OK/Cancel/Apply 按钮构建、启用刷新回调、快捷键映射、按钮尺寸）未反编译；本轮只补齐数据库侧改动判据链与监听入口。
2. 测试连接协程内部的状态流转 lambda 反编译不完整（`// $VF: Could not decompile lambda`），重连后的状态刷新细节待补。
