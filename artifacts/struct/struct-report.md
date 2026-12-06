# STRUCT-TOOLS 结构工具批次报告（wt/struct-tools）

基线：最新 `origin/main`（rebase 后）。范围：完整 DDL、对象依赖、Schema 比较与同步、迁移脚本、ER 图、对象搜索与批量操作、视觉规则。

## 一、七项功能逐条结论

| # | 功能 | 结论 | 实现位置 | 证据 |
|---|------|------|----------|------|
| 1 | 完整 DDL | 已实现 | `Core/Schema/Ddl/ObjectDdlExporter.cs`；表走 `TableDdlGenerator` 元数据还原，视图/例程/触发器/类型/索引/序列走服务器原文目录 | 四库 `ddl_table=1 ddl_view=1 ddl_copy=1`；表 DDL 改副本名在目标库执行后回查存在 |
| 2 | 对象依赖 | 已实现 | `Core/Schema/Dependency/DepGraph.cs`、`DependencyGraphService.cs`；PG `pg_depend`、SQLServer `sys.sql_expression_dependencies`、MySQL `information_schema` + 视图/例程正文解析、SQLite 解析 `sqlite_master.sql` | 四库 `deps_nodes / deps_edges` 见下表；弹窗列「引用者 / 被引用」 |
| 3 | Schema 比较与同步 | 已实现 | `Core/Schema/Sync/SchemaSyncPlan.cs`（ADD/ALTER/DROP 分节、执行排序）；比较窗复用 `SchemaCompareWindow` | 四库 `sync_drop_zero=1 sync_add_zero=1`：DROP 回基线后 diff=0，ADD 补齐后 diff=0 |
| 4 | 迁移脚本 | 已实现 | `Core/Schema/Migration/MigrationScriptFile.cs`；文件头库名/时间/摘要，事务包裹，方言事务边界 | 四库 `migration=1`；落盘 `artifacts/struct/migration-<provider>.sql` |
| 5 | ER 图 | 已实现 | 复用 `Core/Diagram/ErLayout`；`Schema/DiagramWindow.cs` 加 100/150/200% 缩放与高 DPI 离屏 PNG 导出 | 四库 `er_tables / er_edges`；三档缩放 PNG 见截图清单 |
| 6 | 对象搜索与批量操作 | 计划层已实现，批量面板未挂主菜单 | 搜索复用 `Core/Schema/DefinitionSearch.cs`；`Core/Schema/Batch/BatchOperations.cs` 批量重命名 / 改 schema / 导出 DDL | 四库 `batch_export=3`、`batch_rename=roundtrip=ok`；改 schema 口径按方言回读 |
| 7 | 视觉规则 | 已遵循 | 复用 `Palette`/`UiSettings`；按钮 28px 高、间距 4/8/12/16/24、浅深双主题、100/150/200% | 暗色 + 浅色截图各一套 |

## 二、四库真跑结果（自检节拍 `DS_UI_STRUCT=1`）

| 指标 | PostgreSQL | MySQL | SQLServer | SQLite |
|------|-----------|-------|-----------|--------|
| 表 DDL 导出 | 1（107 字符） | 1（113） | 1（111） | 1（91） |
| 视图 DDL 导出 | 1（93） | 1（195） | 1（76） | 1（64） |
| DDL 副本执行回查 | 通过 | 通过 | 通过 | 通过 |
| 依赖节点 / 边 | 2 / 1 | 3 / 2 | 2 / 1 | 3 / 2 |
| DROP 同步后 diff | add=0 alter=0 drop=0 | 0/0/0 | 0/0/0 | 0/0/0 |
| ADD 补齐后 diff | 0/0/0 | 0/0/0 | 0/0/0 | 0/0/0 |
| 迁移脚本落盘 | postgres.sql ADD 1 | mysql.sql ADD 1 | sqlserver.sql ADD 1 | sqlite.sql ADD 1 |
| ER 节点（表）/ 边 | 6 / 1 | 7 / 1 | 7 / 1 | 5 / 1 |
| 批量导出 DDL 语句 | 3 | 3 | 3 | 3 |
| 批量重命名往返 | ok | ok | ok | ok |
| 批量改 schema | 支持 | 不支持（方言限制） | 支持 | 不支持（方言限制） |

日志：`artifacts/struct/{pg,mysql,mssql,sqlite}-struct.stdout.log`（stderr 均 0 字节）；浅色 PG：`pg-light.stdout.log`。

## 三、测试与门禁

