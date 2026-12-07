using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Connections.Profiles;

/// <summary>
/// 连接列表为空时的一键入口面板：新建 PostgreSQL / SQL Server 数据源，
/// 或直接打开 MySQL / PostgreSQL / SQLite 示例库。链接定义见 <see cref="EmptyStateLinks"/>，
/// action id 与分诊表逐条对应，不在界面层另编。
/// </summary>
internal sealed class EmptyStatePanel : ScrollViewer
{
    private readonly List<EmptyStateLink> _links = new();

    /// <summary>点下任一入口；参数是对应链接定义，由外壳决定打开对话框还是装配示例库。</summary>
    public Action<EmptyStateLink>? Activated { get; set; }

    public EmptyStatePanel()
    {
        Padding = new Thickness(16, 18, 16, 16);
        Background = Palette.Surface;

        var heading = new TextBlock
        {
            Text = "开始使用 DataSurf",
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        };
        var sub = new TextBlock
        {
            Text = "还没有已保存的数据源。选一个入口新建连接，或直接打开内置示例库浏览结构与数据。",
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var content = new StackPanel { Spacing = 12, Children = { heading, sub } };

        content.Children.Add(SectionTitle("新建数据源"));
        foreach (var button in EmptyStateLinks.All.Where(static link => link.Kind == "new").Select(BuildLink))
        {
            content.Children.Add(button);
        }

        content.Children.Add(SectionTitle("示例库"));
        foreach (var button in EmptyStateLinks.All.Where(static link => link.Kind == "demo").Select(BuildLink))
        {
            content.Children.Add(button);
        }

        Content = content;
    }

    /// <summary>自检回读：面板上挂出的一键入口条数。</summary>
    public int LinkCount => _links.Count;

    /// <summary>自检回读：按顺序给出入口标题。</summary>
    public IReadOnlyList<string> LinkTitles => _links.Select(static link => link.Title).ToArray();

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        Foreground = Palette.Faint,
        Margin = new Thickness(0, 6, 0, 0),
    };

    private Button BuildLink(EmptyStateLink link)
    {
        _links.Add(link);

        var title = new TextBlock
        {
            Text = link.Title,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
        };
        var subtitle = new TextBlock
        {
            Text = link.Subtitle,
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
        };
        var textStack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 2,
            Children = { title, subtitle },
        };
        var icon = Icons.View(link.Provider == "sqlite" ? "table" : "database", 16, Palette.Muted);
        icon.Margin = new Thickness(0, 0, 10, 0);
        var panel = new DockPanel { Children = { icon, textStack } };
        DockPanel.SetDock(icon, Dock.Left);

        var button = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = panel,
            Tag = link,
        };
        button.Click += (_, _) => Activated?.Invoke(link);
        return button;
    }
}
