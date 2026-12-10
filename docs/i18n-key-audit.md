# i18n 中英词条完整性全量核查

> 范围：对 en/zh 两套 resx、生成的 `I18nResources.g.cs` 与代码取串点做一次全量对账，登记差集、空值、生成物不同步、引用缺失、死键与键名规范六类结果。本轮只修真坏账，不批量删死键；不改动产品业务逻辑。

## 1. 背景与目标

多批次都在「新增 key + 重跑 `tools/gen-i18n-resources.ps1`」，报告里反复出现「en=zh=1496 / 1498 平衡」这类口径，但此前没有做过一次全量对账：是否存在只在 en 有、只在 zh 有、值为空、resx 与生成产物不同步、代码引用了 resx 里没有的 key，或 resx 里留了从未被引用的死键。

本次按六个维度一次性对账，并把结果落盘为可复跑的脚本与明细。

## 2. 扫描范围与口径

### 2.1 三处来源

| 来源 | 路径 | 说明 |
| --- | --- | --- |
| en-US 真源 | `src/DataSurf.Core/Localization/Resources/ui.resx` | canonical key 与英文原词 |
| zh-CN 真源 | `src/DataSurf.Core/Localization/Resources/ui.zh-CN.resx` | key 与 en 完全一致，value 为简体中文 |
| 生成产物 | `src/DataSurf.Core/Localization/Generated/I18nResources.g.cs` | `EnUs` / `ZhCn` 两个静态字典，运行时零反射，禁止手改 |

### 2.2 取串点识别

代码侧识别以下取串形式：

- `Ui.T("key")`、`Ui.T("key", args)`；
- `Ui.Menu("key", hotkey)`；
- `LocalizationService.Instance.Get("key")` 及包装 `Locale.Get("key")`、`Get("key")`。

此外，目录/枚举映射、菜单定义、`switch` 分支里以字面量出现且命中 resx 键的字符串，一并视为已引用，避免把 `DisplayTypeCatalog.HeaderKey(...)`、列头菜单定义这类表驱动键误判为死键。

### 2.3 口径边界

- **生成产物不计入代码引用**：`I18nResources.g.cs` 字典里的键字面量不参与「是否被代码引用」判定，否则死键会被生成物兜底成 0。
- **测试目录单列**：测试文件里的缺失 key 多为回退桩或非本地化调用，单列、不阻断；IP/IP:端口字面量（如 `KnownHosts.Get("10.0.0.10", 22)`）按非本地化字面量排除。
- **动态拼接 key 不在静态对账范围**：按枚举/类型在运行时拼出的键无法静态判定，本文不据此判死键。
- **键名规范口径**：只标明确违例——空键、首尾空格、键名含中文、键名含 `.` `:` `;` 分隔符；连字符、斜杠、括号、省略号及术语下划线（`snake_case` 等）按既有文案约定保留，不判违例。

## 3. 对账总表（基线 `38ea1d4`）

| 维度 | 计数 | 判定 |
| --- | --- | --- |
| en 词条数 | 1502 | — |
| zh 词条数 | 1502 | — |
| 代码取串点 | 1582 处 / 1436 个唯一键 | — |
| ① 只在 en（en 有 zh 无） | 0 | 平衡 |
| ① 只在 zh（zh 有 en 无） | 0 | 平衡 |
| ② 空值 / 空白值（en / zh） | 0 | 无空值 |
| ③ resx 有而 g.cs 无（en / zh） | 0 / 0 | 同步 |
| ③ g.cs 有而 resx 无（en / zh） | 0 / 0 | 同步 |
| ④ 代码引用但 resx 缺失 | 0 | 无真坏账 |
| ⑤ 死键：resx 有代码未引用 | 66 | 待产品确认，不删 |
| ⑥ 键名规范违例 | 0 | 无明确违例 |

> 测试目录缺失 key 1 条：`No.Such.Key`（`tests/DataSurf.Core.Tests/LocalizationServiceTests.cs:39`），是回退逻辑故意使用的不存在键，不属于坏账。

机读明细：`artifacts/toolchain-i18n/key-audit.md`（六类分组、文件:行）、`artifacts/toolchain-i18n/key-audit.json`（机读计数与清单）。

## 4. 本轮修复

### 4.1 真坏账：0 条

- 无空值条目；
- en/zh 键集合完全对齐，无单向差集；
- resx 与 g.cs 双向同步，无生成物漂移；
- 非测试代码没有引用 resx 缺失的 key；
- 无明确键名规范违例与拼写分叉。

### 4.2 生成物复跑校验

未改动 resx 内容；按流程重跑 `tools/gen-i18n-resources.ps1`，重新生成的 `I18nResources.g.cs` 与仓库基线 **无 diff**，确认 resx↔g.cs 一致、生成过程可重复。

