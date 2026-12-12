# P3-4 行号引用重算与核对守卫

## 1. 背景与基线

- 基线：`cfa9914`（main，#290 死键审计并入后）。
- 范围：仅核对 `docs/**/*.md` 内 `文件:行号` / `文件:行号-行号` 形态的源码与文档引用；本批不改业务源码、不改测试。
- 既有 `docs/p34-path-audit.md` 核对的是「路径是否仍存在」；本批核对「行号引用是否仍指向现行构件」，两者互补。
- 此前抽查 15 条仅 9 条对齐（3 条差 1 行、3 条错位/失效），中间数十个 PR 改动了源码行号，属文档可信度缺陷。

## 2. 扫描总表（机器分类）

守卫脚本 `tools/check-doc-line-refs.ps1` 全量抽取后按目标文件定位结果分类：

| 判定 | 计数 | 口径 |
| --- | ---: | --- |
| Present | 1540 | 目标文件存在，且起始行号在文件行数范围内（机器校验；语义是否对齐以人工台账为准） |
| OutOfRange | 156 | 文件存在，但起始行号超出文件行数（代码已移动 / 行号漂移） |
| MissingFile | 0 | 目标文件在现行仓库定位不到（改名 / 删除 / 简写路径不全） |
| Ambiguous | 0 | 裸文件名命中多个现行文件，无法唯一解析 |
| Uncommitted | 2 | 目标位于未入库产物 `artifacts/`，属历史快照引用，不参与漂移判定 |
| Archived | 788 | 位于 `docs/archive/` 历史快照，按既有口径不改，不参与漂移判定 |
| **总计** | **2486** | 现行文档 1698（Present + OutOfRange + MissingFile + Ambiguous + Uncommitted），归档 788 |

## 3. 判定定义与退出码

脚本头注释与上表口径一致：

- `Present`：文件存在、行号在范围内；脚本另抽取目标行文本摘要（截断 60 字）供人工比对。
- `OutOfRange`：文件存在但起始行号 > 文件行数；范围末行越界同样视为漂移。
- `MissingFile`：源码 / 文档文件在 `src`、`tests`、`docs` 及 `artifacts` 索引中均定位不到。
- `Ambiguous`：裸文件名在多处命中，无法唯一确定落点。
- `Uncommitted`：命中未入库产物 `artifacts/`，历史快照引用保留。
- `Archived`：引用自身位于 `docs/archive/`，整体不判漂移。

退出码：

- 默认（报告模式）：仅输出分类计数与漂移明细，**退出码恒为 0**，不阻断。
- `-Strict`（CI 所用）：漂移项分两类——登记在 `tools/doc-line-refs-baseline.json` 的历史存量计入 `Baseline` 计数、可见不阻断；不在基线内的新漂移计入 `NewDrift` 并返回 1。实际漂移数超过基线条目数同样返回 1。`Uncommitted` 与 `Archived` 不计入漂移。

## 4. 漂移分布（现行文档，非归档）

| 文档 | 漂移条数 | 主要形态 |
| --- | ---: | --- |
| `docs/datagrip-coverage.md` | 142 | 证据台账 `文件名.cs:行号 菜单/文案`，旧聚合文件拆分后行号整体越界到其它 partial |
| `docs/datagrip-doc-feature-matrix.md` | 11 | 旧聚合文件拆分后行号越界 |
| `docs/p34-path-audit.md` | 2 | 审计台账代表出处，行号越界 |
| `docs/quality-audit-20261207.md` | 1 | 树形 / 对话框简写，行号越界 |

> 短名简写（`Form.cs` / `List.cs` / `Tree.cs` / `TestHooks.cs` / `DataPage.cs` 等）已在本轮补全为现行完整路径，`MissingFile` / `Ambiguous` 清零；`docs/remaining-work.md` 1 条产物引用归 `Uncommitted`，不参与漂移判定。

> 机读全量清单：以 `tools/check-doc-line-refs.ps1 -Json` 输出为准；报告可用 `-ReportPath` 落盘。

