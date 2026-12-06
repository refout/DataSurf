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

        var addSource = new Button
        {
            Content = "新建数据源…",
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        addSource.Click += (_, _) =>
        {
            Close();
            _addConnection?.Invoke();
        };

        return Page(
            Card("连接", rows.ToArray()),
            Card("驱动与数据源属性", BuildEmbeddedDataSourceHost()),
            addSource);
    }

    private Control BuildConnectionRow(SavedConnection connection)
    {
        var edit = new Button { Content = "编辑", MinWidth = 56, FontSize = 11 };
        edit.Click += (_, _) =>
        {
            Close();
            _editConnection?.Invoke(connection);
        };

        var providerLabel = connection.ProviderId.ToLowerInvariant() switch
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

        var source = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("22,*,Auto,Auto"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        source.Children.Add(Icons.View("database", 14, Palette.Muted));
        source.Children.Add(new StackPanel
        {
            Spacing = 1,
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

        Border? environmentBadge = null;
        var environment = connection.Environment?.Trim();
        if (!string.IsNullOrEmpty(environment))
        {
            environmentBadge = new Border
            {
                Padding = new Thickness(5, 1),
                CornerRadius = new CornerRadius(3),
                Background = connection.ReadOnly ? Palette.SurfaceAlt : Palette.AccentSoft,
                Child = new TextBlock
                {
                    Text = environment,
                    FontSize = 10,
                    Foreground = connection.ReadOnly ? Palette.Muted : Palette.Accent,
                },
            };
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

    /// <summary>
    /// 嵌入宿主：连接表单由 <c>Connections\DataSourceSettingsPage.cs</c> 提供，
    /// 本页只挂宿主与跳转。直接静态构造而不用反射，NativeAOT 发布下 IL2070 不会命中。
    /// </summary>
    private Control BuildEmbeddedDataSourceHost()
    {
        var host = new StackPanel { Spacing = 10 };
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
}
