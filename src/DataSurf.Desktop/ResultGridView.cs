using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Values;

namespace DataSurf.Desktop;

/// <summary>
/// 结果网格。数据、列宽、排序、虚拟化、键盘导航和复制都交给
/// Avalonia.Controls.DataGrid（FluentAvalonia 依赖里带的就是这个版本），
/// 这里只做三件事：按结果集生成列、把单元格渲染成 DataGrip 那套密度、记账待提交的修改。
/// </summary>
internal sealed class ResultGridView : UserControl
{
    private static readonly FontFamily MonoFamily = FontFamily.Parse(Palette.MonoFont);
    private static readonly IBrush EditBrush = Palette.Edit;

    /// <summary>行高与字号由设置页写进这两个静态值，之后新建的网格都按它排。</summary>
    public static double RowHeight { get; set; } = 28;

    public static double CellFontSize { get; set; } = 12;

    /// <summary>时间列的显示时区；为空按系统时区。</summary>
    public static TimeZoneInfo? DisplayTimeZone { get; set; }

    /// <summary>导出菜单里排第一并标“默认”的格式。</summary>
    public static string DefaultExportFormat { get; set; } = "csv";

    private readonly DataGrid _grid = new();
    private readonly ObservableCollection<DataRow> _rows = new();
    private readonly TextBlock _empty = new()
    {
        FontSize = 12,
        Foreground = Palette.Muted,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        IsVisible = false,
    };

    private QueryResult? _result;
    private bool _suppressEdit;
    private string _filter = string.Empty;

    private DataKind[] _kinds = Array.Empty<DataKind>();

    public ResultGridView()
    {
        // 只保留功能属性：行号走行头，编辑开关由外壳控制。
        // 行高、表头高、行线、底色、字号这些都吃 FluentAvalonia 的默认值。
        _grid.AutoGenerateColumns = false;
        _grid.HeadersVisibility = DataGridHeadersVisibility.All;
        _grid.IsReadOnly = true;
        _grid.RowHeight = RowHeight;
        _grid.FontSize = CellFontSize;
        _grid.ItemsSource = _rows;
        _grid.CellEditEnding += OnCellEditEnding;
        _grid.LoadingRow += OnLoadingRow;
        _grid.ContextMenu = BuildContextMenu();
        _grid.CanUserReorderColumns = true;
        _grid.ColumnReordered += (_, _) => ColumnOrderChanged?.Invoke(DisplayColumnNames);
        _grid.AddHandler(InputElement.DoubleTappedEvent, OnGridDoubleTapped, RoutingStrategies.Bubble);

        Content = new AvaloniaGrid { Children = { _grid, _empty } };
    }

    /// <summary>右键「复制为 INSERT」。</summary>
    /// <summary>设置页改完行高/字号后，把当前网格按新口径重排一次。</summary>
    public void ApplyDensity()
    {
        _grid.RowHeight = RowHeight;
        _grid.FontSize = CellFontSize;
    }

    /// <summary>右键「查看大对象」，参数是列名与单元格原值。</summary>
    public event Action<string, object?>? InspectRequested;

    /// <summary>取当前单元格的列名与原值；没有结果或没选中列时返回 false。</summary>
    public bool TryGetCurrentCell(out string column, out object? value)
    {
        column = string.Empty;
        value = null;
        var result = _result;
        var rowIndex = _grid.SelectedIndex;
        var columnIndex = _grid.CurrentColumn is { } current ? _grid.Columns.IndexOf(current) : -1;
        if (result is null || rowIndex < 0 || rowIndex >= result.Rows.Count
            || columnIndex < 0 || columnIndex >= result.Columns.Count)
        {
            return false;
        }

        column = result.Columns[columnIndex].Name;
        value = result.Rows[rowIndex][columnIndex];
        return true;
    }

    /// <summary>复制为语句：模式 + 选中行 + 选中列名。</summary>
    public event Action<string, IReadOnlyList<int>, IReadOnlyList<string>>? CopySqlRequested;

    /// <summary>右键能选“复制为”；没有主键时 UPDATE 灰着并给出原因。</summary>
    public bool UpdateCopyEnabled { get; set; } = true;

    public string UpdateCopyHint { get; set; } = "需要主键才能生成 UPDATE";

