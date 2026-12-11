# MySql / SqlServer csproj 行尾归一化与 CS1591 门禁补充收口

## 1. 问题

`docs/cs1591-pass5.md` §4 记录：`DataSurf.Providers.MySql.csproj` 与 `DataSurf.Providers.SqlServer.csproj` 被 git 判为 `-text`（`git ls-files --eol` 显示 `i/-text w/-text`），导致在这两个文件里插入任何一行都会产生整文件 44 增 / 44 删的噪声 diff，因此第五批只补了源码注释、把门禁加固留到本批。

## 2. 根因（字节实测）

用 `git cat-file blob HEAD:<path>` 取索引字节后逐字节扫描，两个文件同形：

- 索引里存的是 **CRLF**（`crlf=22`、`lfOnly=0`），而同目录其余 csproj 索引里存的是 **LF**（如 `Postgres.csproj`：`crlf=0 lfOnly=24`）。`.gitattributes` 已声明 `*.csproj text eol=crlf`，正常提交会把索引归一为 LF；这两个文件是历史上绕过归一化入库的。
- 另有一处 **CRCRLF** 残缺行尾：偏移 102 处为 `0D 0D 0A`（`  </PropertyGroup>` 行末多一枚 CR），文件尾还带两行空行。这类混合行尾会让 git 的二进制判定直接落到 `-text`，从此不再做归一化。

结论：不是编辑器问题，是这两个文件的入库形态与仓库口径不一致，其中还夹着一枚真实缺陷（多余 CR）。

## 3. 处理

1. 按 CRLF、单一文件尾空行的规范重写两个 csproj，并在 `PropertyGroup` 内补门禁两行：

```xml
<GenerateDocumentationFile>true</GenerateDocumentationFile>
<WarningsAsErrors>CS1591</WarningsAsErrors>
```

2. `git add --renormalize <两个 csproj>`：索引归一为 LF，检出仍按 `eol=crlf` 落 CRLF。

处理后 `git ls-files --eol` 变为 `i/lf w/crlf attr/text eol=crlf`，与同目录其余 csproj 完全一致，后续在该文件里改内容不再产生整文件翻转。

改动统计：2 文件、44 增 / 44 删——这是归一化的一次性整文件重写，属于预期；此后该文件的行级 diff 恢复正常。

## 4. 验证

| 项 | 结果 |
| --- | --- |
| `DataSurf.Providers.MySql` 单独构建（Release） | 0 警告、0 错误 |
| `DataSurf.Providers.SqlServer` 单独构建（Release） | 0 警告、0 错误 |
| 反向验证（MySql 临时加 `TempUndocumentedProbe.cs`） | 报 `error CS1591` 两条（类型 `TempUndocumentedProbe`、成员 `TempUndocumentedProbe.Value()`），2 个错误，构建失败 |
| 删除临时文件后复建 | 0 警告、0 错误 |
| 全仓 Release 构建 | 0 错误 |
| `dotnet test -c Release` | 0 失败 / 1402 通过 / 0 跳过 |
| `dotnet format --verify-no-changes` | 退出 0 |
| `pwsh tools/check-encoding.ps1` | 退出 0，0 条违规 |

## 5. 未覆盖项

- 归一化只做了这两个 csproj。仓库内其它文件是否还存在同类「索引存 CRLF + 被判定为 binary」的历史形态，未做全仓扫描；`tools/check-encoding.ps1` 只查 BOM 与 UTF-8，不查行尾形态。
- 若要防复发，可在编码守卫里加一条「`.csproj` 索引行尾必须为 LF」的检查；本批未加，避免同时改工具与产物。
- **2026-12-11 收口**：编码守卫已补行尾形态检查（CRCRLF 残缺序列、文件尾多余空行、工程文件 `git ls-files --eol` 索引 none / attr `-text` 判定），见 `docs/eol-guard.md`；上述「未做全仓 csproj 索引行尾扫描」的遗留，已由 `EOL_INDEX_NONE` / `EOL_ATTR_BINARY` 检查覆盖。
