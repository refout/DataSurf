using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Workspace;

/// <summary>书签列表里的一条：来源类型、助记符 / 编号、行号与该行文本。</summary>
internal sealed record BookmarkEntry(string Kind, string Label, int Line, string Text);

/// <summary>
/// 书签列表窗：汇总当前页的普通书签、数字槽与字母槽，支持定位预览、
/// 上下调整顺序、按行号排序与删除选中。分组 / 类型管理模型暂未落地，
/// 对应 BookmarksView 子动作不在此窗内提供。
/// </summary>
internal sealed class BookmarksListView : Window
{
    private readonly ListBox _list = new();
    private readonly List<BookmarkEntry> _entries = new();
    private readonly Button _previewButton;
    private readonly Button _moveUpButton;
    private readonly Button _moveDownButton;
    private readonly Button _sortButton;
    private readonly Button _deleteButton;

    /// <summary>定位到选中书签对应的编辑器行。</summary>
    public event Action<BookmarkEntry>? PreviewRequested;

    /// <summary>删除选中书签，由外壳从书签集合里移除。</summary>
    public event Action<BookmarkEntry>? DeleteRequested;

    public BookmarksListView()
    {
        Title = "书签";
        Width = 620;
        Height = 440;
        MinWidth = 460;
        MinHeight = 320;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _list.Background = Brushes.Transparent;
        _list.SelectionChanged += (_, _) => SyncButtons();

        _previewButton = new Button { Content = "定位预览", Margin = new Thickness(0, 0, 8, 0) };
        _previewButton.Click += (_, _) => PreviewSelected();
        _moveUpButton = new Button { Content = "上移", Margin = new Thickness(0, 0, 8, 0) };
        _moveUpButton.Click += (_, _) => MoveSelected(-1);
        _moveDownButton = new Button { Content = "下移", Margin = new Thickness(0, 0, 8, 0) };
        _moveDownButton.Click += (_, _) => MoveSelected(1);
        _sortButton = new Button { Content = "按行号排序", Margin = new Thickness(0, 0, 8, 0) };
        _sortButton.Click += (_, _) => SortByLine();
        _deleteButton = new Button { Content = "删除选中" };
        _deleteButton.Click += (_, _) => DeleteSelected();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { _previewButton, _moveUpButton, _moveDownButton, _sortButton, _deleteButton },
        };

        var body = new DockPanel { Margin = new Thickness(12, 12, 12, 12), LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        body.Children.Add(_list);
        Content = body;

        SyncButtons();
    }

    internal int CountForTest => _entries.Count;

    internal int SelectedLineForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _entries.Count
            ? _entries[_list.SelectedIndex].Line
            : -1;

    internal IReadOnlyList<string> OrderLabelsForTest => _entries.Select(static entry => entry.Label).ToArray();

    internal IReadOnlyList<int> OrderLinesForTest => _entries.Select(static entry => entry.Line).ToArray();

    /// <summary>替换书签条目列表并重刷展示。</summary>
    /// <param name="entries">当前页的书签、数字槽与字母槽条目。</param>
    public void SetEntries(IEnumerable<BookmarkEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        Refresh();
    }

    internal void PreviewSelectedForTest() => PreviewSelected();

    internal void MoveSelectedForTest(int delta) => MoveSelected(delta);

    internal void SortForTest() => SortByLine();

    internal bool DeleteSelectedForTest() => DeleteSelected();

    private void PreviewSelected()
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            return;
        }

        PreviewRequested?.Invoke(entry);
    }

    private void MoveSelected(int delta)
    {
        var index = _list.SelectedIndex;
        if (index < 0 || _entries.Count < 2)
        {
            return;
        }

        var target = index + delta;
        if (target < 0 || target >= _entries.Count)
        {
            return;
        }

        (_entries[index], _entries[target]) = (_entries[target], _entries[index]);
        Refresh();
        _list.SelectedIndex = target;
    }

    private void SortByLine()
    {
        _entries.Sort(static (first, second) => first.Line.CompareTo(second.Line));
        Refresh();
    }

    private bool DeleteSelected()
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            return false;
        }

        DeleteRequested?.Invoke(entry);
        _entries.Remove(entry);
        Refresh();
        return true;
    }

    private BookmarkEntry? SelectedEntry() =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _entries.Count
            ? _entries[_list.SelectedIndex]
            : null;

    private void Refresh()
    {
        _list.ItemsSource = _entries.Select(BuildRow).ToArray();
        if (_entries.Count > 0 && _list.SelectedIndex < 0)
        {
            _list.SelectedIndex = 0;
        }

        SyncButtons();
    }

    private void SyncButtons()
    {
        var hasSelection = SelectedEntry() is not null;
        _previewButton.IsEnabled = hasSelection;
        _moveUpButton.IsEnabled = hasSelection;
        _moveDownButton.IsEnabled = hasSelection;
        _deleteButton.IsEnabled = hasSelection;
        _sortButton.IsEnabled = _entries.Count > 1;
    }

    private static Control BuildRow(BookmarkEntry entry)
    {
        var kind = new TextBlock
        {
            Text = entry.Kind,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 56,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var label = new TextBlock
        {
            Text = entry.Label,
            FontSize = 12,
            Foreground = Palette.TextStrong,
            Width = 48,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var line = new TextBlock
        {
            Text = "第 " + entry.Line + " 行",
            FontSize = 11,
            Foreground = Palette.Muted,
            Width = 72,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var text = new TextBlock
        {
            Text = entry.Text,
            FontSize = 12,
            Foreground = Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(6, 3),
            Children = { kind, label, line, text },
        };
    }
}
