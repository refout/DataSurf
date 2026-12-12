# 文档守卫 CI（Doc Guards）

> 落地日期：2026-12-13；基线 `main` @ `a01b17e`；CI job：`docs-guards`（workflow `.github/workflows/aot-gate.yml`）。

## 1. 背景与范围

两个本地守卫此前只在本机跑、无人在合并关口执行，文档与源码漂移只能靠人事后复核。本批把它们接进 PR 与 main 都会触发的 CI 阻断位：

- `tools/check-parity-baseline.ps1`：§6.8 代码属性基线——源码常量 / 显式赋值与文档登记值对齐。
- `tools/check-doc-line-refs.ps1`：`docs/**` 内 `文件:行号` 引用核对——文件是否仍存在、行号是否越界、裸名是否多命中。

只守护文档与行号口径，不改任何产品逻辑；守卫脚本本身的判定规则不在本批放宽。

## 2. 守卫职责与判定

### 2.1 §6.8 常量基线（parity-baseline）

- 覆盖两类：`Tokens.cs` 命名常量；分部文件内用正则捕获的显式赋值（高度 / 间距 / 列宽 / 宽高等）。
- 每项比对源码实读值与脚本登记期望值；不一致列入差异清单。
- 退出码：`0` 无差异；`1` 存在任一 FAIL。干净 main 实测 **28/28 PASS，差异 0**。
- 无头实测、主题默认项不在本脚本范围（实测值见 `docs/ui-parity-plan.md` §5）。

### 2.2 行号引用守卫（doc-line-refs）

抽取现行文档内 `file:line` / `file:line-line` 引用，逐条解析目标文件并分类：

| 判定 | 含义 | 是否计入漂移 |
| --- | --- | --- |
| `Present` | 文件存在且起始行号在文件行数范围内（机器校验，语义对齐以人工台账为准） | 否 |
| `OutOfRange` | 文件存在但起始行号超出行数（代码移动 / 行号漂移） | 是 |
| `MissingFile` | 目标文件在现行仓库定位不到（改名 / 删除 / 简写路径不全） | 是 |
| `Ambiguous` | 裸文件名命中多个现行文件，无法唯一解析 | 是 |
| `Uncommitted` | 目标位于未入库产物 `artifacts/`，历史快照引用 | 否 |
| `Archived` | 引用位于 `docs/archive/` 历史快照，按既有口径不改 | 否 |

## 3. CI 接法

- 新增独立 job `docs-guards`（显示名「文档守卫（[guard] §6.8 常量 / 行号引用）」）；现有 job `build-and-test` / `publish` / `smoke-postgres` / `smoke-ssh` / `quality-gate-nonblocking` 名称与 required check 一个未改。
- 步骤：
  1. `[guard] §6.8 常量基线对齐`：`pwsh tools/check-parity-baseline.ps1`，非 0 即失败。
  2. `[guard] 行号引用漂移（基线外新漂移阻断）`：`pwsh tools/check-doc-line-refs.ps1 -Strict`，非 0 即失败。
- 触发：沿用 workflow 的 `pull_request` / `push main` / `workflow_dispatch` / `schedule`；`pull_request` 的 `paths` 已覆盖 `src/**`、`tests/**`、`docs/**`、`tools/**`、workflow 自身。源码行号随代码改动漂移同样会被拦住，不只盯 `docs/**`。
- job 内不设 `continue-on-error`：两个守卫都是阻断位。

## 4. 退出码与基线口径

行号守卫的历史存量不做阻断登记，以免新 PR 一接入就被旧台账行号打红。规则如下：

- 基线文件：`tools/doc-line-refs-baseline.json`，条目三元组 `doc` + `docLine` + `reference`。
- `-Strict` 下，漂移项分两类：
  - **基线内存量**：三元组命中基线，计入 `Baseline` 计数并在输出可见，不阻断。
  - **基线外新漂移**：不在基线内，计入 `NewDrift`，返回 1。
- 阻断条件（满足其一即退出 1）：存在基线外新漂移；或当前实际漂移数 > 基线条目数（意味着有未登记漂移）。
- 当前实际漂移数 < 基线条目数：说明存量有清理进展，脚本给出收紧提示，不阻断。

## 5. 本地复跑

