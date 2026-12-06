using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace DataSurf.Desktop.Grid.View;

/// <summary>
/// 行三态配色：选中（聚焦）、选中（失焦）、悬停。背景只画在行根上，
/// 单元格自身的前景、NULL 色与修改标记色一律不动，避免整行压暗后状态色看不清。
/// </summary>
internal sealed partial class ResultGridView
{
    private readonly HashSet<DataGridRow> _materializedRows = new();
    private DataGridRow? _hoverRow;
    private bool _gridFocused = true;

    private void InitializeRowState()
    {
        _grid.LoadingRow += OnRowStateLoading;
        _grid.UnloadingRow += OnRowStateUnloading;
        _grid.GotFocus += OnGridFocusChanged;
        _grid.LostFocus += OnGridFocusChanged;
        _grid.SelectionChanged += OnGridSelectionChanged;
    }

    /// <summary>页签关闭时解绑行态/焦点/选中事件，并移除已物化行上的残留订阅。</summary>
    internal void ReleaseRowState()
    {
        _grid.LoadingRow -= OnRowStateLoading;
        _grid.UnloadingRow -= OnRowStateUnloading;
        _grid.GotFocus -= OnGridFocusChanged;
        _grid.LostFocus -= OnGridFocusChanged;
        _grid.SelectionChanged -= OnGridSelectionChanged;
        foreach (var row in _materializedRows.ToArray())
        {
            DetachRow(row);
        }

        _hoverRow = null;
    }

    private void OnRowStateLoading(object? sender, DataGridRowEventArgs e)
    {
        var row = e.Row;
        if (!_materializedRows.Add(row))
        {
            ApplyRowState(row);
            return;
        }

        row.PropertyChanged += OnRowPropertyChanged;
        row.PointerEntered += OnRowPointerEntered;
        row.PointerExited += OnRowPointerExited;
        row.DetachedFromVisualTree += OnRowDetached;
        ApplyRowState(row);
    }

    private void OnRowStateUnloading(object? sender, DataGridRowEventArgs e) => DetachRow(e.Row);

    private void OnRowDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is DataGridRow row)
        {
            DetachRow(row);
        }
    }

    private void DetachRow(DataGridRow row)
    {
        _materializedRows.Remove(row);
        row.PropertyChanged -= OnRowPropertyChanged;
        row.PointerEntered -= OnRowPointerEntered;
        row.PointerExited -= OnRowPointerExited;
        row.DetachedFromVisualTree -= OnRowDetached;
        if (ReferenceEquals(_hoverRow, row))
        {
            _hoverRow = null;
        }
    }

    private void OnRowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is DataGridRow row && e.Property == DataGridRow.IsSelectedProperty)
        {
            ApplyRowState(row);
        }
    }

    private void OnRowPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is not DataGridRow row)
        {
            return;
        }

        var previous = _hoverRow;
        _hoverRow = row;
        if (previous is not null && !ReferenceEquals(previous, row))
        {
            ApplyRowState(previous);
        }

        ApplyRowState(row);
    }

    private void OnRowPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is not DataGridRow row)
        {
            return;
        }

        if (ReferenceEquals(_hoverRow, row))
        {
            _hoverRow = null;
        }

        ApplyRowState(row);
    }

    private void OnGridFocusChanged(object? sender, RoutedEventArgs e)
    {
        _gridFocused = _grid.IsFocused;
        foreach (var row in _materializedRows)
        {
            ApplyRowState(row);
        }
    }

    private void OnGridSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        foreach (var row in _materializedRows)
        {
            ApplyRowState(row);
        }
    }

    private void ApplyRowState(DataGridRow row)
    {
        IBrush? background = null;
        if (row.IsSelected)
        {
            background = _gridFocused ? Palette.RowSelected : Palette.RowSelectedUnfocused;
        }
        else if (ReferenceEquals(_hoverRow, row))
        {
            background = Palette.RowHover;
        }

        row.Background = background;

        // 主题在行模板里用一个背景矩形画选中/悬停填充，
        // 只改 row.Background 盖不住它，必须同步覆盖它的 Fill。
        var backgroundRect = row.GetVisualDescendants().OfType<Rectangle>().FirstOrDefault();
        if (backgroundRect is not null)
        {
            backgroundRect.Fill = background;
        }
    }

    /// <summary>自检口径：当前视觉树里实际物化的行容器数量；虚拟化生效时应≈视口行数+缓冲，远小于已加载行数。</summary>
    internal int RealizedRowContainers =>
        _grid.GetVisualDescendants().OfType<DataGridRow>().Count();

    internal string DebugRowStateDiagnostics()
    {
        var rows = _grid.GetVisualDescendants().OfType<DataGridRow>().ToArray();
        if (rows.Length == 0)
        {
            return "rows=0";
        }

        var row = rows[0];
        var rowBg = (row.Background as SolidColorBrush)?.Color.ToString() ?? "null";
        return $"rows={rows.Length} selected={row.IsSelected} rowBg={rowBg}";
    }
}
