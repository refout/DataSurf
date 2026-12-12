# 桶 3 未落地分支逐条裁定（只读分析）

- 生成时间：2026-12-12（UTC+8）
- 基线：`origin/main` = `e632dfb862ad2b56ac9f5d5bbe4fa59eca6dd0b3`
- 仓库：`refout/DataSurf`
- **性质：只读分析。本批不删分支、不改 PR、不实现功能；裁定结论用于后续授权清理时取舍。**
- 关联文档：`docs/branch-cleanup-plan.md`（四桶清单与删除脚本）

## 1. 结论表

| 分支 | PR | 独有提交 | 改动性质 | main 现行等价实现 | 裁定 | 建议动作 |
| --- | --- | --- | --- | --- | --- | --- |
| `docs/dg-platform-evidence` | #147 | 2 | 产品代码 + 测试 + 取证文档 | 已有（#148） | 已被替代 | 授权清理时可删，无需迁移 |
| `fix/headless-static-state-indent` | #203 | 1 | 纯测试（并行静态隔离） | 已有（#202） | 已被替代 | 授权清理时可删，无需迁移 |
| `fix/ssh-config-dropdown-transitional-20261208` | #160 | 1 | 产品代码 + 测试 + 文案 | 已有（#165） | 已被替代 | 授权清理时可删，无需迁移 |
| `refactor/test-hooks` | #66 | 2 | 架构重构（TestHooks 分部收敛 + 白名单注释） | 已有（#76） | 已被替代 | 授权清理时可删，无需迁移 |

**汇总：4 条全部「已被替代」；无「仍缺」项，无需新开任务。**

### 1.1 裁定口径

- **已被替代**：分支改动的意图与落点已由后续 PR 在 main 上以等价（或更完整）形式实现；main 现行代码 / 测试 / 文档覆盖其价值，分支无独有必须保留的改动。
- **仍缺**：main 上尚未实现该分支意图，需新开任务重新落地。本次无。
- **不再需要**：设计已变更，该分支意图在现行产品定位下不适用。本次无。

## 2. `docs/dg-platform-evidence`（PR #147）

### 2.1 改动内容

共 6 个文件、106 增 8 删，产品代码、测试与取证文档混合：

- `docs/decompile/platform.md` +61：平台层控件取证骨架（JBTabbedPane / DialogWrapper / Tree / JBList / SegmentedButton）。
- `UiSettings.cs` +9：分页位置串归一化，旧值 `gridBottom` 拆分为 `gridRight`（右下角浮动）与 `gridCenter`（显式居中），二者不再互相覆盖。
- `ResultGridView.Paging.cs` +11：落点枚举映射同步拆分（`DockFromSetting` / `SettingFromDock`）。
- `Draft.cs` +2：分页位置注释口径同步。
- 测试：`UiSettingsPagingTests.cs`、`GridPagingDockTests.cs` 补落点归一化与往返断言。

### 2.2 main 现行等价实现（语义检索证据）

- **分页口径已一致**：`UiSettings.cs` 的 `NormalizePagingPosition` 已为 `gridbottom → gridRight`、`gridcenter → gridCenter`；`ResultGridView.Paging.cs` 的 `DockFromSetting` 同口径，`SettingFromDock` 将 `GridCenter` 写回 `gridCenter`。与本分支 hunk 一致。
- **测试断言已落地**：main 已含 `LegacyGridBottomNormalizesToGridRightAndCenterSurvives`、`LegacyGridBottomMapsToGridRight`、`ExplicitCenterSurvivesRoundTrip` 等用例，覆盖旧值归一与显式居中往返。
- **取证文档是分支的更完整超集**：main `docs/decompile/platform.md` 共 63 行，小节 §1–§6 与分支同名；对比分支版本，main 已补齐分支标「本轮未取到」的 Apply 动作装配（`SingleConfigurableEditor.ApplyAction`、`SettingsDialog.ApplyActionWrapper`）与 SegmentedButton 偏好尺寸、默认间距、组件装配的字节码取证。

