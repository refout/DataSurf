# DataSurf 架构设计

> **归档于 2026-12-07，替代文档：`docs/code-layout.md`（分层边界与目录结构）、`docs/dev-environment.md`（环境与选型取证）、`docs/datagrip-coverage.md`（功能覆盖台账）。** 本文为历史记录，不参与现行开发依据；正文旧状态未回改。

> 跨平台数据库管理工具（DataGrip 类），面向人类与智能体双入口。
> 版本 v3.2 · 2026-12-03 · 状态：M0 技术验证已闭环，M1 后端已实现，界面待启动
> 全文不使用代码块；10 张结构图与流程图均以 HTML 表格绘制，可直接在 Markdown 预览中渲染，不依赖外部样式表与图片。
> 图形配色只用半透明底纹与彩色描边，文字继承主题色，**明暗两种主题下均可读**，无需切换图片。

---

## 1. 范围

### 1.1 目标

一个 NativeAOT 单文件交付的桌面工具，支持 PostgreSQL、SQLite、Redis；同时向人类（图形界面）和智能体（MCP、CLI）提供同一套数据库能力，并允许智能体把生成的 SQL 以草稿形式呈现在界面上。

### 1.2 明确不做

| 不做 | 原因 |
| --- | --- |
| ER 图、数据可视化 | M1 无可验证价值，成本高 |
| 插件市场、运行时动态加载 | 与 NativeAOT 根本冲突 |
| 内置对话式 AI | 模型能力由外部智能体提供，本工具只暴露接口 |
| 多窗口独立工作区 | 单窗口加标签足以覆盖 |
| 自研 ORM、实体映射 | 工具必须展示原始结果集 |
| 交互式 REPL | CLI 定位是接入面与测试台，不是日常客户端 |
| 定时调度与任务编排 | 会变成半个运维平台，与工具定位冲突 |
| SQL 语义级检查与代码重构 | 类型推导、聚合误用、语法纠错、重命名带动引用，都需要方言级语义分析；边界见 3 节 P7 与 6.17 节 |
| 首批（M1–M4）不改表结构、不做批量导入、不做结构比较、不做会话监视 | 四项都排在 M5，契约见 6.9 至 6.12，不新开第二条写路径 |

---

## 2. 技术选型与约束

| 项 | 选择 | 说明 |
| --- | --- | --- |
| 运行时 | .NET 11 | 短期支持版本，见第 18 节 |
| UI 框架 | Avalonia 12 | 2026-04 已正式发布（12.0 GA），12.1 为首个增量版本；唯一覆盖三平台桌面的成熟方案 |
| UI 模式 | MVVM 加源生成 | AOT 安全，无运行时反射绑定 |
| 数据访问 | ADO.NET 连接抽象 | 不引入对象映射框架 |
| PostgreSQL 驱动 | Npgsql | 统一数据源构建器，显式类型映射 |
| SQLite 驱动 | Microsoft.Data.Sqlite | 内置原生库，AOT 友好 |
| Redis 驱动 | StackExchange.Redis | 只做会话适配与语义映射；AOT 已三平台实测通过，含 RESP2、RESP3 与发布订阅，见 7.4 节 |
| 编辑器 | AvaloniaEdit | 已确认 `Avalonia.AvaloniaEdit` 12.0.0 面向 Avalonia 12；AOT 三平台实测通过（高亮、检查、补全弹层），见 20 节 |
| 结果网格 | 自研虚拟化表格 | 见 10.2 节 |
| 本地存储 | SQLite | 配置、缓存、审计、恢复日志 |
| 序列化 | JSON 源生成 | 禁止反射式序列化 |
| 日志 | 源生成日志 | 禁止字符串拼接式日志 |

### 2.1 平台矩阵

| 平台 | 版本 | 备注 |
| --- | --- | --- |
| Windows | 10 1809+ 与 11 | x64、arm64 |
| macOS | 12 及以上 | arm64 优先，需公证 |
| Linux（麒麟 V10） | glibc 不低于 2.28 | x86_64；安装包必须在该系统上构建 |

### 2.2 NativeAOT 是第一约束

所有设计决策先过 AOT 这一关，三个硬性后果：

1. **无动态程序集加载** —— 插件化必须换形态（见 17.2 节）；
2. **无运行时反射式绑定与序列化** —— 编译期绑定加源生成；
3. **无动态数据表与表达式编译** —— 数据模型与查询路径全部自建。

### 2.3 质量指标

| 指标 | 目标 |
| --- | --- |
| 冷启动到可用界面 | 小于 800 毫秒 |
| 本地库单条查询往返 P95 | 小于 50 毫秒 |
| 网格滚动（10 万行） | 60 帧 |
| 结果缓存内存上限 | 512 MB，可配 |
| 补全与检查响应 P95 | 小于 100 毫秒（10 万行文档、万表摘要） |
| 空载常驻内存 | 小于 200 MB |
| 单平台安装体积 | 不超过 90 MB |

---

## 3. 设计原则

**P1 单一契约。** 三个 provider 实现同一组接口，核心层与界面层不出现任何按 provider 类型的判断。

**P2 能力位代替类型判断。** 功能差异用能力位表达，界面的按钮与智能体的工具清单都由能力位生成。

**P3 反射隔离在 provider 内。** 契约层、核心层、工作区层零反射；第三方驱动（Npgsql、Microsoft.Data.Sqlite、StackExchange.Redis）的反射与裁剪风险被限制在三个实现程序集里，向上不溢出。

**P4 草稿优先。** 智能体产出的任何内容默认是草稿，永不自动执行；人类编辑优先于机器写入。

**P5 安全在服务端强制。** 只读、行数上限、超时不由客户端判断，交给数据库或连接层执行。

**P6 宁可不提示，也不误报。** 编辑器内的检查只对能确定的事下结论：限定名解析失败、裸名在作用域内唯一匹配失败、未知词命中拼写建议。需要推导才能判断的情况（CTE 与子查询派生列、类型不匹配、聚合误用、GROUP BY 缺列）一律不报。原因是信任只有一次：一条合法语句被标红，用户就会关掉整套检查，之后正确的提示也一起失效。

**P7 结构允许，语义不做。** 允许一个只认结构的轻量层（语句切分、子句识别、括号与别名栈），禁止方言语义分析（类型推导、重载选择、语法纠错、语句改写）。补全与检查的体验上限由这条线决定；若将来要提升上限，必须显式重新评估本条并同步改契约，不允许在实现里悄悄塞进一个解析器。

---

## 4. 总体架构

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="4" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 1 · 总体分层架构</td></tr>
<tr>
<td style="width:62px;text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">前端</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:8px 10px;text-align:center"><span style="font-weight:600">Desktop</span> <span style="color:#8b95a1;font-size:11.5px">Avalonia · 视图与组合根</span></td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:8px 10px;text-align:center"><span style="font-weight:600">Agent</span> <span style="color:#8b95a1;font-size:11.5px">MCP · CLI · 命令模型</span></td>
<td style="width:23%;color:#8b95a1;font-size:11.5px;padding-left:8px;vertical-align:middle">两个前端并列，都只是引擎的客户端，彼此不引用</td>
</tr>
<tr>
<td></td>
<td style="text-align:center;color:#8b95a1;font-size:13px;line-height:1">↓</td>
<td style="text-align:center;color:#8b95a1;font-size:13px;line-height:1">↓</td>
<td style="color:#8b95a1;font-size:11.5px;padding-left:8px;vertical-align:middle">依赖只向下，禁止回指</td>
</tr>
<tr>
<td style="width:62px;text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">编排</td>
<td colspan="2" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px 10px;text-align:center"><span style="font-weight:600">Workspace</span> <span style="color:#8b95a1;font-size:11.5px">文档补丁 · 标签与选择 · 意图总线 · 上下文快照</span></td>
<td style="color:#8b95a1;font-size:11.5px;padding-left:8px;vertical-align:middle">智能体的提案在这里被校验成文档变更</td>
</tr>
<tr>
<td></td>
<td colspan="2" style="text-align:center;color:#8b95a1;font-size:13px;line-height:1">↓</td>
<td></td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">引擎</td>
<td colspan="2" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px 10px;text-align:center"><span style="font-weight:600">Core</span> <span style="color:#8b95a1;font-size:11.5px">会话宿主 · 执行管道 · 结果存储 · 结构摘要 · 密钥 · 审计</span></td>
<td style="color:#8b95a1;font-size:11.5px;padding-left:8px;vertical-align:middle">唯一持有 provider 实例的层</td>
</tr>
<tr>
<td></td>
<td colspan="2" style="text-align:center;color:#8b95a1;font-size:13px;line-height:1">↓</td>
<td></td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">契约</td>
<td colspan="2" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px 10px;text-align:center"><span style="font-weight:600">Abstractions</span> <span style="color:#8b95a1;font-size:11.5px">会话 · 结果 · 结构 · 能力位</span></td>
<td style="color:#8b95a1;font-size:11.5px;padding-left:8px;vertical-align:middle">零第三方依赖，AOT 安全的边界</td>
</tr>
<tr>
<td></td>
<td colspan="2" style="text-align:center;color:#8b95a1;font-size:12px;line-height:1">↑ 实现</td>
<td></td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">实现</td>
<td colspan="2" style="text-align:center;padding:0">
<span style="display:inline-block;border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11.5px;padding:5px 9px;margin:0 3px">Sql.Common</span>
<span style="display:inline-block;border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11.5px;padding:5px 9px;margin:0 3px">Postgres</span>
<span style="display:inline-block;border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11.5px;padding:5px 9px;margin:0 3px">Sqlite</span>
<span style="display:inline-block;border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11.5px;padding:5px 9px;margin:0 3px">Redis</span>
</td>
<td style="color:#8b95a1;font-size:11.5px;padding-left:8px;vertical-align:middle">编译期内置，无动态加载，新增即重打包</td>
</tr>
<tr><td colspan="4" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:10px 0 0">Desktop 下游还有 Editor 与 Grid 两个渲染项目，只被 Desktop 引用，不参与主干分层</td></tr>
</table>

### 4.1 项目清单

| 项目 | 职责 | 允许依赖 |
| --- | --- | --- |
| 契约层 | 提供者、会话、结果集、结构节点、异常、能力位、意图定义、补全与检查的结果类型 | 仅系统库 |
| 结构层 | 语句切分、子句识别、括号与别名栈、拼写建议，只处理文本，不碰元数据与连接 | 契约层 |
| 核心层 | 会话宿主、执行管道、结果存储、元数据缓存与摘要、配置、密钥、审计、诊断、补全聚合与本地检查 | 契约层、结构层 |
| 提供者·PostgreSQL | PostgreSQL 实现 | 契约层加驱动 |
| 提供者·SQLite | SQLite 实现 | 契约层加驱动 |
| 提供者·Redis | Redis 实现（复用 StackExchange.Redis） | 契约层加驱动 |
| 工作区层 | 文档模型、标签与选择、意图总线、上下文快照 | 核心层 |
| 编辑器 | 编辑器封装、词法高亮、补全窗口与波浪线的触发和渲染，全部智能来自契约层接口 | 契约层加界面框架 |
| 网格 | 虚拟化结果表格 | 契约层加界面框架 |
| 桌面端 | 应用外壳、视图、ViewModel、界面调度器实现 | 工作区层、编辑器、网格 |
| 智能体端 | 命令模型、处理器、CLI 适配器、MCP 适配器 | 工作区层 |
| 可执行入口 | 入口、模式分发、组合根 | 全部 |

### 4.2 依赖规则

- 严格单向，只允许向下。
- 结构层是最底层的纯文本处理：只引契约层，不得引核心层、界面框架、任何驱动，也不得持有连接或元数据。它与元数据的结合只发生在核心层的补全聚合器里，界面拿到的是成品候选与诊断项。
- 契约层与核心层不得引用任何界面框架类型、任何数据库驱动类型。
- 桌面端与智能体端禁止互相引用，只通过工作区层共享状态。
- 视图与 ViewModel 中禁止直接实例化数据库连接。
- 以上约束由架构测试在 CI 中机械校验，不依赖人工评审。

### 4.3 项目结构

解决方案按"一个可执行、十二个库、一组测试"组织，目录与职责一一对应：