### 4.3 未做的改动

- **未批量删除死键**：66 个静态扫描未命中的键全部保留，留待产品确认（见第 5 节）。
- **未改动产品业务逻辑、设置页、样式、令牌、结构树、连接对话框测试钩子**；本轮新增/改动仅为对账脚本、CI 非阻断步骤、本文档与台账行。

## 5. 待产品确认清单（66 个死键，不删）

下列键在非生成代码中未以取串调用或字面量形式出现，静态扫描判定为「暂未被引用」。其中一部分可能是页面/对话框元数据属性返回的 key、表驱动或枚举描述符在框架层统一取串，另一部分可能是早期抽取后遗留的真死键；**需结合实际界面逐一确认后再决定清理或接线**，本次不做删除。

完整清单以 `artifacts/toolchain-i18n/key-audit.md`「死键」一节为准，按疑似归属粗分如下。

### 5.1 连接 / 认证 / 数据源相关

`Allow Agent Access`、`Client Private Key`、`Connect`、`Connect Dialog Delete Property`、`Connect Dialog Driver`、`Connect Dialog New Property`、`Connect Dialog Project Group`、`Connecting…`、`Connection Failed`、`Connection Information`、`Connection String`、`Connection Succeeded`、`Connection, Credentials and Network Settings`、`Current User`、`Data Source ID`、`Data Source Properties`、`Driver and Data Source Properties`、`Driver Version`、`Jump Host`、`Jump Host Password`、`Multi-Factor (Keyboard Interactive)`、`Not Provided`、`One-Time Code`、`Production Environment`、`Proxy`、`Proxy Address`、`Proxy Password (optional)`、`Proxy Username (optional)`、`Read-Only Connection`、`Read-Only Session`、`Save Password`、`SSH Jump Host`、`Test Connection`、`Writable`、`Writable Session`。

### 5.2 设置 / 外观 / 结果网格 / 导航相关

`Color`、`Color Scheme`、`Configuration File`、`Copy Current Line Without Selection`、`DataSurf Keymap`、`Display`、`Execution`、`Export Diagnostics Check`、`Grid and Export`、`Grid Column Change Display Type Disabled Reason`、`Input Inspections`、`Line Numbers`、`Local History`、`Lock Sources`、`Locked Prefix`、`Locked Suffix`、`Material Fallback Win10`、`Navigation`、`Options Browse`、`Paging SQL`、`Paging Sql Description`、`Region`、`Reset Keymap`、`Restore Last Session on Startup`、`Result Grid`、`Result Query`、`Result Query Sql Description`、`Schemas Default Database`、`Schemas Search Tooltip`、`Shortcuts`、`Timeouts`。

### 5.3 复核建议

1. 先核对这些键是否由设置页/对话框的 `Title`、`Description`、分组名或枚举描述符在框架层统一取串；若是，属接线未完成，应在对应界面接线而非删键。
2. 确认为早期抽取遗留、且当前界面已无入口的键，再走删除流程，删除时同步重跑生成脚本并复跑六类对账。
3. 动态拼接或按类型生成的键，静态扫描无法覆盖，界面验收时需结合真实语言切换回读确认。

## 6. 防复发机制

### 6.1 对账脚本 `tools/audit-i18n-keys.ps1`

```powershell
pwsh tools/audit-i18n-keys.ps1                          # 只读对账；真坏账退出 1
pwsh tools/audit-i18n-keys.ps1 -Json                     # 机读 JSON
pwsh tools/audit-i18n-keys.ps1 -ReportPath <path>.md     # 落盘明细
```

退出码：存在「代码引用缺失 resx」或「resx/g.cs 不同步」返回 `1`，否则 `0`；死键与规范提示不阻断。

### 6.2 CI 挂载（非阻断位）

对账脚本挂在 `.github/workflows/aot-gate.yml` 的 `quality-gate-nonblocking` 作业，作为非阻断步骤：真坏账回潮时出 warning 注解与作业摘要，不打断构建/测试全绿；死键与规范提示本就不阻断。

**未升入 `build-and-test` 阻断位的理由**：当前 66 个待确认键里可能含框架层统一取串的接线项，阻断会在未澄清前卡住合并；待第 5 节清单经产品确认、真死键清理或接线完成后，再评估是否把该脚本升为阻断门禁。

### 6.3 日常维护口径

- 新增或修改界面文案：先改对应 `.resx`，再重跑 `tools/gen-i18n-resources.ps1` 刷新静态字典，不手改 `.g.cs`。
- 提交前本地跑一次 `tools/audit-i18n-keys.ps1`，确认无「代码引用缺失 resx / resx-g.cs 不同步」。
- 键名沿用 DataGrip 英文原词、短语空格分隔；同一英文词在不同语境含义不同时拆键，不共用。
