using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Search;
/// <summary>文件内一次匹配：文档偏移、行号与该行文本。</summary>
internal sealed record OccurrenceEntry(int Offset, int Line, string Text);

/// <summary>
/// 文件内用法列表：列出当前单词 / 选中文本在当前文档里的全部匹配，
/// 双击或回车把光标定位到对应偏移。不做跨文件检索，跨库用法走对象检索入口。
/// </summary>
internal sealed class OccurrenceListWindow : Window
{
    private readonly ListBox _list = new();
    private readonly List<OccurrenceEntry> _entries = new();

    /// <summary>选中一条后由外壳定位到编辑器偏移。</summary>
    public event Action<OccurrenceEntry>? EntryActivated;

    public OccurrenceListWindow()
    {
        Title = Ui.T("File Occurrences");
        Width = 620;
        Height = 420;
        MinWidth = 460;
        MinHeight = 300;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _list.Background = Brushes.Transparent;
        _list.DoubleTapped += (_, _) => ActivateCurrent();

        var close = new Button { Content = Ui.T("Close"), IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { close },
        };

        var body = new DockPanel { Margin = new Thickness(12, 12, 12, 12), LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        body.Children.Add(_list);
        Content = body;
    }

    internal int CountForTest => _entries.Count;

    internal int SelectedLineForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _entries.Count
            ? _entries[_list.SelectedIndex].Line
            : -1;

    /// <summary>替换匹配条目并选中第一条。</summary>
    /// <param name="entries">文档内全部匹配。</param>
    public void SetEntries(IEnumerable<OccurrenceEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        _list.ItemsSource = _entries.Select(BuildRow).ToArray();
        _list.SelectedIndex = _entries.Count > 0 ? 0 : -1;
    }

    internal void ActivateForTest() => ActivateCurrent();

    private void ActivateCurrent()
    {
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _entries.Count)
        {
            return;
        }

        EntryActivated?.Invoke(_entries[_list.SelectedIndex]);
        Close();
    }

    private static Control BuildRow(OccurrenceEntry entry)
    {
        var line = new TextBlock
        {
            Text = Ui.T("Line Number", entry.Line),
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
            Children = { line, text },
        };
    }
}
