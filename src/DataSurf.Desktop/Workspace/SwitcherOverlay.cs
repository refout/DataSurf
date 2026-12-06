using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Workspace;

/// <summary>切换器浮层候选项：标题、补充说明与选中后执行的动作。</summary>
internal sealed record SwitcherItem(string Title, string Detail, Action Activate);

/// <summary>
/// 切换器浮层：列出打开的页签与最近对象，上下键移动，回车激活，Esc 关闭。
/// 与命令面板同属浮层，隐藏时不占位也不吃鼠标。
/// </summary>
internal sealed class SwitcherOverlay : Border
{
    private readonly ListBox _list = new();
    private readonly List<SwitcherItem> _items = new();

    public SwitcherOverlay()
    {
        IsVisible = false;
        Width = 560;
        MaxHeight = 420;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Top;
        Margin = new Thickness(0, 72, 0, 0);
        Background = Palette.SurfaceAlt;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1);

        var header = new TextBlock
        {
            Text = "切换器 · 上下键移动，回车打开，Esc 关闭",
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(10, 10, 10, 6),
        };

        _list.Background = Brushes.Transparent;
        _list.MaxHeight = 340;
        _list.DoubleTapped += (_, _) => ActivateCurrent();
        _list.KeyDown += OnListKeyDown;

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        body.Children.Add(_list);
        Child = body;
    }

    /// <summary>选中一条后由外壳执行，浮层自己先关掉。</summary>
    public event Action<SwitcherItem>? Activated;

    /// <summary>浮层当前是否可见。</summary>
    public bool IsOpen => IsVisible;

    internal int CountForTest => _items.Count;

    internal string SelectedTitleForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _items.Count
            ? _items[_list.SelectedIndex].Title
            : string.Empty;

    /// <summary>替换候选项并选中第一项。</summary>
    /// <param name="items">页签与最近对象候选项。</param>
    public void SetItems(IEnumerable<SwitcherItem> items)
    {
        _items.Clear();
        _items.AddRange(items);
        _list.ItemsSource = _items.Select(BuildRow).ToArray();
        _list.SelectedIndex = _items.Count > 0 ? 0 : -1;
    }

    /// <summary>打开浮层并把选中项复位到第一条。</summary>
    public void Open()
    {
        IsVisible = true;
        _list.SelectedIndex = _items.Count > 0 ? 0 : -1;
    }

    /// <summary>关闭浮层并清空候选列表。</summary>
    public void Close()
    {
        IsVisible = false;
        _list.ItemsSource = null;
    }

    /// <summary>自检 / 动作本体：环形移动选中项。</summary>
    public void Move(int delta)
    {
        if (_items.Count == 0)
        {
            return;
        }

        var next = SwitcherSelection.Wrap(_items.Count, _list.SelectedIndex, delta);
        _list.SelectedIndex = next;
        _list.ScrollIntoView(next);
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                Close();
                break;

            case Key.Enter:
                e.Handled = true;
                ActivateCurrent();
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

    private void ActivateCurrent()
    {
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _items.Count)
        {
            return;
        }

        var item = _items[_list.SelectedIndex];
        Close();
        Activated?.Invoke(item);
    }

    private static Control BuildRow(SwitcherItem item)
    {
        var title = new TextBlock
        {
            Text = item.Title,
            FontSize = 13,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var detail = new TextBlock
        {
            Text = item.Detail,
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
            Children = { title, detail },
        };
    }
}
