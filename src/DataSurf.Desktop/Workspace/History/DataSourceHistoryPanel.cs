using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.History;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.History;

/// <summary>
/// 数据源 / 文件本地历史面板：复用 <see cref="FileHistoryStore"/> 的真实快照，
/// 列出版本、对比差异，支持还原到当前文档、把缺失 / 已删对象还原到新页，以及清除历史。
/// 没有文件路径或没有快照时如实提示，不编造历史条目。
/// </summary>
internal sealed class DataSourceHistoryPanel : Window
{
    private readonly FileHistoryStore _store;
    private readonly Func<string?> _filePath;
    private readonly Func<string> _currentText;
    private readonly Func<string, Task> _restoreOverCurrent;
    private readonly Func<string, Task> _restoreAsNew;
    private readonly Action<string> _report;

    private readonly ListBox _list = new();
    private readonly TextBox _diff = new();
    private readonly TextBlock _hint = new();
    private readonly TextBlock _summary = new();
    private readonly Button _restoreCurrentButton;
    private readonly Button _restoreNewButton;
    private readonly Button _clearButton;
    private IReadOnlyList<FileVersionInfo> _versions = Array.Empty<FileVersionInfo>();
    private string _lastRestorePath = "none";

    public DataSourceHistoryPanel(
        FileHistoryStore store,
        Func<string?> filePath,
        Func<string> currentText,
        Func<string, Task> restoreOverCurrent,
        Func<string, Task> restoreAsNew,
        Action<string> report)
    {
        _store = store;
        _filePath = filePath;
        _currentText = currentText;
        _restoreOverCurrent = restoreOverCurrent;
        _restoreAsNew = restoreAsNew;
        _report = report;

        Title = Ui.T("Data Source History");
        Width = 880;
        Height = 560;
        MinWidth = 620;
        MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _hint.FontSize = 11;
        _hint.Foreground = Palette.Muted;
        _hint.Margin = new Thickness(12, 8, 12, 0);
        _hint.TextTrimming = TextTrimming.CharacterEllipsis;

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Faint;
        _summary.Margin = new Thickness(12, 4, 12, 6);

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

        _restoreCurrentButton = MakeButton(Ui.T("Restore to Current Document"), () => _ = RestoreSelectedAsync(overCurrent: true));
        _restoreNewButton = MakeButton(Ui.T("Restore Missing Object to New Tab"), () => _ = RestoreSelectedAsync(overCurrent: false));
        _clearButton = MakeButton(Ui.T("Clear File History"), () => ClearHistory());
        _restoreCurrentButton.IsEnabled = false;
        _restoreNewButton.IsEnabled = false;

        var listHost = new DockPanel { Width = 260, LastChildFill = true };
        DockPanel.SetDock(_summary, Dock.Top);
        listHost.Children.Add(_summary);
        listHost.Children.Add(_list);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { _restoreCurrentButton, _restoreNewButton, _clearButton },
        };

