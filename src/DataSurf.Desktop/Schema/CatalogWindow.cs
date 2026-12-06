using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Catalog;

namespace DataSurf.Desktop;

/// <summary>
/// 服务器目录：函数、设置、排序规则、类型全部来自 pg_catalog。
/// 只读浏览，名称可复制或插入编辑器，不在这一层生成 DDL。
/// </summary>
internal sealed class CatalogWindow : Window
{
    private readonly IDbSession _session;
    private readonly Action<string> _insert;
    private readonly ListBox _list = new();
    private readonly TextBox _search = new();
    private readonly ComboBox _group = new();
    private readonly TextBlock _count = new();
    private readonly TextBlock _name = new();
    private readonly TextBlock _detail = new();
    private readonly TextBlock _extra = new();
    private readonly TextBlock _status = new();
    private DatabaseCatalog? _catalog;
    private IReadOnlyList<CatalogItem> _all = Array.Empty<CatalogItem>();
    private IReadOnlyList<CatalogItem> _shown = Array.Empty<CatalogItem>();

    private CatalogWindow(IDbSession session, Action<string> insert)
    {
        _session = session;
        _insert = insert;

        Title = "数据库目录";
        Width = 1040;
        Height = 680;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        Content = BuildLayout();
        Opened += async (_, _) => await LoadAsync();
    }

    public static void ShowFor(IDbSession session, Window owner, Action<string> insert) =>
        new CatalogWindow(session, insert).Show(owner);

    internal static CatalogWindow ForTest(IDbSession session, Action<string> insert) =>
        new CatalogWindow(session, insert);

    internal string SummaryForTest => _status.Text ?? string.Empty;

    internal int ShownForTest => _shown.Count;

    private Control BuildLayout()
    {
        _search.PlaceholderText = "按名称、签名、说明筛选";
        _search.Width = 320;
        _search.TextChanged += (_, _) => ApplyFilter();

        _group.ItemsSource = new[] { "全部", "函数", "设置", "排序规则", "类型" };
        _group.SelectedIndex = 0;
        _group.MinWidth = 110;
        _group.SelectionChanged += (_, _) => ApplyFilter();

        _count.Foreground = Palette.Muted;
        _count.FontSize = 11;
        _count.VerticalAlignment = VerticalAlignment.Center;

        var refresh = new Button { Content = "刷新" };
        refresh.Click += async (_, _) => await LoadAsync();

        var header = new DockPanel { Margin = new Thickness(12, 12, 12, 8) };
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _group, refresh },
        };
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);
        header.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = "服务器目录",
                    Foreground = Palette.TextStrong,
                    FontSize = 13,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _search,
                _count,
            },
        });

        _list.ItemTemplate = new FuncDataTemplate<CatalogItem>((item, _) => new StackPanel
        {
            Spacing = 1,
            Children =
            {
                new TextBlock { Text = item.Name, Foreground = Palette.Text, FontSize = 12 },
                new TextBlock
                {
                    Text = item.Detail,
                    Foreground = Palette.Muted,
                    FontSize = 10,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
            },
        });
        _list.SelectionChanged += (_, _) => ShowSelection();

        _name.Foreground = Palette.TextStrong;
        _name.FontSize = 13;
        _name.TextWrapping = TextWrapping.Wrap;
        _detail.Foreground = Palette.Text;
        _detail.FontSize = 12;
        _detail.TextWrapping = TextWrapping.Wrap;
        _extra.Foreground = Palette.Muted;
        _extra.FontSize = 11;
        _extra.TextWrapping = TextWrapping.Wrap;

        var copy = new Button { Content = "复制名称" };
        copy.Click += async (_, _) => await CopyAsync();
        var copyQuoted = new Button { Content = "复制带引号名称" };
        copyQuoted.Click += async (_, _) => await CopyQuotedAsync();
        var insert = new Button { Content = "插入编辑器" };
        insert.Click += (_, _) =>
        {
            if (_list.SelectedItem is CatalogItem item)
            {
                _insert(item.Name);
            }
        };

        var detailPanel = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(12, 8, 12, 8),
            Children =
            {
                _name,
                _detail,
                _extra,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children = { copy, copyQuoted, insert },
                },
            },
        };

        var body = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("2*,1*"),
            Margin = new Thickness(12, 0, 12, 8),
            Children =
            {
                _list,
                new Border
                {
                    [AvaloniaGrid.ColumnProperty] = 1,
                    Background = Palette.Surface,
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Margin = new Thickness(8, 0, 0, 0),
                    Child = new ScrollViewer { Content = detailPanel },
                },
            },
        };

        _status.Foreground = Palette.Muted;
        _status.FontSize = 11;
        _status.Margin = new Thickness(12, 0, 12, 10);

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(_status);
        root.Children.Add(body);
        return root;
    }

    private async Task LoadAsync()
    {
        _status.Text = "正在读取 pg_catalog…";
        try
        {
            _catalog = await DatabaseCatalog.LoadPostgresAsync(_session, CancellationToken.None);
            _all = _catalog.Functions
                .Concat(_catalog.Settings)
                .Concat(_catalog.Collations)
                .Concat(_catalog.Types)
                .ToArray();
            _status.Text = "函数 " + _catalog.Functions.Count + " · 设置 " + _catalog.Settings.Count +
                           " · 排序规则 " + _catalog.Collations.Count + " · 类型 " + _catalog.Types.Count +
                           " · 合计 " + _catalog.Total + " 条";
            ApplyFilter();
        }
        catch (Exception error)
        {
            _status.Text = "目录读取失败：" + error.Message;
        }
    }

    private void ApplyFilter()
    {
        var group = _group.SelectedIndex switch
        {
            1 => "函数",
            2 => "设置",
            3 => "排序规则",
            4 => "类型",
            _ => null,
        };
        var scoped = group is null ? _all : _all.Where(item => item.Group == group).ToArray();
        _shown = DatabaseCatalog.Filter(scoped, _search.Text);
        _list.ItemsSource = _shown;
        _count.Text = _shown.Count + " / " + scoped.Count + " 条";
        if (_shown.Count > 0)
        {
            _list.SelectedIndex = 0;
        }
        else
        {
            _name.Text = string.Empty;
            _detail.Text = string.Empty;
            _extra.Text = string.Empty;
        }
    }

    private void ShowSelection()
    {
        if (_list.SelectedItem is not CatalogItem item)
        {
            return;
        }

        _name.Text = item.Group + " · " + item.Name;
        _detail.Text = item.Detail;
        _extra.Text = item.Extra;
    }

    private async Task CopyAsync()
    {
        if (_list.SelectedItem is not CatalogItem item)
        {
            return;
        }

        var name = item.Name;
        if (await ClipboardText.SetAsync(this, name))
        {
            _status.Text = "已复制 " + name;
        }
        else
        {
            _status.Text = "剪贴板不可用";
        }
    }

    private async Task CopyQuotedAsync()
    {
        if (_list.SelectedItem is not CatalogItem item)
        {
            return;
        }

        var name = _session.Dialect.Quote(item.Name);
        if (await ClipboardText.SetAsync(this, name))
        {
            _status.Text = "已复制 " + name;
        }
        else
        {
            _status.Text = "剪贴板不可用";
        }
    }
}
