# 任务 #47 验收证据归档（2026-12-10）

- 采集时间：2026-12-10
- 基线：main `560fd91`（#201 合并提交）
- 归档范围：本 PR 只入库 `docs/**` 与 `artifacts/**`，`src/**`、`tests/**`、`tools/**` 零改动。

## 1. 归档清单

| 归档路径 | 内容 | 文件数 | PNG | 字节数 |
| --- | --- | --- | --- | --- |
| `artifacts/task47-final2/` | 回归主日志、pwsh 7 冒烟日志（后缀见下） | 2 | 0 | 337,169 |
| `artifacts/ui-smoke2/20261210-1242/postgres/` | postgres 17 张截图 + 分步结果 + 辅助日志 | 20 | 17 | 1,228,476 |
| `artifacts/ui-smoke2/20261210-1242/mysql/` | mysql 17 张截图 + 分步结果 + 辅助日志 | 20 | 17 | 874,216 |
| `artifacts/ui-smoke2/20261210-1242/sqlserver/` | sqlserver 17 张截图 + 分步结果 + 辅助日志 | 20 | 17 | 864,956 |
| `artifacts/ui-smoke2/20261210-1242/sqlite/` | sqlite 17 张截图 + 分步结果 + 辅助日志 | 20 | 17 | 834,008 |
| `artifacts/ui-smoke2/20261210-1242/redis/` | Redis 探针输出（stdout 467 字节、stderr 0 字节） | 2 | 0 | 467 |
| **合计** | | **84** | **68** | **4,139,292** |

### 日志后缀与原始文件名说明

仓库 `.gitignore` 第 6 行规则 `*.log` 会忽略全部 `.log` 文件。为不改动 `.gitignore` 规则而把证据入库，拷贝后将日志后缀重命名为 `.log.txt`，**内容一字未改**，原始文件名对照如下：

| 入库路径 | 原始文件名 | 原始字节数 |
| --- | --- | --- |
| `artifacts/task47-final2/run.log.txt` | `run.log` | 220,319 |
| `artifacts/task47-final2/smoke-pwsh7.log.txt` | `smoke-pwsh7.log` | 116,850 |
| `artifacts/ui-smoke2/20261210-1242/redis/redis-probe-stdout.log.txt` | `redis-probe-stdout.log` | 467 |
| `artifacts/ui-smoke2/20261210-1242/redis/redis-probe-stderr.log.txt` | `redis-probe-stderr.log` | 0 |
| 四 SQL 库目录内 `desktop-stdout.log.txt` / `desktop-stderr.log.txt` | `desktop-stdout.log` / `desktop-stderr.log` | 以各目录文件清单为准 |

68 张 PNG 与源目录逐张比对，字节数与 SHA256 全部一致，无占位图、无压缩改名。

## 2. 构建 / 测试 / 格式 / 三平台 Release

| 闸门 | 复现命令 | 实测结果 | 证据路径 |
| --- | --- | --- | --- |
| Debug 构建 | `dotnet build DataSurf.slnx -c Debug` | EXIT=0（日志标记 `EXIT[build]=0`，0 个错误） | `artifacts/task47-final2/run.log.txt` |
| 测试 | `dotnet test DataSurf.slnx -c Debug` | **1298 通过 / 0 失败**（`EXIT[test]=0`） | `artifacts/task47-final2/run.log.txt` |
| 格式校验 | `dotnet format DataSurf.slnx --verify-no-changes` | EXIT=0（`EXIT[format]=0`） | `artifacts/task47-final2/run.log.txt` |
| Release 构建 win-x64 | `dotnet build DataSurf.slnx -c Release -r win-x64` | EXIT=0（`EXIT[build-win-x64]=0`） | `artifacts/task47-final2/run.log.txt` |
| Release 构建 linux-x64 | `dotnet build DataSurf.slnx -c Release -r linux-x64` | EXIT=0（`EXIT[build-linux-x64]=0`） | `artifacts/task47-final2/run.log.txt` |
| Release 构建 osx-arm64 | `dotnet build DataSurf.slnx -c Release -r osx-arm64` | EXIT=0（`EXIT[build-osx-arm64]=0`） | `artifacts/task47-final2/run.log.txt` |

