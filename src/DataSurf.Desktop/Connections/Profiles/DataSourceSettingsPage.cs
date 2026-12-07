using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Profiles;

/// <summary>
/// 可嵌入“设置 · 数据源”页的只读列表控件：展示已保存数据源，行点击交回宿主层编辑，
/// 新增入口由宿主接打开连接对话框。控件自身不落盘，刷新由宿主调 <see cref="Reload"/>。
/// </summary>
internal sealed class DataSourceSettingsPage : UserControl
{
    private readonly StackPanel _listHost = new() { Spacing = 2 };
    private readonly Panel _emptyState = new();
    private readonly Action<SavedConnection>? _onEdit;
    private readonly Action? _onAdd;
    private readonly Func<Window?>? _ownerWindow;

    /// <summary>
    /// 构造嵌入页。
    /// </summary>
    /// <param name="connections">当前已保存的数据源。</param>
    /// <param name="onEdit">点击数据源行时回调，参数为被点中的条目。</param>
    /// <param name="onAdd">点击“新建数据源”时回调。</param>
    /// <param name="ownerWindow">宿主窗口访问器，供后续弹出编辑对话框时取父窗口。</param>
    public DataSourceSettingsPage(
        IReadOnlyList<SavedConnection> connections,
        Action<SavedConnection>? onEdit = null,
        Action? onAdd = null,
        Func<Window?>? ownerWindow = null)
    {
        _onEdit = onEdit;
        _onAdd = onAdd;
        _ownerWindow = ownerWindow;

        var add = new Button { Content = "新建数据源…", MinHeight = 26, Padding = new Thickness(10, 0) };
        add.Click += (_, _) => _onAdd?.Invoke();

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(add, Dock.Right);
        header.Children.Add(add);
        header.Children.Add(new TextBlock
        {
            Text = "已保存的数据源",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        });

        var emptyHint = new TextBlock
        {
            Text = "还没有保存的数据源。",
            FontSize = 12,
            Foreground = Palette.Muted,
            Margin = new Thickness(0, 16, 0, 10),
        };
        var emptyAdd = new Button { Content = "新建数据源…", MinHeight = 26, Padding = new Thickness(10, 0) };
        emptyAdd.Click += (_, _) => _onAdd?.Invoke();
        _emptyState.Children.Add(emptyHint);
        _emptyState.Children.Add(emptyAdd);

        Content = new StackPanel { Spacing = 8, Children = { header, _emptyState, _listHost } };
        Reload(connections);
    }

    /// <summary>宿主窗口访问器：设置弹窗从这里取父窗口，再给编辑对话框 ShowDialog 用。</summary>
    internal Func<Window?>? OwnerWindow => _ownerWindow;

    /// <summary>用最新的数据源集合刷新列表。</summary>
    public void Reload(IReadOnlyList<SavedConnection> connections)
    {
        _listHost.Children.Clear();
        _emptyState.IsVisible = connections.Count == 0;
        foreach (var connection in connections)
        {
            _listHost.Children.Add(BuildRow(connection));
        }
    }

    private Control BuildRow(SavedConnection connection)
    {
        var name = new TextBlock
        {
            Text = connection.Name,
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var provider = new TextBlock
        {
            Text = ProviderLabel(connection.ProviderId),
            FontSize = 10,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var badges = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (connection.ReadOnly)
        {
            badges.Children.Add(Badge("只读"));
        }

        if (connection.Environment?.Trim().Equals("生产", StringComparison.OrdinalIgnoreCase) == true)
        {
            badges.Children.Add(Badge("生产"));
        }

        var icon = ProviderBrand.View(connection.ProviderId, 14);
        var line = new DockPanel
        {
            Margin = new Thickness(10, 4, 10, 4),
            Children =
            {
                badges,
                new StackPanel { Spacing = 1, Children = { name, provider } },
                icon,
            },
        };
        DockPanel.SetDock(badges, Dock.Right);
        DockPanel.SetDock(icon, Dock.Left);

        var row = new Border { CornerRadius = new CornerRadius(4), Background = Palette.SurfaceAlt, Child = line };
        row.PointerPressed += (_, _) => _onEdit?.Invoke(connection);
        return row;
    }

    private static Border Badge(string text) => new()
    {
        Padding = new Thickness(5, 1),
        Child = new TextBlock { Text = text, FontSize = 10, Foreground = Palette.Muted },
    };

    private static string ProviderLabel(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "PostgreSQL",
        "sqlite" => "SQLite",
        "mysql" => "MySQL",
        "sqlserver" or "mssql" => "SQL Server",
        "redis" => "Redis",
        _ => providerId,
    };
}
