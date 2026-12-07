namespace DataSurf.Desktop.Shell.Settings.Models;

/// <summary>设置搜索的纯匹配逻辑：节点过滤与命中项判定，不依赖界面控件。</summary>
internal static class SettingsSearch
{
    public static bool Matches(SettingsWindow.SettingEntry entry, string query) =>
        Contains(entry.Label, query) || entry.Keywords.Any(keyword => Contains(keyword, query));

    public static bool Matches(SettingsWindow.SettingPage page, string query) =>
        Contains(page.Title, query) || page.Keywords.Any(keyword => Contains(keyword, query));

    public static IReadOnlyList<SettingsWindow.SettingPage> FilterPages(
        IEnumerable<SettingsWindow.SettingPage> pages,
        IEnumerable<SettingsWindow.SettingEntry> entries,
        string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return pages.ToArray();
        }

        var matchedEntryPages = entries
            .Where(entry => Matches(entry, query))
            .Select(entry => entry.PageKey)
            .ToHashSet(StringComparer.Ordinal);
        return pages.Where(page => Matches(page, query) || matchedEntryPages.Contains(page.Key)).ToArray();
    }

    public static IReadOnlyList<SettingsWindow.SettingEntry> Matches(IEnumerable<SettingsWindow.SettingEntry> entries, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<SettingsWindow.SettingEntry>();
        }

        return entries.Where(entry => Matches(entry, query)).ToArray();
    }

    private static bool Contains(string? text, string query) =>
        text?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
}
