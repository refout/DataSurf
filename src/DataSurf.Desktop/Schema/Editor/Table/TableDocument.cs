using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Settings;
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
    private readonly ComboBox _limit = new();
    private readonly Button _more = new();
    private readonly Button _prev = new();
    private readonly TextBlock _pageLabel = new();
    private readonly Button _gotoPage = new();
    private readonly Button _firstPage = new();
    private readonly Button _lastPage = new();
    private readonly Button _countRows = new();

    private CancellationTokenSource? _countCancel;

    private readonly TextBlock _txLabel = new();
    private readonly Button _txCommit = new();
    private readonly Button _txRollback = new();
    private long? _totalRows;
    private string _lastSql = string.Empty;
    private int _offset;
    private readonly TextBox _filter = new();
    private readonly SqlInlineEditor _where = new("筛选条件");
    private readonly SqlInlineEditor _orderBy = new("排序列", orderBy: true);
    private readonly Border _searchHost = new();
    private readonly Button _searchButton = new();
    private readonly Button _filterButton = new();
    private readonly Button _columnsButton = new();
    private readonly TextBlock _hiddenBadge = new();
    private readonly Border _editBar = new();
    private readonly TextBlock _editSummary = new();
    private int _rowLimit = DefaultLimit;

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

    public TableDocument(IDbSession session, string schema, string table, int defaultLimit = DefaultLimit, UiSettings? settings = null)
    {
        _session = session;
        _schema = schema;
        _table = table;
        _settings = settings;
        _rowLimit = Math.Max(50, defaultLimit);
        Key = string.IsNullOrEmpty(schema) ? table : schema + "." + table;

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
        ToolTip.SetTip(_refresh, "重新载入数据");
        _refresh.Click += async (_, _) => await ReloadAsync();

        _stop.Classes.Add("icon");
        _stop.Content = Icons.View("stop", Tokens.Icon, Palette.Text);
        _stop.VerticalAlignment = VerticalAlignment.Center;
        _stop.IsEnabled = false;
        ToolTip.SetTip(_stop, "停止当前读取");
        _stop.Click += (_, _) => _loadCts?.Cancel();

        _history.Classes.Add("icon");
        _history.Content = Icons.View("history", Tokens.Icon, Palette.Text);
        _history.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_history, "这张表的 WHERE / ORDER BY 历史");
        var historyFlyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        historyFlyout.Opening += (_, _) => historyFlyout.Content = BuildHistoryPanel(historyFlyout);
        _history.Flyout = historyFlyout;

        _undo.Classes.Add("icon");
        _undo.Content = Icons.View("undo", Tokens.Icon, Palette.Text);
        _undo.VerticalAlignment = VerticalAlignment.Center;
        _undo.IsEnabled = false;
        ToolTip.SetTip(_undo, "撤销未提交的单元格改动");
        _undo.Click += (_, _) => _grid.Undo();

        _redo.Classes.Add("icon");
        _redo.Content = Icons.View("redo", Tokens.Icon, Palette.Text);
        _redo.VerticalAlignment = VerticalAlignment.Center;
        _redo.IsEnabled = false;
        ToolTip.SetTip(_redo, "重做未提交的单元格改动");
        _redo.Click += (_, _) => _grid.Redo();

        _limit.ItemsSource = new[] { "100", "500", "1 000", "5 000", "20 000" };
        _limit.SelectedIndex = _rowLimit switch
        {
            >= 20000 => 4,
            >= 5000 => 3,
            >= 1000 => 2,
            <= 100 => 0,
            _ => 1,
        };
        _limit.VerticalAlignment = VerticalAlignment.Center;
        _limit.SelectionChanged += async (_, _) =>
        {
            var text = (_limit.SelectedItem as string ?? "500").Replace(" ", string.Empty);
            if (int.TryParse(text, out var limit) && limit > 0 && limit != _rowLimit)
            {
                _rowLimit = limit;
                _offset = 0;
                _totalRows = null;
                await ReloadAsync();
            }
        };

        _more.Content = "下一页";
        _more.VerticalAlignment = VerticalAlignment.Center;
        _more.IsVisible = false;
        ToolTip.SetTip(_more, "按当前行数上限向后翻一页");
        _more.Click += async (_, _) => await LoadPageAsync(1);

        _prev.Content = "上一页";
        _prev.VerticalAlignment = VerticalAlignment.Center;
        _prev.IsEnabled = false;
        ToolTip.SetTip(_prev, "回到上一页；已在本页左上角时不可用");
        _prev.Click += async (_, _) => await LoadPageAsync(-1);

        _pageLabel.VerticalAlignment = VerticalAlignment.Center;
        _pageLabel.Foreground = Palette.Muted;
        _pageLabel.FontSize = 11;
        _pageLabel.Text = "第 1 页";

        _gotoPage.Content = "转到页…";
        _gotoPage.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_gotoPage, "输入页码后按当前行数上限跳转");
        _gotoPage.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner)
            {
                return;
            }

            var current = _offset / Math.Max(1, _rowLimit) + 1;
            var input = await PromptWindow.ShowAsync(
                owner,
                "转到页",
                "页码",
                current.ToString(CultureInfo.InvariantCulture),
                "跳转",
                "按当前行数上限计算偏移。");
            if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page > 0)
            {
                await GoToPageAsync(page);
            }
        };

        _firstPage.Content = "首页";
        _firstPage.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_firstPage, "回到第 1 页");
        _firstPage.Click += async (_, _) => await GoToPageAsync(1);

        _lastPage.Content = "末页";
        _lastPage.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_lastPage, "按总行数跳到最后一页；未知时先统计");
        _lastPage.Click += async (_, _) => await GoToLastPageAsync();

        _countRows.Content = "总行数";
        _countRows.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_countRows, "执行 count(*) 统计当前筛选下的总行数");
        _countRows.Click += async (_, _) =>
        {
            if (_countCancel is { } running)
            {
                running.Cancel();
                return;
            }

            await CountRowsAsync(showStatus: true);
        };

        _summary.FontSize = 12;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;
        _summary.Margin = new Thickness(8, 0, 0, 0);

        _filter.PlaceholderText = "搜索当前结果";
        _filter.Width = 220;
        _filter.VerticalAlignment = VerticalAlignment.Center;
        _filter.TextChanged += (_, _) =>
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
        ToolTip.SetTip(_searchButton, "搜索当前结果");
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
        ToolTip.SetTip(_filterButton, "启用/停用表头本地筛选");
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
            _totalRows = null;
            await ReloadAsync();
        };

        _orderBy.VerticalAlignment = VerticalAlignment.Center;
        _orderBy.Submitted += async (_, _) =>
        {
            _orderByClause = _orderBy.Text.Trim();
            _orders.Clear();
            _offset = 0;
            _totalRows = null;
            await ReloadAsync();
        };

        var ddl = new Button
        {
            Content = "DDL",
            FontSize = 12,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(ddl, "查看这张表的 DDL");
        ddl.Click += (_, _) => DdlRequested?.Invoke();

        var showSql = new Button
        {
            Content = "查看 SQL",
            FontSize = 12,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(showSql, "查看当前页实际执行的 SELECT，含筛选、排序与分页");
        showSql.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                _ = StatementWindow.ShowAsync(
                    owner,
                    "表数据查询 · " + _schema + "." + _table,
                    _lastSql.Length == 0 ? "还没有执行过查询" : _lastSql);
            }
        };

        var compare = ToolTextButton("比较…", "与另一张表比较内容");
        compare.Click += async (_, _) => await CompareWithOtherAsync();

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
                ddl,
                showSql,
                compare,
                Divider(),
                _searchButton,
                _filterButton,
                _searchHost,
            },
        };

        // DataGrip 把 CSV / SQL 放在工具条最右侧；左侧只放数据操作。
        var exportCsv = ToolTextButton("CSV", "导出为 CSV");
        exportCsv.Click += (_, _) => Export("csv");
        var exportExcel = ToolTextButton("Excel", "导出为 Excel 工作簿");
        exportExcel.Click += (_, _) => Export("xlsx");
        var exportSql = ToolTextButton("SQL", "导出为 INSERT 语句");
        exportSql.Click += (_, _) => Export("insert");
        var exportGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Children = { BuildGrid4Button(), exportCsv, exportExcel, exportSql },
        };

        var row = new DockPanel
        {
            Background = Palette.SurfaceAlt,
            LastChildFill = false,
        };
        DockPanel.SetDock(left, Dock.Left);
        row.Children.Add(left);
        DockPanel.SetDock(exportGroup, Dock.Right);
        row.Children.Add(exportGroup);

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

        // DataGrip 的行数上限和取下一页在底部状态条，不占上方工具条。
        var pagination = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            Children = { Caption("行数"), _limit, _firstPage, _prev, _pageLabel, _more, _lastPage, _gotoPage, _countRows },
        };
        var bottomRow = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(_summary, Dock.Left);
        bottomRow.Children.Add(_summary);
        DockPanel.SetDock(pagination, Dock.Right);
        bottomRow.Children.Add(pagination);
        var bottomBar = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Background = Palette.SurfaceAlt,
            Padding = new Thickness(0, 2, 0, 2),
            Height = 30,
            Child = bottomRow,
        };

        // 改动栏平时不占位置，出现改动后才显示，提交前不碰库
        _editSummary.FontSize = 12;
        _editSummary.Foreground = Palette.Muted;
        _editSummary.VerticalAlignment = VerticalAlignment.Center;

        var commit = new Button { Content = "提交", VerticalAlignment = VerticalAlignment.Center };
        commit.Click += async (_, _) => await CommitAsync();
        var discard = new Button { Content = "放弃", VerticalAlignment = VerticalAlignment.Center };
        discard.Click += (_, _) =>
        {
            _grid.ClearEdits();
            UpdateEditBar();
        };

        _editBar.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 4, 8, 4),
            Children = { _editSummary, commit, discard },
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
        DockPanel.SetDock(bottomBar, Dock.Bottom);
        body.Children.Add(bottomBar);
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
                Text = "还没有历史条件",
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

            var text = parts.Count == 0 ? "全部行" : string.Join(" · ", parts);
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
        _txLabel.Text = "Tx: 自动";
        _txLabel.FontSize = 11;
        _txLabel.Foreground = Palette.Muted;
        _txLabel.VerticalAlignment = VerticalAlignment.Center;
        _txLabel.Margin = new Thickness(4, 0, 4, 0);
        _txLabel.Cursor = new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(_txLabel, "点一下开始事务；手动后可用右侧按钮提交或回滚");
        _txLabel.PointerPressed += async (_, _) => await ToggleTransactionAsync();

        _txCommit.Content = "提交事务";
        _txCommit.FontSize = 11;
        _txCommit.Padding = new Thickness(6, 1, 6, 1);
        _txCommit.IsVisible = false;
        _txCommit.Click += async (_, _) => await FinishTransactionAsync(commit: true);
        _txRollback.Content = "回滚事务";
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
        _txLabel.Text = manual ? "Tx: 手动" : "Tx: 自动";
        _txLabel.Foreground = manual ? Palette.Accent : Palette.Muted;
        _txCommit.IsVisible = manual;
        _txRollback.IsVisible = manual;
    }

    private async Task ToggleTransactionAsync()
    {
        if (_session.InTransaction)
        {
            StatusSink?.Invoke("已在手动事务里，用“提交事务”或“回滚事务”结束");
            return;
        }

        try
        {
            await _session.BeginAsync(CancellationToken.None);
            UpdateTxControl();
            StatusSink?.Invoke("已开始事务：之后的改动在提交前不落库");
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke("开始事务失败：" + ex.Message);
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

            StatusSink?.Invoke(commit ? "事务已提交" : "事务已回滚");
            await ReloadAsync();
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke((commit ? "提交" : "回滚") + "事务失败：" + ex.Message);
        }
        finally
        {
            UpdateTxControl();
        }
    }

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
        _countCancel?.Cancel();
        _countCancel?.Dispose();
        _countCancel = null;
        _grid.Release();
        _lastResult = null;
        _historyEntries.Clear();
        _orders.Clear();
    }

    /// <summary>页签标识：schema.table，重复双击只切页签不再开新的。</summary>
    public string Key { get; }

    public string Schema => _schema;

    public string Table => _table;

    /// <summary>上次载入结果里被标成主键的列，复制为 UPDATE 时进 WHERE。</summary>
    public IReadOnlyList<string> KeyColumns { get; private set; } = Array.Empty<string>();

    /// <summary>工具条右侧那行统计，外壳把它顺手拿去写状态栏。</summary>
    public string RowSummary => _summary.Text ?? string.Empty;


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
