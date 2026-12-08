# 第二轮反编译取证：锁角标 / 重写上方设置词条 / SSH 代理分组 / DBMS 驱动图标

口径：本表只填在 DataGrip 2026.3 反编译源码与资源文件里读到的值；取不到的项标「本轮未取到」并写明卡点，不做推测。证据格式：`jar 名 · sha256 前 8 位 · 类全名.方法 · 反编译文件:行号 · evidence id`。反编译产物落在 `C:\ds-vf\round2\`；类清单与引用关系走 craft-anything CLI `--deep`；文案结论以 `.properties` 资源原文为准。本轮范围：目标 6（锁角标）、目标 7（「重写上方设置」词条）、目标 8（SSH 代理分组）、目标 9（DBMS 驱动 Logo）。

## 1. 锁角标 `locked.svg` 的绑定类与显示条件（目标 6）

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| `Locked` 图标常量 | `DatabaseIcons.Locked` 指向 `icons/expui/locked.svg`（expui）与 `icons/locked.svg`（legacy），均 16×16（`viewBox="0 0 16 16"`） | `intellij.database.jar`(e4e45cfc) · `icons.DatabaseIcons.Locked` · `DatabaseIcons.java:251` | ev_9b130877d2f0326a9d4b9b0a21ad14512985584f7785d6c503d57c6829658a6f | 已证实 |
| `LockUltimate` 图标常量 | 指向 `icons/expui/lockUltimate.svg` / `icons/lockUltimate.svg`，16×16 | `intellij.database.jar`(e4e45cfc) · `icons.DatabaseIcons.LockUltimate` · `DatabaseIcons.java:253` | ev_9b130877d2f0326a9d4b9b0a21ad14512985584f7785d6c503d57c6829658a6f | 已证实 |
| 角标叠加实现类 | `IconWithLockOverlay` 继承平台 `IconWithOverlay`；单参构造器以 `DatabaseIcons.Locked` 作为角标图标 | `intellij.database.impl.jar`(79ca7668) · `com.intellij.database.run.actions.IconWithLockOverlay.<init>` · `IconWithLockOverlay.kt:11-15` | ev_271e9a854f7fca4988eee20610af59f91da57bdf0e8f9ef9d4a387da7efd956a | 已证实 |
| 角标贴附位置 | 锚定主图标左下角；`getOverlayShape` 在 16×16 主图标画布内占 x 0..7、y 10..16（宽 7、高 6），坐标按 `getScale()` 缩放 | `intellij.database.impl.jar`(79ca7668) · `IconWithLockOverlay.getOverlayShape` · `IconWithLockOverlay.kt:33-46` | ev_271e9a854f7fca4988eee20610af59f91da57bdf0e8f9ef9d4a387da7efd956a | 已证实 |
| 数据源节点锁条件 | `LocalDataSource.isReadOnly()` 为真时，数据源树节点图标叠锁；只读对应选项页「只读」复选框（`DataSourceOptionsPanel` 读写 `isReadOnly()`） | `intellij.database.impl.jar`(79ca7668) · `com.intellij.database.view.DbNodeDescriptorHelper.getLocalDataSourceIcon` · `DbNodeDescriptorHelper.kt:185-189`（判据 `ds.isReadOnly()` 在 187） | ev_271e9a854f7fca4988eee20610af59f91da57bdf0e8f9ef9d4a387da7efd956a | 已证实 |
| 付费/免费档锁 | `DbeTierUtilCore.isFreeTier()` 为真时，工具条动作的禁用图标叠 `LockUltimate` 角标（付费功能锁，作用于 disabled 图标） | `intellij.database.impl.jar`(79ca7668) · `com.intellij.database.util.DbeTierUtil.adjustPaidTier` · `DbeTierUtil.kt:50-97`（`isFreeTier()` 在 51，`DatabaseIcons.LockUltimate` 在 77，叠加在 78） | ev_271e9a854f7fca4988eee20610af59f91da57bdf0e8f9ef9d4a387da7efd956a | 已证实 |
| 驱动未下载态贴锁 | 本轮未取到：已扫描 6 个 DB jar 字节码，除上述两处外无 `Locked`/`LockUltimate` 字段引用；驱动就绪状态（未下载）的绑定类不在已扫描 jar 内 | 负向证据见下表 | — | ev_9b130877d2f0… / ev_271e9a854f7f… | 本轮未取到：卡点为驱动下载/校验相关类未定位 |
| 驱动版本不匹配态贴锁 | 本轮未取到，卡点同上 | 同上 | — | 同上 | 本轮未取到 |
| 驱动授权态贴锁 | 本轮未取到：源码中付费/授权类锁为免费档 `LockUltimate`（见上），未发现驱动授权态专用角标 | 同上 | — | 同上 | 本轮未取到 |

负向证据（对应 jar 内无 `Locked` / `LockUltimate` 引用）：

| jar(sha8) | evidence id |
| --- | --- |
| `intellij.database.core.impl.jar`(4029f556) | ev_2c6c2a44838ecb8ce5a9671f68f72c98ca4f90107c0fdfeff22df215a42ef541 |
| `intellij.database.connectivity.jar`(776eb058) | ev_c89a36d5d035aa5bc93a4cb1964b4b88762408ae6ce175f282e9287ef76a039e |
| `intellij.database.ssh.ui.jar`(4e5f3030) | ev_5d4b91f2e9ddab203e16c73214019890e4218ab1b396af4eeb3ffda51c8bc2eb |
| `intellij.database.sql.impl.jar`(652149c2) | ev_333acaf35aba24e24b3f0e48f1667b97d76d3625238edcb4418fa42258e192fd |
| `intellij.database.ai.jar`(fd455cca) | ev_3a7ead583597f1940707eed078d20583026b2519ad50c93113fc56bfe1c70277 |
| `intellij.database.jar`(e4e45cfc) | ev_ca0b5e4463a347bdd00027c7d642f670606a102c34af1a12d10bbc0d2720faeb |

## 2. 「重写上方设置」词条的 key 与 bundle（目标 7）

| 目标 | 结论 | jar(sha8) | 类名.方法 / 资源路径::key | 行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| Bundle 类全名 | `com.intellij.database.DatabaseBundle` | `intellij.database.jar`(e4e45cfc) · `com/intellij/database/DatabaseBundle.class` | 类清单 | ev_9781922cbe228e4d175ca8157af90262a88da85fded30a0f4dcf41816fd3c73f | 已证实 |
| 词条 key 与调用点 | key `data.source.editor.url.ad`；`withAuth` 为真时挂在 URL 输入框下方标签，`ComponentStyle.SMALL` | `intellij.database.impl.jar`(79ca7668) · `com.intellij.database.dataSource.url.ui.DynamicJdbcUrlEditor.<init>` · `DynamicJdbcUrlEditor.java:327`（`DatabaseBundle.message("data.source.editor.url.ad")`） | 327 | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |
| 英文原文 | `<html>\u00A0<font color=#888888>Overrides settings above</font></html>` | `intellij.database.jar`(e4e45cfc) · `messages/DatabaseBundle.properties::data.source.editor.url.ad` | 1174 | ev_9781922cbe228e4d175ca8157af90262a88da85fded30a0f4dcf41816fd3c73f | 已证实 |
| 中文原文 | `<html> <font color=#888888>重写上方设置</font></html>` | `localization-zh.jar`(baa8bf2c) · `messages/DatabaseBundle.properties::data.source.editor.url.ad` | 1187 | ev_18d87695ae14640e5fdc804ed3e618dcf293ddf89d79dff2430315523dae5544 | 已证实 |

