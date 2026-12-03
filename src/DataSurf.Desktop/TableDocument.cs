using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;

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
    private readonly TextBlock _title = new();
    private readonly Button _refresh = new();
    private readonly ComboBox _limit = new();
    private readonly TextBox _filter = new();
    private readonly TextBox _where = new();
    private readonly Border _editBar = new();
    private readonly TextBlock _editSummary = new();
    private int _rowLimit = DefaultLimit;
    private QueryResult? _lastResult;
    private string _baseSummary = string.Empty;
    private IReadOnlyList<ForeignKeyInfo> _foreignKeys = Array.Empty<ForeignKeyInfo>();
    private IReadOnlyList<ColumnInfo> _columns = Array.Empty<ColumnInfo>();
    private string _whereClause = string.Empty;

    public TableDocument(IDbSession session, string schema, string table)
    {
        _session = session;
        _schema = schema;
        _table = table;
        Key = string.IsNullOrEmpty(schema) ? table : schema + "." + table;

        _title.Text = Key;
        _title.FontSize = 12;
        _title.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _title.Foreground = Palette.TextStrong;
        _title.VerticalAlignment = VerticalAlignment.Center;

        _refresh.Content = Icons.View("refresh", Tokens.Icon, Palette.Muted);
        _refresh.Classes.Add("icon");
        _refresh.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_refresh, "重新载入数据");
        _refresh.Click += async (_, _) => await ReloadAsync();

        _limit.ItemsSource = new[] { "100", "500", "1 000", "5 000" };
        _limit.SelectedIndex = 1;
        _limit.VerticalAlignment = VerticalAlignment.Center;
        _limit.SelectionChanged += async (_, _) =>
        {
            var text = (_limit.SelectedItem as string ?? "500").Replace(" ", string.Empty);
            if (int.TryParse(text, out var limit) && limit > 0 && limit != _rowLimit)
            {
                _rowLimit = limit;
                await ReloadAsync();
            }
        };

        _summary.FontSize = 12;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;
        _summary.Margin = new Thickness(0, 0, 12, 0);

        _filter.PlaceholderText = "输入文本";
        _filter.Width = 130;
        _filter.VerticalAlignment = VerticalAlignment.Center;
        _filter.TextChanged += (_, _) =>
        {
            _grid.SetFilter(_filter.Text);
            UpdateSummary();
        };

        _where.PlaceholderText = "例如 status = 'active'";
        _where.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _where.Width = 240;
        _where.VerticalAlignment = VerticalAlignment.Center;
        _where.KeyDown += async (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                e.Handled = true;
                _whereClause = (_where.Text ?? string.Empty).Trim();
                await ReloadAsync();
            }
        };

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            Children = { _title, _refresh, Divider() },
        };

        // 过滤分两种：本页只在已取到的行里筛文本，条件会回库重查
        var tools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 0, 0),
            Children =
            {
                Caption("行数"),
                _limit,
                Divider(),
                Caption("本页"),
                _filter,
                Divider(),
                Caption("条件"),
                _where,
            },
        };

        var row = new DockPanel
        {
            Background = Palette.SurfaceAlt,
            LastChildFill = false,
        };
        DockPanel.SetDock(left, Dock.Left);
        row.Children.Add(left);
        DockPanel.SetDock(tools, Dock.Left);
        row.Children.Add(tools);
        DockPanel.SetDock(_summary, Dock.Right);
        row.Children.Add(_summary);

        var bar = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = row,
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
        DockPanel.SetDock(_editBar, Dock.Bottom);
        body.Children.Add(_editBar);
        body.Children.Add(_grid);

        Content = body;

        _grid.EditsChanged += UpdateEditBar;
        _grid.CopySqlRequested += (mode, _, _) => _ = CopySqlAsync(mode);
        _grid.CellActivated += OnCellActivated;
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

    /// <summary>双击外键单元格：请求外壳打开被引用的那张表并定位到这一行。</summary>
    public event Action<ForeignKeyInfo, object?>? ForeignKeyJumpRequested;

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

    public Task ReloadAsync() => LoadAsync(_rowLimit);

    private async Task LoadAsync(int limit)
    {
        _summary.Text = "载入中…";
        try
        {
            var sql = "select * from " + Quote(_schema) + "." + Quote(_table)
                      + (string.IsNullOrEmpty(_whereClause) ? string.Empty : " where " + _whereClause)
                      + " limit " + limit + ";";
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            _grid.SetResult(result);
            _lastResult = result;
            KeyColumns = result.Columns.Where(static c => c.IsPrimaryKey).Select(static c => c.Name).ToArray();
            _columns = await LoadColumnsAsync();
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
            UpdateSummary();
        }
        catch (ProviderException ex)
        {
            _summary.Text = ex.Message;
        }
        catch (Exception ex)
        {
            _summary.Text = ex.Message;
        }
    }

    /// <summary>筛选生效时在统计前补“x / y 行”，清空后回到原始统计。</summary>
    private void UpdateSummary()
    {
        if (_lastResult is null)
        {
            return;
        }

        _summary.Foreground = Palette.Muted;
        _summary.Text = string.IsNullOrWhiteSpace(_filter.Text)
            ? _baseSummary
            : _grid.VisibleRowCount + " / " + _lastResult.Rows.Count + " 行 · 本页筛选";
    }

    /// <summary>自检用：写入服务端 WHERE 并重新取数。</summary>
    internal async Task SetWhereForTestAsync(string where)
    {
        _where.Text = where;
        _whereClause = where.Trim();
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
    internal static string Qualified(string schema, string table) =>
        string.IsNullOrEmpty(schema) ? Quote(table) : Quote(schema) + "." + Quote(table);

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
