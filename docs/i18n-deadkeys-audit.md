# i18n 死键分类审计（只审计、不删）

> 范围：对 `audit-i18n-keys.ps1` 报出的 66 个死键（resx 存在、静态扫描无代码引用）逐条归类，给出判定依据与建议。**本批不删除任何 resx 键**；是否清理需产品确认后另行执行。

## 1. 背景与口径

- 既有 `docs/i18n-key-audit.md` 完成过六类对账，登记死键 66 个，但未逐条区分「真死 / 被替代 / 动态拼接 / 间接引用 / 测试桩」。本批在此基础上做分类复核。
- 取串入口：`Ui.T("key")`、`Ui.T("key", args)`、`Ui.Menu("key", hotkey)`、`LocalizationService.Instance.Get("key")` 及包装 `Locale.Get("key")`。
- 复核手段：全仓 `.cs` / `.xaml` / `tools` 脚本扫描键名的引号字面量；核对表驱动字典（设置锁定 `SettingLocks.Labels`、`DisplayTypeCatalog.HeaderKey`、`FilterModeCatalog.HeaderKey`、列头菜单定义）与 XAML 资源引用；`LocalizationService` 运行时零反射，NativeAOT 安全。
- 动态拼接 key（前缀 + 变量在运行时拼出）静态扫描无法覆盖；本批另查了 `T(`/`Get(` 以变量或枚举入参的调用点，见 §7。

## 2. 实测总表（基线 `e3d37f6`）

| 维度 | 计数 | 判定 |
| --- | --- | --- |
| en 词条数 | 1608 | — |
| zh 词条数 | 1608 | — |
| 代码取串点 | 1773 处 / 1542 个唯一键 | — |
| 只在 en（en 有 zh 无） | 0 | 平衡 |
| 只在 zh（zh 有 en 无） | 0 | 平衡 |
| 空值 / 空白值（en / zh） | 0 | 无空值 |
| resx ↔ g.cs 双向不同步 | 0 / 0 | 同步 |
| 代码引用但 resx 缺失（非测试） | 0 | 无真坏账 |
| 测试目录缺失 key | 1 | 回退桩 `No.Such.Key`，不阻断 |
| 死键：resx 有代码未引用 | 66 | 待产品确认，不删 |
| 键名规范违例 | 0 | 无明确违例 |

> 台账旧记死键 66，本批实测 66，数量一致。机读清单：`artifacts/i18n-deadkeys/deadkeys.json`（六类明细）、`artifacts/i18n-deadkeys/deadkeys.txt`（66 键名）。

## 3. 分类定义

| 类别 | 判定口径 | 处置建议 |
| --- | --- | --- |
| 已被替代 | 当前界面同一概念已由一个更具体的活键渲染，旧键是重命名/旧布局残留；下表列出对应活键。 | 待产品确认后删除旧键；若活键文案已覆盖，无需保留旧键。 |
| 真死 / 历史残留 | 全仓无引号字面量、无表驱动引用、无可识别同义活键；属早期抽取后遗留或未接线字段。 | 建议删除（待确认）；若对应功能计划恢复，再接线复用旧键。 |
| 动态拼接 | 键名由前缀 + 变量在运行时拼出，静态 grep 不到。 | 本批实测 0 条，见 §7。 |
| 间接 / 反射 / 资源字典引用 | XAML `DynamicResource`/`StaticResource`、生成器常量被框架层间接使用。 | 本批实测 0 条，见 §7。 |
| 测试桩 / 工具脚本引用 | 仅在 `tests` 或 `tools` 内使用。 | 本批实测 0 条，见 §7。 |

> 证据强度说明：标注「弱」的同义对应为语义近似，需对照真实界面复核；标注「值对应」的为 en/zh 值或源码直接对应。

## 4. 五类分布

| 类别 | 条数 |
| --- | --- |
| 已被替代 | 38 |
| 真死 / 历史残留 | 28 |
| 动态拼接 | 0 |
| 间接 / 反射 / 资源字典引用 | 0 |
| 测试桩 / 工具脚本引用 | 0 |
| 合计 | 66 |

