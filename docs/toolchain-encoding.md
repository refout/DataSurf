# 工具链编码口径根治（BOM / 行尾 / UTF-8）

> 范围：仓库文本文件的编码、BOM、行尾与二进制判定口径，以及 CI 守卫。本文不涉及任何产品逻辑；本轮对存量文件的改动仅限首行 BOM 字节。

## 1. 背景与反复出现的问题

长期在工具链侧反复踩到同一类编码问题：

- **Windows PowerShell 5.1 解析中文 `.ps1` 报 ParserError**：无 BOM 的 UTF-8 脚本含非 ASCII 时，5.1 按系统 ANSI 代码页解码，中文注释/字符串乱码并解析失败；pwsh 7 与 CI 用 pwsh 运行时不暴露这个问题，掩盖了存量风险。
- **`Out-File -Encoding utf8NoBOM` 在 5.1 不支持**：5.1 写无 BOM UTF-8 需用 `[System.IO.File]::WriteAllText(path, text, [System.Text.UTF8Encoding]::new($false))`。
- **提交标题混入 UTF-8 BOM**：历史提交消息首行曾带前导 `EF BB BF`。
- **跨平台行尾 / 二进制判定缺失**：仓库无 `.gitattributes`，git 未做文本行尾归一化，也未显式标记二进制资源。

## 2. 根因诊断（证据）

### 2.1 缺少 `.gitattributes`：行尾与二进制口径无人定义

仓库根目录没有 `.gitattributes`（`git ls-files` 无该文件）。后果：

- 文本文件未声明 `text`/`eol`，Windows 检出 CRLF、Linux 检出 LF，行尾可能跨平台漂移；
- PNG/ICO/ICNS/ZIP/DB 等二进制未显式标 `-binary`，存在被当作文本做行尾转换、逐行 diff 的风险。

### 2.2 `.editorconfig` 只约束编辑器，不约束 git 入库字节

`.editorconfig:15-21` 在 `[*]` 下设 `charset=utf-8`、`end_of_line=crlf`，但：

- editorconfig 只影响 IDE 与 `dotnet format`，**不决定 git 入库字节**，也不做二进制判定；
- 没有为 `*.ps1` 单独定义 BOM 策略：`charset=utf-8` 未区分「带 BOM / 无 BOM」，而 5.1 解析含中文 ps1 恰恰需要 BOM。

### 2.3 构建链不设编码口径

`Directory.Build.props:1-34` 只配置语言版本、Nullable、警告等级与 AOT 分析，没有任何文件编码 / 保存口径，构建过程不拦截编码问题。

### 2.4 存量脚本的现场

`tools/` 与 `brand/` 下共 22 个含非 ASCII 的 ps1 缺少 BOM（清单见 `artifacts/toolchain-encoding/violations.md`），在 5.1 直接执行会 ParserError。

### 2.5 CI 原本不检查编码

`.github/workflows/aot-gate.yml` 原先没有任何编码 / BOM / UTF-8 检查步骤；现有注释、规模扫描在 `quality-gate-nonblocking` 作业（非阻断），编码问题在 CI 不被拦截。

### 2.6 历史提交消息 BOM 复核

按 commit 对象原始字节复核（不经过 `Out-File` 等会自行加 BOM 的工具）：

- `c33d316`：提交消息起始三字节 `EF BB BF`，**带 BOM**；
- `667b66f`：消息起始三字节 `66 65 61`（`feat`），**无 BOM**。

> 口述材料把 `667b66f` 一并记为带 BOM，字节复核与该说法有出入，以上述原始字节为准。

## 3. 根治手段

### 3.1 `.gitattributes`：行尾与二进制口径

新增 `.gitattributes`：

- 文本默认 `text=auto eol=crlf`，与 `.editorconfig` 的 `end_of_line=crlf` 对齐；
- 受管文本扩展名（`*.cs *.ps1 *.md *.json *.yml *.yaml *.xml *.props *.targets *.csproj *.slnx *.resx *.axaml *.xaml *.sql *.txt *.csv *.config`）显式声明 `text eol=crlf`；
- 二进制扩展名（`*.png *.ico *.icns *.jpg *.jpeg *.gif *.zip *.xlsx *.db *.dll *.exe *.pdf *.woff *.woff2 *.ttf *.otf`）标记 `binary`，不做行尾归一化、不按文本 diff。

> 本文件只定口径，不强制重写存量；现有源码已全部为 CRLF、无混合行尾，后续修改在提交时自然收敛。

### 3.2 编码校验脚本 `tools/check-encoding.ps1`

脚本只做机械判定，不判断业务内容。纳入校验的文本扩展名与 `.gitattributes` 文本口径一致；排除 `artifacts/`、`logs/` 证据与运行产物，二进制扩展名跳过。

违规类型：

| 类型 | 判定 | 处置 |
| --- | --- | --- |
| `NON_UTF8` | 文本无法按 UTF-8 严格解码 | 不自动转换；需人工确认源编码后另存 |
| `BOM_UNEXPECTED` | 非 ps1 文本首行带 UTF-8 BOM | 去除前导 `EF BB BF` |
| `PS1_MISSING_BOM` | ps1 含非 ASCII 但无 BOM（5.1 ParserError 风险） | 保存为带 BOM 的 UTF-8 |
| `PS1_BOM_UNEXPECTED` | 纯 ASCII 的 ps1 却带 BOM | 去除 BOM |
| `CRCRLF` | 残缺行尾 `0D 0D 0A` | 归一化为单一 CRLF 或 LF，清除多余 CR |
| `TRAILING_BLANK_LINES` | 文件尾 ≥2 个连续行尾序列 | 删除多余空行，只留单个结尾换行 |
| `EOL_INDEX_NONE` | 工程文件（csproj/props/targets/slnx）索引行尾判定为 `i/none` | 重新 `git add` / `git add --renormalize` 归一化 |
| `EOL_ATTR_BINARY` | 工程文件 git 属性含 `-text`（被判二进制） | 核对 `.gitattributes` 与行尾，避免整文件翻转 |