## 3. SSH 代理分组（Proxy）真实字段与归属（目标 8）

### 3.1 领域模型（平台 ssh 插件）

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 命令代理 | `SshProxyConfig.Command(command: String)`，外部命令代理（命令串） | `intellij.platform.ssh.jar`(b626cbed) · `com.intellij.ssh.config.SshProxyConfig.Command` · `SshProxyConfig.kt:6` | ev_11b846aeb086f17a6bd7458fd6048d5e801b81cdb2c0205252d193b1d5b260cb | 已证实 |
| HTTP 代理 | `SshProxyConfig.HTTP(host: String, port: Int, authCredentials: Credentials?)` | `intellij.platform.ssh.jar`(b626cbed) · `SshProxyConfig.HTTP` · `SshProxyConfig.kt:39` | ev_11b846aeb086f17a6bd7458fd6048d5e801b81cdb2c0205252d193b1d5b260cb | 已证实 |
| SOCKS 代理 | `SshProxyConfig.SOCKS(host: String, port: Int, authCredentials: Credentials?)` | `intellij.platform.ssh.jar`(b626cbed) · `SshProxyConfig.SOCKS` · `SshProxyConfig.kt:87` | ev_11b846aeb086f17a6bd7458fd6048d5e801b81cdb2c0205252d193b1d5b260cb | 已证实 |
| 序列化模型 `ProxyParams` | `proxyHost`(String)、`proxyPort`(Int)、`proxyType`(枚举 `NO_PROXY / HTTP / SOCKS / IDE_WIDE_PROXY`)、`authData`(代理认证数据) | `intellij.platform.ssh.core.jar`(d0d01a69) · `com.intellij.ssh.ui.unified.ProxyParamsSerializer` · `ProxyParamsSerializer.kt:36-46`（类型枚举反序列化 95-115） | ev_b44095314a16e7dbd23233c811f1b0c209c20fea68c8a97d1f1beb0bef3e40c5 | 已证实 |

