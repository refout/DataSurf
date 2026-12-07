using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Bookmarks;
/// <summary>书签列表里的一条：来源类型、助记符 / 编号、行号与该行文本。</summary>
internal sealed record BookmarkEntry(string Kind, string Label, int Line, string Text)
{
    /// <summary>文档级书签（页签收藏）：<see cref="Line"/> 为 0 时用标题定位页签。</summary>
    public string? DocumentTitle { get; init; }

    /// <summary>所属书签类型 id；为空时按默认类型展示。</summary>
    public string? TypeId { get; init; }

    /// <summary>类型标记色（十六进制），由类型模型回写。</summary>
    public string? TypeColor { get; init; }

    /// <summary>类型所属分组。</summary>
    public string? Group { get; init; }

    /// <summary>用户给书签槽位写的描述（EditBookmark 回写）。</summary>
    public string? Description { get; init; }
}

/// <summary>书签列表窗的展示选项：确认删除、双向自动滚动与按行分组都由这里落地。</summary>
internal sealed class BookmarkViewOptions
{
    /// <summary>删除条目前先弹确认。</summary>
    public bool AskBeforeDelete { get; set; }

    /// <summary>选中条目即跳到对应源位置。</summary>
    public bool AutoscrollToSource { get; set; } = true;

    /// <summary>编辑器光标落在书签行时，列表回写选中对应条目。</summary>
    public bool AutoscrollFromSource { get; set; }

    /// <summary>把同一行上的书签聚到一个分组标题下展示。</summary>
    public bool GroupByLine { get; set; }
}

/// <summary>列表行：要么是书签条目，要么是按行分组时的分组标题。</summary>
internal sealed record BookmarkRow(BookmarkEntry? Entry, string? Header);

/// <summary>
/// 书签列表窗：汇总当前页的普通书签、数字槽与字母槽，支持定位预览、
/// 上下调整顺序、按行号排序、重命名、打开选中与删除选中。分组 / 类型管理模型暂未落地，
/// 对应 BookmarksView 类型子动作不在此窗内提供。
/// </summary>
internal sealed class BookmarksListView : Window
{
    private readonly ListBox _list = new();
    private readonly List<BookmarkEntry> _entries = new();
    private readonly List<BookmarkRow> _rows = new();
    private readonly BookmarkViewOptions _options;
    private readonly BookmarkTypeModel _types;
    private readonly Button _previewButton;
    private readonly Button _openButton;
    private readonly Button _renameButton;
    private readonly Button _moveUpButton;
    private readonly Button _moveDownButton;
    private readonly Button _sortButton;
    private readonly Button _deleteButton;
    private readonly ToggleButton _askDeleteToggle;
    private readonly ToggleButton _toSourceToggle;
    private readonly ToggleButton _fromSourceToggle;
    private readonly ToggleButton _groupToggle;

    /// <summary>定位到选中书签对应的编辑器行。</summary>
    public event Action<BookmarkEntry>? PreviewRequested;

    /// <summary>删除选中书签，由外壳从书签集合里移除。</summary>
    public event Action<BookmarkEntry>? DeleteRequested;

    /// <summary>把选中书签改名为给定标签，由外壳回写持久化字典。</summary>
    public event Action<BookmarkEntry, string>? RenameRequested;

    /// <summary>在对应页签与编辑器位置打开选中书签。</summary>
    public event Action<BookmarkEntry>? OpenRequested;

    /// <summary>删除前的确认回调；返回 <see langword="false"/> 时取消删除。</summary>
    public event Func<BookmarkEntry, Task<bool>>? ConfirmDeleteRequested;