    /// <summary>只读时双击单元格：把列号报给外壳，用外键跳转。</summary>
    public event Action<int>? CellActivated;

    /// <summary>选中某一行（按可见顺序）。</summary>
    public void SelectRow(int index)
    {
        if (index >= 0 && index < _rows.Count)
        {
            _grid.SelectedIndex = index;
        }
    }

    /// <summary>取当前选中行某一列的原始值。</summary>
    public object? SelectedValue(int column)    {
        var index = _grid.SelectedIndex;
        if (index < 0 || index >= _rows.Count || column < 0 || column >= _rows[index].Values.Length)
        {
            return null;
        }

        return _rows[index].Current(column);
    }

    /// <summary>按某一列的等值过滤（外键跳转用），与文本筛选叠加。</summary>
    public bool FilterToValue(string column, object? value)
    {
        var result = _result;
        if (result is null)
        {
            return false;
        }

        var index = -1;
        for (var i = 0; i < result.Columns.Count; i++)
        {
            if (result.Columns[i].Name.Equals(column, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return false;
        }

        _valueFilters[index] = new HashSet<string>(StringComparer.Ordinal) { Format(value) };
        _suppressEdit = true;
        try
        {
            RebuildRows();
        }
        finally
        {
            _suppressEdit = false;
        }

        return _rows.Count > 0;
    }

    private void OnGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (!_grid.IsReadOnly || e.Source is not Control source)
        {
            return;
        }

        var cell = source.FindAncestorOfType<DataGridCell>(includeSelf: true);
        if (cell is null)
        {
            return;
        }

        var column = _grid.CurrentColumn;
        if (column is not null && _grid.Columns.IndexOf(column) is var index and >= 0)
        {
            CellActivated?.Invoke(index);
        }
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var copy = new MenuItem { Header = "复制为" };

        var insertAll = new MenuItem { Header = "INSERT（全部列）" };
        insertAll.Click += (_, _) => CopySqlRequested?.Invoke("insert-all", SelectedRowIndexes, Array.Empty<string>());
        copy.Items.Add(insertAll);

        var insertSelected = new MenuItem { Header = "INSERT（当前列）" };
        insertSelected.Click += (_, _) => CopySqlRequested?.Invoke("insert-selected", SelectedRowIndexes, SelectedColumnNames);
        copy.Items.Add(insertSelected);

        var update = new MenuItem
        {
            Header = "UPDATE（按主键）",
            IsEnabled = UpdateCopyEnabled,
        };
        if (!UpdateCopyEnabled)
        {
            ToolTip.SetTip(update, UpdateCopyHint);
        }

        update.Click += (_, _) => CopySqlRequested?.Invoke("update", SelectedRowIndexes, Array.Empty<string>());
        copy.Items.Add(update);
        menu.Items.Add(copy);
        var inspect = new MenuItem { Header = "查看大对象…" };
        inspect.Click += (_, _) =>
        {
            if (TryGetCurrentCell(out var column, out var value))
            {
                InspectRequested?.Invoke(column, value);
            }
        };
        menu.Items.Add(inspect);

        menu.Items.Add(new Separator());
        var formats = new[] { "CSV", "JSON", "INSERT" };
        var ordered = formats.OrderByDescending(format =>
            format.Equals(DefaultExportFormat, StringComparison.OrdinalIgnoreCase));
        foreach (var format in ordered)
        {
            var isDefault = format.Equals(DefaultExportFormat, StringComparison.OrdinalIgnoreCase);
            var item = new MenuItem { Header = "导出为 " + format + (isDefault ? "（默认）" : string.Empty) + "…" };
            var captured = format.ToLowerInvariant();
            item.Click += (_, _) => ExportRequested?.Invoke(captured);
            menu.Items.Add(item);
        }

        return menu;
    }

    /// <summary>右键导出结果，交给外壳写文件。</summary>
    public event Action<string>? ExportRequested;

    /// <summary>列头点击：按该列回库排序；按住 Shift 追加为多列。</summary>
    public event Action<int, bool>? SortRequested;

    /// <summary>本地筛选变化，外壳据此刷新“本页命中”数字。</summary>
    public event Action? FilterChanged;

    /// <summary>拖动列头后把新顺序交出去，数据页据此记住布局。</summary>
    public event Action<IReadOnlyList<string>>? ColumnOrderChanged;

    private readonly Dictionary<int, HashSet<string>> _valueFilters = new();
    private readonly List<Action> _filterHooks = new();
    private int _localSortIndex = -1;
    private bool _localSortDesc;

    /// <summary>本页排序（不动数据库），只对已载入的行生效。</summary>
    public void SortLocal(int index, bool descending)
    {
        _localSortIndex = index;
        _localSortDesc = descending;
        RebuildRows();
        FilterChanged?.Invoke();
    }

    public bool IsLocalSorted(int index) => _localSortIndex == index;

    /// <summary>某列在“已载入的行里”命中多少行，供列头显示命中数。</summary>
    public int ColumnHitCount(int index)
    {
        if (_result is null)
        {
            return 0;
        }

        var count = 0;
        foreach (var values in _result.Rows)
        {
            if (!Passes(values, _filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            {
                continue;
            }

            if (!PassesColumnFilters(values))
            {
                continue;
            }

            count++;
        }

        return count;
    }

    public IReadOnlyList<string> DistinctValues(int index, int max = 50)
    {
        if (_result is null || index >= _result.Columns.Count)
        {
            return [];
        }

        var seen = new List<string>();
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var values in _result.Rows)
        {
            if (index >= values.Length)
            {
                continue;
            }

            var text = Format(values[index]);
            if (set.Add(text))
            {
                seen.Add(text);
                if (seen.Count >= max)
                {
                    break;
                }
            }
        }

        return seen;
    }

    public void SetValueFilter(int index, IEnumerable<string>? allowed)
    {
        if (allowed is null)
        {
            _valueFilters.Remove(index);
        }
        else
        {
            _valueFilters[index] = new HashSet<string>(allowed, StringComparer.Ordinal);
        }

        RebuildRows();
        foreach (var hook in _filterHooks)
        {
            hook();
        }

        FilterChanged?.Invoke();
    }

    public bool HasValueFilter(int index) => _valueFilters.ContainsKey(index);

    /// <summary>本页是否还有额外筛选/排序，仅影响提示文案。</summary>
    public bool HasLocalView => _filter.Length > 0 || _valueFilters.Count > 0 || _localSortIndex >= 0;

    private bool PassesColumnFilters(object?[] values)
    {
        foreach (var (index, allowed) in _valueFilters)
        {
            if (index >= values.Length || !allowed.Contains(Format(values[index])))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>有待提交的单元格修改时才允许双击进入编辑。</summary>
    public bool Editable
    {
        get => !_grid.IsReadOnly;
        set => _grid.IsReadOnly = !value;
    }

    /// <summary>修改记账后通知外壳刷新「提交 / 撤销」那一条。</summary>
    public event Action? EditsChanged;

    public QueryResult? Result => _result;

    public int SelectedRowIndex => _grid.SelectedIndex;

    /// <summary>多选时的行下标；没多选就取当前行，再没有就第 0 行。</summary>
    public IReadOnlyList<int> SelectedRowIndexes
    {
        get
        {
            var indexes = _grid.SelectedItems?
                .OfType<DataRow>()
                .Select(static row => row.Number - 1)
                .ToArray();
            if (indexes is { Length: > 0 })
            {
                return indexes;
            }

            var current = _grid.SelectedIndex;
            return current >= 0 ? new[] { current } : new[] { 0 };
        }
    }

    /// <summary>
    /// 列头：名称点一下回库排序（Shift 追加多列），右侧漏斗打开本页取值筛选，
    /// 筛选生效时名称后面挂上本页命中数。整块头部都是本地行为，不额外发查询。
    /// </summary>
    private Control BuildHeader(int index, string name)
    {
        var label = new TextBlock
        {
            Text = name,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var hit = new TextBlock
        {
            FontSize = 10,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0),
        };
        var filter = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("chevron-down", 12, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 0, 0),
        };
        ToolTip.SetTip(filter, "本页取值筛选");

        void RefreshHit()
        {
            hit.Text = HasValueFilter(index) ? ColumnHitCount(index).ToString(CultureInfo.InvariantCulture) : string.Empty;
        }

        RefreshHit();
        _filterHooks.Add(RefreshHit);

        var flyout = new MenuFlyout();
        flyout.Opening += (_, _) => FillValueFilter(flyout, index);
        filter.Flyout = flyout;

        label.PointerPressed += (_, e) =>
        {
            var append = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            SortRequested?.Invoke(index, append);
            e.Handled = true;
        };

        var header = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(filter, Dock.Right);
        header.Children.Add(filter);
        header.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { label, hit },
        });
        return header;
    }

    private void FillValueFilter(MenuFlyout flyout, int index)
    {
        flyout.Items.Clear();
        var values = DistinctValues(index);
        var allowed = HasValueFilter(index) ? _valueFilters[index] : new HashSet<string>(values, StringComparer.Ordinal);

        var boxes = new List<(CheckBox Box, string Value)>();
        foreach (var value in values)
        {
            var box = new CheckBox
            {
                Content = value.Length > 40 ? value[..40] + "…" : value,
                IsChecked = allowed.Contains(value),
                Margin = new Thickness(0, 1, 0, 1),
            };
            boxes.Add((box, value));
            flyout.Items.Add(new MenuItem { Header = box });
        }

        void Apply()
        {
            var keep = boxes.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Value).ToArray();
            SetValueFilter(index, keep.Length == values.Count ? null : keep);
            flyout.Hide();
        }

        foreach (var (box, _) in boxes)
        {
            box.IsCheckedChanged += (_, _) => Apply();
        }

        flyout.Items.Add(new Separator());
        var sortAsc = new MenuItem { Header = "本页升序（不重查）" };
        sortAsc.Click += (_, _) =>
        {
            SortLocal(index, false);
            FilterChanged?.Invoke();
        };
        var sortDesc = new MenuItem { Header = "本页降序（不重查）" };
        sortDesc.Click += (_, _) =>
        {
            SortLocal(index, true);
            FilterChanged?.Invoke();
        };
        flyout.Items.Add(sortAsc);
        flyout.Items.Add(sortDesc);

        var clear = new MenuItem { Header = "清除本列筛选" };
        clear.Click += (_, _) => SetValueFilter(index, null);
        flyout.Items.Add(clear);
    }

