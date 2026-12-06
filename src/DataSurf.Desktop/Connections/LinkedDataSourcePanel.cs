using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Connections;

/// <summary>列映射一行：源列/类型对照目标列/类型，是否按同名对齐。</summary>
internal sealed record ColumnMappingRow(
    string SourceColumn,
    string SourceType,
    string TargetColumn,
    string TargetType,
    bool Matched);

/// <summary>
/// 链接数据源与 DDL 映射面板：选源/目标连接与表，按同名对齐列、判断同构，
/// 预览目标端建表 DDL；映射持久化到 <see cref="LinkedMappingStore"/>，可重载、清除、定位源数据源。
/// 破坏性建表不在面板内自动执行：只出 DDL 预览，落库须另走明确确认流程。
/// </summary>
internal sealed class LinkedDataSourcePanel : Window
{
    private readonly IReadOnlyList<SavedConnection> _saved;
    private readonly Func<string, Task<(IDbSession Session, bool Owned)>> _openSession;
    private readonly LinkedMappingStore _store;

    private readonly ComboBox _sourceConn = CreateCombo();
    private readonly ComboBox _targetConn = CreateCombo();
    private readonly ComboBox _sourceTable = CreateCombo();
    private readonly ComboBox _targetTable = CreateCombo();
    private readonly ListBox _mappingList = new() { Height = 180 };
    private readonly TextBox _ddlPreview = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        FontFamily = new FontFamily(Palette.MonoFont),
        FontSize = 12,
        Height = 160,
        TextWrapping = TextWrapping.Wrap,
        VerticalContentAlignment = VerticalAlignment.Top,
    };
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = Palette.Muted, TextWrapping = TextWrapping.Wrap };
    private readonly ListBox _persistedList = new() { Width = 240, Height = 180 };

    private IReadOnlyList<ColumnInfo> _sourceColumns = Array.Empty<ColumnInfo>();
    private IReadOnlyList<ColumnInfo> _targetColumns = Array.Empty<ColumnInfo>();
    private IReadOnlyList<ColumnMappingRow> _mappingRows = Array.Empty<ColumnMappingRow>();
    private IReadOnlyList<LinkedTableMapping> _persisted = Array.Empty<LinkedTableMapping>();
    private string _ddlPreviewText = string.Empty;
    private bool _sameStructure;

    /// <summary>请求定位到某条已保存连接；由外壳切换会话与结构树。</summary>
    public Action<string>? NavigateRequested { get; set; }

    /// <summary>请求由选中映射实例化真实数据源并落库；回传新建条目。</summary>
    public Func<LinkedTableMapping, SavedConnection?>? CreateDataSourceRequested { get; set; }

    public LinkedDataSourcePanel(
        IReadOnlyList<SavedConnection> saved,
        Func<string, Task<(IDbSession Session, bool Owned)>> openSession,
        LinkedMappingStore store)
    {
        _saved = saved;
        _openSession = openSession;
        _store = store;

        Title = "链接数据源 · DDL 映射";
        Width = 960;
        Height = 680;
        MinHeight = 520;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _sourceConn.SelectionChanged += async (_, _) => await OnSourceConnectionChangedAsync();
        _targetConn.SelectionChanged += async (_, _) => await OnTargetConnectionChangedAsync();
        _sourceTable.SelectionChanged += async (_, _) => await RebuildMappingAsync();
        _targetTable.SelectionChanged += async (_, _) => await RebuildMappingAsync();

        var sourceBox = ConnectionRow("源数据源", _sourceConn);
        var targetBox = ConnectionRow("目标数据源", _targetConn);
        var sourceTableBox = TableRow("源表", _sourceTable);
        var targetTableBox = TableRow("目标表", _targetTable);

        var persist = new Button { Content = "保存映射", MinWidth = 88 };
        persist.Click += (_, _) => _ = SaveMappingAsync();
        var clear = new Button { Content = "清除选中映射", MinWidth = 96 };
        clear.Click += (_, _) => ClearSelectedMapping();
        var navigate = new Button { Content = "定位源数据源", MinWidth = 96 };
        navigate.Click += (_, _) => NavigateRequested?.Invoke(SourceConnectionName);
        var createSource = new Button { Content = "由映射建数据源", MinWidth = 104 };
        createSource.Click += (_, _) => CreateDataSourceFromMapping();
        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var actions = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var actionButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { persist, clear, navigate, createSource, close },
        };
        DockPanel.SetDock(actionButtons, Dock.Right);
        actions.Children.Add(actionButtons);

        var left = new StackPanel
        {
            Spacing = 8,
            Width = 320,
            Children = { sourceBox, sourceTableBox, targetBox, targetTableBox, PersistedSection() },
        };
        DockPanel.SetDock(left, Dock.Left);

        var mappingSection = SectionTitle("列映射");
        var ddlSection = SectionTitle("目标端 DDL 预览");
        var right = new StackPanel
        {
            Spacing = 8,
            Children = { mappingSection, _mappingList, ddlSection, _ddlPreview, _status, actions },
        };

        var content = new DockPanel { Margin = new Thickness(16) };
        content.Children.Add(left);
        content.Children.Add(right);
        Content = content;

        ReloadConnections();
        ReloadPersisted();
    }

    /// <summary>自检回读：当前列映射行数。</summary>
    public int MappingRowCount => _mappingRows.Count;

    /// <summary>自检回读：是否判定两表同构。</summary>
    public bool SameStructureForTest => _sameStructure;

    /// <summary>自检回读：当前 DDL 预览文本。</summary>
    public string DdlPreviewForTest => _ddlPreviewText;

    /// <summary>自检回读：已持久化映射条数（从存储重读）。</summary>
    public int PersistedMappingCount => _store.Count;

    /// <summary>自检装载：选定源/目标连接与表后重建映射与 DDL。</summary>
    public async Task LoadForTestAsync(string sourceConnection, string sourceTable, string targetConnection, string targetTable)
    {
        await SelectAsync(_sourceConn, sourceConnection);
        await OnSourceConnectionChangedAsync();
        await SelectAsync(_sourceTable, sourceTable);
        await SelectAsync(_targetConn, targetConnection);
        await OnTargetConnectionChangedAsync();
        await SelectAsync(_targetTable, targetTable);
        await RebuildMappingAsync();
    }

    private string SourceConnectionName => (_sourceConn.SelectedItem as string) ?? string.Empty;

    private static ComboBox CreateCombo() => new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Margin = new Thickness(0, 2, 0, 0),
    };

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        Foreground = Palette.Faint,
    };

    private static StackPanel ConnectionRow(string label, ComboBox combo) => new()
    {
        Spacing = 2,
        Children = { new TextBlock { Text = label, FontSize = 11, Foreground = Palette.Muted }, combo },
    };

    private static StackPanel TableRow(string label, ComboBox combo) => ConnectionRow(label, combo);

    private Border PersistedSection()
    {
        var title = SectionTitle("已保存映射");
        return new Border
        {
            Margin = new Thickness(0, 8, 0, 0),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Child = new StackPanel { Spacing = 6, Children = { title, _persistedList } },
        };
    }

    private void ReloadConnections()
    {
        var names = _saved.Select(static item => item.Name).ToArray();
        _sourceConn.ItemsSource = names;
        _targetConn.ItemsSource = names;
        if (names.Length > 0)
        {
            _sourceConn.SelectedIndex = 0;
            _targetConn.SelectedIndex = Math.Min(1, names.Length - 1);
        }
    }

    private async Task OnSourceConnectionChangedAsync()
    {
        _sourceTable.ItemsSource = await TableNamesAsync(SourceConnectionName);
        if (_sourceTable.ItemsSource is IReadOnlyList<string> tables && tables.Count > 0)
        {
            _sourceTable.SelectedIndex = 0;
        }
    }

    private async Task OnTargetConnectionChangedAsync()
    {
        _targetTable.ItemsSource = await TableNamesAsync((_targetConn.SelectedItem as string) ?? string.Empty);
        if (_targetTable.ItemsSource is IReadOnlyList<string> tables && tables.Count > 0)
        {
            _targetTable.SelectedIndex = 0;
        }
    }

    private async Task<IReadOnlyList<string>> TableNamesAsync(string connectionName)
    {
        if (string.IsNullOrWhiteSpace(connectionName))
        {
            return Array.Empty<string>();
        }

        try
        {
            var (session, owned) = await _openSession(connectionName);
            try
            {
                var containers = await session.GetContainersAsync(CancellationToken.None);
                var tables = new List<string>();
                foreach (var container in containers)
                {
                    var objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
                    tables.AddRange(objects.Where(static item => item.Kind == "table").Select(static item => item.Name));
                }

                return tables.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(static name => name, StringComparer.Ordinal).ToArray();
            }
            finally
            {
                if (owned)
                {
                    await session.DisposeAsync();
                }
            }
        }
        catch (ProviderException ex)
        {
            _status.Text = "读取表清单失败：" + ex.Message;
            return Array.Empty<string>();
        }
    }

    private async Task RebuildMappingAsync()
    {
        _sourceColumns = await ColumnsAsync(SourceConnectionName, (_sourceTable.SelectedItem as string) ?? string.Empty);
        _targetColumns = await ColumnsAsync((_targetConn.SelectedItem as string) ?? string.Empty, (_targetTable.SelectedItem as string) ?? string.Empty);

        var targetByName = _targetColumns.ToDictionary(static column => column.Name, StringComparer.OrdinalIgnoreCase);
        var rows = new List<ColumnMappingRow>();
        foreach (var source in _sourceColumns)
        {
            var matched = targetByName.TryGetValue(source.Name, out var target);
            rows.Add(new ColumnMappingRow(
                source.Name,
                source.TypeName,
                matched ? target!.Name : string.Empty,
                matched ? target!.TypeName : string.Empty,
                matched));
        }

        _mappingRows = rows;
        _sameStructure = _sourceColumns.Count > 0
            && _sourceColumns.Count == _targetColumns.Count
            && _sourceColumns.All(source => targetByName.ContainsKey(source.Name));

        _mappingList.ItemsSource = _mappingRows
            .Select(static row => row.Matched
                ? row.SourceColumn + " (" + row.SourceType + ") → " + row.TargetColumn + " (" + row.TargetType + ")"
                : row.SourceColumn + " (" + row.SourceType + ") → 未对齐")
            .ToArray();

        _ddlPreviewText = BuildTargetDdl();
        _ddlPreview.Text = _ddlPreviewText;
        _status.Text = "列映射 " + _mappingRows.Count + " 条 · 同构=" + (_sameStructure ? "是" : "否");
    }

    private async Task<IReadOnlyList<ColumnInfo>> ColumnsAsync(string connectionName, string tableName)
    {
        if (string.IsNullOrWhiteSpace(connectionName) || string.IsNullOrWhiteSpace(tableName))
        {
            return Array.Empty<ColumnInfo>();
        }

        try
        {
            var (session, owned) = await _openSession(connectionName);
            try
            {
                var containers = await session.GetContainersAsync(CancellationToken.None);
                foreach (var container in containers)
                {
                    var objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
                    if (objects.Any(item => item.Name.Equals(tableName, StringComparison.OrdinalIgnoreCase)))
                    {
                        return await session.GetColumnsAsync(container.Name, tableName, CancellationToken.None);
                    }
                }

                return Array.Empty<ColumnInfo>();
            }
            finally
            {
                if (owned)
                {
                    await session.DisposeAsync();
                }
            }
        }
        catch (ProviderException ex)
        {
            _status.Text = "读取列失败：" + ex.Message;
            return Array.Empty<ColumnInfo>();
        }
    }

    private string BuildTargetDdl()
    {
        if (_sourceColumns.Count == 0)
        {
            return string.Empty;
        }

        var targetByName = _targetColumns.ToDictionary(static column => column.Name, StringComparer.OrdinalIgnoreCase);
        var targetColumns = _sourceColumns.Select(source =>
        {
            var matched = targetByName.TryGetValue(source.Name, out var target);
            var typeName = matched ? target!.TypeName : source.TypeName;
            return new ColumnInfo(source.Name, typeName, source.Nullable, source.Ordinal, source.IsPrimaryKey, source.IsIdentity);
        }).ToArray();

        var targetTable = (_targetTable.SelectedItem as string) ?? "new_table";
        return TableDdlGenerator.CreateTable("public", targetTable, targetColumns);
    }

    private async Task SaveMappingAsync()
    {
        if (_sourceColumns.Count == 0)
        {
            _status.Text = "先选源表与目标表再保存映射";
            return;
        }

        var columnLines = _mappingRows
            .Where(static row => row.Matched)
            .Select(static row => row.SourceColumn + "=" + row.TargetColumn)
            .ToArray();
        var mapping = new LinkedTableMapping(
            string.Empty,
            SourceConnectionName,
            string.Empty,
            (_sourceTable.SelectedItem as string) ?? string.Empty,
            (_targetConn.SelectedItem as string) ?? string.Empty,
            string.Empty,
            (_targetTable.SelectedItem as string) ?? string.Empty,
            string.Join(Environment.NewLine, columnLines),
            _sameStructure ? "同构" : "异构",
            DateTimeOffset.UtcNow);
        _store.Save(mapping);
        ReloadPersisted();
        _status.Text = "映射已保存并落盘：" + mapping.SourceTable + " → " + mapping.TargetTable;
        await Task.CompletedTask;
    }

    private void CreateDataSourceFromMapping()
    {
        var index = _persistedList.SelectedIndex;
        if (index < 0 || index >= _persisted.Count)
        {
            _status.Text = "先在下方选中一条已保存映射";
            return;
        }

        var mapping = _persisted[index];
        var created = CreateDataSourceRequested?.Invoke(mapping);
        _status.Text = created is null
            ? "源数据源还没保存，无法由映射建数据源"
            : "已由映射创建数据源：" + created.Name;
    }

    private void ClearSelectedMapping()
    {
        var index = _persistedList.SelectedIndex;
        if (index < 0 || index >= _persisted.Count)
        {
            return;
        }

        var selected = _persisted[index];
        _store.Remove(selected.Id);
        ReloadPersisted();
        _status.Text = "已清除映射：" + selected.SourceTable + " → " + selected.TargetTable;
    }

    private void ReloadPersisted()
    {
        _persisted = _store.List();
        _persistedList.ItemsSource = _persisted
            .Select(static item => item.SourceConnection + "." + item.SourceTable + " → " + item.TargetConnection + "." + item.TargetTable)
            .ToArray();
    }

    /// <summary>自检钩子：保存当前映射到持久化存储。</summary>
    internal Task PersistMappingForTestAsync() => SaveMappingAsync();

    /// <summary>自检钩子：列出某连接下的表名。</summary>
    internal async Task<string[]> TableNamesForTestAsync(string connectionName) =>
        (await TableNamesAsync(connectionName)).ToArray();

    private static async Task SelectAsync(ComboBox combo, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var index = -1;
        if (combo.ItemsSource is IReadOnlyList<string> items)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].Equals(value, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
        }
        if (index >= 0)
        {
            combo.SelectedIndex = index;
            await Task.Yield();
        }
    }
}
