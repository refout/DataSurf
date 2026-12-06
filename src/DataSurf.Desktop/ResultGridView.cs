using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Values;

namespace DataSurf.Desktop;

/// <summary>追加一批服务器结果的结论：是否成功、失败原因、是否已到末页。</summary>
public sealed record AppendResult(bool Ok, string? Reason, bool Ended);

/// <summary>
/// 单元格“置为列默认值”的占位标记。只参与 DML 预览，预览语句里写成 <c>col = DEFAULT</c>，
/// 不落到普通参数值上；与 SQL NULL 区分开。
/// </summary>
public sealed class DefaultCellValue
{
    /// <summary>全局唯一实例。</summary>
    public static readonly DefaultCellValue Instance = new();

    private DefaultCellValue()
    {
    }

    /// <summary>单元格里显示成 DEFAULT。</summary>
    public override string ToString() => "DEFAULT";
}

/// <summary>
/// 结果网格。数据、列宽、排序、虚拟化、键盘导航和复制都交给
/// Avalonia.Controls.DataGrid（FluentAvalonia 依赖里带的就是这个版本），
/// 这里只做三件事：按结果集生成列、把单元格渲染成 DataGrip 那套密度、记账待提交的修改。
/// </summary>
internal sealed partial class ResultGridView : UserControl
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

    private readonly TextBlock _aggregateText = new()
    {
        FontFamily = MonoFamily,
        FontSize = 11,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(10, 0),
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private readonly Border _aggregateBar;

    private readonly TextBlock _aggregateLabel = new()
    {
        Text = "聚合",
        FontSize = 11,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(10, 0, 0, 0),
    };

    /// <summary>聚合条是否对全部列逐行统计；DataGrip 的 Enable/Disable All Aggregators 对应这个开关。</summary>
    private bool _aggregateAllColumns;

    /// <summary>当前结果打开的图表窗；同一结果只挂一个，关掉后置空。</summary>
    private GridChartWindow? _chartWindow;

    private QueryResult? _result;
    private bool _suppressEdit;
    private string _filter = string.Empty;
    private bool _filtersEnabled = true;
    private readonly Stack<Dictionary<DataRow, Dictionary<int, object?>>> _undoStack = new();
    private readonly Stack<Dictionary<DataRow, Dictionary<int, object?>>> _redoStack = new();
    private readonly Dictionary<int, double> _defaultWidths = new();
    private readonly Dictionary<int, string> _aliases = new();

    /// <summary>筛选行（表头漏斗与条件输入入口）是否可见；纯 UI 状态，不影响已存的筛选值。</summary>
    private bool _filterRowVisible = true;

    /// <summary>按列录入的本地条件（包含、忽略大小写），键为结果列下标。</summary>
    private readonly Dictionary<int, string> _columnConditions = new();

    /// <summary>服务端分批取数状态。</summary>
    private bool _pagingCanPage;
    private bool _pagingEnded;
    private MenuItem? _fetchNextItem;

    /// <summary>DataGrip 工具条上的“过滤行”开关：关掉后保留勾选值但不筛行。</summary>
    public bool FiltersEnabled
    {
        get => _filtersEnabled;
        set
        {
            if (_filtersEnabled == value)
            {
                return;
            }

            _filtersEnabled = value;
            RebuildRows();
            foreach (var hook in _filterHooks)
            {
                hook();
            }

            FilterChanged?.Invoke();
        }
    }

    /// <summary>筛选行（表头漏斗与条件入口）是否可见；隐藏只收起入口，不清除已存筛选。</summary>
    public bool FilterRowVisible
    {
        get => _filterRowVisible;
        set
        {
            if (_filterRowVisible == value)
            {
                return;
            }

            _filterRowVisible = value;
            foreach (var button in _headerFilters)
            {
                button.IsVisible = value;
            }

            FilterChanged?.Invoke();
        }
    }

    /// <summary>当前列顺序是否与查询返回的原始顺序一致；供“恢复列原始顺序”与自检断言。</summary>
    public bool OrderIsOriginal
    {
        get
        {
            var original = ColumnNames;
            var display = DisplayColumnNames;
            if (original.Count != display.Count)
            {
                return false;
            }

            for (var i = 0; i < original.Count; i++)
            {
                if (!original[i].Equals(display[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>当前固定（冻结）的列数；0 表示没有固定列。</summary>
    public int PinnedColumnCount => _grid.FrozenColumnCount;

    private DataKind[] _kinds = Array.Empty<DataKind>();

    public ResultGridView()
    {
        // 只保留功能属性：行号走行头，编辑开关由外壳控制。
        // 行高、表头高、行线、底色、字号这些都吃 FluentAvalonia 的默认值。
        _grid.AutoGenerateColumns = false;
        _grid.HeadersVisibility = DataGridHeadersVisibility.All;
        _grid.SelectionMode = DataGridSelectionMode.Extended;
        _grid.IsReadOnly = true;
        _grid.RowHeight = RowHeight;
        _grid.ColumnHeaderHeight = 32;
        _grid.RowHeaderWidth = 34;
        _grid.GridLinesVisibility = DataGridGridLinesVisibility.All;
        _grid.HorizontalGridLinesBrush = Palette.Border;
        _grid.VerticalGridLinesBrush = Palette.Border;
        _grid.FontSize = CellFontSize;
        _grid.ItemsSource = _rows;
        _grid.CellEditEnding += OnCellEditEnding;
        _grid.LoadingRow += OnLoadingRow;
        _grid.ContextMenu = BuildContextMenu();
        _grid.CanUserReorderColumns = true;
        // 排序由列头自己回库发 ORDER BY，DataGrid 内置排序只会在本页重排，会和服务器结果打架。
        // 关掉后列头里的筛选按钮也不会再被表头的排序手势截走。
        _grid.CanUserSortColumns = false;
        _grid.ColumnReordered += (_, _) => ColumnOrderChanged?.Invoke(DisplayColumnNames);
        _grid.AddHandler(InputElement.DoubleTappedEvent, OnGridDoubleTapped, RoutingStrategies.Bubble);
        _grid.AddHandler(InputElement.PointerPressedEvent, OnGridPointerPressed, RoutingStrategies.Tunnel);
        _grid.AddHandler(InputElement.KeyDownEvent, OnGridKeyDown, RoutingStrategies.Tunnel);
        // 表头模板默认把内容靠左量，DockPanel 拿不到整列宽度，漏斗就贴不到右边。
        _grid.Styles.Add(new Style(x => x.OfType<DataGridColumnHeader>())
        {
            Setters =
            {
                new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
                new Setter(ContentControl.PaddingProperty, new Thickness(8, 0)),
                new Setter(DataGridColumnHeader.FontSizeProperty, 13.0),
                new Setter(DataGridColumnHeader.BackgroundProperty, Palette.SurfaceAlt),
            },
        });

        _grid.SelectionChanged += (_, _) => UpdateAggregation();

        _aggregateBar = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            MinHeight = 26,
            IsVisible = false,
            Child = new DockPanel
            {
                LastChildFill = true,
                Children =
                {
                    _aggregateLabel,
                    _aggregateText,
                },
            },
        };
        DockPanel.SetDock(((DockPanel)_aggregateBar.Child!).Children[0], Dock.Left);

        var content = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_aggregateBar, Dock.Bottom);
        content.Children.Add(_aggregateBar);
        content.Children.Add(new AvaloniaGrid { Children = { _grid, _empty } });
        Content = content;
    }

    /// <summary>DataGrip 结果区底部的聚合条：按当前列统计行数、去重值、求和与极值。</summary>
    public bool AggregationVisible
    {
        get => _aggregateBar.IsVisible;
        set
        {
            _aggregateBar.IsVisible = value;
            UpdateAggregation();
        }
    }

    /// <summary>聚合条是否已经切到“全部列”模式；自检与菜单状态都读它。</summary>
    public bool AggregateAllEnabled => _aggregateAllColumns;

    /// <summary>聚合条当前文本；自检拿它断言多列统计确实写了进去。</summary>
    public string AggregationSummary => _aggregateText.Text ?? string.Empty;

    /// <summary>Console.TableResult.EnableAllAggregators：聚合条展开，并对每个可见列出一行统计。</summary>
    public void EnableAllAggregators()
    {
        _aggregateAllColumns = true;
        _aggregateBar.IsVisible = true;
        _aggregateText.VerticalAlignment = VerticalAlignment.Top;
        _aggregateText.Margin = new Thickness(10, 4, 10, 4);
        _aggregateLabel.VerticalAlignment = VerticalAlignment.Top;
        _aggregateLabel.Margin = new Thickness(10, 4, 0, 0);
        UpdateAggregation();
        StatusRequested?.Invoke("已为全部列开启聚合");
    }

    /// <summary>Console.TableResult.DisableAllAggregators：退回只统计当前列，聚合条本身不收起。</summary>
    public void DisableAllAggregators()
    {
        _aggregateAllColumns = false;
        _aggregateText.VerticalAlignment = VerticalAlignment.Center;
        _aggregateText.Margin = new Thickness(10, 0);
        _aggregateLabel.VerticalAlignment = VerticalAlignment.Center;
        _aggregateLabel.Margin = new Thickness(10, 0, 0, 0);
        UpdateAggregation();
        StatusRequested?.Invoke("已关闭全部列聚合");
    }

    /// <summary>Console.TableResult.CloseChart：关掉挂在当前结果上的图表窗。</summary>
    public bool CloseChart()
    {
        var window = _chartWindow;
        if (window is null)
        {
            StatusRequested?.Invoke("当前没有打开的图表");
            return false;
        }

        _chartWindow = null;
        window.Close();
        StatusRequested?.Invoke("已关闭图表");
        return true;
    }

    /// <summary>图表窗自己关掉时清掉引用，避免下次 CloseChart 去关一个已经销毁的窗。</summary>
    internal void OnChartClosed(GridChartWindow window)
    {
        if (ReferenceEquals(_chartWindow, window))
        {
            _chartWindow = null;
        }
    }

    internal void AttachChart(GridChartWindow window) => _chartWindow = window;

    internal bool HasChart => _chartWindow is not null;

    private void UpdateAggregation()
    {
        if (!_aggregateBar.IsVisible)
        {
            return;
        }

        var result = _result;
        if (result is null || _rows.Count == 0)
        {
            _aggregateText.Text = "没有可统计的行";
            return;
        }

        var selected = _grid.SelectedItems?.OfType<DataRow>().ToList() ?? new List<DataRow>();
        var rows = selected.Count > 0 ? selected : _rows.ToList();

        if (_aggregateAllColumns)
        {
            var header = selected.Count > 0
                ? "全部列  ·  选中 " + rows.Count + " / " + _rows.Count + " 行"
                : "全部列  ·  行 " + rows.Count;
            var lines = new List<string> { header };
            const int maxLines = 8;
            for (var i = 0; i < result.Columns.Count && i < maxLines; i++)
            {
                lines.Add(ColumnSummary(result, rows, i));
            }

            if (result.Columns.Count > maxLines)
            {
                lines.Add("还有 " + (result.Columns.Count - maxLines) + " 列未展开");
            }

            _aggregateText.Text = string.Join("\n", lines);
            return;
        }

        var column = _grid.CurrentColumn?.Tag is int index && index < result.Columns.Count ? index : -1;
        var counts = new List<string>
        {
            selected.Count > 0 ? "选中 " + rows.Count + " / " + _rows.Count + " 行" : "行 " + rows.Count,
        };

        if (column < 0)
        {
            counts.Add("选择一列查看统计");
            _aggregateText.Text = string.Join("  ·  ", counts);
            return;
        }

        counts.Add(ColumnSummary(result, rows, column));
        _aggregateText.Text = string.Join("  ·  ", counts);
    }

    /// <summary>单列统计：非空、去重，数值列再加求和、平均、极值。列名带在返回串里。</summary>
    private string ColumnSummary(QueryResult result, IReadOnlyList<DataRow> rows, int column)
    {
        var values = rows.Select(row => row.Current(column)).ToList();
        var present = values.Where(static value => value is not null and not DBNull).ToList();
        var counts = new List<string>
        {
            "非空 " + present.Count,
            "去重 " + present.Select(Format).Distinct(StringComparer.Ordinal).Count(),
        };

        if (IsNumericColumn(result, column) && present.Count > 0)
        {
            var numbers = new List<decimal>();
            foreach (var value in present)
            {
                if (decimal.TryParse(Format(value), NumberStyles.Any, CultureInfo.InvariantCulture, out var number))
                {
                    numbers.Add(number);
                }
            }

            if (numbers.Count > 0)
            {
                counts.Add("求和 " + FormatNumber(numbers.Sum()));
                counts.Add("平均 " + FormatNumber(numbers.Sum() / numbers.Count));
                counts.Add("最小 " + FormatNumber(numbers.Min()));
                counts.Add("最大 " + FormatNumber(numbers.Max()));
            }
        }

        return result.Columns[column].Name + "  ·  " + string.Join("  ·  ", counts);
    }

    private static string FormatNumber(decimal value) =>
        value.ToString("0.############", CultureInfo.InvariantCulture);

    /// <summary>修改单元格后重算聚合。</summary>
    public void RefreshAggregation() => UpdateAggregation();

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

    /// <summary>当前单元格按显示规则转文本；二进制转十六进制，超长截断。</summary>
    public bool TryGetCurrentCellText(out string column, out string text)
    {
        if (!TryGetCurrentCell(out column, out var value))
        {
            text = string.Empty;
            return false;
        }

        text = value switch
        {
            null => "NULL",
            byte[] bytes => System.Convert.ToHexString(bytes),
            _ => System.Convert.ToString(value) ?? string.Empty,
        };
        if (text.Length > 100_000)
        {
            text = text[..100_000] + Environment.NewLine + "-- 已截断，仅显示前 100000 字符";
        }

        return true;
    }

    /// <summary>复制为语句：模式 + 选中行 + 选中列名。</summary>
    public event Action<string, IReadOnlyList<int>, IReadOnlyList<string>>? CopySqlRequested;

    /// <summary>右键能选“复制为”；没有主键时 UPDATE 灰着并给出原因。</summary>
    public bool UpdateCopyEnabled { get; set; } = true;

    public string UpdateCopyHint { get; set; } = "需要主键才能生成 UPDATE";

    /// <summary>只读时双击单元格：把列号报给外壳，用外键跳转。</summary>
    public event Action<int>? CellActivated;

    /// <summary>右键「复制行」：把当前行交给外壳预填插入对话框。</summary>
    public event Action? DuplicateRowRequested;

    public event Action? TransposeRequested;

    public event Action<string, string>? EditInEditorRequested;

    public event Action<string, string>? CompareCellRequested;

    public event Action<int, string>? RenameColumnRequested;

    /// <summary>表数据页专用：查哪些子表引用了当前行。</summary>
    public event Action? ReferencingRowsRequested;

    /// <summary>选中某一行（按可见顺序）。</summary>
    public void SelectRow(int index)
    {
        if (index >= 0 && index < _rows.Count)
        {
            _grid.SelectedIndex = index;
        }
    }

    /// <summary>切回某个结果集时恢复选中行。</summary>
    public void RestoreRow(int index) => SelectRow(index);

    /// <summary>在当前结果里按单元格文本查找，命中即选中；从当前单元格之后开始，找不到返回 false。</summary>
    public bool FindNext(string needle, bool forward)
    {
        if (string.IsNullOrWhiteSpace(needle) || _result is null || _rows.Count == 0 || _result.Columns.Count == 0)
        {
            return false;
        }

        var columns = _result.Columns.Count;
        var total = _rows.Count * columns;
        var row = Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1);
        var column = Math.Clamp(CurrentOutputColumn, 0, columns - 1);
        var origin = row * columns + column;
        for (var step = 1; step <= total; step++)
        {
            var position = forward ? (origin + step) % total : ((origin - step) % total + total) % total;
            var candidateRow = position / columns;
            var candidateColumn = position % columns;
            var text = Format(_rows[candidateRow].Current(candidateColumn));
            if (text.Contains(needle.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                SelectCell(candidateRow, candidateColumn);
                return true;
            }
        }

        return false;
    }

    /// <summary>当前行的列名与显示值，供记录视图纵向展示。</summary>
    public IReadOnlyList<(string Column, string Value)> CurrentRowValues()
    {
        if (_result is null || _rows.Count == 0)
        {
            return Array.Empty<(string, string)>();
        }

        var row = _rows[Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1)];
        var values = new List<(string, string)>(_result.Columns.Count);
        for (var index = 0; index < _result.Columns.Count; index++)
        {
            values.Add((_result.Columns[index].Name, Format(row.Current(index))));
        }

        return values;
    }

    /// <summary>列名与声明类型，一行一列，供复制到文档或建表脚本。</summary>
    public string ColumnNamesAndTypesText()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join(
            Environment.NewLine,
            _result.Columns.Select(static column => column.Name + "\t" + column.TypeName));
    }

    /// <summary>Ctrl+G：按可见行号定位。返回是否命中。</summary>
    public bool GoToRow(int number)
    {
        if (number < 1 || number > _rows.Count)
        {
            return false;
        }

        _grid.SelectedIndex = number - 1;
        _grid.ScrollIntoView(_rows[number - 1], null);
        return true;
    }

    public event Action? GoToRowRequested;

    /// <summary>自检：把当前单元格定到某行某列，聚合条据此取列。</summary>
    public void SelectCell(int row, int column)
    {
        if (row >= 0 && row < _rows.Count && column >= 0 && column < _grid.Columns.Count)
        {
            _grid.SelectedIndex = row;
            _grid.CurrentColumn = _grid.Columns[column];
            UpdateAggregation();
        }
    }

    /// <summary>自检：选中全部行并定位某列，聚合条按整页统计。</summary>
    public void SelectAllInColumn(int column)
    {
        if (column >= 0 && column < _grid.Columns.Count && _rows.Count > 0)
        {
            _grid.SelectedIndex = 0;
            try
            {
                _grid.CurrentColumn = _grid.Columns[column];
            }
            catch (InvalidOperationException)
            {
                // 行还没装载时没有 current row，聚合按已选行计算即可
            }

            UpdateAggregation();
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

    /// <summary>右键落在哪个单元格，就把它设为当前单元格，避免复制/排序作用到上一次选中列。</summary>
    private void OnGridPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_grid).Properties.IsRightButtonPressed || e.Source is not Visual source)
        {
            return;
        }

        if (source.FindAncestorOfType<DataGridRow>(includeSelf: true) is { } row)
        {
            _grid.SelectedIndex = row.Index;
        }

        var x = e.GetPosition(_grid).X - _grid.RowHeaderWidth +
            (_grid.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()?.Offset.X ?? 0);
        if (ColumnAt(x) is { } column)
        {
            _grid.CurrentColumn = column;
        }
    }

    /// <summary>按内容坐标 x 找列；右键与自检共用，避免两套命中口径。</summary>
    private DataGridColumn? ColumnAt(double x)
    {
        var left = 0d;
        foreach (var column in _grid.Columns.OrderBy(static item => item.DisplayIndex))
        {
            if (!column.IsVisible || column.ActualWidth <= 0)
            {
                continue;
            }

            if (x >= left && x < left + column.ActualWidth)
            {
                return column;
            }

            left += column.ActualWidth;
        }

        return null;
    }

    internal string DebugHitTestColumns()
    {
        var visible = _grid.Columns.Where(static column => column.IsVisible && column.ActualWidth > 0)
            .OrderBy(static column => column.DisplayIndex)
            .ToArray();
        if (visible.Length < 2)
        {
            return "not-enough-columns";
        }

        var first = ColumnAt(1);
        var second = ColumnAt(visible[0].ActualWidth + 1);
        return (first?.Tag as int? ?? -1) + ":" + (second?.Tag as int? ?? -1);
    }

    internal string DebugExtendedFormats()
    {
        if (_grid.ItemsSource is { } source && source.Cast<object>().Any())
        {
            _grid.SelectedIndex = 0;
        }

        var formats = ExtendedFormats();
        var filled = 0;
        string? sample = null;
        var empty = new List<string>();
        foreach (var (title, format) in formats)
        {
            var text = format();
            if (text.Length > 0)
            {
                filled++;
            }
            else
            {
                empty.Add(title);
            }

            sample ??= title + "=" + (text.Length > 40 ? text[..40].ReplaceLineEndings("|") : text.ReplaceLineEndings("|"));
        }

        var duplicates = formats.GroupBy(static format => format.Title).Count(group => group.Count() > 1);
        return "FILLED=" + filled + "/" + formats.Count + " EMPTY=" + string.Join(",", empty) +
               " DUP=" + duplicates + " SAMPLE=" + sample;
    }

    internal string DebugGridColumnOps()
    {
        DebugSelectFirstCell();
        FreezeThroughCurrent();
        var frozen = _grid.FrozenColumnCount;
        UnfreezeColumns();
        MoveCurrentColumn(1);
        var moved = string.Join(",", DisplayColumnNames);
        MoveCurrentColumn(-1);
        var restored = string.Join(",", DisplayColumnNames);
        SortLocal(0, descending: true);
        var sorted = DebugFirstRow();
        ClearLocalSort();
        var cleared = DebugFirstRow();
        DebugSelectFirstCell();
        var firstRow = CurrentRowNumber;
        GoToEdgeRow(last: true);
        var lastRow = CurrentRowNumber;
        GoToEdgeRow(last: false);
        var coordinate = CurrentCellCoordinate();
        var definition = CurrentColumnDefinition();
        FilterCurrentValue(exclude: false);
        var keep = VisibleRowCount;
        ClearAllFilters();
        DebugSelectFirstCell();
        FilterCurrentValue(exclude: true);
        var exclude = VisibleRowCount;
        ClearAllFilters();
        var all = VisibleRowCount;
        DebugSelectFirstCell();
        SelectCurrentColumn();
        var selected = SelectedRowIndexes.Count;
        return "FROZEN=" + frozen + " MOVED=" + moved + " RESTORED=" + restored +
               " SORTED=" + sorted + " CLEARED=" + cleared +
               " FIRST=" + firstRow + " LAST=" + lastRow + " COORD=" + coordinate + " DEF=" + definition +
               " KEEP=" + keep + " EXCLUDE=" + exclude + " ALL=" + all + " SELECTED=" + selected;
    }

    internal string DebugEditableOps()
    {
        DebugSelectFirstCell();
        if (!Editable)
        {
            return "READONLY";
        }

        var before = EditCount;
        SetCurrentCellValue(null, "debug-null");
        var afterSet = EditCount;
        RevertCurrentRow();
        var afterRevert = EditCount;
        return "BEFORE=" + before + " SET=" + afterSet + " REVERT=" + afterRevert;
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

    private void OnGridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.D && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            DuplicateRowRequested?.Invoke();
        }
        else if (e.Key == Key.G && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            GoToRowRequested?.Invoke();
        }
    }

    private ContextMenu BuildContextMenu()    {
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
        var delete = new MenuItem
        {
            Header = "DELETE（按主键）",
            IsEnabled = UpdateCopyEnabled,
        };
        if (!UpdateCopyEnabled)
        {
            ToolTip.SetTip(delete, UpdateCopyHint);
        }

        delete.Click += (_, _) => CopySqlRequested?.Invoke("delete", SelectedRowIndexes, Array.Empty<string>());
        copy.Items.Add(delete);
        menu.Items.Add(copy);

        _fetchNextItem = new MenuItem { Header = "取下一批（服务端）", IsEnabled = false };
        _fetchNextItem.Click += (_, _) => FetchNextRequested?.Invoke();
        menu.Items.Add(_fetchNextItem);

        var copyValue = new MenuItem { Header = "复制值" };
        var copyCell = new MenuItem { Header = "单元格" };
        copyCell.Click += async (_, _) => await CopyCellAsync();
        copyValue.Items.Add(copyCell);
        var copyRow = new MenuItem { Header = "整行（制表符）" };
        copyRow.Click += async (_, _) => await CopyRowAsync();
        copyValue.Items.Add(copyRow);
        var copyColumn = new MenuItem { Header = "当前列全部值" };
        copyColumn.Click += async (_, _) => await CopyColumnAsync();
        copyValue.Items.Add(copyColumn);
        var copyNames = new MenuItem { Header = "列名（制表符）" };
        copyNames.Click += async (_, _) => await CopyTextAsync(string.Join("\t", ColumnNames));
        copyValue.Items.Add(copyNames);
        var copyMarkdown = new MenuItem { Header = "Markdown 表格" };
        copyMarkdown.Click += async (_, _) => await CopyTextAsync(MarkdownTable());
        copyValue.Items.Add(copyMarkdown);
        var copyTsv = new MenuItem { Header = "文本（含表头，制表符）" };
        copyTsv.Click += async (_, _) => await CopyTextAsync(TsvWithHeader());
        copyValue.Items.Add(copyTsv);
        var copyCsv = new MenuItem { Header = "CSV（含表头）" };
        copyCsv.Click += async (_, _) => await CopyTextAsync(CsvText());
        copyValue.Items.Add(copyCsv);
        var copyHtml = new MenuItem { Header = "HTML 表格" };
        copyHtml.Click += async (_, _) => await CopyTextAsync(HtmlTable());
        copyValue.Items.Add(copyHtml);
        var copyJson = new MenuItem { Header = "JSON 数组" };
        copyJson.Click += async (_, _) => await CopyTextAsync(JsonArray());
        copyValue.Items.Add(copyJson);
        var copyJsonRow = new MenuItem { Header = "当前行 JSON" };
        copyJsonRow.Click += async (_, _) => await CopyTextAsync(JsonFirstRow());
        copyValue.Items.Add(copyJsonRow);
        var copyInList = new MenuItem { Header = "当前列 IN 列表" };
        copyInList.Click += async (_, _) => await CopyTextAsync(CurrentColumnInList());
        copyValue.Items.Add(copyInList);
        var copyColumnList = new MenuItem { Header = "列名（逗号分隔）" };
        copyColumnList.Click += async (_, _) => await CopyTextAsync(string.Join(", ", ColumnNames));
        copyValue.Items.Add(copyColumnList);
        var copyValues = new MenuItem { Header = "SQL VALUES 列表" };
        copyValues.Click += async (_, _) => await CopyTextAsync(ValuesList());
        copyValue.Items.Add(copyValues);
        var copyCoordinate = new MenuItem { Header = "单元格坐标（列[行]）" };
        copyCoordinate.Click += async (_, _) => await CopyTextAsync(CurrentCellCoordinate());
        copyValue.Items.Add(copyCoordinate);
        var copyType = new MenuItem { Header = "当前列定义（名 类型）" };
        copyType.Click += async (_, _) => await CopyTextAsync(CurrentColumnDefinition());
        copyValue.Items.Add(copyType);
        menu.Items.Add(copyValue);

        var extended = new MenuItem { Header = "复制为扩展格式" };
        foreach (var (title, format) in ExtendedFormats())
        {
            var captured = format;
            var item = new MenuItem { Header = title };
            item.Click += async (_, _) => await CopyTextAsync(captured());
            extended.Items.Add(item);
        }

        menu.Items.Add(extended);

        var copySort = new MenuItem { Header = "按当前列排序" };
        var ascending = new MenuItem { Header = "升序" };
        ascending.Click += (_, _) => SortCurrentColumn(descending: false);
        copySort.Items.Add(ascending);
        var descending = new MenuItem { Header = "降序" };
        descending.Click += (_, _) => SortCurrentColumn(descending: true);
        copySort.Items.Add(descending);
        menu.Items.Add(copySort);
        var filter = new MenuItem { Header = "筛选" };
        var keepValue = new MenuItem { Header = "只保留当前值" };
        keepValue.Click += (_, _) => FilterCurrentValue(exclude: false);
        filter.Items.Add(keepValue);
        var dropValue = new MenuItem { Header = "排除当前值" };
        dropValue.Click += (_, _) => FilterCurrentValue(exclude: true);
        filter.Items.Add(dropValue);
        var conditionItem = new MenuItem { Header = "按列条件筛选…" };
        conditionItem.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0)
            {
                ColumnConditionRequested?.Invoke(index);
            }
        };
        filter.Items.Add(conditionItem);
        var toggleFilterRow = new MenuItem
        {
            Header = FilterRowVisible ? "隐藏筛选行" : "显示筛选行",
        };
        toggleFilterRow.Click += (_, _) => FilterRowVisible = !FilterRowVisible;
        filter.Items.Add(toggleFilterRow);
        filter.Items.Add(new Separator());
        var clearColumn = new MenuItem { Header = "清除当前列筛选" };
        clearColumn.Click += (_, _) => ClearCurrentColumnFilter();
        filter.Items.Add(clearColumn);
        var clearAll = new MenuItem { Header = "清除全部筛选" };
        clearAll.Click += (_, _) => ClearAllFilters();
        filter.Items.Add(clearAll);
        menu.Items.Add(filter);
        var navigate = new MenuItem { Header = "导航" };
        var firstRow = new MenuItem { Header = "转到首行" };
        firstRow.Click += (_, _) => GoToEdgeRow(last: false);
        navigate.Items.Add(firstRow);
        var lastRow = new MenuItem { Header = "转到末行" };
        lastRow.Click += (_, _) => GoToEdgeRow(last: true);
        navigate.Items.Add(lastRow);
        var selectColumn = new MenuItem { Header = "选中当前列所有行" };
        selectColumn.Click += (_, _) => SelectCurrentColumn();
        navigate.Items.Add(selectColumn);
        menu.Items.Add(navigate);
        var inspect = new MenuItem { Header = "查看大对象…" };
        inspect.Click += (_, _) =>
        {
            if (TryGetCurrentCell(out var column, out var value))
            {
                InspectRequested?.Invoke(column, value);
            }
        };
        menu.Items.Add(inspect);
        var showInEditor = new MenuItem { Header = "在编辑器中打开" };
        showInEditor.Click += (_, _) =>
        {
            if (TryGetCurrentCellText(out var column, out var text))
            {
                EditInEditorRequested?.Invoke(column, text);
            }
        };
        menu.Items.Add(showInEditor);

        var compareCell = new MenuItem { Header = "比较单元格…" };
        compareCell.Click += (_, _) =>
        {
            if (TryGetCurrentCellText(out var column, out var text))
            {
                CompareCellRequested?.Invoke(column, text);
            }
        };
        menu.Items.Add(compareCell);
        var editValue = new MenuItem { Header = "编辑值", IsEnabled = Editable };
        var setNull = new MenuItem { Header = "设为 NULL" };
        setNull.Click += (_, _) => SetCurrentCellValue(null, "已设为 NULL，待提交");
        editValue.Items.Add(setNull);
        var setEmpty = new MenuItem { Header = "设为空字符串" };
        setEmpty.Click += (_, _) => SetCurrentCellValue(string.Empty, "已设为空字符串，待提交");
        editValue.Items.Add(setEmpty);
        editValue.Items.Add(new Separator());
        var revertRow = new MenuItem { Header = "撤销当前行改动" };
        revertRow.Click += (_, _) => RevertCurrentRow();
        editValue.Items.Add(revertRow);
        var revertAll = new MenuItem { Header = "撤销所有单元格改动" };
        revertAll.Click += (_, _) => RevertAllEdits();
        editValue.Items.Add(revertAll);
        var insertUuid = new MenuItem { Header = "插入随机 UUID", IsEnabled = Editable };
        insertUuid.Click += (_, _) => InsertRandomUuid();
        editValue.Items.Add(insertUuid);
        menu.Items.Add(editValue);
        var duplicate = new MenuItem { Header = "复制行…" };
        duplicate.Click += (_, _) => DuplicateRowRequested?.Invoke();
        menu.Items.Add(duplicate);
        var referencing = new MenuItem { Header = "查找引用当前行的表…" };
        referencing.Click += (_, _) => ReferencingRowsRequested?.Invoke();
        menu.Items.Add(referencing);

        menu.Items.Add(new Separator());
        var renameCurrent = new MenuItem { Header = "重命名列…" };
        renameCurrent.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0)
            {
                RenameColumnRequested?.Invoke(index, DisplayColumnNameAt(index));
            }
        };
        menu.Items.Add(renameCurrent);
        var hideCurrent = new MenuItem { Header = "隐藏当前列" };
        hideCurrent.Click += (_, _) => HideCurrentColumn();
        menu.Items.Add(hideCurrent);
        var hideOthers = new MenuItem { Header = "隐藏其他列" };
        hideOthers.Click += (_, _) => HideOtherColumns();
        menu.Items.Add(hideOthers);
        var filterByCell = new MenuItem { Header = "只显示当前单元格值" };
        filterByCell.Click += (_, _) => FilterByCurrentCell();
        menu.Items.Add(filterByCell);
        var clearColumnFilter = new MenuItem { Header = "清除当前列筛选" };
        clearColumnFilter.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0 && HasValueFilter(index))
            {
                SetValueFilter(index, null);
                StatusRequested?.Invoke("已清除 " + ColumnNameAt(index) + " 的筛选");
            }
        };
        menu.Items.Add(clearColumnFilter);
        var groupSummary = new MenuItem { Header = "按当前列分组统计…" };
        groupSummary.Click += (_, _) => _ = ShowGroupSummaryAsync();
        menu.Items.Add(groupSummary);
        var autoFit = new MenuItem { Header = "自动列宽" };
        autoFit.Click += (_, _) => AutoFitColumns();
        menu.Items.Add(autoFit);
        var resetWidths = new MenuItem { Header = "恢复默认列宽" };
        resetWidths.Click += (_, _) => ResetColumnWidths();
        menu.Items.Add(resetWidths);
        var freeze = new MenuItem { Header = "冻结到当前列" };
        freeze.Click += (_, _) => FreezeThroughCurrent();
        menu.Items.Add(freeze);
        var unfreeze = new MenuItem { Header = "取消冻结" };
        unfreeze.Click += (_, _) => UnfreezeColumns();
        menu.Items.Add(unfreeze);
        var moveLeft = new MenuItem { Header = "当前列左移" };
        moveLeft.Click += (_, _) => MoveCurrentColumn(-1);
        menu.Items.Add(moveLeft);
        var moveRight = new MenuItem { Header = "当前列右移" };
        moveRight.Click += (_, _) => MoveCurrentColumn(1);
        menu.Items.Add(moveRight);
        var restoreOrder = new MenuItem { Header = "恢复列原始顺序" };
        restoreOrder.Click += (_, _) => RestoreOriginalOrder();
        menu.Items.Add(restoreOrder);
        var unpinSelected = new MenuItem { Header = "取消当前列固定" };
        unpinSelected.Click += (_, _) => UnpinSelectedColumn();
        menu.Items.Add(unpinSelected);
        var clearCell = new MenuItem { Header = "清空当前单元格改动" };
        clearCell.Click += (_, _) => ClearCurrentCellEdit();
        menu.Items.Add(clearCell);
        var clearSort = new MenuItem { Header = "清除本地排序" };
        clearSort.Click += (_, _) => ClearLocalSort();
        menu.Items.Add(clearSort);
        var countRows = new MenuItem { Header = "统计行数" };
        countRows.Click += (_, _) => ReportRowCount();
        menu.Items.Add(countRows);
        var toggleAggregate = new MenuItem
        {
            Header = _aggregateBar?.IsVisible == true ? "隐藏聚合条" : "显示聚合条",
        };
        toggleAggregate.Click += (_, _) => ToggleAggregation();
        menu.Items.Add(toggleAggregate);
        var copyAggregate = new MenuItem { Header = "复制聚合结果" };
        copyAggregate.Click += (_, _) => _ = CopyAggregationAsync();
        menu.Items.Add(copyAggregate);
        var enableAllAggregators = new MenuItem { Header = "为全部列开启聚合" };
        enableAllAggregators.Click += (_, _) => EnableAllAggregators();
        menu.Items.Add(enableAllAggregators);
        var disableAllAggregators = new MenuItem { Header = "关闭全部列聚合" };
        disableAllAggregators.Click += (_, _) => DisableAllAggregators();
        menu.Items.Add(disableAllAggregators);
        var copyAggregatorSettings = new MenuItem { Header = "复制聚合设置" };
        copyAggregatorSettings.Click += (_, _) => _ = CopyAggregatorSettingsAsync();
        menu.Items.Add(copyAggregatorSettings);
        var closeChart = new MenuItem { Header = "关闭图表" };
        closeChart.Click += (_, _) => CloseChart();
        menu.Items.Add(closeChart);
        var copyRowValues = new MenuItem { Header = "复制当前行（制表分隔）" };
        copyRowValues.Click += (_, _) => _ = CopyCurrentRowAsync();
        menu.Items.Add(copyRowValues);
        var copyColumnValues = new MenuItem { Header = "复制当前列（每行一个值）" };
        copyColumnValues.Click += (_, _) => _ = CopyCurrentColumnAsync();
        menu.Items.Add(copyColumnValues);
        var copyCellSql = new MenuItem { Header = "复制为 SQL 表达式" };
        copyCellSql.Click += (_, _) => _ = CopyCurrentCellSqlAsync();
        menu.Items.Add(copyCellSql);
        var copyWhere = new MenuItem { Header = "复制为 WHERE 条件" };
        copyWhere.Click += (_, _) => _ = CopyCurrentCellWhereAsync();
        menu.Items.Add(copyWhere);
        var copyColumnNames = new MenuItem { Header = "复制列名清单" };
        copyColumnNames.Click += (_, _) => _ = CopyColumnNamesAsync();
        menu.Items.Add(copyColumnNames);
        menu.Items.Add(new Separator());
        var hideEmpty = new MenuItem { Header = "隐藏空列" };
        hideEmpty.Click += (_, _) => HideEmptyColumns();
        menu.Items.Add(hideEmpty);
        var showAll = new MenuItem { Header = "显示全部列" };
        showAll.Click += (_, _) => ShowAllColumns();
        menu.Items.Add(showAll);
        var resetView = new MenuItem { Header = "重置视图" };
        resetView.Click += (_, _) => ResetView();
        menu.Items.Add(resetView);
        var transpose = new MenuItem { Header = "转置视图…" };
        transpose.Click += (_, _) => TransposeRequested?.Invoke();
        menu.Items.Add(transpose);
        var treeTable = new MenuItem { Header = "树形表视图…" };
        treeTable.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index < 0)
            {
                StatusRequested?.Invoke("先选中要分组的列");
                return;
            }

            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                GridTreeWindow.ShowFor(DisplayColumnNameAt(index), BuildTreeNodes(index), owner);
            }
        };
        menu.Items.Add(treeTable);

        var extractor = new MenuItem { Header = "以提取器查看…" };
        extractor.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner)
            {
                return;
            }

            var (columns, rows, index) = BuildExtractor();
            if (columns.Length == 0)
            {
                StatusRequested?.Invoke("没有可展示的结果");
                return;
            }

            GridExtractorWindow.ShowFor(owner, "结果", columns, rows, index);
        };
        menu.Items.Add(extractor);

        menu.Items.Add(new Separator());
        var formats = new[] { "CSV", "XLSX", "JSON", "INSERT" };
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

    /// <summary>复制、列宽这类轻动作的状态提示，交给外壳统一显示。</summary>
    public event Action<string>? StatusRequested;

    /// <summary>列头点击：按该列回库排序；按住 Shift 追加为多列。</summary>
    public event Action<int, bool>? SortRequested;

    /// <summary>右键指定绝对排序方向，不经过“点一次翻一次”的状态。</summary>
    public event Action<int, bool>? SortDirectionRequested;

    /// <summary>当前回库排序，列头据此显示 ↑ / ↓。</summary>
    public IReadOnlyList<(string Column, bool Descending)> SortOrders { get; set; } =
        Array.Empty<(string Column, bool Descending)>();

    /// <summary>本地筛选变化，外壳据此刷新“本页命中”数字。</summary>
    public event Action? FilterChanged;

    /// <summary>右键“按列条件筛选”：外壳弹输入框，拿到条件后回写 SetColumnCondition。</summary>
    public event Action<int>? ColumnConditionRequested;

    /// <summary>拖动列头后把新顺序交出去，数据页据此记住布局。</summary>
    public event Action<IReadOnlyList<string>>? ColumnOrderChanged;

    private readonly Dictionary<int, HashSet<string>> _valueFilters = new();
    private readonly List<Action> _filterHooks = new();
    private readonly List<Button> _headerFilters = new();
    private int _localSortIndex = -1;
    private bool _localSortDesc;
    private readonly List<(int Index, bool Desc)> _localSortMore = new();

    /// <summary>本页排序（不动数据库），只对已载入的行生效；append 追加为次级排序。</summary>
    public void SortLocal(int index, bool descending, bool append = false)
    {
        if (append && _localSortIndex >= 0 && index != _localSortIndex)
        {
            var existing = _localSortMore.FindIndex(pair => pair.Index == index);
            if (existing >= 0)
            {
                _localSortMore[existing] = (index, descending);
            }
            else
            {
                _localSortMore.Add((index, descending));
            }
        }
        else
        {
            _localSortIndex = index;
            _localSortDesc = descending;
            _localSortMore.Clear();
        }

        RebuildRows();
        FilterChanged?.Invoke();
        StatusRequested?.Invoke("本页排序：" + LocalSortText());
    }

    public bool IsLocalSorted(int index) =>
        _localSortIndex == index || _localSortMore.Any(pair => pair.Index == index);

    /// <summary>当前本地排序的描述，按生效顺序。</summary>
    public string LocalSortText()
    {
        if (_localSortIndex < 0)
        {
            return "无";
        }

        var parts = new List<string> { ColumnNameAt(_localSortIndex) + (_localSortDesc ? " 降序" : " 升序") };
        parts.AddRange(_localSortMore.Select(pair =>
            ColumnNameAt(pair.Index) + (pair.Desc ? " 降序" : " 升序")));
        return string.Join("，", parts);
    }

    public void AddLocalSort(int index, bool descending) => SortLocal(index, descending, append: true);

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

    public IReadOnlyList<(string Value, int Count)> ValueCounts(int index, int max = 500)
    {
        if (_result is null || index >= _result.Columns.Count)
        {
            return [];
        }

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var values in _result.Rows)
        {
            if (index >= values.Length)
            {
                continue;
            }

            var text = Format(values[index]);
            counts[text] = counts.TryGetValue(text, out var count) ? count + 1 : 1;
        }

        return counts
            .OrderBy(static pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(static pair => (pair.Key, pair.Value))
            .ToArray();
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
    public bool HasLocalView => _filter.Length > 0 || (_filtersEnabled && _valueFilters.Count > 0) || _localSortIndex >= 0;

    private bool PassesColumnFilters(object?[] values)
    {
        if (!_filtersEnabled)
        {
            return true;
        }

        foreach (var (index, allowed) in _valueFilters)
        {
            if (index >= values.Length || !allowed.Contains(Format(values[index])))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>按列录入的包含条件逐列比对；筛选行关闭时同样不生效。</summary>
    private bool PassesColumnConditions(object?[] values)
    {
        if (!_filtersEnabled)
        {
            return true;
        }

        foreach (var (index, condition) in _columnConditions)
        {
            if (index >= values.Length)
            {
                return false;
            }

            if (!Format(values[index]).Contains(condition, StringComparison.OrdinalIgnoreCase))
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

    /// <summary>请求外壳向服务器取下一批；重新查库，不做本地切片。</summary>
    public event Action? FetchNextRequested;

    /// <summary>当前是否还能继续取下一批。</summary>
    public bool CanFetchNext => _pagingCanPage && !_pagingEnded;

    /// <summary>已载入的总行数（含已追加的批次）；按底层结果集口径，不受本地筛选/排序影响。</summary>
    public int LoadedRowCount => _result?.Rows.Count ?? 0;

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

    /// <summary>列类型的小标记，按 DataGrip 的读法用最少的字符区分数值/文本/时间/布尔/JSON。</summary>
    private static string TypeGlyph(string typeName)
    {
        var type = typeName.ToLowerInvariant();
        if (type.Contains("bool", StringComparison.Ordinal))
        {
            return "◑";
        }

        if (type.Contains("date", StringComparison.Ordinal) || type.Contains("time", StringComparison.Ordinal))
        {
            return "◷";
        }

        if (type.Contains("json", StringComparison.Ordinal))
        {
            return "{}";
        }

        if (type.Contains("int", StringComparison.Ordinal) || type.Contains("numeric", StringComparison.Ordinal)
            || type.Contains("decimal", StringComparison.Ordinal) || type.Contains("real", StringComparison.Ordinal)
            || type.Contains("double", StringComparison.Ordinal) || type.Contains("serial", StringComparison.Ordinal))
        {
            return "#";
        }

        if (type.Contains("bytea", StringComparison.Ordinal) || type.Contains("blob", StringComparison.Ordinal))
        {
            return "▣";
        }

        return "A";
    }

    /// <summary>列宽按表头和本页内容估一个稳定的像素值，别让 DataGrid 的 Auto 把表头图标挤在左边。</summary>
    private static double MeasureColumnWidth(QueryResult result, int index, string name)
    {
        var widest = name.Length;
        foreach (var row in result.Rows)
        {
            var text = row[index]?.ToString();
            if (text is { Length: > 0 } && text.Length > widest)
            {
                widest = Math.Min(text.Length, 48);
            }
        }

        return Math.Clamp(widest * 7.8 + 92, 110, 360);
    }

    /// <summary>
    /// 列头：名称点一下回库排序（Shift 追加多列），右侧漏斗打开本页取值筛选，
    /// 筛选生效时名称后面挂上本页命中数。整块头部都是本地行为，不额外发查询。
    /// </summary>
    private Control BuildHeader(int index, string name, string typeName)
    {
        var order = SortOrders.FirstOrDefault(pair => pair.Column.Equals(name, StringComparison.OrdinalIgnoreCase));
        var typeGlyph = new TextBlock
        {
            Text = TypeGlyph(typeName),
            FontSize = 9,
            Foreground = Palette.Faint,
            Width = 12,
            Margin = new Thickness(0, 0, 2, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };
        ToolTip.SetTip(typeGlyph, typeName);
        var label = new TextBlock
        {
            Text = name,
            FontSize = 13,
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

        // DataGrip 的表头漏斗是常驻的，不是点开列名后才出现的排序箭头。
        var filter = new Button
        {
            Classes = { "icon" },
            Width = 22,
            Height = 22,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = FunnelGlyph(Palette.Text),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 2, 0),
        };
        ToolTip.SetTip(filter, "筛选此列…");

        var flyout = new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
        };
        flyout.Opening += (_, _) => flyout.Content = BuildValueFilterPanel(index, name);
        filter.Flyout = flyout;
        _headerFilters.Add(filter);

        // DataGrip 表头右侧是“排序 ⇅”加“筛选漏斗”两个常驻小按钮。
        var sortButton = new Button
        {
            Classes = { "icon" },
            Width = 20,
            Height = 22,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = SortGlyph(order.Column is not null, order.Column is not null && order.Descending),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(sortButton, "排序此列");
        sortButton.PointerPressed += (_, e) =>
        {
            SortRequested?.Invoke(index, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        };

        void RefreshHit()
        {
            var active = _filtersEnabled && HasValueFilter(index);
            hit.Text = active ? ColumnHitCount(index).ToString(CultureInfo.InvariantCulture) : string.Empty;
            filter.Content = active ? FunnelGlyph(Palette.Accent, true) : FunnelGlyph(Palette.Text);
        }

        RefreshHit();
        _filterHooks.Add(RefreshHit);

        label.PointerPressed += (_, e) =>
        {
            var append = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            SortRequested?.Invoke(index, append);
            e.Handled = true;
        };

        var header = new DockPanel
        {
            LastChildFill = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        DockPanel.SetDock(filter, Dock.Right);
        header.Children.Add(filter);
        DockPanel.SetDock(sortButton, Dock.Right);
        header.Children.Add(sortButton);
        header.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { typeGlyph, label, hit },
        });
        return header;
    }

    /// <summary>DataGrip 表头那种小漏斗；启用筛选时填色，未启用只描边。</summary>
    private static Control FunnelGlyph(IBrush brush, bool filled = false) => new Avalonia.Controls.Shapes.Path
    {
        Data = Geometry.Parse("M1.5,2.5 L14.5,2.5 L9.4,8.6 L9.4,13.4 L6.6,11.9 L6.6,8.6 Z"),
        Stroke = brush,
        StrokeThickness = 1.1,
        Fill = filled ? brush : null,
        Stretch = Stretch.Uniform,
        Width = 14,
        Height = 14,
    };

    /// <summary>上下两个实心小三角，替代字体里的 ⇅，避免 10px 下糊成两条竖线。</summary>
    private static Control SortGlyph(bool active, bool descending)
    {
        var canvas = new Canvas { Width = 10, Height = 16, VerticalAlignment = VerticalAlignment.Center };
        var up = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M0,6 L5,0 L10,6 Z"),
            Fill = active && !descending ? Palette.Accent : Palette.Text,
            Width = 10,
            Height = 6,
            Stretch = Stretch.Fill,
        };
        var down = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M0,10 L5,16 L10,10 Z"),
            Fill = active && descending ? Palette.Accent : Palette.Text,
            Width = 10,
            Height = 6,
            Stretch = Stretch.Fill,
        };
        Canvas.SetTop(up, 0);
        Canvas.SetTop(down, 10);
        canvas.Children.Add(up);
        canvas.Children.Add(down);
        return canvas;
    }

    /// <summary>
    /// DataGrip 的“本地筛选器”浮层：搜索框、值/计数两列表格、复选框。
    /// 只筛当前已载入的结果，勾选会立即叠加到这一列的取值筛选上，浮层不关闭。
    /// </summary>
    private Control BuildValueFilterPanel(int index, string columnName)
    {
        var counts = ValueCounts(index);
        // DataGrip 打开本地筛选器时默认全勾：取消某个值才开始筛，全部勾回来就清掉该列筛选。
        var selected = HasValueFilter(index)
            ? new HashSet<string>(_valueFilters[index], StringComparer.Ordinal)
            : new HashSet<string>(counts.Select(static pair => pair.Value), StringComparer.Ordinal);

        var rows = new List<(string Value, CheckBox Box, Control Row)>();
        var list = new StackPanel { Spacing = 0 };
        var empty = new TextBlock
        {
            Text = "没有匹配的值",
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(8, 10, 8, 10),
            IsVisible = false,
        };

        void Apply()
        {
            var keep = rows.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Value).ToArray();
            SetValueFilter(index, keep.Length == 0 || keep.Length == counts.Count ? null : keep);
        }

        foreach (var (value, count) in counts)
        {
            var box = new CheckBox
            {
                IsChecked = selected.Contains(value),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0),
            };
            box.IsCheckedChanged += (_, _) => Apply();

            var text = new TextBlock
            {
                Text = value,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            ToolTip.SetTip(text, value);
            var number = new TextBlock
            {
                Text = count.ToString(CultureInfo.InvariantCulture),
                FontSize = 11,
                Foreground = Palette.Faint,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var row = new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("26,*,54"),
                Height = 28,
            };
            AvaloniaGrid.SetColumn(box, 0);
            row.Children.Add(box);
            AvaloniaGrid.SetColumn(text, 1);
            row.Children.Add(text);
            AvaloniaGrid.SetColumn(number, 2);
            row.Children.Add(number);

            rows.Add((value, box, row));
            list.Children.Add(row);
        }

        var search = new TextBox
        {
            Height = 30,
            PlaceholderText = "搜索",
            Padding = new Thickness(28, 0, 6, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        var searchIcon = Icons.View("search", 13, Palette.Faint);
        searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
        searchIcon.VerticalAlignment = VerticalAlignment.Center;
        searchIcon.Margin = new Thickness(9, 0, 0, 0);
        searchIcon.IsHitTestVisible = false;
        var searchBox = new Panel { Children = { search, searchIcon } };
        search.TextChanged += (_, _) =>
        {
            var query = (search.Text ?? string.Empty).Trim();
            var any = false;
            foreach (var (value, _, row) in rows)
            {
                var visible = query.Length == 0 || value.Contains(query, StringComparison.OrdinalIgnoreCase);
                row.IsVisible = visible;
                any |= visible;
            }

            empty.IsVisible = !any;
        };

        var head = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("26,*,54"),
            Height = 26,
            Margin = new Thickness(0, 2, 0, 2),
        };
        var valueHead = new TextBlock { Text = "值", FontSize = 11, Foreground = Palette.Muted, VerticalAlignment = VerticalAlignment.Center };
        var countHead = new TextBlock
        {
            Text = "计数",
            FontSize = 11,
            Foreground = Palette.Muted,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AvaloniaGrid.SetColumn(valueHead, 1);
        head.Children.Add(valueHead);
        AvaloniaGrid.SetColumn(countHead, 2);
        head.Children.Add(countHead);

        var headerLine = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = head,
        };

        var body = new StackPanel { Children = { headerLine, list, empty } };
        var scroller = new ScrollViewer
        {
            Content = body,
            MaxHeight = 420,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        return new Border
        {
            Width = 460,
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            BoxShadow = BoxShadows.Parse("0 8 24 0 #33000000"),
            Padding = new Thickness(12, 10, 12, 8),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = "'" + columnName + "' 的本地筛选器",
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                    },
                    searchBox,
                    scroller,
                    new TextBlock
                    {
                        Text = "选择一个复选框来筛选行",
                        FontSize = 10,
                        Foreground = Palette.Faint,
                    },
                },
            },
        };
    }

    private void FillValueFilter(MenuFlyout flyout, int index)
    {
        flyout.Items.Clear();
        var values = DistinctValues(index);
        var allowed = HasValueFilter(index) ? _valueFilters[index] : new HashSet<string>(values, StringComparer.Ordinal);

        var boxes = new List<(CheckBox Box, string Value)>();

        void Apply()
        {
            var keep = boxes.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Value).ToArray();
            SetValueFilter(index, keep.Length == values.Count ? null : keep);
        }

        var all = new MenuItem { Header = "全选" };
        all.Click += (_, _) =>
        {
            foreach (var (box, _) in boxes)
            {
                box.IsChecked = true;
            }
        };
        var none = new MenuItem { Header = "全不选" };
        none.Click += (_, _) =>
        {
            foreach (var (box, _) in boxes)
            {
                box.IsChecked = false;
            }
        };
        flyout.Items.Add(all);
        flyout.Items.Add(none);
        flyout.Items.Add(new Separator());

        foreach (var value in values)
        {
            var box = new CheckBox
            {
                Content = value.Length > 40 ? value[..40] + "…" : value,
                IsChecked = allowed.Contains(value),
                Margin = new Thickness(0, 1, 0, 1),
            };
            boxes.Add((box, value));
            box.IsCheckedChanged += (_, _) => Apply();
            flyout.Items.Add(new MenuItem { Header = box });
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
        var sortAppendAsc = new MenuItem { Header = "追加本页升序" };
        sortAppendAsc.Click += (_, _) => AddLocalSort(index, false);
        var sortAppendDesc = new MenuItem { Header = "追加本页降序" };
        sortAppendDesc.Click += (_, _) => AddLocalSort(index, true);
        flyout.Items.Add(sortAppendAsc);
        flyout.Items.Add(sortAppendDesc);

        var clear = new MenuItem { Header = "清除本列筛选" };
        clear.Click += (_, _) => SetValueFilter(index, null);
        flyout.Items.Add(clear);
    }

    /// <summary>自检：把一列的表头筛选浮层内容取出来，供离线截图。</summary>
    internal Control DebugFilterPanel(int index) =>
        BuildValueFilterPanel(index, index >= 0 && index < ColumnNames.Count ? ColumnNames[index] : "column");

    /// <summary>自检：像鼠标一样打开某列表头的筛选浮层，验证按钮确实挂在表头上。</summary>
    internal bool DebugOpenHeaderFilter(int index)
    {
        if (index < 0 || index >= _headerFilters.Count || _headerFilters[index].Flyout is not { } flyout)
        {
            return false;
        }

        // 走按钮的自动化 Invoke，等价于鼠标点击，验证 Flyout 真的挂在表头按钮上。
        var peer = new ButtonAutomationPeer(_headerFilters[index]);
        if (peer is IInvokeProvider invoke)
        {
            invoke.Invoke();
        }

        return flyout.IsOpen;
    }

    /// <summary>自检：在已打开的表头筛选浮层里勾一个值，验证勾选真的会筛行。</summary>
    internal bool DebugCheckHeaderFilterValue(string value)
    {
        foreach (var filterButton in _headerFilters)
        {
            if (filterButton.Flyout is not Flyout { IsOpen: true } flyout
                || flyout.Content is not Control panel)
            {
                continue;
            }

            var boxes = panel.GetVisualDescendants().OfType<CheckBox>().ToArray();
            var target = boxes.FirstOrDefault(box =>
                box.Parent is AvaloniaGrid row
                && row.Children.OfType<TextBlock>().FirstOrDefault()?.Text == value);
            if (target is null)
            {
                continue;
            }

            foreach (var box in boxes)
            {
                box.IsChecked = ReferenceEquals(box, target);
            }

            return true;
        }

        return false;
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
            _headerFilters.Clear();
            _defaultWidths.Clear();
            _aliases.Clear();
            _columnConditions.Clear();
            _rows.Clear();
            _grid.Columns.Clear();
            _undoStack.Clear();
            _redoStack.Clear();
            _pagingCanPage = false;
            _pagingEnded = false;
            RefreshPagingMenu();

            if (result is null)
            {
                ShowEmpty("执行后在此显示结果");
                UpdateAggregation();
                return;
            }

            if (result.Columns.Count == 0)
            {
                var text = result.AffectedRows > 0
                    ? "影响行数 " + result.AffectedRows
                    : result.Message ?? "语句已执行";
                ShowEmpty(text + " · " + result.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + " ms");
                UpdateAggregation();
                return;
            }

            _empty.IsVisible = false;
            _grid.IsVisible = true;

            for (var i = 0; i < result.Columns.Count; i++)
            {
                var index = i;
                var numeric = IsNumericColumn(result, index);
                var name = result.Columns[index].Name;
                var displayName = _aliases.TryGetValue(index, out var alias) ? alias : name;
                var width = MeasureColumnWidth(result, index, name);
                _defaultWidths[index] = width;
                var header = BuildHeader(index, displayName, result.Columns[index].TypeName);
                if (header is Control headerControl)
                {
                    // 表头内容显式铺到列宽，漏斗和排序图标才能贴住列右边。
                    headerControl.Width = width - 12;
                    headerControl.HorizontalAlignment = HorizontalAlignment.Left;
                }

                var column = new DataGridTemplateColumn
                {
                    Header = header,
                    Width = new DataGridLength(width),
                    Tag = index,
                    SortMemberPath = "Cells[" + index + "]",
                    CellTemplate = new FuncDataTemplate<DataRow>((row, _) => BuildCell(row!, index, numeric), true),
                    CellEditingTemplate = new FuncDataTemplate<DataRow>(
                        (row, _) => BuildEditor(row!, index, index < _kinds.Length ? _kinds[index] : DataKind.Text),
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

            UpdateAggregation();
        }
        finally
        {
            _suppressEdit = false;
        }
    }

    /// <summary>首屏装载后由外壳写入分批上下文；不可分批时菜单保持禁用，原因挂到菜单项提示。</summary>
    public void SetPagingContext(bool canPage, string? reason)
    {
        _pagingCanPage = canPage;
        _pagingEnded = false;
        if (_fetchNextItem is not null)
        {
            ToolTip.SetTip(_fetchNextItem, string.IsNullOrWhiteSpace(reason) ? null : "不支持分批：" + reason);
        }

        RefreshPagingMenu();
    }

    /// <summary>
    /// 把下一批服务器结果追加到现有行集合。列数或列名不一致时拒绝追加并返回原因；
    /// 追加不清空列、别名与现有筛选。
    /// </summary>
    public AppendResult AppendPage(QueryResult next, int batchSize)
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return new AppendResult(false, "当前没有可追加的结果集", false);
        }

        if (next.Columns.Count != _result.Columns.Count)
        {
            return new AppendResult(
                false,
                "列数不一致：本页 " + _result.Columns.Count + " 列，下一批 " + next.Columns.Count + " 列，拒绝追加",
                false);
        }

        for (var i = 0; i < _result.Columns.Count; i++)
        {
            if (!string.Equals(_result.Columns[i].Name, next.Columns[i].Name, StringComparison.Ordinal))
            {
                return new AppendResult(
                    false,
                    "列名不一致：第 " + (i + 1) + " 列本页为 “" + _result.Columns[i].Name + "”，下一批为 “" + next.Columns[i].Name + "”，拒绝追加",
                    false);
            }
        }

        var combined = new List<object?[]>(_result.Rows.Count + next.Rows.Count);
        combined.AddRange(_result.Rows);
        combined.AddRange(next.Rows);
        _result = new QueryResult(
            _result.Columns,
            combined,
            combined.Count,
            next.Elapsed,
            _result.Message,
            _result.Truncated || next.Truncated);

        if (HasLocalView)
        {
            RebuildRows();
        }
        else
        {
            // 行号以底层结果集下标为准；基准为合并前的旧行数（合并后总数减去本批行数），
            // 不受筛选/排序后的可见子集影响。
            var number = _result.Rows.Count - next.Rows.Count;
            foreach (var values in next.Rows)
            {
                number++;
                _rows.Add(new DataRow(values, number, _result.Columns.Count));
            }
        }

        var ended = next.Rows.Count < batchSize;
        if (ended)
        {
            _pagingEnded = true;
        }

        RefreshPagingMenu();
        return new AppendResult(true, null, ended);
    }

    private void RefreshPagingMenu()
    {
        if (_fetchNextItem is null)
        {
            return;
        }

        _fetchNextItem.IsEnabled = CanFetchNext;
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

    /// <summary>整表重置：清筛选、本地排序、隐藏列、冻结与列宽，回到刚加载的样子。</summary>
    public void ResetView()
    {
        _filter = string.Empty;
        _valueFilters.Clear();
        _columnConditions.Clear();
        _localSortIndex = -1;
        _localSortDesc = false;
        _localSortMore.Clear();
        _suppressEdit = true;
        try
        {
            RebuildRows();
        }
        finally
        {
            _suppressEdit = false;
        }

        ShowAllColumns();
        ResetColumnWidths();
        _grid.FrozenColumnCount = 0;
        EditsChanged?.Invoke();
        StatusRequested?.Invoke("已重置视图");
    }

    /// <summary>转置当前可见行：第一列是原列名，后面每列对应一行数据。只读，最多 200 行。</summary>
    public string TransposeText(int maxRows = 200)
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        var rows = _rows.Take(Math.Max(1, maxRows)).ToArray();
        var builder = new System.Text.StringBuilder();
        builder.Append("column");
        for (var i = 0; i < rows.Length; i++)
        {
            builder.Append('\t').Append("row ").Append(i + 1);
        }

        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.AppendLine();
            builder.Append(_result.Columns[column].Name);
            foreach (var row in rows)
            {
                builder.Append('\t').Append(OneLine(CellText(row, column)));
            }
        }

        return builder.ToString();
    }

    private static string OneLine(string value) =>
        value.Replace("\r", " ", StringComparison.Ordinal)
             .Replace("\n", " ", StringComparison.Ordinal)
             .Replace("\t", " ", StringComparison.Ordinal);

    /// <summary>清掉本页筛选、取值筛选与本地排序；新执行的结果从干净状态开始。</summary>
    public void ClearLocalView()
    {
        _filter = string.Empty;
        _valueFilters.Clear();
        _columnConditions.Clear();
        _localSortIndex = -1;
        _localSortDesc = false;
        _localSortMore.Clear();
    }

    /// <summary>当前显示的行数（筛选后）。</summary>
    public int VisibleRowCount => _rows.Count;

    /// <summary>自检：撤销全部、插入 UUID、行数统计、聚合条开关与复制文本。</summary>
    internal string DebugGridActions()
    {
        if (_result is null)
        {
            return "ACTIONS no_result";
        }

        DebugSelectFirstCell();
        var before = EditCount;
        InsertRandomUuid();
        var afterUuid = EditCount;
        ReportRowCount();
        AggregationVisible = true;
        var shown = AggregationVisible;
        RefreshAggregation();
        var aggregate = (_aggregateText.Text ?? string.Empty).Length;
        RevertAllEdits();
        var afterRevert = EditCount;
        AggregationVisible = false;
        return "ACTIONS before=" + before + " uuid=" + afterUuid + " revert=" + afterRevert +
               " aggregateLen=" + aggregate + " aggShown=" + (shown ? 1 : 0) +
               " rows=" + _result.Rows.Count + " visible=" + _rows.Count;
    }

    internal string DebugMultiSort()    {
        if (_result is null || _result.Columns.Count < 3)
        {
            return "MULTISORT no_columns";
        }

        SortLocal(1, descending: false);
        AddLocalSort(2, descending: true);
        var sample = string.Join(" | ", _rows.Take(3).Select(row =>
            Format(row.Current(0)) + "/" + Format(row.Current(1)) + "/" + Format(row.Current(2))));
        return "MULTISORT " + LocalSortText() + " SAMPLE=" + sample;
    }

    internal string DebugGroupSummary()    {
        var groups = GroupSummaryForTest();
        return groups.Length == 0
            ? "GROUPS n=0"
            : "GROUPS n=" + groups.Length + " top=" + groups[0].Value + "×" + groups[0].Count;
    }

    /// <summary>按某列分组，生成树形表节点；组内每行写成“#行号 列=值”一行。</summary>
    internal GridTreeWindow.Node[] BuildTreeNodes(int column)
    {
        if (_result is null || column < 0 || column >= _result.Columns.Count)
        {
            return Array.Empty<GridTreeWindow.Node>();
        }

        var visible = Enumerable.Range(0, _result.Columns.Count)
            .Where(index => index != column && IsColumnVisible(index))
            .ToArray();
        return _rows
            .GroupBy(row => Format(row.Current(column)), StringComparer.Ordinal)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new GridTreeWindow.Node(
                group.Key,
                group.Count(),
                group.Take(500)
                    .Select(row => "#" + row.Number + "  " + string.Join(" · ", visible.Select(index =>
                        DisplayColumnNameAt(index) + "=" + Format(row.Current(index)))))
                    .ToArray()))
            .ToArray();
    }

    internal string DebugTreeTable()
    {
        var nodes = BuildTreeNodes(0);
        return nodes.Length == 0
            ? "TREE n=0"
            : "TREE n=" + nodes.Length + " first=" + nodes[0].Value + "×" + nodes[0].Count +
              " line=" + (nodes[0].Lines.Count > 0 ? nodes[0].Lines[0] : "-");
    }

    /// <summary>提取器数据：可见列、可见行的显示值，以及当前行位置。</summary>
    internal (string[] Columns, string[][] Rows, int Index) BuildExtractor()
    {
        if (_result is null)
        {
            return (Array.Empty<string>(), Array.Empty<string[]>(), 0);
        }

        var visible = Enumerable.Range(0, _result.Columns.Count).Where(IsColumnVisible).ToArray();
        var columns = visible.Select(DisplayColumnNameAt).ToArray();
        var rows = _rows.Select(row => visible.Select(index => Format(row.Current(index))).ToArray()).ToArray();
        var index = _rows.Count == 0 ? 0 : Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1);
        return (columns, rows, index);
    }

    internal string DebugExtractor()
    {
        var (columns, rows, index) = BuildExtractor();
        return columns.Length == 0
            ? "EXTRACTOR empty"
            : "EXTRACTOR cols=" + columns.Length + " rows=" + rows.Length
              + " first=" + columns[0] + "=" + (rows.Length > 0 && rows[0].Length > 0 ? rows[0][0] : "-")
              + " index=" + (index + 1);
    }

    internal string DebugCellSql()
    {
        var column = CurrentOutputColumn;
        if (_result is null || column < 0 || _grid.SelectedIndex < 0 || _grid.SelectedIndex >= _rows.Count)
        {
            return "CELLSQL none";
        }

        var sql = SqlValue(_rows[_grid.SelectedIndex].Current(column));
        return "CELLSQL len=" + sql.Length + " text=" + sql;
    }

    internal string DebugCellWhere()
    {
        var where = CurrentCellWhere();
        return where.Length == 0 ? "CELLWHERE none" : "CELLWHERE len=" + where.Length + " text=" + where;
    }

    private string CurrentCellWhere()
    {
        var column = CurrentOutputColumn;
        if (_result is null || column < 0 || _grid.SelectedIndex < 0 || _grid.SelectedIndex >= _rows.Count)
        {
            return string.Empty;
        }

        return QuoteIdentifier(_result.Columns[column].Name) + " = "
               + SqlValue(_rows[_grid.SelectedIndex].Current(column));
    }

    private async Task CopyCurrentCellWhereAsync()
    {
        var where = CurrentCellWhere();
        if (where.Length == 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        var ok = await ClipboardText.SetAsync(this, where);
        StatusRequested?.Invoke(ok ? "已复制 WHERE 条件" : "复制失败：剪贴板不可用");
    }

    internal string ColumnNameListText() =>
        _result is null
            ? string.Empty
            : string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
                .Where(IsColumnVisible)
                .Select(DisplayColumnNameAt));

    private async Task CopyColumnNamesAsync()
    {
        var text = ColumnNameListText();
        if (text.Length == 0)
        {
            StatusRequested?.Invoke("没有可复制的列名");
            return;
        }

        var ok = await ClipboardText.SetAsync(this, text);
        StatusRequested?.Invoke(ok ? "已复制列名清单" : "复制失败：剪贴板不可用");
    }

    private async Task CopyCurrentCellSqlAsync()
    {
        var column = CurrentOutputColumn;
        if (_result is null || column < 0 || _grid.SelectedIndex < 0 || _grid.SelectedIndex >= _rows.Count)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        var sql = SqlValue(_rows[_grid.SelectedIndex].Current(column));
        var ok = await ClipboardText.SetAsync(this, sql);
        StatusRequested?.Invoke(ok ? "已复制 SQL 表达式" : "复制失败：剪贴板不可用");
    }

    private async Task CopyCurrentRowAsync()
    {
        var values = CurrentRowValues();
        if (values.Count == 0)
        {
            StatusRequested?.Invoke("没有可复制的行");
            return;
        }

        var ok = await ClipboardText.SetAsync(this, string.Join("\t", values.Select(value => value.Value)));
        StatusRequested?.Invoke(ok ? "已复制当前行 " + values.Count + " 个值" : "复制失败：剪贴板不可用");
    }

    private async Task CopyCurrentColumnAsync()
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke("先选中要复制的列");
            return;
        }

        var text = string.Join("\n", _rows.Select(row => Format(row.Current(column))));
        var ok = await ClipboardText.SetAsync(this, text);
        StatusRequested?.Invoke(ok ? "已复制第 " + (column + 1) + " 列 " + _rows.Count + " 个值" : "复制失败：剪贴板不可用");
    }

    internal GridGroupWindow.Group[] GroupSummaryForTest()    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return Array.Empty<GridGroupWindow.Group>();
        }

        return _rows
            .GroupBy(row => Format(row.Current(0)), StringComparer.Ordinal)
            .Select(pair => new GridGroupWindow.Group(pair.Key, pair.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Value, StringComparer.Ordinal)
            .ToArray();
    }

    internal string DebugHideOtherColumns()
    {
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault();
        HideOtherColumns();
        return "HIDECOLS visible=" + _grid.Columns.Count(column => column.IsVisible) + " total=" + _grid.Columns.Count;
    }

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

    public int ColumnCount => _result?.Columns.Count ?? 0;

    /// <summary>表数据页的目标表元数据；查询结果格为空，生成 DML 时回退到外壳状态。</summary>
    public IReadOnlyList<ColumnInfo> TargetColumns { get; set; } = Array.Empty<ColumnInfo>();

    public string TargetSchema { get; set; } = string.Empty;

    public string TargetTable { get; set; } = string.Empty;

    public string ColumnNameAt(int index) =>
        _result is not null && index >= 0 && index < _result.Columns.Count
            ? _result.Columns[index].Name
            : string.Empty;

    /// <summary>显示名：改过就是别名，否则是原列名。</summary>
    public string DisplayColumnNameAt(int index) =>
        _aliases.TryGetValue(index, out var alias) ? alias : ColumnNameAt(index);

    /// <summary>只改列头显示名，不动结果列和 SQL；空名恢复原名。</summary>
    public void RenameColumn(int index, string? displayName)
    {
        if (_result is null || index < 0 || index >= _result.Columns.Count)
        {
            return;
        }

        var original = _result.Columns[index].Name;
        var next = displayName?.Trim();
        if (string.IsNullOrEmpty(next) || string.Equals(next, original, StringComparison.Ordinal))
        {
            _aliases.Remove(index);
            next = original;
        }
        else
        {
            _aliases[index] = next;
        }

        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null)
        {
            return;
        }

        var header = BuildHeader(index, next, _result.Columns[index].TypeName);
        if (header is Control headerControl)
        {
            headerControl.Width = column.Width.DisplayValue - 12;
            headerControl.HorizontalAlignment = HorizontalAlignment.Left;
        }

        column.Header = header;
        StatusRequested?.Invoke("列 " + original + " 显示为 " + next);
    }

    public void ResetColumnAliases()
    {
        if (_result is null || _aliases.Count == 0)
        {
            return;
        }

        var indexes = _aliases.Keys.ToArray();
        _aliases.Clear();
        foreach (var index in indexes)
        {
            RenameColumn(index, null);
        }
    }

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

    /// <summary>当前列的原始下标；没有选中列返回 -1。</summary>
    private int CurrentColumnIndex => _grid.CurrentColumn?.Tag is int index ? index : -1;

    private async Task CopyCellAsync()
    {
        if (TryGetCurrentCell(out _, out var value))
        {
            await CopyTextAsync(Format(value));
        }
    }

    private async Task CopyRowAsync()
    {
        var index = _grid.SelectedIndex;
        if (index < 0 || index >= _rows.Count)
        {
            StatusRequested?.Invoke("先选中一行再复制");
            return;
        }

        var row = _rows[index];
        var values = Enumerable.Range(0, row.Values.Length)
            .Select(column => Format(row.Current(column)));
        await CopyTextAsync(string.Join("\t", values));
    }

    private async Task CopyColumnAsync()
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            StatusRequested?.Invoke("先选中一列再复制");
            return;
        }

        await CopyTextAsync(string.Join(Environment.NewLine,
            _rows.Select(row => Format(row.Current(column)))));
    }

    private async Task CopyTextAsync(string text)
    {
        var copied = await ClipboardText.SetAsync(this, text);
        StatusRequested?.Invoke(copied ? "已复制 " + text.Length + " 个字符" : "复制失败：剪贴板不可用");
    }

    private string MarkdownTable()
    {
        var result = _result;
        if (result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.Append("| ").Append(string.Join(" | ", ColumnNames.Select(EscapeMarkdown))).AppendLine(" |");
        builder.Append('|').Append(string.Join('|', ColumnNames.Select(static _ => " --- "))).AppendLine("|");
        foreach (var row in _rows)
        {
            builder.Append("| ")
                .Append(string.Join(" | ", Enumerable.Range(0, result.Columns.Count)
                    .Select(column => EscapeMarkdown(Format(row.Current(column))))))
                .AppendLine(" |");
        }

        return builder.ToString();
    }

    private static string EscapeMarkdown(string value) =>
        value.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings("<br>");

    /// <summary>整页复制为 JSON 数组，列名做键；重复列名追加序号，避免丢列。</summary>
    private string JsonArray()
    {
        var result = _result;
        if (result is null)
        {
            return "[]";
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("[");
        for (var rowIndex = 0; rowIndex < _rows.Count; rowIndex++)
        {
            builder.AppendLine("  {");
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (var column = 0; column < result.Columns.Count; column++)
            {
                var name = result.Columns[column].Name;
                var unique = name;
                for (var suffix = 2; !used.Add(unique); suffix++)
                {
                    unique = name + "#" + suffix;
                }

                builder.Append("    ").Append(JsonString(unique)).Append(": ")
                    .Append(JsonValue(_rows[rowIndex].Current(column)));
                builder.AppendLine(column == result.Columns.Count - 1 ? string.Empty : ",");
            }

            builder.Append("  }").AppendLine(rowIndex == _rows.Count - 1 ? string.Empty : ",");
        }

        builder.AppendLine("]");
        return builder.ToString();
    }

    private string JsonFirstRow()
    {
        var result = _result;
        if (result is null || _rows.Count == 0)
        {
            return "{}";
        }

        var row = _rows[Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1)];
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("{");
        for (var column = 0; column < result.Columns.Count; column++)
        {
            builder.Append("  ").Append(JsonString(result.Columns[column].Name)).Append(": ")
                .Append(JsonValue(row.Current(column)));
            builder.AppendLine(column == result.Columns.Count - 1 ? string.Empty : ",");
        }

        builder.AppendLine("}");
        return builder.ToString();
    }

    /// <summary>不依赖反射序列化，AOT 下也能复制 JSON。</summary>
    private static string JsonValue(object? value)
    {
        switch (value)
        {
            case null:
                return "null";
            case bool flag:
                return flag ? "true" : "false";
            case byte[] bytes:
                return JsonString(System.Convert.ToBase64String(bytes));
            case sbyte or byte or short or ushort or int or uint or long or ulong:
                return System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
            case float single when float.IsFinite(single):
                return single.ToString("R", CultureInfo.InvariantCulture);
            case double number when double.IsFinite(number):
                return number.ToString("R", CultureInfo.InvariantCulture);
            case decimal decimalValue:
                return decimalValue.ToString(CultureInfo.InvariantCulture);
            case DateTime dateTime:
                return JsonString(dateTime.ToString("O", CultureInfo.InvariantCulture));
            case DateTimeOffset offset:
                return JsonString(offset.ToString("O", CultureInfo.InvariantCulture));
            case DateOnly date:
                return JsonString(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            case TimeOnly time:
                return JsonString(time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
            case Guid guid:
                return JsonString(guid.ToString());
            default:
                return JsonString(Format(value));
        }
    }

    private static string JsonString(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length + 2);
        builder.Append('"');
        foreach (var character in value)
        {
            switch (character)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (character < 0x20)
                    {
                        builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        builder.Append('"');
        return builder.ToString();
    }

    /// <summary>带表头的 CSV；字段含逗号、引号或换行时按 RFC 4180 转义。</summary>
    private string CsvText()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine(string.Join(",", ColumnNames.Select(CsvField)));
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join(",", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => CsvField(Format(row.Current(column))))));
        }

        return builder.ToString();
    }

    private static string CsvField(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;

    /// <summary>带表头的制表符文本，粘到 Excel 直接分列。</summary>
    private string TsvWithHeader()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine(string.Join("\t", ColumnNames));
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join("\t", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)))));
        }

        return builder.ToString();
    }

    private string HtmlTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("<table>").AppendLine("  <thead>").AppendLine("    <tr>");
        foreach (var name in ColumnNames)
        {
            builder.Append("      <th>").Append(EscapeHtml(name)).AppendLine("</th>");
        }

        builder.AppendLine("    </tr>").AppendLine("  </thead>").AppendLine("  <tbody>");
        foreach (var row in _rows)
        {
            builder.AppendLine("    <tr>");
            for (var column = 0; column < _result.Columns.Count; column++)
            {
                builder.Append("      <td>").Append(EscapeHtml(Format(row.Current(column)))).AppendLine("</td>");
            }

            builder.AppendLine("    </tr>");
        }

        builder.AppendLine("  </tbody>").AppendLine("</table>");
        return builder.ToString();
    }

    private static string EscapeHtml(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal);

    private string CurrentColumnInList()
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            return string.Empty;
        }

        return "(" + string.Join(", ", _rows.Select(row => SqlValue(row.Current(column)))) + ")";
    }

    private string ValuesList()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join("," + Environment.NewLine, _rows.Select(row =>
            "(" + string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => SqlValue(row.Current(column)))) + ")"));
    }

    private static string SqlValue(object? value) => value switch
    {
        null => "NULL",
        bool flag => flag ? "true" : "false",
        sbyte or byte or short or ushort or int or uint or long or ulong =>
            System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
        float single when float.IsFinite(single) => single.ToString("R", CultureInfo.InvariantCulture),
        double number when double.IsFinite(number) => number.ToString("R", CultureInfo.InvariantCulture),
        decimal decimalValue => decimalValue.ToString(CultureInfo.InvariantCulture),
        _ => TableDdlBuilder.Literal(Format(value)),
    };

    /// <summary>当前列下标；没有结果或未定位列时返回 -1。</summary>
    public int CurrentOutputColumn => _grid.CurrentColumn is { Tag: int index } ? index : -1;

    /// <summary>当前行的原始行号（从 1 开始）。</summary>
    public int CurrentRowNumber
    {
        get
        {
            var index = _grid.SelectedIndex;
            return index >= 0 && index < _rows.Count ? _rows[index].Number : 0;
        }
    }

    /// <summary>当前列的值分布，按次数倒序；只看当前可见行。</summary>
    public IReadOnlyList<(string Value, int Count, double Percent)> CurrentColumnFrequency()
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            return Array.Empty<(string, int, double)>();
        }

        var total = _rows.Count;
        return _rows
            .Select(row => Format(row.Current(column)))
            .GroupBy(value => value, StringComparer.Ordinal)
            .Select(group => (Value: group.Key, Count: group.Count(), Percent: group.Count() * 100.0 / total))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Value, StringComparer.Ordinal)
            .ToArray();
    }

    public string FrequencyText()
    {
        var frequency = CurrentColumnFrequency();
        if (frequency.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        builder.AppendLine("值\t次数\t占比\t分布");
        foreach (var (value, count, percent) in frequency)
        {
            builder.Append(value).Append('\t').Append(count).Append('\t')
                .Append(percent.ToString("0.0", CultureInfo.InvariantCulture)).Append("%\t")
                .Append(new string('█', Math.Clamp((int)Math.Round(percent / 4), 1, 30)))
                .AppendLine();
        }

        return builder.ToString();
    }

    /// <summary>结果转置：列为字段，行为原结果的行；超过 200 行只取前 200 行。</summary>
    public string TransposeText()
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        var rows = _rows.Take(200).ToList();
        var builder = new StringBuilder();
        builder.Append("字段");
        foreach (var row in rows)
        {
            builder.Append('\t').Append('#').Append(row.Number);
        }

        builder.AppendLine();
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append(_result.Columns[column].Name);
            foreach (var row in rows)
            {
                builder.Append('\t').Append(Format(row.Current(column)).ReplaceLineEndings(" "));
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    public void GoToAdjacentNull(bool forward, bool nonNull)
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke("先定位到有结果的列");
            return;
        }

        var start = Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1);
        for (var step = 1; step <= _rows.Count; step++)
        {
            var index = forward
                ? (start + step) % _rows.Count
                : (start - step + _rows.Count * 2) % _rows.Count;
            var isNull = _rows[index].Current(column) is null or DBNull;
            if (isNull == !nonNull)
            {
                _grid.SelectedIndex = index;
                _grid.CurrentColumn = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == column);
                _grid.ScrollIntoView(_rows[index], _grid.CurrentColumn!);
                StatusRequested?.Invoke((nonNull ? "非 NULL" : "NULL") + "：第 " + _rows[index].Number + " 行");
                return;
            }
        }

        StatusRequested?.Invoke(nonNull ? "当前列没有非 NULL 值" : "当前列没有 NULL 值");
    }

    public void GoToColumnEdge(bool last)
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke("先定位到有结果的列");
            return;
        }

        var index = last ? _rows.Count - 1 : 0;
        _grid.SelectedIndex = index;
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == column);
        _grid.ScrollIntoView(_rows[index], _grid.CurrentColumn!);
        StatusRequested?.Invoke((last ? "当前列最后一个值" : "当前列第一个值") + "：第 " + _rows[index].Number + " 行");
    }

    public string UniqueValuesText()
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows
            .Select(row => Format(row.Current(column)))
            .Distinct(StringComparer.Ordinal));
    }

    public string NonNullValuesText()
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows
            .Where(row => row.Current(column) is not null and not DBNull)
            .Select(row => Format(row.Current(column))));
    }

    public string NullRowNumbersText()
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            return string.Empty;
        }

        return string.Join(", ", _rows
            .Where(row => row.Current(column) is null or DBNull)
            .Select(row => row.Number));
    }

    private void FilterCurrentValue(bool exclude)
    {
        if (!TryGetCurrentCell(out var column, out var value) || CurrentOutputColumn < 0)
        {
            StatusRequested?.Invoke("先定位到有结果的单元格");
            return;
        }

        var text = Format(value);
        var all = _result is null || CurrentOutputColumn >= _result.Columns.Count
            ? new[] { text }
            : _result.Rows.Select(row => Format(row[CurrentOutputColumn]))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        var allowed = exclude
            ? all.Where(item => !string.Equals(item, text, StringComparison.Ordinal))
            : new[] { text };
        SetValueFilter(CurrentOutputColumn, allowed);
        StatusRequested?.Invoke((exclude ? "已排除 " : "只保留 ") + column + " = " + text);
    }

    private void ClearCurrentColumnFilter()
    {
        var index = CurrentColumnIndex;
        if (index < 0 || !HasValueFilter(index))
        {
            StatusRequested?.Invoke("当前列没有筛选");
            return;
        }

        SetValueFilter(index, null);
        StatusRequested?.Invoke("已清除当前列筛选");
    }

    private void ClearAllFilters()
    {
        if (_valueFilters.Count == 0 && _filter.Length == 0)
        {
            StatusRequested?.Invoke("没有筛选");
            return;
        }

        _valueFilters.Clear();
        _columnConditions.Clear();
        _filter = string.Empty;
        RebuildRows();
        foreach (var hook in _filterHooks)
        {
            hook();
        }

        FilterChanged?.Invoke();
        StatusRequested?.Invoke("已清除全部筛选");
    }

    private void GoToEdgeRow(bool last)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var index = last ? _rows.Count - 1 : 0;
        _grid.SelectedIndex = index;
        _grid.ScrollIntoView(_rows[index], null);
    }

    private void SelectCurrentColumn()
    {
        if (_rows.Count == 0 || CurrentColumnIndex < 0)
        {
            return;
        }

        _grid.SelectedItems.Clear();
        foreach (var row in _rows)
        {
            _grid.SelectedItems.Add(row);
        }

        _grid.CurrentColumn = _grid.Columns[CurrentColumnIndex];
        UpdateAggregation();
    }

    private string CurrentCellCoordinate()
    {
        if (!TryGetCurrentCell(out var column, out _) || CurrentRowNumber <= 0)
        {
            return string.Empty;
        }

        return column + "[" + CurrentRowNumber + "]";
    }

    private string CurrentColumnDefinition()
    {
        var index = CurrentColumnIndex;
        var result = _result;
        if (result is null || index < 0 || index >= result.Columns.Count)
        {
            return string.Empty;
        }

        var info = result.Columns[index];
        return QuoteIdentifier(info.Name) + " " + info.TypeName + (info.Nullable ? " null" : " not null");
    }

    private static string QuoteIdentifier(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private IReadOnlyList<(string Title, Func<string> Format)> ExtendedFormats()
    {
        return new (string, Func<string>)[]
        {
            ("XML 表格", XmlTable),            ("YAML 表格", YamlTable),
            ("JSON Lines", JsonLines),
            ("HTML 列表", HtmlList),
            ("Markdown 列表", MarkdownList),
            ("CSV（无表头）", CsvWithoutHeader),
            ("TSV（无表头）", TsvWithoutHeader),
            ("固定宽度", FixedWidth),
            ("SQL SELECT 列表", SqlSelectList),
            ("SQL 引号 SELECT 列表", SqlQuotedSelectList),
            ("当前行 key=value", CurrentRowKeyValue),
            ("当前行 XML", CurrentRowXml),
            ("当前列 JSON 数组", CurrentColumnJson),
            ("当前列逗号引号", CurrentColumnCommaQuoted),
            ("当前列换行引号", CurrentColumnLineQuoted),
            ("当前列长度统计", CurrentColumnLengthStats),
            ("当前列 NULL 数", CurrentColumnNullCount),
            ("当前列去重数", CurrentColumnDistinctCount),
            ("列定义表", ColumnDefinitionTable),
            ("当前单元格长度", CurrentCellLength),
            ("当前列统计 JSON", CurrentColumnStatsJson),
            ("当前行 YAML", CurrentRowYaml),
            ("当前行 HTML", CurrentRowHtml),
            ("结果摘要", ResultSummary),
            ("结果 schema JSON", ResultSchemaJson),
        }.Concat(ExtraFormats()).Concat(MoreFormats()).ToArray();
    }

    private static string XmlEscape(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&apos;", StringComparison.Ordinal);

    private static string YamlQuote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal) + "\"";

    private DataRow? CurrentRow()
    {
        var index = _grid.SelectedIndex;
        return index >= 0 && index < _rows.Count ? _rows[index] : null;
    }

    private int CurrentColumn()
    {
        var index = CurrentColumnIndex;
        return index >= 0 && _result is not null && index < _result.Columns.Count ? index : 0;
    }

    private string CellText(DataRow row, int column) => column < row.Values.Length ? Format(row.Current(column)) : string.Empty;

    private string XmlTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<table>\n");
        builder.Append("  <columns>").Append(string.Join(",", ColumnNames.Select(name => "<column>" + XmlEscape(name) + "</column>"))).AppendLine("</columns>");
        foreach (var row in _rows)
        {
            builder.Append("  <row>");
            for (var column = 0; column < _result.Columns.Count; column++)
            {
                builder.Append("<c>").Append(XmlEscape(CellText(row, column))).Append("</c>");
            }

            builder.AppendLine("</row>");
        }

        builder.Append("</table>");
        return builder.ToString();
    }

    private string YamlTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("columns:\n");
        foreach (var column in ColumnNames)
        {
            builder.Append("  - ").AppendLine(YamlQuote(column));
        }

        builder.AppendLine("rows:");
        foreach (var row in _rows)
        {
            builder.AppendLine("  -");
            for (var column = 0; column < _result.Columns.Count; column++)
            {
                builder.Append("    ").Append(ColumnNames[column]).Append(": ").AppendLine(YamlQuote(CellText(row, column)));
            }
        }

        return builder.ToString();
    }

    private string JsonLines()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var lines = _rows.Select(row =>
        {
            var pairs = Enumerable.Range(0, _result.Columns.Count)
                .Select(column => JsonProperty(_result.Columns[column].Name) + ":" + JsonValue(row.Current(column)));
            return "{" + string.Join(",", pairs) + "}";
        });
        return string.Join(Environment.NewLine, lines);
    }

    private string HtmlList()
    {
        var builder = new StringBuilder("<ul>\n");
        foreach (var row in _rows)
        {
            builder.Append("  <li>").Append(XmlEscape(string.Join(" | ", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column))))).AppendLine("</li>");
        }

        builder.Append("</ul>");
        return builder.ToString();
    }

    private string MarkdownList()
    {
        var builder = new StringBuilder();
        foreach (var row in _rows)
        {
            builder.Append("- ").AppendLine(string.Join(" | ", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column))));
        }

        return builder.ToString();
    }

    private string CsvWithoutHeader()
    {
        var builder = new StringBuilder();
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join(",", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CsvField(CellText(row, column)))));
        }

        return builder.ToString();
    }

    private string TsvWithoutHeader()
    {
        var builder = new StringBuilder();
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join("\t", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column))));
        }

        return builder.ToString();
    }

    private string FixedWidth()
    {
        var rows = _rows.Select(row => Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column)).ToArray()).ToArray();
        if (rows.Length == 0)
        {
            return string.Empty;
        }

        var widths = Enumerable.Range(0, rows[0].Length)
            .Select(column => rows.Max(values => values[column].Length))
            .ToArray();
        var builder = new StringBuilder();
        foreach (var values in rows)
        {
            builder.AppendLine(string.Join("  ", values.Select((value, column) => value.PadRight(widths[column]))));
        }

        return builder.ToString();
    }

    private string SqlSelectList()
    {
        var names = ColumnNames;
        var lines = new List<string>(names.Count);
        for (var index = 0; index < names.Count; index++)
        {
            lines.Add(index == names.Count - 1 ? names[index] : names[index] + ",");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private string SqlQuotedSelectList() =>
        string.Join("," + Environment.NewLine, ColumnNames.Select(QuoteIdentifier));

    private string CurrentRowKeyValue()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine,
            Enumerable.Range(0, _result.Columns.Count)
                .Select(column => _result.Columns[column].Name + " = " + CellText(row, column)));
    }

    private string CurrentRowXml()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<row>\n");
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append("  <c name=\"").Append(XmlEscape(_result.Columns[column].Name)).Append("\">")
                .Append(XmlEscape(CellText(row, column))).AppendLine("</c>");
        }

        builder.Append("</row>");
        return builder.ToString();
    }

    private string CurrentColumnJson()
    {
        var column = CurrentColumn();
        var values = _rows.Select(row => JsonValue(row.Current(column)));
        return "[" + string.Join(",", values) + "]";
    }

    private string CurrentColumnCommaQuoted()
    {
        var column = CurrentColumn();
        return string.Join(", ", _rows.Select(row => "'" + CellText(row, column).Replace("'", "''", StringComparison.Ordinal) + "'"));
    }

    private string CurrentColumnLineQuoted()
    {
        var column = CurrentColumn();
        return string.Join(Environment.NewLine, _rows.Select(row => "'" + CellText(row, column).Replace("'", "''", StringComparison.Ordinal) + "'"));
    }

    private string CurrentColumnLengthStats()
    {
        var column = CurrentColumn();
        var lengths = _rows.Select(row => CellText(row, column).Length).ToArray();
        if (lengths.Length == 0)
        {
            return string.Empty;
        }

        return "count=" + lengths.Length + " min=" + lengths.Min() + " max=" + lengths.Max() +
               " avg=" + lengths.Average().ToString("0.##", CultureInfo.InvariantCulture);
    }

    private string CurrentColumnNullCount()
    {
        var column = CurrentColumn();
        return _rows.Count(row => row.Current(column) is null or DBNull).ToString(CultureInfo.InvariantCulture);
    }

    private string CurrentColumnDistinctCount()
    {
        var column = CurrentColumn();
        return _rows.Select(row => CellText(row, column)).Distinct(StringComparer.Ordinal).Count().ToString(CultureInfo.InvariantCulture);
    }

    private string ColumnDefinitionTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("name\ttype\tnullable\n");
        foreach (var column in _result.Columns)
        {
            builder.Append(column.Name).Append('\t').Append(column.TypeName).Append('\t').AppendLine(column.Nullable ? "null" : "not null");
        }

        return builder.ToString();
    }

    private string CurrentCellLength()
    {
        var row = CurrentRow();
        return row is null ? "0" : CellText(row, CurrentColumn()).Length.ToString(CultureInfo.InvariantCulture);
    }

    private string CurrentColumnStatsJson()
    {
        var column = CurrentColumn();
        var values = _rows.Select(row => row.Current(column)).ToArray();
        return "{\"count\":" + values.Length +
               ",\"nulls\":" + values.Count(static value => value is null or DBNull) +
               ",\"distinct\":" + _rows.Select(row => CellText(row, column)).Distinct(StringComparer.Ordinal).Count() +
               "}";
    }

    private string CurrentRowYaml()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append(_result.Columns[column].Name).Append(": ").AppendLine(YamlQuote(CellText(row, column)));
        }

        return builder.ToString();
    }

    private string CurrentRowHtml()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<tr>");
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append("<td>").Append(XmlEscape(CellText(row, column))).Append("</td>");
        }

        builder.Append("</tr>");
        return builder.ToString();
    }

    private string ResultSummary() =>
        "rows=" + _rows.Count + " columns=" + ColumnNames.Count + " total=" + (_result?.Rows.Count ?? 0);

    private string ResultSchemaJson()
    {
        if (_result is null)
        {
            return "[]";
        }

        var columns = _result.Columns.Select(column =>
            "{\"name\":" + JsonString(column.Name) +
            ",\"type\":" + JsonString(column.TypeName) +
            ",\"nullable\":" + (column.Nullable ? "true" : "false") +
            ",\"primaryKey\":" + (column.IsPrimaryKey ? "true" : "false") + "}");
        return "[" + string.Join(",", columns) + "]";
    }

    private static string JsonProperty(string name) => JsonString(name) + ":";


    private void SortCurrentColumn(bool descending)
    {
        var column = CurrentColumnIndex;
        if (column >= 0)
        {
            SortDirectionRequested?.Invoke(column, descending);
        }
    }

    private void RevertAllEdits()
    {
        var count = EditCount;
        if (count == 0)
        {
            StatusRequested?.Invoke("没有待提交的改动");
            return;
        }

        ClearEdits();
        StatusRequested?.Invoke("已撤销全部 " + count + " 处改动");
    }

    private void InsertRandomUuid()
    {
        if (!Editable)
        {
            StatusRequested?.Invoke("当前结果不可编辑");
            return;
        }

        SetCurrentCellValue(Guid.NewGuid().ToString(), "已插入随机 UUID，待提交");
    }

    private void ReportRowCount()
    {
        if (_result is null)
        {
            StatusRequested?.Invoke("还没有结果集");
            return;
        }

        StatusRequested?.Invoke(
            "结果共 " + _result.Rows.Count + " 行 · 当前显示 " + _rows.Count + " 行 · 待提交 " + EditCount + " 格");
    }

    private void ToggleAggregation()
    {
        AggregationVisible = !AggregationVisible;
        StatusRequested?.Invoke(AggregationVisible ? "已显示聚合条" : "已隐藏聚合条");
    }

    private async Task CopyAggregationAsync()
    {
        if (!AggregationVisible)
        {
            StatusRequested?.Invoke("聚合条未显示，先显示再复制");
            return;
        }

        var text = _aggregateText.Text ?? string.Empty;
        if (text.Length == 0)
        {
            StatusRequested?.Invoke("聚合条没有内容");
            return;
        }

        var ok = TopLevel.GetTopLevel(this) is Window owner && await ClipboardText.SetAsync(owner, text);
        StatusRequested?.Invoke(ok ? "已复制聚合结果" : "剪贴板不可用");
    }

    /// <summary>Console.TableResult.CopyAggregator.Settings：把聚合条当前的口径抄成一行文本。</summary>
    private async Task CopyAggregatorSettingsAsync()
    {
        var scope = _aggregateAllColumns
            ? "columns=all"
            : "columns=" + (CurrentColumnIndex >= 0 && _result is not null && CurrentColumnIndex < _result.Columns.Count
                ? _result.Columns[CurrentColumnIndex].Name
                : "none");
        var text = "aggregate: " + scope + "; functions=count,distinct,sum,avg,min,max; scope=" +
                   (_grid.SelectedItems?.Count > 0 ? "selected" : "visible");
        var ok = TopLevel.GetTopLevel(this) is Window owner && await ClipboardText.SetAsync(owner, text);
        StatusRequested?.Invoke(ok ? "已复制聚合设置" : "剪贴板不可用");
    }

    private void HideCurrentColumn()
    {
        var column = CurrentColumnIndex;
        if (column >= 0)
        {
            SetColumnVisible(column, false);
            StatusRequested?.Invoke("已隐藏当前列");
        }
    }

    /// <summary>只留当前列，其余全隐；列头和值都还在，随时能全部显示回来。</summary>
    private void HideOtherColumns()
    {
        var keep = CurrentColumnIndex;
        if (keep < 0)
        {
            StatusRequested?.Invoke("先选中要保留的列");
            return;
        }

        var hidden = 0;
        foreach (var column in _grid.Columns)
        {
            if (column.Tag is int index && index != keep && column.IsVisible)
            {
                column.IsVisible = false;
                hidden++;
            }
        }

        StatusRequested?.Invoke(hidden == 0 ? "已只剩当前列" : "已隐藏其他 " + hidden + " 列");
    }

    private void FilterByCurrentCell()
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        var value = SelectedValue(column);
        SetValueFilter(column, new[] { Format(value) });
        StatusRequested?.Invoke("只显示 " + ColumnNameAt(column) + " = " + Format(value));
    }

    /// <summary>Distinct 值计数窗：双击某个值就把本页过滤到该值。</summary>
    private async Task ShowGroupSummaryAsync()
    {
        var column = CurrentColumnIndex;
        if (column < 0 || _result is null)
        {
            StatusRequested?.Invoke("先选中要分组的列");
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var groups = GroupSummaryForTest();
        var picked = await GridGroupWindow.ShowAsync(owner, DisplayColumnNameAt(column), groups);
        if (picked is not null)
        {
            SetValueFilter(column, new[] { picked });
            StatusRequested?.Invoke("只显示 " + ColumnNameAt(column) + " = " + picked);
        }
    }

    /// <summary>恢复列到查询返回的原始顺序；不改变可见性、别名与筛选。</summary>
    public void RestoreOriginalOrder()
    {
        if (_grid.Columns.Count == 0)
        {
            return;
        }

        var sorted = _grid.Columns
            .OrderBy(static column => column.Tag is int tag ? tag : int.MaxValue)
            .ToArray();
        for (var target = 0; target < sorted.Length; target++)
        {
            sorted[target].DisplayIndex = target;
        }

        ColumnOrderChanged?.Invoke(DisplayColumnNames);
        StatusRequested?.Invoke("已恢复列原始顺序");
    }

    /// <summary>取消当前列的固定：当前列若在固定区内，把固定区收缩到它左侧。</summary>
    public void UnpinSelectedColumn()
    {
        var current = _grid.CurrentColumn;
        if (current is null)
        {
            StatusRequested?.Invoke("先选中一列再取消固定");
            return;
        }

        if (current.DisplayIndex >= _grid.FrozenColumnCount)
        {
            StatusRequested?.Invoke("当前列本来就没有固定");
            return;
        }

        _grid.FrozenColumnCount = Math.Max(0, current.DisplayIndex);
        StatusRequested?.Invoke("已取消当前列固定");
    }

    /// <summary>清空当前单元格的待提交改动，回到原始值；不动其他单元格。</summary>
    public bool ClearCurrentCellEdit()
    {
        var rowIndex = _grid.SelectedIndex;
        var column = CurrentOutputColumn;
        if (rowIndex < 0 || rowIndex >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return false;
        }

        var row = _rows[rowIndex];
        if (!row.Pending.Remove(column))
        {
            StatusRequested?.Invoke("当前单元格没有待提交改动");
            return false;
        }

        row.Cells[column].Refresh();
        EditsChanged?.Invoke();
        StatusRequested?.Invoke("已清空当前单元格改动");
        return true;
    }

    /// <summary>给某一列录入本地包含条件；传 null 或空串清除该列条件。</summary>
    public void SetColumnCondition(int index, string? condition)
    {
        if (_result is null || index < 0 || index >= _result.Columns.Count)
        {
            return;
        }

        var next = condition?.Trim();
        if (string.IsNullOrEmpty(next))
        {
            _columnConditions.Remove(index);
        }
        else
        {
            _columnConditions[index] = next;
        }

        RebuildRows();
        foreach (var hook in _filterHooks)
        {
            hook();
        }

        FilterChanged?.Invoke();
    }

    /// <summary>重新执行前快照列别名，重载后按下标还原。</summary>
    public IReadOnlyList<(int Index, string Alias)> AliasEntries() =>
        _aliases.Select(static pair => (pair.Key, pair.Value)).ToArray();

    /// <summary>重新执行前快照取值筛选，重载后还原。</summary>
    public IReadOnlyList<(int Index, IReadOnlyList<string> Allowed)> SnapshotValueFilters() =>
        _valueFilters
            .Select(static pair => (pair.Key, (IReadOnlyList<string>)pair.Value.ToArray()))
            .ToArray();

    /// <summary>重新执行前快照按列条件，重载后还原。</summary>
    public IReadOnlyList<(int Index, string Condition)> SnapshotColumnConditions() =>
        _columnConditions.Select(static pair => (pair.Key, pair.Value)).ToArray();

    /// <summary>把当前列及其左侧所有列冻结，横向滚动时保持可见。</summary>
    private void FreezeThroughCurrent()
    {
        var column = _grid.CurrentColumn;
        if (column is null)
        {
            StatusRequested?.Invoke("先选中一列再冻结");
            return;
        }

        _grid.FrozenColumnCount = Math.Max(0, column.DisplayIndex + 1);
        StatusRequested?.Invoke("已冻结左侧 " + _grid.FrozenColumnCount + " 列");
    }

    private void UnfreezeColumns()
    {
        _grid.FrozenColumnCount = 0;
        StatusRequested?.Invoke("已取消冻结");
    }

    private void MoveCurrentColumn(int delta)
    {
        var column = _grid.CurrentColumn;
        if (column is null)
        {
            StatusRequested?.Invoke("先选中一列再移动");
            return;
        }

        var target = column.DisplayIndex + delta;
        if (target < 0 || target >= _grid.Columns.Count)
        {
            return;
        }

        var other = _grid.Columns.FirstOrDefault(item => item.DisplayIndex == target);
        if (other is null)
        {
            return;
        }

        var current = column.DisplayIndex;
        column.DisplayIndex = target;
        other.DisplayIndex = current;
        ColumnOrderChanged?.Invoke(DisplayColumnNames);
        StatusRequested?.Invoke(delta < 0 ? "已左移当前列" : "已右移当前列");
    }

    /// <summary>清除本页排序，恢复查询返回的原始行顺序。</summary>
    public void ClearLocalSort()
    {
        if (_localSortIndex < 0)
        {
            StatusRequested?.Invoke("当前没有本地排序");
            return;
        }

        _localSortIndex = -1;
        _localSortDesc = false;
        _localSortMore.Clear();
        RebuildRows();
        FilterChanged?.Invoke();
        StatusRequested?.Invoke("已清除本地排序");
    }

    private void SetCurrentCellValue(object? value, string message)
    {
        if (!Editable)
        {
            StatusRequested?.Invoke("当前结果不可编辑");
            return;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        SetCellValue(row, column, value);
        StatusRequested?.Invoke(message);
    }

    private void RevertCurrentRow()
    {
        var index = _grid.SelectedIndex;
        if (index < 0 || index >= _rows.Count)
        {
            StatusRequested?.Invoke("先选中一行");
            return;
        }

        var row = _rows[index];
        if (row.Pending.Count == 0)
        {
            StatusRequested?.Invoke("当前行没有待提交改动");
            return;
        }

        PushUndo();
        row.Pending.Clear();
        foreach (var cell in row.Cells)
        {
            cell.Refresh();
        }

        EditsChanged?.Invoke();
        StatusRequested?.Invoke("已撤销当前行的待提交改动");
    }

    private void AutoFitColumns()
    {
        foreach (var column in _grid.Columns)
        {
            column.Width = DataGridLength.Auto;
        }

        StatusRequested?.Invoke("已按内容自动列宽");
    }

    private void ResetColumnWidths()
    {
        foreach (var column in _grid.Columns)
        {
            if (column.Tag is int index && _defaultWidths.TryGetValue(index, out var width))
            {
                column.Width = new DataGridLength(width);
            }
        }

        StatusRequested?.Invoke("已恢复默认列宽");
    }

    internal void DebugAutoFitColumns() => AutoFitColumns();

    internal void DebugSelectFirstCell()
    {
        if (_grid.Columns.Count > 0)
        {
            _grid.SelectedIndex = 0;
            _grid.CurrentColumn = _grid.Columns[0];
        }
    }

    internal void DebugOpenContextMenu()
    {
        DebugSelectFirstCell();
        _grid.ContextMenu?.Open(_grid);
    }

    internal void DebugResetColumnWidths() => ResetColumnWidths();

    internal void DebugHideCurrentColumn() => HideCurrentColumn();

    internal void DebugSortCurrentColumn(bool descending) => SortCurrentColumn(descending);

    internal string DebugColumnWidths() =>
        string.Join(",", _grid.Columns.Select(column => column.Width.DisplayValue.ToString("0.#")));

    internal string DebugVisibleColumns() =>
        _grid.Columns.Count(column => column.IsVisible) + ":" +
        string.Join("|", _grid.Columns.Select((column, index) => column.IsVisible ? index.ToString() : "-"));

    internal string DebugFirstRow() => _rows.Count == 0
        ? "empty"
        : string.Join("|", _rows[0].Values.Select(value => value?.ToString() ?? "NULL"));

    internal string DebugCopySamples()
    {
        if (_result is null || _rows.Count == 0)
        {
            return "empty";
        }

        var row = _rows[0];
        var rowText = string.Join("\t", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Format(row.Current(column))));
        var columnText = string.Join(";", _rows.Select(item => Format(item.Current(0))));
        return "ROW=" + rowText.ReplaceLineEndings("<br>") +
               " NAMES=" + string.Join("\t", ColumnNames) +
               " COL0=" + columnText.ReplaceLineEndings("<br>") +
               " MD=" + MarkdownTable().ReplaceLineEndings("<br>") +
               " CSV=" + CsvText().ReplaceLineEndings("<br>") +
               " TSV=" + TsvWithHeader().ReplaceLineEndings("<br>") +
               " HTML=" + HtmlTable().ReplaceLineEndings("<br>") +
               " JSON=" + JsonArray().ReplaceLineEndings("<br>") +
               " JSONROW=" + JsonFirstRow().ReplaceLineEndings("<br>") +
               " IN=" + CurrentColumnInList() +
               " VALUES=" + ValuesList().ReplaceLineEndings("<br>");
    }

    /// <summary>把整页都是 NULL/空串的列收起来，和 DataGrip 的“隐藏空列”一致。返回隐藏数量。</summary>
    public int HideEmptyColumns()
    {
        var result = _result;
        if (result is null || _rows.Count == 0)
        {
            return 0;
        }

        var hidden = 0;
        foreach (var column in _grid.Columns)
        {
            if (column.Tag is not int index || index < 0 || index >= result.Columns.Count)
            {
                continue;
            }

            var empty = _rows.All(row => row.Current(index) switch
            {
                null or DBNull => true,
                string text => text.Length == 0,
                _ => false,
            });
            if (empty && column.IsVisible)
            {
                column.IsVisible = false;
                hidden++;
            }
        }

        return hidden;
    }

    public void ShowAllColumns()
    {
        foreach (var column in _grid.Columns)
        {
            column.IsVisible = true;
        }
    }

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

    /// <summary>把当前列挪到最前并固定，等于 DataGrip 的 Pin 当前列。</summary>
    public bool PinCurrentColumn()
    {
        var index = CurrentOutputColumn;
        if (index < 0)
        {
            return false;
        }

        MoveColumn(index, 0);
        FreezeColumns(1);
        return true;
    }

    public void UnpinAllColumns() => FreezeColumns(0);

    /// <summary>视图分页大小；0 表示不分页。分页只换选中与滚动位置，不改结果集。</summary>
    public int PageSize { get; set; } = 100;

    public int PageCount => PageSize <= 0 || _rows.Count == 0
        ? 1
        : (_rows.Count + PageSize - 1) / PageSize;

    public int CurrentPage => PageSize <= 0 || _rows.Count == 0
        ? 1
        : Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1) / PageSize + 1;

    public bool GoToPage(int page)
    {
        if (PageSize <= 0 || _rows.Count == 0)
        {
            return false;
        }

        var target = Math.Clamp(page, 1, PageCount) - 1;
        var row = Math.Min(target * PageSize, _rows.Count - 1);
        _grid.SelectedIndex = row;
        _grid.ScrollIntoView(_rows[row], null);
        return true;
    }

    public string PageStatus() => PageSize <= 0
        ? "未分页 · 共 " + _rows.Count + " 行"
        : "第 " + CurrentPage + " / " + PageCount + " 页 · 每页 " + PageSize + " 行 · 共 " + _rows.Count + " 行";

    /// <summary>当前结果里可以画图的数值列。</summary>
    public IReadOnlyList<(int Index, string Name)> NumericColumns()
    {
        if (_result is null)
        {
            return Array.Empty<(int, string)>();
        }

        var list = new List<(int, string)>();
        for (var index = 0; index < _result.Columns.Count; index++)
        {
            if (IsNumericColumn(_result, index))
            {
                list.Add((index, _result.Columns[index].Name));
            }
        }

        return list;
    }

    /// <summary>按当前可见行取某列数值，跳过 NULL 与非数值；最多取 limit 条。</summary>
    public IReadOnlyList<(string Label, double Value)> ChartBars(int column, int limit = 30)
    {
        var bars = new List<(string, double)>();
        if (_result is null || column < 0 || column >= _result.Columns.Count)
        {
            return bars;
        }

        foreach (var row in _rows)
        {
            if (bars.Count >= limit)
            {
                break;
            }

            var value = row.Current(column);
            if (value is null || value is DBNull)
            {
                continue;
            }

            try
            {
                bars.Add((row.Number.ToString(CultureInfo.InvariantCulture), System.Convert.ToDouble(value, CultureInfo.InvariantCulture)));
            }
            catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException)
            {
                // 非数值单元格不参与图表
            }
        }

        return bars;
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
            if (!Passes(values, tokens) || !PassesColumnFilters(values) || !PassesColumnConditions(values))
            {
                continue;
            }

            ordered.Add((i + 1, values));
        }

        if (_localSortIndex >= 0)
        {
            var sorts = new List<(int Index, bool Desc)> { (_localSortIndex, _localSortDesc) };
            sorts.AddRange(_localSortMore);
            ordered.Sort((left, right) =>
            {
                foreach (var (index, desc) in sorts)
                {
                    var a = index < left.Values.Length ? left.Values[index] : null;
                    var b = index < right.Values.Length ? right.Values[index] : null;
                    var compared = CompareValues(a, b);
                    if (compared != 0)
                    {
                        return desc ? -compared : compared;
                    }
                }

                return left.Number.CompareTo(right.Number);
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

        UpdateAggregation();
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

        PushUndo();
        row.Pending[column] = value;
        row.Cells[column].Refresh();
        EditsChanged?.Invoke();
    }

    /// <summary>撤销/重做只回滚界面里待提交的改动，不碰数据库。</summary>
    public bool CanUndo => _undoStack.Count > 0;

    public bool CanRedo => _redoStack.Count > 0;

    public void Undo()
    {
        if (_undoStack.Count == 0)
        {
            return;
        }

        _redoStack.Push(Snapshot());
        Restore(_undoStack.Pop());
    }

    public void Redo()
    {
        if (_redoStack.Count == 0)
        {
            return;
        }

        _undoStack.Push(Snapshot());
        Restore(_redoStack.Pop());
    }

    private Dictionary<DataRow, Dictionary<int, object?>> Snapshot() =>
        _rows.Where(static row => row.Pending.Count > 0)
             .ToDictionary(static row => row, static row => new Dictionary<int, object?>(row.Pending));

    private void PushUndo()
    {
        _undoStack.Push(Snapshot());
        _redoStack.Clear();
    }

    private void Restore(Dictionary<DataRow, Dictionary<int, object?>> snapshot)
    {
        foreach (var row in _rows)
        {
            row.Pending.Clear();
            if (snapshot.TryGetValue(row, out var pending))
            {
                foreach (var pair in pending)
                {
                    row.Pending[pair.Key] = pair.Value;
                }
            }

            foreach (var cell in row.Cells)
            {
                cell.Refresh();
            }
        }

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

        _undoStack.Clear();
        _redoStack.Clear();
        EditsChanged?.Invoke();
    }

    public IEnumerable<(object?[] Row, IReadOnlyDictionary<int, object?> Cells)> PendingEdits() =>
        _rows.Where(static row => row.Pending.Count > 0)
             .Select(static row => (row.Values, (IReadOnlyDictionary<int, object?>)row.Pending));

    public object? OriginalValue(object?[] row, int column) =>
        column >= 0 && column < row.Length ? row[column] : null;

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        // 行头只保留行号；DataGrip 没有把复选框塞进表格行头。
        if (e.Row.DataContext is DataRow row)
        {
            e.Row.Header = new TextBlock
            {
                Text = row.Number.ToString(CultureInfo.InvariantCulture),
                FontSize = 11,
                Foreground = Palette.RowNumber,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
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

        PushUndo();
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

    private static Control BuildCell(DataRow row, int index, bool numeric)
    {
        var cell = row.Cells[index];
        // 数据用等宽字体是取数工具的排版约定，不算控件参数；字号、内边距吃库的默认值
        var text = new TextBlock
        {
            FontFamily = MonoFamily,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Text = cell.Text,
            Foreground = cell.Brush,
        };

        // 未提交的单元格左上角一小块绿色角标，和 DataGrip 的未提交标记一致
        var marker = new Border
        {
            Width = 5,
            Height = 2,
            Background = EditBrush,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsVisible = cell.Edited,
        };

        // 模板内直接订阅单元格状态，避免反射 Binding 在 NativeAOT 下失效
        void Sync(object? sender, PropertyChangedEventArgs args)
        {
            text.Text = cell.Text;
            text.Foreground = cell.Brush;
            marker.IsVisible = cell.Edited;
        }

        cell.PropertyChanged += Sync;
        text.DetachedFromVisualTree += (_, _) => cell.PropertyChanged -= Sync;

        return new AvaloniaGrid { Children = { text, marker } };
    }

    /// <summary>按列类型给的编辑器：布尔给三态下拉，日期给日历，其余仍是可直接键入的文本框。</summary>
    private Control BuildEditor(DataRow row, int index, DataKind kind) => new CellValueEditor(this, row, index, kind);

    /// <summary>单元格编辑器。选中项与键入值都落到 Text，提交时按列类型再校验一次形状。</summary>
    private sealed class CellValueEditor : UserControl
    {
        private readonly TextBox? _box;
        private readonly ComboBox? _combo;
        private readonly CalendarDatePicker? _calendar;
        private readonly string? _typeName;

        public CellValueEditor(ResultGridView owner, DataRow row, int index, DataKind kind)
        {
            var cell = row.Cells[index];
            _typeName = owner._result is { } result && index < result.Columns.Count
                ? result.Columns[index].TypeName
                : null;
            var shape = ValueRules.Classify(_typeName);

            if (kind == DataKind.Bool)
            {
                _combo = new ComboBox
                {
                    ItemsSource = new[] { "true", "false", "NULL" },
                    SelectedItem = cell.Text,
                };
                Content = _combo;
                SyncCombo(cell);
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
                Text = cell.Text,
            };
            _box.TextChanged += (_, _) =>
            {
                var problem = ValueRules.Validate(_typeName, _box.Text ?? string.Empty);
                _box.BorderBrush = problem is null ? Palette.Border : Palette.Error;
                ToolTip.SetTip(_box, problem ?? ValueRules.Example(shape));
            };
            Content = _box;
            SyncBox(cell);
        }

        private void SyncCombo(Cell cell)
        {
            void Sync(object? sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(Cell.Text) && _combo is not null)
                {
                    _combo.SelectedItem = cell.Text;
                }
            }

            cell.PropertyChanged += Sync;
            DetachedFromVisualTree += (_, _) => cell.PropertyChanged -= Sync;
        }

        private void SyncBox(Cell cell)
        {
            void Sync(object? sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(Cell.Text) && _box is not null && _box.Text != cell.Text)
                {
                    _box.Text = cell.Text;
                }
            }

            cell.PropertyChanged += Sync;
            DetachedFromVisualTree += (_, _) => cell.PropertyChanged -= Sync;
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







