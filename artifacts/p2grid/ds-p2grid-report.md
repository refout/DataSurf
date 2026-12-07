# DataSurf 结果网格第二批（P2Grid）回报

工作树：`C:\Users\xizxi\AppData\Local\Temp\ds-wt-p2grid`，分支 `wt/p2grid`，基线 `a50765a`，未推远端、未合并主线。

## 一、门控结果

- build：`0 个错误`（0 警告），`BUILD_EXIT=0`
- test：失败 0，通过 332（基线 324 + 新增 8）。Contract 27 / Core 204 / MySql 11 / SqlServer 10 / Sql.Structure 40 / Ui 40（Ui 原 32 → 40）
- format：`FORMAT_EXIT=0`
- 新增测试文件：`tests/DataSurf.Ui.Tests/GridP2Tests.cs`（8 用例：CSV 转义/分隔符/表头/NULL/空引号、标记存取清空、快照、越界 null）

## 二、commit（4 个，逐路径 add，未用 `git add -A`）

| hash | 说明 |
|---|---|
| `961ba42` | feat(grid): CSV 导出设置面板，分隔符/引号/表头/编码/换行/NULL 落 UiSettings |
| `82883d2` | feat(grid): 列语言/编码标记存取清空，克隆列快照与删除，固定到此列 |
| `22f6a95` | feat(grid): 结果查询回送控制台（不执行），补齐本地筛选/DEFAULT/取消固定/分页状态入口 |
| `8767c15` | test(grid): DS_UI_GRIDP2 自检分支与 CSV 转义/克隆列/列标记 Ui.Tests 用例 |

## 三、已实现表

