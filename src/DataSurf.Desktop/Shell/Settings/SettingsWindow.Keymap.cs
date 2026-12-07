using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private readonly Dictionary<string, TextBox> _shortcutBoxes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Border> _conflictBadges = new(StringComparer.OrdinalIgnoreCase);
    private StackPanel _keymapRows = null!;
    private TextBlock _keymapConflictText = null!;

    private Control BuildKeymapPage()
    {
        var scheme = Choice(
            new[] { Ui.T("Scheme Default"), Ui.T("Scheme Idea"), Ui.T("Scheme VS Code") },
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
            Content = Ui.T("Reset Keymap"),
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
            Card(Ui.T("Mapping Scheme Card"),
                RegisterRow(KeymapPageKey, Ui.T("Mapping Scheme"), scheme, "keymap",
                    new[] { "keymap", "scheme" })),
            Card(Ui.T("Shortcuts Card"), _keymapConflictText, _keymapRows),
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
                Text = Ui.T("Conflict Badge"),
                FontSize = 10,
                Foreground = Palette.Error,
            },
        };
        _conflictBadges[action.Id] = badge;

        var title = new TextBlock
        {
            Text = Ui.T(action.Title),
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

        var entry = new SettingEntry(KeymapPageKey, Ui.T(action.Title), new[] { action.Id, "shortcut", "keybinding" }, grid, box);
        _host.AddEntry(entry);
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
            ? Ui.T("No Keymap Conflicts")
            : Ui.T("Conflict Prefix") + " " + string.Join("; ", conflicts.Select(ConflictText));
        _keymapConflictText.Foreground = conflicts.Count == 0 ? Palette.Muted : Palette.Error;
    }

    private static string ConflictText(KeymapConflict conflict)
    {
        var text = conflict.Shortcut + " " + Ui.T("Conflict Occupied", conflict.ActionIds.Count);
        return string.IsNullOrEmpty(conflict.Suggestion)
            ? text
            : text + " " + Ui.T("Conflict Suggestion", conflict.Suggestion);
    }

    private static int KeymapIndex(string keymap) => keymap.ToLowerInvariant() switch
    {
        "idea" => 1,
        "vscode" => 2,
        _ => 0,
    };
}
