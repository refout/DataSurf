# P4-2 数据源管理弹窗（DataGrip 对齐）交付物

- 自检：`DS_UI_DLG2=1`（需同时设 `DS_UI_SHOT=<非空路径>`）；探针连接 `DS_PROVIDER` / `DS_CONN`。末行 `DLG2 total=11 pass=11`。
- 截图采集：`pwsh -File artifacts\ui-datasource\capture-dlg2.ps1`；边距标注图由 `make-margin-annotation.ps1` 生成。

## 文件清单

| 类别 | 文件 |
| --- | --- |
| 点击路径 | `click-paths.md` |
| 四库真实连接结果 | `db-probe.md` |
| 像素实测与刻度 | `pixel-measurements.md` |
| 边距标注图 | `margin-annotation.png` |
| 五分页矩阵 | `{general,options,security,schemas,advanced}-{dark,light}-{100,150,200}.png`（30 张） |
| 传输分组展开态 | `security-expanded-dark-100.png` |
| Test Connection | `test-success-dark-100.png`、`test-failure-dark-100.png` |

## 覆盖范围

General（类型/名称/认证方式/JDBC URL/颜色/驱动只读行）、Options（超时/时区/默认 schema/启动脚本/内省范围/空闲断开）、SSH-SSL（跳板机/TLS/代理 + 信任库）、Schemas（根 + 叶子复选树）、Advanced（属性键值表 + VM options + 只读预览）；左侧列表分组折叠、颜色点、Avalonia 拖拽排序。

## 边界

未做驱动下载/检查更新/缺失驱动安装入口；未改 `TestConnection` 行为；未碰 `Shell/SettingsWindow*.cs` 与 `Grid/**`。
