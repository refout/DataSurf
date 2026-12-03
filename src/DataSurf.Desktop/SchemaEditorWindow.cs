using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop;

/// <summary>
/// 表结构编辑：左侧当前结构，右侧将要执行的 DDL；提交前核对结构摘要，
/// 有变化就中止，执行放在一个事务里。
/// </summary>
internal sealed class SchemaEditorWindow : Window
{
    private readonly IDbSession _session;
    private readonly string _schema;
    private readonly string _table;
    private readonly IReadOnlyList<ColumnInfo> _current;
    private readonly IReadOnlyList<IndexInfo> _currentIndexes;
    private readonly string _fingerprint;
    private readonly List<ColumnRow> _rows = new();
    private readonly List<IndexRow> _indexRows = new();
    private readonly StackPanel _columnsPanel = new() { Spacing = 6 };
    private readonly StackPanel _indexesPanel = new() { Spacing = 6 };
    private readonly TextBox _ddl = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        FontSize = 12,
        TextWrapping = TextWrapping.NoWrap,
        Height = 180,
    };
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = Palette.Muted };
    private readonly TextBox _newName = new() { PlaceholderText = "新列名", Width = 140 };
    private readonly TextBox _newType = new() { PlaceholderText = "类型，例如 text / int4", Width = 160 };
    private readonly CheckBox _newNullable = new() { Content = "可空", IsChecked = true, FontSize = 12 };
    private readonly TextBox _indexName = new() { PlaceholderText = "索引名", Width = 140 };
    private readonly TextBox _indexColumns = new() { PlaceholderText = "列名，逗号分隔", Width = 200 };
    private readonly CheckBox _indexUnique = new() { Content = "唯一", FontSize = 12 };
    private readonly Button _submit = new() { Content = "提交变更", MinWidth = 96 };

    private sealed record ColumnRow(ColumnInfo? Original, TextBox Name, TextBox Type, CheckBox Nullable, CheckBox Drop);

    private sealed record IndexRow(IndexInfo Original, CheckBox Keep);

    public SchemaEditorWindow(
        IDbSession session,
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyList<IndexInfo> indexes)
    {
        _session = session;
        _schema = schema;
        _table = table;
        _current = columns;
        _currentIndexes = indexes;
        _fingerprint = SchemaDiff.Fingerprint(columns, indexes);

        Title = "修改表结构 · " + table;
        Width = 860;
        Height = 720;
        MinHeight = 560;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        foreach (var column in columns)
        {
            _rows.Add(BuildRow(column));
        }

        foreach (var index in indexes.Where(index => !index.IsPrimary))
        {
            _indexRows.Add(BuildIndexRow(index));
        }

        _submit.Click += async (_, _) => await SubmitAsync();
        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var addColumn = new Button { Content = "添加列", MinHeight = 0, Padding = new Thickness(10, 4) };
        addColumn.Click += (_, _) => AddColumn();
        var addIndex = new Button { Content = "添加索引", MinHeight = 0, Padding = new Thickness(10, 4) };
        addIndex.Click += (_, _) => AddIndex();

        var body = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Label("列（类型与原表一致，删除即生成 drop column）"),
                new Border
                {
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8),
                    Child = new ScrollViewer { Content = _columnsPanel, MaxHeight = 260 },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { _newName, _newType, _newNullable, addColumn },
                },
                Label("索引"),
                new Border
                {
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8),
                    Child = new ScrollViewer { Content = _indexesPanel, MaxHeight = 140 },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { _indexName, _indexColumns, _indexUnique, addIndex },
                },
                Label("将要执行"),
                new Border
                {
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Child = _ddl,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { _status, close, _submit },
                },
            },
        };

        Content = new ScrollViewer { Content = body, Margin = new Thickness(16) };
        Rebuild();
    }

    private ColumnRow BuildRow(ColumnInfo? column)
    {
        var name = new TextBox
        {
            Text = column?.Name ?? string.Empty,
            Width = 150,
            IsReadOnly = column is not null,
        };
        var type = new TextBox { Text = column?.TypeName ?? string.Empty, Width = 170 };
        var nullable = new CheckBox { Content = "可空", IsChecked = column?.Nullable ?? true, FontSize = 12 };
        var drop = new CheckBox { Content = "删除", FontSize = 12 };
        foreach (var control in new Control[] { name, type, nullable, drop })
        {
            Attach(control);
        }

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                name,
                type,
                nullable,
                drop,
                new TextBlock
                {
                    Text = column?.IsPrimaryKey == true ? "PK" : string.Empty,
                    FontSize = 11,
                    Foreground = Palette.Faint,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };
        _columnsPanel.Children.Add(row);
        return new ColumnRow(column, name, type, nullable, drop);
    }

    private IndexRow BuildIndexRow(IndexInfo index)
    {
        var keep = new CheckBox
        {
            Content = index.Name + " (" + string.Join(", ", index.Columns) + (index.IsUnique ? "，唯一" : string.Empty) + ")",
            IsChecked = true,
            FontSize = 12,
        };
        keep.IsCheckedChanged += (_, _) => Rebuild();
        _indexesPanel.Children.Add(keep);
        return new IndexRow(index, keep);
    }

    private void Attach(Control control)
    {
        switch (control)
        {
            case TextBox textBox:
                textBox.TextChanged += (_, _) => Rebuild();
                break;
            case CheckBox checkBox:
                checkBox.IsCheckedChanged += (_, _) => Rebuild();
                break;
        }
    }

    private void AddColumn()
    {
        if (string.IsNullOrWhiteSpace(_newName.Text) || string.IsNullOrWhiteSpace(_newType.Text))
        {
            _status.Text = "新列要有名字和类型";
            return;
        }

        _rows.Add(BuildRow(new ColumnInfo(_newName.Text.Trim(), _newType.Text.Trim(), _newNullable.IsChecked == true, _rows.Count + 1)));
        // 新列要能编辑名字：上面按“已有列”建会把名字锁住，这里放开
        var last = _columnsPanel.Children[^1] as StackPanel;
        if (last?.Children[0] is TextBox nameBox)
        {
            nameBox.IsReadOnly = false;
        }

        _newName.Text = string.Empty;
        _newType.Text = string.Empty;
        Rebuild();
    }

    private void AddIndex()
    {
        if (string.IsNullOrWhiteSpace(_indexName.Text) || string.IsNullOrWhiteSpace(_indexColumns.Text))
        {
            _status.Text = "索引要有名字和列";
            return;
        }

        var columns = _indexColumns.Text.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(static part => part.Trim())
            .ToArray();
        _indexRows.Add(BuildIndexRow(new IndexInfo(_indexName.Text.Trim(), columns, _indexUnique.IsChecked == true, false)));
        _indexName.Text = string.Empty;
        _indexColumns.Text = string.Empty;
        Rebuild();
    }

    private IReadOnlyList<ColumnSpec> DesiredColumns() => _rows
        .Select(row => new ColumnSpec(
            row.Name.Text?.Trim() ?? string.Empty,
            row.Type.Text?.Trim() ?? string.Empty,
            row.Nullable.IsChecked == true,
            row.Original is not null && row.Drop.IsChecked == true))
        .Where(spec => spec.Name.Length > 0 && spec.TypeName.Length > 0)
        .ToArray();

    private IReadOnlyList<IndexSpec> DesiredIndexes() => _indexRows
        .Where(row => row.Keep.IsChecked == true)
        .Select(row => new IndexSpec(row.Original.Name, row.Original.Columns, row.Original.IsUnique))
        .ToArray();

    private void Rebuild()
    {
        try
        {
            var statements = SchemaDiff.Build(
                _session.Descriptor.Id,
                _schema,
                _table,
                _current,
                DesiredColumns(),
                _currentIndexes,
                DesiredIndexes());
            _ddl.Text = statements.Count == 0 ? "-- 还没有变更" : string.Join(";\n\n", statements) + ";";
            _status.Text = statements.Count == 0 ? "没有变更" : statements.Count + " 条 DDL";
            _submit.IsEnabled = statements.Count > 0;
        }
        catch (ProviderException ex)
        {
            _ddl.Text = "-- " + ex.Message;
            _status.Text = ex.Message;
            _submit.IsEnabled = false;
        }
    }

    private async Task SubmitAsync()
    {
        var desired = DesiredColumns();
        var statements = SchemaDiff.Build(
            _session.Descriptor.Id,
            _schema,
            _table,
            _current,
            desired,
            _currentIndexes,
            DesiredIndexes());
        if (statements.Count == 0)
        {
            return;
        }

        var hasRows = false;
        try
        {
            var count = await _session.ExecuteAsync("select count(*) from \"" + _schema + "\".\"" + _table + "\"", CancellationToken.None);
            hasRows = count.Rows.Count > 0 && Convert.ToInt64(count.Rows[0][0], System.Globalization.CultureInfo.InvariantCulture) > 0;
            SchemaDiff.EnsureAddable(_current, desired, hasRows);
        }
        catch (ProviderException ex)
        {
            _status.Text = ex.Message;
            return;
        }

        // 提交前重读结构：别人加过列就整体中止
        var freshColumns = await _session.GetColumnsAsync(_schema, _table, CancellationToken.None);
        var freshIndexes = await _session.GetIndexesAsync(_schema, _table, CancellationToken.None);
        if (SchemaDiff.Fingerprint(freshColumns, freshIndexes) != _fingerprint)
        {
            _status.Text = "表结构已变化，已中止；请关闭后重新打开编辑器";
            return;
        }

        var approved = await ConfirmWindow.ShowAsync(
            this,
            "提交结构变更",
            "以下 DDL 将在单个事务内对 " + _schema + "." + _table + " 执行，批准只对本次有效。",
            string.Join(";\n", statements));
        if (!approved)
        {
            _status.Text = "未获批准，未执行任何 DDL";
            return;
        }

        _submit.IsEnabled = false;
        try
        {
            await _session.BeginAsync(CancellationToken.None);
            foreach (var statement in statements)
            {
                await _session.ExecuteAsync(statement, CancellationToken.None);
            }

            await _session.CommitAsync(CancellationToken.None);
            _status.Text = "已执行 " + statements.Count + " 条 DDL";
            Close(true);
        }
        catch (ProviderException ex)
        {
            if (_session.InTransaction)
            {
                await _session.RollbackAsync(CancellationToken.None);
            }

            _status.Text = "已回滚：" + ex.Message;
            _submit.IsEnabled = true;
        }
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = Palette.Muted,
    };
}


