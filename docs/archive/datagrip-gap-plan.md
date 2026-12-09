# DataSurf 剩余 203 条缺口排期（94 未实现 + 109 部分）

> **归档于 2026-12-07，替代文档：`docs/datagrip-coverage.md`（台账状态主口径）、`docs/replication-backlog.md`（批次排期台账）。** 本文「203 条」旧口径已与主口径（未实现 230 / 部分 89）冲突，不参与现行开发依据；正文未回改。
>
> **2026-12-09 补**：本文 §2 的 203 行（109 部分 + 94 未实现）已由 B1–B12 批次逐条吸收，其中 C-REFACTOR 17 条与 C-DIAG 20 条为「不做」。这批条目不再产生欠账，现状以 `docs/remaining-work.md` 为准；另注：台账称这些批次共回填 97 条，与本文分批合计 69 条对不上，差额待对账。

口径：每条最终只允许两种状态——`已实现`（带入口 file:line、可运行自检/测试、台账条目）或 `不做`（带具体理由，不允许「边界」一词了事）。本文件是阶段计划，状态列随批次合入逐条回填；覆盖率分母固定 539（数据库核心域）。

## 1. 批次与波次

| 批次 | 条数 | 未实现 | 部分 | owner | 波次 | 验收证据 |
| --- | ---: | ---: | ---: | --- | ---: | --- |
| B1 变更集与还原闭环 | 3 | 0 | 3 | W1-PENDING | 1 | 三库带 pending 的 Submit/Revert 实测（行数前后差）+ Restore 到新页签；表数据页接 grid4 四事件 |
| B2 结果网格残量 | 22 | 6 | 16 | W5-GRID | 1 | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| B3 字母书签 50+1 | 51 | 0 | 51 | W2-LETTERS | 1 | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| B4 查找用法视图残量 | 17 | 17 | 0 | W3-USAGE | 1 | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| B5 结构编辑器与 DDL 长尾 | 26 | 10 | 16 | W4-SCHEMA | 1 | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| B6 数据源长尾 | 17 | 12 | 5 | W6-DSRC | 2 | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| B7 控制台残量 | 8 | 2 | 6 | W7-CONSOLE | 2 | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| B8 工具窗激活 | 13 | 8 | 5 | W8-TOOLWIN | 2 | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| B9 方法层次 | 2 | 0 | 2 | W9-HIER | 2 | 例程依赖树双向（被调用/调用）+ BaseOnThisMethod 过滤 |
| B10 内省级别与配色分享 | 4 | 0 | 4 | W10-TAGS | 2 | 三库 level 切换后取数范围/列数断言；跨连接读取配色并影响树渲染 |
| B11 本地历史 | 1 | 0 | 1 | W11-HIST | 2 | SQL 编辑历史持久化 + 按时间回滚到编辑器内容 |
| B12 诊断跳转 | 2 | 2 | 0 | W12-ERR | 3 | 基于 SqlDiagnosticOverlay 的诊断集，下一处/上一处错误真的移动光标到错误行并高亮 |
| C-REFACTOR 重构与语言服务 | 17 | 17 | 0 | 收官审计 | 3 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| C-DIAG 调试器与诊断器 | 20 | 20 | 0 | 收官审计 | 3 | 不做：见第 4 节逐条理由 |

波次 1 与波次 2 各 5 个并发位滚动；worker 一过验收立即派下一批，合批即重算覆盖率。每批走短分支 + PR（base main，rebase 后 CI 三必需检查 pass 才合）。

## 2. 逐条清单