    /// <summary>当前列名；没选中列就是空，调用方按全部列处理。</summary>
    public IReadOnlyList<string> SelectedColumnNames => _grid.CurrentColumn?.Tag is int index
        ? new[] { ColumnNames[index] }
        : Array.Empty<string>();

    public bool HasEdits => _rows.Any(static row => row.Pending.Count > 0);

    public int EditCount => _rows.Sum(static row => row.Pending.Count);

    /// <summary>形状校验没过、提交时必须拦下的单元格。</summary>
    public IReadOnlyList<string> Issues
    {
        get
        {
            var result = _result;
            if (result is null)
            {
                return [];
            }

            var list = new List<string>();
            foreach (var row in _rows)
            {
                foreach (var (column, problem) in row.Invalid)
                {
                    var name = column >= 0 && column < result.Columns.Count ? result.Columns[column].Name : "?";
                    list.Add("行 " + row.Number + " · " + name + "：" + problem);
                }
            }

            return list;
        }
    }

    public void SetResult(QueryResult? result)
    {
        _suppressEdit = true;
        try
        {
            _result = result;

            _filterHooks.Clear();
            _rows.Clear();
            _grid.Columns.Clear();

            if (result is null)
            {
                ShowEmpty("执行后在此显示结果");
                return;
            }

            if (result.Columns.Count == 0)
            {
                var text = result.AffectedRows > 0
                    ? "影响行数 " + result.AffectedRows
                    : result.Message ?? "语句已执行";
                ShowEmpty(text + " · " + result.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + " ms");
                return;
            }

            _empty.IsVisible = false;
            _grid.IsVisible = true;

            for (var i = 0; i < result.Columns.Count; i++)
            {
                var index = i;
                var numeric = IsNumericColumn(result, index);
                var column = new DataGridTemplateColumn
                {
                    Header = BuildHeader(index, result.Columns[index].Name),
                    Width = DataGridLength.Auto,
                    Tag = index,
                    SortMemberPath = "Cells[" + index + "]",
                    CellTemplate = new FuncDataTemplate<DataRow>((_, _) => BuildCell(index, numeric), true),
                    CellEditingTemplate = new FuncDataTemplate<DataRow>(
                        (_, _) => BuildEditor(index, index < _kinds.Length ? _kinds[index] : DataKind.Text),
                        true),
                };
                _grid.Columns.Add(column);
            }

            for (var i = 0; i < result.Rows.Count; i++)
            {
                _rows.Add(new DataRow(result.Rows[i], i + 1, result.Columns.Count));
            }

            if (HasLocalView)
            {
                RebuildRows();
            }
        }
        finally
        {
            _suppressEdit = false;
        }
    }

