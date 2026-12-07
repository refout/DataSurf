using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Switcher;

/// <summary>切换器浮层候选项：标题、补充说明、是否有未修改内容与选中后执行的动作。</summary>
internal sealed record SwitcherItem(string Title, string Detail, Action Activate, bool Modified = false);

/// <summary>
/// 切换器浮层：列出打开的页签与最近对象，上下键移动，回车激活，Esc 关闭。
/// 与命令面板同属浮层，隐藏时不占位也不吃鼠标。
/// </summary>
internal sealed class SwitcherOverlay : Border
{
    private readonly ListBox _list = new();
    private readonly List<SwitcherItem> _items = new();
    private readonly List<SwitcherItem> _shown = new();
    private bool _changedOnly;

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
            Text = Ui.T("Switcher Hint"),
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

    /// <summary>仅列出有未保存修改的页签；开启后过滤掉干净页签。</summary>
    public bool ChangedOnly
    {
        get => _changedOnly;
        set
        {
            _changedOnly = value;
            Refresh();
        }
    }

    internal int CountForTest => _shown.Count;

    internal int AllCountForTest => _items.Count;

    internal bool ChangedOnlyForTest => _changedOnly;

    internal string SelectedTitleForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _shown.Count
            ? _shown[_list.SelectedIndex].Title
            : string.Empty;

    /// <summary>替换候选项并选中第一项。</summary>
    /// <param name="items">页签与最近对象候选项。</param>
    public void SetItems(IEnumerable<SwitcherItem> items)
    {
        _items.Clear();
        _items.AddRange(items);
        Refresh();
    }

    /// <summary>打开浮层并把选中项复位到第一条。</summary>
    public void Open()
    {
        IsVisible = true;
        _list.SelectedIndex = _shown.Count > 0 ? 0 : -1;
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
        if (_shown.Count == 0)
        {
            return;
        }

        var next = SwitcherSelection.Wrap(_shown.Count, _list.SelectedIndex, delta);
        _list.SelectedIndex = next;
        _list.ScrollIntoView(next);
    }

    /// <summary>迭代到下一项并直接激活，不保持浮层停留。</summary>
    public void ActivateNext()
    {
        if (_shown.Count == 0)
        {
            return;
        }

        Move(1);
        ActivateCurrent();
    }

    private void Refresh()
    {
        _shown.Clear();
        foreach (var item in _items)
        {
            if (!_changedOnly || item.Modified)
            {
                _shown.Add(item);
            }
        }

        _list.ItemsSource = _shown.Select(BuildRow).ToArray();
        _list.SelectedIndex = _shown.Count > 0 ? 0 : -1;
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
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _shown.Count)
        {
            return;
        }

        var item = _shown[_list.SelectedIndex];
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
