# 凭据存储（密码落盘、迁移与降级）

这份文件记录 DataSurf 保存连接密码的口径：用哪个平台后端、落盘格式是什么、旧配置怎么迁移、后端不可用时怎么降级，以及密码为什么不会进日志和诊断包。

## 1. 存储入口

凭据包括数据库密码、SSH 隧道密码、代理密码。所有密封、取回、删除都走 `ISecretStore` 抽象，实现放在 `src/DataSurf.Core/Connections/Secrets/`；对话框、向导、Agent CLI 不直接调用加解密。`ConnectionStore` 是唯一读写 `credentials.json` 的上层，连接串里不内联密码。

## 2. 平台后端

| 平台 | 后端 | 实现方式 | 验证状态 |
| --- | --- | --- | --- |
| Windows | DPAPI | P/Invoke `crypt32.dll` 的 `CryptProtectData` / `CryptUnprotectData`，CurrentUser 作用域 | 本机已跑迁移与解密回归 |
| macOS | 钥匙串 Keychain | P/Invoke Security.framework 的 `SecItemAdd` / `SecItemCopyMatching` / `SecItemDelete`，通用密码条目，服务名 `DataSurf` | 未在 macOS 实测 |
| Linux | Secret Service / KWallet | 当前版本只探测会话总线是否存在；协议读写未接入，按不可用降级 | 未实测 |

Windows 侧没有使用托管 `ProtectedData` 包装包，直接做静态封送的 P/Invoke，避免引入第三方程序集在 NativeAOT / 裁剪下的兼容疑问。DPAPI 密文绑定当前 Windows 账户，换账户或换机器后解不开，这是预期行为。

## 3. 密文格式

`credentials.json` 当前格式（v2）：

```json
{
  "conn-abc123:db": {
    "scheme": "dpapi1",
    "blob": "Base64..."
  }
}
```

- `scheme`：`dpapi1`（Windows DPAPI）、`keychain1`（macOS 钥匙串）、`ss1`（Linux Secret Service）。
- `blob`：文件后端是密文 Base64；原生后端是凭据库引用句柄。记录里不出现明文密码。

旧格式（v1，只作迁移源，不再新写）：

```json
{
  "conn-abc123:db": { "protected": false, "value": "Base64..." }
}
```

## 4. 一次性迁移

`List()` 和 `ToProfile()` 加载时扫描旧 v1 条目：

1. 明文条目（`protected:false`）先解出明文，再经当前后端重封。
2. 旧 DPAPI 条目（`protected:true`）只有 Windows 能解；其它平台跳过，保留原条目。
3. 迁移成功后重写 `credentials.json`，旧明文字段不再留在文件里。

当前后端不可用时不重写明文：旧条目保留在盘上，界面走降级提示，不在内存之外复制明文。

## 5. 失败降级

后端判定不可用的情形：没有 D-Bus 会话总线、连不到 Secret Service / KWallet、平台不受支持，或 DPAPI 调用失败。降级口径：

- 密码不落地，连接时现场询问。
- 连接对话框把保存方式强制为「本次会话」并禁用下拉，密码行下方的提示条说明不可用原因；不回落成明文保存。
- 在不可用后端上执行保存会抛 `ProviderException`，不写凭据文件。

## 6. 日志与诊断约束

- **不进日志**：`Log` 落盘前对 `password` / `pwd` / `secret` / `token` 赋值片段做掩码；现有调用点只记录事件名、模块、耗时，以及连接名和驱动标识，不带密码。
- **不进诊断包**：连接配置只导出剥离密码后的连接串，隧道只带主机、端口、用户名和是否有密钥 / 密码的布尔标记；`credentials.json` 只记录文件大小，不打包内容。
- **不进配置包**：导出的配置包不写隧道密码、代理密码；历史语句默认不附，只有用户显式勾选才带最近 20 条。

## 7. 未实测与遗留缺口

- macOS 钥匙串路径在 Windows 开发机上无法运行验证，发布前需要在 macOS 上回归增删查三条路径。
- Linux Secret Service / KWallet 的协议读写尚未接入，当前 Linux 一律走降级。接入时保持 `ISecretStore` 契约不变，替换 `LinuxSecretServiceSecretStore` 内的探测与调用实现即可。
- 旧 DPAPI 密文跨用户、跨机器不可解，属于 DPAPI 的设计行为，不是缺陷。
