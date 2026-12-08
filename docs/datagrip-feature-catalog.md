# DataGrip 官方功能清单（Feature Catalog）

> 取证范围：仅只读 `www.jetbrains.com/help/datagrip/` 及其子页；页面标题与 URL 以官网实际页面为准，查不到的内容标注「文档未覆盖」，不编功能名、不凭印象补。
> 基线版本：DataGrip 2026.3 Help；抓取日期：2026-12-08。
> 台账列定义：大功能 | 小功能（官方页面标题） | 用途与使用场景 | 界面位置 | 来源 URL。
> 状态：第二步已展开到二级/三级页；未核对页面在文末「未覆盖与待核对项」登记。

## 台账总览

| # | 大功能（官方章节） | 官方页面标题 | 小功能条数 |
| --- | --- | --- | --- |
| 1 | 数据源与驱动 | Data sources | 9 |
| 2 | 数据库对象浏览 | Database Explorer | 7 |
| 3 | 数据库对象管理 | Database objects | 11 |
| 4 | 查询控制台 | Query consoles | 6 |
| 5 | 查询文件与用户文件 | Query files | 7 |
| 6 | 数据编辑器与查看器 | Data editor and viewer | 12 |
| 7 | SQL 代码编辑器 | Code editor | 10 |
| 8 | 代码补全与代码模板 | Code completion | 11 |
| 9 | 代码检查、意图动作与格式化 | Code inspections | 11 |
| 10 | 代码重构 | Code refactoring | 6 |
| 11 | 搜索与导航 | Search in DataGrip | 14 |
| 12 | 查询执行、结果与执行计划 | Query execution | 10 |
| 13 | 调试 | Debugging | 7 |
| 14 | 版本控制集成 | Version control | 11 |
| 15 | 导出与导入 | Export and import | 7 |
| 16 | 数据库图表 | Database diagrams | 5 |
| 17 | Schema 对比与迁移 | Schema comparison and migration | 5 |
| 18 | 对象源码修改 | Modify source code of database objects | 4 |
| 19 | 设置与外观 | Configure DataGrip | 11 |
| 20 | AI 助手 | AI | 5 |

---

## 1. 数据源与驱动

