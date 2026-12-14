using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    private ContextMenu? _headerContextMenu;

    /// <summary>命中列头时打开表头专用右键菜单；未命中返回 false，交由单元格/行菜单处理。</summary>
    private bool TryOpenHeaderContextMenu(Visual source, PointerPressedEventArgs e)
    {
        if (source.FindAncestorOfType<DataGridColumnHeader>(includeSelf: true) is not { } header)
        {
            return false;
        }

        _headerContextMenu ??= BuildHeaderContextMenu();
        _headerContextMenu.Open(header);
        e.Handled = true;
        return true;
    }

    /// <summary>表头右键菜单规格（DataGrip 2026.3 实拍：15 个顶层行 + 2 个分组标题）；自检与离线断言共用。</summary>
    internal static IReadOnlyList<ColumnHeaderMenuItem> HeaderMenuSpec => ColumnHeaderMenuItem.Items;

    /// <summary>构建表头专用右键菜单；不复用单元格/行菜单。分组标题不可点，动作叶子接到真实方法，未落地项置灰并写明原因。</summary>
    private ContextMenu BuildHeaderContextMenu()
    {
        var menu = new ContextMenu();
        var index = CurrentOutputColumn;
        var hasActiveOrder = SortOrders.Count > 0 || _localSortIndex >= 0;

        foreach (var spec in HeaderMenuSpec)
        {
            AddHeaderItem(menu.Items, spec, index, hasActiveOrder);
        }

        return menu;
    }

    /// <summary>递归挂接菜单节点：分组标题只渲染成不可点的标题行，子项紧随其后；动作叶子接点击处理器。</summary>
    private void AddHeaderItem(ItemCollection items, ColumnHeaderMenuItem spec, int index, bool hasActiveOrder)
    {
        if (spec.IsGroupHeader)
        {
            // TODO(headermenu): 分组标题字重/配色与子项缩进的像素口径，待 header-menu-top.png 裁图量取后补齐；现状不编数字。
            var header = new MenuItem { Header = spec.Header, IsEnabled = false };
            items.Add(header);
            foreach (var child in spec.Children)
            {
                AddHeaderItem(items, child, index, hasActiveOrder);
            }

            return;
        }

        var item = new MenuItem
        {
            Header = spec.Shortcut is null ? spec.Header : spec.Header + "\t" + spec.Shortcut,
            IsEnabled = spec.IsEffectiveEnabled(hasActiveOrder),
        };

        if (spec.HasSubmenu)
        {
            BuildDisplayTypeChildren(item, index);
        }
        else if (!item.IsEnabled)
        {
            ToolTip.SetTip(item, spec.DisableReason);
        }
        else
        {
            item.Click += (_, _) => InvokeHeaderMenuItem(spec.Key, index);
        }

        items.Add(item);
    }

    /// <summary>按列形状填充「更改显示类型」子菜单：检测为首项，二进制随后插分隔线，再列解释类型。</summary>
    private void BuildDisplayTypeChildren(MenuItem parent, int index)
    {
        var shape = ShapeAt(index);
        var effective = DisplayTypeAt(index) == ColumnDisplayType.Auto
            ? DisplayTypeCatalog.DefaultFor(shape)
            : DisplayTypeAt(index);

        foreach (var type in DisplayTypeCatalog.Menu(shape))
        {
            if (type is not { } concrete)
            {
                parent.Items.Add(new Separator());
                continue;
            }

            var child = new MenuItem
            {
                Header = Ui.T(DisplayTypeCatalog.HeaderKey(concrete)),
                IsChecked = concrete == effective,
                IsEnabled = IsDisplayTypeApplicable(index, concrete),
            };
            var captured = concrete;
            child.Click += (_, _) => SetColumnDisplayType(index, captured);
            parent.Items.Add(child);
        }
    }

    private ValueShape ShapeAt(int index) =>
        index >= 0 && _result is not null
            ? ValueRules.Classify(_result.Columns[index].TypeName)
            : ValueShape.Unknown;

    /// <summary>UUID 解释要求列里至少有一个 16 字节值；其余类型都能渲染，不做假置灰。</summary>
    private bool IsDisplayTypeApplicable(int index, ColumnDisplayType type)
    {
        if (type is not (ColumnDisplayType.BinaryUuid or ColumnDisplayType.BinaryUuidSwapped))
        {
            return true;
        }

        if (ShapeAt(index) == ValueShape.Uuid)
        {
            return true;
        }

        if (index < 0 || _result is null)
        {
            return false;
        }

        foreach (var row in _result.Rows)
        {
            if (index < row.Length && row[index] is byte[] { Length: >= 16 })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 已接线的表头动作键集合，与下方 <see cref="InvokeHeaderMenuItem"/> 的 switch 分支一一对应；
    /// 无头测试据此校验可点菜单项逐个可达、派发里没有悬空分支。新增 / 改名分支时必须同步维护本集合。
    /// </summary>
    internal static IReadOnlyCollection<string> WiredHeaderMenuKeys { get; } =
    [
        "CopyColumnName",
        "SelectColumn",
        "FreezeColumn",
        "FreezeThroughColumn",
        "HideColumn",
        "HideOtherColumns",
        "ManageColumns",
        "action.FitColumnWidthToViewport",
        "action.ResetColumnsWidth",
        "OrderAscending",
        "OrderDescending",
        "action.Console.TableResult.ColumnSortAddAsc",
        "action.Console.TableResult.ColumnSortAddDesc",
        "action.Console.TableResult.ColumnLocalFilter",
        "action.Console.TableResult.ColumnSortReset",
        "ChangeDisplayType",
    ];

    /// <summary>把表头菜单项键映射到真实动作；下标失效时给确定提示，不做假动作。</summary>
    private void InvokeHeaderMenuItem(string key, int index)
    {
        switch (key)
        {
            case "CopyColumnName":
                if (index >= 0)
                {
                    _ = CopyTextAsync(ColumnNameAt(index));
                }

                break;
            case "SelectColumn":
                SelectCurrentColumn();
                break;
            case "FreezeColumn":
                PinCurrentColumn();
                break;
            case "FreezeThroughColumn":
                FreezeThroughCurrent();
                break;
            case "HideColumn":
                HideCurrentColumn();
                break;
            case "HideOtherColumns":
                HideOtherColumns();
                break;
            case "ManageColumns":
                RaiseManageColumnsEntry();
                break;
            case "action.FitColumnWidthToViewport":
                FitColumnWidthToViewport(index);
                break;
            case "action.ResetColumnsWidth":
                ResetCurrentColumnWidth();
                break;
            case "OrderAscending":
                SortDirectionRequested?.Invoke(index, false, SortTriggerKind.Explicit);
                break;
            case "OrderDescending":
                SortDirectionRequested?.Invoke(index, true, SortTriggerKind.Explicit);
                break;
            case "action.Console.TableResult.ColumnSortAddAsc":
                AddLocalSort(index, descending: false);
                break;
            case "action.Console.TableResult.ColumnSortAddDesc":
                AddLocalSort(index, descending: true);
                break;
            case "action.Console.TableResult.ColumnLocalFilter":
                OpenHeaderFilter(index);
                break;
            case "action.Console.TableResult.ColumnSortReset":
                HandleClearSort();
                break;
            default:
                StatusRequested?.Invoke(Ui.T("Grid Action Not Wired"));
                break;
        }
    }

    /// <summary>在表头漏斗锚点上展开本列取值筛选浮层。</summary>
    private void OpenHeaderFilter(int index)
    {
        if (index < 0 || index >= _headerFilters.Count)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Filter"));
            return;
        }

        var button = _headerFilters[index];
        if (button.Flyout is { } flyout)
        {
            flyout.ShowAt(button);
        }
    }

    /// <summary>仅供无头测试：按菜单项键走同一套派发，校验菜单与快捷键命中同一入口。</summary>
    internal void DebugInvokeHeaderMenuItem(string key) => InvokeHeaderMenuItem(key, -1);
}
