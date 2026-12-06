using System.Text;

namespace DataSurf.Desktop.Shell;

/// <summary>键位动作目录条目：动作 id、显示名、分组资源键与三套方案的默认快捷键。</summary>
internal sealed record KeymapAction(string Id, string Title, string Group, string[] SchemeDefaults);

/// <summary>
/// 键位目录与冲突检测纯逻辑：不依赖界面控件，方案默认、用户覆盖解析与重复快捷键判定都收在这里。
/// </summary>
internal static class KeymapCatalog
{
    public const string SchemeDefault = "default";
    public const string SchemeIdea = "idea";
    public const string SchemeVscode = "vscode";

    /// <summary>全部可编辑动作；顺序即快捷键表的展示顺序。Title / Group 为资源键，渲染时经 <c>Ui.T</c> 取串。</summary>
    public static IReadOnlyList<KeymapAction> Actions { get; } =
    [
        new("execute.statement", "Execute Statement at Caret", "Keymap Group Execution", ["F5", "Ctrl+Enter", "Ctrl+Shift+Enter"]),
        new("execute.script", "Execute Whole Script", "Keymap Group Execution", ["Ctrl+Shift+Enter", "Ctrl+Shift+Enter", "F5"]),
        new("format.sql", "Format SQL", "Keymap Group Editor", ["Ctrl+Alt+L", "Ctrl+Alt+L", "Ctrl+Alt+L"]),
        new("search.everywhere", "Search Objects and Commands", "Keymap Group Tool Windows", ["Ctrl+K", "Ctrl+K", "Ctrl+K"]),
        new("completion", "Open Completion", "Keymap Group Editor", ["Ctrl+Space", "Ctrl+Space", "Ctrl+Space"]),
        new("history.local", "Local History…", "Keymap Group Navigation", ["Ctrl+Shift+H", "Ctrl+Shift+H", "Ctrl+Shift+H"]),
        new("goto.row", "Go to Result Row", "Keymap Group Navigation", ["Ctrl+G", "Ctrl+G", "Ctrl+G"]),
        new("file.open", "Open SQL File…", "Keymap Group File", ["Ctrl+O", "Ctrl+O", "Ctrl+O"]),
        new("file.save", "Save", "Keymap Group File", ["Ctrl+S", "Ctrl+S", "Ctrl+S"]),
        new("editor.duplicate", "Duplicate Selection or Line", "Keymap Group Editor", ["Ctrl+D", "Ctrl+D", "Ctrl+D"]),
        new("editor.copy.line", "Copy Current Line", "Keymap Group Editor", ["Ctrl+C", "Ctrl+C", "Ctrl+C"]),
        new("editor.delete.line", "Delete Current Line", "Keymap Group Editor", ["Ctrl+Shift+K", "Ctrl+Shift+K", "Ctrl+Shift+K"]),
        new("editor.move.up", "Move Line Up", "Keymap Group Editor", ["Alt+Up", "Alt+Up", "Alt+Up"]),
        new("editor.move.down", "Move Line Down", "Keymap Group Editor", ["Alt+Down", "Alt+Down", "Alt+Down"]),
        new("comment.line", "Toggle Line Comment", "Keymap Group Editor", ["Ctrl+/", "Ctrl+/", "Ctrl+/"]),
        new("comment.block", "Toggle Block Comment", "Keymap Group Editor", ["Ctrl+Shift+/", "Ctrl+Shift+/", "Ctrl+Shift+/"]),
        new("editor.toggle.case", "Toggle Case", "Keymap Group Editor", ["Ctrl+Shift+U", "Ctrl+Shift+U", "Ctrl+Shift+U"]),
        new("editor.join.lines", "Join Lines", "Keymap Group Editor", ["Ctrl+Shift+J", "Ctrl+Shift+J", "Ctrl+Shift+J"]),
        new("format.selection", "Format Current Statement", "Keymap Group Editor", ["Ctrl+Alt+Shift+L", "Ctrl+Alt+Shift+L", "Ctrl+Alt+Shift+L"]),
        new("editor.reopen.tab", "Reopen Closed Console", "Keymap Group File", ["Ctrl+Shift+T", "Ctrl+Shift+T", "Ctrl+Shift+T"]),
        new("switch.tab", "Next Tab", "Keymap Group Navigation", ["Ctrl+Tab", "Ctrl+Tab", "Ctrl+Tab"]),
        new("goto.editor.line", "Go to Line…", "Keymap Group Navigation", ["Ctrl+L", "Ctrl+L", "Ctrl+L"]),
    ];