        var right = new DockPanel { Margin = new Thickness(12, 8, 12, 12), LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Bottom);
        right.Children.Add(actions);
        right.Children.Add(_diff);

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_hint, Dock.Top);
        body.Children.Add(_hint);
        DockPanel.SetDock(listHost, Dock.Left);
        body.Children.Add(listHost);
        body.Children.Add(right);
        Content = body;

        Loaded += (_, _) => Load();
    }

    /// <summary>当前版本条数，自检回读用。</summary>
    internal int VersionCountForTest => _versions.Count;

    internal string? HintForTest => _hint.Text;

    internal void SelectForTest(int index)
    {
        if (index >= 0 && index < _versions.Count)
        {
            _list.SelectedIndex = index;
        }
    }

    internal Task RestoreCurrentForTestAsync() => RestoreSelectedAsync(overCurrent: true);

    internal Task RestoreNewForTestAsync() => RestoreSelectedAsync(overCurrent: false);

    internal void ClearHistoryForTest() => ClearHistory();

    internal void LoadForTest() => Load();

    /// <summary>当前历史条目指向的源文件是否已不存在（缺失分支）。</summary>
    internal bool IsSourceMissingForTest =>
        !string.IsNullOrWhiteSpace(_filePath()) && !File.Exists(_filePath());

    internal bool RestoreCurrentEnabledForTest => _restoreCurrentButton.IsEnabled;

    internal bool RestoreNewEnabledForTest => _restoreNewButton.IsEnabled;

    /// <summary>上一次还原走的路径：none / current / new。自检回读用。</summary>
    internal string LastRestorePathForTest => _lastRestorePath;

    private void Load()
    {
        var path = _filePath();
        if (string.IsNullOrWhiteSpace(path))
        {
            _hint.Text = Ui.T("Save File Hint");
            _versions = Array.Empty<FileVersionInfo>();
            _list.ItemsSource = null;
            _diff.Text = string.Empty;
            _summary.Text = Ui.T("Zero Versions");
            return;
        }

        _versions = _store.List(path);
        _list.ItemsSource = _versions.Select(static version => new ListBoxItem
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
                        Text = Ui.T("Version Lines", version.LineCount, version.Added, version.Removed),
                        FontSize = 11,
                        Foreground = Palette.Faint,
                    },
                },
            },
        }).ToArray();

        _summary.Text = Ui.T("Versions Summary", _versions.Count);
        _hint.Text = string.IsNullOrWhiteSpace(path) ? string.Empty : path;
        if (_versions.Count > 0)
        {
            _list.SelectedIndex = 0;
        }
        else
        {
            _diff.Text = string.Empty;
            _hint.Text = Ui.T("No History Versions");
        }
    }

    private void ShowSelected()
    {
        var index = _list.SelectedIndex;
        if (index < 0 || index >= _versions.Count)
        {
            _restoreCurrentButton.IsEnabled = false;
            _restoreNewButton.IsEnabled = false;
            return;
        }

        var version = _versions[index];
        var content = _store.Read(_filePath() ?? string.Empty, version.Id) ?? string.Empty;
        _diff.Text = LineDiff.ToText(LineDiff.Compare(content, _currentText()));
        var missing = IsSourceMissingForTest;
        // 源文件已不存在时，覆盖当前文档没有落点，只能走“还原到新页签”路径重建。
        _restoreCurrentButton.IsEnabled = !missing;
        _restoreNewButton.IsEnabled = true;
        if (missing)
        {
            _hint.Text = Ui.T("Source File Missing", _filePath() ?? string.Empty);
        }
    }

    private async Task RestoreSelectedAsync(bool overCurrent)
    {
        var index = _list.SelectedIndex;
        var path = _filePath();
        if (index < 0 || index >= _versions.Count || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var content = _store.Read(path, _versions[index].Id);
        if (content is null)
        {
            _hint.Text = Ui.T("Version Content Unreadable");
            return;
        }

        var missing = !File.Exists(path);
        if (overCurrent && missing)
        {
            // 缺失分支的兜底：源文件已删，即使误点了“还原到当前”，也改走新页签路径，
            // 不把历史内容写进一个没有归属的当前编辑器。
            overCurrent = false;
        }

        if (overCurrent)
        {
            _lastRestorePath = "current";
            await _restoreOverCurrent(content);
            _report(Ui.T("Restored to Current Document"));
        }
        else
        {
            _lastRestorePath = "new";
            await _restoreAsNew(content);
            _report(Ui.T("Restored to New Tab"));
        }

        Load();
    }

    private void ClearHistory()
    {
        var path = _filePath();
        if (string.IsNullOrWhiteSpace(path))
        {
            _report(Ui.T("No File History To Clear"));
            return;
        }

        _store.Clear(path);
        _report(Ui.T("File History Cleared"));
        Load();
    }

    private static Button MakeButton(string content, Action onClick) => new Button
    {
        Content = content,
        FontSize = 12,
        Padding = new Thickness(10, 5),
    }.WithClick(onClick);
}
