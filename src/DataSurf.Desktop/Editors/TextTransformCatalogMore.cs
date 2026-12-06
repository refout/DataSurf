using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DataSurf.Desktop.Editors;
/// <summary>第三批文本变换：行结构、符号转义、编码、命名、统计与提取。</summary>
internal static class TextTransformCatalogMore
{
    public static IReadOnlyList<TextTransform> All { get; } = new TextTransform[]
    {
        new("行处理", "删除空行", text => string.Join(Newline(text), Lines(text).Where(line => line.Trim().Length > 0))),
        new("行处理", "行去重", text => string.Join(Newline(text), Lines(text).Distinct())),
        new("行处理", "反转行序", text => string.Join(Newline(text), Lines(text).Reverse())),
        new("行处理", "排序行", text => string.Join(Newline(text), Lines(text).OrderBy(line => line, StringComparer.Ordinal))),
        new("行处理", "忽略大小写排序行", text => string.Join(Newline(text), Lines(text).OrderBy(line => line, StringComparer.OrdinalIgnoreCase))),
        new("行处理", "按长度排序行", text => string.Join(Newline(text), Lines(text).OrderBy(line => line.Length))),
        new("行处理", "随机打乱行", text =>
        {
            var random = new Random(17);
            return string.Join(Newline(text), Lines(text).OrderBy(_ => random.Next()));
        }),
        new("行处理", "行号从 0 开始", text => Number(text, 0)),
        new("行处理", "每行截断 80 字符", text => PerLine(text, line => line.Length <= 80 ? line : line[..80])),
        new("行处理", "每行补到 80 字符", text => PerLine(text, line => line.PadRight(80))),
        new("行处理", "多行合并为一行", text => string.Join(" ", Lines(text).Select(line => line.Trim()))),
        new("行处理", "每两行合并", text => MergePairs(text)),
        new("行处理", "取奇数行", text => string.Join(Newline(text), Lines(text).Where((_, index) => index % 2 == 0))),
        new("行处理", "取偶数行", text => string.Join(Newline(text), Lines(text).Where((_, index) => index % 2 == 1))),
        new("行处理", "取后 10 行", text => string.Join(Newline(text), Lines(text).TakeLast(10))),

        new("空白与符号", "行首加空格", text => PerLine(text, line => " " + line)),
        new("空白与符号", "行首去一个空格", text => PerLine(text, line => line.StartsWith(' ') ? line[1..] : line)),
        new("空白与符号", "Tab 转四空格", text => text.Replace("\t", "    ", StringComparison.Ordinal)),
        new("空白与符号", "四空格转 Tab", text => text.Replace("    ", "\t", StringComparison.Ordinal)),
        new("空白与符号", "全角空格转半角", text => text.Replace('\u3000', ' ')),
        new("空白与符号", "不换行空格转普通空格", text => text.Replace('\u00A0', ' ')),
        new("空白与符号", "删除行尾分号", text => PerLine(text, line => line.TrimEnd().TrimEnd(';'))),
        new("空白与符号", "每行末尾加分号", text => PerLine(text, line => line.TrimEnd().TrimEnd(';') + ";")),
        new("空白与符号", "删除末尾逗号", text => text.TrimEnd().TrimEnd(',')),
        new("空白与符号", "合并连续逗号", text => Regex.Replace(text, @",(\s*,)+", ",")),

        new("引号与转义", "转义单引号", text => text.Replace("'", "''", StringComparison.Ordinal)),
        new("引号与转义", "还原双写单引号", text => text.Replace("''", "'", StringComparison.Ordinal)),
        new("引号与转义", "转义双引号", text => text.Replace("\"", "\\\"", StringComparison.Ordinal)),
        new("引号与转义", "还原转义双引号", text => text.Replace("\\\"", "\"", StringComparison.Ordinal)),
        new("引号与转义", "转义圆括号", text => text.Replace("(", "\\(").Replace(")", "\\)")),
        new("引号与转义", "还原圆括号", text => text.Replace("\\(", "(").Replace("\\)", ")")),
        new("引号与转义", "转义逗号", text => text.Replace(",", "\\,")),
        new("引号与转义", "还原逗号", text => text.Replace("\\,", ",")),
        new("引号与转义", "换行转 C 转义", text => text.Replace("\r\n", "\\n", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)),
        new("引号与转义", "C 转义还原换行", text => text.Replace("\\n", "\n", StringComparison.Ordinal)),

        new("编码", "Hex 编码", text => Convert.ToHexString(Encoding.UTF8.GetBytes(text))),
        new("编码", "Hex 解码", text => TryHex(text)),
        new("编码", "Unicode 转义", text => string.Concat(text.Select(ch => ch < 128 ? ch.ToString() : "\\u" + ((int)ch).ToString("x4", CultureInfo.InvariantCulture)))),
        new("编码", "Unicode 还原", text => Regex.Replace(text, @"\\u([0-9a-fA-F]{4})", match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString())),
        new("编码", "HTML 命名实体编码", text => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;")),
        new("编码", "HTML 命名实体解码", text => text.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&")),
        new("编码", "URL 路径编码", text => string.Join("/", text.Split('/').Select(Uri.EscapeDataString))),
        new("编码", "URL 路径解码", text => string.Join("/", text.Split('/').Select(Uri.UnescapeDataString))),

        new("命名与包裹", "转 camelCase", text => Camel(text)),
        new("命名与包裹", "转 CONSTANT_CASE", text => string.Join("_", Words(text).Select(word => word.ToUpperInvariant()))),
        new("命名与包裹", "转 KEBAB-CASE", text => string.Join("-", Words(text).Select(word => word.ToUpperInvariant()))),
        new("命名与包裹", "转 DOT.CASE", text => string.Join(".", Words(text).Select(word => word.ToUpperInvariant()))),
        new("命名与包裹", "转 Pascal_Snake", text => string.Join("_", Words(text).Select(Capitalize))),
        new("命名与包裹", "转 lower.dot", text => string.Join(".", Words(text).Select(word => word.ToLowerInvariant()))),
        new("命名与包裹", "包块注释", text => "/* " + text + " */"),
        new("命名与包裹", "去块注释", text => Unwrap(text, "/*", "*/")),
        new("命名与包裹", "包 XML 注释", text => "<!-- " + text + " -->"),
        new("命名与包裹", "去 XML 注释", text => Unwrap(text, "<!--", "-->")),

        new("统计", "每行加字节数", text => PerLine(text, line => line + "\t" + Encoding.UTF8.GetByteCount(line).ToString(CultureInfo.InvariantCulture))),
        new("统计", "每行加字符数", text => PerLine(text, line => line + "\t" + line.Length.ToString(CultureInfo.InvariantCulture))),
        new("统计", "每行加单词数", text => PerLine(text, line => line + "\t" + Words(line).Count().ToString(CultureInfo.InvariantCulture))),
        new("统计", "数字加千分位", text => NumberFormat(text, "N0")),
        new("统计", "删除千分位", text => text.Replace(",", string.Empty).Replace("_", string.Empty)),
        new("统计", "保留两位小数", text => NumberFormat(text, "0.00")),
        new("统计", "转百分比", text => NumberFormat(text, "0.00") is { Length: > 0 } value ? value + "%" : text),
        new("统计", "转科学计数", text => double.TryParse(text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("0.###e+0", CultureInfo.InvariantCulture)
            : text),

        new("提取", "提取 IPv4", text => JoinMatches(text, @"\b\d{1,3}(?:\.\d{1,3}){3}\b")),
        new("提取", "提取 UUID", text => JoinMatches(text, @"\b[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}\b")),
        new("提取", "提取日期", text => JoinMatches(text, @"\b\d{4}-\d{2}-\d{2}\b")),
        new("提取", "提取时间", text => JoinMatches(text, @"\b\d{2}:\d{2}(?::\d{2})?\b")),
        new("提取", "提取十六进制颜色", text => JoinMatches(text, @"#[0-9a-fA-F]{3,8}\b")),
        new("提取", "提取 JSON 键", text => JoinGroup(text, @"""([^""\\]+)""\s*:")),
        new("提取", "提取圆括号内容", text => JoinGroup(text, @"\(([^()]*)\)")),
        new("提取", "提取引号内容", text => JoinGroup(text, @"[""']([^""']*)[""']")),
        new("提取", "去 ANSI 转义", text => Regex.Replace(text, @"\x1B\[[0-9;]*[A-Za-z]", string.Empty)),
    };

    private static string Newline(string text) => text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

    private static string[] Lines(string text) => text.ReplaceLineEndings("\n").Split('\n');

    private static string PerLine(string text, Func<string, string> transform) =>
        string.Join(Newline(text), Lines(text).Select(transform));

    private static IEnumerable<string> Words(string text) =>
        Regex.Split(text, @"[^\p{L}\p{N}]+").Where(word => word.Length > 0);

    private static string Capitalize(string word) =>
        word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    private static string Camel(string text)
    {
        var words = Words(text).ToList();
        if (words.Count == 0)
        {
            return text;
        }

        return words[0].ToLowerInvariant() + string.Concat(words.Skip(1).Select(Capitalize));
    }

    private static string Number(string text, int start)
    {
        var index = start;
        return PerLine(text, line => (index++).ToString(CultureInfo.InvariantCulture) + "\t" + line);
    }

    private static string MergePairs(string text)
    {
        var lines = Lines(text);
        var merged = new List<string>();
        for (var index = 0; index < lines.Length; index += 2)
        {
            merged.Add(index + 1 < lines.Length ? lines[index] + " " + lines[index + 1] : lines[index]);
        }

        return string.Join(Newline(text), merged);
    }

    private static string Unwrap(string text, string open, string close)
    {
        var trimmed = text.Trim();
        return trimmed.StartsWith(open, StringComparison.Ordinal) && trimmed.EndsWith(close, StringComparison.Ordinal)
            ? trimmed[open.Length..^close.Length].Trim()
            : text;
    }

    private static string TryHex(string text)
    {
        try
        {
            return Encoding.UTF8.GetString(Convert.FromHexString(Regex.Replace(text, @"\s+", string.Empty)));
        }
        catch (FormatException)
        {
            return text;
        }
    }

    private static string NumberFormat(string text, string format) =>
        decimal.TryParse(text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var number)
            ? number.ToString(format, CultureInfo.InvariantCulture)
            : text;

    private static string JoinMatches(string text, string pattern) =>
        string.Join(Environment.NewLine, Regex.Matches(text, pattern).Select(match => match.Value));

    private static string JoinGroup(string text, string pattern) =>
        string.Join(Environment.NewLine, Regex.Matches(text, pattern).Select(match => match.Groups[1].Value));
}
