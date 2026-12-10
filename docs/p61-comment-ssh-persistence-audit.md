# #61 注释与 SSH 持久化收口核查

> 核查对象：连接「注释 comment」持久化、SSH 私钥口令（`<id>:sshKeyPass`）凭据隔离与往返，以及 parity 文档列出的其余 SSH/连接字段。
> 基线：`origin/main` @ `78e0b80`；核查日期 2026-12-11。
> 判定口径：每条结论附代码证据（文件:行 + 落盘键名）；「未接线 / 未取证 / 无模型落点」如实标注，不记为已完成。本仓库凭据持久化约定见 `docs/credential-storage.md`。

## 1. 结论先行

| 核查项 | 结论 | 备注 |
| --- | --- | --- |
| a. 注释 comment — 落盘 | **已落地** | 写入 `connections.json` 的 `comment` 键；空值不落键 |
| a. 注释 comment — 重开回填 | **已落地** | 经 `ConnectionProfile` 回填到对话框注释行 |
| a. 注释 comment — 空值存 null | **已落地** | 空串/缺键读回 `null`；不落明文空串 |
| a. 注释 comment — 链接展开可见 | **已落地**（对话框内） | 「添加注释」链接点击后展开注释行；注释文本未在草稿列表行 / 主界面树节点渲染（见 §4） |
| b. SSH 口令 — 只进 `credentials.json` secret blob | **已落地** | 键位 `<id>:sshKeyPass`；连接文件 tunnel 段不落口令 |
| b. SSH 口令 — `connections.json` 无明文 | **已落地** | 回填侧口令经凭据库取回；连接文件不写口令字段 |
| b. SSH 口令 — 删除连接清 secret | **已落地** | 删除时移除 `<id>:sshKeyPass`；本轮补直接回归断言 |
| b. SSH 口令 — `HasSecret` 纳入 | **本轮补齐** | 列表重算口径已纳入；保存返回值口径原先漏私钥口令，已修正并补断言 |
| b. SSH 口令 — 重开回填 | **已落地** | 凭据库取回回填到 `Tunnel.PrivateKeyPassphrase` |
| c. 私钥路径 | **已落地** | `keyPath` 落 `connections.json` tunnel 段 |
| c. 用户自定义端口转发规则 | **未接线 / 无模型落点** | 现有隧道是本地回环转发机制；无本地/远程转发规则配置字段 |
| c. agent 分组（`AllowAgent`） | **已落地** | 语义为「允许智能体访问」开关，落 `allowAgent`；非 DataGrip 连接分组概念 |
| c. 信任库 `TrustStore` | **已落地** | `trustStore` 落连接文件，UI 三勾选往返已接线 |
| c. 代理 `ProxyOptions` | **已落地** | 代理主机/端口/用户/口令经既有链路往返 |

本轮一处代码修正：`ConnectionStore.Save` 返回值的 `HasSecret` 纳入私钥口令，与列表重算口径对齐；另补两条 Core 回归断言（SSH 口令删除清理、私钥口令场景 `HasSecret` 标记）。

## 2. a. 注释 comment 持久化

### 2.1 落盘到 `connections.json`

- 模型：`ConnectionProfile.Comment`（`src/DataSurf.Abstractions/ConnectionProfile.cs`）、`SavedConnection.Comment`（`src/DataSurf.Abstractions/SavedConnection.cs:49`，`string?`）。
- 序列化：`ConnectionStore` 仅当 `Comment` 非空时写键（`src/DataSurf.Core/Connections/ConnectionStore.cs:628-631`）：

  ```csharp
  if (entry.Comment is { Length: > 0 })
  {
      writer.WriteString("comment", entry.Comment);
  }
  ```

- 落盘映射（对话框 → 模型）：`ConnectDialog.cs:675`，空注释写 `null`，非空写 `Trim()` 后文本。

### 2.2 重开回填

- 读取：`ConnectionStore.cs:376` `ReadString(item, "comment")`；还原成 profile 时 `ConnectionStore.cs:285` `Comment: saved.Comment`。
- 对话框回填：`ConnectDialog.cs:717` 调 `SyncComment(profile.Comment)`；`ConnectDialog.General.cs:95-99` 回填文本，有值保持注释行展开、无值收起。
- 控件：`ConnectDialog.General.cs:17-22` 注释输入框 `_comment` 与注释行 `_commentRow`（初始隐藏）。

### 2.3 空值存 null