<div style="font-family:ui-monospace,'Cascadia Mono',Consolas,monospace;font-size:12.5px;line-height:1.85;white-space:pre;color-scheme:light dark;break-inside:avoid;margin:14px 0 18px">
DataSurf/                                <span style="color:#8b95a1;font-size:12px">解决方案根</span>
├─ DataSurf.slnx                         <span style="color:#8b95a1;font-size:12px">解决方案文件</span>
├─ global.json                           <span style="color:#8b95a1;font-size:12px">钉住 SDK 版本，禁止隐式升级</span>
├─ Directory.Build.props                 <span style="color:#8b95a1;font-size:12px">统一编译选项：告警即错误、可空、裁剪分析</span>
├─ Directory.Packages.props              <span style="color:#8b95a1;font-size:12px">中央包版本管理，工程内不写版本号</span>
├─ src/                                  <span style="color:#8b95a1;font-size:12px">只放会进产物的工程，发布范围就是它</span>
│  ├─ DataSurf/                          <span style="color:#8b95a1;font-size:12px">可执行入口、模式分发、组合根、provider 注册</span>
│  ├─ DataSurf.Abstractions/             <span style="color:#8b95a1;font-size:12px">契约层，零第三方依赖</span>
│  ├─ DataSurf.Sql.Structure/            <span style="color:#8b95a1;font-size:12px">结构层：语句切分、子句、括号与别名栈、拼写建议</span>
│  ├─ DataSurf.Core/                     <span style="color:#8b95a1;font-size:12px">引擎：会话宿主、执行管道、结果存储、元数据、密钥、审计</span>
│  ├─ DataSurf.Workspace/                <span style="color:#8b95a1;font-size:12px">文档模型、标签与选择、意图总线、上下文快照</span>
│  ├─ DataSurf.Editor/                   <span style="color:#8b95a1;font-size:12px">编辑器封装、词法高亮、补全管道</span>
│  ├─ DataSurf.Grid/                     <span style="color:#8b95a1;font-size:12px">虚拟化结果表格</span>
│  ├─ DataSurf.Desktop/                  <span style="color:#8b95a1;font-size:12px">Avalonia 外壳、视图、ViewModel、界面调度器</span>
│  ├─ DataSurf.Agent/                    <span style="color:#8b95a1;font-size:12px">命令模型、处理器、CLI 适配器、MCP 适配器</span>
│  └─ Providers/                         <span style="color:#8b95a1;font-size:12px">提供者族分组目录，本身不含工程文件</span>
│     ├─ DataSurf.Providers.Sql.Common/  <span style="color:#8b95a1;font-size:12px">关系型公共实现：会话骨架、目录遍历、类型映射、分页包装</span>
│     ├─ DataSurf.Providers.Postgres/    <span style="color:#8b95a1;font-size:12px">PostgreSQL 方言与连接工厂</span>
│     ├─ DataSurf.Providers.Sqlite/      <span style="color:#8b95a1;font-size:12px">SQLite 方言与连接工厂</span>
│     └─ DataSurf.Providers.Redis/       <span style="color:#8b95a1;font-size:12px">会话适配、键树、命令控制台</span>
├─ tests/                                <span style="color:#8b95a1;font-size:12px">只放测试工程，永不进产物</span>
│  ├─ DataSurf.ContractTests/            <span style="color:#8b95a1;font-size:12px">一套用例跑三个 provider</span>
│  ├─ DataSurf.Core.Tests/               <span style="color:#8b95a1;font-size:12px">执行管道、结果存储、权限判定</span>
│  ├─ DataSurf.Sql.Structure.Tests/      <span style="color:#8b95a1;font-size:12px">语料驱动的结构识别与不误报回归</span>
│  └─ DataSurf.Ui.Tests/                 <span style="color:#8b95a1;font-size:12px">无头渲染截图对比、意图总线</span>
├─ build/                                <span style="color:#8b95a1;font-size:12px">打包、签名、冒烟、流水线，与产品代码分离</span>
│  ├─ packaging/                         <span style="color:#8b95a1;font-size:12px">msi、dmg、rpm/deb 模板</span>
│  ├─ signing/                           <span style="color:#8b95a1;font-size:12px">Windows 签名与 macOS 公证脚本</span>
│  ├─ smoke/                             <span style="color:#8b95a1;font-size:12px">三平台产物冒烟脚本</span>
│  └─ pipeline/                          <span style="color:#8b95a1;font-size:12px">流水线定义</span>
└─ docs/                                 <span style="color:#8b95a1;font-size:12px">架构与设计说明</span>
</div>

目录分三条线，各自只会往里加东西，不会互相渗透：src 是发布边界，tests 是验证，build 是出包。测试代码不放在 src 下的理由：