    /// <summary>分组展示顺序；未出现在此列表的分组按目录顺序追加。</summary>
    public static readonly IReadOnlyList<string> GroupOrder =
    [
        "Keymap Group File",
        "Keymap Group Editor",
        "Keymap Group Navigation",
        "Keymap Group Execution",
        "Keymap Group Grid",
        "Keymap Group Tool Windows",
        "Keymap Group Debug",
    ];

    /// <summary>方案名归一化：认不出回落到 default。</summary>
    public static string NormalizeScheme(string? scheme) => scheme?.ToLowerInvariant() switch
    {
        SchemeIdea => SchemeIdea,
        SchemeVscode => SchemeVscode,
        _ => SchemeDefault,
    };

    /// <summary>解析动作最终快捷键：用户覆盖优先，否则取当前方案默认。</summary>
    public static string Resolve(
        string scheme,
        string actionId,
        IReadOnlyDictionary<string, string> overrides)
    {
        if (overrides.TryGetValue(actionId, out var custom) && !string.IsNullOrWhiteSpace(custom))
        {
            return Normalize(custom);
        }

        var action = Actions.FirstOrDefault(item => item.Id == actionId);
        return action is null ? string.Empty : Normalize(DefaultShortcut(scheme, action));
    }

    /// <summary>取方案默认快捷键；方案下标越界回落到第一套。</summary>
    public static string DefaultShortcut(string scheme, KeymapAction action)
    {
        var index = NormalizeScheme(scheme) switch
        {
            SchemeIdea => 1,
            SchemeVscode => 2,
            _ => 0,
        };
        return action.SchemeDefaults[Math.Clamp(index, 0, action.SchemeDefaults.Length - 1)];
    }

    /// <summary>快捷键文本归一化：去空格、分段标题化，便于比较与展示。</summary>
    public static string Normalize(string shortcut)
    {
        if (string.IsNullOrWhiteSpace(shortcut))
        {
            return string.Empty;
        }

        var parts = shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var builder = new StringBuilder();
        foreach (var part in parts)
        {
            if (builder.Length > 0)
            {
                builder.Append('+');
            }

            builder.Append(part.Length <= 2 ? part.ToUpperInvariant() : char.ToUpperInvariant(part[0]) + part[1..]);
        }

        return builder.ToString();
    }

    /// <summary>
    /// 冲突检测：非空快捷键被两个及以上动作占用即为冲突；返回每组重复快捷键与动作 id。
    /// </summary>
    public static IReadOnlyList<KeymapConflict> FindConflicts(IEnumerable<(string Id, string Shortcut)> entries)
    {
        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, shortcut) in entries)
        {
            var normalized = Normalize(shortcut);
            if (normalized.Length == 0)
            {
                continue;
            }

            if (!groups.TryGetValue(normalized, out var list))
            {
                list = new List<string>();
                groups[normalized] = list;
            }

            list.Add(id);
        }

        return groups
            .Where(pair => pair.Value.Count > 1)
            .Select(pair => new KeymapConflict(pair.Key, pair.Value))
            .ToArray();
    }
}

/// <summary>一组冲突：同一快捷键被多个动作占用。</summary>
internal sealed record KeymapConflict(string Shortcut, IReadOnlyList<string> ActionIds);
