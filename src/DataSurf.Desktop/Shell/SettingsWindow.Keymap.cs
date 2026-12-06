using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private readonly Dictionary<string, TextBox> _shortcutBoxes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Border> _conflictBadges = new(StringComparer.OrdinalIgnoreCase);
    private StackPanel _keymapRows = null!;
    private TextBlock _keymapConflictText = null!;

    private Control BuildKeymapPage()
    {
        var scheme = Choice(
            new[] { "默认（F5 执行）", "IDEA（Ctrl+Enter 执行）", "VS Code（Ctrl+Shift+Enter 执行）" },
            KeymapIndex(_draft.Keymap));
        scheme.SelectionChanged += (_, _) =>
        {
            _draft.Keymap = scheme.SelectedIndex switch
            {
                1 => "idea",
                2 => "vscode",
                _ => "default",
            };
            RefreshKeymapConflicts();
            MarkDirty();
        };

        _keymapConflictText = new TextBlock
        {
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };

        _keymapRows = new StackPanel { Spacing = 8 };
        foreach (var action in KeymapCatalog.Actions)
        {
            _keymapRows.Children.Add(BuildKeymapRow(action));
        }

        var reset = new Button
        {
            Content = "恢复默认键位",
            MinWidth = 120,
            Height = 32,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        reset.Click += (_, _) =>
        {
            _draft.ShortcutOverrides.Clear();
            RebuildKeymapRows();
            MarkDirty();
        };

        RefreshKeymapConflicts();
        return Page(
            Card("映射方案",
                RegisterRow(KeymapPageKey, "映射方案", scheme, "keymap",
                    new[] { "键位", "映射", "keymap", "方案" })),
            Card("快捷键", _keymapConflictText, _keymapRows),
            reset);
    }

    private Control BuildKeymapRow(KeymapAction action)
    {
        var shortcut = KeymapCatalog.Resolve(_draft.Keymap, action.Id, _draft.ShortcutOverrides);
        var box = new TextBox
        {
            Text = shortcut,
            Width = 220,
            MinHeight = 32,
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 12,
        };
        _shortcutBoxes[action.Id] = box;
        box.TextChanged += (_, _) =>
        {
            var normalized = KeymapCatalog.Normalize(box.Text);
            if (normalized.Length == 0)
            {
                _draft.ShortcutOverrides.Remove(action.Id);
            }
            else
            {
                _draft.ShortcutOverrides[action.Id] = normalized;
            }

            RefreshKeymapConflicts();
            MarkDirty();
        };

        var badge = new Border
        {
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(4),
            Background = Palette.AccentSoft,
            IsVisible = false,
            Child = new TextBlock
            {
                Text = "冲突",
                FontSize = 10,
                Foreground = Palette.Error,
            },
        };
        _conflictBadges[action.Id] = badge;

        var title = new TextBlock
        {
            Text = action.Title,
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("200,*,Auto"),
            VerticalAlignment = VerticalAlignment.Center,
            Children = { title, box, badge },
        };
        Avalonia.Controls.Grid.SetColumn(box, 1);
        Avalonia.Controls.Grid.SetColumn(badge, 2);

        var entry = new SettingEntry(KeymapPageKey, action.Title, new[] { action.Id, "快捷键", "shortcut" }, grid, box);
        _entries.Add(entry);
        return grid;
    }

    private void RebuildKeymapRows()
    {
        _shortcutBoxes.Clear();
        _conflictBadges.Clear();
        _keymapRows.Children.Clear();
        foreach (var action in KeymapCatalog.Actions)
        {
            _keymapRows.Children.Add(BuildKeymapRow(action));
        }

        RefreshKeymapConflicts();
    }

    private void RefreshKeymapConflicts()
    {
        var entries = KeymapCatalog.Actions
            .Select(action => (action.Id, Shortcut: KeymapCatalog.Resolve(_draft.Keymap, action.Id, _draft.ShortcutOverrides)))
            .ToArray();
        var conflicts = KeymapCatalog.FindConflicts(entries);
        var conflictIds = conflicts.SelectMany(conflict => conflict.ActionIds).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (actionId, badge) in _conflictBadges)
        {
            badge.IsVisible = conflictIds.Contains(actionId);
        }

        _keymapConflictText.Text = conflicts.Count == 0
            ? "当前键位没有冲突。"
            : "冲突：" + string.Join("；", conflicts.Select(conflict => conflict.Shortcut + " 被多个动作占用"));
        _keymapConflictText.Foreground = conflicts.Count == 0 ? Palette.Muted : Palette.Error;
    }

    private static int KeymapIndex(string keymap) => keymap.ToLowerInvariant() switch
    {
        "idea" => 1,
        "vscode" => 2,
        _ => 0,
    };
}
