# 开发环境（本机）

记录这台机器上不写在代码里、但每次验证都要用到的位置和限制。换机器时这一页要重写，其余文档不用动。

## 界面取证：craft-anything

用来抓真实程序的窗口、取像素和控件树，DataSurf 的配色与尺寸都是照它抓的 DataGrip 实测值定的。

| 项 | 值 |
| --- | --- |
| 安装目录 | `C:\Users\xizxi\Apps\CraftAnything\craft-anything-0.6.1-windows-x64-portable\` |
| CLI | 同目录 `craft-anything-cli.exe` |
| 桌面端 | 同目录 `craft-anything.exe` |
| 数据与配置 | 同目录 `CraftAnythingData\config.toml` |

这是 portable 解压版：没有开始菜单项，`%LOCALAPPDATA%\Programs` 下没有副本，**也不在 PATH 上**（`Get-Command craft-anything-cli` 无结果），调用必须写绝对路径。只搜 AppData / Program Files / Downloads 会误判成“没装”。

```powershell
& 'C:\Users\xizxi\Apps\CraftAnything\craft-anything-0.6.1-windows-x64-portable\craft-anything-cli.exe' doctor
```

抓 DataGrip 窗口（本次取色用的就是这条）：

```powershell
& '...\craft-anything-cli.exe' --allow-run --output-format json native-window-capture `
  --program 'C:\Users\xizxi\AppData\Local\Programs\DataGrip\bin\datagrip64.exe' `
  --wait-secs 50 --output prototype\craft-datagrip\capture\datagrip-live-2026.png `
  --ui-tree prototype\craft-datagrip\capture\datagrip-live-2026-ui.json
```

三条实测限制，别重复踩：

- `--project` 只能新建项目，指向已存在目录报 `bad_input: already exists`。
- 截图 base64 会内联进 stdout（近 580 KB），一律用 `--output` 落盘，不要整段读回。
- DataGrip 是 JetBrains 自绘界面，UI Automation 只暴露 8 个节点（标题栏那层），**拿不到布局**，尺寸只能从截图量。

本机 skill 的补充说明在 `C:\Users\xizxi\.agents\skills\craft-anything\references\local-machine.md`。

## 其它位置

| 用途 | 路径 |
| --- | --- |
| DataGrip 本体 | `C:\Users\xizxi\AppData\Local\Programs\DataGrip\bin\datagrip64.exe` |
| DataGrip 配置 | `%APPDATA%\JetBrains\DataGrip2026.2`、`DataGrip2026.3` |
| psql 客户端 | `C:\Users\xizxi\.pgclient\bin\psql.exe`（需 `PGCLIENTENCODING=UTF8`） |
| 已保存连接与凭据 | `%APPDATA%\DataSurf\connections.json`、`credentials.json`（DPAPI） |
| 截图自检产物 | `%TEMP%\ds-ui-*.png`（临时目录，会被清理） |

> **取证强制要求**：跑 Debug / Release 应用做帧采集、自检或真机走查前，必须先设 `DS_DATASURF_DATA_ROOT` 指向临时目录，把设置 / 连接 / 历史 / 日志 / 崩溃 / 恢复 / 审计整体落到临时根，避免退出时回写真实 `%APPDATA%\DataSurf\ui.json`。未设置时行为与现状一致；口径与兜底见 `docs/data-root-override.md`。

## 本机限制

- .NET SDK 11.0.100 可用，但**没有 MSVC 工具链**，`PublishAot` 在本机跑不了，AOT 一律走 GitHub Actions 的四平台 job。
- Bash 工具在本机不可用，脚本用 PowerShell 7 写。
- 回归脚本 `tools/run-regression.ps1`、`tools/run-ui-smoke2.ps1` 内置 pwsh 7 自举：在 5.1 下启动会自动转 pwsh 7 跑；本机缺 `pwsh` 时退出码为 6（脚本头注释与 `docs/ui-acceptance.md` §4.5 同步说明）。
- 构建前先 `Get-Process DataSurf | Stop-Process -Force`，否则 DLL 被占用、编译报文件锁。
