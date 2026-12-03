using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop;

/// <summary>
/// 右侧大纲：把编辑器里的语句按顺序列出来，点一条把光标和选区落过去。
/// 只做切分后的条目，不解析语法树。
/// </summary>
internal sealed class OutlinePanel : Border
{
    private readonly ListBox _list = new() { Background = Brushes.Transparent };
    private readonly TextBlock _empty = new()
    {
        Text = "编辑器里还没有语句",
        FontSize = 12,
        Foreground = Palette.Muted,
        Margin = new Thickness(12, 8),
    };

    private readonly Action<int, int> _jump;
    private IReadOnlyList<SqlOutlineItem> _items = Array.Empty<SqlOutlineItem>();

    public OutlinePanel(Action<int, int> jump)
    {
        _jump = jump;
        IsVisible = false;
        Width = 280;
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1, 0, 0, 0);

        var title = new TextBlock
        {
            Text = "大纲",
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var close = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("close", 14, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        close.Click += (_, _) => HidePanel();

        var header = new DockPanel
        {
            Margin = new Thickness(12, 0, 6, 0),
            LastChildFill = false,
        };
        header.Children.Add(title);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);

        _list.SelectionChanged += (_, _) =>
        {
            var index = _list.SelectedIndex;
            if (index >= 0 && index < _items.Count)
            {
                _jump(_items[index].Start, _items[index].Length);
            }
        };

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        DockPanel.SetDock(_empty, Dock.Top);
        body.Children.Add(_empty);
        body.Children.Add(_list);

        Child = body;
    }

    public event Action? Closed;

    public bool IsOpen => IsVisible;

    public void ShowPanel() => IsVisible = true;

    public void HidePanel()
    {
        IsVisible = false;
        Closed?.Invoke();
    }

    /// <summary>按最新文本重建条目；面板关着就不做。</summary>
    public void Update(string sql)
    {
        if (!IsVisible)
        {
            return;
        }

        _items = SqlOutline.Build(sql);
        _empty.IsVisible = _items.Count == 0;
        _list.ItemsSource = _items.Select(BuildRow).ToArray();
    }

    private static Control BuildRow(SqlOutlineItem item)
    {
        var kind = new TextBlock
        {
            Text = item.Kind,
            FontSize = 10,
            Foreground = Palette.Faint,
            Width = 62,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var preview = new TextBlock
        {
            Text = item.Preview,
            FontSize = 12,
            Foreground = Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(4, 2) };
        DockPanel.SetDock(kind, Dock.Left);
        row.Children.Add(kind);
        row.Children.Add(preview);
        return row;
    }

    public int Count => _items.Count;
}