### 2.3 PR 关闭原因

PR 评论：`platform.md` 已随 #148 合入 main；本分支残留另一线的产品提交，超出本批 docs-only 范围，关闭不合并。平台层未取到项见文档第 6 节。

替代 PR：#148（merge `3ddf66abd801d2636ec215e77f721124d923e2b4`，已在 main 祖先链）。

### 2.4 裁定

**已被替代。** 产品代码、测试、文档均由 #148 覆盖，main 文档版本更完整；分支无独有必须保留的改动。

### 2.5 独有提交（`origin/main` 之后未合入的提交）

- `b16cbbfffa5e8e39915e8a78e785aec2c6cfcfc6` — fix(grid): 分页浮层旧落点 gridBottom 归到右下角，居中改用 gridCenter
- `7245bd461b3e92e0f7129d28e629af8eaf31df29` — docs(datagrip): 平台层控件取证骨架（JBTabbedPane/DialogWrapper/Tree/JBList/SegmentedButton）

## 3. `fix/headless-static-state-indent`（PR #203）

### 3.1 改动内容

共 13 个无头测试文件、105 增 17 删，纯测试改动：

- 逐类挂入 `[Collection(ShellWindowStaticStateCollection.Name)]` 不并行集合；
- 用例内钉回并在结束后恢复进程级静态 `ZoomPercent`（`ResultGridView` / `SchemaTree`），避免网格、树用例互相踩状态。

### 3.2 main 现行等价实现（语义检索证据）

- **程序集级隔离已落地**：`DataSurf.Ui.Headless.Tests/AssemblyInfo.cs` 已标注 `[assembly: CollectionBehavior(DisableTestParallelization = true)]`，在程序集层串行化全部用例，覆盖分支「挂不并行集合」的意图。
- **读取方踩状态已归零**：`TreeRowIndentHeadlessTests.cs` 建树前将 `SchemaTree.ZoomPercent = 100`，修复旧版读到 36/48 行高的偶发问题。
- 不并行集合 `ShellWindowStaticStateCollection` 已定义（`[CollectionDefinition(..., DisableParallelization = true)]`），其余需独占运行的用例已挂该集合。

### 3.3 PR 关闭原因

PR 评论：与 #202 重复；#202 已在无头测试程序集级关闭并行并归零树缩放，本 PR 的逐类集合方案被覆盖，关闭以避免两套隔离并存。

替代 PR：#202（merge `ad3c651983e7b3b4b2c2122750a2ad9fa86ea2e5`，已在 main 祖先链）。

### 3.4 裁定

**已被替代。** 并行静态串扰的根因已由 #202 程序集级串行化 + 读取方归零解决；分支逐类隔离属重复方案。

补充说明：main 上 Zoom 用例未做 `try/finally` 恢复原值，属可选加固而非必需缺口；CI 全量测试已稳定通过，不据此新开任务。

### 3.5 独有提交

- `c2a40811f348f7ccb510e3d0e833b049b1ba4c8d` — fix(tests): 隔离无头测试对网格/树进程级静态的并行串扰

## 4. `fix/ssh-config-dropdown-transitional-20261208`（PR #160）

### 4.1 改动内容

共 7 个文件、39 增 16 删，产品代码、测试与文案混合：

- 把 SSH 配置 `ComboBox` 换成禁用只读备注 `TextBox`（文案键 `SSH Config Unavailable Note`），复制按钮一并禁用；
- 补 en / zh 文案资源与无头测试断言。

### 4.2 main 现行等价实现（语义检索证据）

