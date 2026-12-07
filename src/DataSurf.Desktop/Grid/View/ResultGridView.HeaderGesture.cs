using Avalonia.Input;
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
                AppendOrder(index, descending: false);
                break;
            case HeaderGestureIntent.AppendDescending:
                AppendOrder(index, descending: true);
                break;
        }
    }

    /// <summary>追加一条排序：已存在同列则更新方向，否则按次序追加到 ORDER BY。</summary>
    private void AppendOrder(int index, bool descending)
    {
        if (index < 0)
        {
            return;
        }

        AddLocalSort(index, descending);
        SortDirectionRequested?.Invoke(index, descending);
    }

    /// <summary>清除排序：同时清回库 ORDER BY 与本页本地排序。</summary>
    internal void HandleClearSort()
    {
        ClearLocalSort();
        ClearSortRequested?.Invoke();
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
}
