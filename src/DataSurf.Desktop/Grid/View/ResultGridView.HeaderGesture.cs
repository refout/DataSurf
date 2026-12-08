using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Localization;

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

    /// <summary>Ctrl+W 选中当前列；命中按键组合返回已处理。</summary>
    internal bool TryHandleSelectColumnKey(KeyEventArgs e)
    {
        if (e.Key != Key.W || !e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || e.KeyModifiers.HasFlag(KeyModifiers.Alt) || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return false;
        }

        e.Handled = true;
        SelectCurrentColumn();
        return true;
    }

    /// <summary>Alt+Shift+↑ / Alt+Shift+↓ 对当前列整份排序（升 / 降）；命中按键组合返回已处理。</summary>
    internal bool TryHandleOrderKey(KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt) || !e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            || e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Up:
                e.Handled = true;
                SortCurrentColumn(descending: false);
                return true;
            case Key.Down:
                e.Handled = true;
                SortCurrentColumn(descending: true);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Ctrl+Alt+Shift+左箭头重置当前列宽；命中按键组合返回已处理。</summary>
    internal bool TryHandleResetWidthKey(KeyEventArgs e)
    {
        if (e.Key != Key.Left || !e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || !e.KeyModifiers.HasFlag(KeyModifiers.Alt) || !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return false;
        }

        e.Handled = true;
        ResetCurrentColumnWidth();
        return true;
    }

    /// <summary>列头菜单相关快捷键派发：选中列 / 排序 / 重置列宽 / 清除排序；命中任一返回已处理。</summary>
    internal bool TryHandleHeaderMenuKeys(KeyEventArgs e) =>
        TryHandleSelectColumnKey(e)
        || TryHandleOrderKey(e)
        || TryHandleResetWidthKey(e)
        || TryHandleClearSortKey(e);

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

    /// <summary>ORDER BY 条当前已提交的表达式（不含前缀）；Esc 与解析失败时还原到这份文本。</summary>
    private string _orderBarCommittedText = string.Empty;

    /// <summary>把整份 ORDER BY 列序交回外壳回库重跑；列序模型与列头点击链路一致。</summary>
    public event Action<IReadOnlyList<(string Column, bool Descending)>>? OrderByReplaced;

    /// <summary>构建顶部 ORDER BY 条：前缀标签 + 可编辑表达式框 + 清除按钮；结果有列后整条可见。</summary>
    private Border BuildOrderBar()
    {
        var prefix = new TextBlock
        {
            Text = OrderBarSpec.Prefix,
            FontFamily = MonoFamily,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            IsHitTestVisible = false,
        };

        _orderBarInput = new TextBox
        {
            FontFamily = MonoFamily,
            FontSize = 12,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(4, 2, 8, 2),
            AcceptsReturn = false,
            PlaceholderText = Ui.T("Grid Order By Placeholder"),
        };
        _orderBarInput.KeyDown += OnOrderBarKeyDown;

        _orderClear = new Button
        {
            Classes = { "icon" },
            Content = OrderBarSpec.ClearGlyph,
            FontSize = 11,
            MinWidth = 22,
            MinHeight = 22,
            Padding = new Thickness(4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = false,
        };
        AutomationProperties.SetName(_orderClear, OrderBarSpec.ClearAccessibleName);
        _orderClear.Click += (_, _) => HandleClearSort();

        var row = new DockPanel { LastChildFill = true, Children = { prefix, _orderBarInput, _orderClear } };
        DockPanel.SetDock(prefix, Dock.Left);
        DockPanel.SetDock(_orderClear, Dock.Right);

        return new Border
        {
            Height = 24,
            Background = Palette.SurfaceAlt,
            Child = row,
            IsVisible = false,
        };
    }

    /// <summary>按当前回库/本地排序刷新条文本、可见性与清除按钮开关；空表达式时清除按钮置灰。</summary>
    internal void RefreshOrderBar()
    {
        if (_orderBar is null || _orderBarInput is null)
        {
            return;
        }

        var hasOrder = SortOrders.Count > 0 || _localSortIndex >= 0;
        _orderBar.IsVisible = ColumnCount > 0;
        _orderBarCommittedText = hasOrder ? OrderByBarText() : string.Empty;
        _orderBarInput.Text = _orderBarCommittedText;
        if (_orderClear is not null)
        {
            _orderClear.IsEnabled = _orderBarCommittedText.Length > 0;
        }
    }

    private void OnOrderBarKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SubmitOrderBar();
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelOrderBarEdit();
            return;
        }

        if (e.Key == Key.Down && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            e.Handled = true;
            OpenOrderHistory();
        }
    }

    /// <summary>回车提交：解析成功则替换整份 ORDER BY 并下推；失败给确定提示并还原文本、保留原排序。</summary>
    private void SubmitOrderBar()
    {
        if (_orderBarInput is null)
        {
            return;
        }

        var result = OrderByExpression.Parse(_orderBarInput.Text, ColumnNames);
        if (!result.Ok)
        {
            StatusRequested?.Invoke(Ui.T(result.ErrorKey!, result.ErrorArg ?? string.Empty));
            _orderBarInput.Text = _orderBarCommittedText;
            return;
        }

        SortOrders = result.Orders.ToArray();
        _orderBarCommittedText = OrderByBarText();
        _orderBarInput.Text = _orderBarCommittedText;
        RecordOrderHistory(_orderBarCommittedText);
        OrderByReplaced?.Invoke(result.Orders);
        RefreshOrderBar();
    }

    /// <summary>放弃编辑：还原到上次已提交的表达式，不动当前排序。</summary>
    private void CancelOrderBarEdit()
    {
        if (_orderBarInput is null)
        {
            return;
        }

        _orderBarInput.Text = _orderBarCommittedText;
    }

    /// <summary>自检：ORDER BY 条当前文本（含前缀）。</summary>
    internal string OrderBarText =>
        _orderBarInput is null ? string.Empty : OrderBarSpec.Prefix + _orderBarInput.Text;

    /// <summary>自检：ORDER BY 条当前是否可见。</summary>
    internal bool OrderBarVisible => _orderBar?.IsVisible ?? false;
}