    public BookmarksListView(BookmarkViewOptions? options = null, BookmarkTypeModel? types = null)
    {
        _options = options ?? new BookmarkViewOptions();
        _types = types ?? BookmarkTypeModel.Default;
        _types.Changed += Refresh;
        Title = Ui.T("Bookmarks");
        Width = 620;
        Height = 460;
        MinWidth = 460;
        MinHeight = 320;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _list.Background = Brushes.Transparent;
        _list.SelectionChanged += (_, _) => OnSelectionChanged();

        _previewButton = new Button { Content = Ui.T("Preview Location"), Margin = new Thickness(0, 0, 8, 0) };
        _previewButton.Click += (_, _) => PreviewSelected();
        _openButton = new Button { Content = Ui.T("Open"), Margin = new Thickness(0, 0, 8, 0) };
        _openButton.Click += (_, _) => OpenSelected();
        _renameButton = new Button { Content = Ui.T("Rename"), Margin = new Thickness(0, 0, 8, 0) };
        _renameButton.Click += (_, _) => RenameSelected();
        _moveUpButton = new Button { Content = Ui.T("Move Up"), Margin = new Thickness(0, 0, 8, 0) };
        _moveUpButton.Click += (_, _) => MoveSelected(-1);
        _moveDownButton = new Button { Content = Ui.T("Move Down"), Margin = new Thickness(0, 0, 8, 0) };
        _moveDownButton.Click += (_, _) => MoveSelected(1);
        _sortButton = new Button { Content = Ui.T("Sort by Line Number"), Margin = new Thickness(0, 0, 8, 0) };
        _sortButton.Click += (_, _) => SortByLine();
        _deleteButton = new Button { Content = Ui.T("Delete Selected") };
        _deleteButton.Click += async (_, _) => await DeleteSelectedAsync();

        _askDeleteToggle = MakeToggle(Ui.T("Confirm Before Delete"), _options.AskBeforeDelete, value => _options.AskBeforeDelete = value);
        _toSourceToggle = MakeToggle(Ui.T("Scroll to Source"), _options.AutoscrollToSource, value => _options.AutoscrollToSource = value);
        _fromSourceToggle = MakeToggle(Ui.T("Scroll from Source to Selection"), _options.AutoscrollFromSource, value => _options.AutoscrollFromSource = value);
        _groupToggle = MakeToggle(Ui.T("Group by Line"), _options.GroupByLine, value =>
        {
            _options.GroupByLine = value;
            Refresh();
        });

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { _previewButton, _openButton, _renameButton, _moveUpButton, _moveDownButton, _sortButton, _deleteButton },
        };