来源页：[Data sources](https://www.jetbrains.com/help/datagrip/managing-data-sources.html)、[Data Sources and Drivers dialog](https://www.jetbrains.com/help/datagrip/data-sources-and-drivers-dialog.html)、[JDBC drivers](https://www.jetbrains.com/help/datagrip/jdbc-drivers.html)、[DDL data sources](https://www.jetbrains.com/help/datagrip/ddl-data-sources.html)、[Data source templates](https://www.jetbrains.com/help/datagrip/data-source-templates.html)、[Configure SSH and SSL](https://www.jetbrains.com/help/datagrip/configuring-ssh-and-ssl.html)、[SSH Configurations](https://www.jetbrains.com/help/datagrip/settings-tools-ssh-configurations.html)、[Sessions](https://www.jetbrains.com/help/datagrip/managing-connection-sessions.html)、[Cannot connect to a database](https://www.jetbrains.com/help/datagrip/connectivity-problems.html)、[Passwords](https://www.jetbrains.com/help/datagrip/reference-ide-settings-password-safe.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 创建常规数据源 | 在连接配置中填写主机、端口、数据库名、账号、驱动等信息，用于首次连接一个运行中的数据库。 | File \| Data Sources…；Data Sources and Drivers 对话框（Ctrl+Alt+Shift+S）；Database Explorer 工具栏 Data Sources | https://www.jetbrains.com/help/datagrip/managing-data-sources.html |
| 数据源属性标签页 | General、Options、SSH/SSL、Schemas、Advanced 标签页分块设置连接信息、选项、证书、可见 schema 与高级属性。 | Data Sources and Drivers 对话框选中数据源后的标签页 | https://www.jetbrains.com/help/datagrip/data-sources-and-drivers-dialog.html |
| JDBC 驱动下载与版本切换 | 新建数据源时按提示下载缺失驱动；可切换驱动版本，或指定来自厂商官网、仓库的自定义驱动。 | 对话框 Driver 下拉；Download missing driver files 链接；Test Connection | https://www.jetbrains.com/help/datagrip/jdbc-drivers.html |
| DDL 数据源 | 由现有数据源 dump 出 SQL 文件目录，或挂载已有 SQL 文件作为离线 schema 参照；无运行库时也能浏览对象结构、编写 SQL 并获得补全。 | Database Explorer 右键 New；Files 工具窗口拖拽 SQL 文件目录到 Database Explorer | https://www.jetbrains.com/help/datagrip/ddl-data-sources.html |
| 数据源模板 | 把数据源 General、Advanced 中的设置存入 JetBrains Account 模板，在其他已登录 IDE 复用；模板不含用户名和密码。 | Data Sources and Drivers 对话框 Save as Template；Data Source Templates 区 Create Data Source | https://www.jetbrains.com/help/datagrip/data-source-templates.html |
| SSH/SSL 连接配置 | 配置 SSL CA/客户端证书、truststore 校验模式（Require、Verify CA、Full Verification）与 SSH 隧道，用于内网库、云库等不能直连的场景。 | 数据源 SSH/SSL 标签页；Settings \| Tools \| SSH Configurations | https://www.jetbrains.com/help/datagrip/configuring-ssh-and-ssl.html |
| SSH 会话配置 | 配置可复用的 SSH 隧道主机、用户名、端口、本地转发端口与认证方式（密码或密钥对）；可限定仅当前项目可见。 | Settings \| Tools \| SSH Configurations | https://www.jetbrains.com/help/datagrip/settings-tools-ssh-configurations.html |
| 连接会话管理 | 控制台、表数据、SQL 文件各自建立数据库会话；Services 工具窗口下挂客户端节点，会话图标绿点表示已连接。 | 控制台工具栏会话下拉；Services 工具窗口数据源节点 | https://www.jetbrains.com/help/datagrip/managing-connection-sessions.html |
| 密码存储与连接排查 | 使用系统原生密码管理或 KeePass 存储凭据，可设主密码、选择不记住密码；连库失败时按网络、连接属性、驱动等步骤排查。 | Settings \| Appearance & Behavior \| System Settings \| Passwords；对话框 Test Connection | https://www.jetbrains.com/help/datagrip/reference-ide-settings-password-safe.html |

## 2. 数据库对象浏览（Database Explorer）

来源页：[Database Explorer](https://www.jetbrains.com/help/datagrip/database-explorer.html)、[Metadata and introspection](https://www.jetbrains.com/help/datagrip/introspection.html)、[Introspection levels](https://www.jetbrains.com/help/datagrip/introspection-levels.html)、[Show all databases or schemas](https://www.jetbrains.com/help/datagrip/show-all-databases-or-schemas.html)、[Database Explorer（设置）](https://www.jetbrains.com/help/datagrip/settings-tools-database-explorer.html)、[Schemas](https://www.jetbrains.com/help/datagrip/schemas.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 对象树浏览 | 按数据源 → 数据库 → schema → 表/视图/例程的层级展开查看数据库结构，是找对象、打开数据的主入口。 | View \| Tool Windows \| Database Explorer | https://www.jetbrains.com/help/datagrip/database-explorer.html |
| 元数据与 introspection | introspection 加载表、列、例程等对象元数据，供对象树展示、DDL 查看、代码补全、导航与搜索使用；另有 minicatalogs 方式获取元数据。 | Database Explorer 节点；数据源右键 Introspection Level | https://www.jetbrains.com/help/datagrip/introspection.html |
| Introspection 级别 | Level 1 仅加载对象名与签名，Level 2 除对象源码外全部信息，Level 3 全部内容；蓝色图标为直接设置，灰色为继承。仅 Oracle、MySQL、MariaDB、SQL Server、PostgreSQL、Amazon Redshift 支持。 | 数据源/schema 右键 Introspection Level | https://www.jetbrains.com/help/datagrip/introspection-levels.html |
| 库与 schema 选择 | 在树中勾选需要 introspect 并显示的库与 schema；也可在数据源属性 Schemas 标签页选择；All Namespaces 模式下列出未 introspect 的灰色名称，选中后 Refresh 加载。 | Database Explorer “N of M” 选择器；Data Sources and Drivers 对话框 Schemas 标签页；View Options \| All Namespaces | https://www.jetbrains.com/help/datagrip/show-all-databases-or-schemas.html |
| 树视图选项与过滤 | 控制对象分组方式、排序、空组、生成对象、虚拟对象的显示，以及按对象类型（表、视图、索引等）过滤树节点；可记忆过滤开关状态。 | Database Explorer 工具栏 View Options（眼睛图标）；Settings \| Database \| Database Explorer \| Filter | https://www.jetbrains.com/help/datagrip/settings-tools-database-explorer.html |
| 数据库颜色标记 | 给数据源或文件夹赋色，颜色可分别应用于树节点、编辑器页签、编辑区背景和工具栏，用于区分开发、测试、生产等环境。 | 树节点右键 Set Color；Settings \| Database \| Database Explorer \| Database Colors | https://www.jetbrains.com/help/datagrip/settings-tools-database-explorer.html |
| Schema 搜索路径 | PostgreSQL、Amazon Redshift 在会话列表中组装 search_path 决定 schema 查找顺序；Options 标签页可设置 Switch schema 为 Automatic、Manual 或 Disabled 并在重启后保留。 | 控制台工具栏 `<session>`/`<schema>` 列表；数据源 Properties \| Options | https://www.jetbrains.com/help/datagrip/schemas.html |

## 3. 数据库对象管理（Database objects）

来源页：[Database objects](https://www.jetbrains.com/help/datagrip/database-objects.html)、[Tables](https://www.jetbrains.com/help/datagrip/working-with-the-data-editor.html)、[Views](https://www.jetbrains.com/help/datagrip/views.html)、[Columns](https://www.jetbrains.com/help/datagrip/columns.html)、[Primary keys](https://www.jetbrains.com/help/datagrip/primary-keys.html)、[Foreign keys](https://www.jetbrains.com/help/datagrip/foreign-keys.html)、[Indexes](https://www.jetbrains.com/help/datagrip/indexes.html)、[Users and roles](https://www.jetbrains.com/help/datagrip/database-users-and-roles.html)、[Virtual foreign keys](https://www.jetbrains.com/help/datagrip/virtual-foreign-keys.html)、[Virtual views](https://www.jetbrains.com/help/datagrip/virtual-views.html)、[Virtual columns](https://www.jetbrains.com/help/datagrip/virtual-columns.html)、[Create and Modify dialogs](https://www.jetbrains.com/help/datagrip/create-and-modify-dialogs.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 表 | 双击表在数据编辑器打开；Ctrl+F6 可在数据编辑器中修改表结构；Ctrl+Q 快速文档查看数据源、库、schema、定义与表预览。 | Database Explorer 表节点；数据编辑器 | https://www.jetbrains.com/help/datagrip/working-with-the-data-editor.html |
| 视图 | 在 schema 下 New \| View 创建视图，填写名称与 Source Text 并预览生成 SQL；右键 Navigation \| Go to DDL 改视图源码，Submit 提交。 | Database Explorer schema 右键 New \| View；视图右键 Navigation \| Go to DDL（Ctrl+B） | https://www.jetbrains.com/help/datagrip/views.html |
| 列 | 表右键 New \| Column 添加列；列右键 Modify Column 按厂商属性修改检查约束、自增等参数，对话框字段由 introspection 结果自动生成。 | 表节点下 Columns 子节点；列右键 Modify Column | https://www.jetbrains.com/help/datagrip/columns.html |
| 主键 | 表右键 New \| Primary Key，在 Modify 对话框 Add 列；可添加多列组成复合主键，Preview 展示生成 SQL。 | 表右键 New \| Primary Key；Keys 子节点 | https://www.jetbrains.com/help/datagrip/primary-keys.html |
| 外键与相关行导航 | IDE 识别库内外键关系用于 JOIN 补全、数据导航和图表展示；子表行/单元格右键 Go To \| Related Rows 跳到引用表对应行。 | 表节点下 Foreign keys；网格行右键 Go To \| Related Rows | https://www.jetbrains.com/help/datagrip/foreign-keys.html |
| 索引 | 为表创建和修改索引；索引、主键、外键的默认名按模板生成，模板可在 SQL 代码样式 Code Generation 页修改。 | 表节点下 Indexes；Settings \| Editor \| Code Style \| SQL \| General \| Code Generation | https://www.jetbrains.com/help/datagrip/indexes.html |
| 用户与角色 | 右键 Modify Role，在 Grants 面板 Add 授权对象，为每个权限选 Grant 或 Grant with option，配置库内账号访问控制。 | Server Objects 下 Users / Roles；Modify 对话框 Grants 面板 | https://www.jetbrains.com/help/datagrip/database-users-and-roles.html |
| 虚拟外键 | 不在数据库代码中定义关系，而在 IDE 侧保存两表列之间的关联（可用正则配置规则）；用于不支持外键的库、临时表等场景。 | Database Explorer 虚拟外键节点；查询控制台保存关联 | https://www.jetbrains.com/help/datagrip/virtual-foreign-keys.html |
| 虚拟视图 | 把一条 SELECT（或 MySQL `show processlist`、SQL Server `exec sp_who2` 等语句）的结果常驻树中作为虚拟对象；数据不落库，也不能被 SELECT 查询。 | Database Explorer 下 Virtual Views 节点；数据源 Options \| Virtual objects and attributes | https://www.jetbrains.com/help/datagrip/virtual-views.html |
| 虚拟列 | 用其他列表达式计算出的 IDE 侧虚拟列，结果显示在表中并出现在对象树；数据不入库、不能用于建索引。 | 表节点下 Virtual columns；网格列头 | https://www.jetbrains.com/help/datagrip/virtual-columns.html |
| Create/Modify 对话框 | Preview 面板展示 GUI 配置将生成的 DDL，可直接编辑；可设置脚本执行参数，或 Open query in console 把脚本转到查询控制台。 | 各对象 New / Modify 对话框 Preview 面板 | https://www.jetbrains.com/help/datagrip/create-and-modify-dialogs.html |

## 4. 查询控制台（Query consoles）

来源页：[Query consoles](https://www.jetbrains.com/help/datagrip/query-consoles.html)、[Sessions](https://www.jetbrains.com/help/datagrip/managing-connection-sessions.html)、[Query Files and Consoles（设置）](https://www.jetbrains.com/help/datagrip/settings-database-query-files-and-consoles.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 新建查询控制台 | 为数据源创建并自动附加一个 SQL 控制台；必要时可为同一数据源再开多个控制台。 | Database Explorer 选中数据源右键 New \| Query Console；Alt+Insert；Ctrl+Shift+Q | https://www.jetbrains.com/help/datagrip/query-consoles.html |
| 打开默认控制台 | 选中数据源按 F4 打开其默认控制台；也可从控制台列表中打开历史控制台。 | Database Explorer 工具栏 Jump to Query Console；数据源按 F4 | https://www.jetbrains.com/help/datagrip/query-consoles.html |
| 控制台连接会话 | 每个控制台可新建会话或挂到已有会话；表数据和 SQL 文件会话自动连接，控制台在首次需要交互的操作时连接。 | 控制台工具栏会话下拉；Services 工具窗口 | https://www.jetbrains.com/help/datagrip/managing-connection-sessions.html |
| 默认 schema 切换 | 在工具栏选择默认 schema 或搜索路径，写语句时可省略该 schema 前缀。 | 控制台工具栏 `<schema>` 下拉 | https://www.jetbrains.com/help/datagrip/query-consoles.html |
| 控制台重命名与分组 | 在 Files 工具窗口的内部目录中重命名、建子目录归类、删除或复制控制台。 | Files 工具窗口（Alt+04）Scratches and Consoles \| Database Consoles | https://www.jetbrains.com/help/datagrip/query-consoles.html |
| 页签名与默认名模板 | 配置控制台默认文件名，以及编辑器页签显示模板（`$NAME$`、`$DATASOURCE$` 等变量），可把同一模板应用到查询文件页签。 | Settings \| Database \| Query Files and Consoles | https://www.jetbrains.com/help/datagrip/settings-database-query-files-and-consoles.html |

## 5. 查询文件与用户文件（Query files）

来源页：[Query files](https://www.jetbrains.com/help/datagrip/query-files.html)、[File management](https://www.jetbrains.com/help/datagrip/working-with-files.html)、[User files](https://www.jetbrains.com/help/datagrip/working-with-user-files.html)、[Scratch files](https://www.jetbrains.com/help/datagrip/scratches.html)、[Add items to your project](https://www.jetbrains.com/help/datagrip/add-items-to-project.html)、[Run files](https://www.jetbrains.com/help/datagrip/run-sql-files.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 查询文件 | 在项目目录中创建 SQL、JS 文件并纳入项目上下文，便于随项目一起版本管理。 | File \| New \| Query File；Database Explorer 数据源右键 New \| Query File | https://www.jetbrains.com/help/datagrip/query-files.html |
| 附加与分离数据源 | 把查询文件关联到某个数据源以获得对象解析与补全；也可脱离数据源作为通用 SQL 脚本存储。 | 查询文件工具栏数据源下拉；右键 Attach Data Source / Detach Data Source | https://www.jetbrains.com/help/datagrip/query-files.html |
| 运行 SQL 文件 | 在 Files 工具窗口选中文件后 Run 文件，生成临时运行配置并选择目标数据源/schema；可保存为 Database Script 运行配置。 | Files 工具窗口右键 Run `<file>`；Ctrl+Shift+F10；Run \| Edit Configurations | https://www.jetbrains.com/help/datagrip/run-sql-files.html |
| 挂载用户文件目录 | 把本地含 SQL 文件的目录附加到项目，目录被索引并纳入搜索、导航和高亮；之后可排除或重新纳入项目。 | File \| Open…；Files 工具窗口右键 Attach Directory to Project… | https://www.jetbrains.com/help/datagrip/working-with-user-files.html |
| 项目内新建条目 | 在项目目录下新建目录、空文件、SQL 文件、草稿文件或把数据源加入路径；未识别扩展名可注册文件类型关联。 | Files 工具窗口右键 New 子菜单 | https://www.jetbrains.com/help/datagrip/add-items-to-project.html |
| 草稿文件与草稿缓冲 | 草稿文件带代码辅助、不存于项目目录，可跨项目打开；草稿缓冲是纯文本便签，最多 5 个轮换复用。 | Files 工具窗口 Scratches and Consoles \| Scratches | https://www.jetbrains.com/help/datagrip/scratches.html |
| 文件位置归类 | Files 工具窗口分四区展示：当前项目目录、附加目录、Database Consoles、Scratches，便于定位查询文件、控制台、用户文件和草稿。 | View \| Tool Windows \| Files（Alt+04） | https://www.jetbrains.com/help/datagrip/working-with-files.html |

## 6. 数据编辑器与查看器（Data editor and viewer）

来源页：[Data editor and viewer](https://www.jetbrains.com/help/datagrip/data-editor-and-viewer.html)、[View data](https://www.jetbrains.com/help/datagrip/tables-view-data.html)、[Filter data](https://www.jetbrains.com/help/datagrip/tables-filter.html)、[Sort data](https://www.jetbrains.com/help/datagrip/tables-sort.html)、[Rows](https://www.jetbrains.com/help/datagrip/rows.html)、[Cells](https://www.jetbrains.com/help/datagrip/cells.html)、[Update data in data editor](https://www.jetbrains.com/help/datagrip/update-data-in-data-editor.html)、[Query results](https://www.jetbrains.com/help/datagrip/viewing-query-results.html)、[Compare the data of database objects](https://www.jetbrains.com/help/datagrip/compare-data.html)、[Data Editor and Viewer（设置）](https://www.jetbrains.com/help/datagrip/settings-tools-database-data-views.html)、[CSV Formats](https://www.jetbrains.com/help/datagrip/settings-tools-database-csv-formats.html)、[Edit DSV files as tables](https://www.jetbrains.com/help/datagrip/editing-csv-and-tsv-files.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 打开对象数据 | 双击表、按 F4 或右键 Edit Data 打开表、视图数据进行浏览和修改。 | Database Explorer 树节点；数据编辑器工具栏 Edit Data | https://www.jetbrains.com/help/datagrip/data-editor-and-viewer.html |
| 结果页签与内联结果 | 查询结果默认在 Database Output 的 Result 页签打开；可设置在控制台编辑区内联显示；查询前注释中的文本可作为结果页签标题。 | Database Output Result 页签；控制台内联结果窗格；Settings \| Database \| Query Execution \| Output and Results | https://www.jetbrains.com/help/datagrip/viewing-query-results.html |
| 视图模式 | Table 为默认网格；Tree 以键值表展开子节点，适合 JSON 和数组数据；Text 按提取器格式显示纯文本；Transpose 行列转置，可与其他模式叠加。 | 数据编辑器工具栏 View as | https://www.jetbrains.com/help/datagrip/tables-view-data.html |
| 本地与快速筛选 | 工具栏开启本地筛选后在列头取值列表中勾选过滤；单元格右键 Filter by 生成 IS NULL、=、<>、LIKE 等条件；WHERE 字段手写条件；Ctrl+F 在表内搜索。 | 列头漏斗图标；单元格右键 Filter by；WHERE 字段 | https://www.jetbrains.com/help/datagrip/tables-filter.html |
| 数据排序 | 点列头排序图标默认发 ORDER BY（服务端排序，仅库对象数据可用）；在 Show Options Menu 关闭 Sort via ORDER BY 后走客户端排序；Alt+点击叠加多列排序；ORDER BY 字段手写排序。 | 列头排序图标；ORDER BY 字段 | https://www.jetbrains.com/help/datagrip/tables-sort.html |
| 行操作 | Add Row（Alt+Insert）新增行，Delete Row（Ctrl+Y）删除行，Clone Row（Ctrl+D）复制行到表尾；表右键 Object Actions \| Truncate 清空整表；可粘贴外部 CSV 行。 | 网格工具栏；行右键；表右键 Object Actions | https://www.jetbrains.com/help/datagrip/rows.html |
| 单元格与默认值 | 双击单元格编辑；Shift+Enter 打开独立值编辑器；Set DEFAULT（Ctrl+Alt+D）、置 NULL（Ctrl+Alt+N）、Generate UUID；Record View 侧面板按单行编辑。 | 单元格右键；Value editor；Record View 侧面板 | https://www.jetbrains.com/help/datagrip/cells.html |
| 编辑器内复制粘贴 | 在网格内多选复制后贴到其他位置；从外部来源复制的 CSV 等格式内容由提取器识别后贴入网格。 | 网格 Ctrl+C / Ctrl+V | https://www.jetbrains.com/help/datagrip/update-data-in-data-editor.html |
| 数据对比 | 选中两张表后 Tools \| Compare Data；Tolerance 设定允许差异的列数，Detect column insertion 识别列插入；差异行列高亮。 | Database Explorer 选中两对象右键 Tools \| Compare Data | https://www.jetbrains.com/help/datagrip/compare-data.html |
| 数据查看器设置 | 配置筛选历史长度、排序方式（是否走 ORDER BY）、按数字主键排序方向、叠加排序的按键方式。 | Settings \| Database \| Data Editor and Viewer | https://www.jetbrains.com/help/datagrip/settings-tools-database-data-views.html |
| CSV 格式模板 | 内置 CSV、TSV、Pipe-separated 格式；可新增格式，配置值分隔符、行分隔符、空值文本、引号方式、表头标志，右侧预览前 10 条。 | Settings \| Database \| CSV Formats | https://www.jetbrains.com/help/datagrip/settings-tools-database-csv-formats.html |
| DSV 文件表格编辑 | CSV/TSV 等分隔文件左下角 Text/Data 页签切换文本与表格视图；右键 Edit as Table，在 Configure CSV 中配置解析参数。 | 文件编辑器左下角 Text / Data 页签；工具栏 Edit as Table 图标 | https://www.jetbrains.com/help/datagrip/editing-csv-and-tsv-files.html |

## 7. SQL 代码编辑器（Code editor）

来源页：[Code editor](https://www.jetbrains.com/help/datagrip/code-editor.html)、[Editor basics](https://www.jetbrains.com/help/datagrip/using-code-editor.html)、[Multiple cursors and selection ranges](https://www.jetbrains.com/help/datagrip/multicursor.html)、[Editor gutter](https://www.jetbrains.com/help/datagrip/editor-gutter.html)、[Code structure](https://www.jetbrains.com/help/datagrip/code-structure.html)、[Code Folding](https://www.jetbrains.com/help/datagrip/code-folding-settings.html)、[Editor（设置）](https://www.jetbrains.com/help/datagrip/settings-editor.html)、[Inlay Hints](https://www.jetbrains.com/help/datagrip/inlay-hints.html)、[Sticky lines](https://www.jetbrains.com/help/datagrip/sticky-lines.html)、[Editor Tabs](https://www.jetbrains.com/help/datagrip/settings-editor-tabs.html)、[Language and reference injections](https://www.jetbrains.com/help/datagrip/using-language-injections.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 编辑器基础操作 | Esc 从任意窗口回到活动编辑器；Ctrl+Tab 切换已打开文件和工具窗口；点击面包屑导航到对应代码元素；页签可配置打开位置。 | 代码编辑器；面包屑；Ctrl+Tab 切换器 | https://www.jetbrains.com/help/datagrip/using-code-editor.html |
| 多光标与选择范围 | Alt+J 依次选中下一处大小写匹配的词或范围，Ctrl+Alt+Shift+J 选中文档内全部匹配；每个选择范围带独立光标，可一次性替换多处。 | 编辑器内 Alt+J / Ctrl+Alt+Shift+J | https://www.jetbrains.com/help/datagrip/multicursor.html |
| 编辑器 gutter | gutter 显示行号、书签、断点、运行标记等动作图标；可在设置中按类别显隐；gutter 右键添加匿名书签或助记书签。 | 编辑器左侧 gutter；Settings \| Editor \| General \| Gutter Icons | https://www.jetbrains.com/help/datagrip/editor-gutter.html |
| 结构视图 | Ctrl+F12 打开结构弹窗，按 CamelHumps 输入收窄条目并跳转；Alt+07 打开 Structure 工具窗口，可按 DDL、DML、Select 等分类过滤。 | Navigate \| File Structure（Ctrl+F12）；View \| Tool Windows \| Structure（Alt+07） | https://www.jetbrains.com/help/datagrip/code-structure.html |
| 代码折叠 | 配置折叠箭头显隐方式，以及文件首次打开时默认折叠的代码片段类型。 | Settings \| Editor \| General \| Code Folding | https://www.jetbrains.com/help/datagrip/code-folding-settings.html |
| 编辑器设置总览 | Settings \| Editor 下分 General、Code Editing、Font、Color Scheme、Code Style、Inspections、Templates、Encodings、Live Templates、Inlay Hints、Intentions、Language Injections、Spelling、TODO 等子项。 | File \| Settings（Ctrl+Alt+S）\| Editor | https://www.jetbrains.com/help/datagrip/settings-editor.html |
| 内联提示 | 在 INSERT 值、SELECT 表达式、星号引用中显示对应列名提示，便于核对列顺序；提示仅在查询控制台生效，语言注入场景不生效。 | 编辑器内联标记；Settings \| Editor \| Inlay Hints | https://www.jetbrains.com/help/datagrip/inlay-hints.html |
| Sticky lines | 滚动文件时父语句钉在编辑器顶部保留上下文，点击钉住行可跳回对应语句；默认最多 5 行，可按语言禁用。 | 编辑器顶部钉住行；Settings \| Editor \| General \| Sticky Lines | https://www.jetbrains.com/help/datagrip/sticky-lines.html |
| 页签策略 | 配置编辑器页签位置、页签数量上限、超限时关闭未改动/最少使用页签、关闭当前页签后激活哪个页签。 | Settings \| Editor \| General \| Editor Tabs | https://www.jetbrains.com/help/datagrip/settings-editor-tabs.html |
| 语言注入 | 在字符串字面量、标签或属性中临时注入 SQL、HTML、RegExp 等语言并获得对应辅助；用注入注释标注持久片段；引用注入可把字面量当作实体引用。 | 编辑器内 Alt+Enter \| Inject language or reference；Settings \| Editor \| Intentions | https://www.jetbrains.com/help/datagrip/using-language-injections.html |

## 8. 代码补全与代码模板（Code completion）

来源页：[Code completion](https://www.jetbrains.com/help/datagrip/auto-completing-code.html)、[Advanced completion](https://www.jetbrains.com/help/datagrip/advanced-code-completion.html)、[Full Line code completion](https://www.jetbrains.com/help/datagrip/full-line-code-completion.html)、[Postfix completion](https://www.jetbrains.com/help/datagrip/postfix-code-completion.html)、[Code Completion（设置）](https://www.jetbrains.com/help/datagrip/settings-code-completion.html)、[Postfix Completion（设置）](https://www.jetbrains.com/help/datagrip/settings-postfix-completion.html)、[Live templates](https://www.jetbrains.com/help/datagrip/using-live-templates.html)、[Create live templates](https://www.jetbrains.com/help/datagrip/creating-and-editing-live-templates.html)、[Context live templates](https://www.jetbrains.com/help/datagrip/context-live-templates.html)、[Live template variables](https://www.jetbrains.com/help/datagrip/template-variables.html)、[Macros](https://www.jetbrains.com/help/datagrip/using-macros-in-the-editor.html)、[Built-in IDE macros](https://www.jetbrains.com/help/datagrip/built-in-macros.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 基础补全 | Ctrl+Space 在可见作用域内补全语句、数据库对象名、参数和关键字，按上下文给出可达建议。 | 编辑器 Ctrl+Space | https://www.jetbrains.com/help/datagrip/auto-completing-code.html |
| 高级与类型匹配补全 | Ctrl+Shift+Space 按类型过滤，只显示当前上下文适用的建议；Hippie 补全从当前已打开文件的可见文本中补全任意词。 | 编辑器 Ctrl+Shift+Space | https://www.jetbrains.com/help/datagrip/advanced-code-completion.html |
| 全句补全 | 基于语言模型生成单行或多行建议，Tab 接受；可开关多行建议、内联与弹窗补全同步，并选择启用语言。 | 编辑器内联建议；Settings \| Editor \| General \| Code Completion \| Inline | https://www.jetbrains.com/help/datagrip/full-line-code-completion.html |
| 后缀补全 | 表达式后输入点号和后缀，按 Tab 把表达式转换为其他句式；Ctrl+J 查看当前上下文适用的全部后缀模板，模板可复制、启用、禁用。 | 编辑器表达式后；Ctrl+J | https://www.jetbrains.com/help/datagrip/postfix-code-completion.html |
| 补全弹窗设置 | 配置大小写匹配方式、建议按字母序还是相关度排序、输入时是否自动显示建议。 | Settings \| Editor \| General \| Code Completion \| Popup | https://www.jetbrains.com/help/datagrip/settings-code-completion.html |
| 后缀补全设置 | 总开关后缀转换；选择展开模板的按键（Tab、Enter、Space）；管理内置与用户后缀模板。 | Settings \| Editor \| Postfix Completion | https://www.jetbrains.com/help/datagrip/settings-postfix-completion.html |
| 实时代码模板 | 输入缩写按 Tab 展开 SELECT、CREATE TABLE、UPDATE 等常见 SQL 片段；Tab/Shift+Tab 在模板变量间跳转；Ctrl+J 调出模板列表。 | 编辑器输入缩写；Ctrl+J | https://www.jetbrains.com/help/datagrip/using-live-templates.html |
| 自定义 Live Template | 在设置中新建模板，模板文本用 `$VAR$` 声明变量；Edit Variables 配置表达式、默认值和 Skip if defined。 | Settings \| Editor \| Live Templates | https://www.jetbrains.com/help/datagrip/creating-and-editing-live-templates.html |
| 上下文 Live Template | 从 Database Explorer 右键触发，按数据源和表上下文生成语句；模板变量使用 `dbObjectName`、`dbColumns` 表达式，作用于 Any SQL Statement 上下文。 | Database Explorer 右键上下文菜单 | https://www.jetbrains.com/help/datagrip/context-live-templates.html |
| 模板变量 | 模板内用 `$VAR$` 声明变量，表达式可含字符串常量、其他变量和预定义函数；`$$` 输出美元符而不被当作变量声明。 | Live Template 模板文本；Edit Variables 对话框 | https://www.jetbrains.com/help/datagrip/template-variables.html |
| 编辑器宏 | 录制、命名、回放重复执行的编辑器操作并可分配快捷键；内置宏提供 `$PROJECT_DIR$`、`$FILE$`、`$ClipboardContent$`、`$ColumnNumber$` 等占位值。 | Find Action（Ctrl+Shift+A）\| Edit Macros | https://www.jetbrains.com/help/datagrip/using-macros-in-the-editor.html |

## 9. 代码检查、意图动作与格式化（Code inspections）

来源页：[Code inspections](https://www.jetbrains.com/help/datagrip/code-inspection.html)、[Inspections（设置）](https://www.jetbrains.com/help/datagrip/inspections-settings.html)、[Change inspection severity](https://www.jetbrains.com/help/datagrip/configuring-inspection-severities.html)、[Disabling and enabling inspections](https://www.jetbrains.com/help/datagrip/disabling-and-enabling-inspections.html)、[Intention actions](https://www.jetbrains.com/help/datagrip/intention-actions.html)、[Reformat and rearrange code](https://www.jetbrains.com/help/datagrip/reformat-and-rearrange-code.html)、[Code style](https://www.jetbrains.com/help/datagrip/configuring-code-style.html)、[Code Style. SQL](https://www.jetbrains.com/help/datagrip/settings-code-style-sql.html)、[Inspections in DataGrip](https://www.jetbrains.com/help/datagrip/datagrip-inspections.html)、[Run inspections](https://www.jetbrains.com/help/datagrip/running-inspections.html)、[Generate code](https://www.jetbrains.com/help/datagrip/generating-code.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 代码检查 | 编辑器实时告警异常代码、死代码、拼写问题；例如对缺 WHERE 条件的 DELETE、UPDATE 给出提示。 | 编辑器高亮；Problems 工具窗口 | https://www.jetbrains.com/help/datagrip/code-inspection.html |
| 检查配置 | 选择检查配置文件（Profile），为单项检查设置严重级别（Inspection severity）和生效文件范围（Scopes）；被修改过的检查以蓝色标记。 | Settings \| Editor \| Inspections | https://www.jetbrains.com/help/datagrip/inspections-settings.html |
| 严重级别 | 从 Error、Warning、Weak Warning、Server Problem、Typo、Consideration 等级别中选择；可 Edit Severities 新建级别，并配置编辑器高亮样式。 | Settings \| Editor \| Inspections \| Severity | https://www.jetbrains.com/help/datagrip/configuring-inspection-severities.html |
| 启用与禁用检查 | 在设置页取消勾选禁用；编辑器 Alt+Enter 可禁用当前触发的检查；Problems 工具窗口 Inspection Results 页签右键 Disable inspection。 | Settings \| Editor \| Inspections；编辑器 Alt+Enter；Problems 工具窗口 | https://www.jetbrains.com/help/datagrip/disabling-and-enabling-inspections.html |
| 意图动作 | Alt+Enter 调出黄色或红色灯泡建议，覆盖错误修复、警告处理和优化建议；知道如何修复时直接选对应快速修复。 | 编辑器告警旁灯泡；Alt+Enter；Settings \| Editor \| Intentions | https://www.jetbrains.com/help/datagrip/intention-actions.html |
| 批量运行检查 | Find Action 调 Inspect code，选择 Whole project、Uncommitted files、单个文件或自定义 scope 与检查配置文件，分析结果在专用工具窗口展示。 | Find Action（Ctrl+Shift+A）\| Inspect code；Problems 工具窗口 | https://www.jetbrains.com/help/datagrip/running-inspections.html |
| 检查清单 | Inspections in DataGrip 章节按语言分组列出全部检查项链接，每项均可禁用、抑制或调整严重级别。 | 文档章节索引 | https://www.jetbrains.com/help/datagrip/datagrip-inspections.html |
| 重新格式化 | Code \| Reformat Code 对选区、整文件、文件组或目录重排缩进、换行、大小写与空白；遵循当前代码样式方案或 .editorconfig；可触发 Code Cleanup。 | Code \| Reformat Code（Ctrl+Alt+L） | https://www.jetbrains.com/help/datagrip/reformat-and-rearrange-code.html |
| 代码样式方案 | Project scheme 仅作用于当前项目并随 VCS 共享；Default scheme 为 IDE 级，作用于所有选用该方案的项目，不随 VCS 共享。 | Settings \| Editor \| Code Style | https://www.jetbrains.com/help/datagrip/configuring-code-style.html |
| SQL 代码样式 | 按方言（Generic、MySQL/MariaDB、Oracle、PostgreSQL、SQLite 等）分别配置 Case、Queries、DDL 等子页的大小写、查询结构和 DDL 结构规则。 | Settings \| Editor \| Code Style \| SQL | https://www.jetbrains.com/help/datagrip/settings-code-style-sql.html |
| 生成代码 | Code \| Generate 生成 function、procedure、index、rule、trigger、view、materialized view、schema、database、role、user、sequence、enum、domain 等数据库实体；文件与代码模板在 File and Code Templates 设置。 | Code \| Generate（Alt+Insert） | https://www.jetbrains.com/help/datagrip/generating-code.html |

## 10. 代码重构（Code refactoring）

来源页：[Code refactoring](https://www.jetbrains.com/help/datagrip/refactoring-source-code.html)、[Rename dialogs](https://www.jetbrains.com/help/datagrip/rename-dialogs.html)、[Rename dialog for a table or column](https://www.jetbrains.com/help/datagrip/rename-dialog-for-a-table-or-column.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 重命名数据库对象 | Shift+F6 重命名表、列、例程等对象，并同步更新脚本和对象源码中的引用。 | 对象右键 Object Actions \| Rename…（Shift+F6） | https://www.jetbrains.com/help/datagrip/refactoring-source-code.html |
| 重命名范围选项 | 重命名表或列时可选 Search in loaded sources、Search for text occurrences、Search in comments and strings，分别控制已下载对象源码、非源文件文本、注释与字符串字面量中的用法是否一并修改。 | Rename 对话框 | https://www.jetbrains.com/help/datagrip/rename-dialog-for-a-table-or-column.html |
| 重命名对话框分类 | 重命名对象按表/列、文件、目录分别有对应对话框；文件与目录对话框选项与表列对话框不同。 | Rename 对话框索引页 | https://www.jetbrains.com/help/datagrip/rename-dialogs.html |
| 内联重命名 | 在编辑器中直接改名，通过 gutter 图标或 Alt+Enter 应用，用于轻量改名。 | 编辑器内联编辑；gutter 重命名图标 | https://www.jetbrains.com/help/datagrip/refactoring-source-code.html |
| 提取变量 | 把选中的表达式片段抽成变量，简化嵌套复杂的查询。 | Refactor \| Introduce Variable（Ctrl+Alt+V） | https://www.jetbrains.com/help/datagrip/refactoring-source-code.html |
| 子查询转 CTE | 把选中的子查询提取为公用表表达式（WITH 子句），拆分多层嵌套查询。 | 右键 Refactor \| Subquery as CTE；Find 工具窗口重构预览 | https://www.jetbrains.com/help/datagrip/refactoring-source-code.html |

## 11. 搜索与导航（Search in DataGrip）

来源页：[Search in DataGrip](https://www.jetbrains.com/help/datagrip/search-in-ide.html)、[Find tool window](https://www.jetbrains.com/help/datagrip/find-tool-window.html)、[Find Usages](https://www.jetbrains.com/help/datagrip/find-usages-dialog.html)、[Search for usages](https://www.jetbrains.com/help/datagrip/find-highlight-usages.html)、[Full-text search in databases](https://www.jetbrains.com/help/datagrip/full-text-search-for-databases.html)、[Search for a target within a file](https://www.jetbrains.com/help/datagrip/finding-and-replacing-text-in-file.html)、[Search and replace content in files](https://www.jetbrains.com/help/datagrip/finding-and-replacing-text-in-project.html)、[Structural search and replace](https://www.jetbrains.com/help/datagrip/structural-search-and-replace.html)、[Database object and file navigation](https://www.jetbrains.com/help/datagrip/database-object-and-file-navigation.html)、[Navigation](https://www.jetbrains.com/help/datagrip/code-editor-navigation.html)、[Definition and type definition](https://www.jetbrains.com/help/datagrip/viewing-definition.html)、[Documentation tool window](https://www.jetbrains.com/help/datagrip/documentation-tool-window.html)、[Recent files and changes](https://www.jetbrains.com/help/datagrip/recent-files-and-changes.html)、[Bookmarks](https://www.jetbrains.com/help/datagrip/bookmarks.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| Search Everywhere | 双击 Shift 在同一入口搜索数据库对象、文件、符号、动作和文本，支持同义词匹配，分多个页签。 | Navigate \| Search Everywhere；双击 Shift | https://www.jetbrains.com/help/datagrip/search-in-ide.html |
| Find 工具窗口 | 汇总 Find in Files、Find Usages、Structural search、Refactoring Preview、数据源/表/列用法等搜索结果；可配置每次搜索开独立页签。 | View \| Tool Windows \| Find（Alt+03） | https://www.jetbrains.com/help/datagrip/find-tool-window.html |
| 查找用法对话框 | 配置文本用法、搜索范围（Scope）、单条用法是否跳过结果页、结果是否开新页签；结果展示在 Find 工具窗口。 | Edit \| Find Usages \| Find Usages Settings（Ctrl+Alt+Shift+F7） | https://www.jetbrains.com/help/datagrip/find-usages-dialog.html |
| 文件内高亮用法 | 光标位于符号上时自动高亮文件内全部用法；Ctrl+Shift+F7 手动高亮，F3/Shift+F3 在高亮项间跳转；Ctrl+F7 在文件内查找用法。 | 编辑器内 Ctrl+F7 / Ctrl+Shift+F7 | https://www.jetbrains.com/help/datagrip/find-highlight-usages.html |
| 数据库全文检索 | 在选中的库、schema 或单表范围内按值搜索数据行；结果在 Find 工具窗口，双击打开对应数据库对象。 | 树节点右键 Tools \| Full-Text Search（Ctrl+Alt+Shift+F） | https://www.jetbrains.com/help/datagrip/full-text-search-for-databases.html |
| 文件内查找替换 | 在当前文档中查找和替换文本，支持正则、大小写、整词匹配。 | 编辑器 Ctrl+F / Ctrl+R | https://www.jetbrains.com/help/datagrip/finding-and-replacing-text-in-file.html |
| 项目级查找替换 | 在项目范围内查找替换内容，支持多行搜索、历史查询列表，预览区可逐条确认替换。 | Edit \| Find in Files（Ctrl+Shift+F / Ctrl+Shift+R） | https://www.jetbrains.com/help/datagrip/finding-and-replacing-text-in-project.html |
| 结构化搜索替换 | 按 SQL 语法结构模板查找和替换同类语句；变量带修饰符，SQL 保存模板位于 User Defined 节点；结果可逐条或批量替换。 | Edit \| Find \| Replace Structurally；Find 工具窗口 | https://www.jetbrains.com/help/datagrip/structural-search-and-replace.html |
| 对象与文件定位 | Alt+F1 调出 Select In 弹窗，在 Files View、Bookmarks、File Structure、Database Explorer、Navigation Bar、Commit、Web Browser、Reveal in Finder 之间定位当前对象或文件。 | 编辑器内 Alt+F1 | https://www.jetbrains.com/help/datagrip/database-object-and-file-navigation.html |
| 编辑器导航 | Navigate \| Back/Forward 回到上一/下一光标位置；Ctrl+PgUp/PgDn 到编辑器首尾；Ctrl+Shift+Backspace 回到上次编辑位置；Ctrl+Shift+M 在配对括号间跳转。 | Navigate 菜单；编辑器快捷键 | https://www.jetbrains.com/help/datagrip/code-editor-navigation.html |
| 定义与类型定义 | Ctrl+Shift+I 查看符号 Quick Definition；按住 Ctrl 悬停以链接 tooltip 预览；可 Open in Find Tool Window 或 Edit Source（F4）打开源码编辑。 | 编辑器内 Ctrl+Shift+I；Ctrl 悬停 | https://www.jetbrains.com/help/datagrip/viewing-definition.html |
| 快速文档 | Ctrl+Q 在弹窗查看代码元素、数据库对象、单元格值等内部文档；再按一次 Ctrl+Q 打开 Documentation 工具窗口，可设置鼠标移动即显示。 | View \| Tool Windows \| Documentation；Ctrl+Q | https://www.jetbrains.com/help/datagrip/documentation-tool-window.html |
| 最近文件与最近改动 | Ctrl+E 调出 Recent Files，可只看最近编辑的文件；View \| Recent Changes 在 Local History 窗口查看本地或外部改动的 diff，必要时回滚。 | Ctrl+E；View \| Recent Changes（Alt+Shift+C） | https://www.jetbrains.com/help/datagrip/recent-files-and-changes.html |
| 书签 | 匿名书签数量不限；助记书签分配数字 0–9 或字母 A–Z；可把匿名书签转为助记书签并加描述，在 Bookmarks 工具窗口统一管理。 | 编辑器 gutter 右键；F11 / Ctrl+F11；View \| Tool Windows \| Bookmarks | https://www.jetbrains.com/help/datagrip/bookmarks.html |

## 12. 查询执行、结果与执行计划（Query execution）

来源页：[Run queries](https://www.jetbrains.com/help/datagrip/run-a-query.html)、[Query execution](https://www.jetbrains.com/help/datagrip/query-execution.html)、[Query execution plan](https://www.jetbrains.com/help/datagrip/query-execution-plan.html)、[Database Output tool window](https://www.jetbrains.com/help/datagrip/database-output-tool-window.html)、[Output and Results（设置）](https://www.jetbrains.com/help/datagrip/output-and-results.html)、[Query results](https://www.jetbrains.com/help/datagrip/viewing-query-results.html)、[Find recent queries and files](https://www.jetbrains.com/help/datagrip/find-recent-queries-and-files.html)、[Run/debug configurations](https://www.jetbrains.com/help/datagrip/run-debug-configuration.html)、[User Parameters（设置）](https://www.jetbrains.com/help/datagrip/settings-tools-database-user-parameters.html)、[Store your queries](https://www.jetbrains.com/help/datagrip/store-your-queries.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 运行查询 | 在控制台 Execute，多语句时选择执行当前语句还是全部语句；支持跨数据库查询的特殊语法。 | 控制台工具栏 Execute（Ctrl+Enter） | https://www.jetbrains.com/help/datagrip/run-a-query.html |
| 查询执行设置 | 配置光标在语句内/外、有选区时分别执行的脚本范围、脚本拆分方式、执行前参数复核、不安全查询警告等。 | Settings \| Database \| Query Execution | https://www.jetbrains.com/help/datagrip/query-execution.html |
| 执行计划 | Explain Plan 只生成计划；Explain Analyse 实际执行并给出毫秒级运行统计（仅支持该能力的数据库）；Query Plan 页签提供 Operation Tree 与 Flame Graph（Total Cost、Startup Cost）。 | 工具栏 Explain Plan；Services/Database Output 工具窗口 Query Plan 页签 | https://www.jetbrains.com/help/datagrip/query-execution-plan.html |
| Database Output 窗口 | 汇总 Output 消息日志、Result 结果集和 Query Plan；在控制台与 SQL 文件结果间切换，可把结果集开到独立编辑器页签；可切换到 Services 工具窗口展示。 | View \| Tool Windows \| Database Output | https://www.jetbrains.com/help/datagrip/database-output-tool-window.html |
| 输出与结果设置 | 配置是否显示查询时间戳、结果显示位置（编辑器内或 Services 窗口）、是否由查询前注释生成结果页签标题及其符号组合、Services 窗口聚焦与页签行为。 | Settings \| Database \| Query Execution \| Output and Results | https://www.jetbrains.com/help/datagrip/output-and-results.html |
| 结果页签与查询日志 | 注释文本作为结果页签标题；Output 页查看用户查询和内部查询的运行日志。 | Database Output Result / Output 页签 | https://www.jetbrains.com/help/datagrip/viewing-query-results.html |
| 查询历史 | 浏览当前数据源已运行过的全部查询，对话框内可文本搜索，双击把查询贴回编辑器；同时可找回误关闭的文件页签。 | 控制台工具栏 Browse Query History（Ctrl+Alt+E）；Ctrl+E Recent Files | https://www.jetbrains.com/help/datagrip/find-recent-queries-and-files.html |
| 运行/调试配置 | 临时配置由 Run `<item>` 上下文菜单生成（最多保留 5 个，旧的自动删除）；永久配置由模板创建或保存临时配置生成；Database Script 配置选择目标数据源/schema。 | Run \| Edit Configurations；运行配置选择器 | https://www.jetbrains.com/help/datagrip/run-debug-configuration.html |
| 用户参数 | 语句中 `?69`、`%xyz`、`${value}`、`$(param)` 等占位按正则识别为命名参数，执行前录入取值；参数模式与作用域可在设置中维护。 | 工具栏 View Parameters；Settings \| Database \| User Parameters | https://www.jetbrains.com/help/datagrip/settings-tools-database-user-parameters.html |
| 保存常用查询 | 文档列出多种保存常用查询的方式：把 SELECT 语句存为虚拟视图常驻 Database Explorer；把常用语句存入 SQL Live Template，之后以缩写展开复用。 | schema 右键 New \| Virtual View；Settings \| Editor \| Live Templates | https://www.jetbrains.com/help/datagrip/store-your-queries.html |

## 13. 调试（Debugging）

来源页：[Debugging](https://www.jetbrains.com/help/datagrip/debugging-code.html)、[Breakpoints](https://www.jetbrains.com/help/datagrip/using-breakpoints.html)、[Step through the program](https://www.jetbrains.com/help/datagrip/stepping-through-the-program.html)、[Examine suspended program](https://www.jetbrains.com/help/datagrip/examining-suspended-program.html)、[Debug tool window](https://www.jetbrains.com/help/datagrip/debug-tool-window.html)、[Debugger（设置）](https://www.jetbrains.com/help/datagrip/settings-debugger.html)、[Debugging in Kubernetes](https://www.jetbrains.com/help/datagrip/debugging-in-kubernetes.html)

> 官方文档注明：数据库调试功能仅支持 Oracle 数据库。

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| PL/SQL 程序调试 | 通过匿名块调用过程、包、函数并下断点调试，排查存储例程逻辑；文档注明仅 Oracle 支持。 | 例程双击打开；Execute Routine 对话框；Debug | https://www.jetbrains.com/help/datagrip/debugging-code.html |
| 断点 | Ctrl+F8 切换行断点；Ctrl+Shift+F8 编辑断点属性；右键 Enabled 可临时禁用而保留参数；文件经 VCS 或外部编辑器改动后行号变化，断点随移。 | 编辑器行槽；Ctrl+F8 / Ctrl+Shift+F8 | https://www.jetbrains.com/help/datagrip/using-breakpoints.html |
| 步进控制 | F7 Step Into 进入被调用方法内部，F8 Step Over 跳过调用，Shift+F8 Step Out 回到调用方；F9 Resume Program 继续运行。 | 调试工具栏；F7 / F8 / Shift+F8 / F9 | https://www.jetbrains.com/help/datagrip/stepping-through-the-program.html |
| 挂起时检查 | 程序挂起后在 Frames 查看调用栈、Variables 查看和修改当前上下文变量、Watches 管理监视表达式、Console 查看程序输出、Threads 查看活动线程。 | Debug 工具窗口各页签 | https://www.jetbrains.com/help/datagrip/examining-suspended-program.html |
| Debug 工具窗口 | 每个调试会话显示 Frames、Variables、Watches、Console、Threads 页签；误关后从主菜单重新打开。 | View \| Tool Windows \| Debug（Alt+05） | https://www.jetbrains.com/help/datagrip/debug-tool-window.html |
| 调试器设置 | 配置命中断点时是否激活调试窗口、是否聚焦编辑器中的断点行、程序终止后是否隐藏窗口、执行点是否居中、点击行号是否 Run to cursor、断点移除方式。 | Settings \| Build, Execution, Deployment \| Debugger | https://www.jetbrains.com/help/datagrip/settings-debugger.html |
| Kubernetes 调试 | 支持临时容器（ephemeral containers，底层执行 `kubectl debug`）挂载到运行中的 Pod 执行诊断命令，以及 Telepresence 远程调试，不重启 Pod 排查环境问题。 | Kubernetes 相关工具入口 | https://www.jetbrains.com/help/datagrip/debugging-in-kubernetes.html |

## 14. 版本控制集成（Version control）

来源页：[Version control](https://www.jetbrains.com/help/datagrip/version-control-integration.html)、[Version control integration support](https://www.jetbrains.com/help/datagrip/enabling-version-control.html)、[Git](https://www.jetbrains.com/help/datagrip/using-git-integration.html)、[Commit and push changes to Git repository](https://www.jetbrains.com/help/datagrip/commit-and-push-changes.html)、[Commit（设置）](https://www.jetbrains.com/help/datagrip/commit-dialog.html)、[Manage Git branches](https://www.jetbrains.com/help/datagrip/manage-branches.html)、[Group changes into changelists](https://www.jetbrains.com/help/datagrip/managing-changelists.html)、[Shelve or stash changes](https://www.jetbrains.com/help/datagrip/shelving-and-unshelving-changes.html)、[Resolve Git conflicts](https://www.jetbrains.com/help/datagrip/resolve-conflicts.html)、[Local History](https://www.jetbrains.com/help/datagrip/local-history.html)、[Review incoming GitHub pull requests](https://www.jetbrains.com/help/datagrip/work-with-github-pull-requests.html)、[Review incoming GitLab merge requests](https://www.jetbrains.com/help/datagrip/work-with-gitlab-merge-requests.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 启用 VCS | 把项目目录关联到 Git 等版本控制系统；目录映射列表只显示已启用对应插件的 VCS。 | Settings \| Version Control \| Directory Mappings；VCS \| Enable VCS | https://www.jetbrains.com/help/datagrip/enabling-version-control.html |
| Git 集成能力 | 覆盖仓库初始化与克隆、worktree、fetch/pull/update、commit/push、merge/rebase/cherry-pick、冲突解决、文件跟踪、撤销改动、shelve/stash、历史调查等 Git 日常操作。 | Git 菜单；Commit 工具窗口；Git 工具窗口 | https://www.jetbrains.com/help/datagrip/using-git-integration.html |
| 暂存与提交推送 | Commit 工具窗口整文件暂存（Ctrl+Alt+A），gutter 改动块可单块 Stage；三向 Diff Viewer 可暂存单块或单行；提交后可一并推送。 | Commit 工具窗口（Alt+00）；编辑器 gutter 改动标记 | https://www.jetbrains.com/help/datagrip/commit-and-push-changes.html |
| 提交选项设置 | 配置是否自动带上次提交信息、提交信息检查项、提交前 Cleanup、提交后高级检查、匹配过滤条件的 TODO 项。 | Settings \| Version Control \| Commit | https://www.jetbrains.com/help/datagrip/commit-dialog.html |
| 分支管理 | VCS widget 或 Git 工具窗口 Branches 页签新建、检出、合并、变基分支；远端分支先 Fetch 补全列表；支持 Rebase onto Remote。 | VCS widget；Git 工具窗口 Branches | https://www.jetbrains.com/help/datagrip/manage-branches.html |
| 变更列表 | Changes 视图中把改动归入不同 changelist；Set Active Changelist 后新改动自动进入；Move to Another Changelist 跨列表移动并可带注释。 | Commit 工具窗口 Changes 视图；Alt+Shift+M | https://www.jetbrains.com/help/datagrip/managing-changelists.html |
| Shelve 与 stash | 把未完成改动放入 Shelf 临时收起以便切换任务；Unshelve（Ctrl+Shift+U）恢复；Delete 丢弃；Already Unshelved 开启后可 Restore 复用已恢复的改动。 | Commit 工具窗口 Shelf 页签 | https://www.jetbrains.com/help/datagrip/shelving-and-unshelving-changes.html |
| 冲突解决 | 合并冲突在 Diff Viewer 中解决；CRLF 行分隔符警告可选 Commit As Is 或 Fix and Commit；Log 页可复盘某次合并提交的冲突处理。 | 冲突解决对话框；Git 工具窗口 Log 页 | https://www.jetbrains.com/help/datagrip/resolve-conflicts.html |
| 本地历史 | Local History 记录文件本地修订，右键 Show History 按时间戳列出版本，diff 视图可整文件回退或复制取回特定代码片段。 | 编辑器右键 Local History \| Show History | https://www.jetbrains.com/help/datagrip/local-history.html |
| GitHub PR 评审 | 查看入站 Pull Request，在 diff 上行内评论或写建议、@提及用户、上下跳转评论；Submit 选 Approve、Request changes 或 Comment。 | PR 详情页签；VCS widget Submit Review | https://www.jetbrains.com/help/datagrip/work-with-github-pull-requests.html |
| GitLab MR 评审 | 查看入站 Merge Request，时间线页写高层评论；Submit Review 选 Approve 或 Submit；在 linked worktree 评审后可勾选删除 worktree。 | MR 详情页签；Submit Review | https://www.jetbrains.com/help/datagrip/work-with-gitlab-merge-requests.html |

## 15. 导出与导入（Export and import）

来源页：[Export and import](https://www.jetbrains.com/help/datagrip/exporting-and-importing-data.html)、[Export](https://www.jetbrains.com/help/datagrip/export-data.html)、[Data extractors](https://www.jetbrains.com/help/datagrip/data-extractors.html)、[Import](https://www.jetbrains.com/help/datagrip/import-data.html)、[Import from Excel files](https://www.jetbrains.com/help/datagrip/import-from-excel-files.html)、[Import SQL dump files](https://www.jetbrains.com/help/datagrip/import-sql-dump-files.html)、[Data loaders](https://www.jetbrains.com/help/datagrip/data-loaders.html)、[Print files](https://www.jetbrains.com/help/datagrip/print.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 导出数据 | 工具栏 Export Data 把表或结果集导到文件或剪贴板；Export Table to Clipboard 走当前提取器格式；Copy（Ctrl+C）仅复制当前页选区，全页可先 Ctrl+A 再复制。 | 数据编辑器工具栏 Export Data；单元格右键 Export Table to Clipboard | https://www.jetbrains.com/help/datagrip/export-data.html |
| 数据提取器 | 内置 TSV、CSV、JSON、SQL 等格式；可基于 DSV 自建格式，配置行/表头分隔符、空值文本、引号方式等，建好后在导出下拉中选用。 | 网格工具栏 Data extractor 列表；Configure CSV Formats | https://www.jetbrains.com/help/datagrip/data-extractors.html |
| 导入分隔文件 | 右键 Import/Export \| Import Data from File(s) 选 CSV 等文件；Import 对话框 Mapping 树选目标 schema/表，配置列类型、首行表头；也可把 CSV 从 Files 拖进 Database Explorer。 | 树节点右键 Import/Export；Import 对话框 Mapping 面板 | https://www.jetbrains.com/help/datagrip/import-data.html |
| Excel 导入 | Loader 选 XLS，在 Mapping 面板映射列名与类型，Data Preview / DDL Preview 核对；可把错误写入文件、不可转换值插 NULL、锁表并禁索引触发器以提速。 | Import 对话框 Source file / Mapping / Data Preview 面板 | https://www.jetbrains.com/help/datagrip/import-from-excel-files.html |
| SQL dump 导入 | 在 Files 工具窗口运行 dump SQL 文件并选择目标数据源/schema；MySQL、PostgreSQL 支持 dump 工具完成全量数据转储恢复。 | Files 工具窗口右键 Run `<file>`（Ctrl+Shift+F10）；Edit Configuration 对话框 | https://www.jetbrains.com/help/datagrip/import-sql-dump-files.html |
| 数据加载器 | 表格文件读入库，同时在数据编辑器中以只读表格视图展示；支持 Excel（.xlsx/.xls）、JSON、Parquet、Shapefile，JSON 默认禁用。 | Import 对话框 Loader 下拉；Files 工具窗口 | https://www.jetbrains.com/help/datagrip/data-loaders.html |
| 打印 | File \| Print 选择打印当前文件、编辑器选区或目录全部文件（可含子目录）；Settings、Header and Footer、Advanced 页配置纸张、字体、行号、边框、方向、彩色与语法打印，可另存 PDF。 | File \| Print | https://www.jetbrains.com/help/datagrip/print.html |

## 16. 数据库图表（Database diagrams）

来源页：[Database diagrams](https://www.jetbrains.com/help/datagrip/creating-diagrams.html)、[Diagrams（设置）](https://www.jetbrains.com/help/datagrip/diagrams.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 生成对象关系图 | 为数据源、schema 或表生成 UML/ER 图，图形化展示表结构与表间关联。 | Database Explorer 右键 Diagrams \| Show Diagram（Ctrl+Alt+Shift+U） | https://www.jetbrains.com/help/datagrip/creating-diagrams.html |
| 弹窗图 | 在不打开独立页签的浮层中查看当前对象图表，用于快速浏览关联。 | 右键 Diagrams \| Show Diagram Popup（Ctrl+Alt+U） | https://www.jetbrains.com/help/datagrip/creating-diagrams.html |
| 向图中追加表 | 从 Database Explorer 把额外表拖拽进图画布，把相关对象补充到同一张图。 | 图表画布；Database Explorer 拖拽 | https://www.jetbrains.com/help/datagrip/creating-diagrams.html |
| 图分析 | Analyze Graph 提供两节点路径聚焦、节点邻居、聚类等图分析操作，用于大结构图中定位关联。 | 图表编辑器右键 Analyze Graph | https://www.jetbrains.com/help/datagrip/creating-diagrams.html |
| 图表显示与布局设置 | 配置 Schema Diagram 显示键列、普通列、虚拟外键、注释；Graphical Explain Plan 属性；Show Difference 细节；默认范围、节点样式、长度截断、网格、动画、默认布局与新元素加入时的重排行为。 | Settings \| Tools \| Diagrams | https://www.jetbrains.com/help/datagrip/diagrams.html |

## 17. Schema 对比与迁移（Schema comparison and migration）

来源页：[Schema comparison and migration](https://www.jetbrains.com/help/datagrip/schema-comparison-and-migration.html)、[Compare the data of database objects](https://www.jetbrains.com/help/datagrip/compare-data.html)、[Diff Viewer for files](https://www.jetbrains.com/help/datagrip/differences-viewer.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 结构对比 | 选中两个同类对象（可位于不同服务器）对比 schema 结构差异。 | Database Explorer 选中两对象右键 Compare Structure With（Ctrl+D） | https://www.jetbrains.com/help/datagrip/schema-comparison-and-migration.html |
| 差异查看页签 | Migration 对话框内按 Script Preview、Object Properties Diff、DDL Diff 三种视图查看差异。 | Migration 对话框页签 | https://www.jetbrains.com/help/datagrip/schema-comparison-and-migration.html |
| 迁移脚本生成与执行 | 生成 Origin → Target 的迁移脚本，可勾选排除不需要的改动；核对后直接 Execute，或 Open in New Query Console 先在控制台复核。 | Migration 对话框 Script Preview；Execute / Open in New Query Console | https://www.jetbrains.com/help/datagrip/schema-comparison-and-migration.html |
| 数据对比 | 对表、视图、物化视图做数据对比；Tolerance 设定允许差异的列数，Detect column insertion 检测列插入，差异行列高亮。 | 选中两表右键 Tools \| Compare Data | https://www.jetbrains.com/help/datagrip/compare-data.html |
| 文件 Diff Viewer | 两个文件按 Ctrl+D 打开 Diff Viewer；查看器内支持代码补全和模板，所做修改自动回写文件；支持 Compare With 与 Compare File with Editor。 | Files 工具窗口文件右键 Compare With…（Ctrl+D） | https://www.jetbrains.com/help/datagrip/differences-viewer.html |

## 18. 对象源码修改（Modify source code of database objects）

来源页：[Modify source code of database objects](https://www.jetbrains.com/help/datagrip/modifying-source-code-of-database-objects.html)、[Update source code of database objects](https://www.jetbrains.com/help/datagrip/update-source-code-of-database-objects.html)、[Database Changes tool window](https://www.jetbrains.com/help/datagrip/database-changes-tool-window.html)、[DDL mappings](https://www.jetbrains.com/help/datagrip/ddl-mappings.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 打开对象 DDL | 对触发器、过程、函数、视图等源码存于数据库的对象，打开其 CREATE 脚本直接编辑；表没有存储源码，不在此列。 | 右键 Navigation \| Go to DDL（Ctrl+B） | https://www.jetbrains.com/help/datagrip/modifying-source-code-of-database-objects.html |
| 提交源码改动 | DDL 编辑器点 Submit，在 Object Migration 对话框核对自动生成的迁移脚本后 OK 执行；可在设置中开关有效脚本执行前的预览。 | DDL 编辑器工具栏 Submit；Object Migration 对话框；Settings \| Database \| Other \| Refactoring | https://www.jetbrains.com/help/datagrip/update-source-code-of-database-objects.html |
| Database Changes 窗口 | 按数据源汇总所有未提交的对象源码改动，双击打开 Diff；Submit（Ctrl+K）提交到服务器，Rollback（Ctrl+Alt+Z，Manual 事务模式）回滚。 | View \| Tool Windows \| Database Changes | https://www.jetbrains.com/help/datagrip/database-changes-tool-window.html |
| DDL 映射 | 建立常规数据源与 DDL 数据源之间的映射，选择参与同步的 schema/库；DDL 数据源侧的改动可应用到常规数据源，映射可带注释。 | Data Sources and Drivers 对话框 DDL Mappings | https://www.jetbrains.com/help/datagrip/ddl-mappings.html |

## 19. 设置与外观（Configure DataGrip）

来源页：[Configure DataGrip](https://www.jetbrains.com/help/datagrip/configuring-project-and-ide-settings.html)、[Project settings](https://www.jetbrains.com/help/datagrip/configure-project-settings.html)、[Appearance](https://www.jetbrains.com/help/datagrip/settings-appearance.html)、[User interface themes](https://www.jetbrains.com/help/datagrip/user-interface-themes.html)、[Keymap](https://www.jetbrains.com/help/datagrip/settings-keymap.html)、[Tool windows](https://www.jetbrains.com/help/datagrip/tool-windows.html)、[Arrange tool windows](https://www.jetbrains.com/help/datagrip/manipulating-the-tool-windows.html)、[Plugins](https://www.jetbrains.com/help/datagrip/managing-plugins.html)、[Notifications](https://www.jetbrains.com/help/datagrip/settings-notifications.html)、[Language and region](https://www.jetbrains.com/help/datagrip/language-and-region.html)、[Accessibility](https://www.jetbrains.com/help/datagrip/settings-accessibility.html)、[IDE settings backup and sync](https://www.jetbrains.com/help/datagrip/sharing-your-ide-settings.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| 项目级与全局设置 | 区分只作用于当前项目的设置和对所有项目生效的全局设置；可通过 New Projects Setup 配置新项目默认值；部分全局设置可复制到项目级随 VCS 共享。 | File \| Settings（Ctrl+Alt+S）；Find Action \| New Projects Setup | https://www.jetbrains.com/help/datagrip/configure-project-settings.html |
| 外观主题 | 选择 UI 主题与编辑器配色方案，配置 Zoom、自定义字体、紧凑模式、工具栏项目颜色等整体外观。 | Settings \| Appearance & Behavior \| Appearance | https://www.jetbrains.com/help/datagrip/settings-appearance.html |
| UI 主题列表 | 内置 Islands Dark/Light/Darcula、High Contrast、Dark、Light、Light with Light Header、Darcula；Get More Themes 可从 Marketplace 安装插件主题。 | Settings \| Appearance & Behavior \| Appearance \| Theme | https://www.jetbrains.com/help/datagrip/user-interface-themes.html |
| 按键映射 | 在选定 keymap 中搜索动作并编辑快捷键；预定义 keymap 不可直接改，改动会自动生成可修改副本；可添加键盘或鼠标快捷键、移除现有快捷键。 | Settings \| Keymap | https://www.jetbrains.com/help/datagrip/settings-keymap.html |
| 工具窗口显隐 | 通过 View \| Tool Windows 菜单或对应快捷键打开/关闭工具窗口；Shift+Esc 隐藏当前活动窗口；可一键隐藏全部工具窗口并在需要时恢复。 | View \| Tool Windows；Shift+Esc | https://www.jetbrains.com/help/datagrip/tool-windows.html |
| 工具窗口排列 | 拖拽边框调整尺寸，Ctrl+Alt+Shift+方向键微调，Ctrl+Shift+' 最大化窗口；可在选项菜单中停靠、浮动、置顶；设置中可记住每个工具窗口的自定义尺寸。 | Window \| Active Tool Window；工具窗口选项菜单 | https://www.jetbrains.com/help/datagrip/manipulating-the-tool-windows.html |
| 插件管理 | 从 Marketplace 搜索安装插件，Disable/Enable 已装插件，可从磁盘安装插件、管理仓库与代理；可一次性禁用或启用全部下载插件。 | Settings \| Plugins | https://www.jetbrains.com/help/datagrip/managing-plugins.html |
| 通知 | 按事件类别开关气球通知和系统通知，配置通知位置、Popup type、是否在工具窗口显示、提示音与朗读；当前会话通知始终可在通知窗口查看。 | Settings \| Appearance & Behavior \| Notifications | https://www.jetbrains.com/help/datagrip/settings-notifications.html |
| 语言与区域 | 设置界面语言；Region 影响服务访问 URL、区域化 LLM 提供方和本地代理路由，首次启动可选择，之后可在设置中修改。 | Settings \| Appearance & Behavior \| System Settings \| Language and Region | https://www.jetbrains.com/help/datagrip/language-and-region.html |
| 辅助功能 | 配置 IDE 整体缩放、对比滚动条、红绿色盲校正、屏幕阅读器支持与通知播报等无障碍选项。 | Settings \| Appearance & Behavior \| Accessibility | https://www.jetbrains.com/help/datagrip/settings-accessibility.html |
| 设置备份与同步 | Export Settings / Import Settings 以 ZIP 备份和导入 keymap、代码样式、配色、Live Template 等 IDE 级设置（不含项目级设置与插件本体）；也可在 Backup and Sync 中开启账号同步。 | File \| Manage IDE Settings \| Export Settings / Import Settings…；Settings \| Backup and Sync | https://www.jetbrains.com/help/datagrip/sharing-your-ide-settings.html |

## 20. AI 助手（AI）

来源页：[AI](https://www.jetbrains.com/help/datagrip/ai.html)、[AI Assistant in JetBrains IDEs](https://www.jetbrains.com/help/datagrip/ai-assistant-in-jetbrains-ides.html)、[AI agents in DataGrip](https://www.jetbrains.com/help/datagrip/use-ai-agents-with-datagrip.html)、[JetBrains Air in IDEs](https://www.jetbrains.com/help/datagrip/air-in-jetbrains-ides.html)、[MCP Server](https://www.jetbrains.com/help/datagrip/mcp-server.html)、[AI Tools（设置）](https://www.jetbrains.com/help/datagrip/settings-database-ai-tools.html)

| 小功能 | 用途与使用场景 | 界面位置 | 来源 URL |
| --- | --- | --- | --- |
| AI Assistant | 内置 coding agents、上下文感知的 AI Chat 和编辑器内联代码辅助；可把数据库对象、文件、目录、符号或提交加入对话上下文，再切到 agent 模式跨代码库改动。 | AI 工具窗口；编辑器内 AI 入口 | https://www.jetbrains.com/help/datagrip/ai-assistant-in-jetbrains-ides.html |
| AI agents in DataGrip | 在与 agent 的对话中运行 SQL、探查数据、引用数据库对象；SQL 片段按 IDE 高亮和格式化设置展示，可复制或对选定数据源直接运行；支持 agent instructions、skills、MCP 工具扩展。 | AI agent 对话面板 | https://www.jetbrains.com/help/datagrip/use-ai-agents-with-datagrip.html |
| JetBrains Air | 在 IDE 内运行本机 Coding agents（如 Codex、Junie）或从注册表安装 ACP 兼容代理；agent 规划、改文件、跑命令，用户保留、修改或回退其产出；可汇总会话改动、把本地改动交给 agent 评审、在 diff 行留备注、代理解冲突。 | Air 工具入口 | https://www.jetbrains.com/help/datagrip/air-in-jetbrains-ides.html |
| MCP Server | 2025.2 起内置 MCP Server，让 Claude Code、Codex、VS Code、Junie、Air、GitHub Copilot CLI 等外部客户端访问 IDE 提供的工具；识别到的客户端可自动配置。 | Settings \| Tools \| MCP Server | https://www.jetbrains.com/help/datagrip/mcp-server.html |
| AI 工具数据库权限 | 全局开关 AI 代理与 LLM 对所有库的读数据、改数据、读 schema、改 schema 权限；关闭时相应数据库工具不可用。 | Settings \| Database \| AI Tools | https://www.jetbrains.com/help/datagrip/settings-database-ai-tools.html |

---

## 已抓取官方页面 URL 清单

本清单为本次会话实际打开并读取正文的页面；表格中引用但仅由 sitemap 索引在册的页面，其标题与细节以第二步补抓结果为准。

### 一、章节主干页（第一步抓取）

| # | 页面标题 | URL |
| --- | --- | --- |
| 1 | Getting started（文档首页） | https://www.jetbrains.com/help/datagrip/ |
| 2 | Sitemap 索引 | https://www.jetbrains.com/help/datagrip/sitemap.xml |
| 3 | Data sources | https://www.jetbrains.com/help/datagrip/managing-data-sources.html |
| 4 | Database Explorer | https://www.jetbrains.com/help/datagrip/database-explorer.html |
| 5 | Query consoles | https://www.jetbrains.com/help/datagrip/query-consoles.html |
| 6 | Data editor and viewer | https://www.jetbrains.com/help/datagrip/data-editor-and-viewer.html |
| 7 | Code editor | https://www.jetbrains.com/help/datagrip/code-editor.html |
| 8 | Code refactoring | https://www.jetbrains.com/help/datagrip/refactoring-source-code.html |
| 9 | Search in DataGrip | https://www.jetbrains.com/help/datagrip/search-in-ide.html |
| 10 | Query execution | https://www.jetbrains.com/help/datagrip/query-execution.html |
| 11 | Version control | https://www.jetbrains.com/help/datagrip/version-control-integration.html |
| 12 | Export and import | https://www.jetbrains.com/help/datagrip/exporting-and-importing-data.html |
| 13 | Database diagrams | https://www.jetbrains.com/help/datagrip/creating-diagrams.html |
| 14 | Schema comparison and migration | https://www.jetbrains.com/help/datagrip/schema-comparison-and-migration.html |
| 15 | Database objects | https://www.jetbrains.com/help/datagrip/database-objects.html |
| 16 | Modify source code of database objects | https://www.jetbrains.com/help/datagrip/modifying-source-code-of-database-objects.html |
| 17 | Configure DataGrip | https://www.jetbrains.com/help/datagrip/configuring-project-and-ide-settings.html |
| 18 | AI | https://www.jetbrains.com/help/datagrip/ai.html |
| 19 | Code completion | https://www.jetbrains.com/help/datagrip/auto-completing-code.html |
| 20 | Code inspections | https://www.jetbrains.com/help/datagrip/code-inspection.html |
| 21 | Debugging | https://www.jetbrains.com/help/datagrip/debugging-code.html |
| 22 | Query files | https://www.jetbrains.com/help/datagrip/query-files.html |

### 二、二级/三级页（第二步抓取，标题已核对）

| # | 页面标题 | URL |
| --- | --- | --- |
| 23 | Data Sources and Drivers dialog | https://www.jetbrains.com/help/datagrip/data-sources-and-drivers-dialog.html |
| 24 | JDBC drivers | https://www.jetbrains.com/help/datagrip/jdbc-drivers.html |
| 25 | DDL data sources | https://www.jetbrains.com/help/datagrip/ddl-data-sources.html |
| 26 | Data source templates | https://www.jetbrains.com/help/datagrip/data-source-templates.html |
| 27 | Configure SSH and SSL | https://www.jetbrains.com/help/datagrip/configuring-ssh-and-ssl.html |
| 28 | OAuth 2.0 authorization（已抓取，属 HTTP Client 专题，未列入本章条目） | https://www.jetbrains.com/help/datagrip/oauth-2-0-authorization.html |
| 29 | Sessions | https://www.jetbrains.com/help/datagrip/managing-connection-sessions.html |
| 30 | Cannot connect to a database | https://www.jetbrains.com/help/datagrip/connectivity-problems.html |
| 31 | SSH Configurations | https://www.jetbrains.com/help/datagrip/settings-tools-ssh-configurations.html |
| 32 | Passwords | https://www.jetbrains.com/help/datagrip/reference-ide-settings-password-safe.html |
| 33 | Metadata and introspection | https://www.jetbrains.com/help/datagrip/introspection.html |
| 34 | Introspection levels | https://www.jetbrains.com/help/datagrip/introspection-levels.html |
| 35 | Show all databases or schemas | https://www.jetbrains.com/help/datagrip/show-all-databases-or-schemas.html |
| 36 | Database Explorer（设置） | https://www.jetbrains.com/help/datagrip/settings-tools-database-explorer.html |
| 37 | Schemas | https://www.jetbrains.com/help/datagrip/schemas.html |
| 38 | Tables | https://www.jetbrains.com/help/datagrip/working-with-the-data-editor.html |
| 39 | Views | https://www.jetbrains.com/help/datagrip/views.html |
| 40 | Columns | https://www.jetbrains.com/help/datagrip/columns.html |
| 41 | Primary keys | https://www.jetbrains.com/help/datagrip/primary-keys.html |
| 42 | Foreign keys | https://www.jetbrains.com/help/datagrip/foreign-keys.html |
| 43 | Indexes | https://www.jetbrains.com/help/datagrip/indexes.html |
| 44 | Users and roles | https://www.jetbrains.com/help/datagrip/database-users-and-roles.html |
| 45 | Virtual foreign keys | https://www.jetbrains.com/help/datagrip/virtual-foreign-keys.html |
| 46 | Virtual views | https://www.jetbrains.com/help/datagrip/virtual-views.html |
| 47 | Virtual columns | https://www.jetbrains.com/help/datagrip/virtual-columns.html |
| 48 | Create and Modify dialogs | https://www.jetbrains.com/help/datagrip/create-and-modify-dialogs.html |
| 49 | Query Files and Consoles（设置） | https://www.jetbrains.com/help/datagrip/settings-database-query-files-and-consoles.html |
| 50 | User files | https://www.jetbrains.com/help/datagrip/working-with-user-files.html |
| 51 | Scratch files | https://www.jetbrains.com/help/datagrip/scratches.html |
| 52 | Add items to your project | https://www.jetbrains.com/help/datagrip/add-items-to-project.html |
| 53 | File management | https://www.jetbrains.com/help/datagrip/working-with-files.html |
| 54 | Run files | https://www.jetbrains.com/help/datagrip/run-sql-files.html |
| 55 | View data | https://www.jetbrains.com/help/datagrip/tables-view-data.html |
| 56 | Filter data | https://www.jetbrains.com/help/datagrip/tables-filter.html |
| 57 | Sort data | https://www.jetbrains.com/help/datagrip/tables-sort.html |
| 58 | Rows | https://www.jetbrains.com/help/datagrip/rows.html |
| 59 | Cells | https://www.jetbrains.com/help/datagrip/cells.html |
| 60 | Update data in data editor | https://www.jetbrains.com/help/datagrip/update-data-in-data-editor.html |
| 61 | Query results | https://www.jetbrains.com/help/datagrip/viewing-query-results.html |
| 62 | Compare the data of database objects | https://www.jetbrains.com/help/datagrip/compare-data.html |
| 63 | Data Editor and Viewer（设置） | https://www.jetbrains.com/help/datagrip/settings-tools-database-data-views.html |
| 64 | CSV Formats | https://www.jetbrains.com/help/datagrip/settings-tools-database-csv-formats.html |
| 65 | Edit DSV files as tables | https://www.jetbrains.com/help/datagrip/editing-csv-and-tsv-files.html |
| 66 | Editor basics | https://www.jetbrains.com/help/datagrip/using-code-editor.html |
| 67 | Multiple cursors and selection ranges | https://www.jetbrains.com/help/datagrip/multicursor.html |
| 68 | Editor gutter | https://www.jetbrains.com/help/datagrip/editor-gutter.html |
| 69 | Code structure | https://www.jetbrains.com/help/datagrip/code-structure.html |
| 70 | Code Folding | https://www.jetbrains.com/help/datagrip/code-folding-settings.html |
| 71 | Editor（设置） | https://www.jetbrains.com/help/datagrip/settings-editor.html |
| 72 | Language and reference injections | https://www.jetbrains.com/help/datagrip/using-language-injections.html |
| 73 | Inlay Hints | https://www.jetbrains.com/help/datagrip/inlay-hints.html |
| 74 | Sticky lines | https://www.jetbrains.com/help/datagrip/sticky-lines.html |
| 75 | Editor Tabs | https://www.jetbrains.com/help/datagrip/settings-editor-tabs.html |
| 76 | Advanced completion | https://www.jetbrains.com/help/datagrip/advanced-code-completion.html |
| 77 | Full Line code completion | https://www.jetbrains.com/help/datagrip/full-line-code-completion.html |
| 78 | Postfix completion | https://www.jetbrains.com/help/datagrip/postfix-code-completion.html |
| 79 | Code Completion（设置） | https://www.jetbrains.com/help/datagrip/settings-code-completion.html |
| 80 | Postfix Completion（设置） | https://www.jetbrains.com/help/datagrip/settings-postfix-completion.html |
| 81 | Live templates | https://www.jetbrains.com/help/datagrip/using-live-templates.html |
| 82 | Create live templates | https://www.jetbrains.com/help/datagrip/creating-and-editing-live-templates.html |
| 83 | Context live templates | https://www.jetbrains.com/help/datagrip/context-live-templates.html |
| 84 | Live template variables | https://www.jetbrains.com/help/datagrip/template-variables.html |
| 85 | Macros | https://www.jetbrains.com/help/datagrip/using-macros-in-the-editor.html |
| 86 | Built-in IDE macros | https://www.jetbrains.com/help/datagrip/built-in-macros.html |
| 87 | Inspections（设置） | https://www.jetbrains.com/help/datagrip/inspections-settings.html |
| 88 | Change inspection severity | https://www.jetbrains.com/help/datagrip/configuring-inspection-severities.html |
| 89 | Disabling and enabling inspections | https://www.jetbrains.com/help/datagrip/disabling-and-enabling-inspections.html |
| 90 | Intention actions | https://www.jetbrains.com/help/datagrip/intention-actions.html |
| 91 | Generate code | https://www.jetbrains.com/help/datagrip/generating-code.html |
| 92 | Reformat and rearrange code | https://www.jetbrains.com/help/datagrip/reformat-and-rearrange-code.html |
| 93 | Code Style. SQL | https://www.jetbrains.com/help/datagrip/settings-code-style-sql.html |
| 94 | Inspections in DataGrip | https://www.jetbrains.com/help/datagrip/datagrip-inspections.html |
| 95 | Run inspections | https://www.jetbrains.com/help/datagrip/running-inspections.html |
| 96 | Code style | https://www.jetbrains.com/help/datagrip/configuring-code-style.html |
| 97 | Rename dialogs | https://www.jetbrains.com/help/datagrip/rename-dialogs.html |
| 98 | Rename dialog for a table or column | https://www.jetbrains.com/help/datagrip/rename-dialog-for-a-table-or-column.html |
| 99 | Find tool window | https://www.jetbrains.com/help/datagrip/find-tool-window.html |
| 100 | Find Usages | https://www.jetbrains.com/help/datagrip/find-usages-dialog.html |
| 101 | Search for usages | https://www.jetbrains.com/help/datagrip/find-highlight-usages.html |
| 102 | Full-text search in databases | https://www.jetbrains.com/help/datagrip/full-text-search-for-databases.html |
| 103 | Search for a target within a file | https://www.jetbrains.com/help/datagrip/finding-and-replacing-text-in-file.html |
| 104 | Search and replace content in files | https://www.jetbrains.com/help/datagrip/finding-and-replacing-text-in-project.html |
| 105 | Structural search and replace | https://www.jetbrains.com/help/datagrip/structural-search-and-replace.html |
| 106 | Database object and file navigation | https://www.jetbrains.com/help/datagrip/database-object-and-file-navigation.html |
| 107 | Navigation | https://www.jetbrains.com/help/datagrip/code-editor-navigation.html |
| 108 | Definition and type definition | https://www.jetbrains.com/help/datagrip/viewing-definition.html |
| 109 | Documentation tool window | https://www.jetbrains.com/help/datagrip/documentation-tool-window.html |
| 110 | Recent files and changes | https://www.jetbrains.com/help/datagrip/recent-files-and-changes.html |
| 111 | Bookmarks | https://www.jetbrains.com/help/datagrip/bookmarks.html |
| 112 | Run queries | https://www.jetbrains.com/help/datagrip/run-a-query.html |
| 113 | Query execution plan | https://www.jetbrains.com/help/datagrip/query-execution-plan.html |
| 114 | Database Output tool window | https://www.jetbrains.com/help/datagrip/database-output-tool-window.html |
| 115 | Output and Results（设置） | https://www.jetbrains.com/help/datagrip/output-and-results.html |
| 116 | Find recent queries and files | https://www.jetbrains.com/help/datagrip/find-recent-queries-and-files.html |
| 117 | Run/debug configurations | https://www.jetbrains.com/help/datagrip/run-debug-configuration.html |
| 118 | User Parameters（设置） | https://www.jetbrains.com/help/datagrip/settings-tools-database-user-parameters.html |
| 119 | Breakpoints | https://www.jetbrains.com/help/datagrip/using-breakpoints.html |
| 120 | Step through the program | https://www.jetbrains.com/help/datagrip/stepping-through-the-program.html |
| 121 | Examine suspended program | https://www.jetbrains.com/help/datagrip/examining-suspended-program.html |
| 122 | Debug tool window | https://www.jetbrains.com/help/datagrip/debug-tool-window.html |
| 123 | Debugger（设置） | https://www.jetbrains.com/help/datagrip/settings-debugger.html |
| 124 | Debugging in Kubernetes | https://www.jetbrains.com/help/datagrip/debugging-in-kubernetes.html |
| 125 | Version control integration support | https://www.jetbrains.com/help/datagrip/enabling-version-control.html |
| 126 | Git | https://www.jetbrains.com/help/datagrip/using-git-integration.html |
| 127 | Commit and push changes to Git repository | https://www.jetbrains.com/help/datagrip/commit-and-push-changes.html |
| 128 | Commit（设置） | https://www.jetbrains.com/help/datagrip/commit-dialog.html |
| 129 | Manage Git branches | https://www.jetbrains.com/help/datagrip/manage-branches.html |
| 130 | Group changes into changelists | https://www.jetbrains.com/help/datagrip/managing-changelists.html |
| 131 | Shelve or stash changes | https://www.jetbrains.com/help/datagrip/shelving-and-unshelving-changes.html |
| 132 | Resolve Git conflicts | https://www.jetbrains.com/help/datagrip/resolve-conflicts.html |
| 133 | Local History | https://www.jetbrains.com/help/datagrip/local-history.html |
| 134 | Review incoming GitHub pull requests | https://www.jetbrains.com/help/datagrip/work-with-github-pull-requests.html |
| 135 | Review incoming GitLab merge requests | https://www.jetbrains.com/help/datagrip/work-with-gitlab-merge-requests.html |
| 136 | Export | https://www.jetbrains.com/help/datagrip/export-data.html |
| 137 | Import | https://www.jetbrains.com/help/datagrip/import-data.html |
| 138 | Import from Excel files | https://www.jetbrains.com/help/datagrip/import-from-excel-files.html |
| 139 | Import SQL dump files | https://www.jetbrains.com/help/datagrip/import-sql-dump-files.html |
| 140 | Data extractors | https://www.jetbrains.com/help/datagrip/data-extractors.html |
| 141 | Data loaders | https://www.jetbrains.com/help/datagrip/data-loaders.html |
| 142 | Print files | https://www.jetbrains.com/help/datagrip/print.html |
| 143 | Diagrams（设置） | https://www.jetbrains.com/help/datagrip/diagrams.html |
| 144 | Diff Viewer for files | https://www.jetbrains.com/help/datagrip/differences-viewer.html |
| 145 | Update source code of database objects | https://www.jetbrains.com/help/datagrip/update-source-code-of-database-objects.html |
| 146 | Database Changes tool window | https://www.jetbrains.com/help/datagrip/database-changes-tool-window.html |
| 147 | DDL mappings | https://www.jetbrains.com/help/datagrip/ddl-mappings.html |
| 148 | Project settings | https://www.jetbrains.com/help/datagrip/configure-project-settings.html |
| 149 | Appearance | https://www.jetbrains.com/help/datagrip/settings-appearance.html |
| 150 | User interface themes | https://www.jetbrains.com/help/datagrip/user-interface-themes.html |
| 151 | Keymap | https://www.jetbrains.com/help/datagrip/settings-keymap.html |
| 152 | Tool windows | https://www.jetbrains.com/help/datagrip/tool-windows.html |
| 153 | Arrange tool windows | https://www.jetbrains.com/help/datagrip/manipulating-the-tool-windows.html |
| 154 | Plugins | https://www.jetbrains.com/help/datagrip/managing-plugins.html |
| 155 | Notifications | https://www.jetbrains.com/help/datagrip/settings-notifications.html |
| 156 | Language and region | https://www.jetbrains.com/help/datagrip/language-and-region.html |
| 157 | Accessibility | https://www.jetbrains.com/help/datagrip/settings-accessibility.html |
| 158 | IDE settings backup and sync | https://www.jetbrains.com/help/datagrip/sharing-your-ide-settings.html |
| 159 | AI Assistant in JetBrains IDEs | https://www.jetbrains.com/help/datagrip/ai-assistant-in-jetbrains-ides.html |
| 160 | AI agents in DataGrip | https://www.jetbrains.com/help/datagrip/use-ai-agents-with-datagrip.html |
| 161 | JetBrains Air in IDEs | https://www.jetbrains.com/help/datagrip/air-in-jetbrains-ides.html |
| 162 | MCP Server | https://www.jetbrains.com/help/datagrip/mcp-server.html |
| 163 | AI Tools（设置） | https://www.jetbrains.com/help/datagrip/settings-database-ai-tools.html |
| 164 | Store your queries | https://www.jetbrains.com/help/datagrip/store-your-queries.html |

## 未覆盖与待核对项

| 项 | 状态 | 说明 |
| --- | --- | --- |
| 各数据库厂商方言对象差异 | 文档未逐条展开 | `databases.html` 下厂商子页（MySQL、PostgreSQL、Oracle 等）属于方言参考，本清单未逐条登记，需要时按厂商页补充。 |
| 通用平台能力子页 | 未纳入本清单 | 部分文件模板、VCS 子流程、文件比较等通用 JetBrains 平台页面未在本清单逐条展开；表内仅登记 `help/datagrip` 下在册且已核对的页面。 |
