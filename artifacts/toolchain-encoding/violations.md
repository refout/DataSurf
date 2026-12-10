# 编码校验违规清单（check-encoding.ps1）

总计 31 条。

| 文件 | 类型 | 说明 | 修复命令 |
| --- | --- | --- | --- |
| brand/build-icon.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| brand/datasurf-icon-set/build-icon.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| src/DataSurf.Abstractions/DataSurf.Abstractions.csproj | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| src/Providers/DataSurf.Providers.Postgres/DataSurf.Providers.Postgres.csproj | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| src/Providers/DataSurf.Providers.Sqlite/DataSurf.Providers.Sqlite.csproj | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| tests/DataSurf.Core.Tests/Console/PlanSamples/mysql-json.txt | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| tests/DataSurf.Core.Tests/Console/PlanSamples/mysql-traditional.txt | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| tests/DataSurf.Core.Tests/Console/PlanSamples/mysql-tree.txt | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| tests/DataSurf.Core.Tests/Console/PlanSamples/pg-json.txt | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| tests/DataSurf.Core.Tests/Console/PlanSamples/pg-text.txt | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| tests/DataSurf.Sql.Structure.Tests/DataSurf.Sql.Structure.Tests.csproj | BOM_UNEXPECTED | 文本文件首行带 UTF-8 BOM；源码/配置不应带 BOM，请去除前导 EF BB BF。 | 运行 pwsh tools/check-encoding.ps1 -Fix 去除文本文件多余 BOM。 |
| tools/audit-code-quality.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/capture_window.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/check-release-no-selfchecks.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/gen-evidence-rows.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/gen-gap-plan.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/gen-i18n-resources.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/gen-replication-backlog.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/i18n-menus-rewrite.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/i18n-scope-scan.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/pack-windows.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/run-ui-memory.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/run-ui-smoke.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/scan-comment-banned.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/scan-comment-changelog.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/scan-cs1591.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/scan-empty-catch.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/scan-size-limits.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/scan-ui-hardcoded-zh.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/set-ledger-status.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
| tools/verify-comment-only-diff.ps1 | PS1_MISSING_BOM | 含非 ASCII 的 ps1 缺少 BOM；Windows PowerShell 5.1 解析会 ParserError，请保存为带 BOM 的 UTF-8。 | 运行 pwsh tools/check-encoding.ps1 -Fix 给含非 ASCII 的 ps1 补 BOM。 |