用法：

```powershell
pwsh tools/check-encoding.ps1            # 只读扫描，违规退出 1
pwsh tools/check-encoding.ps1 -Json       # 机读 JSON
pwsh tools/check-encoding.ps1 -Fix       # 就地修复后复扫，退出码按复扫结果
pwsh tools/check-encoding.ps1 -ReportPath artifacts/toolchain-encoding/violations.md
```

退出码：存在违规返回 `1`，否则 `0`。脚本跨平台兼容（不调用 Windows 专属 API），Linux runner 的 pwsh 可直接运行。

### 3.3 CI 阻断位挂载

编码校验挂在 `aot-gate.yml` 的 `build-and-test` 作业，置于 Build 之前：

```yaml
- name: Encoding / BOM / UTF-8 gate
  run: pwsh tools/check-encoding.ps1
```

**挂载为阻断位的理由**：编码 / BOM / UTF-8 是可机械判定的硬门槛，不需要人工裁量；本 PR 已把存量违规清零，新增违规在 CI 直接阻断，避免白跑构建。这与注释、规模等需人工判断的非阻断扫描分开。

## 4. 现存违规清单（修复前基线）

修复前全仓纳入门禁范围共 **31 条**违规，已落盘 `artifacts/toolchain-encoding/violations.md`：

| 类型 | 数量 | 说明 |
| --- | --- | --- |
| `BOM_UNEXPECTED` | 9 | 4 个 csproj + 5 个 PlanSamples `.txt` 首行多余 BOM |
| `PS1_MISSING_BOM` | 22 | `tools/` 20 个 + `brand/` 2 个含中文 ps1 缺 BOM |
| `NON_UTF8` | 0 | 纳入门禁的文本文件均可按 UTF-8 解码 |
| `PS1_BOM_UNEXPECTED` | 0 | 无纯 ASCII ps1 误带 BOM |

修复后复扫：**0 违规**，脚本退出 `0`。

### 4.1 本轮受影响文件（仅首行 BOM 字节，无内容 / 行尾改动）

`BOM_UNEXPECTED` 去 BOM（9）：

- `src/DataSurf.Abstractions/DataSurf.Abstractions.csproj`
- `src/Providers/DataSurf.Providers.Postgres/DataSurf.Providers.Postgres.csproj`
- `src/Providers/DataSurf.Providers.Sqlite/DataSurf.Providers.Sqlite.csproj`
- `tests/DataSurf.Sql.Structure.Tests/DataSurf.Sql.Structure.Tests.csproj`
- `tests/DataSurf.Core.Tests/Console/PlanSamples/mysql-json.txt`
- `tests/DataSurf.Core.Tests/Console/PlanSamples/mysql-traditional.txt`
- `tests/DataSurf.Core.Tests/Console/PlanSamples/mysql-tree.txt`
- `tests/DataSurf.Core.Tests/Console/PlanSamples/pg-json.txt`
- `tests/DataSurf.Core.Tests/Console/PlanSamples/pg-text.txt`

`PS1_MISSING_BOM` 补 BOM（22）：

- `tools/audit-code-quality.ps1`
- `tools/capture_window.ps1`
- `tools/check-release-no-selfchecks.ps1`
- `tools/gen-evidence-rows.ps1`
- `tools/gen-gap-plan.ps1`
- `tools/gen-i18n-resources.ps1`
- `tools/gen-replication-backlog.ps1`
- `tools/i18n-menus-rewrite.ps1`
- `tools/i18n-scope-scan.ps1`
- `tools/pack-windows.ps1`
- `tools/run-ui-memory.ps1`
- `tools/run-ui-smoke.ps1`
- `tools/scan-comment-banned.ps1`
- `tools/scan-comment-changelog.ps1`
- `tools/scan-cs1591.ps1`
- `tools/scan-empty-catch.ps1`
- `tools/scan-size-limits.ps1`
- `tools/scan-ui-hardcoded-zh.ps1`
- `tools/set-ledger-status.ps1`
- `tools/verify-comment-only-diff.ps1`
- `brand/build-icon.ps1`
- `brand/datasurf-icon-set/build-icon.ps1`

新增文件：`.gitattributes`、`tools/check-encoding.ps1`、`artifacts/toolchain-encoding/violations.md`。

## 5. 后续防复发机制

- **CI 阻断**：新增或回退的 BOM / 非 UTF-8 / 缺 BOM 中文 ps1 在 `build-and-test` 第一步即失败，合不进 main。
- **本地修复**：遇到违规先跑 `pwsh tools/check-encoding.ps1 -Fix`；`NON_UTF8` 必须人工确认源编码，脚本不自动转。
- **编辑器口径**：含中文的 ps1 保存为「带 BOM 的 UTF-8」；其余源码 / 配置 / 文档保存为「无 BOM 的 UTF-8」。
- **提交消息 BOM**：提交信息不要从带 BOM 的文件 / 编辑器缓冲带入；若 CI 报消息 BOM，重写提交标题。
- **排除范围**：`artifacts/`、`logs/` 为证据与运行产物，历史 BOM 不纳入门禁追改；若将来把其中受管文本纳入门禁，需先在脚本白名单显式放开。
