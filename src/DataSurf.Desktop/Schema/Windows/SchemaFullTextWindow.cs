using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Windows;

/// <summary>
/// 跨对象全文检索：对象名 + 服务器定义文本（函数/过程体、视图定义、模块正文）。
/// 检索走当前会话的系统目录，命中列表双击跳到对应对象；未连接时只提示，不建空窗口。
/// </summary>
internal sealed class SchemaFullTextWindow : Window
{
    private readonly IDbSession? _session;
    private readonly Action<ObjectRef> _openTable;
    private readonly Action<ObjectRef> _openDefinition;
    private readonly TextBox _query = new();
    private readonly ListBox _list = new();
    private readonly TextBlock _status = new();
    private IReadOnlyList<DefinitionSearchHit> _hits = Array.Empty<DefinitionSearchHit>();
    private bool _closed;

    private SchemaFullTextWindow(IDbSession? session, Action<ObjectRef> openTable, Action<ObjectRef> openDefinition)
    {
        _session = session;
        _openTable = openTable;
        _openDefinition = openDefinition;

        Title = "跨对象全文检索";
        Width = 760;
        Height = 460;
        MinWidth = 520;
        MinHeight = 320;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildLayout();
        Closed += (_, _) => _closed = true;
    }

    /// <summary>打开检索窗口。</summary>
    public static SchemaFullTextWindow Show(Window owner, IDbSession? session, Action<ObjectRef> openTable, Action<ObjectRef> openDefinition)
    {
        var window = new SchemaFullTextWindow(session, openTable, openDefinition);
        window.Show(owner);
        return window;
    }

    internal static SchemaFullTextWindow ForTest(IDbSession? session, Action<ObjectRef> openTable, Action<ObjectRef> openDefinition) =>
        new(session, openTable, openDefinition);

    /// <summary>最近一次检索命中数；自检据此回读真实请求的结果规模。</summary>
    internal int LastHitCount => _hits.Count;

    internal IReadOnlyList<DefinitionSearchHit> LastHitsForTest => _hits;

    internal bool IsClosedForTest => _closed;

    internal async Task RunForTestAsync(string keyword)
    {
        _query.Text = keyword;
        await SearchAsync();
    }

    internal DefinitionSearchHit? LastActivatedForTest { get; private set; }

    internal void ActivateFirstForTest()
    {
        if (_hits.Count > 0)
        {
            Activate(_hits[0]);
        }
    }

    private void BuildLayout()
    {
        _query.PlaceholderText = "检索对象名或定义文本（回车检索，Esc 关闭）";
        _query.Margin = new Thickness(12, 12, 12, 6);
        _query.KeyDown += OnQueryKeyDown;

        _list.Background = Brushes.Transparent;
        _list.DoubleTapped += (_, _) => ActivateCurrent();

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
                _ = SearchAsync();
                break;
        }
    }

    private async Task SearchAsync()
    {
        if (_session is null)
        {
            _status.Text = "尚未连接数据源";
            return;
        }

        var keyword = _query.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(keyword))
        {
            _hits = Array.Empty<DefinitionSearchHit>();
            _list.ItemsSource = Array.Empty<Control>();
            _status.Text = "输入关键词后检索对象名与定义文本";
            return;
        }

        _status.Text = "正在检索系统目录…";
        _hits = await DefinitionSearch.SearchAsync(_session, keyword, CancellationToken.None);
        _list.ItemsSource = _hits.Select(BuildRow).ToArray();
        _list.SelectedIndex = _hits.Count > 0 ? 0 : -1;
        _status.Text = "命中 " + _hits.Count + " 个对象（方言 " + _session.Descriptor.Id + "）";
    }

    private void ActivateCurrent()
    {
        if (_hits.Count == 0)
        {
            return;
        }

        var index = _list.SelectedIndex;
        var hit = index >= 0 && index < _hits.Count ? _hits[index] : _hits[0];
        Activate(hit);
    }

    private void Activate(DefinitionSearchHit hit)
    {
        LastActivatedForTest = hit;
        var reference = new ObjectRef(hit.Schema, hit.Name, hit.Kind);
        if (hit.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
            || hit.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
        {
            _openTable(reference);
        }
        else
        {
            _openDefinition(reference);
        }
    }

    private static Control BuildRow(DefinitionSearchHit hit)
    {
        var kind = new TextBlock
        {
            Text = hit.Kind,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 72,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var title = new TextBlock
        {
            Text = string.IsNullOrEmpty(hit.Schema) ? hit.Name : hit.Schema + "." + hit.Name,
            FontSize = 13,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var snippet = new TextBlock
        {
            Text = hit.Snippet,
            FontSize = 11,
            Foreground = Palette.Muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0),
        };

        var panel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Margin = new Thickness(8, 4),
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children = { kind, title },
                },
                snippet,
            },
        };

        return panel;
    }
}
