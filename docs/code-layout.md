# 代码布局与风格基线

这份文件记录 DataSurf 各工程的文件摆放规则，以及编码时按什么标准检查。风格条款以仓库根 `.editorconfig` 为准，那里已经对应到 Microsoft Learn 的《Common C# code conventions》和命名规则；本文件只补“东西放哪里”。

## 1. 桌面层按功能分目录

`src/DataSurf.Desktop` 原来 92 个 `.cs` 平铺在一个目录，检索和评审都要靠文件名猜。现在按功能拆成六个目录，新增文件放进对应目录，不要再往工程根目录丢：

| 目录 | 放什么 |
| --- | --- |
| `Grid/` | 结果网格及其附属窗口：`ResultGridView*`、`Grid*Window`、单元格对比、记录/转置/树形视图、行复制、引用窗口 |
| `Schema/` | 数据库对象浏览与编辑：结构树、表/库/视图/触发器/例程/序列/类型/角色编辑窗、DDL、执行计划、ER 图、导入与目录窗 |
| `Shell/` | 外壳与公共外观：`ShellWindow`、停靠页签、会话恢复、主题、配色、图标、设置、状态/提示/确认类小窗 |
| `Editors/` | SQL 编辑与文本加工：编辑器、着色器、补全、诊断浮层、模板、书签边栏、文本变换目录、时区表 |
| `Connections/` | 连接与品牌：连接对话框、Provider 品牌色、配置包窗口 |
| `Workspace/` | 跨模块的辅助视图：审计、历史、文件历史、命令面板、剪贴板封装 |

`App.axaml.cs` 留在工程根，它是 Avalonia 的入口，跟着 `App.axaml` 走。

命名空间跟随目录：`Grid/` 下的文件写 `DataSurf.Desktop.Grid`，其余目录同理；`App.axaml.cs` 留在根命名空间 `DataSurf.Desktop`。跨目录引用由工程根的 `GlobalUsings.cs` 统一 `global using`，不在每个文件里重复补。`.editorconfig` 把 `dotnet_style_namespace_match_folder` 定为 warning，`dotnet format --verify-no-changes` 会拦住写错命名空间的新文件，新增文件按所在目录写即可。

## 2. 分层边界

`Abstractions` 放契约，`Providers` 放各数据库实现，`Core` 放与界面无关的服务，`Desktop` 只认 `QueryResult`、`ColumnInfo`、`ISqlDialect`。桌面层不写某一家的专有 SQL，方言差异走 `ISqlDialect`。

## 3. 代码风格检查点

按 `.editorconfig` 执行，提交前至少过一遍这几条：

- 4 空格缩进、`crlf`、文件末尾换行、UTF-8；`.csproj`/`.json`/`.yml` 用 2 空格。
- Allman 花括号，`else`/`catch`/`finally` 另起一行；单语句也保留花括号（建议级）。
- 文件作用域命名空间，`using` 写在命名空间外面（warning 级）。
- 私有字段 `_camelCase`；常量 Pascal；接口 `I` 前缀；异步方法 `Async` 结尾。静态字段按 Learn 约定用 `s_`，本仓库历史代码没有统一，新代码按 `s_` 写。
- `var` 只在右侧能看出类型时用（`new`、强转、字面量）；`foreach` 的循环变量写显式类型，`for` 的计数器可以用 `var`。
- 类型名用关键字（`string`/`int`/`object`），不写 `System.String`。
- 静态成员以 `类名.成员` 调用；实例成员不加 `this.`。
- 行宽按 120 控制；表达式体只用于单行成员，多行写块。
- 可空引用已开启，公共 API 的参数与返回值标 `?` 或给默认值，不靠 `!` 压警告；`TreatWarningsAsErrors=true`，警告当错误处理。

## 4. 文件规模

`ResultGridView` 已经有五个分部文件，仍接近五千行。新增网格能力优先落到 `Grid/` 下的新分部文件或独立窗口，不要继续往主文件堆。单个文件超过一千行时，按“渲染 / 交互 / 数据动作”拆开。