| # | action id | 模块 | 现状 | 批次 | owner | 目标证据 |
| ---: | --- | --- | --- | --- | --- | --- |
| 1 | DatabaseView.Tools.RevertChanges | 数据库结构浏览 | 部分 | B1 变更集与还原闭环 | W1-PENDING | 三库带 pending 的 Submit/Revert 实测（行数前后差）+ Restore 到新页签；表数据页接 grid4 四事件 |
| 2 | DatabaseView.Tools.SubmitChanges | 数据库结构浏览 | 部分 | B1 变更集与还原闭环 | W1-PENDING | 三库带 pending 的 Submit/Revert 实测（行数前后差）+ Restore 到新页签；表数据页接 grid4 四事件 |
| 3 | DataSource.History.Restore.Missing | 数据库结构浏览 | 部分 | B1 变更集与还原闭环 | W1-PENDING | 三库带 pending 的 Submit/Revert 实测（行数前后差）+ Restore 到新页签；表数据页接 grid4 四事件 |
| 4 | Console.TableResult.ChangeCellEditorLanguage | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 5 | Console.TableResult.Copy.Csv.Settings.ForExport | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 6 | Console.TableResult.CustomizeGridFloatingToolbar | 结果网格 | 未实现 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 7 | Console.TableResult.DeleteRows | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 8 | Console.TableResult.DisableGridFloatingToolbar | 结果网格 | 未实现 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 9 | Console.TableResult.EditFilterCriteria | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 10 | Console.TableResult.EditMaximized.MoveToBottom | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 11 | Console.TableResult.EditMaximized.MoveToRight | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 12 | Console.TableResult.EditMaximized.ToggleSqlExpressionMode | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 13 | Console.TableResult.EditOrdering | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 14 | Console.TableResult.EditValueMaximized | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 15 | Console.TableResult.MoveGridFloatingPaging.EditorToolbar | 结果网格 | 未实现 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 16 | Console.TableResult.MoveGridFloatingPaging.GridCenter | 结果网格 | 未实现 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 17 | Console.TableResult.MoveGridFloatingPaging.GridLeft | 结果网格 | 未实现 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 18 | Console.TableResult.MoveGridFloatingPaging.GridRight | 结果网格 | 未实现 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 19 | Console.TableResult.NavigateAction | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 20 | Console.TableResult.SetNull.Fallback | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 21 | Console.TableResult.ShowDumpDialogAction | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 22 | Console.TableResult.Submit | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 23 | Console.TableResult.SwitchTo.TableView | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 24 | Console.TableResult.ToggleFilterComponent | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 25 | Console.TableResult.ToggleFilters | 结果网格 | 部分 | B2 结果网格残量 | W5-GRID | Grid5SelfCheck：悬浮条三向位移、过滤行/排序、Submit 三库真提交、Dump 对话框 |
| 26 | EditBookmark | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 27 | GotoBookmark0 | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 28 | GotoBookmarkC | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 29 | GotoBookmarkD | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 30 | GotoBookmarkE | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 31 | GotoBookmarkF | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 32 | GotoBookmarkG | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 33 | GotoBookmarkH | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 34 | GotoBookmarkI | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 35 | GotoBookmarkJ | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 36 | GotoBookmarkK | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 37 | GotoBookmarkL | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 38 | GotoBookmarkM | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 39 | GotoBookmarkN | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 40 | GotoBookmarkO | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 41 | GotoBookmarkP | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 42 | GotoBookmarkQ | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 43 | GotoBookmarkR | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 44 | GotoBookmarkS | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 45 | GotoBookmarkT | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 46 | GotoBookmarkU | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 47 | GotoBookmarkV | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 48 | GotoBookmarkW | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 49 | GotoBookmarkX | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 50 | GotoBookmarkY | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 51 | GotoBookmarkZ | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 52 | ToggleBookmark0 | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 53 | ToggleBookmarkC | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 54 | ToggleBookmarkD | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 55 | ToggleBookmarkE | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 56 | ToggleBookmarkF | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 57 | ToggleBookmarkG | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 58 | ToggleBookmarkH | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 59 | ToggleBookmarkI | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 60 | ToggleBookmarkJ | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 61 | ToggleBookmarkK | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 62 | ToggleBookmarkL | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 63 | ToggleBookmarkM | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 64 | ToggleBookmarkN | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 65 | ToggleBookmarkO | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 66 | ToggleBookmarkP | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 67 | ToggleBookmarkQ | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 68 | ToggleBookmarkR | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 69 | ToggleBookmarkS | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 70 | ToggleBookmarkT | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 71 | ToggleBookmarkU | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 72 | ToggleBookmarkV | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 73 | ToggleBookmarkW | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 74 | ToggleBookmarkX | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 75 | ToggleBookmarkY | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 76 | ToggleBookmarkZ | 搜索与导航 | 部分 | B3 字母书签 50+1 | W2-LETTERS | App.SelfChecks.Bookmarks：26 个字母逐字母 Toggle->Goto 回跳断言（光标行列/文件一致），DS_UI_BOOKMARK=1 |
| 77 | UsageFiltering.Comments | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 78 | UsageFiltering.GeneratedCode | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 79 | UsageFiltering.Imports | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 80 | UsageFiltering.ReadAccess | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 81 | UsageFiltering.WriteAccess | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 82 | UsageGrouping.Directory | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 83 | UsageGrouping.DirectoryStructure | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 84 | UsageGrouping.FileStructure | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 85 | UsageGrouping.FlattenModules | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 86 | UsageGrouping.Module | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 87 | UsageGrouping.Scope | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 88 | UsageGrouping.ShortFilePath | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 89 | UsageGrouping.UsageType | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 90 | UsageView.Exclude | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 91 | UsageView.Include | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 92 | UsageView.Remove | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 93 | UsageView.ShowRecentFindUsages | 搜索与导航 | 未实现 | B4 查找用法视图残量 | W3-USAGE | UsageSelfCheck：过滤注释/生成代码/读写、分组四型、Include/Exclude/Remove、Recent 列表 |
| 94 | DatabaseView.Alterations.TruncateTableAction | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 95 | DatabaseView.DataSourceFromModel | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 96 | DatabaseView.Ddl.AlterObject | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 97 | DatabaseView.DeactivateAction | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 98 | DatabaseView.Filter | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 99 | DatabaseView.ForgetSchemaAction | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 100 | DatabaseView.FullTextSearch | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 101 | DatabaseView.ImportDataSources | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 102 | DatabaseView.LayoutSqlDataSource | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 103 | DatabaseView.OpenDataSourcesXml | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 104 | DatabaseView.OpenSqlDialects | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 105 | DatabaseView.OpenSqlResolutionScopes | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 106 | DatabaseView.ScrollFromEditor | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 107 | DatabaseView.ShowDiff.Configured | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 108 | DatabaseView.ShowNewImport | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 109 | DatabaseView.SqlGenerator | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 110 | Jdbc.OpenEditor.Data | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 111 | Jdbc.OpenEditor.DDL | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 112 | sql.ChangeDialect | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 113 | Sql.EditParameter | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 114 | sql.ExtractFunctionAction | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 115 | sql.ExtractNamedQueryAction | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 116 | sql.IntroduceAliasAction | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 117 | sql.SelectInDatabaseView | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 118 | table.structure.editor.revert | 数据库结构浏览 | 未实现 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 119 | table.structure.editor.update | 数据库结构浏览 | 部分 | B5 结构编辑器与 DDL 长尾 | W4-SCHEMA | TableEditor Revert/Update 三库回滚后结构一致；Extract 三方言原文；DDL 预览/差异三库真出 |
| 120 | DatabaseView.AddDataSourceFromPath | 数据库结构浏览 | 部分 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 121 | DatabaseView.AddDataSourceFromThat | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 122 | DatabaseView.AddDataSourceFromUrl | 数据库结构浏览 | 部分 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 123 | DatabaseView.AddDataSourceHere | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 124 | DatabaseView.AddDriver | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 125 | DatabaseView.AddSrcToFiles | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 126 | DatabaseView.ClearSrcStorage | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 127 | DatabaseView.DataSourceCutAction | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 128 | DatabaseView.DataSourcePasteAction | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 129 | DatabaseView.EmptyState.CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 130 | DatabaseView.EmptyState.CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 131 | DatabaseView.EmptyState.CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 132 | DatabaseView.EmptyState.CreateMySqlDemoDataSource | 数据库结构浏览 | 部分 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 133 | DatabaseView.EmptyState.CreatePostgresDemoDataSource | 数据库结构浏览 | 部分 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 134 | DatabaseView.ImportFromSql | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 135 | DatabaseView.ImportNew | 数据库结构浏览 | 未实现 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 136 | DatabaseView.LinkedDataSource.CreateDataSource | 数据库结构浏览 | 部分 | B6 数据源长尾 | W6-DSRC | 向导 AddFromPath/Url/That 落 ConnectionStore.reload；ImportFromSql 出运行库条目；Demo 两条一键打开后 reload 可见 |
| 137 | Console.File.Duplicate | 控制台与 SQL 执行 | 部分 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 138 | Console.Jdbc.Execute.Selection | 控制台与 SQL 执行 | 部分 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 139 | Console.Jdbc.ExplainAnalyse | 控制台与 SQL 执行 | 部分 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 140 | Console.Jdbc.ExplainPlan.Raw | 控制台与 SQL 执行 | 部分 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 141 | Console.Jdbc.RoleAndWarehouseChooser | 控制台与 SQL 执行 | 未实现 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 142 | Console.SplitLine | 控制台与 SQL 执行 | 部分 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 143 | Jdbc.OpenConsole.Any | 控制台与 SQL 执行 | 未实现 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 144 | CodeCompletion | 平台通用编辑器动作 | 部分 | B7 控制台残量 | W7-CONSOLE | SplitLine/Execute.Selection/Explain(Plan,Raw,Analyse) 三库真跑；CodeCompletion 列名/表名/关键字三类候选 |
| 145 | ActivateAIAssistantToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 146 | ActivateCommitToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 147 | ActivateDebugToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 148 | ActivateHierarchyToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 149 | ActivateNuGetToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 150 | ActivateProblemsViewToolWindow | 搜索与导航 | 部分 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 151 | ActivateProjectToolWindow | 搜索与导航 | 部分 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 152 | ActivateRunToolWindow | 搜索与导航 | 部分 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 153 | ActivateServicesToolWindow | 搜索与导航 | 部分 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 154 | ActivateStructureToolWindow | 搜索与导航 | 部分 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 155 | ActivateTerminalToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 156 | ActivateUnitTestsToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 157 | ActivateVersionControlToolWindow | 搜索与导航 | 未实现 | B8 工具窗激活 | W8-TOOLWIN | 对已有面板的激活逐条断言可见性；无面板者转不做并写明 |
| 158 | MethodHierarchy | 搜索与导航 | 部分 | B9 方法层次 | W9-HIER | 例程依赖树双向（被调用/调用）+ BaseOnThisMethod 过滤 |
| 159 | MethodHierarchy.BaseOnThisMethod | 搜索与导航 | 部分 | B9 方法层次 | W9-HIER | 例程依赖树双向（被调用/调用）+ BaseOnThisMethod 过滤 |
| 160 | DatabaseView.SetAutoIntrospectionLevelAction | 数据库结构浏览 | 部分 | B10 内省级别与配色分享 | W10-TAGS | 三库 level 切换后取数范围/列数断言；跨连接读取配色并影响树渲染 |
| 161 | DatabaseView.SetColor.Settings | 数据库结构浏览 | 部分 | B10 内省级别与配色分享 | W10-TAGS | 三库 level 切换后取数范围/列数断言；跨连接读取配色并影响树渲染 |
| 162 | DatabaseView.SetColor.Share | 数据库结构浏览 | 部分 | B10 内省级别与配色分享 | W10-TAGS | 三库 level 切换后取数范围/列数断言；跨连接读取配色并影响树渲染 |
| 163 | DatabaseView.SetInheritedIntrospectionLevelAction | 数据库结构浏览 | 部分 | B10 内省级别与配色分享 | W10-TAGS | 三库 level 切换后取数范围/列数断言；跨连接读取配色并影响树渲染 |
| 164 | LocalHistory.ShowHistory | 版本控制与本地历史 | 部分 | B11 本地历史 | W11-HIST | SQL 编辑历史持久化 + 按时间回滚到编辑器内容 |
| 165 | GotoNextError | 搜索与导航 | 未实现 | B12 诊断跳转 | W12-ERR | 基于 SqlDiagnosticOverlay 的诊断集，下一处/上一处错误真的移动光标到错误行并高亮 |
| 166 | GotoPreviousError | 搜索与导航 | 未实现 | B12 诊断跳转 | W12-ERR | 基于 SqlDiagnosticOverlay 的诊断集，下一处/上一处错误真的移动光标到错误行并高亮 |
| 167 | AssociateWithFileType | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 168 | BackendBeControlsDSLShowCase | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 169 | ConvertSchemaAction | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 170 | ExtractInterface | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 171 | ExtractSuperclass | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 172 | ForwardPortAction | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 173 | ForwardPortAndNavigateInBrowser | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 174 | GotoSuperMethod | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 175 | IntroduceParameter | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 176 | IntroduceParameterObject | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 177 | MemberPushDown | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 178 | MembersPullUp | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 179 | NavigateInBrowser | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 180 | OverrideFileTypeAction | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 181 | OverrideMethods | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 182 | ReverteOverrideFileTypeAction | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 183 | ScopeView.EditScopes | 搜索与导航 | 未实现 | C-REFACTOR 重构与语言服务 | 收官审计 | 不做：依赖 JB Java/语言注入重构引擎，SQL 无重写链模型；理由见第 4 节 |
| 184 | Console.Jdbc.Debug | 控制台与 SQL 执行 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：见第 4 节逐条理由 |
| 185 | Console.Toggle.Notebook.Mode | 控制台与 SQL 执行 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：见第 4 节逐条理由 |
| 186 | Console.Transaction.Debug.LogTxState | 控制台与 SQL 执行 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：见第 4 节逐条理由 |
| 187 | DatabaseView.DebugRemoteProcess | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 188 | DatabaseView.DebugRoutine | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 189 | DatabaseView.Diagnostic.Node | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 190 | DatabaseView.Diagnostic.Recorder | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 191 | DatabaseView.Diagnostic.TweakTheTree | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 192 | DatabaseView.Diagnostics.DiagnosticRefresh | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 193 | DatabaseView.Diagnostics.DropDetailsLevel | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 194 | DatabaseView.Diagnostics.DumpJdbcColumnMetadata | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 195 | DatabaseView.Diagnostics.DumpModel | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 196 | DatabaseView.Diagnostics.JdbcLog | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 197 | DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 198 | DatabaseView.Dump.Native | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 199 | DatabaseView.DumpToConfiguredSqlDataSource | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 200 | DatabaseView.DumpToSqlDataSource | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 201 | DatabaseView.EditExternalDataAction | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 202 | DatabaseView.Restore.Native | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |
| 203 | DatabaseView.ShowScriptDiagnosticTool | 数据库结构浏览 | 未实现 | C-DIAG 调试器与诊断器 | 收官审计 | 不做：IDE 内部诊断通道/JVM 远程调试，非数据库工具行为；理由见第 4 节 |