- 模型字段可空；保存时空注释写 `null`（`ConnectDialog.cs:675`），序列化侧空值不落键（`ConnectionStore.cs:628`）。
- 旧条目缺 `comment` 键时读回 `null`：既有回归 `DialogSettingsTests.LegacyEntryWithoutNewFieldsDefaultsToNull` 断言 `Comment` 为 `null`。
- 结论：空值不以空串落盘，重开读回 `null`，与可空模型一致。

### 2.4 链接展开与列表可见性

- 对话框内：注释链接点击触发 `ShowCommentRow()`（`ConnectDialog.General.cs:88-92`），注释行展开并聚焦输入框；既有无头断言 `PrefilledProfile_RestoresCommentAndColorTag` 验证注释文本回填与注释行可见。
- **未接线（列表节点不渲染注释）**：左侧草稿列表行 `BuildDraftRow`（`ConnectDialog.List.cs:251-326`）只渲染名称、只读/生产徽标、颜色点与品牌图标；主界面连接树节点 `CreateSavedNode`（`src/DataSurf.Desktop/Schema/Tree/SchemaTree.Nodes.cs:408-415`）只渲染连接名、品牌图标与状态点。注释文本不在任何列表/树节点展示。
- 边界说明：parity 对照表 §2 对注释的要求是「注释链接 + 注释输入框」控件，未要求在列表节点展示注释；因此这一项记为**展示层现状未接线**，不属于持久化缺口，是否在列表/树节点补注释展示属后续 UI 决策。

## 3. b. SSH 私钥口令凭据隔离与往返

键位：`<id>:sshKeyPass`（`ConnectionStore.Key(id, kind)`，`ConnectionStore.cs:291`）。

### 3.1 只进凭据库、不落连接文件

- 持久化：`ConnectionStore.cs:137-145`，私钥口令取 `stored.Tunnel?.PrivateKeyPassphrase`，非空写入凭据库 `sshKeyPass`，空则移除既有条目。
- 连接文件 tunnel 段序列化只写 `host / port / user / keyPath / acceptUnknownHostKey`（`ConnectionStore.cs:643-659`），**不写** `Password` 与 `PrivateKeyPassphrase`。
- 反序列化：`ReadTunnel`（`ConnectionStore.cs:396-403`）口令字段传 `null`，不从连接文件读口令。
- 既有回归 `SshKeyAuth_KeyPathAndPassphrase_RoundTripThroughSecretStore` 断言：私钥路径 `id_ed25519` 出现在连接文件，口令 `key-passphrase-777` 不出现在连接文件；回填后 `Tunnel.PrivateKeyPassphrase` 取回口令。

### 3.2 删除连接清 secret

- 代码：`ConnectionStore.cs:189-193`，删除时依次移除 `db / ssh / proxy / sshKeyPass / tlsKeyPass` 五类 secret。
- 本轮补回归 `SshKeyPass_RemovedOnConnectionDelete`：保存带私钥口令的连接后凭据文件含 `<id>:sshKeyPass` 键；`Remove` 后键位与明文均不在凭据文件。

### 3.3 HasSecret 纳入（本轮修正）

- 列表重算口径：`ConnectionStore.cs:70-74`，`HasSecret` 纳入 `db / ssh / proxy / sshKeyPass / tlsKeyPass` 五类。
- **缺口**：`Save` 返回值原先的 `HasSecret` 计算（`ConnectionStore.cs:160-163`）纳入了数据库口令、SSH 口令、代理口令、TLS 密钥口令，**漏了私钥口令**；与列表重算口径不一致。影响面：仅命令行保存后即时打印的 secret 标记；列表/诊断导出走列表重算口径，不受影响。
- **修正**：`ConnectionStore.cs:158-164` 返回值 `HasSecret` 补入 `|| sshKeyPassphrase is { Length: > 0 }`，与列表口径对齐。
- 本轮补回归 `SshKeyPass_MarksSavedAndListedHasSecret`：仅持有私钥口令（无数据库/SSH/代理/TLS 口令）时，保存返回值与列表重算 `HasSecret` 均为 `true`。

### 3.4 重开回填

- `ConnectionStore.cs:217-221`，从凭据库取回 `<id>:sshKeyPass`，回填到 `Tunnel.PrivateKeyPassphrase`。

## 4. c. 其余 SSH / 连接字段逐项

