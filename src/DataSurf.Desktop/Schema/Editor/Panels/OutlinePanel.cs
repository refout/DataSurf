using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Schema.Editor.Panels;
/// <summary>
/// 右侧大纲：把编辑器里的语句按顺序列出来，点一条把光标和选区落过去。
/// 只做切分后的条目，不解析语法树。
/// </summary>
internal sealed class OutlinePanel : Border
{
    private readonly ListBox _list = new() { Background = Brushes.Transparent };
    private readonly TextBlock _empty = new()
    {
        Text = Ui.T("Outline Empty"),
        FontSize = 12,
        Foreground = Palette.Muted,
        Margin = new Thickness(12, 8),
    };
    private readonly TextBlock _title = new();

    private readonly Action<int, int> _jump;
    private IReadOnlyList<OutlineRow> _rows = Array.Empty<OutlineRow>();

    /// <summary>大纲里的一行：语句本身或它挂出的 CTE。</summary>
    private sealed record OutlineRow(string Kind, string Label, int Start, int Length, bool Child);

    public OutlinePanel(Action<int, int> jump)
    {
        _jump = jump;
        IsVisible = false;
        Width = 280;
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1, 0, 0, 0);

        _title.Text = Ui.T("Outline");
        _title.FontSize = 12;
        _title.FontWeight = FontWeight.SemiBold;
        _title.Foreground = Palette.TextStrong;
        _title.VerticalAlignment = VerticalAlignment.Center;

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

        _list.SelectionChanged += (_, _) =>
        {
            var index = _list.SelectedIndex;
            if (index >= 0 && index < _rows.Count)
            {
                _jump(_rows[index].Start, _rows[index].Length);
            }
        };

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        DockPanel.SetDock(_empty, Dock.Top);
        body.Children.Add(_empty);
        body.Children.Add(_list);

        Child = body;
    }

    public event Action? Closed;

    public bool IsOpen => IsVisible;

    /// <summary>打开大纲面板。</summary>
    public void ShowPanel() => IsVisible = true;

    /// <summary>关闭大纲面板并触发 <see cref="Closed"/>。</summary>
    public void HidePanel()
    {
        IsVisible = false;
        Closed?.Invoke();
    }

    /// <summary>按最新文本重建条目；面板关着就不做。</summary>
    public void Update(string sql)
    {
        if (!IsVisible)
        {
            return;
        }

        var items = SqlOutline.Build(sql);
        var rows = new List<OutlineRow>();
        foreach (var item in items)
        {
            rows.Add(new OutlineRow(item.Kind, item.Preview, item.Start, item.Length, false));
            if (item.Ctes is not { Count: > 0 } ctes)
            {
                continue;
            }

            foreach (var cte in ctes)
            {
                rows.Add(new OutlineRow("CTE", cte.Name, cte.Start, cte.Length, true));
            }
        }

        _rows = rows;
        _empty.IsVisible = rows.Count == 0;
        _list.ItemsSource = rows.Select(BuildRow).ToArray();
    }

    private static Control BuildRow(OutlineRow row)
    {
        var kind = new TextBlock
        {
            Text = row.Kind,
            FontSize = 10,
            Foreground = Palette.Faint,
            Width = 62,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var preview = new TextBlock
        {
            Text = row.Label,
            FontSize = 12,
            Foreground = row.Child ? Palette.Muted : Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var panel = new DockPanel { LastChildFill = true, Margin = new Thickness(row.Child ? 20 : 4, 2) };
        DockPanel.SetDock(kind, Dock.Left);
        panel.Children.Add(kind);
        panel.Children.Add(preview);
        return panel;
    }

    public int Count => _rows.Count;

    /// <summary>切语言后重设标题与空态文案。</summary>
    internal void RefreshLanguage()
    {
        _title.Text = Ui.T("Outline");
        _empty.Text = Ui.T("Outline Empty");
    }

    /// <summary>自检回读：面板标题当前文案。</summary>
    internal string TitleForTest => _title.Text ?? string.Empty;
}