### 3.2 面板分组与字段（平台统一 SSH 表单）

代理组位于 `SshConnectionConfigPatchForm` 的可折叠分组 `proxyPanel`，分组标题词条 `ssh.editor.connection.parameters.proxy.section.title`；整组可见性受 Registry 开关 `ssh.over.proxy` 控制。

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 「使用 IDE 全局代理」复选框 | `useIDEWideProxySettingsCheckbox`，词条 `…proxy.use.ide.global.proxy` | `intellij.platform.ssh.ui.jar`(aca012d3) · `SshConnectionConfigPatchForm` 构造期 · `SshConnectionConfigPatchForm.kt:159-160` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 代理类型下拉 | `proxyTypeComboBox`，模型仅 `NO_PROXY / HTTP / SOCKS`（`IDE_WIDE_PROXY` 由复选框表达） | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyTypeComboBox` · `SshConnectionConfigPatchForm.kt:179-186` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 代理主机 | `proxyHostNameTextField`（文本框，36 列） | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyHostNameTextField` · `SshConnectionConfigPatchForm.kt:194` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 代理端口 | `proxyPortNameTextField`（整数域 0..65535） | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyPortNameTextField` · `SshConnectionConfigPatchForm.kt:206` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 代理认证类型下拉 | `proxyAuthTypeComboBox`（枚举 `ProxyAuthType`，含 `NO_AUTHORIZATION`） | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyAuthTypeComboBox` · `SshConnectionConfigPatchForm.kt:218` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 代理认证用户名 | `proxyAuthUserNameTextField`（16 列） | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyAuthUserNameTextField` · `SshConnectionConfigPatchForm.kt:229` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 代理认证密码 | `proxyAuthPasswordField`（`JBPasswordField`，16 列） | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyAuthPasswordField` · `SshConnectionConfigPatchForm.kt:234` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 分组可见性 | `proxyPanel.visible(Registry.is("ssh.over.proxy"))` | `intellij.platform.ssh.ui.jar`(aca012d3) · `SshConnectionConfigPatchForm` · `SshConnectionConfigPatchForm.kt:249` | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |

### 3.3 启用联动

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 主机/端口/认证类型启用 | 未勾选「使用 IDE 全局代理」时，主机 / 端口 / 认证类型字段在 `proxyType != NO_PROXY` 时启用 | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyTypeComboBoxChanged` · `SshConnectionConfigPatchForm.kt:820-863`（判据 858） | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 用户名/密码启用 | 认证类型 `!= NO_AUTHORIZATION` 且代理类型 `!= NO_PROXY` 时启用 | `intellij.platform.ssh.ui.jar`(aca012d3) · `proxyAuthTypeComboBoxChanged` · `SshConnectionConfigPatchForm.kt:754-818`（判据 775、782、800、807） | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |
| 全局代理勾选联动 | 勾选后渲染平台全局代理配置，代理类型/主机/端口/认证字段全部禁用；取消勾选恢复已保存的代理参数 | `intellij.platform.ssh.ui.jar`(aca012d3) · `useIDEWideCheckboxChanged` · `renderIDEWideProxySettings` · `SshConnectionConfigPatchForm.kt:865-877, 933-975`（字段禁用 973-975） | ev_e594469009552d79092c7dd473a68a836a4d1406137d0bed4c03872e131c4807 | 已证实 |

### 3.4 字段归属划分（.NET 侧实现 vs Java/IDE 专属）

| 字段 / 能力 | 归属 | 处置 |
| --- | --- | --- |
| 代理主机 `proxyHost` | .NET 侧有语义 | 复刻 |
| 代理端口 `proxyPort`（0..65535） | .NET 侧有语义 | 复刻 |
| 代理类型 `HTTP / SOCKS`（`NO_PROXY` 直连） | .NET 侧有语义 | 复刻 |
| 代理认证：认证类型 / 用户名 / 密码 | .NET 侧有语义（按代理认证模型映射） | 复刻 |
| `IDE_WIDE_PROXY`（跟随 IDE 全局代理，字段读平台 `ProxySettings` 并全禁用） | 纯 JVM / IDE 运行环境耦合 | **Java 专属，不做** |
| `SshProxyConfig.Command` 外部命令代理（`command` 外部 `nc`/`connect` 命令串） | 纯 JVM / 外部进程通道 | **Java 专属，不做** |

## 4. DBMS 驱动 Logo 列表与命名规则（目标 9）

### 4.1 目标方言图标清单

全部位于 `intellij.platform.icons.jar`(dfe32a83) 内 `providers/` 目录；图标为 16×16（`viewBox="0 0 16 16"`，`width/height=16`），暗色变体为同名 `_dark.svg` 兄弟文件；目录内无 `@2x` 或 32 档尺寸变体。

| DBMS | 亮色文件 | 暗色文件 | 描述符常量（`AllIconDescriptors$Providers`） | 行号 |
| --- | --- | --- | --- | --- |
| PostgreSQL | `providers/postgresql.svg` | `providers/postgresql_dark.svg` | `Postgresql` | 197 |
| MySQL | `providers/mysql.svg` | `providers/mysql_dark.svg` | `Mysql` | 181 |
| SQL Server | `providers/sqlServer.svg` | `providers/sqlServer_dark.svg` | `SqlServer` | 233 |
| SQLite | `providers/sqlite.svg` | `providers/sqlite_dark.svg` | `Sqlite` | 229 |
| Redis | `providers/redis.svg` | `providers/redis_dark.svg` | `Redis` | 209 |

描述符证据：`ev_fa5daa4ab7e774c63b4067d0b20956285e9f103a2ba5ce83e9c190f627894e55`；行号对应 `Providers.kt:181,197,209,229,233`。本轮回溯不重复导出图片；第一轮已导出的 SVG 位于 `artifacts/datagrip-ref/icons/`。

### 4.2 命名规则

| 目标 | 结论 | jar(sha8) | 类名.方法:行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 文件名大小写规则 | 描述符常量为 PascalCase（`Mysql`/`Postgresql`/`Redis`/`Sqlite`/`SqlServer`）；文件名首字母小写、保留 camelCase（`mysql.svg`/`postgresql.svg`/`redis.svg`/`sqlite.svg`/`sqlServer.svg`），**不是**按 provider id 全小写 | `intellij.platform.icons.jar`(dfe32a83) · `AllIconDescriptors$Providers` · `Providers.kt:181,197,209,229,233` | ev_fa5daa4ab7e774c63b4067d0b20956285e9f103a2ba5ce83e9c190f627894e55 | 已证实 |
| 暗色变体 | 后缀 `_dark.svg`（如 `sqlServer_dark.svg`）；描述符内不显式注册暗色文件，由图标加载器按兄弟文件约定解析 | `intellij.platform.icons.jar`(dfe32a83) · `providers/` 目录条目清单；`Providers.kt` 内无 `_dark` 注册 | ev_fa5daa4ab7e774c63b4067d0b20956285e9f103a2ba5ce83e9c190f627894e55 | 已证实 |
| 尺寸档位 | 仅 16×16 一档；`providers/` 目录共 108 个条目（亮色/暗色合计），无 `@20x20`、`@2x` 或 32 尺寸后缀 | `intellij.platform.icons.jar`(dfe32a83) · 目录条目枚举 + svg 内 `viewBox`/`width`/`height` | ev_fa5daa4ab7e774c63b4067d0b20956285e9f103a2ba5ce83e9c190f627894e55 | 已证实 |
| DB 侧方言 → 图标映射类 | 本轮未取到：平台图标描述符已定位，DBTools 侧驱动/数据源节点按方言取 `Providers` 图标的解析类未反编译 | — | — | — | 本轮未取到：卡点为需在 DBTools 节点图标解析类继续定位 |

## 5. 本轮未取到 / 卡点汇总

1. 驱动未下载 / 版本不匹配 / 驱动授权态贴锁：已扫描 6 个 DB jar 字节码，除只读节点锁与免费档付费锁外无 `Locked`/`LockUltimate` 引用；需继续在驱动下载、驱动校验、授权状态相关类定位。
2. DBTools 侧方言 → 驱动 Logo 的映射类：平台图标描述符已定位，DB 侧节点取图标路径类待反编译。
