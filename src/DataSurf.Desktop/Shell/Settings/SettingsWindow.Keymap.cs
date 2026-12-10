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

        RefreshKeymapConflicts();
        return Page(
            Card(Ui.T("Mapping Scheme Card"),
                RegisterRow(KeymapPageKey, Ui.T("Mapping Scheme"), scheme, "keymap",
                    new[] { "keymap", "scheme" })),
            Card(Ui.T("Shortcuts Card"), _keymapConflictText, _keymapRows));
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
        box.TextChanged += (_, _) => SyncShortcutOverride(action.Id, box);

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

    /// <summary>把快捷键文本归一化后写入草稿；空串移除覆盖，随后重算冲突并标记未保存。</summary>
    private void SyncShortcutOverride(string actionId, TextBox box)
    {
        var normalized = KeymapCatalog.Normalize(box.Text ?? string.Empty);
        if (normalized.Length == 0)
        {
            _draft.ShortcutOverrides.Remove(actionId);
        }
        else
        {
            _draft.ShortcutOverrides[actionId] = normalized;
        }

        RefreshKeymapConflicts();
        MarkDirty();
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

    /// <summary>自检钩子：按动作 id 写入快捷键并同步进草稿；产品代码不得调用。</summary>
    internal void SetShortcutForTest(string actionId, string shortcut)
    {
        if (_shortcutBoxes.TryGetValue(actionId, out var box))
        {
            box.Text = shortcut;
            SyncShortcutOverride(actionId, box);
        }
    }

    /// <summary>自检钩子：回读动作当前快捷键文本；产品代码不得调用。</summary>
    internal string? ShortcutForTest(string actionId) =>
        _shortcutBoxes.TryGetValue(actionId, out var box) ? box.Text : null;

    /// <summary>自检钩子：当前草稿下检出的全部冲突组合；产品代码不得调用。</summary>
    internal IReadOnlyList<KeymapConflict> ConflictsForTest =>
        KeymapCatalog.FindConflicts(KeymapCatalog.Actions
            .Select(action => (action.Id, KeymapCatalog.Resolve(_draft.Keymap, action.Id, _draft.ShortcutOverrides))));

    /// <summary>自检钩子：动作是否处于冲突徽标可见状态；产品代码不得调用。</summary>
    internal bool IsConflictBadgeVisibleForTest(string actionId) =>
        _conflictBadges.TryGetValue(actionId, out var badge) && badge.IsVisible;
}