- **发布范围可机械约束。** 打包与 AOT 发布只以 src 为范围，测试工程无论怎么写都进不了产物，不需要靠排除规则维持。
- **引用方向能被拦下。** 产品工程引用任何一个 tests/* 工程，架构测试直接判定失败；放同一目录时这条线只能靠人盯。
- **裁剪互不干扰。** AOT 与裁剪只作用于发布工程，测试工程保留完整反射与调试信息，两者需求相反，同目录容易把测试用的保留配置误带进产物。
- **代价要认。** 测试与实现不在同一目录，靠命名对齐（X 对应 X.Tests）来补；目录层级控制在四层以内，不做更深的按模块拆分。

Providers/ 只是分组目录，不承载工程文件，"一个库一个目录"的约定不变。

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="9" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 2 · 项目引用关系</td></tr>
<tr><td colspan="9" style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:8px;text-align:center"><span style="font-weight:600">DataSurf（可执行）</span> <span style="color:#8b95a1;font-size:11.5px">入口 · 模式分发 · 唯一注册点</span></td></tr>
<tr><td colspan="9" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:2px 0">↓ 引用 Desktop · Agent · Editor · Grid · 三个 provider 工程 · 公共基类</td></tr>
<tr>
<td style="width:19%;text-align:center;padding:2px"><div style="border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11px;padding:4px 2px;margin-bottom:4px">Sql.Common</div><div style="border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11px;padding:4px 2px;margin-bottom:4px">Postgres</div><div style="border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11px;padding:4px 2px;margin-bottom:4px">Sqlite</div><div style="border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;font-size:11px;padding:4px 2px">Redis</div></td>
<td style="width:3%;text-align:center;color:#8b95a1;font-size:12px">→</td>
<td style="width:13%;border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px;text-align:center">Abstractions</td>
<td style="width:3%;text-align:center;color:#8b95a1;font-size:12px">→</td>
<td style="width:13%;border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px;text-align:center">Core</td>
<td style="width:3%;text-align:center;color:#8b95a1;font-size:12px">→</td>
<td style="width:14%;border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px;text-align:center">Workspace</td>
<td style="width:3%;text-align:center;color:#8b95a1;font-size:12px">→</td>
<td style="width:15%;padding:0"><div style="border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:6px;text-align:center;margin-bottom:4px">Desktop</div><div style="border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:6px;text-align:center">Agent</div></td>
</tr>
<tr><td colspan="9" style="text-align:center;color:#8b95a1;font-size:11px;padding:4px 0">↑ provider 实现契约　·　Desktop 另引 Editor 与 Grid　·　Core 另引 Sql.Structure</td></tr>
<tr><td colspan="9" style="color:#8b95a1;font-size:11.5px;padding:6px 0 0;text-align:center">禁止反向与横向引用：Core 不得引用 Workspace，provider 不得引用 Core，库与库之间不互相引用；测试项目可越过方向约束</td></tr>
</table>

四条组织约定：

- 一个库一个目录，目录名与程序集名一致，禁止一个目录塞多个项目。
- 只有可执行项目能同时引用 Desktop、Agent、三个 provider 工程与公共基类；库之间不出现横向引用。
- 新增 provider 只动三处：新建目录、可执行项目的注册清单、契约测试的项目引用。
- 测试只在 tests 下，src 内任何工程不得引用测试工程。

### 4.4 构建与发布流程

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="5" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 3 · 构建与发布流程</td></tr>
<tr>
<td style="width:31%;text-align:center;color:#8b95a1;font-size:11px;letter-spacing:0.06em;padding-bottom:4px">① 每次提交</td>
<td style="width:2%"></td>
<td style="width:32%;text-align:center;color:#8b95a1;font-size:11px;letter-spacing:0.06em;padding-bottom:4px">② 三平台并行构建</td>
<td style="width:2%"></td>
<td style="width:33%;text-align:center;color:#8b95a1;font-size:11px;letter-spacing:0.06em;padding-bottom:4px">③ 签名 · 打包 · 发版</td>
</tr>
<tr>
<td style="border:1px dashed rgba(128,138,152,.4);border-radius:9px;background:rgba(128,138,152,.05);padding:8px;vertical-align:top">
<div style="border:1px solid rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.09);padding:6px;text-align:center">提交代码</div>
<div style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.4">↓</div>
<div style="border:1px solid rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.09);padding:6px;text-align:center">还原依赖 · 编译<br><span style="color:#8b95a1;font-size:11px">告警即错误，裁剪告警在此拦下</span></div>
<div style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.4">↓</div>
<div style="border:1px solid rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.09);padding:6px;text-align:center">单元测试 · 三 provider 契约测试</div>
</td>
<td style="text-align:center;color:#8b95a1;font-size:14px">→</td>
<td style="border:1px dashed rgba(128,138,152,.4);border-radius:9px;background:rgba(128,138,152,.05);padding:8px;vertical-align:top">
<div style="border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:6px;text-align:center">三平台 AOT 发布<br><span style="color:#8b95a1;font-size:11px">告警即失败</span></div>
<div style="color:#8b95a1;font-size:11px;text-align:center;padding:4px 0">Windows x64 / arm64 · MSVC v143<br>macOS arm64 · Xcode 命令行工具<br>麒麟 V10 x86_64 · clang 12+ · 最低 glibc</div>
<div style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.4">↓</div>
<div style="border:1px solid rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.09);padding:6px;text-align:center">产物冒烟：启动 · 连库 · 一条查询 · 退出码 0</div>
</td>
<td style="text-align:center;color:#8b95a1;font-size:14px">→</td>
<td style="border:1px dashed rgba(128,138,152,.4);border-radius:9px;background:rgba(128,138,152,.05);padding:8px;vertical-align:top">
<div style="border:1px solid rgba(245,158,11,.65);border-radius:6px;background:rgba(245,158,11,.13);padding:6px;text-align:center">签名与公证<br><span style="color:#8b95a1;font-size:11px">Windows 代码签名 · macOS 公证</span></div>
<div style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.4">↓</div>
<div style="border:1px solid rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.09);padding:6px;text-align:center">打包 msi · dmg · rpm / deb</div>
<div style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.4">↓</div>
<div style="border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:6px;text-align:center;font-weight:600">发版</div>
</td>
</tr>
<tr><td colspan="5" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:10px 0 0">任一环节失败即阻断，不产出半成品；Linux 包必须在麒麟 V10 上构建</td></tr>
</table>

只有全部检查通过才产出可分发产物：编译期的裁剪告警在这一步就会被拦下，而不是留到打包之后。

---

## 5. 契约层

### 5.1 提供者

每个 provider 声明一个标识、一组能力位，并提供"打开会话"的能力。会话是唯一的数据库操作入口，除此之外不存在第二条访问路径。

### 5.2 会话职责

| 成员 | 职责 | 约束 |
| --- | --- | --- |
| 执行 | 接收命令请求，返回结果集 | 请求含文本、偏移、行数、游标、选项 |
| 结构遍历 | 按节点路径取子节点 | 支持游标分页，懒加载 |
| 补全 | 给定上下文返回候选 | 与结构缓存共用数据源 |
| 释放 | 关闭会话 | 有未提交事务时先回滚；声明 DedicatedConnection 时一并释放物理连接，否则仅退订并归还引用 |

### 5.3 模板基类的统一职责

超时、取消、异常翻译、耗时统计、结果封装由基类一次性实现，三个子类只提供三个核心方法：执行、结构遍历、异常翻译。

这是"三 provider 同构"的关键：公共流程只有一份实现，任何 provider 想绕开就会立刻在契约测试里暴露。

### 5.4 结果与结构模型

| 模型 | 字段 | 说明 |
| --- | --- | --- |
| 结果集 | 列定义、行数据、行数估算、是否还有更多、游标、提示信息、耗时 | 行数据为弱类型单元格数组，由格式化器统一呈现 |
| 列定义 | 名称、逻辑类型、数据库类型名、可空 | 逻辑类型用于着色与对齐，数据库类型名用于悬停提示 |
| 结构节点 | 路径、名称、类别、是否有子节点 | 只描述，不含具体语义 |
| 节点引用 | 路径数组 | 唯一层级表达，三者共用 |

路径是唯一的层级表达：PostgreSQL 为库、模式、表、列；Redis 为逻辑库、键、成员。上层不解析语义，只负责展示与回传。这是三者能共用一套树控件的根本原因。

### 5.5 能力位与映射

| 能力位 | 含义 | 界面表现 | 智能体工具 |
| --- | --- | --- | --- |
| Sql | 支持语句执行 | 编辑器与执行按钮 | 查询、执行计划 |
| CommandConsole | 支持自由命令 | 命令控制台标签 | 命令执行、键浏览 |
| Transactions | 支持事务 | 事务工具栏 | 开启、提交、回滚 |
| Explain | 支持执行计划 | 执行计划面板 | 执行计划 |
| KeyValueBrowse | 支持键值浏览 | 键树节点 | 结构描述、结构搜索 |
| SchemaEdit | 支持结构编辑 | 结构编辑入口 | 改表（默认关闭） |
| MultiDatabase | 多库切换 | 库切换器 | 库列表 |
| DedicatedConnection | 会话独占一条物理连接 | 状态栏显示独占或共享 | 会话复用说明 |
| BulkWrite | 支持批量写入 | 表节点上的导入入口 | 导入工具（默认关闭） |
| SchemaDiff | 支持结构比较 | 比较入口 | 结构比较工具 |
| SessionMonitor | 支持活动会话与锁查询 | 状态栏连接数入口 | 会话列表工具 |
| Metrics | 支持状态指标采集 | 状态入口 | 状态工具 |
| SampleValues | 支持采样与基数估计 | 无界面入口 | 结构描述中的采样选项 |
| Comments | 支持表与列的注释元数据 | 注释在快速文档里展示 | 结构描述含注释字段 |

声明 Sql 不是只声明"能跑语句"，同时承担方言事实的提供义务：关键字表（区分关键字与对象位置）、常用函数签名、标识符引用规则与大小写折叠。这些数据随 provider 程序集编译期内置，与补全、检查、格式化共用同一份来源。未声明 Sql 的 provider（当前是 Redis）不提供方言事实，因此它的编辑器不给 SQL 补全与 SQL 检查——这是能力位未生效的正常结果，不是特例分支。

### 5.6 连接选项模型

连接选项分两层，缺一不可：

- 通用层由契约定义固定字段：主机、端口、库名、TLS 模式、连接超时、命令超时、只读、应用名、时区、环境标识。所有 provider 都认，含义一致。
- 环境标识（生产、预发、测试、自定）只影响界面防护与默认值，不进入连接握手，也不作为权限依据。它是给人看的，不是给数据库看的。
- 私有层由每个 provider 声明一个强类型选项类，字段在编译期确定，随 provider 程序集一起发布。上层不解析、不枚举、不反射。

**序列化。** 每个选项类自带源生成的序列化上下文，写入本地库时按 provider 标识分派到对应上下文，禁止用字典承载选项。源生成需要编译期已知类型，字典会把类型检查推迟到运行时，与 AOT 约束直接冲突。

**未知字段。** 读库时遇到当前版本不认识的私有选项，原样保留、原样写回，不做清理。目的只有一个：用户降级到旧版本再升回来时，配置不丢。

**演进规则。** 新增字段必须带默认值且可缺省，旧库可直接读；删除字段保留解析但忽略；重命名等于增删各一次。违反这条就破坏了"旧库可读"。

**校验。** 选项在打开会话之前由 provider 校验，错误信息带字段路径与期望值，不进入执行管道。校验失败的连接不落库，只在界面上保留草稿。
---

## 6. 核心引擎

### 6.1 会话宿主

**会话 pin 物理连接，不做业务池化。** 一个会话从打开到关闭独占一条物理连接，以保证临时表、搜索路径、未提交事务、订阅通知等语义成立。池化只用于一次性短请求：结构探测、连接测试、版本查询。

会话另持一段输出缓冲：按往返顺序记录语句与服务端消息，条数与体积双上限，超限丢最旧并显式标注。缓冲不落盘，会话关闭即释放。

这条规则只有一个出口，且由能力位表达，不靠类型判断：声明 DedicatedConnection 的 provider 独占连接；命令式 provider 复用同一多路复用器上的逻辑会话（库索引加订阅），物理连接由驱动持有、按引用计数释放。上层看到的都是会话，差异只在能力位。

连接通道与隧道解耦：直连、SSH 隧道、代理共用同一个通道工厂，会话只拿到已建立的流。M4 接入隧道时不需要改会话与 provider。

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 4 · 会话生命周期</td></tr>
<tr>
<td style="width:56px;text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">主线</td>
<td style="border:1px dashed rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.05);color:#8b95a1;padding:7px;text-align:center;width:14%">新建</td>
<td style="text-align:center;color:#8b95a1">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px;text-align:center;width:14%">连接中</td>
<td style="text-align:center;color:#8b95a1">→</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px;text-align:center;width:14%;font-weight:600">空闲</td>
<td style="color:#8b95a1;font-size:11.5px;padding-left:8px">连接建立后进入空闲，等待命令</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">会话内</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px;text-align:center;font-weight:600">空闲</td>
<td style="text-align:center;color:#8b95a1;font-size:13px">⇄</td>
<td colspan="2" style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px;text-align:center;font-weight:600">执行中</td>
<td colspan="2" style="color:#8b95a1;font-size:11.5px">同一会话内单飞行：命令串行，会话之间完全并行</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">事务</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px;text-align:center">执行中</td>
<td style="text-align:center;color:#8b95a1">→</td>
<td style="border:1px solid rgba(245,158,11,.65);border-radius:7px;background:rgba(245,158,11,.13);padding:7px;text-align:center">事务中<br><span style="color:#8b95a1;font-size:11px">存在未提交变更</span></td>
<td style="text-align:center;color:#8b95a1">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px;text-align:center">提交 或 回滚</td>
<td style="color:#8b95a1;font-size:11.5px;padding-left:8px">→ 回到空闲；未提交就关闭时先回滚</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">异常</td>
<td style="border:1px solid rgba(239,68,68,.55);border-radius:7px;background:rgba(239,68,68,.10);padding:7px;text-align:center">连接中断</td>
<td style="text-align:center;color:#8b95a1">→</td>
<td colspan="2" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px;text-align:center">空闲且无事务：允许重新连接</td>
<td colspan="2" style="color:#8b95a1;font-size:11.5px">存在未提交事务：一律报错，不静默重连</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">终止</td>
<td style="border:1px dashed rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.05);color:#8b95a1;padding:7px;text-align:center">关闭</td>
<td style="text-align:center;color:#8b95a1">→</td>
<td colspan="4" style="color:#8b95a1;font-size:11.5px">先回滚未提交事务，再断开连接；声明独占连接的 provider 同时释放物理连接</td>
</tr>
</table>

### 6.2 执行管道

| 规则 | 说明 |
| --- | --- |
| 单会话单飞行 | 每会话一把互斥锁，防止用户命令与网格翻页互相干扰 |
| 优先级 | 用户显式执行 高于 网格翻页重取 高于 元数据刷新 |
| 取消 | 取消令牌全程下传；PostgreSQL 用命令取消并可选终止后端；SQLite 用中断；Redis 断开重连 |
| 超时 | 默认 30 秒，连接级可配；超时立即失败，不自动重试 |
| 重试 | 仅对连接级瞬时错误重试一次；语句错误永不重试 |
| 预检 | 执行前的形状检查，只提示不阻断；生产连接上的命中升级为二次确认；不做解析、不改写语句、规则可关 |

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="13" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 5 · 查询执行流程</td></tr>
<tr>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">①</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">②</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">③</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">④</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">⑤</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">⑥</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">⑦</td>
</tr>
<tr>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">触发执行<br><span style="color:#8b95a1;font-size:11px">编辑器快捷键</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">入队排序<br><span style="color:#8b95a1;font-size:11px">用户命令可插队</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">取会话锁<br><span style="color:#8b95a1;font-size:11px">被占用则排队</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center">基类收口<br><span style="color:#8b95a1;font-size:11px">超时 · 取消 · 计时</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center">provider 执行<br><span style="color:#8b95a1;font-size:11px">语句或命令</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">结果存储<br><span style="color:#8b95a1;font-size:11px">视口缓存 · 上限 512 MB</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center;font-weight:600">呈现<br><span style="color:#8b95a1;font-size:11px;font-weight:400">网格或流式导出</span></td>
</tr>
<tr>
<td colspan="13" style="padding:8px 0 0">
<div style="border:1px dashed rgba(128,138,152,.4);border-radius:9px;background:rgba(128,138,152,.04);padding:7px">
<div style="color:#8b95a1;font-size:11px;text-align:center;padding-bottom:5px">⑤ 之后的三条支路，全部在基类收口，三个 provider 只负责执行与翻译</div>
<table border="0" cellspacing="0" cellpadding="3" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12px">
<tr>
<td style="width:32%;border:1px solid rgba(239,68,68,.5);border-radius:6px;background:rgba(239,68,68,.10);padding:6px;text-align:center">超时或取消 → 抛超时异常，界面可重试</td>
<td style="width:2%"></td>
<td style="width:32%;border:1px solid rgba(239,68,68,.5);border-radius:6px;background:rgba(239,68,68,.10);padding:6px;text-align:center">执行错误 → 统一错误码、位置与原文</td>
<td style="width:2%"></td>
<td style="width:32%;border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:6px;text-align:center">成功 → 构造结果集，进入存储</td>
</tr>
</table>
</div>
</td>
</tr>
<tr><td colspan="13" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:10px 0 0">超时默认 30 秒、连接级可配；语句错误永不重试，只有连接级瞬时错误重试一次</td></tr>
</table>

### 6.3 结果存储

- 只保留视口附近窗口（默认 5000 行），窗口外丢弃。
- 全局内存硬上限 512 MB，超限停止缓存新窗口，界面提示"已超出本地缓存，滚动将重新取数"。
- 大字段（超过 64 KB）与二进制不进入行缓存，只保留偏移与长度，点开时单条取回。
- 大对象查看器同样按块读取：文本按块、二进制给十六进制、常见图片按魔数给缩略图；超过上限只给统计与前若干字节，任何情况下都不整块载入。
- 导出走独立流式通道，不经过窗口缓存，避免大表导出打满内存。

### 6.4 结构缓存与摘要

- 首次连接只拉根节点，其余懒加载；快照落本地库，按连接与采集时间失效。
- 失效策略为库级整体作废，不做细粒度追踪。
- 结构摘要：按连接、选中对象、关键词生成 token 预算内（默认 2000）的结构描述，供智能体写 SQL 使用；界面补全复用同一份缓存，不重复查询。


结构摘要同时承载注释字段：表注释与列注释随结构一起缓存，未声明 Comments 能力位的 provider 该字段为空，界面必须区分“没有注释”与“引擎不支持”。

### 6.5 配置存储与单写者

- 本地库只允许界面进程写，通过进程级文件锁保证。
- CLI 与 MCP 只读连接配置与历史，自己的会话日志写到独立目录。
- 未保存文档的恢复日志只属于界面进程。

### 6.6 凭据存储

统一接口，四段降级，界面明示当前实现：

| 顺序 | 平台 | 实现 |
| --- | --- | --- |
| 1 | macOS | 系统钥匙串 |
| 2 | Windows | 用户级数据保护接口 |
| 3 | Linux | libsecret 与 Secret Service |
| 4 | 以上均不可用 | 主密码加密文件（强哈希派生加认证加密） |

麒麟 V10 服务器版常无 Secret Service，第 4 段是必需路径而非兜底。

### 6.7 事务模型

- 显式事务，界面有明确状态指示。
- 存在未提交事务时，关闭标签或连接一律二次确认。
- 智能体发起的事务必须带存活时限（默认 60 秒），到期强制回滚。
- 保存点可选实现；Redis 仅支持命令队列式事务。

### 6.8 只读锁

| Provider | 实现方式 |
| --- | --- |
| PostgreSQL | 会话级只读事务特征加默认只读事务 |
| SQLite | 连接级查询只读开关 |
| Redis | 有 ACL 时由服务端拒绝写命令；无 ACL 时只能客户端按命令白名单拦截，属事实例外 |

除 Redis 无 ACL 这一种情形外，客户端不做语句文本判断。只读连接上的写操作由数据库返回错误，工具只负责翻译。

Redis 的事实例外要写清楚：没有配置 ACL 时，服务端不存在可强制只读的位置，只能在客户端按命令白名单拦截。这类连接在界面、CLI 输出与 MCP 返回值里必须标注为只读由客户端拦截、非服务端强制，不允许与真正的服务端强制显示成同一个状态。工具在连接时检查当前用户的 ACL 规则，能判定为服务端强制就按服务端强制标注；判定不了就按例外标注，不许猜。要让只读真正成立，只能由用户在 Redis 侧配 ACL，工具负责提示缺什么，不代为修改服务端配置。

---

### 6.9 批量写入与导入

导入不是第二条写路径。它复用执行管道、复用事务模型、复用审计，唯一新增的是"读源文件并分批喂给管道"这一层，且这一层不认识数据库，只认识行。

分批边界由会话的事务状态决定：自动提交会话按批提交，显式事务会话整批一次提交。已提交批次不回滚，这是事实，界面在开始前就要说明，不能在取消时才告知。

错误策略只有三种，必须由用户显式选择，没有默认值：遇错中止、跳过并记录、整批单事务。选第三种时若数据量超过会话阈值，直接提示改用分批，不做静默降级。

报告是独立产物：成功行数、跳过行数、失败行号与原因。报告可导出，字段不含整行原文以外的内容。

不做建表推导。目标表必须已存在，列映射由用户确认，缺列不猜。

### 6.10 结构变更

结构变更只有一条执行路径：先生成 DDL 文本，再把它当作普通语句交给执行管道，经审批、事务、审计，与手工执行完全一致。界面上"改表"只是 DDL 的生成器，不是一条捷径。

由此得到两个硬约束：第一，任何结构变更都必须能在审批记录里看到完整 DDL 文本；第二，不存在绕过审批的隐藏入口，包括智能体。

提交前用结构摘要做并发校验：打开编辑器时记下目标节点摘要，提交时重新取一次，不一致即中止并要求重新加载。理由是结构变更的冲突代价远高于数据行，不能像改一行数据那样靠列比对兜底。

provider 必须声明结构变更是否可回滚。不支持事务性 DDL 的，界面在提交前标注不可回滚并要求二次确认，不因为"大多数情况没事"而省略。

### 6.11 结构比较

比较在结构摘要层做，不在 DDL 文本上做 diff。文本 diff 会被格式、顺序、注释干扰，产生大量假差异，用户看两次就不再用。

归一规则由 provider 提供：标识符大小写与引号、类型别名、默认值表达式、自增与序列的等价写法。归一后仍不同的才算差异。

比较面只读，产出差异树与迁移脚本。脚本默认只展示，执行必须回到编辑器或结构编辑器，走 6.10 的同一条路径。比较界面不放执行按钮，这是刻意的。

不做数据比较，不做双向同步，不保存比较历史。

### 6.12 会话监视

活动会话与锁查询是对系统视图的只读查询，不引入常驻轮询：页面打开才查，关闭即停，间隔可暂停。

权限不足时必须显示"无权查看"并给出所需权限名。用空列表代替"没有会话"是错误信息，会直接把排查引向反方向。

终止会话是写操作，走审批，并留痕。终止自己的会话不需要审批，但仍留痕。不提供自动杀会话、不提供锁等待告警推送。

三个 provider 里只有 PostgreSQL 提供活动会话与锁视图。SQLite 没有服务端会话概念，Redis 没有对应语义，二者能力位缺席，入口即缺席，不做模拟。
### 6.13 状态采集

状态面板是对系统视图的按需只读查询，不是常驻采集器。页面打开才查，关闭即停，不写本地库，不保留历史。

采集按卡片隔离：一项指标失败只影响它自己，其余照常显示。失败卡片显示错误与重试入口，不用 0 或空值占位——空值和真实的 0 在排查时是完全不同的两个结论。

每项指标必须带三个元信息：来源（系统视图或函数名）、采集时间、是否估算。第三方估算值（例如表膨胀）必须标注估算，不能与精确值并列呈现。

provider 未声明的指标显示为不支持，并说明为什么（版本不具备、语义不存在、权限不足三者区分开）。

频次上限由客户端控制：最短刷新间隔固定，不允许用户填 0 变成压测工具。这条不是体验问题，监控查询本身会把库压出问题。

Redis 的状态采集有一个必须提前说清的前提：版本、内存、命中率这类数据来自 INFO，而官方客户端把 INFO 归为管理命令，不打开 `AllowAdmin` 会直接在客户端被拒，报错文案指向"admin mode"。因此 Redis 连接要把"是否采集服务端状态"与"是否允许管理命令"做成同一个显式开关，打开时提示它扩大了客户端能力范围；未打开时状态页显示"需要开启管理命令"，而不是显示不支持或空值。别把这当成实现细节——它决定了这条连接到底被授予了多大权力。

不做历史趋势、不做图表、不做告警推送、不做容量预测。需要趋势就导出指标快照，交给外部系统。
### 6.14 采样与基数估计

采样是给智能体的上下文，不是给界面的展示，所以第一约束是不泄露数据，第二约束是不拖慢库。

优先用数据库自己的统计信息。统计信息存在时直接读，成本接近零；不存在时按主键或随机抽样取固定少量行，条数写死，不按表大小浮动。表大到抽样也嫌贵时，只返回结构加行数估算，不返回取值。

脱敏按类型定死，不按列名猜：文本只给前缀与长度，数值与日期只给范围，二进制不给值，凭据类列一律不采样。这条规则要写成表，不能散在代码里。

返回值必须标三种元信息：是统计还是抽样、采集时间、是否为估算。智能体拿到的每个数字都要能追溯来源，否则它会当成事实去写条件。

不允许为了更全面而做全表扫描。一次采样把生产库打慢，比生成一条不理想的 SQL 代价大得多。

### 6.15 结果集比较

结果集比较是纯内存操作，不碰数据库，也不产生任何写语句。

行匹配规则按可用信息依次降级：有主键用主键，无主键用全列匹配，都不成立时只做存在性比较并在界面上说明。降级必须显式告知，不能让用户以为做的是主键比较。

超过阈值行数时只比较已加载窗口，界面标注范围。把窗口内结论说成全量结论，是这类功能最容易犯的错。

比较产出只有两种：界面差异视图与导出文件。不生成同步语句、不写库、不做三方合并。要改数据就回编辑流程，走审批与审计。
### 6.16 对象定义获取

对象定义有两条来源，优先级固定：先取服务端原始定义，取不到才重建。

原始定义来自各 provider 自己的系统对象（PostgreSQL 的系统函数、SQLite 的 schema 表）。原样展示，只加高亮，不做改写、不做格式化。改写过的定义会被用户当成事实去比对，比看不到更糟。

重建只在服务端给不出定义时发生，而且必须在界面上常驻标注“由结构重建，可能与原定义不同”。重建要覆盖列、类型、可空、默认值、主键、索引与约束，不覆盖权限、表空间、存储参数这类结构缓存里没有的东西——缺的部分宁可不写，也不要写一个看起来完整其实不对的定义。

权限不足与对象不存在要分开报：前者说清缺什么权限，后者说清对象被谁删掉了。两种情况界面表现完全不同，合并成一个“无法查看”等于把排查方向堵死。

定义查看全程只读，不提供编辑入口。要改结构就去结构编辑器，走审批与事务。

### 6.17 轻量结构层与编辑器内检查

结构层回答"这段文本在结构上是什么"，不回答"它语义上对不对"。这条分工是 P7 的落地方式：一旦它开始做类型推导，就变成了一个不完整的 SQL 引擎，既做不对，也养不起。

**四个产出，别的不做。**

| 产出 | 内容 | 支撑什么 |
| --- | --- | --- |
| 语句区间 | 每条语句的起止偏移，正确跳过字符串、注释、引号标识符、PG 的美元引用 | 执行光标处语句、语句块高亮、折叠、大纲 |
| 子句标注 | 每个 token 落在哪个子句（SELECT、FROM、JOIN、ON、WHERE、GROUP BY、HAVING、ORDER BY、VALUES、SET） | 上下文过滤、候选排序 |
| 括号与嵌套栈 | 括号深度、每层对应的子句入口、不闭合时的降级位置 | 作用域边界、括号匹配高亮 |
| 别名登记 | 表名与别名的映射、别名可见的范围、子查询与 CTE 的名字占位 | 点号后的列候选、限定列名校验 |

容错是第一要求。识别失败只降级、不抛错，降级顺序固定为：带作用域 → 无作用域 → 纯词法 → 只给关键字。写了一半的语句、少一个右括号、引号没闭合，都必须仍有高亮和某种补全，不能因为"解析失败"就一片空白。

**检查只做四类。**

| 检查项 | 判据 | 级别 | 误报控制 |
| --- | --- | --- | --- |
| 未知词 | 不在方言关键字、函数、当前作用域对象、文档临时对象四张表里 | 错误 | 四张表必须全，缺一张就不启用这条 |

**词性分类先于判定。** 探针实测暴露过一类典型误报：`now()` 这类函数名、括号里的参数占位、类型名、别名声明之后的表别名，如果没有在词法阶段先归类，就会被当成列名成片标红，一条语句能刷出几百条假诊断。因此顺序固定为"先给每个词定类，再只对确定为标识符位置的词做列名比对"，判定不了的词一律静默。函数与类型清单来自方言事实，不写死在检查器里。
| 关键字拼写 | 未知词与关键字表距离不超过 2，取最近的唯一候选 | 警告 | 只是建议，不算错误，不画红只画虚下划线 |
| 未解析对象 | FROM、JOIN、UPDATE、INTO 后的对象在摘要里查不到 | 错误 | 只在摘要就绪且该层级已加载时启用 |
| 列名不存在 | 限定名：别名登记加摘要可判定；裸名：全作用域唯一命中才算 | 错误 | 裸名有歧义、作用域含 CTE 或子查询时一律静默 |

**明确不检查**：类型不匹配、聚合与分组误用、函数参数个数、语法结构纠错、跨库或跨模式的对象。这些都要求语义分析，归 P7 的禁区内。用户能在执行时从数据库拿到这些错误的原文与位置，那才是权威来源。

**元数据就绪门控。** 未解析对象与列名两类检查，必须等该连接的目标 schema 摘要落库之后才启用。未就绪时状态栏显示"结构加载中，检查暂缓"，波浪线一条都不画。大库分批加载时，只对已加载的层级范围做检查，范围外在文档顶部给一行说明，而不是逐条标红。断线或离线时退回只做拼写检查。这条优先级高于检查本身：一个刚打开就满屏报错的工具，用户不会再信任它后面的任何提示。

**诊断的生命周期。** 诊断必须与它所属的文档版本绑定：文本一变更，旧诊断立即整体失效并清除，等下一次防抖窗口结束再重算。不允许用上一次的偏移区间去染新文本——探针第一版就踩了这个坑，清空重输之后旧的偏移落在了 `from`、`where` 上，界面上看起来像关键字报错，实际诊断只有一处。这条不是渲染细节：一个会错位的波浪线，比没有波浪线更损害信任。同理，状态栏的检查文案也随文本变化清空，不能留上一轮的结果。

**性能预算。** 输入防抖 150 毫秒；单次检查 P95 不超过 100 毫秒，按 10 万行文档与上万张表的摘要测。增量方式是只重算改动行所在的语句区间，未改动的语句复用上次结论，不整篇重扫。5 万行以上只检查视口与光标所在语句，其余按需计算，这与 10.3 节的大文件降级是同一条线。

已测得的基线（AOT Release 产物，单条语句、60 次采样取 P95，三平台）：2.5 KB 语句 1.4 至 4.4 毫秒，12 KB 语句 2.9 至 8.9 毫秒，48 KB 语句 45 至 69 毫秒。结论有两条：语句长度本身不是瓶颈，12 KB 离预算还有一个数量级；真正吃掉预算的是诊断条数——同一批语料在 12 KB 时产出 509 条诊断、48 KB 时产出 1637 条，耗时随条数近似二次增长（每条诊断都要在候选集上算编辑距离）。所以去重、词性分类、候选集剪枝是性能手段，不只是正确性手段。48 KB 的极端语句已经贴到预算边缘，单次最坏观测到 116 毫秒。

**修复动作的纪律。** 拼写建议的修复只做一处文本区间替换，改一个词就结束，不重排、不格式化、不顺手修别的。不提供"全部修复"：在一堆不确定处批量改，比不改更危险。

**分层落点。** 结构层只产出区间与符号，不认识数据库；核心层把结构结论、结构摘要、方言事实三者合成候选与诊断；编辑器只负责触发、渲染波浪线与弹窗。诊断结果只存在于内存，不落库、不进审计，重开文档即重算。

Redis 的命令控制台不适用本节：它没有 SQL，只有命令名与键名候选，走的是 CommandConsole 能力位那一套。

## 7. Provider 规范

### 7.1 统一要求

每个 provider 必须：实现三个核心方法、实现异常翻译、声明能力位、通过契约测试套件（见 16.1 节）、不引用核心层与界面层。实现分两族，族内共用一套公共代码：关系型族由 Providers.Sql.Common 承担会话骨架、目录遍历、类型映射表与分页包装，各库只提供连接工厂、四段元数据查询与方言开关，成员为 PostgreSQL、SQLite 及后续 MySQL、SQL Server、Oracle、达梦、金仓；命令式族共用键值树、命令控制台与值查看器；协议与连接一律复用官方驱动（Redis 用 StackExchange.Redis），provider 只做命令语法与值的结构映射，成员为 Redis 及后续 MongoDB、Elasticsearch。差异体现在声明上，不体现在流程上。



**Providers.Sql.Common 的边界。** 它只承担关系型族内重复的那部分实现，不承担以下四类，越界即视为设计缺陷：

- 不做语句解析、改写与格式化：语句的结构识别由独立的 6.17 结构层承担，Sql.Common 不参与；方言语义分析一律不做；格式化不属于任何 provider。工具始终展示原始文本。
- 不承担执行管道：队列、优先级、超时、取消都在核心层，provider 侧只有执行与翻译。
- 不承载命令式族：键值树、命令控制台、值查看器不属于它，也不为"将来可能用到"预留抽象。
- 不被上层引用：只允许具体 provider 引用它，核心层与界面层不感知它的存在。

判断标准：一段代码只有关系型库需要、且两个以上关系型库写法相同，才进这个工程。

方言事实随实现程序集内置：关键字表、常用函数签名、标识符引用与大小写折叠规则，由声明了 Sql 能力位的 provider 一并提供（见 5.5 节）。它们的数据形态三家一致，内容各写各的，不被 Sql.Common 统一——关键字表是方言事实，不是可复用的实现。
### 7.2 映射对照

| 维度 | PostgreSQL | SQLite | Redis |
| --- | --- | --- | --- |
| 命令文本 | 标准 SQL | 标准 SQL | 命令行语法 |
| 结构根 | 数据库 | 当前文件 | 逻辑库，db0 起 |
| 层级 | 库、模式、表、列与索引约束 | 表、列与索引外键 | 库、键、成员 |
| 元数据源 | 系统目录表 | 内置 PRAGMA 查询 | 扫描、类型、编码查询 |
| 分页 | 偏移与行数 | 偏移与行数 | 扫描游标，走请求的游标字段 |
| 事务 | 显式事务与保存点 | 同左 | 命令队列、提交、丢弃 |
| 错误码 | 五位状态码 | 驱动结果码 | 错误前缀 |
| 取消 | 命令取消，可选终止后端 | 中断 | 断开重连 |
| 类型处理 | 显式映射，逐类型实现 | 类型亲和性 | 统一按字符串归一 |

### 7.3 PostgreSQL

- 统一数据源构建器，显式枚举映射；JSON、数组、大数、二进制均手写映射，不依赖通用取值。
- 服务端版本差异在 provider 内部做分支，不外溢到上层。
- 导出优先使用服务端原生命令流，避免二次序列化。

### 7.4 Redis

Redis 走复用路线：协议与连接交给 StackExchange.Redis，DataSurf.Providers.Redis 只做会话适配与语义映射。自研一个 RESP3 客户端在功能上不难，难在长期维护：集群重定向、哨兵切换、超时与重连、RESP3 的推送与流水线语义，这些在官方客户端里已经打磨多年，重写等于把它们重新踩一遍，之后每次服务端版本变化还要跟。

适配层四项职责，也是这个 provider 的全部代码量（约 300 至 400 行）：

- 命令通道：任意命令走官方客户端的 ad-hoc 入口，按"原样命令、原样回包"转成统一结果集，编辑器里输入什么就发什么，不做二次语法改写。
- 结构映射：把扫描游标、键类型探测映射成结构树节点；键层用扫描增量拉取，禁止遍历全库。
- 类型渲染：字符串、哈希、列表、集合、有序集合、流，由统一的值查看器按类型呈现，与 SQL 结果集共用控件。
- 语义对齐：超时、取消、只读约束、命令白名单翻译成会话层的统一语义。Redis 的取消是断开重连，适配层显式声明这一点，不假装能中途打断。

保留的三条硬约束：

- 拓扑：单机、哨兵、集群由连接配置决定，重定向由官方客户端内部消化，provider 不感知。
- 键浏览一律使用扫描，禁止遍历全库命令。
- 写命令白名单；清库、配置修改、遍历全库、关闭服务等命令永久拒绝。

AOT 已从"未定项"变成"已定结论"：三平台 NativeAOT 发布后，PING、SET/GET、发布订阅、RESP2 与 RESP3 两种协议切换全部跑通，IL 告警为零；对真实实例（Redis 8.12 单机）与容器实例（Redis 7.4）都验过。自研客户端这条兜底路线不进入排期，只留作将来官方客户端出现长期停滞时的备选。

一条必须记住的运维事实：读服务端信息（INFO、内存、命中率、版本）在官方客户端里属于管理命令，不打开 `AllowAdmin` 会被客户端自己拒掉，报错文案是"unless admin mode is enabled"，与网络和服务端 ACL 都无关。监控面板要用这些数据，就得显式开启这个模式，并在界面上说明它扩大了客户端能力范围，不能偷偷开。

### 7.5 新增 provider 的落地流程

新增数据库不是改架构，是按既定轨道走一遍。真正的成本在方言适配与裁剪告警，接口实现只占很小一部分。

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="11" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 6 · 新增一个数据库 provider 的落地流程</td></tr>
<tr>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">①</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">②</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">③</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">④</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">⑤</td>
<td style="width:2%"></td>
<td style="text-align:center;color:#8b95a1;font-size:10.5px;letter-spacing:0.06em">⑥</td>
</tr>
<tr>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px 6px;text-align:center;vertical-align:middle">确定所属族<br><span style="color:#8b95a1;font-size:11px">关系型或命令式</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="padding:0;vertical-align:middle">
<div style="border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:6px;text-align:center;margin-bottom:4px">关系型：继承 SQL 会话基类<br><span style="color:#8b95a1;font-size:11px">四段元数据查询 · 类型映射 · 方言开关</span></div>
<div style="border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:6px;text-align:center">命令式：继承命令式基类<br><span style="color:#8b95a1;font-size:11px">命令语法 · 值结构解析</span></div>
</td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px 6px;text-align:center;vertical-align:middle">注册与引用<br><span style="color:#8b95a1;font-size:11px">可执行项目一行 · 依赖清单</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:8px 6px;text-align:center;vertical-align:middle">接入契约测试<br><span style="color:#8b95a1;font-size:11px">底座全过 · 能力位用例开启</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(245,158,11,.65);border-radius:7px;background:rgba(245,158,11,.13);padding:8px 6px;text-align:center;vertical-align:middle">裁剪告警清零<br><span style="color:#8b95a1;font-size:11px">必要时补保留描述</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:8px 6px;text-align:center;vertical-align:middle;font-weight:600">三平台冒烟<br><span style="color:#8b95a1;font-size:11px;font-weight:400">重新打包发版</span></td>
</tr>
<tr><td colspan="11" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:10px 0 0">六个步骤落在三个文件位置：新目录、可执行项目的注册清单、契约测试的项目引用；主要工作量在方言适配与裁剪告警</td></tr>
</table>

分工上：方言适配由熟悉该数据库的人做，契约测试与 AOT 冒烟由构建流程强制，二者都不依赖人工评审。

### 7.6 时间、数值与排序口径

| 维度 | 口径 |
| --- | --- |
| 传输 | 一律 UTC，驱动层的时区转换关闭 |
| 显示 | 按连接级时区设置，默认系统时区，状态栏显示当前时区 |
| 无时区时间 | timestamp 不做换算，原样呈现，编辑框不标时区 |
| 带时区时间 | timestamptz 换算后显示，编辑框标注时区，写回前转回 UTC |
| 定点数 | numeric 按定点处理，禁止经浮点中转，保留原始精度与标度 |
| 整数 | 64 位有符号为上限，超限按字符串呈现并在网格内标记 |
| 特殊值 | NaN 与 Infinity 单独呈现，不参与排序与聚合 |
| 排序 | 两级：列头箭头默认带排序子句回数据库重查；显式选择本页排序时只在已加载行内重排，界面必须标注仅本页；查询结果集要换序只能改语句重查 |
| 过滤 | 两级：本地筛选与文本搜索的过滤行只作用于已加载行，不发请求；服务端 WHERE 字段只对表与视图数据编辑器提供，查询结果集不自动包装子查询，只给送入编辑器的入口 |
| 标识符 | 引用符、大小写折叠、长度上限由方言开关声明，编辑器只做提示不做改写 |
---

## 8. Workspace 层

### 8.1 文档模型

| 字段 | 说明 |
| --- | --- |
| 标识与标题 | 标签展示名，可重命名 |
| 文本 | 当前内容 |
| 脏标记 | 是否有未保存修改 |
| 连接 | 关联的连接配置 |
| 来源 | 人类创建，或智能体（会话、模型、时间） |
| 最近错误 | 用于状态栏与上下文回读 |

文档生命周期：新建、编辑、执行、保存或丢弃。崩溃恢复按 5 秒节流落盘，重启时提示恢复。标签按连接分组，切换连接不销毁文档。

### 8.2 意图

智能体操作界面只允许通过意图，**禁止直接触碰控件或视图模型属性**。

| 意图 | 作用 | 说明 |
| --- | --- | --- |
| 打开查询草稿 | 在指定位置写入 SQL 草稿 | 三种模式：新标签、替换选区、追加 |
| 定位对象 | 在结构树上展开并高亮 | 输入为连接与节点路径 |
| 显示结果 | 切换到指定文档的结果页 | 输入为文档标识 |
| 高亮区间 | 在编辑器中标识一段内容 | 用于"我改的是这里" |
| 请求确认 | 弹出确认并返回结果 | 不可绕过的审批入口 |

执行语义：

- 每个意图返回回执（文档标识、成功或失败、失败原因），智能体据此继续。
- 意图在界面线程执行，通过调度器抽象；无界面环境下返回"界面不可用"，**不静默丢弃**。
- 意图带幂等键，重复投递不产生重复标签。

### 8.3 上下文快照

| 字段 | 用途 |
| --- | --- |
| 当前连接 | 决定语法与结构来源 |
| 当前文档与选中文本 | 让智能体知道"你在看什么" |
| 当前结构路径 | 缩小表名猜测范围 |
| 最近错误 | 支持"帮我修这条语句" |
| 打开文档数 | 判断注入到新标签是否合理 |

没有这个回读，智能体只能凭空编表名，生成的 SQL 必然不可用。

### 8.4 写入纪律

| 规则 | 说明 |
| --- | --- |
| 注入即草稿 | 绝不自动执行、绝不自动保存 |
| 单写者 | 同一文档同时只有一个写入者，写入前检查脏标记与文档锁 |
| 不抢输入 | 活动编辑区最近 200 毫秒有输入时，注入排队或改为侧栏提示 |
| 单次撤销 | 一次注入合成一个撤销单元 |
| 脏文档保护 | 已有未保存内容时默认新开标签，不替换 |
| 来源可追溯 | 标签显示来源角标，悬停可见会话、模型、时间 |

### 8.5 端到端流程

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="8" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 7 · 智能体生成 SQL 并呈现到界面</td></tr>
<tr>
<td style="width:52px;text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">智能体</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">读上下文快照<br><span style="color:#8b95a1;font-size:11px">连接 · 选中 · 结构路径 · 最近错误</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">拉结构摘要<br><span style="color:#8b95a1;font-size:11px">token 预算 2000</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center">生成 SQL<br><span style="color:#8b95a1;font-size:11px">不落库，不执行</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center;font-weight:600">发起"打开查询草稿"意图</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">工作区</td>
<td colspan="3" style="border:1px solid rgba(245,158,11,.65);border-radius:7px;background:rgba(245,158,11,.13);padding:7px 6px;text-align:center">校验：文档锁 · 脏标记 · 输入节流<br><span style="color:#8b95a1;font-size:11px">无界面环境显式失败，不静默成功</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td colspan="3" style="padding:0">
<div style="border:1px dashed rgba(128,138,152,.45);border-radius:6px;background:rgba(128,138,152,.05);color:#8b95a1;padding:5px;text-align:center;margin-bottom:4px">冲突：排队或转侧栏提示，不覆盖用户输入</div>
<div style="border:1px solid rgba(59,130,246,.55);border-radius:6px;background:rgba(59,130,246,.12);padding:5px;text-align:center">通过：切到界面线程</div>
</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">界面</td>
<td colspan="3" style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center">生成草稿标签<br><span style="color:#8b95a1;font-size:11px">来源角标 · 单次撤销单元 · 光标定位 · 不执行</span></td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td colspan="3" style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center;font-weight:600">人类查看：执行 · 修改 · 丢弃</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">支路</td>
<td colspan="7" style="border:1px solid rgba(239,68,68,.5);border-radius:7px;background:rgba(239,68,68,.10);padding:7px 6px;text-align:center">智能体请求直接执行且为写操作 → 审批弹窗（语句预览与影响估算）；无界面环境直接拒绝</td>
</tr>
<tr><td colspan="8" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:10px 0 0">智能体只能提案，执行权始终在人类；草稿是普通文档，可编辑可保存，但没有"已执行"这个状态</td></tr>
</table>

---

## 9. Agent 接入层

### 9.1 命令模型

CLI 与 MCP 共用一套命令与处理器，不各自实现业务。

| 命令 | 参数 | 输出 |
| --- | --- | --- |
| 查询 | 连接、语句、行数、游标 | 结果集 |
| 结构描述 | 连接、节点路径 | 节点列表 |
| 结构搜索 | 连接、模式、上限 | 匹配节点 |
| 执行计划 | 连接、语句 | 计划摘要与成本 |
| 脚本执行 | 连接、语句集、遇错是否继续 | 逐条结果 |
| 导出 | 连接、语句、格式、路径 | 文件与行数 |
| 连接列表 | 无 | 可用连接，按可见性过滤 |
| 命令执行 | 连接、命令、参数、是否允许写 | 原始回包 |
| 读取上下文 | 无 | 当前连接、文档、选中文本、结构路径 |
| 生成草稿 | 语句、模式、标题 | 文档标识 |
| 导入 | 连接、源、目标表、列映射、错误策略 | 导入报告 |
| 改表 | 连接、目标节点、变更集 | 生成的 DDL 与执行结果 |
| 结构比较 | 左连接、右连接、比较范围 | 差异树与迁移脚本 |
| 会话列表 | 连接、过滤条件 | 活动会话与锁关系 |
| 状态 | 连接、指标范围 | 指标快照，含来源与采集时间 |

M1–M4 是前十条；后五条随 M5 加入，加入方式是追加，不改前十条的名称与参数。

MCP 的工具调用与 CLI 的子命令落到同一个处理器，再经执行管道执行——护栏只需写一遍。

### 9.2 CLI

命令数在 M1–M4 固定为 10 个，M5 增至 15 个，与 MCP 工具一一对应；手写参数解析，零依赖、零 AOT 风险。另有一个诊断子命令，只做本地运维导出，不进入命令模型，也不通过 MCP 暴露。

| 约定 | 说明 |
| --- | --- |
| 公共参数 | 连接、JSON 输出、行数上限、超时、是否允许写 |
| 退出码 | 0 成功；1 用法错误；2 执行失败；3 需要确认但被拒绝 |
| 定位 | 接入面与测试台，不做交互式 REPL |

### 9.3 MCP

stdio 上的 JSON-RPC 2.0，一个客户端一个进程。

| 工具 | 必需能力位 | 护栏 |
| --- | --- | --- |
| 连接列表 | 全部 | 只返回标记为允许智能体访问的连接，默认全拒 |
| 结构描述 | Sql 或 KeyValueBrowse | 分页返回，不吐完整定义；采样必须显式请求且按 6.14 脱敏 |
| 结构搜索 | Sql 或 KeyValueBrowse | 结果上限 200 条 |
| 查询 | Sql | 默认只读；行数上限、超时、结果截断 |
| 执行计划 | Explain | 返回成本估算与计划摘要 |
| 命令执行 | CommandConsole | 白名单；写命令需显式允许 |
| 脚本执行 | Sql | 需显式允许写，逐条审计 |
| 导出 | Sql | 只能写工作目录内路径 |
| 读取上下文 | 全部 | 只读快照 |
| 生成草稿 | 全部 | 生成草稿，返回文档标识 |
| 导入 | BulkWrite | 必须显式允许写；只接受工作目录内源文件；报告随调用返回 |
| 改表 | SchemaEdit | 默认关闭；返回生成的 DDL，执行仍走审批 |
| 结构比较 | SchemaDiff | 只读，返回差异与脚本，不执行 |
| 会话列表 | SessionMonitor | 只读；终止会话不在工具范围内 |
| 状态 | Metrics | 只读；返回来源与采集时间；不含历史 |

**截断协议。** 返回列定义、类型、截断后的行、行数估算、是否还有更多、游标。默认 100 行，上限 1000。翻页使用不透明游标，尽量幂等。

**事务纪律。** MCP 会话不自动开启事务；开启事务必须带存活时限，默认 60 秒，超时强制回滚。

**审计。** 每条命令记录连接、主体、会话标识、原文、耗时、影响行数、状态，落本地库，界面内可查。

### 9.4 进程形态

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 8 · 启动模式分发</td></tr>
<tr><td colspan="7" style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px;text-align:center;font-weight:600">单可执行文件</td></tr>
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.3">↓</td></tr>
<tr><td colspan="7" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px;text-align:center">参数解析</td></tr>
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.3">↓ 四路分发</td></tr>
<tr>
<td style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px 6px;text-align:center;width:24%">无参数<br><span style="color:#8b95a1;font-size:11px">↑ 图形界面：常驻窗口，隐藏控制台</span></td>
<td style="width:1.3%"></td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center;width:24%">无界面参数<br><span style="color:#8b95a1;font-size:11px">常驻服务：供本地接管与复用</span></td>
<td style="width:1.3%"></td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center;width:24%">MCP 子命令<br><span style="color:#8b95a1;font-size:11px">stdio JSON-RPC，面向智能体</span></td>
<td style="width:1.3%"></td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center;width:24%">查询等子命令<br><span style="color:#8b95a1;font-size:11px">一次性命令，退出码即结果</span></td>
</tr>
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:12px;line-height:1.3;padding-top:4px">↓ 汇合</td></tr>
<tr><td colspan="7" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px;text-align:center">统一组合根：工作区 · 核心 · 三个 provider　<span style="color:#8b95a1;font-size:11px">四个入口共用一个容器，不各建一套</span></td></tr>
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:10px 0 0">Windows 需以控制台子系统构建才能有标准输出，图形模式启动时隐藏控制台窗口；CLI 与 MCP 的输出只有一条通道</td></tr>
</table>

### 9.5 接管运行实例

| 形态 | 场景 | 实现 |
| --- | --- | --- |
| 进程内 | 智能体内嵌于同一进程 | 直接调用意图总线 |
| 进程外 | 外部 MCP 客户端驱动桌面实例 | 命名管道，限当前用户访问；桌面进程为服务端 |

进程外形态下，MCP 进程只做协议转换，业务仍是桌面进程内的同一套工作区与核心。因为入口是命令模型而非界面事件，这层不需要改核心。

---

## 10. 界面层

### 10.1 外壳

单窗口：左侧连接与结构树，中部标签区（编辑器、结果、消息），右侧可选上下文面板。全部使用编译期绑定。

### 10.2 自研网格的理由

通用数据表格控件的列绑定走字符串路径，AOT 下不可靠；且结果展示本就需要自定义渲染（空值灰斜体、二进制缩略、长文本截断、类型着色）。自研基于条目重复器的虚拟化，固定行高加列宽向量，同时满足性能与 AOT 要求。

编辑器的选择按类型种类，不按 provider 的类型名。契约层给的是种类（整数、定点、浮点、布尔、日期、带时区时间戳、不带时区时间戳、文本、二进制、JSON、数组、枚举、未知），界面按种类配编辑器，provider 只在映射表里声明自己的类型名属于哪一类。新增一个数据库时只补映射，不改界面代码。未知种类一律退化为文本编辑并显式标注，不猜。

所有写操作在执行前必须能看到最终语句：数据编辑的提交、结构变更生成的 DDL、导入的分批语句，三处都一样。这不是便利功能，是让写入可审的前提——看不见的写操作无法被判断对错，也无法在出事后复盘。

### 10.3 编辑器

- 高亮：自研词法分析（SQL 与 Redis 命令两套规则），增量解析，不构建语法树；关键字与函数名取自方言事实，不写死在编辑器里。
- 补全：候选由核心层的补全聚合器给出——结构层提供上下文，结构摘要提供对象，方言事实提供关键字与签名——编辑器只负责弹窗与插入。FROM 后给表、SELECT 后给列、点号展开按别名登记的列、首词给命令名。
- 检查：只做 6.17 节那四类，波浪线与建议由聚合器给出，编辑器只渲染；结构未就绪时编辑器不得自行兜底判断。
- 大文件：5 万行以上关闭行内诊断、括号匹配等装饰，仅保留高亮与折叠；诊断范围收缩到视口与光标所在语句。

### 10.4 键盘与焦点

- 四个焦点域：结构树、编辑器、结果网格、侧栏。域内 Tab 循环，F6 在域间轮转，当前域有细边框提示。
- 网格：方向键移动，Enter 进入编辑，Esc 退出编辑，PageUp 与 PageDown 翻页，Ctrl+Enter 提交。编辑中方向键只移动光标，不切换单元格。
- 编辑器：Tab 插入缩进而非移出焦点，Ctrl+Tab 切标签；执行快捷键的作用域是当前文档，全局快捷键不覆盖编辑器输入。
- 撤销栈按文档组织，不按控件；切标签、切焦点都不丢撤销历史。
- 快捷键只在一处注册：命令层声明命令，界面声明绑定，冲突在启动时检测并报错，不做静默覆盖。
- 可访问性：网格暴露行列语义与单元格朗读，按钮与选项卡可键盘触达。这不是加分项，是桌面工具的底线。

### 10.5 编辑器能力基线

编辑器是主功能，不能只靠零散描述验收。这份基线借的是编程编辑器通行能力清单的组织方式，不引入协议本身——协议在单进程内没有收益，理由见 6.17 的分层落点。清单上列"做"的必须有验收条目，列"不做"的写进边界后不再讨论。

| 能力 | 落点 | 决定 | 约束 |
| --- | --- | --- | --- |
| 补全与候选详情 | F20 | 做 | 详情懒加载，不允许为了一条描述去查库 |
| 签名提示 | F20，数据来自方言事实 | 做 | 查不到签名就不提示，不猜参数 |
| 悬浮 | 本地摘要与结构层 | 做 | 分两层，见下 |
| 诊断与严重级 | F45，两条链路 | 做 | 错误与警告分开显示、分开开关 |
| 代码动作 | F45 | 只做拼写一键改 | 只替换一个词，不重排 |
| 语法高亮 | 自研词法 | 做 | 不依赖结构层，结构层出错也必须有高亮 |
| 折叠范围 | 结构层的语句区间 | 做 | 与执行粒度共用同一套区间，不许两套切分 |
| 文档符号 | F43 大纲 | 做 | 按语句切分，不建语法树 |
| 增量同步 | 结构层 | 做 | 只重算改动语句区间 |
| 请求节流与取消 | 核心层聚合器 | 做 | 规则见下 |
| 内联提示 | F20 | 做 | 逐类可关，默认开 |
| 重命名与查找引用 | 无 | 不做 | 需要语法树与影响分析，见 1.2 节 |
| 格式化 | F20 | 做 | 幂等，只动空白与关键字大小写 |

三条固定行为，写死以免实现时各写一套：

- **节流与取消。** 输入防抖 150 毫秒；每次发起新计算即作废上一次未完成的请求，过期结果一律丢弃，不得插入文档、不得让候选列表闪烁。结构摘要刷新不打断输入，只更新后续结果。
- **悬浮分层。** 第一层来自本地摘要与结构层（类型、可空、注释首行），立即出，不发请求；第二层是完整定义与引用关系（F42），显式按键才取，绝不自动查库。
- **内联提示默认开、按类可关。** 类型、外键关系、行数估计三类各自独立开关，关闭状态按文档保存，不写全局设置。

这条基线的用途是防偷工：新增一项编辑器功能时先问它落在上表哪一行；落在"不做"行的，直接引用 1.2 节，不再单开讨论。

---

## 11. NativeAOT 规范

### 11.1 构建属性

| 属性 | 取值 | 原因 |
| --- | --- | --- |
| 目标框架 | 与运行时一致 | 无多目标复杂度 |
| 发布 AOT | 开启 | 硬性要求 |
| 裁剪模式 | 完全 | 体积与启动 |
| 全球化 | 混合模式 | 保留中文排序与大小写规则，同时控制体积 |
| 编译期绑定 | 全局开启 | 去除反射绑定 |
| JSON 反射 | 全局关闭 | 强制源生成 |
| 裁剪分析器 | 开启且告警即错误 | 尽早暴露 |
| 单文件发布 | 不使用 | 与 AOT 互斥 |
| 不变全球化 | 不使用 | 中文排序会错 |

### 11.2 禁用清单

程序集类型枚举、动态程序集加载、反射构造、字符串到类型解析、运行时界面标记解析、动态数据表、二进制序列化器、表达式编译、运行时生成代码、反射式 JSON、反射式校验。

由分析器加代码评审双重拦截。

### 11.3 边界

- 反射与裁剪风险只允许出现在三个 provider 程序集及它们引用的驱动内；驱动带来的风险用保留描述或换驱动处置，不外溢到上层。
- 需要保留元数据时，描述文件放在对应 provider 项目，并注明原因。
- 依赖注入全部手写工厂委托，不使用扫描式注册。

### 11.4 CI 门禁

1. 编译告警即错误（含裁剪分析器）。
2. 三 provider 契约测试。
3. 三平台 AOT 发布，告警即失败。
4. AOT 产物功能断言：不是"启动成功、退出码为零"，而是把关键能力逐项跑出来并断言结果——连库取回数据、补齐与检查返回期望条数、补全弹层真的可见、弹层内容真的渲染。
5. 真实元数据断言：起一个带元数据的数据库容器，用 AOT 产物连上去拉列，再断言检查结论命中真实列名。
6. 耗时断言：固定语料下 P95 超预算即失败，阈值写在用例里而不是靠人看日志。
7. 架构约束测试（依赖方向、禁用接口）。

第 4 条是被一次静默失效逼出来的，代价必须记住：MCP SDK 在裁剪之后，工具类型被删掉，服务照样启动、照样监听、照样零 IL 告警，但对外宣称"没有任何工具"。编译器与裁剪分析器都没有能力判断"这个类型是不是该保留"，只有跑一次真实调用才能发现。所以门禁的判据是行为，不是告警数；告警数为零只证明没人报错，不证明功能还在。凡是靠反射注册、靠约定发现、靠扫描装配的东西，都必须配一条功能断言。

---

## 12. 安全模型

| 面 | 措施 |
| --- | --- |
| 凭据 | 四段降级，明文永不落盘 |
| 只读 | 服务端强制，见 6.8 节；Redis 无 ACL 时为客户端拦截的事实例外，必须显式标注 |
| 写操作 | 命令层审批，无界面环境默认拒绝 |
| 智能体暴露 | 连接级开关，默认全拒 |
| 本地进程间通信 | 命名管道限当前用户，带会话令牌握手 |
| 审计 | 写操作与脚本执行全量留痕，只追加；读操作按会话摘要记录，取舍见 12.1 |
| 配置包 | 导出不含凭据；导入先校验签名与版本，未签名需显式确认，校验失败不允许跳过 |
| 导出路径 | 限制在工作目录与用户选定目录内 |

<table border="0" cellspacing="0" cellpadding="4" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12.5px;line-height:1.45;color-scheme:light dark">
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 10px">图 9 · 只读强制与写操作审批链路</td></tr>
<tr>
<td style="width:64px;text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">打开连接</td>
<td colspan="6" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px;text-align:center">连接建立，随后每次写操作都过两道闸门</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">闸门一<br><span style="font-size:10px">数据库侧</span></td>
<td style="border:1px solid rgba(245,158,11,.65);border-radius:7px;background:rgba(245,158,11,.13);padding:7px 6px;text-align:center">连接为只读？</td>
<td style="text-align:center;color:#8b95a1;font-size:11px">是 →</td>
<td colspan="2" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">服务端下发只读约束<br><span style="color:#8b95a1;font-size:11px">不做语句文本判断</span></td>
<td style="border:1px solid rgba(239,68,68,.5);border-radius:7px;background:rgba(239,68,68,.10);padding:7px 6px;text-align:center">写被数据库拒绝<br><span style="color:#8b95a1;font-size:11px">翻译错误码并提示</span></td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">闸门二<br><span style="font-size:10px">命令层</span></td>
<td style="border:1px solid rgba(245,158,11,.65);border-radius:7px;background:rgba(245,158,11,.13);padding:7px 6px;text-align:center">写操作来自<br>智能体？</td>
<td style="text-align:center;color:#8b95a1;font-size:11px">是 →</td>
<td style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px 6px;text-align:center">审批弹窗<br><span style="color:#8b95a1;font-size:11px">语句预览 · 影响估算</span></td>
<td style="border:1px solid rgba(239,68,68,.5);border-radius:7px;background:rgba(239,68,68,.10);padding:7px 6px;text-align:center">无界面环境<br>直接拒绝</td>
<td style="color:#8b95a1;font-size:11px;padding-left:4px">否，或已批准 ↓</td>
</tr>
<tr>
<td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:8px;vertical-align:middle">收口</td>
<td colspan="2" style="border:1px solid rgba(59,130,246,.55);border-radius:7px;background:rgba(59,130,246,.12);padding:7px;text-align:center;font-weight:600">执行</td>
<td style="text-align:center;color:#8b95a1;font-size:13px">→</td>
<td colspan="3" style="border:1px solid rgba(128,138,152,.45);border-radius:7px;background:rgba(128,138,152,.09);padding:7px;text-align:center">审计落库：连接 · 主体 · 原文 · 耗时 · 影响行数</td>
</tr>
<tr><td colspan="7" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:10px 0 0">只读在数据库侧生效，客户端不做语句文本判断；审批在命令层生效，CLI 与 MCP 绕不过去</td></tr>
</table>

### 12.1 审计范围与读操作取舍

当前只记写：写语句、脚本执行、审批结果，全量、只追加。读语句不进审计，进历史表（本地可搜索、可清空）。这个边界是刻意的，代价写在这里，以后放开时不必重新论证。

**读留痕的价值**

- 合规：企业环境要能回答“谁在什么时候查了哪些表、哪些键”，数据分级之后这条会变成硬要求。
- 事故回溯：误导出或误分享之前，最后一次读的对象与范围。
- 智能体可解释性：智能体读了哪些结构、哪些样本才生成这条语句，是排查错误建议的关键证据。

**代价**

- 量级：一次会话的读可达上千次，写通常个位数，差两到三个数量级；本地单文件库数周就能到千兆级。
- 敏感数据二次扩散：语句原文常含字面量（证件号、手机号、姓名条件），落盘等于把生产数据复制进本地库，而本地库的保护强度低于数据库。
- 交互延迟：同步落库会拖慢滚动与翻页，只能异步批量，崩溃时丢尾批。
- 清理责任：保留期、轮转、加密、导出都得配套，否则审计本身变成负债。

**建议方案（按代价递增分三段）**

| 段 | 记什么 | 量级 | 时点 |
| --- | --- | --- | --- |
| 默认 | 会话摘要：连接、主体、起止时间、语句数、触及的结构节点集合、导出行为、是否经智能体 | 每会话一条 | M3 与审计同步落地 |
| 可选 | 连接级开关“详细读审计”：语句指纹（归一化后语句加参数占位），不记字面量与结果值，按天轮转，保留期可配 | 每语句一条 | 生产库与合规库按需开启，不进 M1 |
| 不做 | 结果集快照、字段值留痕 | 无 | 明确不做 |

默认走会话摘要而非语句明细的理由：归因（谁、何时、碰了哪些对象）能覆盖绝大多数追责场景；语句明细的边际价值主要落在“具体是哪一行、哪些值”，而那正是最不该复制到本地库的部分。

**配套约束**

- 审计表只追加，界面不提供逐条删除；清理只走保留期任务，避免“先删证据再操作”。
- 详情开启后磁盘不足时，先停读明细、保住写审计，不整体降级。
- 审计与历史分表：历史可清空、可逐条删除，审计不可，两者不合并。

### 12.2 传输安全与证书

| 项 | 口径 |
| --- | --- |
| 默认 | 有 TLS 就用，无则明文直连，界面持续标注未加密；仅网络型 provider 适用，SQLite 无传输层 |
| 建议值 | 生产连接用完全校验，证书链与主机名同时校验 |
| 自签 CA | 连接级指定根证书文件，仅对该连接生效，不做全局信任 |
| 客户端证书 | 可选，随连接保存引用，证书本体走 6.6 节的四段降级 |
| 证书错误 | 不提供"永久忽略"开关；单次放行仅在连接级勾选，并在标题栏标记直到连接关闭 |
| SSH 隧道 | M4 接入，本地端口转发，凭据同源，复用通道工厂；细节见 12.3 |
| 代理 | SOCKS 与 HTTP CONNECT 同样走通道工厂，会话不感知 |

传输层不属于 provider 的实现细节：通道由通道工厂建立后交给 provider，provider 只拿到已加密的流。新增隧道或代理方式时不改任何 provider。
### 12.3 隧道与通道工厂

通道工厂是唯一建立传输通道的地方，直连、SSH 隧道、代理三种形态都在这里收口。会话拿到的永远是已建立的流，provider 不感知通道形态。

**选型（已定：SSH.NET 2026.0.1）。** 先排掉子进程方案：系统 ssh 客户端在 Windows 上是可选组件，口令认证与键盘交互几乎无法可靠完成（没有 sshpass，askpass 机制在 Windows 上不可依赖），而数据库用户里"只有账号密码"是常态，这条路线会在最常见场景直接失效；错误只能从 stderr 猜、子进程与端口回收要自己管，MCP 与 CLI 的无界面模式也没有交互能力。它只能作为托管库彻底不可用时的兜底，不进主路线。

托管库选 SSH.NET 的理由是成熟度而不是功能表：十多年生产使用、每年正常发版（2024、2025、2026 连续三个版本线），提供密钥、口令、键盘交互与多因素认证，本地、远程、动态三种转发，以及 SOCKS 与 HTTP 代理。SshSharp 功能更贴（ssh_config、known_hosts、ProxyJump），但 1.0 才在 2026 年 10 月发布、自述未做独立审计；Tmds.Ssh 仍是 0.x，接口会变。把生产库的入口押在两个月大的库上不划算。

**AOT 已经不是待验证项。** linux-x64 的 NativeAOT 产物里跑完了六条断言：口令认证连接、本地转发建立、经隧道查到 PostgreSQL 的 `select 1` 与当前库名、密钥认证执行命令、host key 与预期不符时连接被拒绝、隧道停止后本地端口不再监听。IL 告警为零。依赖链上的 BouncyCastle 2.7 在裁剪后没有出现类型缺失。

**三个设计落点。**

- 转发用库提供的本地转发对象，但生命周期归我们：隧道对象持有引用计数，绑定端口传 0 由系统分配，读回实际端口交给 provider，释放即停止并确认端口不再监听。不自己写监听循环——库里没有公开的直达通道原语，硬做等于绕到内部类型上，升级就碎。
- 不启用库的自动重连。断线后重连与否是会话层的决定（有未提交事务时一律失败），隧道不自我恢复。
- host key 校验自己实现：首次连接提示指纹、确认后写入已知记录；已知记录不一致一律拒绝并提示可能是中间人，不提供"仍然继续"。

**生命周期。** 隧道按连接维度建立与持有，引用计数归零即断开；同一连接下的多个会话共用一条隧道；会话重连优先复用现有隧道，隧道已断则重建。程序退出时先关闭会话再回收隧道，不留孤儿进程或监听端口。

**端口。** 本地转发端口由系统分配空闲端口，不提供固定端口配置，避免多连接并发时冲突。端口只在内存中持有，不写入配置。

**密钥与主机校验。** 支持 OpenSSH 格式私钥（含口令保护的私钥）与口令认证；PuTTY 私钥不支持，导入时直接提示转换方式，不做猜测解析。首次连接必须确认主机指纹，确认结果按主机与端口记录；指纹变化一律视为风险并拒绝，只允许用户手工删除记录后重连。不提供跳过主机校验的选项。

**超时归属。** 隧道握手与代理协商计入连接超时；数据库协议握手单独计时。失败时界面区分"隧道未建立"与"数据库不可达"，两者不合并成一条错误。

**凭据。** 隧道凭据与数据库凭据同源，走 6.6 的四段降级，不额外存一份。
---

## 13. 并发与线程模型

- 数据库读写全部在后台线程；界面线程只消费不可变快照，不做跨线程懒加载。
- 会话内串行，会话间并行。
- 网格翻页重取走同一队列，低优先级，用户命令可插队。
- 后台任务由会话宿主持有的取消源统一管理，关闭会话即整体取消。

---

## 14. 错误处理

- 所有错误在 provider 层翻译为统一异常，含错误码、消息、详情、位置。
- 位置用于编辑器波浪线定位；Redis 恒为空。
- 界面分三档呈现：字段级内联、语句级单行、连接级弹窗。
- 面向智能体的错误码稳定可枚举，不返回原始堆栈。

---

## 15. 本地数据模型

| 表 | 关键字段 | 说明 |
| --- | --- | --- |
| 连接配置 | 标识、名称、提供者、主机、端口、库名、拓扑、只读、允许写、允许智能体、凭据引用、选项、时间戳 | 单一事实来源；通用字段拆列存，私有选项按 5.6 源生成序列化后整块存一列 |
| 凭据 | 引用、类型、密文、时间 | 仅在第四段降级时使用 |
| 结构缓存 | 连接、路径、负载、采集时间 | 懒加载快照 |
| 历史 | 连接、语句、开始时间、耗时、行数、状态、错误码 | 界面可搜索 |
| 审计 | 连接、主体、会话、语句、耗时、影响行数、状态 | 只追加；读摘要与读明细按 12.1 分列 |
| 恢复 | 文档、标题、内容、连接、更新时间 | 崩溃恢复 |
| 快照 | 连接、类型（结果或计划）、负载、时间 | 供执行计划对比与结果集比较使用，按条数淘汰，不长期保存 |
| 文件历史 | 文档标识、内容、时间、摘要、哈希 | 本地历史用，每文件限条数与天数，超限淘汰 |
| 设置 | 键、值 | 全局偏好 |

结构可见性过滤、列显隐与列序这类视图偏好按连接键存在设置表里，不进连接配置：它们不影响连接能否建立，改错了最多看不见东西。

所有写入带结构版本号，启动时执行迁移；迁移前自动备份，失败则拒绝启动并保留旧库，不做降级写。主库只由界面进程写。

---

## 16. 测试策略

### 16.1 Provider 契约测试

一套用例对三个实现各跑一遍，分两层：底座用例（连接、根节点、逐层展开、分页与游标、取消、超时、并发单飞行、错误翻译、只读拒绝）三家必过；能力用例（事务提交与回滚、结构编辑、执行计划）按能力位开启，未声明的 provider 不跑，但必须在能力位里显式缺失。

判定标准是同能力位同行为：两家都声明了 Transactions，行为就必须一致。靠能力位声明差异是允许的，靠运行时分支绕开用例不允许。

### 16.2 命令层集成测试

以 CLI 驱动全部处理器，覆盖成功、参数错误、只读拒绝、结果截断、审计落库。

### 16.3 界面测试

无头渲染关键视图做截图对比；意图总线做纯内存单测，不依赖界面。

### 16.4 AOT 验证

三平台产物跑冒烟脚本，纳入每次提交的流水线。

### 16.5 基准

用常规构建跑基准测试（AOT 下无法运行），仅用于横向比较与回归判定，不引用绝对数值。

### 16.6 口径用例

三类问题不会报错，只会静默写错数据，必须有用例覆盖：

- 时间：无时区与带时区两列各取一次显示与写回，断言 UTC 往返不变形；再把连接时区改一次重跑。
- 定点数：高精度数值往返不失真，专门断言不经过浮点中转的那条路径。
- 选项：缺省字段的旧库能被新版本读取；不认识的私有选项在保存后原样存在。

另配两条门禁用例：本地库版本高于程序时必须拒绝启动；只读连接上的写操作必须由数据库拒绝，而不是被客户端拦下。

---

### 16.7 开发与验收前置环境

必要程度只有三档，含义写死：必须是没有它这条验收做不了；建议是能显著减少返工；仅参照是只在讨论功能取舍时打开，不参与验收。

| 工具 | 用途 | 必要程度 | 说明 |
| --- | --- | --- | --- |
| .NET 11 SDK | 构建与本地 AOT 发布 | 必须 | 本地只验 win-x64；Windows 上还需 MSVC 链接器，缺它就只能在 CI 出 AOT 产物 |
| PostgreSQL 实例 | 契约测试、事务、执行计划、大库内省 | 必须 | 开发用 PG 19 已验通；契约矩阵另需 PG 13 与 16 各一份，容器起 |
| psql | 造数、比对服务端真实行为 | 必须 | 结论冲突时以 psql 输出为准，不以客户端显示为准 |
| sqlite3 命令行 | 校验文件格式、pragma、类型亲和性 | 必须 | 不需要任何图形工具 |
| Redis 实例 | RESP3、ACL、只读失败路径 | 必须 | 已验 Redis 8.12 单机与 7.4 容器；仍需一份开了 ACL 的实例覆盖只读失败路径 |
| Redis 6 实例 | 协议降级路径 | 建议 | 只在会话协商相关用例上用 |
| 容器运行时 | 多版本矩阵、隔离测试库 | 建议 | 一台机器跑齐版本组合，避免手工装卸 |
| 容器内 sshd | 隧道用例 | 必须 | 验证时在容器里起 sshd，不依赖本机 OpenSSH；口令与密钥两条认证都要覆盖 |
| 自签证书工具 | 证书校验与错误路径 | 建议 | 用于验证"不给永久忽略"这条 |
| MCP 客户端 | 智能体入口端到端 | 必须 | 没有客户端就只能测到协议层，测不到交互 |
| 内存与耗时观测工具 | 结果集上限、首屏耗时 | 建议 | 只在基准与回归时开 |
| DataGrip | 功能取舍参照、造数与对照观察 | 仅参照 | 不作为正确性基准，不写进验收步骤 |

三条口径：

版本矩阵靠容器，不在本机堆实例。本地常驻一个 PG 17 与一个 Redis 7 便于随手调试，其余版本按需起容器，同一批用例在不同版本上跑完即销毁。

DataGrip 的正确用法是"看它怎么组织这个动作"，不是"看它的输出对不对"。字段显示、排序、类型呈现的最终依据是数据库返回的原始结果与 psql 输出；两者不一致时按数据库为准，去查我们自己的解析层。

凡是本地装不出来的场景（三平台 AOT、企业代理、证书链异常），一律进 CI 或用容器模拟，不允许以"本机没有环境"为由跳过验收，只能在验收记录里标注为待 CI 验证。

### 16.8 结构层与检查用例

结构层靠语料驱动，不逐个函数写单测。语料分四组，进版本库，跑一次全绿才算过：

- **识别组**：注释、字符串里的分号、PG 美元引用、未闭合引号、写了一半的语句。断言语句区间、子句归属、别名的断言值。
- **零误报组**：合法但古怪的写法——CTE 与子查询别名、schema 限定名、带引号的大小写敏感标识符、把保留字当列名、多层嵌套的 JOIN。断言诊断数必须为零。这一组的地位高于识别组：漏检可以迭代，误报直接摧毁信任（P6）。
- **门控组**：摘要未就绪、撤销授权、断线三种状态下，未解析对象与列名两类诊断必须为零，且状态栏给出暂缓文案。
- **性能组**：10 万行文档加万表摘要，单次检查 P95 不超过 100 毫秒；改动一行只重算该语句区间，其余结论复用。目前已有的是单条语句基线（2.5 KB、12 KB、48 KB 三档，AOT 三平台），10 万行整篇与万表摘要这档还没测，进 M2 时必须补；补之前的结论只覆盖语句内检查，不能当作整篇预算已过关。

另配一条修复断言：一键改拼写只替换目标词，替换前后除该词以外逐字节一致。

## 17. 部署与分发

### 17.1 构建矩阵

| 目标 | 工具链 |
| --- | --- |
| Windows x64 与 arm64 | MSVC v143 |
| macOS arm64 | Xcode 命令行工具 |
| 麒麟 V10 x86_64 | clang 12 以上、zlib 开发包 |

Linux 包必须在最低 glibc 的目标系统上构建，glibc 只向上兼容。

这条已经撞到过一次现实约束：CI 上跑出来的 linux-x64 AOT 产物基于 ubuntu-latest（glibc 高于 2.28），能启动、能自检通过，但搬到麒麟 V10 上大概率起不来。所以"三平台 AOT 全绿"里那个 linux 指的是通用发行版，不等于麒麟可交付。麒麟包要么在麒麟机器上构建，要么在 glibc 2.28 的容器里构建，要么上自托管 runner，三条路都还没选，也没有在目标机上装过一次。

### 17.2 扩展性替代方案

运行时动态加载在 AOT 下不可行，因此所有 provider 一律编译期内置：分批打进同一个可执行文件，安装包内不存在独立的 provider 组件。新增一个数据库意味着改代码、跑契约测试、重新打包发版，用户无法自行扩展。这是用扩展性换来的确定性：不会出现版本错配，也不会有驱动与 AOT 不兼容导致的现场崩溃；代价是新库必须跟随版本发布。构建时的可选精简（按需包含子集，例如麒麟现场只要 PostgreSQL）保留为构建开关，不作为独立产品线。不实现进程外 provider 宿主，也不引入跨进程协议，这条路线已从计划中移除。

### 17.3 签名与打包

| 平台 | 要求 |
| --- | --- |
| Windows | 代码签名，否则触发 SmartScreen 拦截 |
| macOS | 开发者签名加公证，否则被 Gatekeeper 拒绝 |
| Linux | rpm 与 deb 包，纯二进制安装 |

### 17.4 更新

AOT 产物没有增量更新通道：整包下载、校验签名与哈希、原子替换、失败回滚到上一版本目录。

### 17.5 版本兼容

三条独立通道，各有策略：

| 通道 | 策略 |
| --- | --- |
| 本地库 | 版本低则迁移（先备份，失败拒绝启动并保留旧库）；版本高于程序则拒绝启动，提示升级程序，不尝试降级读，也不做只读旁路；CLI 与界面同一策略，不提供绕过开关 |
| CLI 输出 | JSON 字段只增不删、不改含义；新增字段可被旧消费方忽略；输出带 schemaVersion |
| MCP 工具 | 工具名与参数只增不改；破坏性变更发新工具名，旧工具至少保留一个次版本再下架 |

本地库选择"版本高于程序就拒绝"而不是"尽量读"，因为迁移是单向的：降级写会把旧程序不理解的结构写回去，代价远高于让用户升级。

### 17.6 诊断包与符号

AOT 产物的崩溃堆栈需要符号文件才能还原，所以发布流程必须留存符号，但符号不随包分发。

- 诊断入口是 CLI 的独立子命令，不进入 9.1 的十条业务命令，也不通过 MCP 暴露。
- 导出单个压缩包：版本、平台、启动模式、最近 200 条日志、连接配置（去密）、本地库 schema 版本、符号标识。
- 日志按级别与模块分文件，按天轮转，默认保留 7 天；不含语句原文，只含语句指纹与耗时。
- 语句原文与结果值默认不进包；用户可显式勾选附加最近 20 条语句原文，导出前二次确认并明示风险。不做自动脱敏，理由是脱敏规则无法可靠覆盖各方言的字面量形态，做半套比不做更危险。
- 崩溃时写一份最小转储到工作目录，下次启动提示导出诊断包，不自动上传。
- 符号文件按版本归档，与发版产物一一对应；没有对应符号的崩溃报告视为不可分析。
- 导出前显示包含哪些内容，用户可逐项剔除。
---

## 18. 待定项

| 编号 | 问题 | 影响 | 建议 |
| --- | --- | --- | --- |
| Q1 | 单可执行文件多模式与拆分为两个可执行文件之间取舍 | 体积、构建复杂度 | 先单文件，M0 验证隐藏控制台可行性 |
| Q2 | Avalonia 12 能否用于产品（已关闭） | 已消除 | 12.x 正式版可用，AvaloniaEdit 也有对应的 12.0.0；三平台 AOT 实测通过，编辑器的高亮、检查、补全弹层都在 AOT 产物里跑通 |
| Q3 | .NET 11 为短期支持版本 | 生命周期 | 产品周期超过两年则评估多目标 |
| Q4 | MCP 官方 SDK 的 AOT 支持（已关闭） | 已消除 | SDK 2.4.0 在 AOT 下可用，但有代价：工具类型必须显式保留，否则注册被裁剪掉且不报错；做法是项目加 `TrimmerRootAssembly`、工具方法加 `DynamicDependency`，并配一条功能断言兜底 |
| Q5 | 命名管道接管运行实例是否进 M1 | 排期 | 建议 M3，先做进程内形态 |
| Q6 | Redis 集群拓扑是否 M1 必需 | 排期 | 官方客户端已原生支持集群，M1 仍只做单机与哨兵，集群后置 |
| Q7 | 读操作审计的粒度 | 合规能力、本地库体积、敏感数据扩散 | 默认只记会话摘要（M3）；语句级明细做成连接级可选开关，不进 M1，见 12.1 |
| Q8 | SSH 隧道用托管库还是系统客户端子进程（已关闭） | 已消除 | 定 SSH.NET 2026.0.1，AOT 五条断言已过；子进程方案因口令与键盘交互不可靠而退为兜底，见 12.3 |
| Q9 | 结构层自研还是引入现成解析器 | 补全与检查上限、包体积、AOT 风险 | M2 先自研（约一两千行，容错优先）；Tree-sitter 需三平台原生库，ANTLR 文法错误恢复不适合编辑器，二者只列为 M5 可选评估，不进首批约定 |

---

## 19. 里程碑

<table border="0" cellspacing="0" cellpadding="3" style="width:100%;border-collapse:separate;border-spacing:0;font-size:12px;line-height:1.4;color-scheme:light dark">
<tr><td colspan="19" style="text-align:center;color:#8b95a1;font-size:12px;letter-spacing:0.08em;padding:0 0 8px">图 10 · 里程碑排期</td></tr>
<tr><td style="width:132px"></td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W1</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W2</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W3</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W4</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W5</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W6</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W7</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W8</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W9</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W10</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W11</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W12</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W13</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W14</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W15</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W16</td><td style="text-align:center;color:#8b95a1;font-size:10px;border-right:1px solid rgba(128,138,152,.10)">W17</td><td style="width:56px"></td></tr>
<tr><td style="color:#8b95a1;font-size:11.5px;padding-left:4px">M0 技术验证</td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;width:52%;border-radius:3px;background:rgba(148,163,184,.85)"></div></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:4px">0.5 周</td></tr>
<tr><td style="color:#8b95a1;font-size:11.5px;padding-left:4px">M1 同构闭环</td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:4px">4 周</td></tr>
<tr><td style="color:#8b95a1;font-size:11.5px;padding-left:4px">M2 结构能力</td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:4px">5 周</td></tr>
<tr><td style="color:#8b95a1;font-size:11.5px;padding-left:4px">M3 智能体</td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:4px">3 周</td></tr>
<tr><td style="color:#8b95a1;font-size:11.5px;padding-left:4px">M4 企业环境</td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;background:rgba(59,130,246,.55)"></div></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:4px">3 周</td></tr>
<tr><td style="color:#8b95a1;font-size:11.5px;padding-left:4px">M5 扩展</td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 0;border-right:1px solid rgba(128,138,152,.10)"></td><td style="padding:2px 1px;border-right:1px solid rgba(128,138,152,.10)"><div style="height:11px;border-radius:3px;border:1px dashed rgba(128,138,152,.6);background:rgba(128,138,152,.12)"></div></td><td style="text-align:right;color:#8b95a1;font-size:11px;padding-right:4px">14 周</td></tr>
<tr><td colspan="19" style="text-align:center;color:#8b95a1;font-size:11.5px;padding:8px 0 0">累计约 15.5 周至可交付版本；M5 为 14 周，虚线表示未排期；新增 provider 与命名管道接管不属任一阶段，按单独立项</td></tr>
</table>

| 阶段 | 交付 | 验收 |
| --- | --- | --- |
| M0 技术验证 | 空窗口、三个 provider 最小连通、三平台 AOT 产物 | 已验证：Avalonia 12、编辑器控件、StackExchange.Redis、MCP SDK、SSH 隧道五处的 AOT 结论均已落定，三平台 AOT 产物可启动、可连库、可自检；仍未验的是单文件多模式的隐藏控制台 |
| M1 同构闭环 | 连接管理（含环境标识）、执行管道与预检、结果网格、导出、只读锁、文档恢复 | 三 provider 契约测试全绿；生产连接写操作必有确认；10 万行滚动 60 帧 |
| M2 结构能力 | 结构树、补全、签名与内联提示、编辑器内检查、表数据编辑与类型编辑器、两级过滤排序、外键跳转、查询历史、定义查看、快速文档、文件大纲与历史、事务、执行计划 | 表编辑依赖主键；无主键强制只读；并发修改提示冲突而非覆盖；合法古怪语料零误报；结构未就绪不标红 |
| M3 智能体 | 命令模型、CLI、MCP、采样包、意图总线、审计、审批 | 智能体可生成 SQL 并在界面呈现草稿；采样不泄露取值；写操作全部留痕 |
| M4 企业环境 | SSH 隧道、凭据降级、审计查看器、团队配置包、三平台签名与打包 | 麒麟 V10 实机安装可用；macOS 公证通过；配置包签名校验生效 |
| M5 扩展 | 数据导入、表结构编辑、结构比较、会话与锁监视、监控与状态、自定义动作、计划对比、结果集比较、大对象查看器 | 九项功能验收全过；改表经审批且可回滚；导入报告行级可定位；关闭状态页无残余查询 |

现状（2026-12-03）：M1 的后端部分已落地并在真实 PG 19 与 SQLite 上实测，包括连接配置与凭据落盘、事务与脚本、CSV/JSON/INSERT 导出、执行计划、对象定义、PostgreSQL 会话与锁、危险语句预检与生产门禁；界面按用户要求推迟，恢复时以 DataGrip 为参考单独开口子。实现清单与验证命令见 README 的“当前实现进度”。

---

## 20. 风险登记

| 风险 | 影响 | 缓解 |
| --- | --- | --- |
| AOT 下功能静默失效 | 高 | 零告警不等于可用：反射注册、约定发现、扫描装配的全部能力都要配功能断言，门禁判据是行为不是告警数，见 11.4 |
| 麒麟 V10 的 glibc 门槛 | 高 | CI 的 ubuntu 产物不可直接交付；在目标机或 glibc 2.28 容器构建，M4 前必须有目标机安装实测 |
| 诊断条数吃掉性能预算 | 中 | 去重、词性分类、候选集剪枝；48 KB 语句已贴 100 毫秒边缘，最坏观测 116 毫秒，见 6.17 |
| 元数据被当成按键级操作 | 中 | 元数据必须缓存并复用连接：同一次查询，同机 15 毫秒、跨网 748 毫秒，差值全在连接建立 |
| 编辑器内检查误报 | 高 | P6 只对确定事实下结论；零误报语料做门禁用例；裸名歧义与 CTE 场景一律静默 |
| 万表库下检查超预算 | 中 | 摘要分批就绪，只检查已加载范围；增量重算到语句区间；大文档收缩到视口 |
| PostgreSQL 驱动裁剪告警 | 中 | 显式类型映射加最小保留描述 |
| 结果集内存失控 | 中 | 512 MB 上限、窗口丢弃、大字段句柄化 |
| 麒麟无 Secret Service | 中 | 主密码文件降级并明示 |
| 本地库被多进程写坏 | 中 | 单写者、文件锁、CLI 独立日志 |
| 智能体误操作生产库 | 高 | 服务端只读、连接级默认拒绝、审计 |
| AOT 问题后置暴露 | 高 | 每次提交跑 AOT 发布门禁 |
| 诊断包外泄敏感数据 | 中 | 默认不含语句原文与结果值，附加需二次确认 |
| 证书错误被误放行 | 中 | 不提供永久忽略，单次放行仅连接级且持续标记 |
| 导入写入一半失败 | 高 | 错误策略必须显式选择；单事务模式超阈值拒绝；报告行级可定位 |
| 结构变更不可回滚 | 高 | 提交前摘要比对、审批只对单次有效、provider 必须声明可回滚性 |
| 结构比较假差异过多 | 中 | 在摘要层比较并由 provider 提供归一规则，不做文本 diff |
| 采样泄露敏感数据 | 高 | 脱敏规则按类型写成表；凭据类列不采样；返回体标注来源与时间 |
| 采样拖慢生产库 | 中 | 优先读统计信息；抽样条数写死；禁止全表扫描 |
| 结果集比较吃内存 | 中 | 只比已加载窗口并显式标注；超过阈值拒绝而非硬撑 |
| 配置包被伪造 | 中 | 签名校验失败一律拒绝；未签名包标注未验证并要求确认 |
| 重建的 DDL 被当成原始定义 | 中 | 优先取服务端定义；重建结果常驻标注来源，缺项宁可不写 |
| 状态采集把库压垮 | 高 | 按需查询、关闭即停、最短刷新间隔固定、按卡片隔离失败 |
| 用户自定义动作误写成破坏性语句 | 中 | 动作只是语句的载体，执行仍走审批与只读锁，不获得额外权限 |

---

## 附录 A 术语

| 术语 | 含义 |
| --- | --- |
| Provider | 某一类数据库的实现 |
| Session | 带状态的数据库会话，独占一条物理连接 |
| Capability | 能力位，驱动界面按钮与工具清单 |
| Intent | 智能体对界面发起的语义操作 |
| Draft | 智能体产出、待人类确认的编辑内容 |
| Digest | 面向 token 预算的结构摘要 |
| Structure | 结构层，只认语句结构的轻量分析，不做语义 |
| Diagnostic | 编辑器内诊断项，只存在于内存，来自结构层加结构摘要加方言事实 |