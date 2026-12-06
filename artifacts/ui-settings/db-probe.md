# 四库真实连接探针记录

命令：`DataSurf.exe selftest`，环境变量 `DS_PROVIDER` / `DS_CONN`；流程：`PingAsync` → 执行 `select 1` → `GetContainersAsync`。设置在启动时由 `UiSettings.Load` 读入，连接与会话在设置加载之后建立。

| Provider | 连接串 | ping | query | containers | 结论 |
|----------|--------|------|-------|------------|------|
| postgres | `Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe` | PASS | PASS (value=1) | 3 | 可用 |
| mysql | `Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe` | PASS | PASS (value=1) | 1 | 可用 |
| sqlserver | `Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional` | PASS | PASS (value=1) | 1 | 可用 |
| sqlite | `Data Source=<临时文件>`（本地临时库） | PASS | PASS (value=1) | 1 | 可用 |

复现：

```powershell
$env:DS_PROVIDER = "postgres"
$env:DS_CONN = "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
& src\DataSurf\bin\Debug\net11.0\DataSurf.exe selftest
```

设置页自检中的 `dbQuery` 步骤仅在主窗口已持有会话时执行；无头探针环境无会话时该步记 0，四库连通性以上述 CLI 探针为准。
