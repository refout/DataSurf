# DataGrip 网格动作实名表（2026-12-08）

来源：本机 DataGrip 2026.3 安装目录内的官方资源包，`intellij.grid.core.impl.jar` 与 `localization-zh.jar` 中的 `messages/DataGridBundle.properties`。全部条目为资源键原样摘录，非推测。

## 1. 列头右键菜单（实名对照）

| 中文文案 | 资源键 | 英文文案 |
| --- | --- | --- |
| 复制列名称 | `action.Console.TableResult.CopyColumnName` | Copy Column Name |
| 选择列 | `action.TableResult.SelectColumn` | Select Column |
| 固定列 | `action.Console.TableResult.PinColumn` / `action.Console.TableResult.ColumnsList.PinSelected` | Pin Column / Pin Columns |
| 将此列及之前的列固定 | `action.Console.TableResult.ColumnsList.PinUpToHere` | Pin Columns Up to Here |
| 隐藏列 | `action.Console.TableResult.HideColumn` | Hide Column |
| 隐藏其他列 | `action.Console.TableResult.HideOtherColumns` | Hide Other Columns |
| 管理列… | `action.Console.TableResult.ColumnsList` | Manage Columns… |
| 使列适应窗口 | `action.FitColumnWidthToViewport` | Fit Columns to Window |
| 重置列宽 | `action.ResetColumnsWidth` | Reset Columns Width |
| 升序 | `action.Console.TableResult.ColumnSortAsc` | Ascending |
| 降序 | `action.Console.TableResult.ColumnSortDesc` | Descending |
| 添加升序 | `action.Console.TableResult.ColumnSortAddAsc` | Add Ascending |
| 添加降序 | `action.Console.TableResult.ColumnSortAddDesc` | Add Descending |
| 清除排序 | `action.Console.TableResult.ColumnSortReset` | Clear Sorting |
| 设置本地筛选器 | `action.Console.TableResult.ColumnLocalFilter` | Set Local Filter |
| 设置高亮显示语言… | `action.Console.TableResult.ChangeColumnLanguage` | Set Highlighting Language… |
| 恢复原始顺序 | `action.Console.TableResult.ColumnsList.RestoreOriginalOrder` | Restore Original Order |
| 显示/隐藏列 | `action.Console.TableResult.ColumnVisibility` | Show/Hide Columns |

配套分组标题：

- `group.Console.TableResult.ColumnLocalFilterGroup` — 表结果本地筛选器组
- `group.Console.TableResult.ChangePageSize` — 更改页面大小

## 2. 分页控件（实名）

| 中文文案 | 资源键 |
| --- | --- |
| 分页 | `action.Console.TableResult.ShowPaginationAction` |
| 第一页 | `action.Console.TableResult.FirstPage` |
| 上一页 | `action.Console.TableResult.PreviousPage` |
| 下一页 | `action.Console.TableResult.NextPage` |
| 最后一页 | `action.Console.TableResult.LastPage` |
| 重新加载页面 | `action.Console.TableResult.Reload` |

结论：分页条的最小实现集合是「首/上/下/末 + 页码 + 页大小 + 分页开关」六项，全部有官方动作键对应，不需要再从截图反推结构。

## 3. 对既有台账的纠偏

以下 id 曾以「推测」写入台账，与实际资源键不符，须改正：

| 旧记录（错） | 实际资源键 |
| --- | --- |
| `ResetColumnWidth` | `action.ResetColumnsWidth` |
| `ClearSort` | `action.Console.TableResult.ColumnSortReset` |
| `FitColumnWidth` | `action.FitColumnWidthToViewport` |
| `AddToSort` | `action.Console.TableResult.ColumnSortAddAsc` / `...AddDesc` |
| `LocalFilter` | `action.Console.TableResult.ColumnLocalFilter` |
| `HighlightLanguage` | `action.Console.TableResult.ChangeColumnLanguage` |

## 4. 仍未证实

- `PivotValues`（透视值）：在 `DataGridBundle` 中未出现同名字样，保持「未证实」，不得写入菜单。
- 「重置列宽」的默认键位 `Ctrl+Alt+Shift+向左箭头` 尚未从键位表核对，仅来自实拍菜单文字。

## 5. 复现

```powershell
python tools\dump_grid_action_keys.py > artifacts\datagrip-ref\dg-grid-action-keys.txt
python tools\scan_dg_actions.py
```

`dump_grid_action_keys.py` 输出中英对照全表（403 行）；`scan_dg_actions.py` 按字面量核验可疑 id 是否存在。
