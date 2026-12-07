using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Profiles;

/// <summary>
/// 「任意数据源」控制台选择器：列出已保存的数据源，选中后由外壳开出对应控制台并连上。
/// AOT 安全：列表项全部代码构造，不挂反射绑定，不用 DisplayMemberBinding。
/// </summary>
internal sealed class DataSourcePickerWindow : Window
{
    private DataSourcePickerWindow(IReadOnlyList<SavedConnection> connections)
    {
        Title = "打开控制台 · 选择数据源";
        Width = 460;
        Height = 520;
        MinHeight = 320;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var heading = new TextBlock
        {
            Text = "选择要打开控制台的数据源",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        };

        var hint = new TextBlock
        {
            Text = "选中后连接该数据源并在新查询页签中打开控制台。",
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 10),
        };

        var list = new StackPanel { Spacing = 4 };
        foreach (var connection in connections)
        {
            var item = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = connection.Name + "  ·  " + ProviderLabel(connection.ProviderId),
                Padding = new Thickness(10, 8),
                FontSize = 12,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            item.Click += (_, _) => Close(connection);
            list.Children.Add(item);
        }

        if (connections.Count == 0)
        {
            list.Children.Add(new TextBlock
            {
                Text = "还没有已保存的数据源。",
                FontSize = 12,
                Foreground = Palette.Muted,
            });
        }

        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 80 };
        cancel.Click += (_, _) => Close(null);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { cancel },
        };

        var scroll = new ScrollViewer
        {
            Content = list,
            MaxHeight = 360,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

        var body = new DockPanel { Margin = new Thickness(18, 16, 18, 16) };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        body.Children.Add(new StackPanel
        {
            Children =
            {
                heading,
                hint,
                new Border
                {
                    Background = Palette.Background,
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 6),
                    Child = scroll,
                },
            },
        });
        Content = body;
    }

    public static Task<SavedConnection?> ShowAsync(Window owner, IReadOnlyList<SavedConnection> connections) =>
        new DataSourcePickerWindow(connections).ShowDialog<SavedConnection?>(owner);

    private static string ProviderLabel(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "PostgreSQL",
        "mysql" or "mariadb" => "MySQL",
        "sqlserver" or "mssql" => "SQL Server",
        "sqlite" => "SQLite",
        "redis" => "Redis",
        _ => providerId,
    };
}
