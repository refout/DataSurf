using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 树行三态配色：选中（树有焦点）、选中（焦点在别处）、未选中悬停。
/// 背景只画在行容器上，不改节点前景、图标与状态点颜色；画刷复用 <see cref="Palette"/> 行态原语，
/// 与数据网格三态同一套口径，避免两套选中色互相漂移。
/// </summary>
internal sealed partial class SchemaTree
{
    private readonly HashSet<SchemaNode> _rowStateNodes = new();
    private SchemaNode? _hoverNode;
    private bool _treeFocused = true;

    private void InitializeRowState()
    {
        _view.GotFocus += OnTreeFocusChanged;
        _view.LostFocus += OnTreeFocusChanged;
    }

    /// <summary>把行纳入三态跟踪；容器 realize 时由列表宿主调用。</summary>
    private void AttachRowState(ListBoxItem item, SchemaNode node)
    {
        node.RowContainer = item;
        if (!_rowStateNodes.Add(node))
        {
            ApplyRowState(node);
            return;
        }

        item.PropertyChanged += OnRowStatePropertyChanged;
        item.PointerEntered += OnRowPointerEntered;
        item.PointerExited += OnRowPointerExited;
        item.DetachedFromVisualTree += OnRowDetached;
        ApplyRowState(node);
    }

    private void OnRowDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is ListBoxItem item)
        {
            var node = _rowStateNodes.FirstOrDefault(n => ReferenceEquals(n.RowContainer, item));
            if (node is not null)
            {
                DetachRowState(item, node);
            }
        }
    }

    private void DetachRowState(ListBoxItem item, SchemaNode node)
    {
        _rowStateNodes.Remove(node);
        item.PropertyChanged -= OnRowStatePropertyChanged;
        item.PointerEntered -= OnRowPointerEntered;
        item.PointerExited -= OnRowPointerExited;
        item.DetachedFromVisualTree -= OnRowDetached;
        if (ReferenceEquals(_hoverNode, node))
        {
            _hoverNode = null;
        }

        node.RowContainer = null;
        node.SelectionBar = null;
        node.LabelBlock = null;
        node.StateDot = null;
        node.FilterBadgeButton = null;
        node.FilterBadgeText = null;
        node.ColorDot = null;
    }

    private void OnRowStatePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is ListBoxItem item && e.Property == ListBoxItem.IsSelectedProperty)
        {
            var node = _rowStateNodes.FirstOrDefault(n => ReferenceEquals(n.RowContainer, item));
            if (node is not null)
            {
                ApplyRowState(node);
            }
        }
    }

    private void OnRowPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is not ListBoxItem item)
        {
            return;
        }

        var node = _rowStateNodes.FirstOrDefault(n => ReferenceEquals(n.RowContainer, item));
        if (node is null)
        {
            return;
        }

        var previous = _hoverNode;
        _hoverNode = node;
        if (previous is not null && !ReferenceEquals(previous, node))
        {
            ApplyRowState(previous);
        }

        ApplyRowState(node);
    }

    private void OnRowPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is not ListBoxItem item)
        {
            return;
        }

        var node = _rowStateNodes.FirstOrDefault(n => ReferenceEquals(n.RowContainer, item));
        if (node is null)
        {
            return;
        }

        if (ReferenceEquals(_hoverNode, node))
        {
            _hoverNode = null;
        }

        ApplyRowState(node);
    }

    private void OnTreeFocusChanged(object? sender, RoutedEventArgs e)
    {
        _treeFocused = _view.IsFocused;
        foreach (var node in _rowStateNodes)
        {
            ApplyRowState(node);
        }
    }

    private void ApplyRowState(SchemaNode node)
    {
        var item = node.RowContainer;
        if (item is null)
        {
            return;
        }

        IBrush? background = null;
        if (item.IsSelected)
        {
            background = _treeFocused ? Palette.RowSelected : Palette.RowSelectedUnfocused;
        }
        else if (ReferenceEquals(_hoverNode, node))
        {
            background = Palette.RowHover;
        }

        item.Background = background;
        if (node.SelectionBar is { } bar)
        {
            bar.IsVisible = item.IsSelected;
        }
    }

    /// <summary>自检口径：当前行实际生效的底色画刷（选中焦点 / 选中失焦 / 悬停 / 空）。</summary>
    internal IBrush? RowStateBrushForTest(SchemaNode node) => node.RowContainer?.Background;

    /// <summary>自检口径：直接设定树是否持有焦点，驱动选中失焦态回读；不走真实指针注入。</summary>
    internal void RowStateSetFocusedForTest(bool focused)
    {
        _treeFocused = focused;
        foreach (var node in _rowStateNodes)
        {
            ApplyRowState(node);
        }
    }

    /// <summary>自检口径：直接设定悬停行，驱动悬停态回读；不走真实指针注入。</summary>
    internal void RowStateSetHoverForTest(SchemaNode? node)
    {
        _hoverNode = node;
        foreach (var row in _rowStateNodes)
        {
            ApplyRowState(row);
        }
    }
}