```powershell
# §6.8 常量基线（阻断口径，非 1 即过）
pwsh tools/check-parity-baseline.ps1

# 行号引用：默认报告模式，退出码恒 0
pwsh tools/check-doc-line-refs.ps1

# 行号引用：Strict 阻断口径（CI 所用），基线外新漂移返回 1
pwsh tools/check-doc-line-refs.ps1 -Strict

# 机读 JSON（Summary + Hits）
pwsh tools/check-doc-line-refs.ps1 -Json

# 重写基线（仅在确认存量清理后本地执行；CI 不得带此开关）
pwsh tools/check-doc-line-refs.ps1 -UpdateBaseline
```

## 6. 基线维护规则

### 6.1 只减不增

- 基线**只能随存量清理收紧**，不能为掩盖新漂移而扩充。出现 `NewDrift` 时，先判定是真漂移还是误报：
  - **真漂移**：源码移动 / 改名导致引用失效——改文档引用到现行落点，或改写为符号引用（如 `DataSurfRoot.ResolveRoot`、`ExpressionFilter.Parse` 形式），不再保留易漂行号。
  - **误报（简写路径不全）**：把裸名补全为现行完整文件名 / 相对路径（本批已修 `Form.cs` / `Host.cs` / `List.cs` / `TestConnection.cs` / `Tree.cs` / `Parity.cs` 一类简写）。
- 只有在上述处置后，确有仍需保留的历史存量，才允许重跑 `-UpdateBaseline` 把当前清单落盘；禁止把新引入的坏账直接塞进基线。

### 6.2 清理后收紧

逐条重定位一批存量后，本地跑 `-Strict` 确认 `NewDrift = 0`；若提示当前漂移数少于基线，跑 `-UpdateBaseline` 收紧基线文件，再随该批改动提交。

### 6.3 误报处理口径

- 机器校验只保证文件存在、行号在范围内；语义对齐以人工台账为准。
- 裸名多命中（`Ambiguous`）：补全分部文件归属，不要在基线里消歧义。
- 目标文件确已删除、无现行落点：文档改为符号引用或删除失效行号，不登记为基线。

## 7. 故意违规验证记录

按"先造违规见红、还原见绿"两级验证；临时探针文件不进提交。

### 7.1 基线外新漂移（行号守卫）

本地在临时文档（名 `_tmp-guard-probe.md`）写入不存在文件引用 `xxx-nonexistent.cs：999`（示例冒号为全角，避免被本守卫再次解析）：

```
基线内存量   156
基线外新漂移 1
基线外新漂移（阻断）：
  [MissingFile] 探针文档第 3 行 -> xxx-nonexistent.cs：999
EXIT=1
```

删除探针后复跑：`基线外新漂移 0`，`EXIT=0`。

### 7.2 §6.8 常量违规（parity 守卫）

将某 token 登记期望改错，使源码实读值与脚本期望值不一致：守卫列出 `FAIL` 项并返回 1；还原期望值后复跑回到 `28/28 PASS，差异 0`，`EXIT=0`。

### 7.3 CI 三次 run 结论

| 轮次 | 场景 | CI run | 结论 |
| --- | --- | --- | --- |
| 1 | 基线外新漂移（行号守卫） | [49003854646](https://github.com/refout/DataSurf/actions/runs/49003854646) | 红：`[guard] 行号引用漂移` 步 failure，`[guard] §6.8 常量基线对齐` 步 success；Strict 下 `NewDrift 1`（MissingFile 1），退出 1 |
| 2 | §6.8 常量违规（parity 守卫） | [49004156986](https://github.com/refout/DataSurf/actions/runs/49004156986) | 红：`[guard] §6.8 常量基线对齐` 步 failure，行号步按序 skipped；28 项中 1 项 FAIL（期望 17 / 实读 16），退出 1 |
| 3 | 两处还原后 | [49004484089](https://github.com/refout/DataSurf/actions/runs/49004484089) | 绿：两个守卫步均 success；parity `28/28 PASS，差异 0`，行号 `NewDrift 0`，退出 0 |

> 本地两次反向验证见 7.1、7.2；上表为 PR 分支上实际 CI 轮次结论。临时探针与 parity 临时期望均未保留进最终提交。

## 8. 未覆盖项

- 行号守卫只做机器校验；`Present` 条目未逐条复核语义对齐，语义以人工台账为准。
- `OutOfRange` 156 条历史存量（旧聚合文件拆分后的行号漂移）登记在基线内，逐条按符号名重定位属后续批次，见 `docs/p34-line-refs.md` §8。
- parity 守卫不覆盖无头实测值与主题默认项；这些以 `docs/ui-parity-plan.md` §5 实测为准。
- 守卫不改动业务源码与测试；真实 `%APPDATA%\DataSurf\ui.json`、`ui.json.prewiring.bak` 未被改名 / 移动 / 覆盖。
