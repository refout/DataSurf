# 更改显示类型子菜单与本地筛选器变体收口（#66）

## 1. 取证来源

- 菜单结构：`plugins/grid-plugin/lib/grid-plugin.jar` 的 `META-INF/plugin.xml`。
  - `Console.TableResult.ColumnHeaderPopup` 内 `Console.TableResult.ColumnDisplayTypeChange` 为子菜单组，class `com.intellij.database.run.actions.ChangeColumnDisplayTypeAction`。
  - `Console.TableResult.ColumnLocalFilterGroup` 两项：`ColumnLocalFilterToggle`、`ColumnLocalFilterClearAll`（中间一条 separator）。
- 子项清单：`javap -p -c` 反编译 `ChangeColumnDisplayTypeAction#getChildren`（`artifacts/_ev/javap/ChangeColumnDisplayTypeAction.txt`）。
  - 二进制列（`isBinary` 为真）建 7 元素数组：`DETECT`、`Separator`、`UUID`、`UUID_SWAP`、`TEXT`、`HEX`、`HEX_ASCII`。
  - 非二进制列建 4 元素数组：`NUMBER`、`TIMESTAMP_SECONDS`、`TIMESTAMP_MILLISECONDS`、`TIMESTAMP_MICROSECONDS`。
  - 除 `DETECT` 与 `TEXT`/`HEX`/`HEX_ASCII` 外，UUID 两项带 `isDisplayTypeApplicable` 结果作为可用位。
- 文案：`grid-plugin/lib/modules/intellij.grid.core.impl.jar` 的 `messages/DataGridBundle.properties`，中文取 `plugins/localization-zh/lib/localization-zh.jar` 同路径文件（抽出的副本在 `artifacts/_ev/DataGridBundle-*.properties`）。

| 资源键 | 中文 |
| --- | --- |
| `action.Console.TableResult.DisplayType.Detect.text` | 检测 |
| `action.Console.TableResult.DisplayType.UUID.text` | UUID |
| `action.Console.TableResult.DisplayType.SwappedUUID.text` | time-low 和 time-high 互换的 UUID |
| `action.Console.TableResult.DisplayType.Text.text` | 文本 |
| `action.Console.TableResult.DisplayType.Hex.text` | 十六进制 |
| `action.Console.TableResult.DisplayType.Hex.ASCII.text` | 十六进制和 ASCII |
| `action.Console.TableResult.DisplayType.Number.text` | 数字 |
| `action.Console.TableResult.DisplayType.Timestamp.Seconds.text` | 时间戳(秒) |
| `action.Console.TableResult.DisplayType.Timestamp.Milliseconds.text` | 时间戳(毫秒) |
| `action.Console.TableResult.DisplayType.Timestamp.Microseconds.text` | 时间戳(微秒) |
| `action.Console.TableResult.ColumnLocalFilterToggle.text` | 启用本地筛选器 |
| `action.Console.TableResult.ColumnLocalFilterClearAll.text` | 清除所有列的本地筛选器 |

## 2. 落地落点

- `src/DataSurf.Core/Results/GridParity/ColumnDisplayType.cs`：枚举改为 DataGrip 实名集合（`Auto/BinaryUuid/BinaryUuidSwapped/BinaryText/BinaryHex/BinaryHexAscii/Number/TimestampSeconds/TimestampMilliseconds/TimestampMicroseconds`），`DisplayTypeCatalog.Menu` 按形状给出含分隔线的顺序，`Applicable` 返回含项。
- `src/DataSurf.Desktop/Grid/View/ResultGridView.Rendering.cs`：`FormatBinary` 增 UUID / 互换 UUID / UTF-8 文本 / 十六进制和 ASCII 四支；`FormatFormattable` 增三种时间戳解释（非整数或超纪元范围回落数字文本）；`SwapUuidBytes` 交换 4 字节组与 2 字节组。
- `src/DataSurf.Desktop/Grid/View/ResultGridView.HeaderMenu.cs`：子菜单逐项出项，`null` 出 `Separator`；UUID 解释项在列内无 16 字节值时置灰（对应 DataGrip 的 `isDisplayTypeApplicable`）。
- `src/DataSurf.Desktop/Grid/View/ResultGridView.Interaction.cs`：「启用本地筛选器」单条带勾选态；「清除所有列的本地筛选器」文案对齐。
- 文案：`ui.resx` / `ui.zh-CN.resx` 十个显示类型键 + 两个筛选器键，`I18nResources.g.cs` 重生成后 en / zh-CN 各 1614 键。

## 3. 对照与判定

| DataGrip 项 | 我方现状 | 判定 |
| --- | --- | --- |
| 检测 | `Auto`，按列类型名与 CLR 类型走既有格式 | 一致 |
| UUID（二进制） | `BinaryUuid`，取前 16 字节构造 GUID | 一致 |
| time-low / time-high 互换的 UUID | `BinaryUuidSwapped`，交换 4 字节组与 2 字节组 | 一致 |
| 文本（二进制） | `BinaryText`，UTF-8 解码，坏字节替换 U+FFFD | 一致（DataGrip 按字符集探测，本侧固定 UTF-8） |
| 十六进制 | `BinaryHex`，`0x` 前缀、超 8 字节截断加省略号 | 既有口径 |
| 十六进制和 ASCII | `BinaryHexAscii`，hex 串 + 两空格 + ASCII 栏，不可打印落 `.` | 一致（本侧不按宽度折行） |
| 数字 | `Number`（即数值列默认文本） | 一致 |
| 时间戳（秒 / 毫秒 / 微秒） | `TimestampSeconds/Milliseconds/Microseconds`，Unix 纪元换算后走既有时间格式 | 一致 |
| 启用本地筛选器 | 单条带勾选态，切换 `FiltersEnabled` | 一致 |
| 清除所有列的本地筛选器 | 清空全部列取值筛选与列条件 | 一致 |
| 设置本地筛选器浮层 | 取值 / 计数两列 + 复选；标题 `'{0}' 的本地筛选器` | 既有（#120 前批） |
| 按单元值进行本地筛选 | 单元格右键「保留当前值 / 排除当前值」 | 文案不同，行为同构 |

UUID 字符串列（PG `uuid` 等）出「检测 / UUID / 互换 UUID」三项，不出十六进制与 ASCII，因为值模型不是字节数组；二进制列的十六进制与 ASCII 不做固定宽度折行，DataGrip 的折行宽度属渲染器内部常量，未取到可引用数值。

## 4. 断言与复跑

- `tests/DataSurf.Ui.Headless.Tests/ResultGridViewDisplayTypeFilterHeadlessTests.cs`：
  - 目录：二进制 6 项、UUID 3 项、整数 4 项、文本 1 项；二进制菜单 7 项且第 2 项为分隔线。
  - 二进制切换：`0x01020304` → `01020304  ....` → 还原。
  - UUID 切换：标准串与互换串均带连字符且互不相等，还原回标准串。
  - 整数时间戳：`1` → 日期时间文本。
  - 本地筛选等于 / 包含切换后的行数断言沿用原用例。
- 复跑：

```powershell
dotnet build DataSurf.slnx -c Debug
dotnet test tests/DataSurf.Ui.Headless.Tests/DataSurf.Ui.Headless.Tests.csproj -c Debug
```