测试分项（失败均为 0，已跳过均为 0）：

| 测试程序集 | 通过数 |
| --- | --- |
| Architecture | 12 |
| Sql.Structure | 62 |
| Providers.MySql | 25 |
| ContractTests | 50 |
| Providers.SqlServer | 24 |
| Core | 676 |
| Ui.Tests | 266 |
| Ui.Headless | 183 |
| **合计** | **1298** |

## 3. 冒烟（pwsh 7 执行）

执行方式：pwsh 7 执行 `tools/run-ui-smoke2.ps1`。

- 五库汇总：`run=5 pass=5 fail=0 skip=0`（证据：`artifacts/task47-final2/smoke-pwsh7.log.txt` 末行）。
- 四个 SQL 库分步结果（各 35 步全过）：

| 库 | 汇总行 | 证据路径 |
| --- | --- | --- |
| postgres | `total=35 pass=35 fail=0` | `artifacts/ui-smoke2/20261210-1242/postgres/smoke2-result.txt` |
| mysql | `total=35 pass=35 fail=0` | `artifacts/ui-smoke2/20261210-1242/mysql/smoke2-result.txt` |
| sqlserver | `total=35 pass=35 fail=0` | `artifacts/ui-smoke2/20261210-1242/sqlserver/smoke2-result.txt` |
| sqlite | `total=35 pass=35 fail=0` | `artifacts/ui-smoke2/20261210-1242/sqlite/smoke2-result.txt` |

- Redis：走 `probe/RedisProbe` 真跑，`RESULT=connected`。实测值（证据：`artifacts/ui-smoke2/20261210-1242/redis/redis-probe-stdout.log.txt`）：
  - `SERVER_REDIS_VERSION=8.12.0`
  - `SERVER_REDIS_MODE=standalone`
  - PING 通（raw `PING=PONG`，3.7ms）
  - `SETGET=hello`
  - `SCAN probe:* keys=1`（`[probe:key]`）
  - `PUBSUB=hello-pubsub`
  - 连接地址 `10.0.0.10:63791`，无口令

## 4. 截图复核

- `artifacts/ui-smoke2/20261210-1242/postgres/dialog-fields-after.png` 与 `artifacts/ui-smoke2/20261210-1242/postgres/dialog-fields-edge.png` 均为 **996×639 / 43,882 字节**。
- 修复前状态：320×240 / 394 字节纯白图。PR #193 修掉根因：ConnectDialog 未 `Show()`，截图入口把 0×0 Bounds 兜底成 320×240。
- 其余截图按库目录归档，各库 17 张，共 68 张；与源逐张字节数、SHA256 一致。

## 5. 已知工具链缺陷（本轮冒烟首次 EXIT=1 的真因）

- 现象：首次冒烟 `EXIT[smoke-all]=1`。
- 真因：`tools/run-ui-smoke2.ps1` 为无 BOM UTF-8，其中文被 Windows PowerShell 5.1 按 ANSI 解析；378 / 466 / 490 / 536 行出现 ParserError（`MissingArrayIndexExpression` 等），脚本未进入构建即退出。
- 处置：改由 pwsh 7 执行后，五库全过。
- 边界：此缺陷由另一个 PR 单独修；本 PR 只在本索引记录事实，不改 `tools/` 下任何文件。

## 6. 未重跑事项

- macOS publish 的 15m cancelled 属基建问题，按 owner 判定不重跑；本机只验证 osx-arm64 build 级（见第 2 节），未做 osx-arm64 publish 级验证。

## 7. 证据路径索引

- 回归主日志（构建 / 测试 / 格式 / 三平台 Release / 首次冒烟失败记录）：`artifacts/task47-final2/run.log.txt`
- pwsh 7 冒烟日志（五库汇总与 Redis 探针记录）：`artifacts/task47-final2/smoke-pwsh7.log.txt`
- 四 SQL 库截图与分步结果：`artifacts/ui-smoke2/20261210-1242/{postgres,mysql,sqlserver,sqlite}/`
- Redis 探针输出：`artifacts/ui-smoke2/20261210-1242/redis/redis-probe-stdout.log.txt`