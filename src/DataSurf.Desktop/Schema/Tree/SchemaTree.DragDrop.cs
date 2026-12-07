using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>
/// 树交互输入：右键菜单唤起、双击打开、指针按压与就地类型搜索。
/// </summary>
internal sealed partial class SchemaTree
{

    private void OnTreeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _typeSearch.Length > 0)
        {
            _typeSearch = string.Empty;
            _typeSearchReset.Stop();
            _report(string.Empty);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Back && _typeSearch.Length > 0)
        {
            _typeSearch = _typeSearch[..^1];
            _typeSearchReset.Stop();
            if (_typeSearch.Length == 0)
            {
                _report(string.Empty);
            }
            else
            {
                _typeSearchReset.Start();
                TypeSearchSelect();
            }

            e.Handled = true;
            return;
        }

        if ((e.KeyModifiers & ~KeyModifiers.Shift) != 0)
        {
            return;
        }

        var ch = KeyChar(e.Key);
        if (ch == '\0')
        {
            return;
        }

        _typeSearch += ch;
        _typeSearchReset.Stop();
        _typeSearchReset.Start();
        TypeSearchSelect();
        e.Handled = true;
    }

    private static char KeyChar(Key key) => key switch
    {
        >= Key.A and <= Key.Z => (char)('a' + (key - Key.A)),
        >= Key.D0 and <= Key.D9 => (char)('0' + (key - Key.D0)),
        >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (key - Key.NumPad0)),
        Key.OemMinus => '-',
        Key.OemPeriod => '.',
        Key.Space => ' ',
        _ => '\0'
    };

    private void TypeSearchSelect()
    {
        var token = _typeSearch.Trim();
        if (token.Length == 0)
        {
            return;
        }

        var hit = FindFirst(_view.Items, token);
        if (hit is null)
        {
            _report("搜索：" + token + "（无匹配）");
            return;
        }

        hit.IsSelected = true;
        hit.BringIntoView();
        _report("搜索：" + token);
    }

    private TreeViewItem? FindFirst(IEnumerable<object?> items, string token)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (Labels.TryGetValue(node, out var label)
                && label.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return node;
            }

            if (node.Items.Count == 0)
            {
                continue;
            }

            var nested = FindFirst(node.Items.Cast<object?>(), token);
            if (nested is not null)
            {
                node.IsExpanded = true;
                return nested;
            }
        }

        return null;
    }

    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_view).Properties.IsRightButtonPressed
            || e.Source is not Control source)
        {
            return;
        }

        _rightPressedItem = source.FindAncestorOfType<TreeViewItem>(includeSelf: true);
    }

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Right || _rightPressedItem is not { } item)
        {
            return;
        }

        _rightPressedItem = null;
        if (item.ContextMenu is not { } menu)
        {
            return;
        }

        // 两个坑叠在一起：一是在 PointerReleased 的调用栈里 Open，菜单会被同一次右键释放
        // 当成“点到外面”立刻关掉；二是按 TreeViewItem 定位会被树里的负边距带偏，
        // 菜单开到屏幕外。菜单在当前输入处理结束后再开，并固定按鼠标位置展开。
        item.IsSelected = true;
        e.Handled = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                menu.Placement = PlacementMode.Pointer;
                menu.Open(item);
            },
            DispatcherPriority.Background);
    }

    private void OnTreeContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is not Control source
            || source.FindAncestorOfType<TreeViewItem>(includeSelf: true) is not { } item
            || item.ContextMenu is not { } menu)
        {
            return;
        }

        item.IsSelected = true;
        e.Handled = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                menu.Placement = PlacementMode.Pointer;
                menu.Open(item);
            },
            DispatcherPriority.Background);
    }

    private void OnTreeDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Control source)
        {
            return;
        }

        var item = source.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        if (item?.Tag is SavedConnection saved)
        {
            e.Handled = true;
            if (_connectSaved is not null)
            {
                _ = _connectSaved(saved, item);
            }

            return;
        }

        if (item?.Tag is not ObjectRef reference)
        {
            return;
        }

        if (!IsQueryable(reference.Kind))
        {
            if (reference.Kind.Equals("role", StringComparison.OrdinalIgnoreCase) && _manageRoles is not null)
            {
                e.Handled = true;
                _ = _manageRoles(_session!);
            }

            return;
        }

        e.Handled = true;
        _openTable(reference.Container, reference.Name);
    }
}
