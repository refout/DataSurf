using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 树行三态配色：选中（树有焦点）、选中（焦点在别处）、未选中悬停。
/// 背景只画在行根上，不改节点前景、图标与状态点颜色；画刷复用 <see cref="Palette"/> 行态原语，
/// 与数据网格三态同一套口径，避免两套选中色互相漂移。
/// </summary>
internal sealed partial class SchemaTree
{
    private readonly HashSet<TreeViewItem> _rowStateItems = new();
    private TreeViewItem? _hoverItem;
    private bool _treeFocused = true;

    private void InitializeRowState()
    {
        _view.GotFocus += OnTreeFocusChanged;
        _view.LostFocus += OnTreeFocusChanged;
    }

    /// <summary>把行纳入三态跟踪；模板尚未应用时先挂事件，模板应用后由 <see cref="ApplyRowState"/> 回补底色。</summary>
    private void AttachRowState(TreeViewItem item)
    {
        if (!_rowStateItems.Add(item))
        {
            ApplyRowState(item);
            return;
        }

        item.PropertyChanged += OnRowStatePropertyChanged;
        item.PointerEntered += OnRowPointerEntered;
        item.PointerExited += OnRowPointerExited;
        item.DetachedFromVisualTree += OnRowDetached;
        ApplyRowState(item);
    }

    private void OnRowDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is TreeViewItem item)
        {
            DetachRowState(item);
        }
    }

    private void DetachRowState(TreeViewItem item)
    {
        _rowStateItems.Remove(item);
        item.PropertyChanged -= OnRowStatePropertyChanged;
        item.PointerEntered -= OnRowPointerEntered;
        item.PointerExited -= OnRowPointerExited;
        item.DetachedFromVisualTree -= OnRowDetached;
        if (ReferenceEquals(_hoverItem, item))
        {
            _hoverItem = null;
        }
    }

    private void OnRowStatePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is TreeViewItem item && e.Property == TreeViewItem.IsSelectedProperty)
        {
            ApplyRowState(item);
        }
    }

    private void OnRowPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is not TreeViewItem item)
        {
            return;
        }

        var previous = _hoverItem;
        _hoverItem = item;
        if (previous is not null && !ReferenceEquals(previous, item))
        {
            ApplyRowState(previous);
        }

        ApplyRowState(item);
    }

    private void OnRowPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is not TreeViewItem item)
        {
            return;
        }

        if (ReferenceEquals(_hoverItem, item))
        {
            _hoverItem = null;
        }

        ApplyRowState(item);
    }

    private void OnTreeFocusChanged(object? sender, RoutedEventArgs e)
    {
        _treeFocused = _view.IsFocused;
        foreach (var item in _rowStateItems)
        {
            ApplyRowState(item);
        }
    }

    private void ApplyRowState(TreeViewItem item)
    {
        IBrush? background = null;
        if (item.IsSelected)
        {
            background = _treeFocused ? Palette.RowSelected : Palette.RowSelectedUnfocused;
        }
        else if (ReferenceEquals(_hoverItem, item))
        {
            background = Palette.RowHover;
        }

        item.Background = background;
        var root = item.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Name == "PART_LayoutRoot");
        if (root is not null)
        {
            root.Background = background;
        }
    }

    /// <summary>自检口径：当前行实际生效的底色画刷（选中焦点 / 选中失焦 / 悬停 / 空）。</summary>
    internal IBrush? RowStateBrushForTest(TreeViewItem item) => item.Background;

    /// <summary>自检口径：直接设定树是否持有焦点，驱动选中失焦态回读；不走真实指针注入。</summary>
    internal void RowStateSetFocusedForTest(bool focused)
    {
        _treeFocused = focused;
        foreach (var item in _rowStateItems)
        {
            ApplyRowState(item);
        }
    }

    /// <summary>自检口径：直接设定悬停行，驱动悬停态回读；不走真实指针注入。</summary>
    internal void RowStateSetHoverForTest(TreeViewItem? item)
    {
        _hoverItem = item;
        foreach (var row in _rowStateItems)
        {
            ApplyRowState(row);
        }
    }
}
