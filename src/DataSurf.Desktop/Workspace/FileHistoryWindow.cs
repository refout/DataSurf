using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.History;

namespace DataSurf.Desktop.Workspace;
/// <summary>
/// 文件本地历史：左边版本列表，右边该版本与当前内容的 diff，底下恢复按钮。
/// 恢复动作本身也留一份快照，误恢复还能退回来。
/// </summary>
internal sealed class FileHistoryWindow : Window
{
    private readonly FileHistoryStore _store;
    private readonly string _filePath;
    private readonly Func<string> _currentText;
    private readonly Func<string, Task> _restore;
    private readonly ListBox _list = new();
    private readonly TextBox _diff = new();
    private readonly TextBlock _hint = new();
    private readonly Button _restoreButton = new() { Content = "恢复此版本", FontSize = 12 };
    private IReadOnlyList<FileVersionInfo> _versions = Array.Empty<FileVersionInfo>();

    public FileHistoryWindow(
        FileHistoryStore store,
        string filePath,
        Func<string> currentText,
        Func<string, Task> restore)
    {
        _store = store;
        _filePath = filePath;
        _currentText = currentText;
        _restore = restore;

        Title = "本地历史 · " + Path.GetFileName(filePath);
        Width = 880;
        Height = 560;
        MinWidth = 620;
        MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _list.SelectionChanged += (_, _) => ShowSelected();

        _diff.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _diff.FontSize = 12;
        _diff.IsReadOnly = true;
        _diff.AcceptsReturn = true;
        _diff.TextWrapping = TextWrapping.NoWrap;
        _diff.Background = Palette.Surface;
        _diff.Foreground = Palette.Text;
        _diff.BorderThickness = new Thickness(1);
        _diff.BorderBrush = Palette.Border;

        _hint.FontSize = 11;
        _hint.Foreground = Palette.Muted;
        _hint.Margin = new Thickness(12, 8, 12, 0);

        var listHost = new DockPanel { Width = 260, LastChildFill = true };
        DockPanel.SetDock(_hint, Dock.Top);
        listHost.Children.Add(_hint);
        listHost.Children.Add(_list);

        var close = new Button { Content = "关闭", FontSize = 12 };
        close.Click += (_, _) => Close();
        _restoreButton.IsEnabled = false;
        _restoreButton.Click += async (_, _) => await RestoreSelectedAsync();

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
        right.Children.Add(_diff);

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(listHost, Dock.Left);
        body.Children.Add(listHost);
        body.Children.Add(right);
        Content = body;

        Opened += (_, _) => Load();
    }

    private void Load()
    {
        _versions = _store.List(_filePath);
        _list.Items.Clear();
        if (_versions.Count == 0)
        {
            _hint.Text = "还没有历史版本，保存一次后才会留下快照";
            _diff.Text = string.Empty;
            return;
        }

        _hint.Text = "共 " + _versions.Count + " 个版本，选中看差异";
        foreach (var version in _versions)
        {
            _list.Items.Add(new ListBoxItem
            {
                Content = new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = version.SavedAt.ToLocalTime().ToString("MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                            FontSize = 12,
                            Foreground = Palette.TextStrong,
                        },
                        new TextBlock
                        {
                            Text = version.LineCount + " 行 · +" + version.Added + " −" + version.Removed,
                            FontSize = 11,
                            Foreground = Palette.Faint,
                        },
                    },
                },
            });
        }

        _list.SelectedIndex = 0;
    }

    private void ShowSelected()
    {
        var index = _list.SelectedIndex;
        if (index < 0 || index >= _versions.Count)
        {
            _restoreButton.IsEnabled = false;
            return;
        }

        var version = _versions[index];
        var content = _store.Read(_filePath, version.Id) ?? string.Empty;
        _diff.Text = LineDiff.ToText(LineDiff.Compare(content, _currentText()));
        _restoreButton.Content = "恢复到 " + version.SavedAt.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        _restoreButton.IsEnabled = true;
    }

    private async Task RestoreSelectedAsync()
    {
        var index = _list.SelectedIndex;
        if (index < 0 || index >= _versions.Count)
        {
            return;
        }

        var content = _store.Read(_filePath, _versions[index].Id);
        if (content is null)
        {
            _hint.Text = "这个版本的内容读不到了";
            return;
        }

        await _restore(content);
        Close();
    }

    /// <summary>自检：选中第 index 个版本，读出 diff 与恢复按钮文案。</summary>
    internal void SelectForTest(int index)
    {
        _list.SelectedIndex = index;
        Console.WriteLine("HISTORY_ITEMS=" + _versions.Count + " RESTORE=" + _restoreButton.Content + " DIFF_LINES=" + (_diff.Text ?? string.Empty).Split('\n').Length);
    }
}