## 5. 已被替代（38 条）

| # | 死键 | en / zh | 对应活键（依据） | 建议 |
| --- | --- | --- | --- | --- |
| 1 | `Client Private Key` | Client Private Key / 客户端私钥 | `Private Key`、`Client Key`（安全段私钥字段，弱同义） | 确认后删旧键 |
| 2 | `Color` | Color / 颜色 | `Marker Color`、`Change Color`（书签类型颜色，弱） | 确认后删旧键 |
| 3 | `Configuration File` | Configuration File / 配置文件 | `Configuration File Card`（设置页配置文件卡片，值对应） | 确认后删旧键 |
| 4 | `Connect Dialog Delete Property` | Remove property / 删除属性 | `Delete`（Advanced 删属性按钮） | 确认后删旧键 |
| 5 | `Connect Dialog Driver` | Driver / 驱动 | `Connect Dialog Driver Prefix` + `DriverInfo` 描述符（弱） | 界面复核后处理 |
| 6 | `Connect Dialog New Property` | Add property / 添加属性 | `New`（Advanced 加属性按钮） | 确认后删旧键 |
| 7 | `Connect Dialog Project Group` | Project Data Sources / 项目数据源 | `Connect Dialog Data Source`（列表头，弱） | 界面复核后处理 |
| 8 | `Connection String` | Connection String / 连接串 | `Connect Dialog Jdbc Url`（JDBC URL 字段） | 确认后删旧键 |
| 9 | `Current User` | Current User / 当前用户 | `Username`（用户名字段） | 确认后删旧键 |
| 10 | `Copy Current Line Without Selection` | Copy current line when there is no selection / 无选中时复制当前行 | `Copy Current Line`（编辑器行操作，弱） | 界面复核后处理 |
| 11 | `DataSurf Keymap` | DataSurf Keymap / DataSurf 键位 | `Keymap`、`Mapping Scheme Card`（键位设置页，弱） | 界面复核后处理 |
| 12 | `Driver and Data Source Properties` | Driver and Data Source Properties / 驱动与数据源属性 | `Connections Card`、`Data Sources Card`（弱） | 界面复核后处理 |
| 13 | `Driver Version` | Driver Version / 驱动版本 | `DriverInfo` 描述符、`Connect Dialog Driver Prefix`（弱） | 界面复核后处理 |
| 14 | `Execution` | Execution / 执行 | `Query Card`（SQL 执行页，弱；`Keymap Group Execution` 为键位组名，非同义） | 界面复核后处理 |
| 15 | `Grid and Export` | Grid and Export / 网格与导出 | `Export Card`、`Result Grid Card`（弱） | 界面复核后处理 |
| 16 | `Input Inspections` | Input Inspections / 输入检查 | `Check Errors (Table Names, Columns, Brackets)`、`Check Keyword Spelling (Warnings)`（编辑器检查项，弱） | 界面复核后处理 |
| 17 | `Line Numbers` | Line Numbers / 显示行号 | `Show Line Numbers`（值对应） | 确认后删旧键 |
| 18 | `Local History` | Local history / 本地历史 | `Local History Title`（本地历史窗口标题） | 确认后删旧键 |
| 19 | `Lock Sources` | Lock Sources / 锁定来源 | `Lock Sources Card`（锁定来源卡片，值对应） | 确认后删旧键 |
| 20 | `Locked Prefix` | Locked by / 已被 | `Locked By Prefix`（锁定前缀，值对应） | 确认后删旧键 |
| 21 | `Locked Suffix` | lock: {0} / 锁定：{0} | `Failed Prefix`、`Affected Suffix`（后缀格式串，弱） | 界面复核后处理 |
| 22 | `Material Fallback Win10` | requires Windows 11 build 22000 or later / 需要 Windows 11 22000 及以上版本 | `Material Fallback NonWindows`、`Material Fallback Note`（旧 Win10 回退备注，弱） | 界面复核后处理 |
| 23 | `Navigation` | Navigation / 导航 | `Navigation History`、`Keymap Group Navigation`（弱） | 界面复核后处理 |
| 24 | `Not Provided` | Not Provided / 未提供 | `Connect Dialog Driver Unknown`（驱动未知兜底，弱） | 界面复核后处理 |
| 25 | `Options Browse` | Browse… / 浏览… | `Browse`（浏览按钮，值对应） | 确认后删旧键 |
| 26 | `Paging SQL` | Paging SQL / 分页 SQL | `Paging Sql Window Title`（分页 SQL 窗口标题，值对应） | 确认后删旧键 |
| 27 | `Paging Sql Description` | The SQL actually executed for this page. / 本页实际执行的 SQL | `Paging Sql Window Headline`（弱） | 界面复核后处理 |
| 28 | `Proxy` | Proxy / 代理 | `Proxy Group Title`（代理分组标题，值对应） | 确认后删旧键 |
| 29 | `Proxy Address` | Proxy Address / 代理地址 | `Proxy Host`（代理地址字段，弱） | 界面复核后处理 |
| 30 | `Proxy Password (optional)` | Proxy Password (optional) / 口令（可选） | `Proxy Password`（代理口令字段，弱） | 界面复核后处理 |
| 31 | `Proxy Username (optional)` | Proxy Username (optional) / 用户名（可选） | `Proxy Username`（代理用户名字段，弱） | 界面复核后处理 |
| 32 | `Restore Last Session on Startup` | Restore Last Session on Startup / 启动时提示恢复上次会话 | `Restore Session Check`（值对应） | 确认后删旧键 |
| 33 | `Result Grid` | Result Grid / 结果网格 | `Result Grid Card`（结果网格卡片，值对应） | 确认后删旧键 |
| 34 | `Result Query` | Result Query / 结果查询 | `Result Query Window Title`（结果查询窗口标题，值对应） | 确认后删旧键 |
| 35 | `Result Query Sql Description` | SQL that produced the current result. / 生成当前结果的 SQL | `Result Query Window Headline`（弱） | 界面复核后处理 |
| 36 | `Save Password` | Save password / 保存密码 | `Save Label`、`Connect Dialog Storage *`（保存口令存储项，弱） | 界面复核后处理 |
| 37 | `Shortcuts` | Shortcuts / 快捷键 | `Shortcuts Card`（快捷键卡片，值对应） | 确认后删旧键 |
| 38 | `Timeouts` | Timeouts / 超时 | `Timeouts Card`（超时卡片，值对应） | 确认后删旧键 |

