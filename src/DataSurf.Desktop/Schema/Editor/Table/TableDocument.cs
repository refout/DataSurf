using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;
using DataSurf.Desktop.Schema.Tree.Completion;
using DataSurf.Editor;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Table;
/// <summary>
/// 一张表的“数据”页：双击左树里的表/视图，开的是这张表的数据，不是一条 select 语句。
/// 工具条只放这张表自己的动作（刷新、行数上限），数据区复用结果网格，
/// 于是列宽、排序、复制、单元格就地编辑全都和查询结果一套行为。
/// </summary>
internal sealed partial class TableDocument : UserControl
{
    private const int DefaultLimit = 500;

    private readonly IDbSession _session;
    private readonly string _schema;
    private readonly string _table;
    private readonly UiSettings? _settings;
    private readonly ResultGridView _grid = new();
    private readonly TextBlock _summary = new();
    private readonly Button _refresh = new();
    private readonly Button _history = new();
    private readonly Button _stop = new();
    private readonly Button _undo = new();
    private readonly Button _redo = new();
    private CancellationTokenSource? _loadCts;

    private readonly TextBlock _txLabel = new();
    private readonly Button _txCommit = new();
    private readonly Button _txRollback = new();
    private readonly Button _showSql = new();
    private readonly Button _commitEdit = new();
    private readonly Button _discardEdit = new();
    private string _lastSql = string.Empty;
    private int _offset;
    private readonly FilterCompletionBox _filter;
    private readonly SqlInlineEditor _where = new(Ui.T("Where Placeholder"));
    private readonly SqlInlineEditor _orderBy = new(Ui.T("Order Placeholder"));
    private readonly Border _searchHost = new();
    private readonly Button _searchButton = new();
    private readonly Button _filterButton = new();
    private readonly Button _columnsButton = new();
    private Button? _ddlButton;
    private Button? _compare;
    private Button? _exportCsv;
    private Button? _exportExcel;
    private Button? _exportSql;
    private readonly TextBlock _hiddenBadge = new();
    private readonly Border _editBar = new();
    private readonly TextBlock _editSummary = new();
    private int _rowLimit = DefaultLimit;

    /// <summary>本表数据页上方工具条整行（自检回读行高与居中用）。</summary>
    private DockPanel? _toolbarRow;

    /// <summary>即时提交进行中标记：避免改动事件在等待回库期间重复触发提交。</summary>
    private bool _committingImmediately;
    private QueryResult? _lastResult;
    private string _baseSummary = string.Empty;
    private IReadOnlyList<ForeignKeyInfo> _foreignKeys = Array.Empty<ForeignKeyInfo>();
    private IReadOnlyList<ColumnInfo> _columns = Array.Empty<ColumnInfo>();
    private string _whereClause = string.Empty;
    private string _orderByClause = string.Empty;
    private bool _freezeFirst;
    private bool _applyingLayout;
    private readonly List<(string Where, string Order)> _historyEntries = new();
    private readonly List<(string Column, bool Descending)> _orders = new();

