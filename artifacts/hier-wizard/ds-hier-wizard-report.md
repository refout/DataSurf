# DataSurf 层次视图 + 新建数据源向导批次回报

工作树：`C:\Users\xizxi\AppData\Local\Temp\ds-wt-hier`，分支 `wt/hierarchy`，基线 `e3f8c49`，未推远端、未合并主线、未切主仓库分支。主工作区 tracked 文件零改动（`git status` 仅既有未跟踪产物目录）。

- commit：`b4273fd0d20d52fd27a6d793894e68dcb40d7456`（`wt/hierarchy`，17 文件，+1175 / −25）
- 证据目录：`C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\ds-hier-wizard-evidence\`（输出原文 `*-out.txt`、截图 `*.png`、复跑脚本 `run-ui-check.ps1`、SQLite 探针库 `probe.db`）

## 一、门控结果

| 门禁 | 命令 | 退出码 | 结果 |
|---|---|---:|---|
| build | `dotnet build src\DataSurf\DataSurf.csproj --nologo -v q -m:1 -nodeReuse:false` | `0` | 0 警告 0 错误 |
| test | `dotnet test DataSurf.slnx --nologo -v q -m:1 -nodeReuse:false` | `0` | 失败 0，通过 375（基线 355 + 新增 20；Contract 27 / Core 204 / MySql 11 / SqlServer 10 / Sql.Structure 40 / Ui 83）；新增纯逻辑单测 20 个（层次 11 + 向导 9） |
| format | `dotnet format DataSurf.slnx --verify-no-changes` | `0` | 无待修格式；IDE0005 已由 `dotnet format style` 自动修，未手删 using |

构建前已清 `bin/obj`。无 NativeAOT 反射装配：新代码无 `Type.GetType` / `GetConstructors` / `Activator.CreateInstance` / `Assembly.Load`（grep 0 命中），全部静态 `new`。

## 二、范围与结果分布

### A. 层次视图（附录 A 9 条）

数据库场景落法为“对象依赖/引用层次”，依赖边全部复用既有 `Core/Schema/SchemaDependencies.cs`（PG `pg_depend`+`pg_rewrite`+`pg_proc`、MySQL 外键、SQL Server `sys.sql_expression_dependencies`），未另写一套依赖 SQL。

| # | action id | 判定 | 入口 file:line | 本体 file:line | 实测 flag |
|---|---|---|---|---|---|
| 1 | `CallHierarchy` | 已实现 | `Schema/SchemaTree.Hierarchy.cs:21`（菜单“调用层次…”） | `Schema/HierarchyWindow.cs:42`（ctor）、`:108`（LoadAsync）、`:140`（BuildTree） | PG/MySQL/MSSQL `call=1` |
| 2 | `CallHierarchy.BaseOnThisMethod` | 已实现 | `Schema/SchemaTree.Hierarchy.cs:21`（同一菜单，根=当前对象） | `Schema/HierarchyWindow.cs:34`（`_root`）；`SchemaTree.Hierarchy.cs:40`（ShowHierarchyAsync） | `call_base=1`（三库） |
| 3 | `MethodHierarchy` | 部分 | `Schema/SchemaTree.Hierarchy.cs:21` | 复用 `HierarchyWindow` 例程依赖树 | PG `method=1`；无例程方言 `method=0` |
| 4 | `MethodHierarchy.BaseOnThisMethod` | 部分 | 同上 | 同上，根=当前例程 | `method_base` 随例程存在与否 |
| 5 | `TypeHierarchy` | 已实现 | `Schema/SchemaTree.Hierarchy.cs:26`、`:31` | `Schema/HierarchyWindow.cs:108`、`:140` | 三库 `type=1` |
| 6 | `TypeHierarchy.Class` | 已实现 | 同上 | `Schema/HierarchyWindow.cs:141-147`（根节点显示对象类型） | `type_class=1`（三库） |
| 7 | `TypeHierarchy.Subtypes` | 已实现 | `Schema/SchemaTree.Hierarchy.cs:26`（“子类型（谁依赖我）…”） | `Schema/HierarchyWindow.cs:126-130`（上游分组） | `sub` 计数见实测；方向已接线 |
| 8 | `TypeHierarchy.Supertypes` | 已实现 | `Schema/SchemaTree.Hierarchy.cs:31`（“父类型（我依赖谁）…”） | `Schema/HierarchyWindow.cs:133-137`（下游分组） | `super` 计数见实测；方向已接线 |
| 9 | `TypeHierarchyBase.BaseOnThisType` | 已实现 | `Schema/SchemaTree.Hierarchy.cs:26`、`:31` | `Schema/HierarchyWindow.cs:34`（`_root`） | `type_base=1`（三库） |

**部分理由（MethodHierarchy ×2）**：IDE 的方法层次是“类继承链上的重写/被重写方法”，数据库对象无方法重写模型；本批落到“例程依赖树”（被谁调用 / 调用了谁），重写链语义不存在，故记部分。

**层次视图边界（grep 到但不属于本批 9 条，判不做）**：

| action id | 理由 |
|---|---|
| `ActivateHierarchyToolWindow` | IDE 工具窗激活外壳动作，非数据库对象层次 |
| `OverrideMethods` / `OverrideFileTypeAction` / `ReverteOverrideFileTypeAction` | 重写方法 / 文件类型重构动作，非层次视图 |
| `ShowOnDiagramHierarchyToolbar` | ER 图工具栏，属图表边界 |

### B. 新建数据源向导（附录 A 向导类动作 19 条全量归类）

附录 A 中“新建/添加数据源”向导类动作共 19 条：向导流程直接覆盖或部分覆盖 7 条（下表 1–7），其余 12 条为边界判不做（8–19：That / Here / Driver / 3 Demo / 3 Cloud / Linked / Import / FromModel）。

向导流程：选驱动类型 → **复用既有 `ConnectDialog` 连接表单**（General/Options/SSH-SSL/Schemas/Advanced 五页 + 既有 Test Connection 逻辑，未复制控件）→ 命名落盘到既有 `ConnectionStore`（`connections.json` + `credentials.json`）→ 完成后出现在左侧连接列表。

| # | action id | 判定 | 入口 file:line | 本体 file:line | 实测 flag |
|---|---|---|---|---|---|
| 1 | `EmptyState.CreateDataSource.CreatePostgresDataSource` | 已实现 | `Connections/NewDataSourceWizard.cs:84`（驱动列表） | `NewDataSourceWizard.cs:166`（ContinueAsync）、`:214`（落盘）；`DataSourceWizardPersistence.cs:13`（Save） | PG `save=1 reload=1` provider=postgres |
| 2 | `EmptyState.CreateDataSource.CreateMySQLDataSource` | 已实现 | 同上 | 同上 | MySQL `save=1 reload=1` |
| 3 | `EmptyState.CreateDataSource.CreateMSSqlDataSource` | 已实现 | 同上 | 同上 | MSSQL `save=1 reload=1` |
| 4 | `AddDataSourceFromTemplate` | 已实现 | `NewDataSourceWizard.cs:84`（模板驱动选择） | `NewDataSourceWizard.cs:166` | `providers=5 picker=1` |
| 5 | `AddWorkspaceDataSource` | 已实现 | `Shell/ShellWindow.NewDataSource.cs:10`（ShowNewDataSourceWizardAsync） | `DataSourceWizardPersistence.cs:13` → `ConnectionStore.Default.Save` | 跨进程 `reload=1`（pg-reload `save=0 reload=1`） |
| 6 | `AddDataSourceFromPath` | 部分 | 复用 `ConnectDialog` 既有“浏览…”文件选择（SQLite 文件路径） | 向导未单独暴露路径入口 | — |
| 7 | `AddDataSourceFromUrl` | 部分 | 连接串在既有表单内填写；无 URL 解析入口 | — | — |
| 8 | `AddDataSourceFromThat` | 判不做 | 依赖“从当前所选对象推断数据源”的上下文，桌面工具无对应选择上下文 | — | — |
| 9 | `AddDataSourceHere` | 判不做 | 连接列表无分组树层级，无“在此节点下新建”落点 | — | — |
| 10 | `AddDriver` | 判不做 | 驱动下载/注册是独立安装流程，向导不打包驱动 | — | — |
| 11 | `EmptyState.CreateMySqlDemoDataSource` | 判不做 | 仓库无内置演示库种子；向导只接真实连接 | — | — |
| 12 | `EmptyState.CreatePostgresDemoDataSource` | 判不做 | 同上 | — | — |
| 13 | `EmptyState.CreateSqliteDemoDataSource` | 判不做 | 同上（SQLite 可在向导选真实文件，见 sqlite 实测） | — | — |
| 14 | `CreateCloudDataSource.CreateAwsDataSourceOrInstallPlugin` | 判不做 | 云账号开通 / 插件安装边界，离线桌面工具不接云 provisioning | — | — |
| 15 | `CreateCloudDataSource.CreateAzureDataSourceOrInstallPlugin` | 判不做 | 同上 | — | — |
| 16 | `CreateCloudDataSource.CreateGCloudDataSourceOrInstallPlugin` | 判不做 | 同上 | — | — |
| 17 | `LinkedDataSource.CreateDataSource` | 判不做 | 链接模型映射，另一功能面 | — | — |
| 18 | `ImportDataSources` | 判不做 | 配置文件批量导入，独立动作 | — | — |
| 19 | `DataSourceFromModel` | 判不做 | 由模型创建数据源，另一功能面 | — | — |

既有已实现（非本批）：`CreateDataSourceFromSettings`。

## 三、新增与修改文件清单

### 新增（11 源码 + 2 测试）

| 文件 | 行数 | 说明 |
|---|---:|---|
| `src/DataSurf.Desktop/Schema/HierarchyModel.cs` | 77 | 层次树纯逻辑装配：上游/下游分组、限定名解析、可打开对象判定 |
| `src/DataSurf.Desktop/Schema/HierarchyWindow.cs` | 215 | 层次视图窗口：双分组树、双击开表/视图、不支持方言如实提示 |
| `src/DataSurf.Desktop/Schema/SchemaTree.Hierarchy.cs` | 56 | 层次菜单装配 + 开窗（`AddHierarchyMenuItems` / `ShowHierarchyAsync`） |
| `src/DataSurf.Desktop/Schema/SchemaHierarchySelfCheck.cs` | 178 | `DS_UI_HIER=1` 自检 runner，flag 前缀 `HIER` |
| `src/DataSurf.Desktop/Connections/NewDataSourceWizardModel.cs` | 49 | 向导纯逻辑：provider 排序、连接名校验、必填口径 |
| `src/DataSurf.Desktop/Connections/NewDataSourceWizard.cs` | 249 | 向导窗口：驱动选择 → 复用 ConnectDialog → 落盘 → 完成页 |
| `src/DataSurf.Desktop/Connections/DataSourceWizardPersistence.cs` | 47 | 落盘到既有 `ConnectionStore`；档位字段口径与外壳 ToSaved 一致 |
| `src/DataSurf.Desktop/Connections/DataSourceWizardSelfCheck.cs` | 118 | `DS_UI_DSWIZ=1` 自检 runner，flag 前缀 `DSWIZ`；`DS_UI_DSWIZ_LIST=1` 跨进程回读 |
| `src/DataSurf.Desktop/Shell/ShellWindow.NewDataSource.cs` | 22 | 外壳向导入口，保存后刷新左侧连接列表 |
| `tests/DataSurf.Ui.Tests/HierarchyModelTests.cs` | 66 | 上游/下游分组、限定名解析、可打开对象判定（11 用例） |
| `tests/DataSurf.Ui.Tests/WizardModelTests.cs` | 62 | provider 排序、空名/重名校验、SQLite 免主机（9 用例） |

### 修改（5 个共享文件，最小改动）

| 文件 | 行号 | 改动 |
|---|---:|---|
| `src/DataSurf.Desktop/Schema/SchemaTree.Menus.cs` | 917 | `AddHierarchyMenuItems(menu, reference, session);`（接线 1 行） |
| `src/DataSurf.Desktop/Shell/ShellWindow.Connections.cs` | 143 | “新建数据源…”菜单 → `ShowNewDataSourceWizardAsync()` |
| `src/DataSurf.Desktop/Shell/ShellWindow.Layout.cs` | 530 | 新建菜单“数据源…” → `ShowNewDataSourceWizardAsync()` |
| `src/DataSurf.Desktop/Shell/ShellWindow.Tree.cs` | 44 | 设置窗“新建连接”回调 → `ShowNewDataSourceWizardAsync()` |
| `src/DataSurf.Desktop/App.SelfChecks.Schema.cs` | 733-740 | `DS_UI_HIER` / `DS_UI_DSWIZ` 两个自检钩子（各 3 行） |
| `docs/datagrip-coverage.md` | 台账回填 | 附录 A 状态 + 总览复算（浏览 47/15/92，导航 68/58/92，合计 254/92/215，域覆盖 51.8% / 参考 10.5%） |

## 四、三库真库实测原文

进程方式：`Start-Process -RedirectStandardOutput/Error` → `Start-Sleep`（PG 60s / MySQL、MSSQL 90s）→ `Kill()` → 读文件；未用管道读。环境变量 `DS_UI_SKIP_RECOVERY=1`。

### PostgreSQL（`10.0.0.10:54321` / datasurf_probe）

```
HIER call_up=0 call_down=0 type_up=0 type_down=0
HIER menu_call=1 menu_sub=1 menu_super=1 call=1 call_base=1 method=1 method_base=1 type=1 type_class=1 sub=0 super=0 type_base=1 unsupported=0 objects=26 session=postgres connEnv=97 providerEnv=postgres
SHOT=...\pg-hier.png 720x520 hierarchy
DSWIZ saved=ds-wiz-probe provider=postgres id=conn-2ca983da565a
DSWIZ providers=5 picker=1 validate_ok=1 validate_dup=1 save=1 reload=1 saved=10.0.0.10,cmp右,ds-wiz-probe,probe-mssql,probe-mysql,probe-pg,本地
SHOT=...\pg-wizard.png 640x520 wizard
SHOT=...\pg-main.png 1440x900
UI_SHOT=PASS
```

### MySQL（`10.0.0.10:33306` / datasurf_probe）

```
HIER call_up=0 call_down=0 type_up=0 type_down=0
HIER menu_call=1 menu_sub=1 menu_super=1 call=1 call_base=1 method=1 method_base=1 type=1 type_class=1 sub=0 super=0 type_base=1 unsupported=0 objects=2 session=mysql connEnv=116 providerEnv=mysql
SHOT=...\mysql-hier.png 720x520 hierarchy
DSWIZ saved=ds-wiz-probe provider=mysql id=conn-2ca983da565a
DSWIZ providers=5 picker=1 validate_ok=1 validate_dup=1 save=1 reload=1 saved=10.0.0.10,cmp右,ds-wiz-probe,probe-mssql,probe-mysql,probe-pg,本地
SHOT=...\mysql-wizard.png 640x520 wizard
SHOT=...\mysql-main.png 1440x900
UI_SHOT=PASS
```

### SQL Server（`10.0.0.10,31433` / datasurf_probe，模板键名）

```
HIER call_up=0 call_down=0 type_up=0 type_down=0
HIER menu_call=1 menu_sub=1 menu_super=1 call=1 call_base=1 method=1 method_base=1 type=1 type_class=1 sub=0 super=0 type_base=1 unsupported=0 objects=2 session=sqlserver connEnv=147 providerEnv=sqlserver
SHOT=...\mssql-hier.png 720x520 hierarchy
DSWIZ saved=ds-wiz-probe provider=sqlserver id=conn-2ca983da565a
DSWIZ providers=5 picker=1 validate_ok=1 validate_dup=1 save=1 reload=1 saved=10.0.0.10,cmp右,ds-wiz-probe,probe-mssql,probe-mysql,probe-pg,本地
SHOT=...\mssql-wizard.png 640x520 wizard
SHOT=...\mssql-main.png 1440x900
UI_SHOT=PASS
```

### SQLite（不支持方言提示原文，`probe.db` 本地文件）

```
HIER_ROUTINE_SKIP=probe 无例程
HIER call_up=0 call_down=0 type_up=0 type_down=0
HIER_UNSUPPORTED_TEXT=当前方言不提供对象依赖目录查询，层次视图不可用。
HIER menu_call=1 menu_sub=1 menu_super=1 call=0 call_base=1 method=0 method_base=0 type=0 type_class=1 sub=0 super=0 type_base=1 unsupported=1 objects=1 session=sqlite connEnv=97 providerEnv=sqlite
DSWIZ providers=5 picker=1 validate_ok=1 validate_dup=1 save=1 reload=1 ...
UI_SHOT=PASS
```

三库 `*-err.txt` 均为 0 行。依赖边计数为 0 是探针库本身无外键 / 视图 / 例程依赖边可查；目录查询本身无报错（`unsupported=0`、`call=1 type=1`），不是静默空树冒充实现。SQLite 分支 `unsupported=1` 并如实展示提示原文，未列空树。

## 五、“保存后重启仍在”实测证明

- 进程 1（PG 自检）：向导落盘探针 `ds-wiz-probe`，`save=1 reload=1`；`connections.json` 片段（落盘后实测原文）：

```json
{
  "id": "conn-2ca983da565a",
  "name": "ds-wiz-probe",
  "provider": "postgres",
  "connectionString": "Host=10.0.0.10;Port=54321;Username=postgres;Database=datasurf_probe;Timeout=15;",
  "readOnly": false,
  "allowAgent": true
}
```

- 进程 2（全新进程，`DS_UI_DSWIZ_LIST=1`，不重新落盘）：

```
DSWIZ providers=5 picker=1 validate_ok=1 validate_dup=1 save=0 reload=1 saved=10.0.0.10,cmp右,ds-wiz-probe,probe-mssql,probe-mysql,probe-pg,本地
```

`save=0`（本次未写库）`reload=1`（重启后从 `connections.json` 回读到探针仍在），跨进程持久化成立。截图：`pg-reload-main.png` / `pg-reload-wizard.png` / `pg-reload-hier.png`。

> 探针条目 `conn-2ca983da565a` 及其凭据键已在取证后从本机真实设置库清除，未留下测试垃圾；既有 `probe-pg / probe-mysql / probe-mssql` 等历史条目未动。

## 六、截图清单（绝对路径）

目录 `C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\ds-hier-wizard-evidence\`：

| 用途 | 文件 |
|---|---|
| PG 层次视图 | `pg-hier.png` |
| PG 向导驱动选择 | `pg-wizard.png` |
| PG 主窗 | `pg-main.png` |
| MySQL 层次 / 向导 / 主窗 | `mysql-hier.png` / `mysql-wizard.png` / `mysql-main.png` |
| MSSQL 层次 / 向导 / 主窗 | `mssql-hier.png` / `mssql-wizard.png` / `mssql-main.png` |
| SQLite 不支持提示 | `sqlite-hier.png`（另 `sqlite-wizard.png` / `sqlite-main.png`） |
| 重启回读 | `pg-reload-hier.png` / `pg-reload-wizard.png` / `pg-reload-main.png` |

## 七、git 状态证明

- 工作树 `wt/hierarchy`：`git status --short` 为空（提交后 clean）。
- 主仓库 `try/fluentavalonia`：tracked 文件无本批改动；仅既有未跟踪产物目录（`artifacts/`、`ds-p2grid-report.md`、`ds-grid3/`、本批 `ds-hier-wizard-evidence/`）。
- 未 push、未 merge、未在主仓库切分支；worktree 路径 `C:\Users\xizxi\AppData\Local\Temp\ds-wt-hier`。
