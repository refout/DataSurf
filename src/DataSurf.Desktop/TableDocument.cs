using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Results;
using DataSurf.Core.Sql;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop;

/// <summary>
/// 一张表的“数据”页：双击左树里的表/视图，开的是这张表的数据，不是一条 select 语句。
/// 工具条只放这张表自己的动作（刷新、行数上限），数据区复用结果网格，
/// 于是列宽、排序、复制、单元格就地编辑全都和查询结果一套行为。
/// </summary>
internal sealed class TableDocument : UserControl
{
    private const int DefaultLimit = 500;

    private readonly IDbSession _session;
    private readonly string _schema;
    private readonly string _table;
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

    public TableDocument(IDbSession session, string schema, string table, int defaultLimit = DefaultLimit)
    {
        _session = session;
        _schema = schema;
        _table = table;
        _rowLimit = Math.Max(50, defaultLimit);
        Key = string.IsNullOrEmpty(schema) ? table : schema + "." + table;

        _grid.FilterChanged += UpdateSummary;
        _grid.ReferencingRowsRequested += () => _ = FindReferencingAsync();
        _grid.SortRequested += (index, append) => _ = SortByColumnAsync(index, append);
        _grid.SortDirectionRequested += (index, descending) => _ = SortByColumnAsync(index, append: false, descending);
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
            Children = { exportCsv, exportExcel, exportSql },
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

        // 改动栏平时不占位置，一格一格改完才出现，提交前不碰库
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

    private void Export(string format)
    {
        if (_lastResult is null)
        {
            _summary.Text = "表还没有加载";
            _summary.Foreground = Palette.Error;
            return;
        }

        ExportRequested?.Invoke(format, _lastResult);
    }

    private Button BuildInsertButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("plus", Tokens.Icon, Palette.Text),
        };
        ToolTip.SetTip(button, "插入行");
        button.Click += async (_, _) => await InsertRowAsync();
        return button;
    }

    private Button BuildDeleteButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("minus", Tokens.Icon, Palette.Text),
        };
        ToolTip.SetTip(button, "删除选中的行");
        button.Click += async (_, _) => await DeleteSelectedRowsAsync();
        return button;
    }

    private async Task InsertRowAsync()
    {
        if (_lastResult is null)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "表还没有加载";
            return;
        }

        if (_columns.Count == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "没有读到表结构，无法插入";
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var values = await InsertRowWindow.ShowAsync(owner, _schema, _table, _columns);
        if (values is null)
        {
            return;
        }

        await ApplyInsertAsync(values);
    }

    /// <summary>右键「复制行」：用当前行原值预填插入窗口，主键/自增仍留给用户改。</summary>
    private async Task DuplicateRowAsync()
    {
        if (_lastResult is null || _columns.Count == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "表还没有加载";
            return;
        }

        var index = _grid.SelectedRowIndex;
        if (index < 0 || index >= _lastResult.Rows.Count)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "先选中要复制的行";
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var source = _lastResult.Rows[index];
        var initial = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < _columns.Count && i < source.Length; i++)
        {
            initial[_columns[i].Name] = source[i];
        }

        var values = await InsertRowWindow.ShowAsync(owner, _schema, _table, _columns, initial);
        if (values is null)
        {
            return;
        }

        await ApplyInsertAsync(values);
    }

    private async Task ApplyInsertAsync(IReadOnlyList<CellChange> values)
    {
        try
        {
            var plan = InsertPlanner.Plan(_schema, _table, _columns, values);
            var outcome = await _session.ExecuteWithParametersAsync(
                plan.Sql,
                plan.Parameters,
                SqlParameterStyle.Named,
                CancellationToken.None);
            await ReloadAsync();
            _summary.Foreground = Palette.Success;
            _summary.Text = "已插入 " + Math.Max(1, outcome.AffectedRows) + " 行";
        }
        catch (ProviderException ex)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "插入失败：" + ex.Message;
        }
    }

    private async Task DeleteSelectedRowsAsync()
    {
        if (_lastResult is null || _columns.Count == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = _columns.Count == 0 ? "没有读到表结构，无法删除" : "表还没有加载";
            return;
        }

        if (_grid.SelectedRowIndex < 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "先在网格里选中要删除的行";
            return;
        }

        var indexes = _grid.SelectedRowIndexes
            .Where(index => index >= 0 && index < _lastResult.Rows.Count)
            .Distinct()
            .ToArray();
        if (indexes.Length == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "没有可删除的已选行";
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var confirmed = await DropConfirmWindow.ShowAsync(
            owner,
            "删除行",
            "确认删除选中的 " + indexes.Length + " 行？",
            Key + " · 按主键定位，删除后不能撤销",
            "这次删除会直接执行，不进入待提交栏。");
        if (!confirmed)
        {
            return;
        }

        var names = _lastResult.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            foreach (var index in indexes)
            {
                var row = _lastResult.Rows[index];
                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var plan = DeletePlanner.Plan(_schema, _table, _columns, originals);
                var outcome = await _session.ExecuteWithParametersAsync(
                    plan.Sql,
                    plan.Parameters,
                    SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
            }

            await ReloadAsync();
            _summary.Foreground = Palette.Success;
            _summary.Text = "已删除 " + affected + " 行";
        }
        catch (ProviderException ex)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "删除失败：" + ex.Message;
        }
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

    /// <summary>双击外键单元格：请求外壳打开被引用的那张表并定位到这一行。</summary>
    public event Action<ForeignKeyInfo, object?>? ForeignKeyJumpRequested;

    /// <summary>反向引用：把生成好的 SELECT 交给外壳，在新查询页执行。</summary>
    public event Action<string>? SqlRequested;

    internal async Task<string> DebugReferencingAsync()
    {
        var catalogSql = DataSurf.Core.Schema.ReferencingRows.CatalogSqlFor(_schema, _table, _session.Dialect);
        if (catalogSql is null)
        {
            return "REFERENCING unsupported dialect=" + _session.Dialect.Id;
        }

        var rows = await _session.ExecuteAsync(catalogSql, CancellationToken.None);
        var keys = DataSurf.Core.Schema.ReferencingRows.Parse(rows);
        var values = SelectedRowValues();
        var sql = keys.Count == 0 ? null : DataSurf.Core.Schema.ReferencingRows.SelectFor(keys[0], values, dialect: _session.Dialect);
        return "REFERENCING count=" + keys.Count +
               " first=" + (keys.Count > 0 ? keys[0].Schema + "." + keys[0].Table : "-") +
               " hasSql=" + (sql is null ? 0 : 1) +
               (sql is null ? string.Empty : " len=" + sql.Length);
    }

    private Dictionary<string, object?> SelectedRowValues()
    {
        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var result = _grid.Result;
        if (result is null)
        {
            return map;
        }

        for (var i = 0; i < result.Columns.Count; i++)
        {
            map[result.Columns[i].Name] = _grid.SelectedValue(i);
        }

        return map;
    }

    /// <summary>结果右键“查找引用当前行的表”：列出子表，选中后在新查询页执行。</summary>
    private async Task FindReferencingAsync()
    {
        if (_grid.SelectedRowIndex < 0)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "先选中一行，再查反向引用";
            return;
        }

        QueryResult rows;
        var catalogSql = DataSurf.Core.Schema.ReferencingRows.CatalogSqlFor(_schema, _table, _session.Dialect);
        if (catalogSql is null)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "当前连接（" + _session.Dialect.Id + "）不支持反向引用目录查询";
            return;
        }

        try
        {
            rows = await _session.ExecuteAsync(catalogSql, CancellationToken.None);
        }
        catch (Exception error)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "读取外键失败：" + error.Message;
            return;
        }

        var keys = DataSurf.Core.Schema.ReferencingRows.Parse(rows);
        if (keys.Count == 0)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "没有其他表引用 " + _schema + "." + _table;
            return;
        }

        var values = SelectedRowValues();
        var options = new List<ReferencingWindow.Option>();
        foreach (var key in keys)
        {
            var sql = DataSurf.Core.Schema.ReferencingRows.SelectFor(key, values, dialect: _session.Dialect);
            if (sql is not null)
            {
                options.Add(new ReferencingWindow.Option(
                    DataSurf.Core.Schema.ReferencingRows.Label(key),
                    sql));
            }
        }

        if (options.Count == 0)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "当前行的键值不全，无法定位引用行";
            return;
        }

        if (TopLevel.GetTopLevel(_grid) is not Window owner)
        {
            return;
        }

        var picked = await ReferencingWindow.ShowAsync(owner, options);
        if (picked is not null)
        {
            SqlRequested?.Invoke(picked);
        }
    }

    private void OnCellActivated(int column)
    {
        var result = _grid.Result;
        if (result is null || column >= result.Columns.Count)
        {
            return;
        }

        var name = result.Columns[column].Name;
        var key = _foreignKeys.FirstOrDefault(fk => fk.Column.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (key is null)
        {
            return;
        }

        var value = _grid.SelectedValue(column);
        if (value is null or DBNull)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = name + " 为空，没有可跳转的行";
            return;
        }

        ForeignKeyJumpRequested?.Invoke(key, value);
    }

    /// <summary>被别的表外键跳过来时，只留这一行。</summary>
    public bool FilterToKey(string column, object? value)
    {
        var hit = _grid.FilterToValue(column, value);
        _summary.Foreground = hit ? Palette.Success : Palette.Error;
        _summary.Text = hit
            ? "外键定位 " + column + " = " + value
            : "外键值 " + value + " 不在已载入的行里，按刷新重新取数";
        return hit;
    }

    /// <summary>页签标识：schema.table，重复双击只切页签不再开新的。</summary>
    public string Key { get; }

    public string Schema => _schema;

    public string Table => _table;

    /// <summary>本页当前结果与选中行，供复制为 INSERT/UPDATE 取数。</summary>
    public QueryResult? Result => _grid.Result;

    public int SelectedRowIndex => _grid.SelectedRowIndex;

    /// <summary>上次载入结果里被标成主键的列，复制为 UPDATE 时进 WHERE。</summary>
    public IReadOnlyList<string> KeyColumns { get; private set; } = Array.Empty<string>();

    private async Task CopyRowAsync(bool asUpdate)
    {
        var (message, error) = await CopyAsync(asUpdate);
        _summary.Text = message;
        _summary.Foreground = error ? Palette.Error : Palette.Success;
    }

    /// <summary>复制为语句：走预览再进剪贴板。</summary>
    private async Task CopySqlAsync(string mode)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var dialect = _session.Descriptor.Id.Contains("sqlite", StringComparison.OrdinalIgnoreCase)
            ? SqlDialect.Sqlite
            : SqlDialect.Postgres;
        var (message, error) = await RowCopy.CopyManyAsync(owner, _grid, _schema, _table, KeyColumns, mode, dialect);
        _summary.Text = message;
        _summary.Foreground = error ? Palette.Error : Palette.Success;
    }

    /// <summary>把选中行写进剪贴板，返回给状态栏的一句话。</summary>
    internal Task<(string Message, bool Error)> CopyAsync(bool asUpdate) =>
        RowCopy.CopyAsync(this, _grid, _schema, _table, KeyColumns, asUpdate);

    /// <summary>工具条右侧那行统计，外壳把它顺手拿去写状态栏。</summary>
    public string RowSummary => _summary.Text ?? string.Empty;

    internal string LastSqlForTest => _lastSql;

    /// <summary>载入完成后把行数摘要回写给主窗状态栏。</summary>
    internal Action<string>? StatusSink { get; set; }

    public Task ReloadAsync() => LoadAsync(_rowLimit);

    /// <summary>按 limit/offset 翻页；负方向到第一页为止。</summary>
    private async Task LoadPageAsync(int direction)
    {
        var next = _offset + direction * Math.Max(1, _rowLimit);        if (next < 0)
        {
            return;
        }

        _offset = next;
        await LoadAsync(_rowLimit);
    }

    internal async Task<string> DebugPageAsync(int direction)
    {
        await LoadPageAsync(direction);
        var first = _lastResult is { Rows.Count: > 0 } loaded && loaded.Rows[0].Length > 0
            ? loaded.Rows[0][0]?.ToString() ?? "null"
            : "-";
        return "PAGE offset=" + _offset + " rows=" + (_lastResult?.Rows.Count ?? 0)
               + " first=" + first
               + " prev=" + (_prev.IsEnabled ? 1 : 0) + " label=" + _pageLabel.Text;
    }

    /// <summary>跳到指定页，页码从 1 开始；非法页码不动。</summary>
    private async Task GoToPageAsync(int page)
    {
        if (page < 1)
        {
            return;
        }

        _offset = (page - 1) * Math.Max(1, _rowLimit);
        await LoadAsync(_rowLimit);
    }

    private void UpdatePageLabel()
    {
        var page = _offset / Math.Max(1, _rowLimit) + 1;
        _pageLabel.Text = _totalRows is { } total
            ? "第 " + page + " 页 · 共 " + total + " 行"
            : "第 " + page + " 页";
    }

    private string CountSql() =>
        "select count(*) from " + Quote(_schema) + "." + Quote(_table)
        + (string.IsNullOrEmpty(_whereClause) ? string.Empty : " where " + _whereClause) + ";";

    private async Task<long?> CountRowsAsync(bool showStatus)
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        _countCancel = cancel;
        _countRows.Content = "取消统计";
        try
        {
            var result = await _session.ExecuteAsync(CountSql(), cancel.Token);
            if (result.Rows.Count == 0 || result.Rows[0].Length == 0)
            {
                return _totalRows;
            }

            var total = System.Convert.ToInt64(result.Rows[0][0], CultureInfo.InvariantCulture);
            _totalRows = total;
            UpdatePageLabel();
            _lastPage.IsEnabled = _offset + (_lastResult?.Rows.Count ?? 0) < total;
            _more.IsVisible = _lastPage.IsEnabled && (_lastResult?.Rows.Count ?? 0) >= _rowLimit;
            if (showStatus)
            {
                StatusSink?.Invoke("总行数 " + total);
            }

            return total;
        }
        catch (OperationCanceledException)
        {
            StatusSink?.Invoke("统计总行数已取消或超过 20 秒");
            return null;
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke("统计总行数失败：" + ex.Message);
            return null;
        }
        finally
        {
            _countCancel = null;
            _countRows.Content = "总行数";
        }
    }

    /// <summary>与同 schema 下另一张表做行级内容比较；各取前 500 行，结果进比较窗。</summary>
    private async Task CompareWithOtherAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var other = await PromptWindow.ShowAsync(
            owner,
            "比较内容",
            "另一张表（同一 schema 下的表名）",
            _table,
            "比较",
            "各取前 500 行做行级比较；列结构不同时按列名交集比较。");
        if (string.IsNullOrWhiteSpace(other))
        {
            return;
        }

        var dialect = _session.Dialect;
        var leftSql = dialect.Page("select * from " + Qualified(_schema, _table), 500, 0);
        var rightQualified = string.IsNullOrEmpty(_schema)
            ? dialect.Quote(other)
            : dialect.Quote(_schema) + "." + dialect.Quote(other);
        var rightSql = dialect.Page("select * from " + rightQualified, 500, 0);

        QueryResult left;
        QueryResult right;
        try
        {
            left = await _session.ExecuteAsync(leftSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke("读取 " + _table + " 失败：" + ex.Message);
            return;
        }

        try
        {
            right = await _session.ExecuteAsync(rightSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke("读取 " + other + " 失败：" + ex.Message);
            return;
        }

        var diff = ResultSetDiff.Compare(left, right);
        new ResultCompareWindow(diff, _schema + "." + _table, other).Show(owner);
        StatusSink?.Invoke("比较完成：" + diff.Rows.Count + " 处差异");
    }

    private async Task GoToLastPageAsync()
    {
        var total = _totalRows ?? await CountRowsAsync(showStatus: false);
        if (total is not { } known || known <= 0)
        {
            if (total == 0)
            {
                await GoToPageAsync(1);
            }

            return;
        }

        _offset = (int)((known - 1) / Math.Max(1, _rowLimit) * Math.Max(1, _rowLimit));
        await LoadAsync(_rowLimit);
    }

    internal async Task<string> DebugCountAsync()
    {
        var total = await CountRowsAsync(showStatus: false);
        return "COUNT total=" + (total?.ToString(CultureInfo.InvariantCulture) ?? "-") + " label=" + _pageLabel.Text;
    }

    internal async Task<string> DebugLastPageAsync()
    {
        await GoToLastPageAsync();
        return "LASTPAGE offset=" + _offset + " rows=" + (_lastResult?.Rows.Count ?? 0)
               + " more=" + (_more.IsVisible ? 1 : 0) + " label=" + _pageLabel.Text;
    }

    internal async Task<string> DebugPageToAsync(int page)
    {
        await GoToPageAsync(page);
        return "GOTOPAGE page=" + page + " offset=" + _offset
               + " rows=" + (_lastResult?.Rows.Count ?? 0) + " label=" + _pageLabel.Text;
    }

    /// <summary>列管理的入口按钮：图标加隐藏数量，Flyout 每次打开按当前列重建。</summary>
    private Control BuildColumnsButton()
    {
        _hiddenBadge.FontSize = 10;
        _hiddenBadge.Foreground = Palette.Muted;
        _hiddenBadge.VerticalAlignment = VerticalAlignment.Center;

        _columnsButton.Classes.Add("icon");
        _columnsButton.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children = { Icons.View("columns", Tokens.Icon, Palette.Text), _hiddenBadge },
        };
        ToolTip.SetTip(_columnsButton, "列管理：显隐、排序、固定首列");

        var flyout = new MenuFlyout();
        flyout.Opening += (_, _) => FillColumnsFlyout(flyout);
        _columnsButton.Flyout = flyout;
        return _columnsButton;
    }

    /// <summary>自检：把列管理弹层打开，供截图复核。</summary>
    internal void DebugOpenColumns()
    {
        if (_columnsButton.Flyout is { } flyout)
        {
            flyout.ShowAt(_columnsButton);
        }
    }

    private void FillColumnsFlyout(MenuFlyout flyout)
    {
        flyout.Items.Clear();
        var names = _grid.ColumnNames;
        if (names.Count == 0)
        {
            flyout.Items.Add(new MenuItem { Header = "还没有结果集", IsEnabled = false });
            return;
        }

        var layout = TableColumnStates.Get(Key);
        for (var i = 0; i < names.Count; i++)
        {
            var index = i;
            var name = names[i];
            var box = new CheckBox
            {
                Content = name,
                IsChecked = _grid.IsColumnVisible(index),
                Margin = new Thickness(0, 1, 0, 1),
            };
            box.IsCheckedChanged += (_, _) =>
            {
                _grid.SetColumnVisible(index, box.IsChecked == true);
                PersistColumnLayout();
            };

            var up = new Button { Content = Icons.View("chevron-up", Tokens.IconSmall, Palette.Muted), Classes = { "icon" } };
            up.Click += (_, _) =>
            {
                var position = _grid.DisplayPosition(index);
                _grid.MoveColumn(index, position - 1);
                PersistColumnLayout();
                FillColumnsFlyout(flyout);
            };
            var down = new Button { Content = Icons.View("chevron-down", Tokens.IconSmall, Palette.Muted), Classes = { "icon" } };
            down.Click += (_, _) =>
            {
                var position = _grid.DisplayPosition(index);
                _grid.MoveColumn(index, position + 1);
                PersistColumnLayout();
                FillColumnsFlyout(flyout);
            };

            var row = new DockPanel { LastChildFill = true };
            var arrows = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 0,
                Children = { up, down },
            };
            DockPanel.SetDock(arrows, Dock.Right);
            row.Children.Add(arrows);
            row.Children.Add(box);
            flyout.Items.Add(new MenuItem { Header = row });
        }

        var freeze = new CheckBox { Content = "固定首列", IsChecked = layout.FreezeFirst, Margin = new Thickness(0, 6, 0, 0) };
        freeze.IsCheckedChanged += (_, _) =>
        {
            _freezeFirst = freeze.IsChecked == true;
            _grid.FreezeFirstColumn(_freezeFirst);
            PersistColumnLayout();
        };
        flyout.Items.Add(new Separator());
        flyout.Items.Add(new MenuItem { Header = freeze });

        var showAll = new MenuItem { Header = "全部显示" };
        showAll.Click += (_, _) =>
        {
            for (var i = 0; i < _grid.ColumnNames.Count; i++)
            {
                _grid.SetColumnVisible(i, true);
            }

            PersistColumnLayout();
            FillColumnsFlyout(flyout);
        };
        flyout.Items.Add(showAll);
    }

    /// <summary>显隐与顺序按列名保存，重查后按名字还原，不跟着列序号漂。</summary>
    private void PersistColumnLayout(IReadOnlyList<string>? displayOrder = null)
    {
        var names = _grid.ColumnNames;
        var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < names.Count; i++)
        {
            if (!_grid.IsColumnVisible(i))
            {
                hidden.Add(names[i]);
            }
        }

        var freeze = _freezeFirst;
        var order = displayOrder ?? _grid.DisplayColumnNames;
        TableColumnStates.Save(Key, new ColumnLayout(hidden, order.ToList(), freeze));
        _hiddenBadge.Text = hidden.Count > 0 ? hidden.Count.ToString() : string.Empty;
    }

    private void ApplyColumnLayout()
    {
        var layout = TableColumnStates.Get(Key);
        if (layout.Order.Count > 0)
        {
            _applyingLayout = true;
            try
            {
                _grid.ReorderByNames(layout.Order);
            }
            finally
            {
                _applyingLayout = false;
            }
        }

        var names = _grid.ColumnNames;
        for (var i = 0; i < names.Count; i++)
        {
            _grid.SetColumnVisible(i, !layout.Hidden.Contains(names[i]));
        }

        _freezeFirst = layout.FreezeFirst;
        _grid.FreezeFirstColumn(_freezeFirst);
        _hiddenBadge.Text = layout.Hidden.Count > 0 ? layout.Hidden.Count.ToString() : string.Empty;
    }

    private async Task LoadAsync(int limit)
    {
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();
        var token = _loadCts.Token;
        _stop.IsEnabled = true;
        _summary.Text = "载入中…";
        try
        {
            if (_columns.Count == 0)
            {
                _columns = await LoadColumnsAsync();
            }

            var keyOrder = _columns.Where(static column => column.IsPrimaryKey)
                .OrderBy(static column => column.Ordinal)
                .Select(column => Quote(column.Name))
                .ToArray();
            var orderBy = !string.IsNullOrEmpty(_orderByClause)
                ? _orderByClause
                : _orders.Count > 0
                    ? string.Join(", ", _orders.Select(order => Quote(order.Column) + (order.Descending ? " desc" : " asc")))
                    // 翻页必须稳定：用户没指定排序时按主键排，避免 offset 跨页重复或漏行。
                    : string.Join(", ", keyOrder);
            if (orderBy.Length == 0 && _session.Dialect.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase))
            {
                // offset/fetch 没有 order by 就是一条错 SQL，宁可在本地拒绝，
                // 也不把“看起来像分页失败”的服务器报错丢给用户。
                throw new ProviderException(
                    ProviderErrorKind.Unknown,
                    "该表没有主键，SQL Server 的 offset/fetch 分页必须先排序：点一下列头排序再翻页");
            }

            var baseSelect = "select * from " + Quote(_schema) + "." + Quote(_table)
                              + (string.IsNullOrEmpty(_whereClause) ? string.Empty : " where " + _whereClause)
                              + (string.IsNullOrEmpty(orderBy) ? string.Empty : " order by " + orderBy);
            var sql = _session.Dialect.Page(baseSelect, limit, _offset) + ";";            _lastSql = sql;
            var result = await _session.ExecuteAsync(sql, token);
            _grid.SortOrders = _orders.ToArray();
            _grid.SetResult(result);
            ApplyColumnLayout();
            _lastResult = result;
            KeyColumns = result.Columns.Where(static c => c.IsPrimaryKey).Select(static c => c.Name).ToArray();
            if (_columns.Count == 0)
            {
                _columns = await LoadColumnsAsync();
            }
            _grid.TargetColumns = _columns;
            _grid.TargetSchema = _schema;
            _grid.TargetTable = _table;
            if (KeyColumns.Count == 0)
            {
                KeyColumns = _columns.Where(static c => c.IsPrimaryKey).Select(static c => c.Name).ToArray();
            }

            UpdateEditability(result);
            _grid.UpdateCopyEnabled = KeyColumns.Count > 0;
            _grid.UpdateCopyHint = "该表没有主键，只能生成 INSERT";
            _foreignKeys = await LoadForeignKeysAsync();

            var text = result.Rows.Count + " 行 · " + result.Columns.Count + " 列 · "
                       + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";
            if (result.Truncated || result.Rows.Count >= limit)
            {
                text += " · 上限 " + limit;
            }

            _baseSummary = text;
            _more.IsVisible = result.Rows.Count >= limit
                              && (_totalRows is not { } knownTotal || _offset + result.Rows.Count < knownTotal);
            _prev.IsEnabled = _offset > 0;
            _firstPage.IsEnabled = _offset > 0;
            _lastPage.IsEnabled = _totalRows is not { } lastTotal || _offset + result.Rows.Count < lastTotal;
            UpdatePageLabel();
            var signature = (_whereClause, _orderByClause);
            if (_historyEntries.Count == 0 || _historyEntries[0] != signature)
            {
                _historyEntries.Insert(0, signature);
                if (_historyEntries.Count > 12)
                {
                    _historyEntries.RemoveAt(_historyEntries.Count - 1);
                }
            }

            UpdateSummary();
            StatusSink?.Invoke("已打开 " + _schema + "/" + _table + " · " + _baseSummary);
        }
        catch (OperationCanceledException)
        {
            _summary.Text = "已取消读取";
        }
        catch (ProviderException ex)
        {
            _summary.Text = ex.Message;
        }
        catch (Exception ex)
        {
            _summary.Text = ex.Message;
        }
        finally
        {
            _stop.IsEnabled = false;
        }
    }

    /// <summary>筛选生效时在统计前补“x / y 行”，清空后回到原始统计。</summary>
    /// <summary>点列头按该列回库排序，Shift 追加为多列；只改 ORDER BY，条件保持原样。</summary>
    private async Task SortByColumnAsync(int index, bool append, bool? descending = null)
    {
        var names = _grid.ColumnNames;
        if (index < 0 || index >= names.Count)
        {
            return;
        }

        var name = names[index];
        var existing = _orders.FindIndex(order => order.Column.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (!append)
        {
            var target = descending ?? (existing >= 0 && !_orders[existing].Descending);
            _orders.Clear();
            _orders.Add((name, target));
        }
        else if (existing >= 0)
        {
            _orders[existing] = (name, !_orders[existing].Descending);
        }
        else
        {
            _orders.Add((name, false));
        }

        _orderByClause = string.Empty;
        _offset = 0;
            _totalRows = null;
        _orderBy.Text = string.Join(", ", _orders.Select(order => Quote(order.Column) + (order.Descending ? " desc" : " asc")));
        await ReloadAsync();
    }

    /// <summary>自检：给某列勾一个取值，验证“本页命中”与列头计数。</summary>
    internal void DebugFilterColumn(int column, string value)
    {
        _grid.SetValueFilter(column, new[] { value });
        UpdateSummary();
        Console.WriteLine("COLFILTER=" + column + " HIT=" + _grid.ColumnHitCount(column) + " VISIBLE=" + _grid.VisibleRowCount + " SUMMARY=" + _summary.Text);
    }

    /// <summary>自检：模拟把某列拖到指定位置，再重查验证顺序按名字还原。</summary>
    internal async Task DebugDragColumnAsync(int index, int target)
    {
        _grid.MoveColumn(index, target);
        PersistColumnLayout(_grid.DisplayColumnNames);
        Console.WriteLine("DRAG_SAVED=" + string.Join(",", _grid.DisplayColumnNames));
        await ReloadAsync();
        await Task.Delay(300);
        Console.WriteLine("DRAG_RELOADED=" + string.Join(",", _grid.DisplayColumnNames));
    }

    /// <summary>自检：列头点击的回库排序。</summary>
    internal Task DebugSortColumnAsync(int column) => SortByColumnAsync(column, false);

    internal ResultGridView Grid => _grid;

    internal string DebugGridColumnOps() => _grid.DebugGridColumnOps();

    internal string DebugEditableOps() => _grid.DebugEditableOps();

    internal string DebugExtendedFormats() => _grid.DebugExtendedFormats();

    /// <summary>自检：点「取更多」升一档并重载。</summary>
    internal async Task DebugTakeMoreAsync()
    {
        if (!_more.IsVisible)
        {
            Console.WriteLine("MORE=HIDDEN ROWS=" + (_lastResult is null ? 0 : _lastResult.Rows.Count) + " LIMIT=" + _rowLimit);
            return;
        }

        _limit.SelectedIndex++;
        await Task.Delay(1200);
        Console.WriteLine("MORE=ROWS " + (_lastResult is null ? 0 : _lastResult.Rows.Count) + " LIMIT=" + _rowLimit + " VISIBLE_MORE=" + _more.IsVisible + " SUMMARY=" + _summary.Text);
    }

    private void UpdateSummary()
    {
        if (_lastResult is null)
        {
            return;
        }

        _summary.Foreground = Palette.Muted;
        var server = string.IsNullOrEmpty(_whereClause) ? string.Empty : " · 条件 " + _whereClause;
        var sort = _orders.Count == 0
            ? string.Empty
            : " · 排序 " + string.Join(", ", _orders.Select(order => order.Column + (order.Descending ? " ↓" : " ↑")));
        _summary.Text = _grid.HasLocalView
            ? "本页命中 " + _grid.VisibleRowCount + " / " + _lastResult.Rows.Count + " 行" + server + sort
            : _baseSummary + server + sort;
    }

    /// <summary>自检用：写入服务端 WHERE 并重新取数。</summary>
    internal Control DebugFilterPanel(int index) => _grid.DebugFilterPanel(index);

    internal bool DebugOpenHeaderFilter(int index) => _grid.DebugOpenHeaderFilter(index);

    internal bool DebugCheckHeaderFilterValue(string value) => _grid.DebugCheckHeaderFilterValue(value);

    internal string DebugFilterState =>
        "VISIBLE=" + _grid.VisibleRowCount + " HASFILTER=" + _grid.HasLocalView + " SUMMARY=" + _summary.Text;

    internal async Task SetWhereForTestAsync(string where)
    {
        _where.Text = where;
        _whereClause = where.Trim();
        _offset = 0;
            _totalRows = null;
        await ReloadAsync();
        Console.WriteLine("WHERE=" + _whereClause + " ROWS=" + (_lastResult?.Rows.Count ?? 0) + " SUMMARY=" + _summary.Text);
    }

    /// <summary>自检用：直接写入筛选词。</summary>
    internal void SetFilterForTest(string text) => _filter.Text = text;

    /// <summary>结果集不带主键标记时，回查一次列元数据；视图没有主键就返回空。</summary>
    private async Task<IReadOnlyList<ColumnInfo>> LoadColumnsAsync()
    {
        try
        {
            return await _session.GetColumnsAsync(_schema, _table, CancellationToken.None);
        }
        catch (ProviderException)
        {
            return Array.Empty<ColumnInfo>();
        }
    }

    /// <summary>
    /// 能不能就地改：会话不是只读、表有主键、且主键列都在当前结果里（要用它定位行）。
    /// 视图或不带主键的结果一律只读，规则与查询结果区一致。
    /// </summary>
    private void UpdateEditability(QueryResult result)
    {
        if (_grid.HasEdits)
        {
            return;
        }

        var visible = result.Columns.Select(static column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var locatable = KeyColumns.Count > 0 && KeyColumns.All(visible.Contains);
        _grid.Editable = !_session.ReadOnly && locatable;
    }

    private void UpdateEditBar()
    {
        _editBar.IsVisible = _grid.HasEdits;
        _editSummary.Text = _grid.EditCount + " 处改动 · 提交前不写库";
        _undo.IsEnabled = _grid.CanUndo;
        _redo.IsEnabled = _grid.CanRedo;
    }

    /// <summary>把待提交的改动逐行写成 UPDATE，成功后重新取数。</summary>
    private async Task CommitAsync()
    {
        if (!_grid.HasEdits || _lastResult is null)
        {
            return;
        }

        if (_columns.Count == 0)
        {
            _summary.Text = "没有读到表结构，无法生成 UPDATE";
            _summary.Foreground = Palette.Error;
            return;
        }

        var issues = _grid.Issues;
        if (issues.Count > 0)
        {
            // 形状没过就不发请求，用户改到能解析为止
            _summary.Text = "有 " + issues.Count + " 处值格式不符：" + string.Join("；", issues.Take(3));
            _summary.Foreground = Palette.Error;
            return;
        }

        var names = _lastResult.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            foreach (var (row, cells) in _grid.PendingEdits())
            {
                var changes = new List<CellChange>();
                foreach (var (column, value) in cells)
                {
                    if (column >= 0 && column < names.Length)
                    {
                        changes.Add(new CellChange(names[column], value));
                    }
                }

                if (changes.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var plan = UpdatePlanner.Plan(_schema, _table, _columns, originals, changes);
                var outcome = await _session.ExecuteWithParametersAsync(
                    plan.Sql,
                    plan.Parameters,
                    SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
            }

            _grid.ClearEdits();
            UpdateEditBar();
            await ReloadAsync();
            _summary.Foreground = Palette.Success;
            _summary.Text = "已提交 " + affected + " 行修改";
        }
        catch (ProviderException ex)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "提交失败：" + ex.Message;
        }
    }

    /// <summary>自检用：改一格，再读改动条状态。</summary>
    internal string DebugEditCell(int row, int column, object? value)
    {
        _grid.SetCellValue(row, column, value);
        UpdateEditBar();
        return "EDITS=" + _grid.EditCount + " EDITABLE=" + _grid.Editable;
    }

    /// <summary>自检用：真的提交回库。</summary>
    internal async Task<bool> DebugCommitAsync()
    {
        if (!_grid.HasEdits)
        {
            return false;
        }

        await CommitAsync();
        Console.WriteLine("TABLE_SUMMARY=" + _summary.Text);
        return !_grid.HasEdits;
    }

    /// <summary>外键元数据；失败就当没有，不影响看数据。</summary>
    private async Task<IReadOnlyList<ForeignKeyInfo>> LoadForeignKeysAsync()
    {
        try
        {
            return await _session.GetForeignKeysAsync(_schema, _table, CancellationToken.None);
        }
        catch (ProviderException)
        {
            return Array.Empty<ForeignKeyInfo>();
        }
    }

    /// <summary>自检用：双击第 column 列，模拟外键跳转。</summary>
    internal void ActivateCellForTest(int column)
    {
        _grid.SelectRow(0);
        OnCellActivated(column);
    }

    internal IReadOnlyList<ForeignKeyInfo> ForeignKeysForTest => _foreignKeys;

    /// <summary>限定名：把 schema 与表名都加引号，避免大小写与关键字冲突。</summary>
    internal string Qualified(string schema, string table) =>
        string.IsNullOrEmpty(schema) ? Quote(table) : Quote(schema) + "." + Quote(table);

    private string Quote(string identifier) => _session.Dialect.Quote(identifier);
}