合计 203 条。

## 3. 已知缺口闭环顺序（部分类优先）

1. `DatabaseView.Tools.SubmitChanges` / `RevertChanges`：三库造 pending 行（改一列 + 插一行），断言提交后库内值变化、撤销后库内值不变且网格回滚。
2. `DataSource.History.Restore.Missing`：历史条目指向已删数据源时，还原走新页签并重建连接，断言新页签标题与可用性。
3. `Schema/TableDocument` 数据页签接 grid4 四事件（Dump/AddColumn/ImportCsv/ColumnOptions）：三个入口在表数据页可见且执行后行数/列数变化。

## 4. C 类（转不做）逐条理由

以下条目在 DataGrip 中属于 IDE 平台能力（JVM 调试器、诊断 dump、语言重构引擎、端口转发、云厂商插件），与数据库工具行为无对应，且本项目为 NativeAOT 桌面端、无 JVM/插件容器：

- `Console.Jdbc.Debug`（C-DIAG 调试器与诊断器）—— 查询执行走 JVM 调试器（断点/单步），DataSurf 无 JVM 宿主进程，执行链路是 SqlClient/Npgsql 直连。
- `Console.Toggle.Notebook.Mode`（C-DIAG 调试器与诊断器）—— Notebook 单元格运行时（Kotlin/Scala 内核），本项目控制台是纯 SQL 控制台，引入需整块 Notebook 运行时。
- `Console.Transaction.Debug.LogTxState`（C-DIAG 调试器与诊断器）—— 事务调试日志依附 JVM 调试会话的事务拦截器，无调试会话则无该输出源。
- `DatabaseView.DebugRemoteProcess`（C-DIAG 调试器与诊断器）—— 远程 JVM 进程调试（attach 到应用），DataGrip 借此调试数据库内 Java 例程；本项目无 JVM 例程宿主。
- `DatabaseView.DebugRoutine`（C-DIAG 调试器与诊断器）—— 同上：对 PL/Java、PL/Kotlin 例程下断点，需 JVM 调试器与例程运行宿主。
- `DatabaseView.Diagnostic.Node`（C-DIAG 调试器与诊断器）—— IDE 内部诊断节点（把元数据问题挂到 IDEA 诊断树），本项目无 IDE 诊断子系统。
- `DatabaseView.Diagnostic.Recorder`（C-DIAG 调试器与诊断器）—— 诊断录制器：录制 JDBC 调用序列给 JetBrains 报缺陷，属厂商支持通道。
- `DatabaseView.Diagnostic.TweakTheTree`（C-DIAG 调试器与诊断器）—— 诊断用树构造开关，面向 IDE 内部调试。
- `DatabaseView.Diagnostics.DiagnosticRefresh`（C-DIAG 调试器与诊断器）—— 诊断面板刷新，依附上述诊断子系统。
- `DatabaseView.Diagnostics.DropDetailsLevel`（C-DIAG 调试器与诊断器）—— 诊断面板降低明细级别，依附诊断子系统。
- `DatabaseView.Diagnostics.DumpJdbcColumnMetadata`（C-DIAG 调试器与诊断器）—— 把 JDBC 列元数据 dump 成文本给支持团队，属排障通道；本项目等价信息在 DDL 页签与结构快照里。
- `DatabaseView.Diagnostics.DumpModel`（C-DIAG 调试器与诊断器）—— dump 内省模型，属排障通道。
- `DatabaseView.Diagnostics.JdbcLog`（C-DIAG 调试器与诊断器）—— 打开 JDBC 驱动日志开关（IDEA 日志文件），本项目日志走自有 logging 配置。
- `DatabaseView.Diagnostics.PrepareIntrospectionDiagnostic`（C-DIAG 调试器与诊断器）—— 生成内省诊断包（zip 上报），属厂商支持通道。
- `DatabaseView.Dump.Native`（C-DIAG 调试器与诊断器）—— 把数据源配置 dump 成 IDEA XML 片段到剪贴板；本项目配置是 JSON（settings.json），粘贴 XML 无消费方。
- `DatabaseView.DumpToConfiguredSqlDataSource`（C-DIAG 调试器与诊断器）—— 同上，指定已配置数据源的变体。
- `DatabaseView.DumpToSqlDataSource`（C-DIAG 调试器与诊断器）—— 把对象 dump 到另一个已配置数据源（跨库搬运向导），目标端需同为 IDEA 数据源模型；本项目跨库搬运走 Dump 对话框 + 目标连接执行。
- `DatabaseView.EditExternalDataAction`（C-DIAG 调试器与诊断器）—— 编辑外部数据文件（Excel/CSV 作为可写数据源），需外部表格引擎与写回语义。
- `DatabaseView.Restore.Native`（C-DIAG 调试器与诊断器）—— 从 IDEA XML 片段还原数据源，同上无 XML 消费方。
- `DatabaseView.ShowScriptDiagnosticTool`（C-DIAG 调试器与诊断器）—— Groovy 脚本诊断工具窗，DataSurf 无 Groovy 脚本层。
- `AssociateWithFileType`（C-REFACTOR 重构与语言服务）—— 把文件关联到 IDE 文件类型，纯 IDE 平台行为。
- `BackendBeControlsDSLShowCase`（C-REFACTOR 重构与语言服务）—— JetBrains 内部 DSL 演示样例动作。
- `ConvertSchemaAction`（C-REFACTOR 重构与语言服务）—— 跨方言 schema 转换（类型/约束/序列映射表），需完整方言映射矩阵，超出这 539 条语义。
- `ExtractInterface`（C-REFACTOR 重构与语言服务）—— Java 类抽接口重构，SQL 无接口/实现关系。
- `ExtractSuperclass`（C-REFACTOR 重构与语言服务）—— Java 抽父类重构，SQL 无继承。
- `ForwardPortAction`（C-REFACTOR 重构与语言服务）—— SSH 端口转发管理（IDEA 端口转发插件）；本项目 SSH 隧道已在连接配置里，独立端口转发面板无对应物。
- `ForwardPortAndNavigateInBrowser`（C-REFACTOR 重构与语言服务）—— 端口转发后打开内嵌浏览器，同上且无内嵌浏览器。
- `GotoSuperMethod`（C-REFACTOR 重构与语言服务）—— 跳到父类方法实现，SQL 无重写链（已在 MethodHierarchy 用依赖树近似，不重复计）。
- `IntroduceParameter`（C-REFACTOR 重构与语言服务）—— Java 方法抽参数重构。
- `IntroduceParameterObject`（C-REFACTOR 重构与语言服务）—— Java 参数对象重构。
- `MemberPushDown`（C-REFACTOR 重构与语言服务）—— 类成员下推重构。
- `MembersPullUp`（C-REFACTOR 重构与语言服务）—— 类成员上拉重构。
- `NavigateInBrowser`（C-REFACTOR 重构与语言服务）—— 用 IDE 内嵌浏览器打开 URL；DataSurf 用系统默认浏览器（OpenWebUrlAction 已实现）。
- `OverrideFileTypeAction`（C-REFACTOR 重构与语言服务）—— 按文件名覆盖文件类型，同上。
- `OverrideMethods`（C-REFACTOR 重构与语言服务）—— 实现/重写方法生成。
- `ReverteOverrideFileTypeAction`（C-REFACTOR 重构与语言服务）—— 撤销文件类型覆盖，同上。
- `ScopeView.EditScopes`（C-REFACTOR 重构与语言服务）—— IDEA 搜索作用域编辑器（自定义文件范围）；本项目作用域是「当前数据源/Schema」，已在 UsageGrouping.Scope 覆盖。

若后续要求把 C 类也做成自有实现（如自带 SQL 重构、内建诊断面板），需要单独立项，不占用这 539 条分母。
