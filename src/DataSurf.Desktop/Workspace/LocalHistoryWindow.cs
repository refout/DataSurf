using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.History;

namespace DataSurf.Desktop.Workspace;

/// <summary>
/// SQL 编辑器本地历史：左边快照列表（时间戳 + 摘要），右边选中快照原文预览；
/// 双击或按“恢复”把快照内容写回编辑器。快照由 <see cref="EditorHistoryStore"/> 落盘，跨重启保留。
/// </summary>
internal sealed class LocalHistoryWindow : Window
{
    private readonly EditorHistoryStore _store;
    private readonly string _source;
    private readonly Action<string> _restore;
    private readonly ListBox _list = new();
    private readonly TextBox _preview = new();
    private readonly TextBlock _status = new();
    private readonly Button _restoreButton = new() { Content = "恢复此版本", FontSize = 12 };
    private IReadOnlyList<EditorHistoryEntry> _entries = Array.Empty<EditorHistoryEntry>();

    public LocalHistoryWindow(EditorHistoryStore store, string source, Action<string> restore)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(restore);
        _store = store;
        _source = source;
        _restore = restore;

        Title = "本地历史 · " + source;
        Width = 880;
        Height = 560;
        MinWidth = 620;
        MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _list.SelectionChanged += (_, _) => ShowSelected();
        _list.DoubleTapped += (_, _) => RestoreSelected();

        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.IsReadOnly = true;
        _preview.AcceptsReturn = true;
        _preview.TextWrapping = TextWrapping.NoWrap;
        _preview.Background = Palette.Surface;
        _preview.Foreground = Palette.Text;
        _preview.BorderThickness = new Thickness(1);
        _preview.BorderBrush = Palette.Border;

        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.Margin = new Thickness(12, 8, 12, 0);

        var listHost = new DockPanel { Width = 280, LastChildFill = true };
        DockPanel.SetDock(_status, Dock.Top);
        listHost.Children.Add(_status);
        listHost.Children.Add(_list);

        var close = new Button { Content = "关闭", FontSize = 12 };
        close.Click += (_, _) => Close();
        _restoreButton.IsEnabled = false;
        _restoreButton.Click += (_, _) => RestoreSelected();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { _restoreButton, close },
        };

        var right = new DockPanel { Margin = new Thickness(12, 8, 12, 12), LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Bottom);
        right.Children.Add(actions);
        right.Children.Add(_preview);

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(listHost, Dock.Left);
        body.Children.Add(listHost);
        body.Children.Add(right);
        Content = body;

        Opened += (_, _) => Load();
    }

    internal int CountForTest => _entries.Count;

    internal EditorHistoryEntry? SelectedForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _entries.Count
            ? _entries[_list.SelectedIndex]
            : null;

    internal string? PreviewForTest => _preview.Text;

    internal void SelectForTest(int index) => _list.SelectedIndex = index;

    internal void LoadForTest() => Load();

    internal string? RestoreSelectedContentForTest() =>
        SelectedForTest is { } entry ? _store.Read(_source, entry.Id) : null;

    private void Load()
    {
        _entries = _store.List(_source);
        _list.Items.Clear();
        if (_entries.Count == 0)
        {
            _status.Text = "还没有历史快照；保存或执行一次查询后会留下版本";
            _preview.Text = string.Empty;
            return;
        }

        _status.Text = "共 " + _entries.Count + " 个快照，选中预览，双击恢复";
        foreach (var entry in _entries)
        {
            var firstLine = entry.Content.Split('\n')[0].Trim();
            if (firstLine.Length > 40)
            {
                firstLine = firstLine[..40] + "…";
            }

            _list.Items.Add(new ListBoxItem
            {
                Content = new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = entry.At.ToLocalTime().ToString("MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                            FontSize = 12,
                            Foreground = Palette.TextStrong,
                        },
                        new TextBlock
                        {
                            Text = firstLine,
                            FontSize = 11,
                            Foreground = Palette.Faint,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                        },
                    },
                },
            });
        }

        _list.SelectedIndex = 0;
    }

    private void ShowSelected()
    {
        var entry = SelectedForTest;
        if (entry is null)
        {
            _restoreButton.IsEnabled = false;
            return;
        }

        _preview.Text = entry.Content;
        _restoreButton.IsEnabled = true;
    }

    private void RestoreSelected()
    {
        var entry = SelectedForTest;
        if (entry is null)
        {
            return;
        }

        var content = _store.Read(_source, entry.Id);
        if (content is null)
        {
            _status.Text = "这个快照的内容读不到了";
            return;
        }

        _restore(content);
        Close();
    }
}
