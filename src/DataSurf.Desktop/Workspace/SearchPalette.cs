using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Workspace;
/// <summary>搜索面板里的一条：对象、文档或命令，Run 是选中后的动作。</summary>
internal sealed record SearchEntry(string Kind, string Title, string Detail, Action Run);

/// <summary>
/// 全局搜索：输入即过滤，回车执行，上下键换选中。
/// 索引在打开时按当前状态重建，不维护增量。
/// </summary>
internal sealed class SearchPalette : Border
{
    private readonly TextBox _query = new();
    private readonly ListBox _list = new();
    private readonly List<SearchEntry> _all = new();
    private readonly List<SearchEntry> _shown = new();

    public SearchPalette()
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

        _query.PlaceholderText = "搜索对象、文档或命令（回车执行，Esc 关闭）";
        _query.Margin = new Thickness(10, 10, 10, 6);
        _query.KeyDown += OnQueryKeyDown;
        _query.TextChanged += (_, _) => Refresh();

        _list.Background = Brushes.Transparent;
        _list.MaxHeight = 340;
        _list.DoubleTapped += (_, _) => ActivateCurrent();

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_query, Dock.Top);
        body.Children.Add(_query);
        body.Children.Add(_list);
        Child = body;
    }

    /// <summary>选中一条后由外壳执行，面板自己先关掉。</summary>
    public event Action<SearchEntry>? Activated;

    public bool IsOpen => IsVisible;

    public void SetEntries(IEnumerable<SearchEntry> entries)
    {
        _all.Clear();
        _all.AddRange(entries);
    }

    public void Open()
    {
        IsVisible = true;
        _query.Text = string.Empty;
        Refresh();
        _query.Focus();
    }

    public void Close()
    {
        IsVisible = false;
        _list.ItemsSource = null;
    }

    /// <summary>自检用：写入查询词并返回当前候选条数。</summary>
    internal int SetQueryForTest(string text)
    {
        _query.Text = text;
        Refresh();
        return _shown.Count;
    }

    internal void ActivateForTest() => ActivateCurrent();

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

            case Key.Tab:
                e.Handled = true;
                CompleteSelection();
                break;
        }
    }

    /// <summary>Tab 补全：把当前候选的标题填回查询框，再继续过滤。</summary>
    private void CompleteSelection()
    {
        if (_shown.Count == 0)
        {
            return;
        }

        var index = _list.SelectedIndex;
        var entry = index >= 0 && index < _shown.Count ? _shown[index] : _shown[0];
        if ((_query.Text ?? string.Empty).Equals(entry.Title, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _query.Text = entry.Title;
        _query.CaretIndex = (_query.Text ?? string.Empty).Length;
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

    private void ActivateCurrent()
    {
        if (_shown.Count == 0)
        {
            return;
        }

        var index = _list.SelectedIndex;
        var entry = index >= 0 && index < _shown.Count ? _shown[index] : _shown[0];
        Close();
        Activated?.Invoke(entry);
    }

    /// <summary>空格分隔的每个词都要出现；标题命中的排在详情命中之前。</summary>
    private void Refresh()
    {
        var tokens = (_query.Text ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        _shown.Clear();
        if (tokens.Length == 0)
        {
            _shown.AddRange(_all);
        }
        else
        {
            var titleHits = new List<SearchEntry>();
            var detailHits = new List<SearchEntry>();
            foreach (var entry in _all)
            {
                if (!tokens.All(token => Matches(entry, token)))
                {
                    continue;
                }

                if (tokens.All(token => entry.Title.Contains(token, StringComparison.OrdinalIgnoreCase)))
                {
                    titleHits.Add(entry);
                }
                else
                {
                    detailHits.Add(entry);
                }
            }

            _shown.AddRange(titleHits);
            _shown.AddRange(detailHits);
        }

        _list.ItemsSource = _shown.Select(BuildRow).ToArray();
        _list.SelectedIndex = _shown.Count > 0 ? 0 : -1;
    }

    private static bool Matches(SearchEntry entry, string token) =>
        entry.Title.Contains(token, StringComparison.OrdinalIgnoreCase)
        || entry.Detail.Contains(token, StringComparison.OrdinalIgnoreCase)
        || entry.Kind.Contains(token, StringComparison.OrdinalIgnoreCase);

    private static Control BuildRow(SearchEntry entry)
    {
        var kind = new TextBlock
        {
            Text = entry.Kind,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 32,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var title = new TextBlock
        {
            Text = entry.Title,
            FontSize = 13,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var detail = new TextBlock
        {
            Text = entry.Detail,
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 3),
            Children = { kind, title, detail },
        };

        return row;
    }
}
