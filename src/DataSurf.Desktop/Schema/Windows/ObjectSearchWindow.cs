using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Windows;
/// <summary>
/// 数据库对象检索（GotoDatabaseObject）：跨 schema 模糊匹配表、视图、列与例程，
/// 回车跳转到对象数据页并记入导航历史，Esc 关闭。入口固定为“搜索”菜单的
/// “对象检索… Ctrl+Alt+O”。
/// </summary>
internal sealed class ObjectSearchWindow : Window
{
    private readonly ShellWindow _shell;
    private readonly IDbSession _session;
    private readonly NavigationHistory _history;
    private readonly TextBox _query = new();
    private readonly ListBox _list = new();
    private readonly TextBlock _status = new();
    private IReadOnlyList<ObjectSearchEntry> _all = Array.Empty<ObjectSearchEntry>();
    private IReadOnlyList<ObjectSearchEntry> _shown = Array.Empty<ObjectSearchEntry>();
    private bool _loaded;
    private bool _closed;

    private ObjectSearchWindow(ShellWindow shell, IDbSession session, NavigationHistory history)
    {
        _shell = shell;
        _session = session;
        _history = history;

        Title = "对象检索";
        Width = 720;
        Height = 440;
        MinWidth = 480;
        MinHeight = 320;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildLayout();
        Opened += async (_, _) => await LoadAsync();
        Closed += (_, _) => _closed = true;
    }

    /// <summary>打开检索窗口；未连接时只提示，不建空窗口。</summary>
    public static Task ShowAsync(ShellWindow shell, IDbSession? session)
    {
        if (session is null)
        {
            new InfoWindow("对象检索", "按名称检索数据库对象", "先连接一个数据源，再检索表 / 视图 / 列 / 例程。").Show(shell);
            return Task.CompletedTask;
        }

        var window = new ObjectSearchWindow(shell, session, SharedObjectHistory.Instance);
        window.Show(shell);
        return Task.CompletedTask;
    }

    internal static ObjectSearchWindow ForTest(ShellWindow shell, IDbSession session, NavigationHistory history) =>
        new(shell, session, history);

    internal IReadOnlyList<ObjectSearchEntry> ShownForTest => _shown;

    internal ObjectSearchEntry? LastOpenedForTest { get; private set; }

    internal bool IsClosedForTest => _closed;

    internal async Task LoadForTestAsync() => await LoadAsync();

    internal int SetQueryForTest(string text)
    {
        _query.Text = text;
        ApplyFilter();
        return _shown.Count;
    }

    internal void SelectForTest(ObjectSearchEntry entry)
    {
        var index = -1;
        for (var i = 0; i < _shown.Count; i++)
        {
            if (ReferenceEquals(_shown[i], entry))
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            _list.SelectedIndex = index;
        }
    }

    internal void CloseForTest()
    {
        _closed = true;
        Close();
    }

    internal async Task<TableDocument?> ActivateForTestAsync() => await ActivateCurrentAsync();

    private void BuildLayout()
    {
        _query.PlaceholderText = "检索表、视图、列、例程（回车跳转，Esc 关闭）";
        _query.Margin = new Thickness(12, 12, 12, 6);
        _query.KeyDown += OnQueryKeyDown;
        _query.TextChanged += (_, _) => ApplyFilter();

        _list.Background = Brushes.Transparent;
        _list.DoubleTapped += (_, _) => _ = ActivateCurrentAsync();

        _status.Foreground = Palette.Muted;
        _status.FontSize = 11;
        _status.Margin = new Thickness(12, 4, 12, 10);

        var root = new DockPanel();
        DockPanel.SetDock(_query, Dock.Top);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_query);
        root.Children.Add(_status);
        root.Children.Add(_list);
        Content = root;
    }

    private async Task LoadAsync()
    {
        _status.Text = "正在读取结构元数据…";
        _all = await ObjectSearchCatalog.LoadAsync(_session, CancellationToken.None);
        _loaded = true;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (!_loaded)
        {
            return;
        }

        _shown = ObjectSearchCatalog.Filter(_all, _query.Text ?? string.Empty);
        _list.ItemsSource = _shown.Select(BuildRow).ToArray();
        _list.SelectedIndex = _shown.Count > 0 ? 0 : -1;
        _status.Text = _shown.Count + " / " + _all.Count + " 条命中";
    }

    private void OnQueryKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                Close();
                break;

            case Key.Enter:
                e.Handled = true;
                _ = ActivateCurrentAsync();
                break;

            case Key.Down:
                e.Handled = true;
                Move(1);
                break;

            case Key.Up:
                e.Handled = true;
                Move(-1);
                break;
        }
    }

    private void Move(int delta)
    {
        if (_shown.Count == 0)
        {
            return;
        }

        var next = Math.Clamp(_list.SelectedIndex + delta, 0, _shown.Count - 1);
        _list.SelectedIndex = next;
        _list.ScrollIntoView(next);
    }

    private async Task<TableDocument?> ActivateCurrentAsync()
    {
        if (_shown.Count == 0)
        {
            return null;
        }

        var index = _list.SelectedIndex;
        var entry = index >= 0 && index < _shown.Count ? _shown[index] : _shown[0];

        var isTable = entry.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
            || entry.Kind.Equals("view", StringComparison.OrdinalIgnoreCase)
            || entry.Kind.Equals("column", StringComparison.OrdinalIgnoreCase);
        if (!isTable)
        {
            _status.Text = entry.Kind + " 类型的对象暂不支持从检索跳转数据页";
            return null;
        }

        var document = await _shell.OpenTableDocumentForTestAsync(entry.Schema, entry.Name);
        if (document is null)
        {
            _status.Text = "未能打开 " + entry.Qualified;
            return null;
        }

        LastOpenedForTest = entry;
        _history.Record(new ObjectTarget(entry.Schema, entry.Name));
        Close();
        return document;
    }

    private static Control BuildRow(ObjectSearchEntry entry)
    {
        var kind = new TextBlock
        {
            Text = entry.Column is not null ? "列" : entry.Kind,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 48,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var title = new TextBlock
        {
            Text = entry.Column ?? entry.Name,
            FontSize = 13,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var detail = new TextBlock
        {
            Text = entry.Column is not null
                ? entry.Qualified + " · " + entry.Detail
                : entry.Schema + " · " + entry.Detail,
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 3),
            Children = { kind, title, detail },
        };
    }
}
