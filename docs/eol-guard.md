# 行尾形态守卫（EOL Guard）

> 落地日期：2026-12-11；基线 `main` @ `29636a3`；脚本：`tools/check-encoding.ps1`。

## 1. 背景

原编码守卫只查 BOM / UTF-8，不查行尾形态。#256 一类问题——`0D 0D 0A` 残缺行尾、文件尾多余空行、csproj 被 git 判为二进制导致整文件行尾翻转——只能靠人事后字节实测发现。本批在守卫脚本内补三类行尾形态检查；CI 的 `Encoding / BOM / UTF-8 gate` 步骤直接复用同一脚本，workflow 无需改动。

## 2. 三类规则

| 类型 | 判定 | 输出 | 处置 |
| --- | --- | --- | --- |
| `CRCRLF` | 扫描全仓 tracked 文本文件，出现 `0D 0D 0A`（一枚多余 CR 拼在 CRLF 前） | 文件 + 字节偏移 | 按 `.gitattributes` 归一化为单一 CRLF 或 LF，清除多余 CR |
| `TRAILING_BLANK_LINES` | 文件尾存在 ≥2 个连续行尾序列（CRLF 计 1，裸 LF / 裸 CR 各计 1） | 文件 + 尾部序列个数 | 删除多余空行，只保留单个结尾换行 |
| `EOL_INDEX_NONE` | 对 `*.csproj` / `*.props` / `*.targets` / `*.slnx` 跑 `git ls-files --eol`，索引判定为 `i/none` | 文件 + 解析出的 index / worktree / attr 三字段 | 重新 `git add` 并按 `.gitattributes` 归一化；必要时 `git add --renormalize <path>` |
| `EOL_ATTR_BINARY` | 同一批工程文件的 git 属性含 `-text`（被判二进制，易整文件翻转） | 文件 + 三字段 | 核对 `.gitattributes` 与文件行尾，避免二进制误判 |

git 不可用或当前目录不是 git 仓库时，工程文件判定整类跳过，并在控制台、JSON 摘要（`GitEolCheckAvailable=false`）与报告清单中打印 skip 原因，不静默通过。

## 3. 反向验证（2026-12-11，工作树 `eol-guard`）

三个场景均为先造缺陷、确认脚本报违规且 exit≠0，再删除缺陷复跑确认 exit 0；临时文件不进提交。

### 3.1 一枚 `0D 0D 0A`

临时 tracked 文件 `docs/.eol-reverse-test.md`，在尾部注入一枚 `0D 0D 0A`：

```
编码校验：2 条违规
  [CRCRLF] docs/.eol-reverse-test.md - 残缺行尾 0D 0D 0A，字节偏移 20
  [TRAILING_BLANK_LINES] docs/.eol-reverse-test.md - 文件尾 3 个连续行尾序列；只应保留单个结尾换行
EXIT=1
```

还原为单个结尾换行后复跑：`编码校验：0 条违规`，`EXIT=0`。

### 3.2 文件尾多两个空行

同一临时文件尾部追加两个 CRLF：

```
编码校验：1 条违规
  [TRAILING_BLANK_LINES] docs/.eol-reverse-test.md - 文件尾 3 个连续行尾序列；只应保留单个结尾换行
EXIT=1
```

还原后复跑：`编码校验：0 条违规`，`EXIT=0`。

### 3.3 索引行尾判定翻转（`i/none`）

临时 tracked `tests/.eol-reverse.csproj`，单行、无结尾换行，`git add` 后：

```
i/none  w/none  attr/text eol=crlf  tests/.eol-reverse.csproj
编码校验：1 条违规
  [EOL_INDEX_NONE] tests/.eol-reverse.csproj - 索引行尾判定为 none；index=i/none worktree=w/none attr=attr/text eol=crlf
EXIT=1
```

删除临时文件后复跑：`编码校验：0 条违规`，`EXIT=0`。

`EOL_ATTR_BINARY` 与 `EOL_INDEX_NONE` 共用同一套 `git ls-files --eol` 三字段解析；仓库根 `.gitattributes` 的 `text eol=crlf` 优先级高于本地 `info/attributes`，本批未能在不改动提交属性的前提下 live 复现 `-text`，该分支按子串匹配 `-text` 判定。

## 4. 现存文件修复清单

基线扫描出 **32** 个文件存在文件尾多余空行，已逐个归一化为单个结尾 CRLF（保留原有 BOM）；未触碰 `src/Providers/*.csproj` 行尾（#256 已归一化）。

- `docs/`（5）：`docs/archive/datagrip-gap-triage.md`、`docs/connect-dialog-parity-implementation.md`、`docs/datagrip-coverage.md`、`docs/datagrip-doc-feature-matrix.md`、`docs/remaining-work.md`
- `src/DataSurf.Abstractions/`（3）：`Metadata.cs`、`ProviderDescriptor.cs`、`TlsFailureHint.cs`
- `src/DataSurf.Core/`（7）：`Config/ConfigPackage.cs`、`Import/DataImporter.cs`、`Localization/Generated/I18nResources.g.cs`、`Settings/UiSettings.cs`、`Tunneling/ProxyTunnel.cs`、`Tunneling/SshTunnel.cs`、`Tunneling/TunneledSession.cs`
- `src/DataSurf.Desktop/`（8）：`Schema/Ddl/ImportWindow.cs`、`Schema/Editor/Panels/ObjectPanel.cs`、`Schema/Editor/Panels/QuickDocPanel.cs`、`Schema/Sync/PlanCompareWindow.cs`、`Shell/Chrome/Icons.cs`、`Shell/Chrome/ThemeManager.cs`、`Shell/Windows/ActionsWindow.cs`、`Shell/Windows/StatusWindow.cs`
- `src/DataSurf/`（1）：`Program.cs`
- `src/Providers/`（3，.cs 工厂类，非 csproj）：`Postgres/PostgresProviderFactory.cs`、`Redis/RedisProviderFactory.cs`、`Sqlite/SqliteProviderFactory.cs`
- `tests/`（4）：`DataSurf.Core.Tests/CopyAsSqlManyTests.cs`、`DataSurf.Core.Tests/TunneledSessionTests.cs`、`DataSurf.Providers.MySql.Tests/MySqlProviderTests.cs`、`DataSurf.Ui.Headless.Tests/CompletionWindowHeadlessTests.cs`
- `tools/`（1）：`gen-gap-plan.ps1`

## 5. 未覆盖项

- 只覆盖仓库内 tracked 文件；不查子模块、untracked 文件、`artifacts/` 与 `logs/` 产物。
- 不判定 LF / CRLF 整体选用是否合规（由 `.gitattributes` 的 `eol=crlf` 约束），只拦截残缺序列、多余空行与二进制误判标记。
- 行尾形态违规不自动修复（`-Fix` 仅处理 BOM），需人工归一化后复跑。
- `EOL_ATTR_BINARY` 分支未做 live 复现（根 `.gitattributes` 优先级覆盖本地 attributes）。

## 6. 相关文档

- 脚本：`tools/check-encoding.ps1`
- 编码口径与用法：`docs/toolchain-encoding.md` §3.2
- #256 csproj 行尾翻根因：`docs/cs1591-csproj-eol.md`
- 其余文档守卫（§6.8 常量基线 / 行号引用漂移）CI 接入：`docs/ci-doc-guards.md`
