# 发布检查清单

维护口径：每项写清「要做什么、做到什么程度算过、当前状态、证据放哪」。状态只有三种：`已完成`、`进行中`、`阻塞项`。没有证据的不许记完成。

## Windows 签名

状态：**阻塞项（待采购证书）**。未签名的 exe 与安装包在 Windows 上会触发 SmartScreen 警告，分发前必须完成本节。

| 项 | 要求 | 现状 |
| --- | --- | --- |
| 证书类型 | 代码签名证书。可选 OV（组织验证）或 EV（扩展验证）；两者都要走 CA 的组织核验。CA/Browser Forum 自 2023-06 起要求代码签名私钥存放在硬件令牌或云 HSM 中，纯 PFX 文件不再被接受，采购时要一并确认令牌或云 HSM 的交付方式 | 未采购 |
| 签名对象 | ① `DataSurf.Desktop.exe`（win-x64 NativeAOT 产物）；② 安装包（若采用 MSI / MSIX / Inno Setup 之一，安装包本身也要签）；③ 更新包（做增量或整包更新时，更新包与更新清单都要签，避免被中间替换） | 未签，三类产物的打包形态里只有 ① 已固定 |
| 摘要与时间戳 | SHA-256 摘要；RFC 3161 时间戳，签名后立即打，保证证书到期后旧包仍有效。时间戳服务由证书厂提供，采购时确认可用地址（常见为厂商 `timestamp.*` 端点），接入时以厂商文档为准 | 未接入 |
| CI 接入位 | `.github/workflows/aot-gate.yml` 的 `publish` job：在 `Publish NativeAOT`（当前第 79–83 行）之后、`Report artifact`（当前第 95–108 行）之前插入签名步骤，用 `if: matrix.rid == 'win-x64'` 限定只在 Windows 产物上执行。签名命令为 `signtool sign /fd SHA256 /tr <时间戳地址> /td SHA256`，证书与口令走 GitHub Secrets，云 HSM 方案改调厂商 CLI | 未接入 |
| 验证 | 签名后用 `signtool verify /pa /v` 校验一次，并把输出留在 CI 日志；本地抽检 `Get-AuthenticodeSignature` 的 `Status` 应为 `Valid` | 未做 |

待采购确认的两件事：证书类型选 OV 还是 EV（EV 的 SmartScreen 信誉积累更快，成本更高）、令牌或云 HSM 由谁保管。两项定了才能接 CI。

## 其他平台

macOS 与 Linux 产物当前不分发签名包（macOS 未做 notarization，Linux 未做仓库签名）。要对外分发时另开一节，写清公证账号与仓库密钥来源。