    public TableDocument(
        IDbSession session,
        string schema,
        string table,
        int defaultLimit = DefaultLimit,
        UiSettings? settings = null,
        string? layoutKey = null)
    {
        _session = session;
        _schema = schema;
        _table = table;
        _settings = settings;
        _rowLimit = Math.Max(50, defaultLimit);
        Key = string.IsNullOrEmpty(schema) ? table : schema + "." + table;
        // 布局键带连接名：两张不同库里的同名表不能共用一套列显隐与顺序。
        LayoutKey = string.IsNullOrEmpty(layoutKey) ? Key : layoutKey;

        _grid.FilterChanged += UpdateSummary;
        _grid.ReferencingRowsRequested += () => _ = FindReferencingAsync();
        _grid.SortDirectionRequested += (index, descending, _kind) => _ = SortByColumnAsync(index, append: false, descending);
        _grid.ClearSortRequested += () => _ = ClearSortAsync();
        _grid.OrderByReplaced += orders => _ = ApplyOrdersAsync(orders);
        _grid.ColumnOrderChanged += order =>
        {
            if (!_applyingLayout)
            {
                PersistColumnLayout(order);
            }
        };

        IReadOnlyList<string> ColumnNames() => _columns.Select(static column => column.Name).ToArray();
        _where.Assistant = new SqlInlineAssistant(_table, ColumnNames);
        _orderBy.Assistant = new SqlInlineAssistant(_table, ColumnNames);
        // WHERE 条件串进会话历史分桶，Alt+↓ 在输入框上拉起历史浮层；ORDER BY 走网格自己的条历史。
        _where.History = FilterHistoryStore.Where;
        _refresh.Content = Icons.View("refresh", Tokens.Icon, Palette.Text);
        _refresh.Classes.Add("icon");
        _refresh.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_refresh, Ui.T("Reload Data"));
        _refresh.Click += async (_, _) => await ReloadAsync();

        _stop.Classes.Add("icon");
        _stop.Content = Icons.View("stop", Tokens.Icon, Palette.Text);
        _stop.VerticalAlignment = VerticalAlignment.Center;
        _stop.IsEnabled = false;
        ToolTip.SetTip(_stop, Ui.T("Stop Reading"));
        _stop.Click += (_, _) => _loadCts?.Cancel();

