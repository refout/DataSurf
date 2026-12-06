using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DataSurf.Desktop.Editors;

internal sealed record TextTransform(string Category, string Title, Func<string, string> Run);

/// <summary>批量文本变换：同一套变换既进菜单也进自检，避免菜单和实现对不上。</summary>
internal static class TextTransformCatalog
{
    public static IReadOnlyList<TextTransform> All { get; private set; } = Array.Empty<TextTransform>();

    private static readonly TextTransform[] Core = new TextTransform[]
    {
        new("空白", "去首尾空白", text => text.Trim()),
        new("空白", "去行首空白", text => PerLine(text, line => line.TrimStart())),
        new("空白", "去行尾空白", text => PerLine(text, line => line.TrimEnd())),
        new("空白", "删除全部空白", text => Regex.Replace(text, @"\s+", string.Empty)),
        new("空白", "合并连续空格", text => Regex.Replace(text, @"[ \t]+", " ")),
        new("空白", "压缩连续空行", text => Regex.Replace(text.ReplaceLineEndings("\n"), @"\n{3,}", "\n\n").ReplaceLineEndings(Environment.NewLine)),
        new("缩进", "每行加两个空格", text => PerLine(text, line => "  " + line)),
        new("缩进", "每行减两个空格", text => PerLine(text, line => line.StartsWith("  ", StringComparison.Ordinal) ? line[2..] : line.TrimStart())),
        new("缩进", "每行加 Tab", text => PerLine(text, line => "\t" + line)),
        new("缩进", "每行去 Tab", text => PerLine(text, line => line.TrimStart('\t'))),
        new("行前缀", "每行加 SQL 注释", text => PerLine(text, line => "-- " + line)),
        new("行前缀", "去 SQL 注释前缀", text => PerLine(text, line => line.StartsWith("-- ", StringComparison.Ordinal) ? line[3..] : line)),
        new("行前缀", "每行加星号", text => PerLine(text, line => "* " + line)),
        new("行前缀", "每行加引用符", text => PerLine(text, line => "> " + line)),
        new("行前缀", "每行加行号", text => NumberLines(text)),
        new("行前缀", "删除行号前缀", text => PerLine(text, line => Regex.Replace(line, @"^\s*\d+[.)]?\s+", string.Empty))),
        new("行尾", "每行加逗号", text => PerLine(text, line => line.TrimEnd().TrimEnd(',') + ",")),
        new("行尾", "每行去逗号", text => PerLine(text, line => line.TrimEnd().TrimEnd(','))),
        new("行尾", "每行加单引号", text => PerLine(text, line => "'" + line + "'")),
        new("行尾", "每行去单引号", text => PerLine(text, line => TrimQuotes(line, '\''))),
        new("行尾", "每行加双引号", text => PerLine(text, line => "\"" + line + "\"")),
        new("行尾", "每行去双引号", text => PerLine(text, line => TrimQuotes(line, '"'))),
        new("引号", "双引号转单引号", text => text.Replace('"', '\'')),
        new("引号", "单引号转双引号", text => text.Replace('\'', '"')),
        new("转义", "反斜杠转义", text => text.Replace("\\", "\\\\", StringComparison.Ordinal)),
        new("转义", "反斜杠还原", text => Regex.Replace(text, @"\\(.)", "$1")),
        new("编码", "Base64 编码", text => Convert.ToBase64String(Encoding.UTF8.GetBytes(text))),
        new("编码", "Base64 解码", text => TryBase64(text)),
        new("编码", "URL 编码", text => Uri.EscapeDataString(text)),
        new("编码", "URL 解码", text => TryUrlDecode(text)),
        new("编码", "HTML 编码", text => WebUtility.HtmlEncode(text)),
        new("编码", "HTML 解码", text => WebUtility.HtmlDecode(text)),
        new("转义", "JSON 转义", text => text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal)),
        new("转义", "JSON 还原", text => Regex.Unescape(text)),
        new("转义", "正则转义", text => Regex.Escape(text)),
        new("转义", "正则还原", text => Regex.Unescape(text)),
        new("转义", "LIKE 转义", text => text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)),
        new("转义", "LIKE 还原", text => text.Replace("\\%", "%", StringComparison.Ordinal)
            .Replace("\\_", "_", StringComparison.Ordinal)
            .Replace("\\\\", "\\", StringComparison.Ordinal)),
        new("标识符", "加双引号", text => PerLine(text, line => "\"" + line.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"")),
        new("标识符", "去双引号", text => PerLine(text, line => TrimQuotes(line, '"').Replace("\"\"", "\"", StringComparison.Ordinal))),
        new("标识符", "加反引号", text => PerLine(text, line => "`" + line.Replace("`", "``", StringComparison.Ordinal) + "`")),
        new("标识符", "去反引号", text => PerLine(text, line => TrimQuotes(line, '`'))),
        new("标识符", "加方括号", text => PerLine(text, line => "[" + line.Replace("]", "]]", StringComparison.Ordinal) + "]")),
        new("标识符", "去方括号", text => PerLine(text, line => TrimQuotes(line, '[', ']'))),
        new("命名", "转大写下划线", text => string.Join("_", ToWords(text).Select(word => word.ToUpperInvariant()))),
        new("命名", "转小写下划线", text => string.Join("_", ToWords(text).Select(word => word.ToLowerInvariant()))),
        new("命名", "转短横线", text => string.Join("-", ToWords(text).Select(word => word.ToLowerInvariant()))),
        new("命名", "转点分", text => string.Join(".", ToWords(text).Select(word => word.ToLowerInvariant()))),
        new("命名", "转 PascalCase", text => string.Concat(ToWords(text).Select(Capitalize))),
        new("命名", "转标题大小写", text => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant())),
        new("大小写", "反转大小写", text => new string(text.Select(ch => char.IsUpper(ch) ? char.ToLowerInvariant(ch) : char.ToUpperInvariant(ch)).ToArray())),
        new("文本", "反转字符", text => new string(text.Reverse().ToArray())),
        new("文本", "排序字符", text => new string(text.OrderBy(ch => ch).ToArray())),
        new("文本", "字符去重", text => new string(text.Distinct().ToArray())),
        new("统计", "替换为字符数", text => text.Length.ToString(CultureInfo.InvariantCulture)),
        new("统计", "替换为单词数", text => Regex.Matches(text, @"[\p{L}\p{N}_]+").Count.ToString(CultureInfo.InvariantCulture)),
        new("统计", "替换为行数", text => text.ReplaceLineEndings("\n").Split('\n').Length.ToString(CultureInfo.InvariantCulture)),
        new("提取", "提取数字", text => JoinMatches(text, @"-?\d+(?:\.\d+)?")),
        new("提取", "提取邮箱", text => JoinMatches(text, @"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")),
        new("提取", "提取 URL", text => JoinMatches(text, @"https?://[^\s""'<>]+")),
        new("清理", "去 HTML 标签", text => Regex.Replace(text, "<[^>]+>", string.Empty)),
        new("清理", "去零宽字符", text => text.Replace("\u200B", string.Empty).Replace("\uFEFF", string.Empty).Replace("\u200C", string.Empty)),
        new("编码", "ROT13", text => new string(text.Select(Rot13).ToArray())),
    };

    static TextTransformCatalog()
    {
        All = Core.Concat(TextTransformCatalogMore.All).Concat(TextTransformCatalogLines.All).ToArray();
    }

    private static string PerLine(string text, Func<string, string> transform)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return string.Join(newline, text.ReplaceLineEndings("\n").Split('\n').Select(transform));
    }

    private static string TrimQuotes(string text, char quote, char? close = null)
    {
        var end = close ?? quote;
        var trimmed = text.Trim();
        return trimmed.Length >= 2 && trimmed[0] == quote && trimmed[^1] == end
            ? trimmed[1..^1]
            : text;
    }

    private static string NumberLines(string text)
    {
        var index = 0;
        return PerLine(text, line => (++index).ToString(CultureInfo.InvariantCulture) + ". " + line);
    }

    private static IEnumerable<string> ToWords(string text) =>
        Regex.Split(text, @"[^\p{L}\p{N}]+").Where(word => word.Length > 0);

    private static string Capitalize(string word) =>
        word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    private static string JoinMatches(string text, string pattern) =>
        string.Join(Environment.NewLine, Regex.Matches(text, pattern).Select(match => match.Value));

    private static string TryBase64(string text)
    {
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(text.Trim()));
        }
        catch (FormatException)
        {
            return text;
        }
    }

    private static string TryUrlDecode(string text)
    {
        try
        {
            return Uri.UnescapeDataString(text);
        }
        catch (UriFormatException)
        {
            return text;
        }
    }

    private static char Rot13(char value) => value switch
    {
        >= 'a' and <= 'z' => (char)('a' + (value - 'a' + 13) % 26),
        >= 'A' and <= 'Z' => (char)('A' + (value - 'A' + 13) % 26),
        _ => value,
    };
}