## 6. 真死 / 历史残留（28 条）

下列键在 `.cs` / `.xaml` / `tools` 内均无引号字面量，也未出现在表驱动字典中；当前界面无可识别的同义活键。多为早期抽取后遗留的旧连接/认证/设置标签，或对应功能尚未接线。

| # | 死键 | en / zh | 判定依据 | 建议 |
| --- | --- | --- | --- | --- |
| 1 | `Allow Agent Access` | Allow Agent Access / 允许智能体访问 | 审批窗现用 `Agent Write Request` / `Agent Write Heading` / `Approval Source` / `Reject` / `Approve and Execute`，旧勾选标签未渲染 | 建议删除（待确认） |
| 2 | `Color Scheme` | Color Scheme / 配色 | 旧外观分组；当前主题走 `Theme Dark` / `Theme Light` / `Material *` 系列键，无同名片 | 建议删除（待确认） |
| 3 | `Connect` | Connect / 连接 | 旧窗口标题 / 按钮；当前为 `Connect to Data Source…` 等活键 | 建议删除（待确认） |
| 4 | `Connecting…` | Connecting… / 正在连接… | 旧连接状态文案；测试连接结果现由版本号 / 底层错误文本返回 | 建议删除（待确认） |
| 5 | `Connection Failed` | Connection Failed / 连接失败 | 旧状态文案，未接线到当前失败回显 | 建议删除（待确认） |
| 6 | `Connection Information` | Connection Information / 连接信息 | 旧分组标题，当前无对应分组 | 建议删除（待确认） |
| 7 | `Connection Succeeded` | Connection Succeeded / 连接成功 | 旧状态文案，未接线到当前成功回显 | 建议删除（待确认） |
| 8 | `Connection, Credentials and Network Settings` | Connection, Credentials and Network Settings / 连接、凭据和网络设置 | 旧分组标题，当前无对应分组 | 建议删除（待确认） |
| 9 | `Data Source ID` | Data Source ID / 数据源 ID | 当前数据源无 ID 字段 | 建议删除（待确认） |
| 10 | `Data Source Properties` | Data Source Properties / 数据源属性 | 旧分组标题，当前由 `Connections Card` / `Defaults Card` 等覆盖 | 建议删除（待确认） |
| 11 | `Display` | Display / 显示 | 旧外观分组；当前为 `Display and Checks Card` 等卡片键，无同名片 | 建议删除（待确认） |
| 12 | `Export Diagnostics Check` | Allow exporting the diagnostics bundle / 允许导出诊断信息包 | 旧导出勾选；诊断导出现由 `Export Diagnostics Bundle…` 菜单与 `Diagnostics Card` 覆盖 | 建议删除（待确认） |
| 13 | `Grid Column Change Display Type Disabled Reason` | Display type switching is not wired yet; the submenu entries are pending. / 显示类型切换尚未接入，子菜单条目待落位。 | 未接线子菜单的置灰原因串；`DisplayTypeCatalog` / 列头菜单均未引用该键 | 功能接线后复用，或确认不再需要后删除 |
| 14 | `Jump Host` | Jump Host / 跳板机 | 旧 SSH 跳板字段；当前 SSH 段走 `SSH Configuration` / `Local Port` / `Private Key` 等 | 建议删除（待确认） |
| 15 | `Jump Host Password` | Jump Host Password / 跳板机口令 | 旧跳板口令字段，当前无对应项 | 建议删除（待确认） |
| 16 | `Multi-Factor (Keyboard Interactive)` | Multi-Factor (Keyboard Interactive) / 多因素（键盘交互） | 旧认证方式标签；当前认证方式为 `Connect Dialog Auth Password` / `Kerberos` / `IAM` | 建议删除（待确认） |
| 17 | `One-Time Code` | One-Time Code / 动态验证码（如 6 位数字） | 旧一次性验证码字段，当前无对应项 | 建议删除（待确认） |
| 18 | `Production Environment` | Production Environment / 生产环境 | 旧环境标识字段，当前无对应项 | 建议删除（待确认） |
| 19 | `Read-Only Connection` | Read-Only Connection / 只读连接 | 旧只读标识；当前只读由 `Read Only Suffix` 在数据源名后标注 | 建议删除（待确认） |
| 20 | `Read-Only Session` | Read-Only Session / 只读会话 | 旧只读会话标签，当前无对应项 | 建议删除（待确认） |
| 21 | `Region` | Region / 区域 | 当前设置无区域字段 | 建议删除（待确认） |
| 22 | `Reset Keymap` | Reset keymap / 恢复默认键位 | 旧键位重置；当前重置走 `Reset to Default` / `Reset All Settings`，无专用键位重置键 | 建议删除（待确认） |
| 23 | `Schemas Default Database` | Default Database / 默认数据库 | 旧默认库标签；当前为 `Default Schema` / `Schemas Default Database Suffix` | 建议删除（待确认） |
| 24 | `Schemas Search Tooltip` | Filter schemas by name / 按名称过滤架构 | 旧搜索提示；当前树过滤占位走 `Filter Tree Placeholder` 等 | 建议删除（待确认） |
| 25 | `SSH Jump Host` | SSH Jump Host / SSH 跳板机 | 旧 SSH 跳板标签，与 `Jump Host` 同组遗留 | 建议删除（待确认） |
| 26 | `Test Connection` | Test Connection / 测试连接 | 当前对话框无测试按钮文案键；探针连接结果由版本 / 错误文本返回 | 建议删除（待确认） |
| 27 | `Writable` | Writable / 可写 | 旧可写标识，与 `Read-Only Connection` 对置；当前无对应项 | 建议删除（待确认） |
| 28 | `Writable Session` | Writable Session / 可写会话 | 旧可写会话标签，当前无对应项 | 建议删除（待确认） |

