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

## 5. TODO / 未证实清单

1. **代理（Proxy）分组字段**：本批反编译源码（`DataSourceSshSslPanel`、`DataSourceSshPanel`、桥接 provider）中未见代理分组及其控件；未证实 · TODO(evidence)，需在 SSH 配置编辑器（`SshConfig` / `unified` 包）继续定位。
2. `messages/SshBundle` 词条文本：`ssh.editor.local.port.label`、`ssh.editor.local.port.placeholder.dynamic` 的默认值未随本包取得；本次只记录 key，不复述猜测文案。
3. 复制按钮动作 `duplicateSshConfig()` → `edit(true)` 的具体编辑对话框行为：仅追到入口，对话框内部未反编译。
4. `SslPassphraseComponent` 存储下拉的可选项与默认存储类型：组件内部模型未在本类展开。
5. 中文显示文本：本包仅含默认英文词条，中文语言包未随附。
