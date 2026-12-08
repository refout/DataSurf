using System.Text;

namespace DataSurf.Desktop.Shell.Settings.Models;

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
        new("grid.bool.toggle", "Grid Boolean Toggle", "Keymap Group Grid", ["Space", "Space", "Space"]),
        new("grid.bool.true", "Grid Boolean Set True", "Keymap Group Grid", ["T", "T", "T"]),
        new("grid.bool.false", "Grid Boolean Set False", "Keymap Group Grid", ["F", "F", "F"]),
        new("grid.bool.null", "Grid Boolean Set Null", "Keymap Group Grid", ["N", "N", "N"]),
        new("grid.bool.default", "Grid Boolean Set Default", "Keymap Group Grid", ["D", "D", "D"]),
        new("grid.bool.generated", "Grid Boolean Generated", "Keymap Group Grid", ["G", "G", "G"]),
        new("grid.bool.computed", "Grid Boolean Computed", "Keymap Group Grid", ["C", "C", "C"]),
        new("grid.manage.columns", "Grid Manage Columns", "Keymap Group Grid", ["Ctrl+F12", "Ctrl+F12", "Ctrl+F12"]),
        new("grid.select.column", "Keymap Grid Select Column", "Keymap Group Grid", ["Ctrl+W", "Ctrl+W", "Ctrl+W"]),
        new("grid.order.ascending", "Keymap Grid Order Ascending", "Keymap Group Grid", ["Alt+Shift+Up", "Alt+Shift+Up", "Alt+Shift+Up"]),
        new("grid.order.descending", "Keymap Grid Order Descending", "Keymap Group Grid", ["Alt+Shift+Down", "Alt+Shift+Down", "Alt+Shift+Down"]),
        new("action.Console.TableResult.ColumnSortAddAsc", "Keymap Grid Add To Order By Ascending", "Keymap Group Grid", ["Alt+Click", "Alt+Click", "Alt+Click"]),
        new("action.Console.TableResult.ColumnSortAddDesc", "Keymap Grid Add To Order By Descending", "Keymap Group Grid", ["Alt+Double Click", "Alt+Double Click", "Alt+Double Click"]),
        new("action.ResetColumnsWidth", "Keymap Grid Reset Column Width", "Keymap Group Grid", ["Ctrl+Alt+Shift+Left", "Ctrl+Alt+Shift+Left", "Ctrl+Alt+Shift+Left"]),
        new("action.Console.TableResult.ColumnSortReset", "Keymap Grid Clear Sort", "Keymap Group Grid", ["Ctrl+Alt+Shift+Backspace", "Ctrl+Alt+Shift+Backspace", "Ctrl+Alt+Shift+Backspace"]),
        new("view.zoom.in", "Zoom IDE In", "Keymap Group General", ["Alt+Shift+=", "Alt+Shift+=", "Alt+Shift+="]),
        new("view.zoom.out", "Zoom IDE Out", "Keymap Group General", ["Alt+Shift+-", "Alt+Shift+-", "Alt+Shift+-"]),
        new("view.zoom.reset", "Reset IDE Zoom", "Keymap Group General", ["Alt+Shift+0", "Alt+Shift+0", "Alt+Shift+0"]),
    ];

    /// <summary>分组展示顺序；未出现在此列表的分组按目录顺序追加。</summary>
    public static readonly IReadOnlyList<string> GroupOrder =
    [
        "Keymap Group File",
        "Keymap Group Editor",
        "Keymap Group Navigation",
        "Keymap Group Execution",
        "Keymap Group General",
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
    /// 冲突检测：非空快捷键被两个及以上动作占用即为冲突；返回每组重复快捷键、动作 id 与一个未占用的替代建议。
    /// </summary>
    public static IReadOnlyList<KeymapConflict> FindConflicts(IEnumerable<(string Id, string Shortcut)> entries)
    {
        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, shortcut) in entries)
        {
            var normalized = Normalize(shortcut);
            if (normalized.Length == 0)
            {
                continue;
            }

            taken.Add(normalized);
            if (!groups.TryGetValue(normalized, out var list))
            {
                list = new List<string>();
                groups[normalized] = list;
            }

            list.Add(id);
        }

        return groups
            .Where(pair => pair.Value.Count > 1)
            .Select(pair => new KeymapConflict(pair.Key, pair.Value, SuggestFree(pair.Key, taken)))
            .ToArray();
    }

    /// <summary>为冲突组合挑选一个未被占用的替代快捷键；候选按「加 Shift → Ctrl 换 Alt → 加 Alt → Alt 换 Shift」顺序，全部占用时返回空串。</summary>
    public static string SuggestFree(string shortcut, IReadOnlyCollection<string> taken)
    {
        var baseNormalized = Normalize(shortcut);
        foreach (var candidate in Alternatives(shortcut))
        {
            var normalized = Normalize(candidate);
            if (normalized.Length == 0
                || normalized.Equals(baseNormalized, StringComparison.OrdinalIgnoreCase)
                || taken.Contains(normalized))
            {
                continue;
            }

            return normalized;
        }

        return string.Empty;
    }

    private static IEnumerable<string> Alternatives(string shortcut)
    {
        var parts = shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            yield break;
        }

        var key = parts[^1];
        var modifiers = parts[..^1].ToList();
        var hasCtrl = modifiers.Contains("Ctrl", StringComparer.OrdinalIgnoreCase);
        var hasAlt = modifiers.Contains("Alt", StringComparer.OrdinalIgnoreCase);
        var hasShift = modifiers.Contains("Shift", StringComparer.OrdinalIgnoreCase);

        if (!hasShift)
        {
            yield return string.Join("+", modifiers.Append("Shift").Append(key));
        }

        if (hasCtrl)
        {
            var alt = modifiers.Select(m => m.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ? "Alt" : m).Append(key);
            yield return string.Join("+", alt);
        }

        if (!hasAlt)
        {
            yield return string.Join("+", modifiers.Append("Alt").Append(key));
        }

        if (hasAlt)
        {
            var shifted = modifiers.Select(m => m.Equals("Alt", StringComparison.OrdinalIgnoreCase) ? "Shift" : m).Append(key);
            yield return string.Join("+", shifted);
        }
    }
}
