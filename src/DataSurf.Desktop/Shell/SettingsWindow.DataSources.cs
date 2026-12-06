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
    /// 嵌入宿主：连接表单由数据源 worker 的 <c>Connections\DataSourceSettingsPage.cs</c> 提供，
    /// 本页只挂宿主与跳转。组件未落地时显示占位与 TODO，不在这里重写连接表单。
    /// </summary>
    private Control BuildEmbeddedDataSourceHost()
    {
        var host = new StackPanel { Spacing = 10 };
        var pageType = Type.GetType("DataSurf.Desktop.Connections.DataSourceSettingsPage", throwOnError: false);
        if (pageType is null)
        {
            host.Children.Add(new TextBlock
            {
                Text = "数据源属性嵌入页由数据源模块提供；待 DataSourceSettingsPage 落地后在此挂载。",
                FontSize = 12,
                Foreground = Palette.Muted,
                TextWrapping = TextWrapping.Wrap,
            });
            host.Children.Add(new TextBlock
            {
                // TODO(数据源 worker)：组件落地后，把这里换成 TryCreateEmbeddedPage 的返回值。
                Text = "TODO：期望构造签名为 DataSourceSettingsPage(Window owner, IReadOnlyList<SavedConnection> connections, Action<SavedConnection>? edit, Action? add)。",
                FontSize = 11,
                Foreground = Palette.Faint,
                TextWrapping = TextWrapping.Wrap,
            });
            return host;
        }

        try
        {
            if (TryCreateEmbeddedPage(pageType) is { } embedded)
            {
                host.Children.Add(embedded);
                return host;
            }
        }
        catch (Exception ex)
        {
            host.Children.Add(new TextBlock
            {
                Text = "嵌入页创建失败：" + ex.Message,
                FontSize = 11,
                Foreground = Palette.Error,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        return host;
    }

    private Control? TryCreateEmbeddedPage(Type pageType)
    {
        // 候选构造按位置填：宿主窗口在前，连接列表与回调在后；参数不足的位置传 null。
        var ctor = pageType.GetConstructors().FirstOrDefault(c => c.GetParameters().Length is 3 or 4);
        if (ctor is null)
        {
            return null;
        }

        var args = new object?[ctor.GetParameters().Length];
        args[0] = this;
        return ctor.Invoke(args) as Control;
    }
}
