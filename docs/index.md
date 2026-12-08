# DataSurf ↔ DataGrip 2026.3 文档复刻核查索引

本目录以 JetBrains 官方 2026.3 文档为取证渠道，建立「文档功能点 ↔ 本地实现」矩阵，做静态复刻核查，并沉淀差异台账与裁决规则。

## 交付物

| 文件 | 作用 | 状态 |
| --- | --- | --- |
| `datagrip-doc-feature-matrix.md` | 5 列功能矩阵：功能点 / 文档 URL / 文档原文要点 / 我们的状态 / action id 或代码位置 | 11 节全部覆盖（首轮 1–2 节 + 第二轮 3–11 节 + 第三轮补面），共 254 数据行 |
| `datagrip-doc-deltas.md` | 逐条「文档说法 / 我们现状 / 差异 / 处置」，三类差异：语义错（必须改）/ 缺功能（进 backlog）/ 纯文档口径（不改） | D1–D18（首轮 D1–D10 + 第二轮 D11–D17 + 第三轮 D18） |
| `datagrip-ledger-gaps.md` | 文档有、539 条 action 台账未登记的遗漏条目：官方名称 / 文档章节 / 是否需要 / 建议登记形态 | 第三轮 39 条（文档驱动补登） |
| `ui-parity-plan.md` | 复刻对标总规则；§10 为文档 ↔ 实拍冲突裁决规则 | §10 首轮增补 |
| `datagrip-window-checklist.md` | 第三阶段「必须开窗核对」清单，交 GUI 串行队列 | W1–W25（首轮 W1–W15 + 第二轮 W16–W25） |
| `../artifacts/datagrip-docs/` | 官方文档关键段落原文归档（英文原词） | 共 16 篇（首轮 5 篇 + 第二轮 9 篇 + 第三轮 2 篇） |

## 状态口径

- 矩阵状态四值：`已实现` / `部分` / `未做` / `不在范围`；另有 `N/A（用户决定不做）` 只用于矩阵末「用户决定不做」一节，表示用户已拍板不做，不是未实现。
- `已实现` 必须给代码位置（文件或类型名）；`部分` 写清缺哪一半（入口 / 参数 / 回显 / 持久化）。
- 与 `datagrip-coverage.md` 的 539 条 action 对齐：可映射的填 action id 并标「台账已收口」；映射不上的条目分两处登记：矩阵末「台账遗漏（首轮）」表 + `datagrip-ledger-gaps.md`（第二轮文档驱动清单）。

## 覆盖顺序

1. Data editor and viewer
2. Run queries
3. Database Explorer
4. User interface
5. Connection to a database
6. Database objects
7. Export and import
8. Schema comparison and migration
9. Database diagrams
10. Modify source code
11. User files

## 取证约束

- 仅 `jetbrains.com/help/datagrip`、`jetbrains.com.cn/help/datagrip`；优先 `/2026.3/` 版本化 URL。
- 从 `getting-started.html` 目录页逐层进入，不猜 URL；抓不到记「目录有条目、页面取不到 + 抓取日期」。
- 死链：`user-interface.html` 与 `/2026.3/user-interface.html` 均取不到；目录实测条目为 `guided-tour-around-the-user-interface.html`。

## 覆盖统计（第三轮收口）

- 主题覆盖：11 / 11（Data editor and viewer、Run queries、Database Explorer、User interface、Connection to a database、Database objects、Export and import、Schema comparison and migration、Database diagrams、Modify source code、User files）。
- 矩阵数据行：254 行（首轮 76 行；第二轮新增 134 行；第三轮新增 44 行）。第三轮各主题新增行数：Data editor and viewer 17、Run queries 4、Database Explorer 6、User interface 3、Connection 1、Database objects 3、Export and import 2、Schema comparison 2、Diagrams 2、Modify source code 2、User files 2。各节当前行数：1 节 67、2 节 30、3 节 32、4 节 29、5 节 12、6 节 13、7 节 9、8 节 16、9 节 18、10 节 13、11 节 15。
- 台账遗漏：39 条（`datagrip-ledger-gaps.md`；需要 16、部分需要 15、暂不需要 6、不在范围 2）。
- 差异台账：D1–D18（第三轮新增 D18，结果工具窗快捷键口径错位，待裁决）。
- 开窗清单：W1–W25（第二轮新增 W16–W25）。
- 原文归档：16 篇（第三轮 2 篇：`tables-view-data.md`、`rows.md`）。第二轮 9 篇：`database-explorer.md`、`guided-tour-around-the-user-interface.md`、`connecting-to-a-database.md`、`database-objects.md`、`exporting-and-importing-data.md`、`schema-comparison-and-migration.md`、`creating-diagrams.md`、`modifying-source-code-of-database-objects.md`、`working-with-user-files.md`。其中 `database-objects.html`、`exporting-and-importing-data.html` 为目录聚合页，无独立正文功能点，已在归档与矩阵中标注。

## 首轮范围与门禁

- 基线：worktree `C:\ds-wt-docmatrix`，分支 `docs/datagrip-feature-matrix`，基线 commit `e6c590a`。
- 本轮只改 md；发现代码级半截实现只记录、不动 `src/**`。
- 不开窗、不跑 `DS_UI_*`、不截图、不杀 `DataSurf.exe`。

## 第二轮范围与门禁

- 基线：worktree `C:\ds-wt-docmatrix2`，分支 `docs/datagrip-feature-matrix-r2`，基于 `origin/main`（`eb35d04`）。
- 本轮只改 md 与 `artifacts/datagrip-docs/` 归档；判定依据只来自 `src/` 真实代码，找不到证据记「未做 / 无对应实现」，不猜。
- 不开窗、不跑 `dotnet build` / `dotnet test`；docs-only PR 不等 CI。

## 第三轮范围与门禁

- 基线：worktree `C:\ds-wt-docmatrix3`，分支 `docs/datagrip-matrix-r3`，基于最新 `origin/main`。
- 本轮只改 md 与 `artifacts/datagrip-docs/` 归档；矩阵补面至 254 行，另产 `datagrip-ledger-gaps.md` 台账遗漏清单。
- 不跑 `dotnet build` / `dotnet test`（docs-only）；表格列数一致、单元格竖线转义、行尾 CRLF。
