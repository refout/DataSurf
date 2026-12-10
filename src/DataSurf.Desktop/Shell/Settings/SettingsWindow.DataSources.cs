using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private TextBox? _driverDirectoryBox;
    private TextBox? _defaultSchemaBox;
    private ComboBox? _dialectBox;
    private TextBox? _searchPathBox;

    private Control BuildDataSourcesPage()
    {
        var addSource = new Button
        {
            Content = Ui.T("New Data Source…"),
            MinWidth = 120,
            Height = 32,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        addSource.Click += (_, _) =>
        {
            Close();
            _addConnection?.Invoke();
        };

        return Page(
            BuildConnectionsCard(),
            BuildDefaultsCard(),
            Card(Ui.T("Embedded List Card"), BuildEmbeddedDataSourceHost()),
            addSource);
    }

    private Control BuildConnectionsCard()
    {
        var rows = new List<Control>();
        foreach (var connection in _connections)
        {
            rows.Add(BuildConnectionRow(connection));
        }

        if (rows.Count == 0)
        {
            rows.Add(new TextBlock
            {
                Text = Ui.T("No Saved Data Source"),
                FontSize = 12,
                Foreground = Palette.Muted,
            });
        }

        return Card(Ui.T("Connections Card"), rows.ToArray());
    }

    private Control BuildDefaultsCard()
    {
        _driverDirectoryBox = TextBoxInput(_draft.DriverDirectory);
        _driverDirectoryBox.TextChanged += (_, _) =>
        {
            SyncDriverDirectoryForTest();
            MarkDirty();
        };

        _defaultSchemaBox = TextBoxInput(_draft.DefaultSchema);
        _defaultSchemaBox.TextChanged += (_, _) =>
        {
            SyncDefaultSchemaForTest();
            MarkDirty();
        };

        _dialectBox = Choice(
            new[] { Ui.T("Dialect Follow Data Source"), "PostgreSQL", "MySQL", "SQL Server", "SQLite" },
            DialectIndex(_draft.DefaultDialect));
        _dialectBox.SelectionChanged += (_, _) =>
        {
            _draft.DefaultDialect = _dialectBox.SelectedIndex switch
            {
                1 => "postgres",
                2 => "mysql",
                3 => "sqlserver",
                4 => "sqlite",
                _ => string.Empty,
            };
            MarkDirty();
        };

        _searchPathBox = TextBoxInput(_draft.SchemaSearchPath);
        _searchPathBox.TextChanged += (_, _) =>
        {
            SyncSchemaSearchPathForTest();
            MarkDirty();
        };

        return Card(Ui.T("Defaults Card"),
            RegisterRow(DataSourcesPageKey, Ui.T("Driver Directory"), _driverDirectoryBox, null,
                new[] { "driver", "directory" }, Ui.T("Driver Directory Hint")),
            RegisterRow(DataSourcesPageKey, Ui.T("Default Schema"), _defaultSchemaBox, null,
                new[] { "schema", "default schema" }, Ui.T("Default Schema Hint")),
            RegisterRow(DataSourcesPageKey, Ui.T("Default Dialect"), _dialectBox, null,
                new[] { "dialect" }),
            RegisterRow(DataSourcesPageKey, Ui.T("Resolution Scope"), _searchPathBox, null,
                new[] { "scope", "search path" }, Ui.T("Search Path Hint")));
    }

    /// <summary>自检接缝：把驱动目录文本框当前值归一化写回草稿；产品代码不得调用。</summary>
    internal void SyncDriverDirectoryForTest() =>
        _draft.DriverDirectory = _driverDirectoryBox?.Text?.Trim() ?? string.Empty;

    /// <summary>自检接缝：把默认 Schema 文本框当前值归一化写回草稿；产品代码不得调用。</summary>
    internal void SyncDefaultSchemaForTest() =>
        _draft.DefaultSchema = _defaultSchemaBox?.Text?.Trim() ?? string.Empty;

    /// <summary>自检接缝：把解析作用域文本框当前值归一化写回草稿；产品代码不得调用。</summary>
    internal void SyncSchemaSearchPathForTest() =>
        _draft.SchemaSearchPath = _searchPathBox?.Text?.Trim() ?? string.Empty;

    private Control BuildConnectionRow(SavedConnection connection)
    {
        var edit = new Button
        {
            Content = Ui.T("Edit"),
            MinWidth = 56,
            Height = 32,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        };
        edit.Click += (_, _) =>
        {
            Close();
            _editConnection?.Invoke(connection);
        };

        var providerLabel = ProviderLabel(connection);

        var source = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("16,*,Auto,Auto"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        source.Children.Add(Icons.View("database", 16, Palette.Muted));
        source.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = connection.Name, FontSize = 12, Foreground = Palette.Text },
                new TextBlock
                {
                    Text = providerLabel + (connection.ReadOnly ? Ui.T("Read Only Suffix") : string.Empty),
                    FontSize = 10,
                    Foreground = Palette.Faint,
                },
            },
        });

        var environmentBadge = BuildEnvironmentBadge(connection);
        if (environmentBadge is not null)
        {
            source.Children.Add(environmentBadge);
        }

        source.Children.Add(edit);
        Avalonia.Controls.Grid.SetColumn((Control)source.Children[1], 1);
        if (environmentBadge is not null)
        {
            Avalonia.Controls.Grid.SetColumn(environmentBadge, 2);
        }

        Avalonia.Controls.Grid.SetColumn(edit, 3);
        return source;
    }

    private static string ProviderLabel(SavedConnection connection) => connection.ProviderId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "PostgreSQL",
        "sqlite" => "SQLite",
        "mysql" => "MySQL",
        "mariadb" => "MariaDB",
        "sqlserver" or "mssql" => "SQL Server",
        "oracle" => "Oracle",
        "redis" => "Redis",
        _ => connection.ProviderId,
    };

    private Border? BuildEnvironmentBadge(SavedConnection connection)
    {
        var environment = connection.Environment?.Trim();
        if (string.IsNullOrEmpty(environment))
        {
            return null;
        }

        return new Border
        {
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(4),
            Background = connection.ReadOnly ? Palette.SurfaceAlt : Palette.AccentSoft,
            Child = new TextBlock
            {
                Text = environment,
                FontSize = 10,
                Foreground = connection.ReadOnly ? Palette.Muted : Palette.Accent,
            },
        };
    }

    /// <summary>
    /// 嵌入宿主：连接表单由 <c>Connections\DataSourceSettingsPage.cs</c> 提供，
    /// 本页只挂宿主与跳转。直接静态构造而不用反射，NativeAOT 发布下 IL2070 不会命中。
    /// </summary>
    private Control BuildEmbeddedDataSourceHost()
    {
        var host = new StackPanel { Spacing = 12 };
        host.Children.Add(BuildConnectionSummary());

        var page = new DataSurf.Desktop.Connections.Profiles.DataSourceSettingsPage(
            _connections,
            onEdit: connection =>
            {
                Close();
                _editConnection?.Invoke(connection);
            },
            onAdd: () =>
            {
                Close();
                _addConnection?.Invoke();
            },
            ownerWindow: () => this);

        host.Children.Add(page);
        return host;
    }

    private Control BuildConnectionSummary()
    {
        return new TextBlock
        {
            Text = (_connections.Count == 0 ? Ui.T("No Saved Data Source Summary") : Ui.T("Saved Data Sources Summary", _connections.Count))
                + " " + Ui.T("Data Source List Note"),
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
        };
    }

    private static int DialectIndex(string dialect) => dialect.ToLowerInvariant() switch
    {
        "postgres" => 1,
        "mysql" => 2,
        "sqlserver" => 3,
        "sqlite" => 4,
        _ => 0,
    };
}
