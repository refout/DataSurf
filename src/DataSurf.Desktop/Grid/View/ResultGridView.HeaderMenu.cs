using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using DataSurf.Core.Results.GridParity;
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

    /// <summary>表头右键菜单规格（17 项，顺序照 DataGrip 2026.3）；自检与离线断言共用。</summary>
    internal static IReadOnlyList<ColumnHeaderMenuItem> HeaderMenuSpec => ColumnHeaderMenuItem.Items;

    /// <summary>构建表头专用右键菜单；不复用单元格/行菜单。每项接到真实方法，未落地项置灰并写明原因。</summary>
    private ContextMenu BuildHeaderContextMenu()
    {
        var menu = new ContextMenu();
        var index = CurrentOutputColumn;

        foreach (var spec in HeaderMenuSpec)
        {
            var item = new MenuItem
            {
                Header = spec.Header,
                IsEnabled = spec.Enabled,
            };

            if (!spec.Enabled)
            {
                ToolTip.SetTip(item, spec.DisableReason);
            }
            else
            {
                item.Click += (_, _) => InvokeHeaderMenuItem(spec.Key, index);
            }

            menu.Items.Add(item);
        }

        return menu;
    }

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
            case "ResetColumnWidth":
                ResetColumnWidths();
                break;
            case "FitColumnWidthToViewport":
                FitColumnWidthToViewport(index);
                break;
            case "OrderAscending":
                SortDirectionRequested?.Invoke(index, false, SortTriggerKind.Explicit);
                break;
            case "OrderDescending":
                SortDirectionRequested?.Invoke(index, true, SortTriggerKind.Explicit);
                break;
            case "AddToOrderByAscending":
                AddLocalSort(index, descending: false);
                break;
            case "AddToOrderByDescending":
                AddLocalSort(index, descending: true);
                break;
            case "LocalFilter":
                OpenHeaderFilter(index);
                break;
            case "ClearSort":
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