- `dotnet test`：**631 通过 / 0 失败**（Architecture 7、Sql.Structure 44、MySql 11、SqlServer 10、Core 378、Contract 30、Ui 151）。
- `dotnet build` 0 警告 0 错误；`dotnet format whitespace/style --verify-no-changes` 退出 0。
- AOT 禁用模式（`DisplayMemberBinding`/`Activator.CreateInstance`/`GetConstructors`/`Type.GetType`/`new Binding(`）在本批新增/修改代码零命中；单文件均 ≤1000 行（最大 `StructToolsSelfCheck.cs` 502 行）。
- 边界：未改 `Grid/**`、`Connections/**`、`Shell/SettingsWindow*`、`Shell/Console*`。

## 四、点击路径（7 条）

1. **完整 DDL**：结构树选表/视图 → 右键菜单「DDL」→ DDL 预览窗展示 CREATE 全文；窗内「复制 / 另存为… / 在控制台打开」。
2. **对象依赖**：结构树选表 → 右键「依赖与引用」→ 弹窗分「引用者 / 被引用」列出对象类型与限定名；目录不覆盖时给如实说明。
3. **Schema 比较与同步**：菜单「数据库 → 比较结构…」→ 左右两侧各选一条连接 → 点「比较」→ 差异列表（仅左 / 仅右 / 不同）+ 下方迁移脚本（左 → 右，只展示不执行）。
4. **迁移脚本**：比较窗「导出迁移脚本…」选择落盘位置；脚本文件头含源库、目标库、方言、生成时间、ADD/ALTER/DROP 摘要，正文按方言事务包裹。
5. **ER 图**：结构树选 schema → 右键「ER 图」→ 画布按表 + 外键布局；工具栏 100% / 150% / 200% 缩放，ScrollViewer 平移；离屏导出 PNG。
6. **对象搜索**：菜单「搜索 → 全局对象搜索」→ 搜索框输入名 / 类型 / DDL 关键词 → 结果列表双击定位。
7. **批量操作**：搜索 / 结构树勾选对象 → 批量动作（重命名、改 schema、导出 DDL）由批量计划生成语句；Core 计划层按方言校验，不支持的方言返回说明而非假 SQL。

## 五、截图清单（`artifacts/ui-struct/`，共 16 张）

暗色（四库自检，末次 SQLite/PG 口径）：

| 场景 | 文件 |
|------|------|
| DDL 预览（表元数据还原） | `ddl-table.png` |
| 依赖与引用弹窗 | `deps-graph.png` |
| 结构对比自比（无差异） | `compare-plan.png` |
| 迁移脚本（事务 + 文件头） | `migration-file.png` |
| 批量搜索框 | `batch-search.png` |
| ER 图 100% | `er-zoom-100.png` |
| ER 图 150% | `er-zoom-150.png` |
| ER 图 200% | `er-zoom-200.png` |

浅色（PG，`DS_THEME=light`）：

| 场景 | 文件 |
|------|------|
| DDL 预览 | `ddl-table-light.png` |
| 依赖弹窗 | `deps-graph-light.png` |
| 结构对比 | `compare-plan-light.png` |
| 迁移脚本 | `migration-file-light.png` |
| 批量搜索框 | `batch-search-light.png` |
| ER 图 100% | `er-zoom-100-light.png` |
| ER 图 150% | `er-zoom-150-light.png` |
| ER 图 200% | `er-zoom-200-light.png` |

## 六、遗留与未达标项

- **批量勾选面板未挂主菜单**：批量重命名 / 改 schema / 导出 DDL 的语句生成在 Core 计划层并经自检往返验证；界面勾选列表复用既有对象搜索窗，尚未独立成批量操作面板，后续批次补 UI 装配。
- **例程 / 序列 / 类型 / 触发器 DDL**：走服务器原文目录；目录不覆盖的方言如实留空。本批探针只建了表 + 视图，函数 / 序列 / 类型 / 触发器的「生成 → 执行 → 回查」未在四库逐一建对象验证。
- **跨库比较**：比较侧按同 provider 快照对齐；跨方言比较只出差异清单，不生成跨方言可执行脚本（沿用既有口径）。
- **批量改 schema**：MySQL、SQLite 方言不支持跨 schema 移动对象（Core 返回 unsupported 说明）；PG / SQLServer 生成语句，自检未落库执行 schema 迁移，避免移动探针对象。
- **ER 图裁剪**：离屏位图按模型边界渲染，超宽布局在 100% 档右侧节点可见性受限；平移 / 缩放交互在主窗口内可用。
- **依赖正文解析**：MySQL / SQLite 的视图、例程正文引用为词法匹配，只认已知名单内的词，不做完整 SQL 解析。
