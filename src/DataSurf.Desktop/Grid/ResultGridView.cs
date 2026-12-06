using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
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

namespace DataSurf.Desktop.Grid;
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

    public event Action? GoToRowRequested;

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

    internal string DebugMultiSort()
    {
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

    internal string DebugGroupSummary()
    {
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

    internal GridGroupWindow.Group[] GroupSummaryForTest()
    {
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

    public int ColumnCount => _result?.Columns.Count ?? 0;

    /// <summary>表数据页的目标表元数据；查询结果格为空，生成 DML 时回退到外壳状态。</summary>
    public IReadOnlyList<ColumnInfo> TargetColumns { get; set; } = Array.Empty<ColumnInfo>();

    public string TargetSchema { get; set; } = string.Empty;

    public string TargetTable { get; set; } = string.Empty;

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

    internal void DebugSortCurrentColumn(bool descending) => SortCurrentColumn(descending);

    internal string DebugFirstRow() => _rows.Count == 0
        ? "empty"
        : string.Join("|", _rows[0].Values.Select(value => value?.ToString() ?? "NULL"));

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

    private enum DataKind
    {
        Text,
        Numeric,
        Bool,
        Temporal,
    }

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