## 5. 本轮处置与覆盖边界

- 守卫脚本已接入 CI 阻断位（job `docs-guards`，`-Strict` 口径）；基线豁免、维护规则与反向验证记录见 `docs/ci-doc-guards.md`。
- 机器校验覆盖：文件存在性、行号范围、归档 / 产物归类、目标行摘要抽取。
- 语义对齐边界：抽查发现既有台账行号整体滞后，菜单/动作文案走 resx，不能按中文文案直接检索，需按 action id 或成员名在源码定位。本轮已把短名简写补全为现行完整路径、消除同名分部歧义；`OutOfRange` 156 条属旧聚合文件拆分后的行号漂移，逐条按现行符号名重定位属后续批次，见 §7、§8。
- 已确认的路径缩写映射（脚本解析前缀表）：`Core/`→`DataSurf.Core`、`Abstractions/`→`DataSurf.Abstractions`、`Providers/`→`src/Providers`、`SelfChecks/`→`DataSurf.Desktop.SelfChecks`、`Grid/`→`DataSurf.Grid`、`Schema/`→`DataSurf.Desktop/Schema`、`Shell/`→`DataSurf.Desktop/Shell`、`Connections/`→`DataSurf.Desktop/Connections`、`Workspace/`→`DataSurf.Workspace`、`Editors/`→`DataSurf.Desktop/Editors` 等。

## 6. 守卫脚本用法

```powershell
# 默认：报告分类计数与漂移明细，退出码 0
pwsh tools/check-doc-line-refs.ps1

# 机读 JSON（Summary + Hits），供后续 CI 复用
pwsh tools/check-doc-line-refs.ps1 -Json

# 明细清单落盘（markdown）
pwsh tools/check-doc-line-refs.ps1 -ReportPath artifacts/p34-line-refs/report.md

# 严格模式：基线外新漂移非零时退出码 1（CI 所用口径）
pwsh tools/check-doc-line-refs.ps1 -Strict
```

参数：`-RepoPath`（仓库根，默认脚本上一级）、`-Json`、`-ReportPath`、`-Strict`、`-Baseline`（基线 JSON 路径，默认 `tools/doc-line-refs-baseline.json`）、`-UpdateBaseline`（重写基线，仅本地清理后使用，CI 不得带此开关）。

## 7. CI 接入口径（已落地）

- 脚本已以 `-Strict` 接入独立 job `docs-guards`，PR 与 main 触发即跑；历史存量登记 `tools/doc-line-refs-baseline.json` 基线，基线外新漂移阻断。
- 后续分批消化 §4 漂移清单：每条在现行源码按 action id / 成员名重定位；定位不到稳定落点的，把易漂行号改写为符号引用（如 `DataSurfRoot.ResolveRoot`、`ExpressionFilter.Parse` 形式），不再保留行号。
- 证据帧 / 测量文件（coverage、像素基线类台账）保留行号；计划 / 方案类文档优先改符号引用。
- 归档 `docs/archive/` 与产物 `artifacts/` 引用维持现状，不纳入阻断。
- 基线只随存量清理收紧，不为掩盖新漂移扩充；维护规则、本地复跑与反向验证记录见 `docs/ci-doc-guards.md`。

## 8. 遗留与未覆盖

- `OutOfRange` 156 条尚未逐条按现行构件重定位，已登记在 CI 基线内，逐条按符号名重定位属后续批次；`Present` 1540 条仅通过机器校验，未逐条复核语义对齐。本批修掉 #298 复核文档引入的 15 条裸名简写，`MissingFile` / `Ambiguous` 回到 0。
- 裸文件名重名、partial 拆分文件的归属，脚本按唯一命中解析；后续若出现多命中会标记 `Ambiguous`。
- 本批未改动任何业务源码与测试；真实 `%APPDATA%\DataSurf\ui.json` 未被改名 / 移动 / 覆盖。
