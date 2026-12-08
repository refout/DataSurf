# 发布检查清单

维护口径：每项写清「要做什么、做到什么程度算过、当前状态、证据放哪」。状态只有三种：`已完成`、`进行中`、`阻塞项`。没有证据的不许记完成。

## Windows 签名

状态：**暂缓（2026-12-09 决定先不考虑证书）**。本节保留决策记录与后续接入位，不再推进采购；恢复时机由发布计划触发。

暂缓期间的后果要清楚：未签名的 exe 与安装包对外分发时会被 SmartScreen 拦一次（用户需点「更多信息 → 仍要运行」）；公司内网受管设备可走自签名 + 组策略，不受影响。功能开发与内部验收不需要证书。

方案（恢复时照此执行）：**OV 代码签名证书 + 云 HSM 签名**，不做 EV。

决策依据（2026-12 复核 Microsoft 官方对比表）：

- **EV 不再值那个价**。自 2024 年起 EV 与 OV 的 SmartScreen 行为相同，官方原文是 “Same as OV since 2024 — no longer instant bypass”。EV 年费 $400 起，OV $150–300，多付的钱买不到即时信誉。
- **Azure Trusted Signing 用不了**。该服务 2026 年更名为 Azure Artifact Signing，约 $9.99/月，但组织类账号只开放美国、加拿大、欧盟、英国，中国境内公司不在范围内，排除。
- **OV 的信誉仍要积累**。签名只保证来源可验证，不保证首次下载就不报警。按官方口径需要数周下载量积累，期间会有警告，对外说明时不能承诺“签了就无提示”。
- 来源：<https://learn.microsoft.com/en-us/Windows/apps/package-and-deploy/code-signing-options>、<https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview>

### 零成本路径（2026-12 复核，优先于采购）

- **Microsoft Store 首发**：2026 年起个人与公司开发者注册费均已免除（原 $19 / $99），商店对提交的 MSIX / MSI 包**重新签名**，安装不触发 SmartScreen 提示，也不需要自购证书。代价是必须打成 MSIX/MSI 并过商店审核。这是目前唯一「零证书成本 + 对外无警告」的路。
- **公司内部分发**：自签名证书 + 组策略下发根证书，零成本，但只对受管设备有效，公众下载仍是拦截状态。
- **开源项目**：SignPath Foundation 一类服务对符合条件的开源项目提供免费签名；本仓库为私有，暂不符合。
- 因此顺序调整为：**Store 优先 → 需要独立 exe 直链下载时再买 OV → 内测用自签名**。

| 项 | 要求 | 现状 |
| --- | --- | --- |
| 证书类型 | **OV（组织验证）代码签名证书**，CA 在 DigiCert / Sectigo / SSL.com 中选。CA/Browser Forum 自 2023-06 起要求代码签名私钥存放在硬件令牌或云 HSM 中，纯 PFX 文件不再被接受；本项目选**云 HSM**，以便 CI 无人值守签名，避免插拔令牌 | 未采购 |
| 采购材料 | 营业执照、组织法定名称与注册地址、对公电话、与组织域名一致的邮箱、经办人身份证明；部分 CA 另要 DUNS 编号 | 未提交 |
| 签名对象 | ① `DataSurf.Desktop.exe`（win-x64 NativeAOT 产物）；② 安装包（若采用 MSI / MSIX / Inno Setup 之一，安装包本身也要签）；③ 更新包（做增量或整包更新时，更新包与更新清单都要签，避免被中间替换） | 未签，三类产物的打包形态里只有 ① 已固定 |
| 摘要与时间戳 | SHA-256 摘要；RFC 3161 时间戳，签名后立即打，保证证书到期后旧包仍有效。时间戳服务由证书厂提供，采购时确认可用地址（常见为厂商 `timestamp.*` 端点），接入时以厂商文档为准 | 未接入 |
| CI 接入位 | `.github/workflows/aot-gate.yml` 的 `publish` job：在 `Publish NativeAOT`（当前第 79–83 行）之后、`Report artifact`（当前第 95–108 行）之前插入签名步骤，用 `if: matrix.rid == 'win-x64'` 限定只在 Windows 产物上执行。签名命令为 `signtool sign /fd SHA256 /tr <时间戳地址> /td SHA256`，证书与口令走 GitHub Secrets，云 HSM 方案改调厂商 CLI | 未接入 |
| 验证 | 签名后用 `signtool verify /pa /v` 校验一次，并把输出留在 CI 日志；本地抽检 `Get-AuthenticodeSignature` 的 `Status` 应为 `Valid` | 未做 |

已定：OV + 云 HSM。剩下三件待办：① 在哪家 CA 下单（DigiCert 贵但工具链最顺，SSL.com eSigner 便宜、CI 集成够用）；② 云 HSM 订阅挂在公司账号下还是个人账号下（对外分发应由公司持有，避免人走证废）；③ 谁持有管理权限与恢复码。三件定了才能接 CI。

## 其他平台

macOS 与 Linux 产物当前不分发签名包（macOS 未做 notarization，Linux 未做仓库签名）。要对外分发时另开一节，写清公证账号与仓库密钥来源。