| 字段 | 落盘键 / 模型 | 结论与证据 |
| --- | --- | --- |
| 私钥路径 `PrivateKeyPath` | tunnel 段 `keyPath` | **已落地**。序列化 `ConnectionStore.cs:653-656`；读取 `ConnectionStore.cs:401`；往返断言见 `SshKeyAuth_KeyPathAndPassphrase_RoundTripThroughSecretStore` |
| SSH 主机 / 端口 / 用户 | tunnel 段 `host / port / user` | **已落地**。`ConnectionStore.cs:646-651`、读取 `:397-399` |
| SSH 口令 `Password` | secret 键 `<id>:ssh` | **已落地**。凭据库隔离；回填 `ConnectionStore.cs:211-214` |
| 用户自定义端口转发规则 | 无 | **未接线 / 无模型落点**。`SshTunnelOptions` 无本地/远程转发目标主机、端口字段；`SshTunnel` / `ProxyTunnel` 是把数据库连到回环端口的隧道实现机制，不是用户可配的转发规则表。DataGrip 侧端口转发属 IDE/平台能力，归档 gap-plan 已判为无对应物；本轮不自造字段语义 |
| agent 分组 / 智能体访问 `AllowAgent` | 顶层 `allowAgent` | **已落地**。语义为「允许智能体访问」开关，落盘 `ConnectionStore.cs:476`、读取 `:345`、回填 `:254`。注意它不是 DataGrip 的连接分组（agent 分组）概念 |
| 信任库 `TrustStore` | tls 段 `trustStore` | **已落地**。序列化 `ConnectionStore.cs:688-691`、读取 `:426`；UI 三勾选（ide/java/system）往返见 `TlsTrustStoreAndPassphrase_ReadBackIntoModel` 等无头断言 |
| 代理 `ProxyOptions` | proxy 段 | **已落地**。代理主机/端口/用户/口令经既有 `ProxyOptions` 链路往返；代理口令 `<id>:proxy` 走凭据库 |
| TLS 证书文件 | tls 段 `rootCertificate / clientCertificate / clientKey` | **已落地**。路径落连接文件；客户端密钥口令 `<id>:tlsKeyPass` 走凭据库，不落明文 |

### 4.1 未接线 / 未取证项（不在本轮补做）

- 已保存 SSH 配置的持久化库、项目级/应用级可见性、自定义名、命令模板、OpenSSH 配置等：反编译取证见 `docs/decompile/ssh-ssl.md:221`，用途与入口未取证，标 `TODO(evidence)`，未自造字段语义。
- 代理凭据结构：`ProxyParams.authData` 的具体类型（口令 / 键盘交互 / 私钥）未展开，我方暂只映射用户名 + 口令（`docs/decompile/ssh-ssl.md:232`）。
- 连接列表 / 树节点的注释文本展示：见 §2.4，属展示层未接线，待产品决策。

## 5. 本轮代码改动与回归

### 5.1 产品代码

- `src/DataSurf.Core/Connections/ConnectionStore.cs`：`Save` 返回值 `HasSecret` 纳入私钥口令（`sshKeyPassphrase`），与列表重算口径对齐。

### 5.2 回归测试（`tests/DataSurf.Core.Tests/DsrcSecSecurityTests.cs`）

- `SshKeyPass_RemovedOnConnectionDelete`：SSH 私钥口令删除连接后从凭据库清除，键位与明文不留存。
- `SshKeyPass_MarksSavedAndListedHasSecret`：仅私钥口令场景，保存返回值与列表重算均标记 `HasSecret = true`。

### 5.3 三绿（新基线实测）

- build：0 错误（既有 XML 注释 warning 非错误）。
- test：0 失败，1392 通过（Core 684 / Ui.Headless 269 / Ui.Tests 266 / Contract 50 / Sql.Structure 62 / Providers.MySql 25 / Providers.SqlServer 24 / Architecture 12）。
- format：`dotnet format DataSurf.slnx --verify-no-changes` 退出 0（未带 `--nologo`）。

## 6. 复算口径

- 凭据文件顶层属性名即 secret 键（`<id>:sshKeyPass` 等）；blob 为密封后的 Base64 承载，明文不出现在 `credentials.json`。
- 连接文件不持久化 `HasSecret` 标记；该值由 `List()` 每次从凭据库重算。
- 本次核查未改动 `Settings/Pages/*`、`SettingsWindow*`、各 `*Styles.cs`、`Tokens.cs`、`SchemaTree*`；`ConnectDialog.TestHooks.cs` 未改动。