## 7. 其余三类为何为 0

### 7.1 动态拼接：0 条

- 全仓未发现 `Ui.T($"...")` / `.Get($"...")` 形式的插值取串；`T(`/`Get(` 以变量入参的调用点（`Label`、`key`、`action.Title`、`catalog.Title`、`DisplayTypeCatalog.HeaderKey(type)`、`FilterModeCatalog.HeaderKey(mode)`、`SettingLocks.Labels`）其字典值均为静态字面量，已被对账脚本的全字符串扫描覆盖。
- 因此不存在「前缀 + 变量拼出、静态 grep 不到」的死键。

### 7.2 间接 / 反射 / 资源字典引用：0 条

- `.xaml` 内无 `DynamicResource` / `StaticResource` / 资源键引用 resx；`LocalizationService` 运行时按静态字典查表，不做程序集反射取串。
- 表驱动字典（`SettingLocks.Labels`、`DisplayTypeCatalog`、`FilterModeCatalog`、列头菜单定义）引用的键均为活键，未引用本批死键。

### 7.3 测试桩 / 工具脚本引用：0 条

- `tests` 与 `tools` 内无对死键的引号字面量引用。测试目录唯一缺失键是 `No.Such.Key`（`tests/DataSurf.Core.Tests/LocalizationServiceTests.cs:39`），为回退逻辑故意使用的不存在键，不属坏账。

