using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.History;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.History;
/// <summary>
/// 右侧执行历史：按时间倒序列出最近的执行，可按语句或连接过滤；双击把语句放回编辑器，
/// 小按钮重跑并在新页签出结果；头部按钮带确认后清空整段历史。
/// </summary>
internal sealed class HistoryPanel : Border
{
    private readonly QueryHistoryStore _store;
    private readonly Action<HistoryEntry> _open;
    private readonly Action<HistoryEntry> _rerun;
    private readonly TextBox _filter = new() { PlaceholderText = Ui.T("Filter Statement or Connection") };
    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly TextBlock _summary = new();
    private readonly TextBlock _title = new();

    public HistoryPanel(QueryHistoryStore store, Action<HistoryEntry> open, Action<HistoryEntry> rerun)
    {
        _store = store;
        _open = open;
        _rerun = rerun;

        Width = 320;
        IsVisible = false;
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1, 0, 0, 0);

        _title.Text = Ui.T("Execution History");
        _title.FontSize = 13;
        _title.FontWeight = FontWeight.SemiBold;
        _title.Foreground = Palette.TextStrong;
        _title.VerticalAlignment = VerticalAlignment.Center;

        var clear = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("trash", Tokens.IconSize, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        clear.Click += async (_, _) => await ClearAllAsync();
        ToolTip.SetTip(clear, Ui.T("History Clear Tooltip"));

        var close = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("close", Tokens.IconSize, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        close.Click += (_, _) => HidePanel();

        var header = new DockPanel
        {
            Margin = new Thickness(12, 0, 6, 0),
            LastChildFill = false,
        };
        header.Children.Add(_title);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children = { clear, close },
        };
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);

        _filter.Margin = new Thickness(12, 0, 12, 6);
        _filter.TextChanged += (_, _) => Refresh();

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Faint;
        _summary.Margin = new Thickness(12, 0, 12, 6);
        _summary.TextTrimming = TextTrimming.CharacterEllipsis;

        var scroll = new ScrollViewer
        {
            Content = _list,
            Padding = new Thickness(6, 0, 6, 8),
        };

        var body = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        DockPanel.SetDock(_filter, Dock.Top);
        body.Children.Add(_filter);
        DockPanel.SetDock(_summary, Dock.Bottom);
        body.Children.Add(_summary);
        body.Children.Add(scroll);

        Child = body;
    }

    /// <summary>用户关掉面板时触发，供外壳同步菜单勾选。</summary>
    public event Action? Closed;

    /// <summary>面板当前是否可见。</summary>
    public bool IsOpen => IsVisible;

    /// <summary>当前历史条数（自检回读）。</summary>
    internal int Count => _store.Count;

    /// <summary>切语言后重设面板标题。</summary>
    internal void RefreshLanguage() => _title.Text = Ui.T("Execution History");

    /// <summary>自检回读：面板标题当前文案。</summary>
    internal string TitleForTest => _title.Text ?? string.Empty;

    /// <summary>打开历史页、刷新列表并把焦点交给过滤框。</summary>
    public void ShowPanel()
    {
        IsVisible = true;
        Refresh();
        _filter.Focus();
    }

    /// <summary>关闭历史页并触发 <see cref="Closed"/>。</summary>
    public void HidePanel()
    {
        IsVisible = false;
        Closed?.Invoke();
    }

    /// <summary>按过滤条件重刷执行历史列表。</summary>
    public void Refresh()
    {
        _list.Children.Clear();
        var entries = _store.Query(text: _filter.Text);
        _summary.Text = Ui.T("History Summary", entries.Count, _store.Limit) + (_store.Enabled ? string.Empty : Ui.T("History Recording Paused"));

        if (entries.Count == 0)
        {
            _list.Children.Add(new TextBlock
            {
                Text = Ui.T("No Execution Records"),
                FontSize = 12,
                Foreground = Palette.Faint,
                Margin = new Thickness(6, 8, 0, 0),
            });
            return;
        }

        foreach (var entry in entries)
        {
            _list.Children.Add(Row(entry));
        }
    }

    private async Task ClearAllAsync()
    {
        var count = _store.Count;
        if (count == 0)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var ok = await ConfirmWindow.ShowAsync(
            owner,
            "Execution History",
            Ui.T("History Clear Headline", count),
            Ui.T("History Clear Detail"),
            Ui.T("History Clear Confirm"));
        if (!ok)
        {
            return;
        }

        _store.Clear();
        Refresh();
    }

    private Control Row(HistoryEntry entry)
    {
        var dot = new Avalonia.Controls.Shapes.Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = entry.Succeeded ? Palette.Success : Palette.Error,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var sql = new TextBlock
        {
            Text = entry.Sql.ReplaceLineEndings(" "),
            FontSize = 12,
            Foreground = Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        };

        var meta = new TextBlock
        {
            Text = entry.At.ToString("HH:mm:ss")
                   + " · " + entry.DurationMs + " ms · "
                   + (entry.Succeeded ? Ui.T("Rows Count", entry.Rows) : Ui.T("Failed Prefix", entry.Error ?? string.Empty)),
            FontSize = 11,
            Foreground = Palette.Faint,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        };

        var text = new StackPanel { Children = { sql, meta }, Margin = new Thickness(6, 0, 0, 0) };

        var rerun = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("play", 13, Palette.Accent),
            VerticalAlignment = VerticalAlignment.Center,
        };
        rerun.Click += (_, _) => _rerun(entry);
        ToolTip.SetTip(rerun, Ui.T("History Rerun Tooltip"));

        var content = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(dot, Dock.Left);
        content.Children.Add(dot);
        DockPanel.SetDock(rerun, Dock.Right);
        content.Children.Add(rerun);
        content.Children.Add(text);

        var row = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };

        ToolTip.SetTip(row, Ui.T("Double-Click to Restore"));
        row.DoubleTapped += (_, e) =>
        {
            _open(entry);
            e.Handled = true;
        };

        return row;
    }
}
