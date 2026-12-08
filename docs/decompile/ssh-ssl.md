# SSH / SSL 页反编译取证

- 取证对象：`intellij.database.impl.jar`、`intellij.database.ssh.ui.jar`（`C:\Users\xizxi\AppData\Local\Programs\DataGrip\plugins\DatabaseTools\lib\modules\`）
- 取证方式：vineflower 1.12.0 反编译（JBR `jbr/bin/java.exe`）；impl 源码落点 `_vf_out2/com/intellij/database/dataSource/`，ssh.ui 源码落点 `C:\ds-vf\sshssl\out/com/intellij/database/ssh/ui/`
- 日期：2026-12-08
- 证据口径：证据以「类名 + 方法 + 文件:行号」给出；类清单另有 craft-anything `--deep` 检索证据 id。
- 词条说明：标签取值来自 `messages/DatabaseBundle.properties` 默认（英文）词条；`messages/SshBundle` 词条文本未随本包取得，仅记录 key。

## 0. 证据 id 对照

| 类 | 证据 id | 来源 jar |
| --- | --- | --- |
| `com.intellij.database.dataSource.DataSourceSshSslPanel` | `ev_6d2d5485070c…70c8f061` | `intellij.database.impl.jar` |
| `com.intellij.database.ssh.ui.DataSourceSshPanel` | `ev_eb138b9c9650…d07f0c78` | `intellij.database.ssh.ui.jar` |
| `com.intellij.database.dataSource.DataSourceSshPanelBridgeProvider` | `ev_1e1c358142acc…ceaeb56` | `intellij.database.impl.jar` |

## 1. 外层网格（DataSourceSshSslPanel · `panel1`）

根布局 `GridLayoutManager(4, 4, Insets(0,0,0,0), -1, -1)`。`GridConstraints` 形参顺序：行、列、跨行、跨列、锚点、填充、水平伸缩、垂直伸缩。

| 控件/结构 | DataGrip 值（位置 / 词条） | 源码类名 + 方法 + 文件:行号 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| SSH 面板组件 | `(row 0, col 0, 1×4)`：`mySshPanel.getComponent()`（桥接面板，见第 3 节） | `DataSourceSshSslPanel` 构造器 · `DataSourceSshSslPanel.java:144` | `ev_6d2d5485070c…` | 已证实 |
| 分隔线 | `(row 1, col 0, 1×4)`：`TitledSeparator titledSeparator1`（无标题词条） | 构造器 · `DataSourceSshSslPanel.java:93-94` | `ev_6d2d5485070c…` | 已证实 |
| 启用 SSL 复选框 | `(row 2, col 0, 1×1)`：`myUseSSLJBCheckBox`，词条 `data.source.use.ssl.label` = "Use SS&L" | 构造器 · `DataSourceSshSslPanel.java:95-97` | `ev_6d2d5485070c…` | 已证实 |
| 从其它数据源复制 | `(row 2, col 1, 1×3)`：`mySslCopyFrom` `LinkLabel`，词条 `DataSourceSshSslPanel.link.copy.from` = "Copy from…"；过滤条件：其它数据源且 `sslCfg != null`；空列表提示 `DataSourceSshSslPanel.no.data.sources.with.ssl` | 构造器 · `DataSourceSshSslPanel.java:58,83-88,141-143` | `ev_6d2d5485070c…` | 已证实 |
| SSL 面板 | `(row 3, col 0, 1×4)`：`mySslPanel`（见第 2 节） | 构造器 · `DataSourceSshSslPanel.java:98-100` | `ev_6d2d5485070c…` | 已证实 |

## 2. SSL 面板（`mySslPanel`，`GridLayoutManager(7, 4)`）

| 行 | 列 / 控件 | 词条（默认值） | 控件类型 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | col 0：`myCACertLabel`；col 1（跨 3）：`myCaCertFileField` | `data.source.ca.label` = "C&A file:" | 标签 + `TextFieldWithBrowseButton` | `DataSourceSshSslPanel.java:101-103,107-108` | `ev_6d2d5485070c…` | 已证实 |
| 1 | col 0：`label1`（truststore 标签）；col 1（跨 3）：`panel2`（IDE / Java / System 复选框组） | `DataSourceSshPanel.use.truststore.label` = "Use truststore:" | 标签 + 嵌套面板 `GridLayoutManager(1, 4)` | `DataSourceSshSslPanel.java:124-129` | `ev_6d2d5485070c…` | 已证实 |
| 1 · 组内 | col 0：`myIDEStoreBox`；col 1：`myJavaStoreBox`；col 2：`mySystemStoreBox`；col 3：`spacer2` | `DataSourceSshPanel.ide.label`="IDE"；`DataSourceSshPanel.java.label`="Java"；`DataSourceSshPanel.system.label`="System" | 三个 `JBCheckBox` + 间隔 | `DataSourceSshSslPanel.java:130-140` | `ev_6d2d5485070c…` | 已证实 |
| 2 | col 0：`myClientCertFileLabel`；col 1（跨 3）：`myClientCertFileField` | `data.source.cert.label` = "Client certificate file:" | 标签 + `TextFieldWithBrowseButton` | `DataSourceSshSslPanel.java:104-106,109-110` | `ev_6d2d5485070c…` | 已证实 |
| 3 | col 0：`myClientKeyFileLabel`；col 1（跨 3）：`myClientKeyFileField` | `data.source.key.label` = "Client &key file:" | 标签 + `TextFieldWithBrowseButton` | `DataSourceSshSslPanel.java:111-115` | `ev_6d2d5485070c…` | 已证实 |
| 4 | col 0（跨 4）：`myPassphrase` `SslPassphraseComponent` | 标签 `data.source.key.phr.label` = "Client key &password:"；保存方式标签 `database.auth.password.storage.label` = "Save:" | 复合密码组件（`GridLayoutManager(1, 4)`，含密码框 + 存储下拉） | `DataSourceSshSslPanel.java:67,121,381-409` | `ev_6d2d5485070c…` | 已证实 |
| 5 | col 0：`jBLabel1`；col 1（跨 3）：`myModeBox` | `data.source.ssl.mode.label` = "Mode:"；模式值 `ssl.mode.require`="Require"、`ssl.mode.verify.ca`="Verify CA"、`ssl.mode.full`="Full Verification" | 标签 + `ComboBox<SslMode>`（`CollectionComboBoxModel(SslMode.values())`） | `DataSourceSshSslPanel.java:116-120,147,159-163` | `ev_6d2d5485070c…` | 已证实 |
| 6 | col 1：`spacer1`（垂直间隔） | — | `Spacer` | `DataSourceSshSslPanel.java:122-123` | `ev_6d2d5485070c…` | 已证实 |

## 3. SSH 面板（DataSourceSshPanel · `myPanel`，`GridLayoutManager(3, 3)`）

| 行 | 列 / 控件 | 词条（默认值） | 控件类型 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | col 0（跨 3）：`myUseSshCheckBox` | `ssh.panel.use.ssh.tunnel` = "Use SS&H tunnel"；首选尺寸 `Dimension(136, 22)` | `JCheckBox`（水平对齐 10） | `DataSourceSshPanel.java:53,69-72` | `ev_eb138b9c9650…` | 已证实 |
| 1 | col 0（跨 3）：`mySettingsPanel`（设置子面板，见下） | — | 嵌套面板 `GridLayoutManager(2, 3)` | `DataSourceSshPanel.java:58,75-77` | `ev_eb138b9c9650…` | 已证实 |
| 2 | col 0（跨 3）：`myErrorLabel` | 不可达时 `DataSourceSshPanel.unable.to.find.host.port` = "Unable to find remote host or port in the URL"；可达时隐藏；小字 `UIUtil.getLabelFont(SMALL)` | `JBLabel`（错误提示） | `DataSourceSshPanel.java:56,73-74,108,225-231` | `ev_eb138b9c9650…` | 已证实 |

### 3.1 SSH 设置子面板（`mySettingsPanel`，`GridLayoutManager(2, 3)`）

| 行 | 列 / 控件 | 词条（默认值） | 控件类型 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | col 0：`mySshConfigLabel`；col 1：`mySshConfigComboBox`；col 2：`myCopyButton` | 标签 `ssh.config` = "SSH configuration:"；按钮 tooltip `button.copy.tooltip` = "Copy" | `SshConfigComboBox`（`SshConfigVisibility.App`）+ `FixedSizeButton`（图标 `Actions.Copy`） | `DataSourceSshPanel.java:54-55,66,84-93` | `ev_eb138b9c9650…` | 已证实 |
| 1 | col 0：`label1`（本地端口标签）；col 1：`myLocalPortField` | 标签 `ssh.editor.local.port.label`（`messages/SshBundle`，文本未取证）；占位/动态端口 `ssh.editor.local.port.placeholder.dynamic`（`SshBundle`）或 OpenSSH 转发绑定端口 | `JBTextField`（`columns=10`） | `DataSourceSshPanel.java:57,78-83,313-315` | `ev_eb138b9c9650…` | 已证实（控件 / 位置）；词条文本未证实 |

## 4. 启用联动与状态回写

| 联动项 | DataGrip 值 | 源码位置 | evidence id | 是否已证实 |
| --- | --- | --- | --- | --- |
| SSL 勾选 → 面板可用 | `updateSslPanel()`：`UIUtil.setEnabled(mySslPanel, myUseSSLJBCheckBox.isSelected(), true)`；同时 `mySslCopyFrom.setVisible(selected)` | `DataSourceSshSslPanel.java:265-266` | `ev_6d2d5485070c…` | 已证实 |
| SSH 勾选 → 设置区可用 | `updateSshPanel()`：`UIUtil.setEnabled(mySettingsPanel, myUseSshCheckBox.isSelected(), true)` | `DataSourceSshPanel.java:210` | `ev_eb138b9c9650…` | 已证实 |
| SSH 不可用降级 | `disableAndClear()`：整面板禁用、复选框取消勾选、配置下拉 `select(null)`、本地端口清空；tooltip 记不可用原因 | `DataSourceSshPanel.java:191-200` | `ev_eb138b9c9650…` | 已证实 |
| 桥接装配 | `DataSourceSshPanelBridgeProvider.createSshPanel(project, ds, dialog, …)` 取扩展点首个实现；缺失回退 `NoOpDataSourceSshPanelBridge`（空面板） | `DataSourceSshPanelBridgeProvider.kt:20-30`；`DataSourceSshSslPanel.java:78` | `ev_1e1c358142ac…` | 已证实 |
| 复位（reset） | SSL：勾选态 `ssl != null && ssl.myEnabled`；IDE/Java/System store 未配置时默认选中；CA/证书/密钥路径、模式从 `ssl` 回填；SSH：勾选态、配置、本地端口从配置回填，无配置走 `disableAndClear()` | `DataSourceSshSslPanel.java:303-312,317`；`DataSourceSshPanel.java:268-271,277,288` | `ev_6d2d5485070c…` / `ev_eb138b9c9650…` | 已证实 |
| 保存（saveData） | SSL：CA / 客户端证书 / 客户端密钥路径、IDE/Java/System store 勾选、密码短语写入 `newSsl`；SSH：未勾选则空配置；勾选态 + 配置 id + 本地端口（解析兜底 `-1`）落库 | `DataSourceSshSslPanel.java:322-332`；`DataSourceSshPanel.java:249-253,259,263` | `ev_6d2d5485070c…` / `ev_eb138b9c9650…` | 已证实 |
| SSL 模式兜底 | 未选模式时回退 `SslMode.VERIFY_CA` | `DataSourceSshSslPanel.java:357` | `ev_6d2d5485070c…` | 已证实 |

## 5. TODO / 未证实清单（第二轮复核后）

1. **代理（Proxy）归属**：已证实本数据源对话框（`DataSourceSshSslPanel` / `DataSourceSshPanel`）不渲染代理分组；代理参数挂在独立 SSH 配置实体的 `patch.proxyParams`，由 SSH 配置编辑器对话框编辑（见 §6.3、§9）。**本轮已落地**：主页代理组已撤下，代理随配置条目在编辑器对话框内编辑（§9.1）。
2. ~~`messages/SshBundle` 词条文本~~：已从 `localization-zh.jar` 取得中文原文（§6.5）。
3. **复制按钮编辑对话框内部**：`duplicateSshConfig()` → `SshConfigComboBox.edit(true)` → 打开 `SshConfigConfigurable$ComboBoxConfigurable` 设置对话框；**本轮已落地独立编辑器** `SshConfigDialog`，但对话框内部控件树/按钮排布/字段顺序仍未反编译展开，按 §9.2 未证实处理。
4. ~~`SslPassphraseComponent` 存储下拉选项与默认值~~：已证实（§6.2）。
5. **密码框「已隐藏」占位文案**：候选 key `property.Hidden.title=已隐藏`；`DatabasePasswordField` 伪码未直接引用该 key，占位来源链路未完全证实（§6.4）。

## 6. 深取证补证（2026-12-08 第二轮，craft-anything `--deep`）

取证 jar（sha256 前 8 位）：
- `intellij.database.impl.jar` · sha `79ca7668`（DatabaseTools/lib/modules）
- `intellij.platform.ssh.ui.jar` · sha `aca012d3`（platform-ssh-plugin/lib/modules）
- `intellij.platform.ssh.core.jar` · sha `d0d01a69`（platform-ssh-plugin/lib/modules）
- `intellij.database.jdbcConsole.jar` · sha `cd9360fb`（DatabaseTools/lib/modules）
- `intellij.platform.remote.core.jar` · sha `1cd96d95`（DataGrip/lib）
- `localization-zh.jar` · sha `baa8bf2c`（localization-zh/lib）

### 6.1 `SslPassphraseComponent`（密码短语复合行）

| 目标 | 结论 | jar + sha256 前 8 位 | 类名.方法 | 行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| 行内三列布局 | 标签 `data.source.key.phr.label` → 密码字段 `myPasswordField` → 存储标签 `database.auth.password.storage.label` → 存储下拉 `myPasswordStorage` | impl.jar `79ca7668` | `DataSourceSshSslPanel$SslPassphraseComponent.<init>` | 伪码 13-22 | `ev_b665862aa535e63…` | 已证实 |
| 保存回写 | 存储类型 `myPasswordStorage.getStorage()` 写入 `sslCfg.myPasswordStorage`；凭据按 `enforceCredentials` 落盘 | impl.jar `79ca7668` | `SslPassphraseComponent.save` | 伪码 27-39 | `ev_b665862aa535e63…` | 已证实 |
| 复位 | 从 `sslCfg.myPasswordStorage` 还原存储选择；`enforceCredentials=true` 时清空密码框 | impl.jar `79ca7668` | `SslPassphraseComponent.reset` | 伪码 42-51 | `ev_b665862aa535e63…` | 已证实 |

### 6.2 `PasswordStorageComponent`（保存下拉）

| 目标 | 结论 | jar + sha256 前 8 位 | 类名.方法 | 行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| 下拉可选项 | 顺序：`Storage.NO`（从不）、`Storage.MEMORY`（直到重启）、`Storage.SESSION`（对于会话）、`Storage.PERSIST`（永久）、外加 IDE 设置项 `ide.passwords.settings`（IDE 密码设置…） | impl.jar `79ca7668` | `PasswordStorageComponent.<init>` | 伪码 8-13 | `ev_a06f04096d2938a…` | 已证实 |
| 兜底默认值 | `getStorage()` 选中项无法转换时回退 `Storage.NO` | impl.jar `79ca7668` | `PasswordStorageComponent.getStorage` | 伪码 119-121 | `ev_a06f04096d2938a…` | 已证实 |
| 各选项文案 key | 永不 `data.source.setting.password.storage.never`；内存 `….memory`；会话 `….session`；永久 `….forever` | impl.jar `79ca7668` | `PasswordStorageComponent.getText(Storage)` | 伪码 94-108 | `ev_a06f04096d2938a…` | 已证实 |

### 6.3 SSH 配置实体归属与复制按钮

| 目标 | 结论 | jar + sha256 前 8 位 | 类名.方法 | 行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| 复制按钮动作 | `duplicateSshConfig()` → `mySshConfigComboBox.edit(true)`；`edit(boolean)` 打开 `SshConfigConfigurable$ComboBoxConfigurable` 设置对话框，确定后按回选配置 reload | ssh.ui.jar `aca012d3` | `DataSourceSshPanel.duplicateSshConfig`；`SshConfigComboBox.edit` | 伪码 203-207；43-64 | `ev_119bd7a860e8d98…` | 已证实（入口）；对话框内部未证实 |
| `...` 浏览按钮归属 | `SshConfigComboBox` 继承 `ComboboxWithBrowseButton`，`...` 为基类内置浏览按钮，动作同样走 `edit(...)` | ssh.ui.jar `aca012d3` | `SshConfigComboBox.<init>` | 伪码 2、28-38 | `ev_119bd7a860e8d98…` | 已证实 |
| `SshConfig` 字段归属 | 字段：`myId / isProjectLevel / myHost / myLiteralPort / myPort / myLiteralLocalPort / myLocalPort / myUsername / myAuthType / myKeyPath / myNameFormat / myCustomName / mySshCommandTemplate / mySshTemplate / myConnectionConfigPatch / mySerializedUseOpenSSHConfig`；**实体内无独立代理字段** | ssh.core.jar `d0d01a69` | `SshConfig`（字段表） | 字段表 | `ev_a41bd346f1fed6c…` | 已证实 |
| 代理参数归属 | `SshConnectionConfigPatch.proxyParams`（`ProxyParams`：`proxyHost / proxyPort / proxyType / authData`）；代理随配置实体的 patch 持久化，不在本数据源对话框 | remote.core.jar `1cd96d95` | `SshConnectionConfigPatch`；`SshConnectionConfigPatch$ProxyParams` | 字段表 | `ev_12b7fa23090cfe…`；`ev_54323f28c496c29…` | 已证实 |
| 隧道配置落库粒度 | 数据源侧仅存「是否启用 + 配置 id + 本地端口」；主机/端口/用户名/认证/私钥/口令都在被引用的 `SshConfig` 实体里 | ssh.ui.jar `aca012d3` | `DataSourceSshPanel.createSshConfig` | 伪码 244-255 | `ev_eb138b9c9650…`（既有） | 已证实 |

### 6.4 密码框掩码与「已隐藏」

| 目标 | 结论 | jar + sha256 前 8 位 | 类名.方法 | 行号 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| 密码字段基类 | `DatabasePasswordField` 内部持有 `JBPasswordField`；右键菜单「设为空」`action.DatabasePasswordField.set.empty.text` | impl.jar `79ca7668` | `DatabasePasswordField.<init>` | 伪码 15-24 | `ev_3a8bd8ba95a226a…` | 已证实 |
| 「已隐藏」占位文案 | 候选 key `property.Hidden.title=已隐藏`（localization-zh.jar）；伪码未直接引用该 key，占位渲染链路未完全证实 | localization-zh.jar `baa8bf2c` | `DatabasePasswordField`（候选引用点未定位） | 2715 | — | **未完全证实** |

### 6.5 中文词条对照（`localization-zh.jar`，原文照录，不自译）

| bundle | key | 中文原文 | 行号 |
| --- | --- | --- | --- |
| DatabaseBundle | `ssh.panel.use.ssh.tunnel` | 使用 SSH 隧道(&H) | 3273 |
| DatabaseBundle | `ssh.config` | SSH 配置: | 3272 |
| SshBundle | `ssh.editor.local.port.label` | 本地端口(&L): | 155 |
| SshBundle | `ssh.editor.local.port.placeholder.dynamic` | <动态> | 156 |
| DatabaseBundle | `data.source.use.ssl.label` | 使用 SSL(&L) | 1252 |
| DatabaseBundle | `data.source.ca.label` | CA 文件(&A): | 1168 |
| DatabaseBundle | `data.source.cert.label` | 客户端证书文件: | 1169 |
| DatabaseBundle | `data.source.key.label` | 客户端密钥文件(&K): | 1206 |
| DatabaseBundle | `data.source.key.phr.label` | 客户端密钥和密码(&P): | 1207 |
| DatabaseBundle | `data.source.ssl.mode.label` | 模式: | 1246 |
| DatabaseBundle | `DataSourceSshPanel.use.truststore.label` | 使用信任库: | 88 |
| DatabaseBundle | `DataSourceSshPanel.ide.label` | IDE | 83 |
| DatabaseBundle | `DataSourceSshPanel.java.label` | Java | 84 |
| DatabaseBundle | `DataSourceSshPanel.system.label` | 系统 | 86 |
| DatabaseBundle | `database.auth.password.storage.label` | 保存: | 1281 |
| DatabaseBundle | `data.source.setting.password.storage.never` | 从不 | 1223 |
| DatabaseBundle | `data.source.setting.password.storage.memory` | 直到重启 | 1222 |
| DatabaseBundle | `data.source.setting.password.storage.session` | 对于会话 | 1224 |
| DatabaseBundle | `data.source.setting.password.storage.forever` | 永久 | 1221 |
| DatabaseBundle | `ide.passwords.settings` | IDE 密码设置… | 1917 |
| DatabaseBundle | `ssl.mode.require` | 需要 | 3282 |
| DatabaseBundle | `ssl.mode.verify.ca` | 验证 CA | 3283 |
| DatabaseBundle | `ssl.mode.full` | 全面验证 | 3281 |
| DatabaseBundle | `button.copy.tooltip` | 复制 | 980 |
| DatabaseBundle | `DataSourceSshSslPanel.link.copy.from` | 复制自… | 89 |
| DatabaseBundle | `DataSourceSshSslPanel.no.data.sources.with.ssl` | 没有 SSL 数据源 | 90 |
| DatabaseBundle | `property.Hidden.title` | 已隐藏 | 2715 |

### 6.6 SSL 模式枚举

| 目标 | 结论 | jar + sha256 前 8 位 | 类名 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- |
| 枚举常量顺序 | `REQUIRE` → `VERIFY_CA` → `VERIFY_FULL`；下拉模型 `CollectionComboBoxModel(SslMode.values())`；未选兜底 `VERIFY_CA` | jdbcConsole.jar `cd9360fb` | `JdbcSettings$SslMode` | `ev_563d553be8b8f2c…` | 已证实 |

## 7. 实拍对照（量测口径）

- 参考图：`artifacts/connect-dialog-parity/dialog-ssh-ssl-datagrip.png`，980×749（DataGrip 实拍）。
- 我方目标截图：996×639。
- 对齐口径：按内容区左缘与行距对齐，**不整窗缩放**；下列为参考图像素近似值（图像经截图压缩，边界取 ±2px）。

| 量测项 | 参考图近似值 | 说明 |
| --- | --- | --- |
| 内容区左缘（字段列起点 x） | ≈380 | SSH 配置下拉、本地端口与 CA/证书/密钥/口令/模式字段左缘对齐 |
| 标签列宽 | ≈372（标签右缘到字段左缘间距） | 标签右对齐于字段列之前 |
| 字段高度 | ≈27–29 px | 下拉/文本框上下边框间距 |
| 行距（行中心间距） | ≈36–40 px | 勾选行与字段行交替 |
| SSH 配置下拉右缘 | ≈889 | 其右侧依次为 `...` 浏览按钮、复制图标按钮 |
| 信任库三勾选起点 | ≈437 | IDE / Java / 系统 横向排列 |

## 8. 现有实现 vs 参考图差异清单（逐条核对）

> 现状基于 worktree `C:\ds-wt-sshssl`（#160 态）实读 `ConnectDialog.Security.cs`、`ConnectDialog.cs`、`ui.resx` / `ui.zh-CN.resx` 与现有截图。

| # | 参考图事实 | 我方现状 | 偏差性质 | 处置 |
| --- | --- | --- | --- | --- |
| 1 | 顶部仅「使用 SSH 隧道(H)」勾选，**无代理分组** | 我方存在「代理」组（类型/主机/端口/认证/用户名/口令），截图可见 | 自创偏差 | 只上报，不自删；见决策点① |
| 2 | 「SSH 配置:」下拉显示摘要 `ubuntu@134.175.191.223:22 密码`，右侧 `...` + 复制按钮 | 我方为禁用只读备注 TextBox（「暂未支持多份 SSH 配置」）+ 禁用文字「复制」按钮；无 `...` 按钮 | 结构/控件偏差 | 按图改为下拉摘要占位 + `...` + 复制按钮；实体结构见决策点② |
| 3 | 「本地端口(L):」= 5433 | 我方本地端口框为空，标签缺助记符 L | 文案/助记符偏差 | 对齐标签助记符；值留空由连接回填 |
| 4 | 一条无标题分隔线（SSH 与 SSL 之间） | 我方已有 1px `Border` 分隔线 | 一致 | 保留 |
| 5 | 「使用 SSL(L)」勾选；复制链接仅在存在其它 SSL 数据源时显示 | 我方标签为「启用 SSL」、缺助记符 L；「从其他数据源复制…」链接常显 | 文案/显隐偏差 | 对齐文案与助记符；链接随勾选/数据源条件显隐 |
| 6 | 五行 SSL 字段：CA 文件(A) → 使用信任库(IDE/Java/系统) → 客户端证书文件 → 客户端密钥文件(K) → 客户端密钥和密码(P)（值 `<已隐藏>`，同行「保存: 永久」下拉） | 顺序一致；标签文案/助记符多处不符：CA 证书文件、客户端证书、客户端密钥文件、客户端密钥口令；System 未中文化；保存下拉仅 永久/会话，缺 从不/直到重启/对于会话；密码框掩码 `•`，未显示 `<已隐藏>` | 文案/选项偏差 | 对齐标签、助记符、存储四选项与「已隐藏」占位 |
| 7 | 「模式:」下拉当前值「需要」 | 我方默认选中「验证 CA」（SelectedIndex=1）；选项文案为 要求加密/校验 CA 证书/完整校验 | 选项文案/默认值偏差 | 对齐三选项文案；默认兜底仍按证据 VERIFY_CA |
| 8 | 底部：测试连接 / PostgreSQL 18.6 / 确定 / 取消 / 应用(A) | 我方底部栏结构一致 | 一致 | 保留 |

### 8.1 待决策点（只上报，不自行决定）

**决策点①：代理分组去留（已落地）**
- 现状：本页内联了完整代理组（`Proxy Kind/Host/Port/AuthType/Username/Password`），对应模型 `Proxy` 字段。
- 参考/证据：DataGrip 本数据源对话框不渲染代理；代理归属独立 SSH 配置实体的 `patch.proxyParams`（§6.3、§9）。
- 落地：主页代理组已撤下，代理随配置条目在 `SshConfigDialog` 编辑器内编辑（§9.1）。

**决策点②：内联隧道字段 vs 配置实体 + 下拉结构（已落地）**
- 现状：主机/端口/用户名/认证方式/口令/私钥/私钥口令在本页内联落地。
- 参考/证据：DataGrip 本页只有「配置下拉 + `...` + 复制 + 本地端口」，隧道参数存于被引用的 `SshConfig` 实体（§6.3、§9）。
- 落地：主页仅保留「使用 SSH 隧道 / 配置下拉 + `...` + 复制 / 本地端口」三行；隧道与代理参数迁入 `SshConfigEntry` 实体与独立编辑器对话框（§9.1）。已保存配置持久化等边界项见 §9.2。

## 9. 配置实体与编辑器（2026-12-09 第三轮）

> 本轮按拍板决策把主页从「内联隧道字段 + 代理组」改为「配置条目实体 + 独立编辑器对话框」。下列条目给出实体归属、编辑器入口与字段映射；反编译取不到的编辑器按钮排布、表单项顺序标注为未证实，未在代码中编造对应结构。

取证 jar（sha256 前 8 位）：
- `intellij.platform.ssh.ui.jar` · sha `aca012d3`（platform-ssh-plugin/lib/modules）
- `intellij.platform.ssh.core.jar` · sha `d0d01a69`（platform-ssh-plugin/lib/modules）
- `intellij.platform.remote.core.jar` · sha `1cd96d95`（DataGrip/lib）

| 目标 | 结论 | jar + sha256 前 8 位 | 类名.方法 | 行号/字段 | evidence id | 状态 |
| --- | --- | --- | --- | --- | --- | --- |
| 编辑器入口 | `SshConfigComboBox extends ComboboxWithBrowseButton`；`edit(boolean)` 取出当前包装数据后打开 `SshConfigConfigurable$ComboBoxConfigurable` 设置窗，确定后按 `getLastSelectedData()` 的配置 id 与可见性 `reload(...)` | ssh.ui.jar `aca012d3` | `SshConfigComboBox.edit` | 伪码 `edit`；内部类 `SshConfigConfigurable$ComboBoxConfigurable` | `ev_119bd7a860e8d9821fb25532256dd938e630f8f8f34d89fb16329bc5409a1dec` | 已证实（入口）；编辑器内部控件未展开 |
| 当前配置取副本 | `getSelectedSshConfig()` 返回选中配置的 `clone()`；复制按钮 `duplicateSshConfig()` 走 `edit(true)`，以副本形式新增一份配置 | ssh.ui.jar `aca012d3` | `SshConfigComboBox.getSelectedSshConfig`；`DataSourceSshPanel.duplicateSshConfig` | 伪码 `getSelectedSshConfig`；既有 §6.3 | `ev_119bd7a860e8d98…`；`ev_eb138b9c9650…` | 已证实 |
| 配置实体字段 | 字段：`myId / isProjectLevel / myHost / myLiteralPort / myPort / myLiteralLocalPort / myLocalPort / myUsername / myAuthType / myKeyPath / myNameFormat / myCustomName / mySshCommandTemplate / mySshTemplate / myConnectionConfigPatch / mySerializedUseOpenSSHConfig`；**实体本身无独立代理字段** | ssh.core.jar `d0d01a69` | `SshConfig`（字段表） | 字段表 | `ev_a41bd346f1fed6cf6931f26ba85672bcbdfe804cf3efbeb7b1d49a4d32c4bda0` | 已证实 |
| 代理参数归属 | 代理挂在配置实体的连接补丁 `SshConnectionConfigPatch.proxyParams`；`ProxyParams` 字段：`proxyHost / proxyPort / proxyType / authData`；代理不在数据源主页渲染 | remote.core.jar `1cd96d95` | `SshConnectionConfigPatch`；`SshConnectionConfigPatch$ProxyParams` | 字段表 | `ev_12b7fa23090cfe10102e3061b01776c6a8168e8033a34341d7a122df0fe4c698`；`ev_54323f28c496c292a6aafa7235c6d0803c0999009f8ca998c97cbfafabb9f391` | 已证实 |
| 数据源侧落库粒度 | 数据源侧只存「是否启用 + 配置 id + 本地端口」；主机/端口/用户名/认证/私钥/口令都在被引用的 `SshConfig` 实体里（既有 §6.3） | ssh.ui.jar `aca012d3` | `DataSourceSshPanel.createSshConfig` | 伪码 244-255 | `ev_eb138b9c9650…` | 已证实 |

### 9.1 我方落地映射（与证据的对应与边界）

| 证据项 | 我方实现 | 边界 / TODO(evidence) |
| --- | --- | --- |
| `SshConfig` 实体 | `DataSurf.Abstractions.SshConfigEntry`（Id/Host/Port/User/UseKeyAuth/Password/PrivateKeyPath/PrivateKeyPassphrase/Proxy），构建 profile 时拆成既有 `SshTunnelOptions` 与 `ProxyOptions` | 已保存配置的持久化库、项目级/应用级可见性（`isProjectLevel`）、自定义名（`myNameFormat/myCustomName`）、命令模板（`mySshCommandTemplate/mySshTemplate`）、OpenSSH 配置（`mySerializedUseOpenSSHConfig`）均未接入，标 TODO(evidence)，不自造字段语义 |
| 编辑器对话框 | `Connections/Dialog/SshConfig/SshConfigDialog.cs`：主机/端口/用户名/认证方式/私钥文件/私钥口令 + 代理组（类型/主机/端口/认证/用户名/口令） | 编辑器内 OK/Cancel 按钮排布、表单项顺序与分组细节在反编译中未取到，按常规表单顺序落地，标未证实 |
| 下拉摘要 | `用户@主机:端口 认证方式`；无配置显示 `(无已保存配置)` | 摘要文案口径来自实拍图（`ubuntu@134.175.191.223:22 密码`），`SshUiData` 的命名/格式化规则未展开 |
| 复制条目 | 复制当前条目为新 id 条目并选中，对标 `getSelectedSshConfig()` 返回 clone + `duplicateSshConfig()` | 暂无持久化，复制仅在当前对话框内存内生效 |
| 代理组 | 随条目携带，编辑器内编辑；主页不再内联代理 | 代理经 `ProxyOptions` 既有链路（`ProxyTunnel`），与 SSH 隧道的串联顺序沿用既有模型，未按 `proxyParams.authData` 做额外凭据结构 |

### 9.2 仍未证实 / 未落地清单

1. **编辑器窗体内部**：`SshConfigConfigurable$ComboBoxConfigurable` 的控件树、按钮排布、字段顺序、分组标题与图标，本轮未反编译展开；代码内对应结构不标注为证据结论。
2. **条目命名与可见性**：`myNameFormat / myCustomName / isProjectLevel` 的渲染与选择规则未取证。
3. **高级认证字段**：`mySshCommandTemplate / mySshTemplate / mySerializedUseOpenSSHConfig` 的用途与界面入口未取证。
4. **代理凭据结构**：`ProxyParams.authData` 的具体类型（口令/键盘交互/私钥）未展开，我方暂只映射用户名 + 口令。
