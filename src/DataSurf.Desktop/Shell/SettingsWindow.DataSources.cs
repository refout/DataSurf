using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private Control BuildDataSourcesPage()
    {
        var addSource = new Button
        {
            Content = "新建数据源…",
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
            Card("嵌入列表", BuildEmbeddedDataSourceHost()),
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
                Text = "还没有保存的数据源。",
                FontSize = 12,
                Foreground = Palette.Muted,
            });
        }

        return Card("连接", rows.ToArray());
    }

    private Control BuildDefaultsCard()
    {
        var driverDirectory = TextBoxInput(_draft.DriverDirectory);
        driverDirectory.TextChanged += (_, _) =>
        {
            _draft.DriverDirectory = driverDirectory.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        var defaultSchema = TextBoxInput(_draft.DefaultSchema);
        defaultSchema.TextChanged += (_, _) =>
        {
            _draft.DefaultSchema = defaultSchema.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        var dialect = Choice(
            new[] { "跟随数据源", "PostgreSQL", "MySQL", "SQL Server", "SQLite" },
            DialectIndex(_draft.DefaultDialect));
        dialect.SelectionChanged += (_, _) =>
        {
            _draft.DefaultDialect = dialect.SelectedIndex switch
            {
                1 => "postgres",
                2 => "mysql",
                3 => "sqlserver",
                4 => "sqlite",
                _ => string.Empty,
            };
            MarkDirty();
        };

        var searchPath = TextBoxInput(_draft.SchemaSearchPath);
        searchPath.TextChanged += (_, _) =>
        {
            _draft.SchemaSearchPath = searchPath.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        return Card("默认值",
            RegisterRow(DataSourcesPageKey, "驱动目录", driverDirectory, null,
                new[] { "驱动", "目录", "driver directory" }, "留空使用内置驱动。"),
            RegisterRow(DataSourcesPageKey, "默认 Schema", defaultSchema, null,
                new[] { "schema", "默认 schema" }, "新建连接未指定时使用。"),
            RegisterRow(DataSourcesPageKey, "默认方言", dialect, null,
                new[] { "方言", "dialect" }),
            RegisterRow(DataSourcesPageKey, "解析作用域", searchPath, null,
                new[] { "作用域", "搜索路径", "search path" }, "逗号分隔的 schema 搜索路径。"));
    }

    private Control BuildConnectionRow(SavedConnection connection)
    {
        var edit = new Button
        {
            Content = "编辑",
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
                    Text = providerLabel + (connection.ReadOnly ? " · 只读" : string.Empty),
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

        var page = new DataSurf.Desktop.Connections.DataSourceSettingsPage(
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
            Text = (_connections.Count == 0 ? "当前没有已保存的数据源。" : $"当前已保存 {_connections.Count} 个数据源。")
                + " 下方列表由数据源模块提供，点行内按钮即可编辑或新建。",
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
