using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Windows;

/// <summary>帮助窗里的一条只读快捷键：动作名、解析后的快捷键与分组（均为当前语言文案）。</summary>
internal sealed record KeymapHelpEntry(string Action, string Shortcut, string Group);

/// <summary>
/// 「帮助 → 键盘快捷键」只读窗：按分组列出 <see cref="KeymapCatalog"/> 全部动作，
/// 快捷键跟随当前键位方案与用户覆盖解析；顶部搜索框按动作 / 快捷键 / 分组过滤。
/// 快捷键列只读，不在此窗编辑（编辑走设置页键位表）。
/// </summary>
internal sealed class KeymapHelpWindow : Window
{
    private readonly string _scheme;
    private readonly IReadOnlyDictionary<string, string> _overrides;
    private readonly TextBox _search = new();
    private readonly StackPanel _body = new() { Spacing = 10 };
    private readonly TextBlock _empty = new()
    {
        FontSize = 12,
        Foreground = Palette.Muted,
        IsVisible = false,
    };

    private readonly List<TextBlock> _actionLabels = new();

    /// <summary>目录解析出的全部条目（未过滤），供对齐测试与自检计数。</summary>
    public IReadOnlyList<KeymapHelpEntry> EntriesForTest { get; }

    /// <summary>当前过滤后可见的条目数。</summary>
    public int VisibleCountForTest => _body.Children.Count;

    /// <summary>参与文案截断测量的动作标签数。</summary>
    public int CheckedTextCount => _actionLabels.Count;

    /// <summary>布局后被列宽截断（省略号）的动作标签数。</summary>
    public int MeasureClippedCount() =>
        _actionLabels.Count(label => label.DesiredSize.Width > label.Bounds.Width + 0.5);

    /// <summary>存在条目的分组数。</summary>
    public int GroupCountForTest { get; }

    public KeymapHelpWindow(string scheme, IReadOnlyDictionary<string, string> overrides)
    {
        _scheme = KeymapCatalog.NormalizeScheme(scheme);
        _overrides = overrides;
        EntriesForTest = BuildEntries();
        GroupCountForTest = EntriesForTest.Select(entry => entry.Group).Distinct().Count();

        Title = Ui.T("Keymap Help Title");
        Width = 640;
        Height = 520;
        MinWidth = 480;
        MinHeight = 360;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _search.PlaceholderText = Ui.T("Keymap Help Search Placeholder");
        _search.TextChanged += (_, _) => Rebuild();

        var header = BuildHeaderRow();
        var scroll = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 12,
                Children = { _body, _empty },
            },
        };

        var root = new Avalonia.Controls.Grid
        {
            Margin = new Thickness(16),
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
        };
        _search.Margin = new Thickness(0, 0, 0, 10);
        header.Margin = new Thickness(0, 0, 0, 8);
        Avalonia.Controls.Grid.SetRow(_search, 0);
        Avalonia.Controls.Grid.SetRow(header, 1);
        Avalonia.Controls.Grid.SetRow(scroll, 2);
        root.Children.Add(_search);
        root.Children.Add(header);
        root.Children.Add(scroll);
        Content = root;

        Rebuild();
    }

    private IReadOnlyList<KeymapHelpEntry> BuildEntries()
    {
        var entries = new List<KeymapHelpEntry>();
        foreach (var action in KeymapCatalog.Actions)
        {
            entries.Add(new KeymapHelpEntry(
                Ui.T(action.Title),
                KeymapCatalog.Resolve(_scheme, action.Id, _overrides),
                Ui.T(action.Group)));
        }

        return entries;
    }

    private static Avalonia.Controls.Grid BuildHeaderRow()
    {
        var row = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,160,120"),
            Margin = new Thickness(4, 0, 4, 0),
        };
        AddHeader(row, Ui.T("Keymap Column Action"), 0);
        AddHeader(row, Ui.T("Keymap Column Shortcut"), 1);
        AddHeader(row, Ui.T("Keymap Column Group"), 2);
        return row;
    }

    private static void AddHeader(Avalonia.Controls.Grid row, string text, int column)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Avalonia.Controls.Grid.SetColumn(label, column);
        row.Children.Add(label);
    }

    private void Rebuild()
    {
        _body.Children.Clear();
        var filter = (_search.Text ?? string.Empty).Trim();
        var matched = EntriesForTest
            .Where(entry => Matches(entry, filter))
            .ToArray();

        _empty.IsVisible = matched.Length == 0;
        _empty.Text = Ui.T("Keymap Help Empty");

        foreach (var group in OrderedGroups(matched.Select(entry => entry.Group)))
        {
            var groupEntries = matched.Where(entry => entry.Group == group).ToArray();
            _body.Children.Add(BuildGroup(group, groupEntries));
        }
    }

    private static bool Matches(KeymapHelpEntry entry, string filter)
    {
        if (filter.Length == 0)
        {
            return true;
        }

        return entry.Action.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.Shortcut.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.Group.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerable<string> OrderedGroups(IEnumerable<string> present)
    {
        var presentSet = present.ToHashSet(StringComparer.Ordinal);
        foreach (var group in KeymapCatalog.GroupOrder)
        {
            var label = Ui.T(group);
            if (presentSet.Contains(label))
            {
                yield return label;
            }
        }

        foreach (var group in presentSet)
        {
            if (!KeymapCatalog.GroupOrder.Select(Ui.T).Contains(group, StringComparer.Ordinal))
            {
                yield return group;
            }
        }
    }

    private Control BuildGroup(string groupLabel, IReadOnlyList<KeymapHelpEntry> entries)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = groupLabel,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            Margin = new Thickness(0, 2, 0, 2),
        });

        foreach (var entry in entries)
        {
            panel.Children.Add(BuildRow(entry));
        }

        return panel;
    }

    private Control BuildRow(KeymapHelpEntry entry)
    {
        var row = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,160,120"),
            Margin = new Thickness(4, 2, 4, 2),
        };

        var action = new TextBlock
        {
            Text = entry.Action,
            FontSize = 12,
            Foreground = Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _actionLabels.Add(action);
        var shortcut = new TextBlock
        {
            Text = entry.Shortcut,
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var group = new TextBlock
        {
            Text = entry.Group,
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        };

        Avalonia.Controls.Grid.SetColumn(action, 0);
        Avalonia.Controls.Grid.SetColumn(shortcut, 1);
        Avalonia.Controls.Grid.SetColumn(group, 2);
        row.Children.Add(action);
        row.Children.Add(shortcut);
        row.Children.Add(group);
        return row;
    }
}
