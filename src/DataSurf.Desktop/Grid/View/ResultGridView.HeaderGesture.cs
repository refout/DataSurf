using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Results.GridParity;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>
    /// 列头手势判定：裸单击只选整列、不触发 ORDER BY；Alt+单击追加升序；Alt+双击追加降序。
    /// 判定口径与 <see cref="HeaderGesture"/> 保持一致，事件出口仍走现有排序事件。
    /// </summary>
    internal void HandleHeaderGesture(int index, bool doubleClick, bool alt, bool shift, bool control)
    {
        var modifiers = new HeaderModifiers(alt, shift, control);
        switch (HeaderGesture.Interpret(doubleClick, modifiers))
        {
            case HeaderGestureIntent.SelectColumn:
                SelectCurrentColumn();
                break;
            case HeaderGestureIntent.AppendAscending:
                AppendOrder(index, descending: false, SortTriggerKind.ToggleClick);
                break;
            case HeaderGestureIntent.AppendDescending:
                AppendOrder(index, descending: true, SortTriggerKind.Explicit);
                break;
        }
    }

    /// <summary>追加一条排序：已存在同列按触发来源裁决方向，否则按次序追加到 ORDER BY。</summary>
    private void AppendOrder(int index, bool descending, SortTriggerKind kind)
    {
        if (index < 0)
        {
            return;
        }

        AddLocalSort(index, descending, kind);
        SortDirectionRequested?.Invoke(index, descending, kind);
        RefreshOrderBar();
    }

    /// <summary>
    /// 列名右侧排序图标的点击：不按修饰键时按 DataGrip 口径「不叠加」——先清掉其它列，
    /// 只留本列排序，同列再点在同一方向上翻转；按住 Alt 时改为叠加一条。
    /// </summary>
    /// <param name="index">列序号。</param>
    /// <param name="alt">是否按住 Alt。</param>
    internal void SortFromIndicator(int index, bool alt)
    {
        if (index < 0)
        {
            return;
        }

        if (alt)
        {
            AppendOrder(index, descending: false, SortTriggerKind.ToggleClick);
            return;
        }

        // 已经按本列升序排过时，再点要翻成降序；其余情况一律先按升序落。
        var flip = _localSortIndex == index && !_localSortDesc;
        SortLocal(index, flip, append: false, SortTriggerKind.ReplaceClick);
        SortDirectionRequested?.Invoke(index, flip, SortTriggerKind.ReplaceClick);
        RefreshOrderBar();
    }

    /// <summary>清除排序：同时清回库 ORDER BY 与本页本地排序。</summary>
    internal void HandleClearSort()
    {
        ClearLocalSort();
        ClearSortRequested?.Invoke();
        RefreshOrderBar();
    }

    /// <summary>Ctrl+Alt+Shift+Backspace 清除排序；命中按键组合返回已处理。</summary>
    internal bool TryHandleClearSortKey(KeyEventArgs e)
    {
        if (e.Key != Key.Back || !e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || !e.KeyModifiers.HasFlag(KeyModifiers.Alt) || !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return false;
        }

        e.Handled = true;
        HandleClearSort();
        return true;
    }

    /// <summary>修饰键快照转 Core 手势判定输入。</summary>
    private static HeaderModifiers ReadModifiers(KeyModifiers modifiers) => new(
        modifiers.HasFlag(KeyModifiers.Alt),
        modifiers.HasFlag(KeyModifiers.Shift),
        modifiers.HasFlag(KeyModifiers.Control));

    /// <summary>
    /// 顶部 ORDER BY 条按生效顺序渲染：`amount` / `amount DESC`；多列按追加次序。
    /// 没有回库排序时退回本页本地排序文本。
    /// </summary>
    internal string OrderByBarText()
    {
        var orders = SortOrders.ToArray();
        if (orders.Length == 0)
        {
            return _localSortIndex < 0 ? string.Empty : LocalSortText();
        }

        return string.Join(", ", orders.Select(order => OrderByLabel.Render(order.Column, order.Descending)));
    }

    /// <summary>构建顶部可折叠 ORDER BY 条；无排序时整条隐藏。</summary>
    private Border BuildOrderBar()
    {
        _orderBarText = new TextBlock
        {
            FontFamily = MonoFamily,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(8, 0),
        };
        _orderClear = new Button
        {
            Classes = { "icon" },
            Content = OrderBarSpec.ClearGlyph,
            FontSize = 11,
            MinWidth = 22,
            MinHeight = 22,
            Padding = new Thickness(4, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(_orderClear, OrderBarSpec.ClearAccessibleName);
        _orderClear.Click += (_, _) => HandleClearSort();

        var row = new DockPanel { LastChildFill = true, Children = { _orderBarText, _orderClear } };
        DockPanel.SetDock(_orderClear, Dock.Right);

        return new Border
        {
            Height = 24,
            Background = Palette.SurfaceAlt,
            Child = row,
            IsVisible = false,
        };
    }

    /// <summary>按当前回库/本地排序刷新 ORDER BY 条文本与可见性；无排序时整条隐藏。</summary>
    internal void RefreshOrderBar()
    {
        if (_orderBar is null || _orderBarText is null)
        {
            return;
        }

        var hasOrder = SortOrders.Count > 0 || _localSortIndex >= 0;
        _orderBar.IsVisible = hasOrder;
        _orderBarText.Text = hasOrder ? OrderBarSpec.Prefix + OrderByBarText() : string.Empty;
    }

    /// <summary>自检：ORDER BY 条当前文本。</summary>
    internal string OrderBarText => _orderBarText?.Text ?? string.Empty;

    /// <summary>自检：ORDER BY 条当前是否可见。</summary>
    internal bool OrderBarVisible => _orderBar?.IsVisible ?? false;
}
