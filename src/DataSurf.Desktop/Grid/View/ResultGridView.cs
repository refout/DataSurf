using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Settings;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;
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

    /// <summary>表头行高基数（DIP）；缩放时乘系数，不在样式里另写一份。</summary>
    internal const double BaseHeaderHeight = 26;

    /// <summary>聚合浮层收起时的固定高度（DIP）：必须为 0，不能留占位横带。</summary>
    internal const double AggregateBarHiddenHeight = 0;

    /// <summary>聚合浮层展开后的最小高度（DIP）；仅启用时生效。</summary>
    internal const double AggregateBarShownMinHeight = 26;

    /// <summary>当前 IDE 缩放百分比；外壳启动与改设置时落这个静态口径，新建网格与重排都按它换算。</summary>
    public static int ZoomPercent { get; set; } = UiScale.DefaultPercent;

    /// <summary>数据行高 = 密度行高 × 缩放系数。</summary>
    internal static double EffectiveRowHeight => UiScale.Apply(RowHeight, ZoomPercent);

    /// <summary>表头行高 = 表头基数 × 缩放系数。</summary>
    internal static double EffectiveHeaderHeight => UiScale.Apply(BaseHeaderHeight, ZoomPercent);

    /// <summary>时间列的显示时区；为空按系统时区。</summary>
    public static TimeZoneInfo? DisplayTimeZone { get; set; }

    /// <summary>导出菜单里排第一并标“默认”的格式。</summary>
    public static string DefaultExportFormat { get; set; } = "csv";

    /// <summary>日期时间 / 时间戳等六类显示格式；默认口径与改造前网格硬编码一致。</summary>
    public static TemporalFormats TemporalFormats { get; set; } = TemporalFormats.Default;

    private readonly DataGrid _grid = new();
    private ObservableCollection<DataRow> _rows = new();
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
        Text = Ui.T("Grid Aggregate Bar Label"),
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
    private PredicateExpression _expression = PredicateExpression.NonPredicate;
    private bool _filtersEnabled = true;
    private readonly Stack<Dictionary<DataRow, Dictionary<int, object?>>> _undoStack = new();
    private readonly Stack<Dictionary<DataRow, Dictionary<int, object?>>> _redoStack = new();
    private readonly Dictionary<int, double> _defaultWidths = new();
    private readonly Dictionary<int, string> _aliases = new();

    private Border? _orderBar;
    private TextBox? _orderBarInput;
    private Button? _orderClear;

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
        _grid.RowHeight = EffectiveRowHeight;
        _grid.ColumnHeaderHeight = EffectiveHeaderHeight;
        _grid.RowHeaderWidth = 44;
        _grid.GridLinesVisibility = DataGridGridLinesVisibility.All;
        _grid.HorizontalGridLinesBrush = Palette.Border;
        _grid.VerticalGridLinesBrush = Palette.Border;
        _grid.FontSize = UiScale.Apply(CellFontSize, ZoomPercent);
        _grid.ItemsSource = _rows;
        _grid.CellEditEnding += OnCellEditEnding;
        _grid.LoadingRow += OnLoadingRow;
        InitializeRowState();
        _grid.ContextMenu = BuildContextMenu();
        _grid.ContextMenu.Opened += OnP3MenuOpened;
        WireP3KeyHooks();
        _grid.CanUserReorderColumns = true;
        // 排序由列头自己回库发 ORDER BY，DataGrid 内置排序只会在本页重排，会和服务器结果打架。
        // 关掉后列头里的筛选按钮也不会再被表头的排序手势截走。
        _grid.CanUserSortColumns = false;
        _grid.ColumnReordered += (_, _) => ColumnOrderChanged?.Invoke(DisplayColumnNames);
        _grid.AddHandler(InputElement.DoubleTappedEvent, OnGridDoubleTapped, RoutingStrategies.Bubble);
        _grid.AddHandler(InputElement.PointerPressedEvent, OnGridPointerPressed, RoutingStrategies.Tunnel);
        _grid.AddHandler(InputElement.KeyDownEvent, OnGridKeyDown, RoutingStrategies.Tunnel);
        _grid.AddHandler(InputElement.KeyDownEvent, OnManageColumnsKeyDown, RoutingStrategies.Tunnel);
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
        _grid.Styles.Add(new Style(x => x.OfType<DataGridCell>().Class(ColumnSelectionSpec.Class))
        {
            Setters = { new Setter(DataGridCell.BackgroundProperty, ColumnSelectedBrush()) },
        });
        _grid.Styles.Add(new Style(x => x.OfType<DataGridColumnHeader>().Class(ColumnSelectionSpec.Class))
        {
            Setters = { new Setter(DataGridColumnHeader.BackgroundProperty, ColumnSelectedHeaderBrush()) },
        });

        _grid.SelectionChanged += (_, _) =>
        {
            UpdateAggregation();
            EmitSummary();
            ApplyColumnHighlight();
        };

        // 聚合视图是可选浮层：未启用时高度为 0、不占底部 Dock 槽位，网格占满结果区；
        // 启用后才贴网格底部浮出，关闭后高度立即归零，不留占位横带。
        _aggregateBar = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            IsVisible = false,
            Height = AggregateBarHiddenHeight,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Bottom,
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
        _orderBar = BuildOrderBar();
        DockPanel.SetDock(_orderBar, Dock.Top);
        content.Children.Add(_orderBar);
        var pagingStrip = BuildPagingToolbarStrip();
        DockPanel.SetDock(pagingStrip, Dock.Top);
        content.Children.Add(pagingStrip);
        var hostGrid = new AvaloniaGrid { Children = { _grid, _empty, _aggregateBar } };
        AttachPagingBar(hostGrid);
        content.Children.Add(hostGrid);
        Content = content;
    }

    /// <summary>右键「复制为 INSERT」。</summary>
    /// <summary>设置页改完行高/字号或 IDE 缩放后，把当前网格按新口径重排一次；不重建数据。</summary>
    public void ApplyDensity()
    {
        _grid.RowHeight = EffectiveRowHeight;
        _grid.ColumnHeaderHeight = EffectiveHeaderHeight;
        _grid.FontSize = UiScale.Apply(CellFontSize, ZoomPercent);
    }

    /// <summary>工具窗激活：把焦点交给底层结果网格。</summary>
    internal void FocusGrid() => _grid.Focus();

    /// <summary>右键「查看大对象」，参数是列名与单元格原值。</summary>
    public event Action<string, object?>? InspectRequested;

    /// <summary>复制为语句：模式 + 选中行 + 选中列名。</summary>
    public event Action<string, IReadOnlyList<int>, IReadOnlyList<string>>? CopySqlRequested;

    /// <summary>右键能选“复制为”；没有主键时 UPDATE 灰着并给出原因。</summary>
    public bool UpdateCopyEnabled { get; set; } = true;

    public string UpdateCopyHint { get; set; } = Ui.T("Grid Update Copy Needs Primary Key");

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

    public event Action? GoToRowRequested;

    /// <summary>右键“删除选中行”：按主键定位并执行 DELETE，交外壳走确认与提交链路。</summary>
    public event Action? DeleteRowsRequested;

    /// <summary>右键“查看 DDL”：按当前结果的目标表打开 DDL 预览。</summary>
    public event Action? ShowDdlRequested;

    /// <summary>右键导出结果，交给外壳写文件。</summary>
    public event Action<string>? ExportRequested;

    /// <summary>复制、列宽这类轻动作的状态提示，交给外壳统一显示。</summary>
    public event Action<string>? StatusRequested;

    /// <summary>选中范围的 SUM/单元/行摘要，交给外壳显示在状态栏右侧。</summary>
    public event Action<string>? SummaryRequested;

    /// <summary>排序方向请求；第三个参数标识触发来源，仅 Alt+单击允许同列翻转。</summary>
    public event Action<int, bool, SortTriggerKind>? SortDirectionRequested;

    /// <summary>清除全部回库排序；外壳据此重跑不带 ORDER BY 的原语句。</summary>
    public event Action? ClearSortRequested;

    /// <summary>当前回库排序，列头据此显示方向箭头；多键排序时在箭头右侧挂 1/2 级别号。</summary>
    public IReadOnlyList<(string Column, bool Descending)> SortOrders { get; set; } =
        Array.Empty<(string Column, bool Descending)>();

    /// <summary>
    /// 按列名查当前排序：返回方向与级别号；单键排序时级别号为 null（只画箭头），未排序返回 null。
    /// 级别号口径由 <see cref="SortOrderList.LevelNumber"/> 统一给出，界面层不再自行判断是否画数字。
    /// </summary>
    internal (bool Descending, int? Level)? SortOrderFor(string columnName)
    {
        for (var i = 0; i < SortOrders.Count; i++)
        {
            if (SortOrders[i].Column.Equals(columnName, StringComparison.OrdinalIgnoreCase))
            {
                return (SortOrders[i].Descending, SortOrderList.LevelNumber(SortOrders, i));
            }
        }

        return null;
    }

    /// <summary>本地筛选变化，外壳据此刷新“本页命中”数字。</summary>
    public event Action? FilterChanged;

    /// <summary>右键“按列条件筛选”：外壳弹输入框，拿到条件后回写 SetColumnCondition。</summary>
    public event Action<int>? ColumnConditionRequested;

    /// <summary>拖动列头后把新顺序交出去，数据页据此记住布局。</summary>
    public event Action<IReadOnlyList<string>>? ColumnOrderChanged;

    private readonly Dictionary<int, HashSet<string>> _valueFilters = new();
    private readonly List<Action> _filterHooks = new();
    private readonly List<Button> _headerFilters = new();
    private readonly List<Button> _headerSortSlots = new();
    private readonly List<TextBlock> _headerGlyphs = new();
    private readonly List<TextBlock> _headerLabels = new();
    private int _localSortIndex = -1;
    private bool _localSortDesc;
    private readonly List<(int Index, bool Desc)> _localSortMore = new();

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

    /// <summary>请求外壳重新执行产生当前结果的查询（Reload 动作）。</summary>
    public event Action? ReloadRequested;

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

    /// <summary>按可见行下标取原始行值；越界返回空数组。</summary>
    public object?[] RowValuesAt(int viewRow) =>
        viewRow >= 0 && viewRow < _rows.Count ? _rows[viewRow].Values : Array.Empty<object?>();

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
        _grid.ItemsSource = null;
        try
        {
            _result = result;

            _filterHooks.Clear();
            _headerFilters.Clear();
            _headerSortSlots.Clear();
            _headerGlyphs.Clear();
            _headerLabels.Clear();
            _defaultWidths.Clear();
            _aliases.Clear();
            _markers.Clear();
            _clones.Clear();
            _columnConditions.Clear();
            _displayTypeOverrides.Clear();
            _filterModes.Clear();
            // 换一整份新集合而不是就地 Clear+Add：旧集合可能仍被 DataGrid 订阅，
            // 逐行 Add 会把 10 万次集合变更送到网格布局，首次装载会拖到数十秒。
            _rows = new ObservableCollection<DataRow>();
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
                RefreshOrderBar();
                return;
            }

            if (result.Columns.Count == 0)
            {
                var text = result.AffectedRows > 0
                    ? "影响行数 " + result.AffectedRows
                    : result.Message ?? "语句已执行";
                ShowEmpty(text + " · " + result.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + " ms");
                UpdateAggregation();
                RefreshOrderBar();
                return;
            }

            _empty.IsVisible = false;
            _grid.IsVisible = true;

            for (var i = 0; i < result.Columns.Count; i++)
            {
                var index = i;
                var numeric = IsNumericColumn(result, index);
                var kind = KindOf(result, index);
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
                    CellTemplate = new FuncDataTemplate<DataRow>(
                        (row, _) => row is null ? new Panel() : BuildCell(row, index, numeric, kind == DataKind.Bool), true),
                    CellEditingTemplate = new FuncDataTemplate<DataRow>(
                        (row, _) => row is null
                            ? new Panel()
                            : BuildEditor(row, index, index < _kinds.Length ? _kinds[index] : DataKind.Text),
                        true),
                };
                _grid.Columns.Add(column);
            }

            var typeNames = ColumnTypeNames(result);
            for (var i = 0; i < result.Rows.Count; i++)
            {
                _rows.Add(new DataRow(this, result.Rows[i], i + 1, result.Columns.Count, typeNames));
            }

            if (HasLocalView)
            {
                RebuildRows();
            }

            UpdateAggregation();
            RefreshRowCountPill();
            RefreshPagingStatus();
            EmitSummary();
            RefreshOrderBar();
            ApplyColumnHighlight();
        }
        finally
        {
            _suppressEdit = false;
            _grid.ItemsSource = _rows;
        }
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

    public int ColumnCount => _result?.Columns.Count ?? 0;

    /// <summary>表数据页的目标表元数据；查询结果格为空，生成 DML 时回退到外壳状态。</summary>
    public IReadOnlyList<ColumnInfo> TargetColumns { get; set; } = Array.Empty<ColumnInfo>();

    public string TargetSchema { get; set; } = string.Empty;

    public string TargetTable { get; set; } = string.Empty;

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

    private string CellText(DataRow row, int column) =>
        column < row.Values.Length ? Format(row.Current(column), row.TypeNameAt(column)) : string.Empty;

    private static string?[] ColumnTypeNames(QueryResult result) =>
        result.Columns.Select(static column => column.TypeName).ToArray();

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

    private void RebuildRows()
    {
        var wasAttached = _grid.ItemsSource is not null;
        var pending = new Dictionary<int, Dictionary<int, object?>>();
        foreach (var row in _rows)
        {
            if (row.Pending.Count > 0)
            {
                pending[row.Number] = new Dictionary<int, object?>(row.Pending);
            }
        }

        var tokens = _filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _rows = new ObservableCollection<DataRow>();
        if (_result is null)
        {
            if (wasAttached)
            {
                _grid.ItemsSource = _rows;
            }

            return;
        }

        var result = _result;
        var ordered = new List<(int Number, object?[] Values)>();
        for (var i = 0; i < _result.Rows.Count; i++)
        {
            var values = _result.Rows[i];
            if (!PassesTextFilter(values, tokens) || !PassesColumnFilters(values) || !PassesColumnConditions(values))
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

        var typeNames = ColumnTypeNames(result);
        foreach (var (number, values) in ordered)
        {
            var row = new DataRow(this, values, number, result.Columns.Count, typeNames);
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

        if (wasAttached)
        {
            _grid.ItemsSource = _rows;
        }

        UpdateAggregation();
        RefreshRowCountPill();
        EmitSummary();
        RefreshOrderBar();
        ApplyColumnHighlight();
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
            // 带偏移的纯时间与单独偏移标识不参与文本往返；原样退回，不截断偏移凑编辑。
            TimeWithOffset => original,
            ZoneOffset => original,
            Guid => Guid.TryParse(text, out var g) ? g : text,
            _ => text,
        };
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
        public DataRow(ResultGridView view, object?[] values, int number, int columns, IReadOnlyList<string?>? typeNames = null)
        {
            Values = values;
            Number = number;
            TypeNames = typeNames;
            Cells = new Cell[columns];
            for (var i = 0; i < columns; i++)
            {
                Cells[i] = new Cell(view, this, i);
            }
        }

        public object?[] Values { get; }

        public int Number { get; }

        public IReadOnlyList<string?>? TypeNames { get; }

        public Cell[] Cells { get; }

        public Dictionary<int, object?> Pending { get; } = new();

        public Dictionary<int, string> Invalid { get; } = new();

        public object? Current(int index) =>
            Pending.TryGetValue(index, out var value) ? value : index < Values.Length ? Values[index] : null;

        public string? TypeNameAt(int index) =>
            TypeNames is { } names && index < names.Count ? names[index] : null;
    }

    /// <summary>一个单元格的显示状态。只有它变化才刷新，整表不重画。</summary>
    private sealed class Cell : INotifyPropertyChanged, IComparable
    {
        private readonly ResultGridView _view;
        private readonly DataRow _row;
        private readonly int _index;

        public Cell(ResultGridView view, DataRow row, int index)
        {
            _view = view;
            _row = row;
            _index = index;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Text => _view.RenderText(_row, _index);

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
