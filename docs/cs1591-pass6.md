# CS1591 收口第六批（DataSurf.Desktop）

## 1. 结论

本批为最后一个缺口工程 `DataSurf.Desktop` 补公共 API 中文 XML 注释，并把该工程 csproj 升级为 CS1591 编译阻断。不改代码逻辑、方法签名与成员可见性；XAML、样式常量与色值未动。

- 基线：开工前 `origin/main` `252fc9a5`（#255 第五批收口合入后）；本分支在 `2acfa3d` 上 `git merge --no-ff origin/main` 合入。
- 计数口径：以构建日志 CS1591 行数为准；同一成员在编译期与文档文件生成期各出现一行，日志行数约为成员数两倍，与 `docs/cs1591-gate.md`、`tools/scan-cs1591.ps1` 一致。
- 探测实测：CS1591 去重成员 **11 个**，与 #250 早期探测口径「44 行 / 22 成员」不一致，以本批实测为准。同次构建还暴露既有注释缺陷：**CS1574（cref 无法解析）9 处**、**CS1573（缺 param 标记）2 处**，开门禁后同样会成错误，本批一并以纯注释方式修复。

## 2. 计数与加固状态

| 工程 | 收口前（日志行 / 成员） | 注释后单独构建 | csproj 门禁 |
| --- | --- | --- | --- |
| `DataSurf.Desktop` | #250 口径 44 / 22；实测 11 CS1591 成员 + 9 CS1574 + 2 CS1573 | 0 警告 0 错误 | 已加固 |

## 3. 收口的 CS1591 成员（11 个）

### `App.Startup.cs`（3 个）
- 类型 `App`：桌面应用入口，加载 XAML 与样式注册，框架初始化完成后创建主窗口并挂全局崩溃兜底。
- `App.Initialize()`：override，`<inheritdoc />`。
- `App.OnFrameworkInitializationCompleted()`：override，`<inheritdoc />`。

### `Grid/Editing/CellFileLoader.cs`（2 个）
- `MaxBlobBytes`：二进制列上限 8 MB。
- `IsTextColumn(ColumnInfo?)`：按类型名判断是否按文本解码，补 `<param>` 与 `<returns>`。

### `Grid/Export/CsvImportOptions.cs`（2 个）
- `Default`：默认导入选项（逗号分隔、双引号、UTF-8、含表头、空 NULL 占位）。
- `GetEncoding()`：按编码名解析文本编码，补 `<returns>`。

### `Grid/Actions/GridCsvImporter.cs`（1 个）
- `ImportAsync(IDbSession, string?, string, IReadOnlyList<ColumnInfo>, string, CsvImportOptions, CancellationToken)`：解析 CSV 并映射到目标列，参数化 INSERT 写入目标表；补 `<summary>`、7 个 `<param>` 与 `<returns>`。

### `Shell/Documents/ScriptDirectoryNavigator.cs`（3 个）
- `ScriptScriptKind.Aggregator`：聚合器脚本（按维度汇总、分组统计）。
- `ScriptScriptKind.Extractor`：提取器脚本（拆列、抽取、逆透视）。
- `ScriptScriptKind.General`：通用脚本（其余连接级与表节点动作）。

## 4. 既有注释缺陷修复（CS1574 9 处、CS1573 2 处）

### CS1574：cref 无法解析（改为纯文本，不指向不存在的成员）

| 文件 | 原 cref | 处理 |
| --- | --- | --- |
| `Connections/Dialog/ConnectDialog.Form.cs` | `ConnectDialog.Schemas` | 改为纯文本「对应分部文件」 |
| `Editors/Gutter/CompactFoldingMargin.cs` | `Control.Bounds` | 改为纯文本「命中范围」 |
| `Grid/Export/CsvExportOptionsWindow.cs` | `UiSettings` | 改为纯文本「界面设置」 |
| `Schema/Ddl/ModelLifecycleCommands.cs` | `SchemaSnapshot.LoadAsync(...)` | 改为纯文本方法名 |
| `Schema/Tree/FilterPopup/DatabaseFilterPopup.cs` | `ConnectionProfile.SchemasPattern` | 改为纯文本「架构模式筛选状态」 |
| `Schema/Tree/SchemaTree.DdlMenus.cs` | `SchemaTree.Ddl` | 改为纯文本「DDL 分部」 |
| `Shell/Chrome/ButtonStyles.cs` | `Button.MinWidthProperty` | 改为纯文本「MinWidth 属性」 |
| `Shell/Chrome/UiMemoryHooks.cs` | `UiMemoryRunner` | 改为纯文本「内存自检运行器」 |
| `Shell/Documents/ShellWindow.Transaction.cs` | `ShellWindow.Sessions` | 改为纯文本「会话分部」 |

### CS1573：缺 param 标记（1 个文件，2 个参数）

- `Schema/Editor/Table/TableDdl.cs`：`BuildAlter` 补 `<param name="currentChecks">`（现状 CHECK 约束草稿）与 `<param name="providerId">`（方言提供方标识）。

## 5. 注释口径

- 基类与接口已有的文档，override / 实现成员用 `<inheritdoc />` 继承；静态描述字段补 `<summary>`；枚举成员、常量与纯映射方法补 `<summary>`，有参数与返回值的补 `<param>` / `<returns>`。
- 注释语义取自实现与调用点，不复述成员名；未写「获取 / 设置」类空话，不登记变更史与行号。
- 本批未改动 `.editorconfig`、`Directory.Build.props` 既有值，未新增或删除成员。

## 6. 反向验证记录

- `DataSurf.Desktop`：在 `App` 类临时新增无注释的 `public static int ReverseProbeTemp()`，单独构建失败，报
  `error CS1591: 缺少对公共可见类型或成员“App.ReverseProbeTemp()”的 XML 注释`，退出码 1；删除临时成员后复建 0 警告 0 错误。

## 7. 剩余待补工程

本批之后，CS1591 主干缺口已清零；仍未纳入阻断的只有注释已补、门禁暂缓的两个 Provider：

| 工程 | 收口前 | 现状态 |
| --- | --- | --- |
| `DataSurf.Providers.MySql` | 30 行 / 15 成员 | 注释已补，单独构建 0 警告 0 错误；csproj 被判 `-text`，加固待行尾归一化 |
| `DataSurf.Providers.SqlServer` | 30 行 / 15 成员 | 同上 |

`DataSurf`（可执行主程序）与 `DataSurf.Desktop.SelfChecks`（自检脚手架）仍未纳入门禁评估。

## 8. 自检结果

- Release 全量构建：0 错误。
- `dotnet test -c Release`：0 失败；通过 1402，跳过 0。
- `dotnet format DataSurf.slnx --verify-no-changes`：退出 0，无格式差异。
- `pwsh tools/check-encoding.ps1`：退出 0，0 条违规。
- 改动范围：仅 `src/DataSurf.Desktop/**` 源码与 `DataSurf.Desktop.csproj`、`docs/`；未碰 Desktop 之外的 Provider、Workspace、Agent、Editor、Grid、tests、`Settings/Pages/*`、`ConnectDialog.TestHooks.cs`。
