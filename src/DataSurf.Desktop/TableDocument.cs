using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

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
    private int _rowLimit = DefaultLimit;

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

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            Children = { _title, _refresh },
        };

        var limitBox = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            Children =
            {
                new TextBlock
                {
                    Text = "行数",
                    FontSize = 12,
                    Foreground = Palette.Faint,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _limit,
            },
        };

        var tools = new DockPanel
        {
            Background = Palette.SurfaceAlt,
            LastChildFill = false,
        };
        DockPanel.SetDock(left, Dock.Left);
        tools.Children.Add(left);
        DockPanel.SetDock(limitBox, Dock.Left);
        tools.Children.Add(limitBox);
        DockPanel.SetDock(_summary, Dock.Right);
        tools.Children.Add(_summary);

        var bar = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = tools,
        };

        var body = new DockPanel { Background = Palette.Background };
        DockPanel.SetDock(bar, Dock.Top);
        body.Children.Add(bar);
        body.Children.Add(_grid);

        Content = body;
    }

    /// <summary>页签标识：schema.table，重复双击只切页签不再开新的。</summary>
    public string Key { get; }

    /// <summary>工具条右侧那行统计，外壳把它顺手拿去写状态栏。</summary>
    public string RowSummary => _summary.Text ?? string.Empty;

    public Task ReloadAsync() => LoadAsync(_rowLimit);

    private async Task LoadAsync(int limit)
    {
        _summary.Text = "载入中…";
        try
        {
            var sql = "select * from " + Quote(_schema) + "." + Quote(_table) + " limit " + limit + ";";
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            _grid.SetResult(result);
            var text = result.Rows.Count + " 行 · " + result.Columns.Count + " 列 · "
                       + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";
            if (result.Truncated || result.Rows.Count >= limit)
            {
                text += " · 上限 " + limit;
            }

            _summary.Text = text;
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

    /// <summary>标识符按 SQL 双引号引用，表名里有大写或特殊字符也不会被折叠成小写。</summary>
    /// <summary>限定名：把 schema 与表名都加引号，避免大小写与关键字冲突。</summary>
    internal static string Qualified(string schema, string table) =>
        string.IsNullOrEmpty(schema) ? Quote(table) : Quote(schema) + "." + Quote(table);

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
