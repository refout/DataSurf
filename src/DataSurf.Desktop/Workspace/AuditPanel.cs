using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Audit;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace;
/// <summary>
/// 右侧审计页：只读列出写操作留痕，可按连接或语句过滤，并能导出 CSV。
/// 不提供删除入口——审计只追加。
/// </summary>
internal sealed class AuditPanel : Border
{
    private readonly AuditStore _store;
    private readonly Func<string, Task> _export;
    private readonly TextBox _filter = new() { PlaceholderText = Ui.T("Filter Connection Statement Principal") };
    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly TextBlock _summary = new();
    private readonly TextBlock _title = new();

    public AuditPanel(AuditStore store, Func<string, Task> export)
    {
        _store = store;
        _export = export;

        Width = 360;
        IsVisible = false;
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1, 0, 0, 0);

        _title.Text = Ui.T("Audit");
        _title.FontSize = 13;
        _title.FontWeight = FontWeight.SemiBold;
        _title.Foreground = Palette.TextStrong;
        _title.VerticalAlignment = VerticalAlignment.Center;

        var exportButton = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("download", Tokens.IconSize, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(exportButton, Ui.T("Export CSV"));
        exportButton.Click += (_, _) => _ = _export(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "datasurf-audit-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv"));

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
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        DockPanel.SetDock(exportButton, Dock.Right);
        header.Children.Add(exportButton);

        _filter.Margin = new Thickness(12, 0, 12, 6);
        _filter.TextChanged += (_, _) => Refresh();

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Faint;
        _summary.Margin = new Thickness(12, 0, 12, 6);
        _summary.TextTrimming = TextTrimming.CharacterEllipsis;

        var body = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        DockPanel.SetDock(_filter, Dock.Top);
        body.Children.Add(_filter);
        DockPanel.SetDock(_summary, Dock.Bottom);
        body.Children.Add(_summary);
        body.Children.Add(new ScrollViewer { Content = _list, Padding = new Thickness(6, 0, 6, 8) });

        Child = body;
    }

    /// <summary>用户关掉面板时触发，供外壳同步菜单勾选。</summary>
    public event Action? Closed;

    /// <summary>面板当前是否可见。</summary>
    public bool IsOpen => IsVisible;

    /// <summary>当前列表里的条数，自检用。</summary>
    public int RowCount => _list.Children.Count;

    /// <summary>切语言后重设面板标题。</summary>
    internal void RefreshLanguage() => _title.Text = Ui.T("Audit");

    /// <summary>自检回读：面板标题当前文案。</summary>
    internal string TitleForTest => _title.Text ?? string.Empty;

    /// <summary>打开审计页并按当前过滤条件刷新列表。</summary>
    public void ShowPanel()
    {
        IsVisible = true;
        Refresh();
    }

    /// <summary>关闭审计页并触发 <see cref="Closed"/>。</summary>
    public void HidePanel()
    {
        IsVisible = false;
        Closed?.Invoke();
    }

    /// <summary>按过滤条件重刷写操作留痕列表。</summary>
    public void Refresh()
    {
        _list.Children.Clear();
        var token = (_filter.Text ?? string.Empty).Trim();
        var entries = _store.Read()
            .Where(entry => token.Length == 0
                            || entry.Connection.Contains(token, StringComparison.OrdinalIgnoreCase)
                            || entry.Statement.Contains(token, StringComparison.OrdinalIgnoreCase)
                            || entry.Principal.Contains(token, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        _summary.Text = Ui.T("Audit Summary", entries.Length);
        if (entries.Length == 0)
        {
            _list.Children.Add(new TextBlock
            {
                Text = Ui.T("No Audit Records"),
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

    private static Control Row(AuditEntry entry)
    {
        var dot = new Avalonia.Controls.Shapes.Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = entry.Status switch
            {
                "ok" => Palette.Success,
                "pending" => Palette.Faint,
                _ => Palette.Error,
            },
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var statement = new TextBlock
        {
            Text = entry.Statement.ReplaceLineEndings(" "),
            FontSize = 12,
            Foreground = Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        };

        var meta = new TextBlock
        {
            Text = entry.At.ToString("MM-dd HH:mm:ss")
                   + " · " + entry.Connection
                   + " · " + entry.Status
                   + (entry.ViaAgent ? Ui.T("Via Agent Suffix") : string.Empty)
                   + Ui.T("Affected Suffix", entry.Affected)
                   + " · " + entry.ElapsedMs.ToString("F1") + " ms",
            FontSize = 11,
            Foreground = Palette.Faint,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        };

        var text = new StackPanel { Children = { statement, meta }, Margin = new Thickness(6, 2, 0, 2) };
        var content = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(dot, Dock.Left);
        content.Children.Add(dot);
        content.Children.Add(text);

        ToolTip.SetTip(content, entry.Statement);
        return content;
    }
}
