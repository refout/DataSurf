# DataSurf

面向智能体协作的轻量数据库工作台（PostgreSQL / SQLite / Redis），NativeAOT 单文件交付，人类经界面、智能体经 MCP 与 CLI 使用同一套能力。

架构与功能规格见 `docs/`。

## probe/

M0 技术验证的临时工程，跑完即弃：

- `EditorProbe`：Avalonia 12 + Avalonia.AvaloniaEdit 12 的最小窗口，含结构检查（拼写与列名）与诊断标色的最小实现。
- `.github/workflows/aot-probe.yml`：三平台 AOT 发布与冒烟，Windows 用本机替代不了的那套 MSVC 工具链就在 runner 里。

探针要回答的五个问题：

| 项 | 判据 |
| --- | --- |
| .NET 11 + Avalonia 12 AOT | 三平台产物能启动并跑通自检 |
| AvaloniaEdit 在 Avalonia 12 与 AOT 下 | 能编译、能启动、能标色 |
| 三个 provider 最小连通 | 各跑通一条查询 |
| MCP SDK 在 AOT 下 | 能起 stdio 服务并返回工具清单 |
| 结构层能否支撑体验 | `where nsme = '111'` 能标出并建议 `name` |