路径前缀 `src\DataSurf.Desktop\Grid\`。自检 runner：`GridP2SelfCheck.cs`，flag 前缀 `GRIDP2`。

| action id | 入口 file:line | 本体 file:line | 自检 flag | PG | MySQL | MSSQL |
|---|---|---|---|---|---|---|
| Copy.Csv.Settings | ResultGridView.Interaction.cs:326 | CsvExportOptionsWindow.cs；ResultGridView.CsvOptions.cs:10,25；CsvExportOptions.cs | csvComma / csvSemicolon / csvTab / csvPersist | 1/1/1/1 | 1/1/1/1 | 1/1/1/1 |
| Csv.SetFirstRowIsHeader | ResultGridView.Interaction.cs:337 | CsvExportOptions.cs（IncludeHeader）；CsvOptions.cs 持久化 | csvHeader | 1 | 1 | 1 |
| ChangeColumnLanguage | ResultGridView.Interaction.cs:516 | ResultGridView.ColumnMarkers.cs:17 | language | 1 | 1 | 1 |
| ChangeCellEditorFileEncoding | ResultGridView.Interaction.cs:531 | ResultGridView.ColumnMarkers.cs:32 | encoding | 1 | 1 | 1 |
| CloneColumn | ResultGridView.Interaction.cs:509 | ResultGridView.CloneColumns.cs:17；CloneColumnModel.cs | clone | 1 | 1 | 1 |
| DeleteColumns（仅克隆列） | ResultGridView.Interaction.cs:512 | ResultGridView.CloneColumns.cs:38 | cloneRemove | 1 | 1 | 1 |
| ColumnsList.PinUpToHere | GridColumnsWindow.cs:99-100 | ResultGridView.Columns.cs:235 | pin | 1 | 1 | 1 |
| UnpinColumns | ResultGridView.Interaction.cs:580 | ResultGridView.Columns.cs:388 | pin | 1 | 1 | 1 |
| ColumnLocalFilterToggle | ResultGridView.Interaction.cs:412 | 既有 Filter partial（FiltersEnabled） | filterToggle | 1 | 1 | 1 |
| SetDefault.Fallback | ResultGridView.Interaction.cs:487 | DefaultCellValue.Instance（既有） | setDefault | 1 | 0 | 0 |
| ShowPaginationAction | ResultGridView.Interaction.cs:604 | ResultGridView.Paging.cs:123 | pageStatus | 1 | 1 | 1 |
| CopyQueryToConsole | ResultGridView.Interaction.cs:457 | ResultGridView.QuerySource.cs:37 | queryToConsole | 1 | 1 | 1 |
| ShowQueryForResultSet.Copy | ResultGridView.Interaction.cs:454 | ResultGridView.QuerySource.cs:56 | queryToConsole（同源） | 1 | 1 | 1 |
| Header.ChangeColumnLanguage | ResultGridView.Rendering.cs（表头后缀 + 编码 tooltip） | 复用 ColumnMarkers.cs:17 | language | 1 | 1 | 1 |

实测结果集：PG `select * from demo_customer`（rows=24 cols=5）；MySQL/MSSQL `select 1 as id, 'alpha' as name`（rows=1 cols=2，两库未 seed demo_customer）。

`setDefault=0` 说明：MySQL/MSSQL 为单行便携结果集、无主键，DML 预览不生成 DEFAULT 子句；PG 有主键表 flag=1。非代码缺陷。

## 四、部分清单（复用既有本体/入口，未独立造面板）

| action id | 现状与理由 |
|---|---|
| ToggleFilterComponent | 复用既有筛选行可见性开关（FilterRowVisible），未独立面板 |
| SwitchTo.TableView | 复用既有 ResetView（重置视图），无独立"切回表格"入口 |
| NavigateAction | 复用双击外键导航 CellActivated，未加独立菜单入口 |
| SetNull.Fallback | 复用既有"设为 NULL"本体（SetCurrentCellValue(null)），未单列入口 |
| ShowDumpDialogAction | 复用既有 ExportRequested 导出链路，无独立 dump 对话框 |
| ShowDumpDialogGrid | 同上 |
| ChangeCellEditorLanguage | 跟随列语言标记，不切换解析/语法高亮（本轮明确不要求高亮） |
| EditValueMaximized | 只读大单元格窗 CellTextWindow 既有；可编辑最大化编辑器未实现 |
| Copy.Csv.Settings.ForExport | 网格剪贴板 CSV 走选项构建器（Export.cs:360 CsvText → CsvOptions）；文件导出仍走 Core ResultWriter，Shell 侧链路受文件互斥限制未改 |

## 五、不做清单（Grid 内无对应面板/模型，grep 0 命中）

| action id | 理由 |
|---|---|
| AddColumn | 无表达式/计算列模型；CloneColumn 仅快照副本，不支持公式 |
| Copy.Csv.Settings.ForImport | 导入路径不在结果网格 |
| DeleteRows | 需提交型 DML 删除链路；既有仅 DELETE 语句预览，未接执行 |
| EditCellAsSqlExpression | 无 SQL 表达式编辑模式 |
| ToggleSqlExpressionMode / SetSqlExpression.NOW | 同上 |
| SkipComputedColumns / SkipGeneratedColumns | ColumnInfo 仅有 IsPrimaryKey/IsIdentity，无计算/生成列标记 |
| OpenLocalFileAction / OpenWebUrlAction / LoadFile | 无文件/URL 打开器接线 |
| GoToAggregatorsScriptsDirectory / GoToExtractorsScriptsDirectory | 无聚合/抽取脚本目录概念 |
| CustomizeGridFloatingToolbar / DisableGridFloatingToolbar | 无浮动工具条模型 |
| MoveGridFloatingPaging.EditorToolbar / GridCenter / GridLeft / GridRight | 无浮动分页条 |
| EditMaximized.ArrayGrid.ToggleHideDeleted / MoveToBottom / MoveToRight / Record.ToggleLayout | 无可编辑最大化数组网格 |
| HideEditMaximized | 无可编辑最大化窗 |

## 六、CSV 三种配置实测原文

### 干净 ASCII 样例（MySQL/MSSQL，`select 1 as id, 'alpha' as name`）

- 逗号分隔、含表头、CRLF：
  ```
  id,name\r\n1,alpha\r\n
  ```
- 分号分隔（runner 该变体关表头）：
  ```
  1;alpha\r\n
  ```
- 制表符分隔：
  ```
  1\talpha\r\n
  ```

### PG 逗号样例（`demo_customer` 24 行，首行）

```
id,name,email,tier,created_at\r\n1,<名称>,demo1@example.test,basic,2026-12-04 06:59:16\r\n2,...
```

注：中文名称在 GBK 重定向日志中显示为乱码，内部 CSV 为 UTF-8，不影响分隔符/表头/转义断言。

### 引号与换行转义（Ui.Tests 覆盖，RFC 4180）

输入 → 输出（引号翻倍；含分隔符/引号/CR/LF 才加引号）：

- 字段含逗号：`a,b` → `"a,b"`
- 字段含引号：`he said "hi"` → `"he said ""hi"""`
- 字段含换行：`line1\r\nline2` → `"line1\r\nline2"`

完整断言串：

```
col\r\n"a,b"\r\n"he said ""hi""""\r\n"line1\r\nline2"\r\n
```

NULL 占位：null 字段按 CsvNullText 替换；空串占位时字段留空。空引号字符（`""`）时字段原样输出、不加引号。

## 七、三库回读行与截图

runner 输出前缀 `GRIDP2`。关键回读：

- PG：`GRIDP2_RESULT rows=24 cols=5`；`GRIDP2_CLONE=id 副本<=id`；`GRIDP2_QUERY=select * from demo_customer`；`GRIDP2 csvComma=1 csvSemicolon=1 csvTab=1 csvHeader=1 csvPersist=1 clone=1 cloneRemove=1 language=1 encoding=1 pin=1 filterToggle=1 pageStatus=1 setDefault=1 queryToConsole=1`
- MySQL：`rows=1 cols=2`；`GRIDP2_QUERY=select 1 as id, 'alpha' as name`；flag 仅 `setDefault=0`，其余 1
- MSSQL：同 MySQL，`setDefault=0`，其余 1

截图（均 1440×900，目录 `C:\Users\xizxi\AppData\Local\Temp\ds-p2-shots\`）：

| 文件 | 尺寸 |
|---|---|
| pg-gridp2.png | 112.3 KB |
| pg-final.png | 114.0 KB |
| mysql-gridp2.png | 48.7 KB |
| mysql-final.png | 50.6 KB |
| mssql-gridp2.png | 51.2 KB |
| mssql-final.png | 53.3 KB |

日志：`pg-out.txt` / `mysql-out.txt` / `mssql-out.txt`；`*-err.txt` 均为 0 字节。

## 八、边界声明

- 改动范围：`Grid/` 下 `ResultGridView*.cs` 与新建 partial、`App.SelfChecks.Schema.cs` 末尾分支、`tests/DataSurf.Ui.Tests/` 新文件；唯一授权例外是 `src/DataSurf.Core/Settings/UiSettings.cs` 增量加 6 个 csv* 属性与 Load/Save 键（任务要求落既有 UiSettings，单写者，未新开存储）。
- 未触碰 `Schema/`、`Shell/`（除自检分支）、`Connections/`、`docs/`。
