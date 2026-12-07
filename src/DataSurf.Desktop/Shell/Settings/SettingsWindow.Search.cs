using Avalonia.Controls;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private void ApplySearch(string? text)
    {
        _searchQuery = (text ?? string.Empty).Trim();
        var filtered = SettingsSearch.FilterPages(Pages, _entries, _searchQuery).ToArray();
        _nav.ItemsSource = filtered;
        if (filtered.Length > 0 && filtered.All(page => page.Key != _currentPage))
        {
            ShowPage(filtered[0].Key);
        }
        else
        {
            HighlightMatches();
        }
    }

    private void HighlightMatches()
    {
        var query = _searchQuery;
        foreach (var entry in _entries)
        {
            var match = query.Length > 0 && SettingsSearch.Matches(entry, query);
            entry.Row.Opacity = match || query.Length == 0 ? 1 : 0.4;
            if (entry.Row is Border border)
            {
                border.Background = match ? Palette.AccentSoft : null;
            }
        }
    }

    /// <summary>右侧设置项注册记录：归属页、标签、关键词与行容器。</summary>
    internal sealed record SettingEntry(string PageKey, string Label, string[] Keywords, Control Row, Control Field)
    {
        /// <summary>未保存改动的左侧竖条标记；未登记标记的行为空。</summary>
        public Border? MarkerBar { get; init; }

        /// <summary>草稿相对开窗时是否被改过；Apply / Cancel / Reset 后清空。</summary>
        public bool Changed { get; set; }
    }
}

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