    /// <summary>本页筛选：空格分隔的每个词都要落在某一列里；只筛已载入的行，不重新查库。</summary>
    public void SetFilter(string? text)
    {
        var next = text ?? string.Empty;
        if (string.Equals(_filter, next, StringComparison.Ordinal))
        {
            return;
        }

        _filter = next;
        _suppressEdit = true;
        try
        {
            RebuildRows();
        }
        finally
        {
            _suppressEdit = false;
        }

        EditsChanged?.Invoke();
    }

    /// <summary>清掉本页筛选、取值筛选与本地排序；新执行的结果从干净状态开始。</summary>
    public void ClearLocalView()
    {
        _filter = string.Empty;
        _valueFilters.Clear();
        _localSortIndex = -1;
        _localSortDesc = false;
    }

    /// <summary>当前显示的行数（筛选后）。</summary>
    public int VisibleRowCount => _rows.Count;

    /// <summary>结果集原始行数，筛选提示里的分母。</summary>
    public int TotalRowCount => _result?.Rows.Count ?? 0;

    /// <summary>本页排序当前是不是降序。</summary>
    public bool LocalSortDescending => _localSortDesc;

    /// <summary>列名与序号，列管理弹窗按这个顺序列。</summary>
    public IReadOnlyList<string> ColumnNames =>
        _result?.Columns.Select(static column => column.Name).ToArray() ?? [];

