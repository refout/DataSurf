using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Schema.Windows;

/// <summary>一条方言档案：标识、显示名、版本口径与代表性特性清单。</summary>
internal sealed record DialectProfile(string Id, string DisplayName, string VersionNote, IReadOnlyList<string> Features);

/// <summary>
/// 「SQL 方言」页：列出 PostgreSQL / MySQL / SQL Server / SQLite 及各自版本特性，
/// 当前连接所用方言高亮标出。档案为静态口径，不向数据库发请求。
/// </summary>
internal sealed class SqlDialectsWindow : Window
{
    private readonly ListBox _list = new();
    private readonly string? _currentId;

    private SqlDialectsWindow(string? currentId)
    {
        _currentId = Normalize(currentId);

        Title = "SQL 方言";
        Width = 720;
        Height = 520;
        MinWidth = 520;
        MinHeight = 380;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildLayout();
    }

    /// <summary>打开方言页。</summary>
    public static SqlDialectsWindow Show(Window owner, string? currentId)
    {
        var window = new SqlDialectsWindow(currentId);
        window.Show(owner);
        return window;
    }

    internal static SqlDialectsWindow ForTest(string? currentId) => new(currentId);

    /// <summary>方言档案条数（固定 4）。</summary>
    internal int DialectCountForTest => Profiles.Count;

    /// <summary>被高亮的当前方言标识；没有连接时为 null。</summary>
    internal string? HighlightedIdForTest => _currentId;

    /// <summary>全部档案，自检核对特性口径。</summary>
    internal IReadOnlyList<DialectProfile> ProfilesForTest => Profiles;

    private static IReadOnlyList<DialectProfile> Profiles { get; } = new List<DialectProfile>
    {
        new(
            "postgres",
            "PostgreSQL",
            "17.x",
            new[]
            {
                "schema 隔离的命名空间",
                "SERIAL / GENERATED IDENTITY 自增列",
                "窗口函数与 CTE",
                "JSONB 文档类型",
                "PL/pgSQL 过程体",
                "SAVEPOINT 嵌套事务",
            }),
        new(
            "mysql",
            "MySQL / MariaDB",
            "8.x / 10.11+",
            new[]
            {
                "库级 schema 划分",
                "AUTO_INCREMENT 自增列",
                "存储过程与存储函数",
                "JSON 列类型",
                "反引号标识符",
                "LIMIT 分页",
            }),
        new(
            "sqlserver",
            "SQL Server",
            "2019+",
            new[]
            {
                "schema 所有权分离",
                "IDENTITY(1,1) 自增列",
                "T-SQL 存储过程与函数",
                "NVARCHAR Unicode 文本",
                "OFFSET/FETCH 分页",
                "sys.sql_modules 模块定义",
            }),
        new(
            "sqlite",
            "SQLite",
            "3.x 嵌入式",
            new[]
            {
                "单文件嵌入式库",
                "动态类型亲和性",
                "INTEGER PRIMARY KEY AUTOINCREMENT",
                "弱 schema 约束",
                "内置日期时间函数",
                "无独立服务端进程",
            }),
    };

    private void BuildLayout()
    {
        var header = new TextBlock
        {
            Text = "各 SQL 方言的版本口径与特性差异",
            FontSize = 12,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 12, 12, 6),
        };

        _list.Background = Brushes.Transparent;
        _list.ItemsSource = Profiles.Select(BuildRow).ToArray();

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(_list);
        Content = root;
    }

    private Control BuildRow(DialectProfile profile)
    {
        var current = _currentId is not null && _currentId.Equals(profile.Id, StringComparison.OrdinalIgnoreCase);

        var name = new TextBlock
        {
            Text = profile.DisplayName,
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Foreground = current ? Palette.Accent : Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var version = new TextBlock
        {
            Text = profile.VersionNote,
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children = { name, version },
        };

        if (current)
        {
            var tag = new Border
            {
                Background = Palette.AccentSoft,
                BorderBrush = Palette.AccentEdge,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 1),
                Margin = new Thickness(8, 0, 0, 0),
                Child = new TextBlock
                {
                    Text = "当前连接",
                    FontSize = 11,
                    Foreground = Palette.Accent,
                },
            };
            titleRow.Children.Add(tag);
        }

        var features = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var feature in profile.Features)
        {
            features.Children.Add(new Border
            {
                Background = Palette.SurfaceAlt,
                BorderBrush = Palette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2),
                Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock
                {
                    Text = feature,
                    FontSize = 11,
                    Foreground = Palette.Code,
                },
            });
        }

        var panel = new StackPanel
        {
            Margin = new Thickness(12, 8),
            Children = { titleRow, features },
        };

        var box = new Border
        {
            Background = current ? Palette.AccentSoft : Palette.SurfaceAlt,
            BorderBrush = current ? Palette.AccentEdge : Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            Child = panel,
        };

        return box;
    }

    private static string? Normalize(string? providerId) => providerId?.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "postgres",
        "mysql" or "mariadb" => "mysql",
        "sqlserver" or "mssql" => "sqlserver",
        "sqlite" => "sqlite",
        _ => null,
    };
}
