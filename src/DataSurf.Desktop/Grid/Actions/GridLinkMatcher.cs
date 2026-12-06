using System.Text.RegularExpressions;

namespace DataSurf.Desktop.Grid.Actions;

/// <summary>
/// 单元格文本里链接与本地路径的纯口径提取。不持有 Avalonia 控件，
/// 便于在无界面测试里直接调用，也不会触发网格视图的静态资源初始化。
/// </summary>
internal static class GridLinkMatcher
{
    private static readonly Regex UrlPattern = new(
        @"https?://[^\s""'<>()\[\]]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>从单元格文本里提取第一个 http(s) 链接；取不到返回 false。</summary>
    public static bool TryExtractUrl(string? text, out string url)
    {
        url = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var match = UrlPattern.Match(text);
        if (!match.Success)
        {
            return false;
        }

        url = match.Value.TrimEnd('.', ',', ';', ':', ')');
        return true;
    }

    /// <summary>从单元格文本里提取一个已存在的本地文件路径；取不到返回 false。</summary>
    public static bool TryExtractLocalPath(string? text, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var candidate = text.Trim().Trim('"', '\'', '`');
        if (candidate.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
        {
            candidate = Uri.UnescapeDataString(candidate["file:///".Length..]);
        }

        if (!Path.IsPathRooted(candidate))
        {
            return false;
        }

        if (!File.Exists(candidate))
        {
            return false;
        }

        path = candidate;
        return true;
    }
}