        _history.Classes.Add("icon");
        _history.Content = Icons.View("history", Tokens.Icon, Palette.Text);
        _history.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_history, Ui.T("Where Order History"));
        var historyFlyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        historyFlyout.Opening += (_, _) => historyFlyout.Content = BuildHistoryPanel(historyFlyout);
        _history.Flyout = historyFlyout;

        _undo.Classes.Add("icon");
        _undo.Content = Icons.View("undo", Tokens.Icon, Palette.Text);
        _undo.VerticalAlignment = VerticalAlignment.Center;
        _undo.IsEnabled = false;
        ToolTip.SetTip(_undo, Ui.T("Undo Cell Edits"));
        _undo.Click += (_, _) => _grid.Undo();

        _redo.Classes.Add("icon");
        _redo.Content = Icons.View("redo", Tokens.Icon, Palette.Text);
        _redo.VerticalAlignment = VerticalAlignment.Center;
        _redo.IsEnabled = false;
        ToolTip.SetTip(_redo, Ui.T("Redo Cell Edits"));
        _redo.Click += (_, _) => _grid.Redo();

        _summary.FontSize = 12;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;
        _summary.Margin = new Thickness(8, 0, 0, 0);

        _filter = new FilterCompletionBox(Ui.T("Search Current Results"))
        {
            Width = 220,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 候选只来自当前结果集；结果集为空或只剩单列时没有可补全的列名，不出浮层。
        // 谓词语法下：列名位弹列名，列名后弹运算符，运算符之后（值域）弹该列去重值前 20 个样本，
        // 与条件对话框走同一值样本来源（ValueSampleProvider），前缀过滤、长值截断写回原值口径一致。
        _filter.CompletionSource = () => BuildGlobalCandidates(_filter.Text);
        // 结果集筛选表达式会话历史：全局筛选框与条件对话框共享同一份，只在内存，不落盘。
        _filter.History = FilterHistoryStore.FilterExpression;
        _filter.HistoryCapacity = FilterHistoryStore.FilterExpressionHistoryLimit;
        _filter.Box.TextChanged += (_, _) =>
        {
            _grid.SetFilter(_filter.Text);
            UpdateSummary();
        };

        _searchHost.IsVisible = false;
        _searchHost.VerticalAlignment = VerticalAlignment.Center;
        _searchHost.Margin = new Thickness(4, 0, 0, 0);
        _searchHost.Child = _filter;

        _searchButton.Classes.Add("icon");
        _searchButton.Content = Icons.View("search", Tokens.Icon, Palette.Text);
        _searchButton.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_searchButton, Ui.T("Search Current Results"));
        _searchButton.Click += (_, _) =>
        {
            _searchHost.IsVisible = !_searchHost.IsVisible;
            if (_searchHost.IsVisible)
            {
                _filter.Focus();
            }
        };

        _filterButton.Classes.Add("icon");
        _filterButton.Content = Icons.View("filter", Tokens.Icon, Palette.Accent);
        _filterButton.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_filterButton, Ui.T("Toggle Header Filter"));
        _filterButton.Click += (_, _) =>
        {
            _grid.FiltersEnabled = !_grid.FiltersEnabled;
            _filterButton.Content = Icons.View(
                "filter",
                Tokens.Icon,
                _grid.FiltersEnabled ? Palette.Accent : Palette.Muted);
        };

        _where.VerticalAlignment = VerticalAlignment.Center;
        _where.Submitted += async (_, _) =>
        {
            _whereClause = _where.Text.Trim();
            _offset = 0;
            await ReloadAsync();
        };

        _orderBy.VerticalAlignment = VerticalAlignment.Center;
        _orderBy.Submitted += async (_, _) =>
        {
            _orderByClause = _orderBy.Text.Trim();
            _orders.Clear();
            _offset = 0;
            await ReloadAsync();
        };

        _ddlButton = new Button
        {
            Content = "DDL",
            FontSize = 12,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(_ddlButton, Ui.T("View Table Ddl"));
        _ddlButton.Click += (_, _) => DdlRequested?.Invoke();

        _showSql = new Button
        {
            Content = Ui.T("View SQL"),
            FontSize = 12,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(_showSql, Ui.T("View Executed Select"));
        _showSql.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                _ = StatementWindow.ShowAsync(
                    owner,
                    Ui.T("Table Data Query", _schema + "." + _table),
                    _lastSql.Length == 0 ? Ui.T("No Query Executed") : _lastSql);
            }
        };

        _compare = ToolTextButton(Ui.T("Compare…"), Ui.T("Compare With Other Table"));
        _compare.Click += async (_, _) => await CompareWithOtherAsync();

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            Background = Brushes.Transparent,
            Children =
            {
                _refresh,
                _history,
                _stop,
                BuildInsertButton(),
                BuildDeleteButton(),
                _undo,
                _redo,
                BuildTxControl(),
                Divider(),
                BuildColumnsButton(),
                _ddlButton,
                _showSql,
                _compare,
                Divider(),
                _searchButton,
                _filterButton,
                _searchHost,
            },
        };

        // DataGrip 把 CSV / SQL 放在工具条最右侧；左侧只放数据操作。
        _exportCsv = ToolTextButton("CSV", Ui.T("Export CSV"));
        _exportCsv.Click += (_, _) => Export("csv");
        _exportExcel = ToolTextButton("Excel", Ui.T("Export Excel Workbook"));
        _exportExcel.Click += (_, _) => Export("xlsx");
        _exportSql = ToolTextButton("SQL", Ui.T("Export Insert Statement"));
        _exportSql.Click += (_, _) => Export("insert");
        var exportGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Children = { BuildGrid4Button(), _exportCsv, _exportExcel, _exportSql },
        };

        var row = new DockPanel
        {
            Height = Tokens.ToolbarRowHeight,
            MinHeight = Tokens.ToolbarRowHeight,
            Background = Palette.SurfaceAlt,
            LastChildFill = false,
        };
        DockPanel.SetDock(left, Dock.Left);
        row.Children.Add(left);
        DockPanel.SetDock(exportGroup, Dock.Right);
        row.Children.Add(exportGroup);
        _toolbarRow = row;

        var bar = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = row,
        };

        // DataGrip 的 WHERE / ORDER BY 是网格上方独立的一行，不挤在工具条里。
        var queryBar = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = Palette.Background,
            Padding = new Thickness(8, 4),
            Child = new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("42,*,16,64,300"),
                Children =
                {
                    At(Caption("WHERE"), 0),
                    At(_where, 1),
                    At(Caption("ORDER BY"), 3),
                    At(_orderBy, 4),
                },
            },
        };

        // 表数据页不设底部分页工具条：行数/列数/耗时摘要走主窗状态栏，翻页入口只保留网格浮层药丸。

        // 改动栏平时不占位置，出现改动后才显示，提交前不碰库
        _editSummary.FontSize = 12;
        _editSummary.Foreground = Palette.Muted;
        _editSummary.VerticalAlignment = VerticalAlignment.Center;

        _commitEdit = new Button { Content = Ui.T("Commit"), VerticalAlignment = VerticalAlignment.Center };
        _commitEdit.Click += async (_, _) => await CommitAsync();
        _discardEdit = new Button { Content = Ui.T("Discard"), VerticalAlignment = VerticalAlignment.Center };
        _discardEdit.Click += (_, _) =>
        {
            _grid.ClearEdits();
            UpdateEditBar();
        };

        _editBar.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 4, 8, 4),
            Children = { _editSummary, _commitEdit, _discardEdit },
        };
        _editBar.Background = Palette.SurfaceAlt;
        _editBar.BorderBrush = Palette.Border;
        _editBar.BorderThickness = new Thickness(0, 1, 0, 0);
        _editBar.IsVisible = false;

        var body = new DockPanel { Background = Palette.Background };
        DockPanel.SetDock(bar, Dock.Top);
        body.Children.Add(bar);
        DockPanel.SetDock(queryBar, Dock.Top);
        body.Children.Add(queryBar);
        DockPanel.SetDock(_editBar, Dock.Bottom);
        body.Children.Add(_editBar);
        body.Children.Add(_grid);

        Content = body;
        UpdateTxControl();

        _grid.EditsChanged += UpdateEditBar;
        _grid.CopySqlRequested += (mode, _, _) => _ = CopySqlAsync(mode);
        _grid.CellActivated += OnCellActivated;
        _grid.DuplicateRowRequested += () => _ = DuplicateRowAsync();
        _grid.ExportRequested += format =>
        {
            if (_lastResult is not null)
            {
                ExportRequested?.Invoke(format, _lastResult);
            }
        };
    }

    /// <summary>本表数据导出，写文件由外壳做。</summary>
    public event Action<string, QueryResult>? ExportRequested;

    /// <summary>点 DDL：外壳打开右侧对象详情并切到 DDL 页。</summary>
    public event Action? DdlRequested;

    /// <summary>WHERE / ORDER BY 历史，点一条就恢复当时的条件重新取数。</summary>
    private Control BuildHistoryPanel(Flyout flyout)
    {
        var list = new StackPanel { Spacing = 1, Width = 360 };
        if (_historyEntries.Count == 0)
        {
            list.Children.Add(new TextBlock
            {
                Text = Ui.T("No History Entries"),
                FontSize = 12,
                Foreground = Palette.Muted,
                Margin = new Thickness(8, 6),
            });
        }

        foreach (var entry in _historyEntries.Take(10).ToArray())
        {
            var parts = new List<string>(2);
            if (!string.IsNullOrEmpty(entry.Where))
            {
                parts.Add("WHERE " + entry.Where);
            }

            if (!string.IsNullOrEmpty(entry.Order))
            {
                parts.Add("ORDER BY " + entry.Order);
            }

            var text = parts.Count == 0 ? Ui.T("All Rows") : string.Join(" · ", parts);
            var item = new Button
            {
                Content = new TextBlock
                {
                    Text = text,
                    FontSize = 12,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 5),
            };
            ToolTip.SetTip(item, text);
            item.Click += async (_, _) =>
            {
                _where.Text = entry.Where;
                _orderBy.Text = entry.Order;
                _whereClause = entry.Where;
                _orderByClause = entry.Order;
                _orders.Clear();
                flyout.Hide();
                await ReloadAsync();
            };
            list.Children.Add(item);
        }

        return new Border
        {
            Padding = new Thickness(4),
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            Child = list,
        };
    }

    /// <summary>DataGrip 的 Tx 状态位；当前会话按自动提交工作，不放假开关。</summary>
    private Control BuildTxControl()
    {
        _txLabel.Text = Ui.T("Tx Auto");
        _txLabel.FontSize = 11;
        _txLabel.Foreground = Palette.Muted;
        _txLabel.VerticalAlignment = VerticalAlignment.Center;
        _txLabel.Margin = new Thickness(4, 0, 4, 0);
        _txLabel.Cursor = new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(_txLabel, Ui.T("Tx Tooltip"));
        _txLabel.PointerPressed += async (_, _) => await ToggleTransactionAsync();

        _txCommit.Content = Ui.T("Commit Transaction");
        _txCommit.FontSize = 11;
        _txCommit.Padding = new Thickness(6, 1, 6, 1);
        _txCommit.IsVisible = false;
        _txCommit.Click += async (_, _) => await FinishTransactionAsync(commit: true);
        _txRollback.Content = Ui.T("Rollback Transaction");
        _txRollback.FontSize = 11;
        _txRollback.Padding = new Thickness(6, 1, 6, 1);
        _txRollback.IsVisible = false;
        _txRollback.Click += async (_, _) => await FinishTransactionAsync(commit: false);

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _txLabel, _txCommit, _txRollback },
        };
    }

    private void UpdateTxControl()
    {
        var manual = _session.InTransaction;
        _txLabel.Text = manual ? Ui.T("Tx Manual") : Ui.T("Tx Auto");
        _txLabel.Foreground = manual ? Palette.Accent : Palette.Muted;
        _txCommit.IsVisible = manual;
        _txRollback.IsVisible = manual;
    }

    private async Task ToggleTransactionAsync()
    {
        if (_session.InTransaction)
        {
            StatusSink?.Invoke(Ui.T("Already In Manual Transaction"));
            return;
        }

        try
        {
            await _session.BeginAsync(CancellationToken.None);
            UpdateTxControl();
            StatusSink?.Invoke(Ui.T("Transaction Started"));
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke(Ui.T("Begin Transaction Failed", ex.Message));
        }
    }

    private async Task FinishTransactionAsync(bool commit)
    {
        try
        {
            if (commit)
            {
                await _session.CommitAsync(CancellationToken.None);
            }
            else
            {
                await _session.RollbackAsync(CancellationToken.None);
            }

            StatusSink?.Invoke(commit ? Ui.T("Transaction Committed") : Ui.T("Transaction Rolled Back"));
            await ReloadAsync();
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke(commit
                ? Ui.T("Transaction Commit Failed", ex.Message)
                : Ui.T("Transaction Rollback Failed", ex.Message));
        }
        finally
        {
            UpdateTxControl();
        }
    }

    /// <summary>
    /// 按当前筛选文本与结果集给出补全候选：列名位弹列名，运算符位弹运算符，值域弹该列去重值样本。
    /// 值域样本与条件对话框共用 <see cref="ValueSampleProvider"/>，不在此另起一套去重 / 截断逻辑。
    /// </summary>
    private IReadOnlyList<CompletionItem> BuildGlobalCandidates(string text)
    {
        var result = _grid.Result;
        var names = _grid.ColumnNames;
        if (names.Count <= 1)
        {
            return Array.Empty<CompletionItem>();
        }

        var position = ExpressionFilter.DetectCompletionPosition(text, names);
        return position switch
        {
            FilterCompletionPosition.Operator => FilterOperatorCandidates(),
            FilterCompletionPosition.Value => ValueSampleProvider.Candidates(
                result?.Columns,
                result?.Rows,
                text,
                null),
            FilterCompletionPosition.Connector => FilterConnectorCandidates(),
            _ => names.Select(static name => new CompletionItem(name, "column")).ToArray(),
        };
    }

    /// <summary>括号闭合后的连接词候选：AND / OR。</summary>
    private static IReadOnlyList<CompletionItem> FilterConnectorCandidates() =>
    [
        new CompletionItem("AND", "keyword"),
        new CompletionItem("OR", "keyword"),
    ];

    /// <summary>谓词运算符候选；关键字类候选由插入规则补一个空格后缀。</summary>
    private static IReadOnlyList<CompletionItem> FilterOperatorCandidates() =>
    [
        new CompletionItem("=", "keyword"),
        new CompletionItem("!=", "keyword"),
        new CompletionItem("<>", "keyword"),
        new CompletionItem(">", "keyword"),
        new CompletionItem(">=", "keyword"),
        new CompletionItem("<", "keyword"),
        new CompletionItem("<=", "keyword"),
        new CompletionItem("LIKE", "keyword"),
        new CompletionItem("NOT LIKE", "keyword"),
        new CompletionItem("IS NULL", "keyword"),
        new CompletionItem("IS NOT NULL", "keyword"),
    ];

    /// <summary>工具条右侧的纯文字按钮，样式和 DDL 一致。</summary>
    private static Button ToolTextButton(string text, string tip)
    {
        var button = new Button
        {
            Content = text,
            FontSize = 12,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(button, tip);
        return button;
    }

    /// <summary>小标签：给过滤输入框标一个词，省得两个输入框分不清。</summary>
    private static TextBlock Caption(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = Palette.Faint,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>工具条里的小竖线。</summary>
    private static Control Divider() => new Border
    {
        Width = 1,
        Height = 16,
        Margin = new Thickness(4, 0, 4, 0),
        Background = Palette.Border,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Control At(Control control, int column)
    {
        AvaloniaGrid.SetColumn(control, column);
        return control;
    }

    /// <summary>
    /// 关闭页签时释放：取消进行中的读取与行数统计、释放结果集与历史/排序状态，
    /// 避免异步续体或残留集合把文档挂住；事件订阅随文档与网格一同回收。
    /// </summary>
    internal void Release()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        _grid.Release();
        _lastResult = null;
        _historyEntries.Clear();
        _orders.Clear();
    }

    /// <summary>页签标识：schema.table，重复双击只切页签不再开新的。</summary>
    public string Key { get; }

    /// <summary>列布局存储键：连接名|schema.table；未传时退化为 <see cref="Key"/>。</summary>
    public string LayoutKey { get; }

    public string Schema => _schema;

    public string Table => _table;

    /// <summary>上次载入结果里被标成主键的列，复制为 UPDATE 时进 WHERE。</summary>
    public IReadOnlyList<string> KeyColumns { get; private set; } = Array.Empty<string>();

    /// <summary>工具条右侧那行统计，外壳把它顺手拿去写状态栏。</summary>
    public string RowSummary => _summary.Text ?? string.Empty;

    /// <summary>自检回读：本表工具条整行（DockPanel）；未布局时返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal DockPanel? ToolbarRowForTest => _toolbarRow;

    /// <summary>自检回读：工具条左侧首个图标按钮（刷新）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button RefreshButtonForTest => _refresh;

    /// <summary>载入完成后把行数摘要回写给主窗状态栏。</summary>
    internal Action<string>? StatusSink { get; set; }

    /// <summary>限定名：把 schema 与表名都加引号，避免大小写与关键字冲突；schema 为空时退化为裸表名。</summary>
    internal static string QualifiedName(ISqlDialect dialect, string? schema, string table) =>
        string.IsNullOrEmpty(schema)
            ? dialect.Quote(table)
            : dialect.Quote(schema) + "." + dialect.Quote(table);

    /// <summary>限定名：把 schema 与表名都加引号，避免大小写与关键字冲突。</summary>
    internal string Qualified(string schema, string table) => QualifiedName(_session.Dialect, schema, table);

    private string Quote(string identifier) => _session.Dialect.Quote(identifier);
}