        var toggles = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { _askDeleteToggle, _toSourceToggle, _fromSourceToggle, _groupToggle },
        };

        var body = new DockPanel { Margin = new Thickness(12, 12, 12, 12), LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Bottom);
        DockPanel.SetDock(toggles, Dock.Bottom);
        body.Children.Add(actions);
        body.Children.Add(toggles);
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

    internal BookmarkViewOptions OptionsForTest => _options;

    /// <summary>替换书签条目列表并重刷展示。</summary>
    /// <param name="entries">当前页的书签、数字槽与字母槽条目。</param>
    public void SetEntries(IEnumerable<BookmarkEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        Refresh();
    }

    internal void PreviewSelectedForTest() => PreviewSelected();

    internal void OpenSelectedForTest() => OpenSelected();

    internal void RenameSelectedForTest(string label) => ApplyRename(SelectedEntry(), label);

    internal void MoveSelectedForTest(int delta) => MoveSelected(delta);

    internal void SortForTest() => SortByLine();

    internal bool DeleteSelectedForTest() => RemoveEntry(SelectedEntry());

    internal void SelectLineForTest(int line) => SelectLine(line);

    internal bool GroupedForTest => _options.GroupByLine;

    private static ToggleButton MakeToggle(string header, bool initial, Action<bool> onChange)
    {
        var toggle = new ToggleButton { Content = header, IsChecked = initial };
        toggle.IsCheckedChanged += (_, _) => onChange(toggle.IsChecked == true);
        return toggle;
    }

    private void OnSelectionChanged()
    {
        var entry = SelectedEntry();
        if (entry is not null && _options.AutoscrollToSource)
        {
            PreviewRequested?.Invoke(entry);
        }

        SyncButtons();
    }

    private void PreviewSelected()
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            return;
        }

        PreviewRequested?.Invoke(entry);
    }

    private void OpenSelected()
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            return;
        }

        OpenRequested?.Invoke(entry);
    }

    private void RenameSelected()
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            return;
        }

        RenameRequested?.Invoke(entry, entry.Label);
    }

    internal void ApplyRename(BookmarkEntry? entry, string label)
    {
        if (entry is null || string.IsNullOrWhiteSpace(label))
        {
            return;
        }

        var index = _entries.IndexOf(entry);
        if (index >= 0)
        {
            _entries[index] = entry with { Label = label.Trim() };
        }

        Refresh();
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

    private async Task DeleteSelectedAsync()
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            return;
        }

        if (_options.AskBeforeDelete && ConfirmDeleteRequested is not null)
        {
            if (!await ConfirmDeleteRequested(entry))
            {
                return;
            }
        }

        RemoveEntry(entry);
    }

    private bool RemoveEntry(BookmarkEntry? entry)
    {
        if (entry is null)
        {
            return false;
        }

        DeleteRequested?.Invoke(entry);
        _entries.Remove(entry);
        Refresh();
        return true;
    }

    private void SelectLine(int line)
    {
        if (!_options.AutoscrollFromSource)
        {
            return;
        }

        var index = _entries.FindIndex(entry => entry.Line == line);
        if (index >= 0)
        {
            _list.SelectedIndex = index;
        }
    }

    private BookmarkEntry? SelectedEntry()
    {
        var index = _list.SelectedIndex;
        return index >= 0 && index < _rows.Count ? _rows[index].Entry : null;
    }

    private void Refresh()
    {
        _rows.Clear();
        if (_options.GroupByLine)
        {
            foreach (var group in _entries.GroupBy(static entry => entry.Line).OrderBy(static group => group.Key))
            {
                _rows.Add(new BookmarkRow(null, Ui.T("Bookmark Row Group", group.Key)));
                foreach (var entry in group)
                {
                    _rows.Add(new BookmarkRow(entry, null));
                }
            }
        }
        else
        {
            _rows.AddRange(_entries.Select(static entry => new BookmarkRow(entry, null)));
        }

        _list.ItemsSource = _rows.Select(BuildRow).ToArray();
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
        _openButton.IsEnabled = hasSelection;
        _renameButton.IsEnabled = hasSelection;
        _moveUpButton.IsEnabled = hasSelection;
        _moveDownButton.IsEnabled = hasSelection;
        _deleteButton.IsEnabled = hasSelection;
        _sortButton.IsEnabled = _entries.Count > 1;
    }

    private static IBrush BrushFor(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                return new SolidColorBrush(Color.Parse(hex));
            }
            catch (FormatException)
            {
                // 颜色串坏了退回主题弱化色，不拖垮整页渲染
            }
        }

        return Palette.Faint;
    }

    private Control BuildRow(BookmarkRow row)
    {
        if (row.Header is not null)
        {
            return new TextBlock
            {
                Text = row.Header,
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                Foreground = Palette.Muted,
                Margin = new Thickness(6, 6, 6, 2),
            };
        }

        var entry = row.Entry!;
        var type = _types.Find(entry.TypeId);
        var dot = new Avalonia.Controls.Shapes.Ellipse
        {
            Width = 8,
            Height = 8,
            Fill = BrushFor(entry.TypeColor ?? type.Color),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 2, 0),
        };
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
        var group = entry.Group ?? type.Group;
        var line = new TextBlock
        {
            Text = entry.Line > 0 ? Ui.T("Line Number", entry.Line) : Ui.T("Tab Marker"),
            FontSize = 11,
            Foreground = Palette.Muted,
            Width = 72,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var groupBlock = new TextBlock
        {
            Text = group,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 64,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var text = new TextBlock
        {
            Text = entry.Description is { Length: > 0 } ? entry.Description : entry.Text,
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
            Children = { dot, kind, label, line, groupBlock, text },
        };
    }
}
