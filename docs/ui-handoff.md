# 界面 → 实现 交接说明

版本 v1.0 · 2026-12-03
交接方：界面与原型（本对话）
接收方：「C# 跨平台数据库管理工具方案」对话

## 1. 交接包清单

全部在同一台机器，直接读绝对路径：

| 文件 | 内容 | 读它干什么 |
| --- | --- | --- |
| `C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\docs\ui-spec.md` | 界面规范：栅格、配色 tokens、组件、31 屏清单、12 条硬规则 | 实现时的唯一视觉与交互口径 |
| `C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\docs\ui-coverage.md` | F01–F45 ↔ 屏号矩阵、覆盖度、缺口 | 判断「这个功能在原型哪一屏」 |
| `C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\prototype\main-window.html` | 31 屏单文件原型（HTML+CSS+原生 JS） | 抄样式、抄结构、抄间距 |
| `C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\docs\features.md` | 45 个功能域、237 条验收断言 | 验收标准 |
| `C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\docs\architecture.md` | 架构 v2.9 | 模块边界、技术选型 |
| `...\prototype\craft-datagrip\capture\datagrip-live.png` | DataGrip 真机 1936×1048 | 像素比对基准 |

线上预览：`https://4mn3fk136m6en.doubao.link/app/app_17k6x0jf28a`（31 屏，顶部按钮切屏）

## 2. 怎么读

1. 先读 `ui-spec.md` 的 §2 §3 §5——栅格、tokens、组件，这是所有屏共用的底座。
2. 再读 `ui-coverage.md` 找到本次要实现的功能对应的屏号。
3. 打开 `main-window.html`，用屏号搜 `data-v="vNN"`，那一块 HTML 就是该屏的全部结构；样式在文件头 `<style>`，tokens 在 `:root`。
4. 验收看 `features.md` 里该 F 项的「验收」小节，逐条对。

## 3. 不可改的硬约束

以下 10 条是逐轮对齐后定下的，改了就是返工：

1. 分页条在表格**底部居中**，不在上方。
2. WHERE / ORDER BY 只属于「表数据」视图，SQL 查询结果里没有。
3. 待提交不是底部常驻横条，是结果工具栏的 `撤销所选 / 预览语句 / 提交 N`。
4. 提交前必出 **DML 预览弹窗**。
5. 两层筛排的两个数字**分开显示**：服务端条件 vs 本页命中。
6. 本页筛选**不发请求**。
7. 危险预检在生产连接是**阻断**，需手输表名解锁。
8. 外键跳转是**只读定位**，带来源面包屑，可原路返回。
9. 智能体写操作**只能进待审批**，界面任何地方都不给「直接执行」。
10. 不要自创 DataGrip 里没有的结构（底部横条、常驻语句清单都被否过）。

## 4. 已核实的环境事实

| 项 | 值 |
| --- | --- |
| PostgreSQL | `10.0.0.10:54321`，`postgres` / `88888888`，库 `datasurf_probe`，版本 **19.0** |
| Redis | `10.0.0.10:63791`，无认证，版本 **8.12.0**，standalone，**DBSIZE 0（空库）** |
| 原型里的 Redis 键 | 示例数据，不是真实键——别当验收数据用 |

## 5. 本对话的交付边界

- 只负责**界面与界面文档**。
- 不写 Avalonia 代码，不做 M0 验证（Avalonia 12 / AvaloniaEdit 12 的 AOT、StackExchange.Redis、MCP SDK、Q8 SSH、Q9 结构层选型），不碰 GitHub Actions。
- 不修改 `architecture.md` / `features.md`，除非明确要求。

## 6. 给实现方的建议

- **样式**：CSS 里的 `:root` tokens 直接映射成 Avalonia `ResourceDictionary`，颜色一一对应，不要另起一套。
- **网格**：不要用 DataGrid 默认样式，按 `ui-spec.md` §5 自绘（行高 26、表头 27、选中 #2e4d89）。
- **编辑器**：AvaloniaEdit 12 承担语法高亮与补全浮层；补全数据来自结构缓存，别逐键查库。
- **浮层**：菜单/补全/日期选择器都是同一种 popup 容器，圆角 6、阴影一致。
- **先做哪几屏**：v1（主窗口）→ v3/v4（表数据与待提交）→ v2（检查）→ v30（两层筛排）。这四屏决定整窗骨架，其余屏都是同构复制。

## 7. 还有没补的

- F07（工作区/文档）只有文件树，缺未保存态与智能体写入冲突提示。
- F20 的「格式化结果」没有屏，只有补全。
- F22 参数填写弹窗、F29 JSON 编辑、F39 配置包导入校验、F40 DDL 面板、F44 diff/回滚：均为内嵌，状态未画全。
- ER 图（v19）属超范围，实现时删掉。