    /// <summary>当前屏幕上的列顺序（含隐藏列），拖动列头后按这个顺序记。</summary>
    public IReadOnlyList<string> DisplayColumnNames =>
        _grid.Columns
            .OrderBy(static column => column.DisplayIndex)
            .Select(NameOf)
            .Where(static name => name.Length > 0)
            .ToArray();

    /// <summary>按给定列名顺序重排；认不出的列留在末尾。</summary>
    public void ReorderByNames(IReadOnlyList<string> order)
    {
        var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < order.Count; i++)
        {
            rank[order[i]] = i;
        }

        var sorted = _grid.Columns
            .OrderBy(column => rank.TryGetValue(NameOf(column), out var position) ? position : int.MaxValue)
            .ThenBy(static column => column.DisplayIndex)
            .ToArray();

        for (var target = 0; target < sorted.Length; target++)
        {
            if (sorted[target].DisplayIndex != target)
            {
                sorted[target].DisplayIndex = target;
            }
        }
    }

    private string NameOf(DataGridColumn column) =>
        column.Tag is int index && _result is not null && index >= 0 && index < _result.Columns.Count
            ? _result.Columns[index].Name
            : string.Empty;

    public int HiddenColumnCount => _grid.Columns.Count(static column => !column.IsVisible);

    public void SetColumnVisible(int index, bool visible)
    {
        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is not null)
        {
            column.IsVisible = visible;
        }
    }

    public bool IsColumnVisible(int index) =>
        _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index)?.IsVisible ?? true;

    /// <summary>某列当前在屏幕上的位置；列管理里的上移/下移按它算。</summary>
    public int DisplayPosition(int index) =>
        _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index)?.DisplayIndex ?? -1;

    /// <summary>把某列挪到指定位置；固定列不在这里做，横滚保持可见交给 DataGrid 的冻结列。</summary>
    public void MoveColumn(int index, int target)
    {
        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null || _grid.Columns.Count == 0)
        {
            return;
        }

        column.DisplayIndex = Math.Clamp(target, 0, _grid.Columns.Count - 1);
    }

    public void FreezeFirstColumn(bool freeze)
    {
        // DataGrid 的冻结靠 FrozenColumnCount，首列固定时横滚不动
        _grid.FrozenColumnCount = freeze ? 1 : 0;
    }

    private void RebuildRows()
    {
        var pending = new Dictionary<int, Dictionary<int, object?>>();
        foreach (var row in _rows)
        {
            if (row.Pending.Count > 0)
            {
                pending[row.Number] = new Dictionary<int, object?>(row.Pending);
            }
        }

        var tokens = _filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _rows.Clear();
        if (_result is null)
        {
            return;
        }

        var ordered = new List<(int Number, object?[] Values)>();
        for (var i = 0; i < _result.Rows.Count; i++)
        {
            var values = _result.Rows[i];
            if (!Passes(values, tokens) || !PassesColumnFilters(values))
            {
                continue;
            }

            ordered.Add((i + 1, values));
        }

        if (_localSortIndex >= 0)
        {
            var index = _localSortIndex;
            ordered.Sort((left, right) =>
            {
                var a = index < left.Values.Length ? left.Values[index] : null;
                var b = index < right.Values.Length ? right.Values[index] : null;
                var compared = CompareValues(a, b);
                return _localSortDesc ? -compared : compared;
            });
        }

        foreach (var (number, values) in ordered)
        {
            var row = new DataRow(values, number, _result.Columns.Count);
            if (pending.TryGetValue(number, out var cells))
            {
                foreach (var pair in cells)
                {
                    row.Pending[pair.Key] = pair.Value;
                }

                foreach (var cell in row.Cells)
                {
                    cell.Refresh();
                }
            }

            _rows.Add(row);
        }
    }

    private static int CompareValues(object? left, object? right)
    {
        if (left is null)
        {
            return right is null ? 0 : 1;
        }

        if (right is null)
        {
            return -1;
        }

        return left is IComparable comparable && left.GetType() == right.GetType()
            ? comparable.CompareTo(right)
            : string.Compare(Format(left), Format(right), StringComparison.OrdinalIgnoreCase);
    }

    private static bool Passes(object?[] values, string[] tokens)
    {
        foreach (var token in tokens)
        {
            var hit = false;
            foreach (var value in values)
            {
                if (Format(value).Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    hit = true;
                    break;
                }
            }

            if (!hit)
            {
                return false;
            }
        }

        return true;
    }

    private void ShowEmpty(string text)
    {
        _empty.Text = text;
        _empty.IsVisible = true;
        _grid.IsVisible = false;
    }

    /// <summary>外壳的“撤销修改”“调试注入”都走这里：值为 null 表示写成 SQL NULL。</summary>
    public void SetCellValue(int viewRow, int column, object? value)
    {
        if (viewRow < 0 || viewRow >= _rows.Count)
        {
            return;
        }

        var row = _rows[viewRow];
        if (column < 0 || column >= row.Values.Length)
        {
            return;
        }

        row.Pending[column] = value;
        row.Cells[column].Refresh();
        EditsChanged?.Invoke();
    }

    public void ClearEdits()
    {
        foreach (var row in _rows)
        {
            if (row.Pending.Count == 0)
            {
                continue;
            }

            row.Pending.Clear();
            row.Invalid.Clear();
            foreach (var cell in row.Cells)
            {
                cell.Refresh();
            }
        }

        EditsChanged?.Invoke();
    }

    public IEnumerable<(object?[] Row, IReadOnlyDictionary<int, object?> Cells)> PendingEdits() =>
        _rows.Where(static row => row.Pending.Count > 0)
             .Select(static row => (row.Values, (IReadOnlyDictionary<int, object?>)row.Pending));

    public object? OriginalValue(object?[] row, int column) =>
        column >= 0 && column < row.Length ? row[column] : null;

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        // 行号走 DataGrid 自己的行头（gutter），跟滚动同步，不额外造一列
        if (e.Row.DataContext is DataRow row)
        {
            e.Row.Header = row.Number.ToString(CultureInfo.InvariantCulture);
        }
    }

    private void OnCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (_suppressEdit || e.EditAction != DataGridEditAction.Commit)
        {
            return;
        }

        if (e.Row.DataContext is not DataRow row || e.Column.Tag is not int column)
        {
            return;
        }

        var columns = _result?.Columns;
        var typeName = columns is not null && column < columns.Count ? columns[column].TypeName : null;
        var shape = ValueRules.Classify(typeName);
        var text = string.Empty;
        if (e.EditingElement is CellValueEditor editor)
        {
            text = editor.Text;
        }

        var problem = ValueRules.Validate(typeName, text);
        if (problem is null)
        {
            row.Invalid.Remove(column);
        }
        else
        {
            row.Invalid[column] = problem;
        }

        row.Pending[column] = shape == ValueShape.Binary ? text : Convert(text, row.Values[column]);
        row.Cells[column].Refresh();
        EditsChanged?.Invoke();
    }

    /// <summary>按原值的类型解析文本：整型列写成 “abc” 不会悄悄变成字符串。</summary>
    private static object? Convert(string text, object? original)
    {
        if (string.Equals(text, "NULL", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return original switch
        {
            null => text,
            string => text,
            bool => bool.TryParse(text, out var flag) ? flag : text,
            int => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : text,
            long => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) ? l : text,
            short => short.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) ? s : text,
            decimal => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var m) ? m : text,
            double => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : text,
            float => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : text,
            DateTime => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ? dt : text,
            DateTimeOffset => DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto) ? dto : text,
            Guid => Guid.TryParse(text, out var g) ? g : text,
            _ => text,
        };
    }

    private static Control BuildCell(int index, bool numeric)
    {
        // 数据用等宽字体是取数工具的排版约定，不算控件参数；字号、内边距吃库的默认值
        var text = new TextBlock
        {
            FontFamily = MonoFamily,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        text.Bind(TextBlock.TextProperty, new Binding("Cells[" + index + "].Text"));
        text.Bind(TextBlock.ForegroundProperty, new Binding("Cells[" + index + "].Brush"));

        // 未提交的单元格左上角一小块绿色角标，和 DataGrip 的未提交标记一致
        var marker = new Border
        {
            Width = 5,
            Height = 2,
            Background = EditBrush,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsVisible = false,
        };
        marker.Bind(IsVisibleProperty, new Binding("Cells[" + index + "].Edited"));

        return new AvaloniaGrid { Children = { text, marker } };
    }

    /// <summary>按列类型给的编辑器：布尔给三态下拉，日期给日历，其余仍是可直接键入的文本框。</summary>
    private Control BuildEditor(int index, DataKind kind) => new CellValueEditor(this, index, kind);

    /// <summary>单元格编辑器。选中项与键入值都落到 Text，提交时按列类型再校验一次形状。</summary>
    private sealed class CellValueEditor : UserControl
    {
        private readonly TextBox? _box;
        private readonly ComboBox? _combo;
        private readonly CalendarDatePicker? _calendar;
        private readonly string? _typeName;

        public CellValueEditor(ResultGridView owner, int index, DataKind kind)
        {
            _typeName = owner._result is { } result && index < result.Columns.Count
                ? result.Columns[index].TypeName
                : null;
            var shape = ValueRules.Classify(_typeName);

            if (kind == DataKind.Bool)
            {
                _combo = new ComboBox
                {
                    ItemsSource = new[] { "true", "false", "NULL" },
                };
                _combo.Bind(ComboBox.SelectedItemProperty,
                    new Binding("Cells[" + index + "].Text") { Mode = BindingMode.OneWay });
                Content = _combo;
                return;
            }

            if (shape == ValueShape.Date)
            {
                _calendar = new CalendarDatePicker();
                if (owner.SampleValue(index) is DateTime date)
                {
                    _calendar.SelectedDate = date;
                }
                Content = _calendar;
                return;
            }

            _box = new TextBox
            {
                FontFamily = MonoFamily,
                PlaceholderText = ValueRules.Example(shape),
            };
            _box.Bind(TextBox.TextProperty, new Binding("Cells[" + index + "].Text") { Mode = BindingMode.OneWay });
            _box.TextChanged += (_, _) =>
            {
                var problem = ValueRules.Validate(_typeName, _box.Text ?? string.Empty);
                _box.BorderBrush = problem is null ? Palette.Border : Palette.Error;
                ToolTip.SetTip(_box, problem ?? ValueRules.Example(shape));
            };
            Content = _box;
        }

        public string Text
        {
            get
            {
                if (_box is not null)
                {
                    return _box.Text ?? string.Empty;
                }

                if (_combo is not null)
                {
                    return _combo.SelectedItem as string ?? "NULL";
                }

                return _calendar?.SelectedDate is { } picked
                    ? picked.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : "NULL";
            }
        }
    }

    /// <summary>取这一列第一个非空值，用来判断文本能不能解析。</summary>
    private object? SampleValue(int index)
    {
        var result = _result;
        if (result is null)
        {
            return null;
        }

        foreach (var row in result.Rows)
        {
            if (index < row.Length && row[index] is { } value and not DBNull)
            {
                return value;
            }
        }

        return null;
    }

    private enum DataKind
    {
        Text,
        Numeric,
        Bool,
        Temporal,
    }

    /// <summary>列类型决定编辑器与解析口径，优先看 provider 给的类型名。</summary>
    private static DataKind KindOf(QueryResult result, int index)
    {
        var type = result.Columns[index].TypeName;
        if (type.Contains("bool", StringComparison.OrdinalIgnoreCase))
        {
            return DataKind.Bool;
        }

        if (type.Contains("timestamp", StringComparison.OrdinalIgnoreCase)
            || type.Contains("date", StringComparison.OrdinalIgnoreCase)
            || type.Contains("time", StringComparison.OrdinalIgnoreCase))
        {
            return DataKind.Temporal;
        }

        if (type.Contains("int", StringComparison.OrdinalIgnoreCase)
            || type.Contains("numeric", StringComparison.OrdinalIgnoreCase)
            || type.Contains("decimal", StringComparison.OrdinalIgnoreCase)
            || type.Contains("double", StringComparison.OrdinalIgnoreCase)
            || type.Contains("real", StringComparison.OrdinalIgnoreCase)
            || type.Contains("serial", StringComparison.OrdinalIgnoreCase)
            || type.Contains("money", StringComparison.OrdinalIgnoreCase))
        {
            return DataKind.Numeric;
        }

        return IsNumericColumn(result, index) ? DataKind.Numeric : DataKind.Text;
    }

    private static bool IsNumericColumn(QueryResult result, int index)
    {
        var sample = Math.Min(result.Rows.Count, 20);
        var seen = 0;
        for (var row = 0; row < sample; row++)
        {
            var values = result.Rows[row];
            if (index >= values.Length)
            {
                continue;
            }

            var value = values[index];
            if (value is null or DBNull)
            {
                continue;
            }

            seen++;
            if (value is not (sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal))
            {
                return false;
            }
        }

        return seen > 0;
    }

    private static string Format(object? value) => value switch
    {
        null => "NULL",
        bool flag => flag ? "true" : "false",
        DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset offset => (DisplayTimeZone is null ? offset : TimeZoneInfo.ConvertTime(offset, DisplayTimeZone))
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        byte[] bytes => "0x" + System.Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 8)) + (bytes.Length > 8 ? "…" : string.Empty),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    /// <summary>一行结果。原始值不动，改动单独记在 Pending 里，提交时按列名生成 UPDATE。</summary>
    private sealed class DataRow
    {
        public DataRow(object?[] values, int number, int columns)
        {
            Values = values;
            Number = number;
            Cells = new Cell[columns];
            for (var i = 0; i < columns; i++)
            {
                Cells[i] = new Cell(this, i);
            }
        }

        public object?[] Values { get; }

        public int Number { get; }

        public Cell[] Cells { get; }

        public Dictionary<int, object?> Pending { get; } = new();

        public Dictionary<int, string> Invalid { get; } = new();

        public object? Current(int index) =>
            Pending.TryGetValue(index, out var value) ? value : index < Values.Length ? Values[index] : null;
    }

    /// <summary>一个单元格的显示状态。只有它变化才刷新，整表不重画。</summary>
    private sealed class Cell : INotifyPropertyChanged, IComparable
    {
        private readonly DataRow _row;
        private readonly int _index;

        public Cell(DataRow row, int index)
        {
            _row = row;
            _index = index;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Text => Format(_row.Current(_index));

        public IBrush Brush => _row.Pending.ContainsKey(_index)
            ? EditBrush
            : _row.Current(_index) is null or DBNull ? Palette.Muted : Palette.Code;

        public bool Edited => _row.Pending.ContainsKey(_index);

        public void Refresh()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Brush)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Edited)));
        }

        public int CompareTo(object? obj)
        {
            if (obj is not Cell other)
            {
                return 0;
            }

            var left = _row.Current(_index);
            var right = other._row.Current(other._index);
            if (left is null || right is null)
            {
                return left is null ? (right is null ? 0 : 1) : -1;
            }

            if (left is IComparable comparable && left.GetType() == right.GetType())
            {
                return comparable.CompareTo(right);
            }

            return string.CompareOrdinal(Format(left), Format(right));
        }
    }
}







