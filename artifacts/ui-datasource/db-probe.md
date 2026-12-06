# P4-2 四库 Test Connection 真实结果

探针环境：本机调试产物 `src/DataSurf/bin/Debug/net11.0/DataSurf.exe`，自检 `DS_UI_DLG2=1`、`DS_UI_SHOT=none`。
成功步走对话框「测试连接」真实打开会话并取驱动版本；失败步用错密码（SQLite 用空文件路径）触发底层回显，错误文本为驱动原文，未做本地改写。

## 连接串与结果

| Provider | 连接串 | 成功回显（版本） | 失败回显（原文） | 自检 |
| --- | --- | --- | --- | --- |
| PostgreSQL | `Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe` | `PostgreSQL 19.0 (Debian 19.0-2.pgdg13+1) on x86_64-pc-linux-gnu, compiled by gcc (Debian 14.2.0-19) 14.2.0, 64-bit` | `password authentication failed for user "postgres"` | `probe ok=1` / `failure ok=1`，`DLG2 total=11 pass=11` |
| MySQL | `Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe` | `8.4.13` | `Connect Timeout expired.`（错密码场景下连接器在握手阶段超时，回显连接器原文） | `probe ok=1` / `failure ok=1`，`DLG2 total=11 pass=11` |
| SQL Server | `Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional` | `Microsoft SQL Server 2022 (RTM-CU27-GDR) (KB5129300) - 16.0.4315.2 (X64)` | `已成功与服务器建立连接，但是在登录前的握手期间发生错误。 (provider: TCP 提供程序, error: 0 - 远程主机强迫关闭了一个现有的连接。)` | `probe ok=1` / `failure ok=1`，`DLG2 total=11 pass=11` |
| SQLite | `Data Source=<本机临时文件 dlg2-sqlite.db>` | `3.53.4` | `选一个数据库文件`（SQLite 无密码概念，失败步清空文件路径触发表单校验失败） | `probe ok=1` / `failure ok=1`，`DLG2 total=11 pass=11` |

## 备注

- 成功/失败截图：`test-success-dark-100.png`（连接成功 + 版本 + 当前用户 + 可写会话）、`test-failure-dark-100.png`（连接失败 + 认证错误原文）。
- 未接入 Redis 探针：本批未提供 Redis 测试实例；Redis 字段与持久化已随对话框落地。
- MySQL 失败回显为连接器超时而非显式 access-denied 文案，属该连接器在本探针网络下的实际行为，未在 UI 层转写。