- **现行控件为实拍配置下拉 + 复制按钮**：`ConnectDialog.Security.cs` 保留 `_sshConfigBox` ComboBox，条目列表 `_sshConfigs` 配摘要模板；复制按钮按选中态启用（`_sshCopyButton.IsEnabled = SelectedSshConfig is not null`），`DuplicateSelectedSshConfig` 执行复制；另有独立 `SshConfigDialog` 配置编辑器。
- **无头测试已按实拍方案覆盖**：`ConnectDialogSshSslHeadlessTests` 通过 `AddSshConfigForTest`、`SshConfigBoxForTest.SelectedItem`、`SelectedSshConfigForTest` 覆盖配置选择与复制。
- **过渡态文案未残留**：`SSH Config Unavailable Note` 这一键未在 main 出现；现行空占位文案为 `SSH Config Empty Summary`。

### 4.3 PR 关闭原因

PR 评论：本 PR 的「禁用备注过渡态」已被 DataGrip 实拍参考图推翻——图上该位置为配置摘要下拉 + …/复制按钮，并非禁用备注；已改由 #165 按实拍重做，本 PR 关闭，后续以 #165 为准。

替代 PR：#165（merge `0831159c3751975d3a018eae1c3c74e193623951`，已在 main 祖先链）。

### 4.4 裁定

**已被替代。** 分支过渡态方案已被 #165 的实拍配置下拉 + 复制按钮取代；无独有必须保留的改动。

### 4.5 独有提交

- `580571028ddc49ddb0bd69d330ee9499b0896736` — fix(connections): SSH 配置选择器改为禁用备注过渡态

## 5. `refactor/test-hooks`（PR #66）

### 5.1 改动内容

共 58 个文件、886 增 532 删，架构重构，分两批：

- 将各类型的 `*ForTest` 成员原样迁入同目录 `<Type>.TestHooks.cs` 分部（Grid / Connections / Table 批，后扩到 Shell / Schema / Workspace / Editors）；签名、可见性、实现一行未改；
- 目录规模白名单 `LoadWhitelist` 支持行内 `#` 原因注释剥离，Grid/Actions 补豁免说明。

### 5.2 main 现行等价实现（语义检索证据）

- **TestHooks 分部齐全**：本分支涉及的 25 个 `*.TestHooks.cs` 分部在 main 全部存在、0 缺失，含 `ConnectDialog`、`CustomDriverDialog`、`LinkedDataSourcePanel`、`NewDataSourceWizard`、`ResultGridView`、`TableDocument`、`ShellWindow` 等。
- **白名单行内注释能力已落地**：`DirectorySizeGuardTests.cs` 的 `LoadWhitelist` 以 `line.Split('#')[0].Trim()` 剥离行内 `#` 注释后再比对。

### 5.3 PR 关闭原因

PR 评论：本 PR 内容已并入 #76（同一 worktree 内 rebase 到最新 main，含 Grid / Connections / Table 与 Shell / Schema / Workspace 两批钩子收敛 + 目录数白名单），以 #76 为唯一合并入口，本 PR 关闭以避免重复改动。

替代 PR：#76（merge `61c2e2503316339928fcfad0cffa1bbbee71da61`，已在 main 祖先链）。

### 5.4 裁定

**已被替代。** 两批 TestHooks 收敛与白名单注释能力均由 #76 落地。说明：main 产品文件中仍有少量 `ForTest` 成员，属 #76 之后新引入或不在当时迁移范围，与本分支改动无关。

### 5.5 独有提交

- `a13944788a085c49159c7d36d7ee1f6083280a85` — refactor(arch): 白名单支持行内 # 原因注释，Grid/Actions 补豁免说明
- `cd23a40d522266b8150541f45b61146d49819bed` — refactor(test-hooks): *ForTest 钩子收敛到 *.TestHooks.cs（Grid/Connections/Table 批）

## 6. 需要新开任务的清单

无。四条全部裁定为「已被替代」，不存在 main 仍缺、需重新实现的分支意图。

清理建议：待用户授权远端分支删除时，这四条可并入可删范围（与桶 1+2 一同按 `tools/prune-remote-branches.ps1` 流程处理）；其改动无需迁移或回补。