## 8. 差集、空值与硬编码质量核对

| 核对项 | 结果 | 结论 |
| --- | --- | --- |
| en 有 zh 无 | 0 | 无单向差集 |
| zh 有 en 无 | 0 | 无单向差集 |
| 空值 / 空白值（en / zh） | 0 | 无空值条目 |
| resx ↔ g.cs 不同步（双向） | 0 / 0 | 生成物与真源一致 |
| 代码引用但 resx 缺失 | 0 | 无真坏账 |
| 键名规范违例 | 0 | 无空键 / 首尾空格 / 中文键名 / 分隔符 |
| 中文硬编码在 en 侧 | 0 | 66 条 en 值逐条核对均为英文原词，无中文混入 |

> 本批未发现新增质量缺陷；既有回退桩 `No.Such.Key` 为测试故意构造，保留。

## 9. 建议与未覆盖项

1. **删除顺序**：先处理 §5「值对应」且同义明确的活键替代项；「弱」同义项需对照真实界面复核后再定，避免把计划恢复的旧标签误删。
2. **真死项**：§6 全部为「建议删除（待确认）」；其中 `Grid Column Change Display Type Disabled Reason` 属待接线功能的置灰原因，接线时优先复用，不提前删除。
3. **删除动作**：任何清理都须产品确认后另开批次；删键后重跑 `tools/gen-i18n-resources.ps1` 刷新静态字典，并复跑 `tools/audit-i18n-keys.ps1` 确认无「引用缺失 / 生成物不同步」。
4. **未覆盖**：动态拼接键本批以源码调用点排查为准，未做运行时语言切换回读；若后续接入按枚举/类型拼键的新链路，需补一条取串键对账口径。

## 10. 复跑命令

```powershell
pwsh tools/audit-i18n-keys.ps1                 # 只读对账；真坏账退出 1
pwsh tools/audit-i18n-keys.ps1 -Json            # 机读 JSON（含 DeadKeys 清单）
pwsh tools/check-encoding.ps1                   # 编码 / BOM / 行尾门禁
```
