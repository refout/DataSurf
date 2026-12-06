using System.Text;

namespace DataSurf.Desktop.Editors;
/// <summary>行级文本操作：排序、去重、反转、转置。保留原有换行风格，不补尾行。</summary>
internal static class TextTransformCatalogLines
{
    public static IReadOnlyList<TextTransform> All { get; } = new TextTransform[]
    {
        new("行序", "反转行序（整段）", ReverseLines),
        new("行序", "按字母升序", text => SortLines(text, StringComparer.CurrentCulture)),
        new("行序", "按字母降序", text => SortLinesDescending(text, StringComparer.CurrentCulture)),
        new("行序", "按长度升序", text => SortByLength(text, false)),
        new("行序", "按长度降序", text => SortByLength(text, true)),
        new("行序", "随机打乱行（整段）", ShuffleLines),
        new("去重", "去重行（保留首次）", text => DistinctLines(text, keepLast: false)),
        new("去重", "去重行（保留末次）", text => DistinctLines(text, keepLast: true)),
        new("去重", "删除空行（整段）", text => FilterLines(text, static line => line.Length > 0)),
        new("去重", "合并连续空行", text => CollapseBlankLines(text)),
        new("字符", "每行反转字符", text => MapLines(text, ReverseChars)),
        new("字符", "每行字母排序", text => MapLines(text, static line => new string(line.OrderBy(static c => c).ToArray()))),
        new("合并", "合并为一行（空格）", text => string.Join(" ", Lines(text).Select(static line => line.Trim()).Where(static line => line.Length > 0))),
        new("合并", "合并为一行（逗号）", text => string.Join(",", Lines(text).Select(static line => line.Trim()).Where(static line => line.Length > 0))),
        new("表格", "转置 CSV / TSV", Transpose),
        new("行尾", "每行加分号", text => MapLines(text, static line => line.TrimEnd().TrimEnd(';') + ";")),
        new("行尾", "每行去分号", text => MapLines(text, static line => line.TrimEnd().TrimEnd(';'))),
    };

    private static string ReverseChars(string line)
    {
        var chars = line.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }

    private static string[] Lines(string text) =>
        text.ReplaceLineEndings("\n").Split('\n');

    private static string Join(IEnumerable<string> lines) =>
        string.Join(Environment.NewLine, lines);

    private static string MapLines(string text, Func<string, string> map) =>
        Join(Lines(text).Select(map));

    private static string ReverseLines(string text)
    {
        var lines = Lines(text);
        Array.Reverse(lines);
        return Join(lines);
    }

    private static string SortLines(string text, StringComparer comparer)
    {
        var lines = Lines(text).ToList();
        lines.Sort(comparer);
        return Join(lines);
    }

    private static string SortLinesDescending(string text, StringComparer comparer)
    {
        var lines = Lines(text).ToList();
        lines.Sort(comparer);
        lines.Reverse();
        return Join(lines);
    }

    private static string SortByLength(string text, bool descending)
    {
        var lines = Lines(text).ToList();
        lines.Sort((left, right) =>
        {
            var compared = left.Length.CompareTo(right.Length);
            if (compared == 0)
            {
                compared = string.CompareOrdinal(left, right);
            }

            return descending ? -compared : compared;
        });
        return Join(lines);
    }

    private static string ShuffleLines(string text)
    {
        var lines = Lines(text).ToList();
        for (var i = lines.Count - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (lines[i], lines[j]) = (lines[j], lines[i]);
        }

        return Join(lines);
    }

    private static string DistinctLines(string text, bool keepLast)
    {
        var lines = Lines(text);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<string>(lines.Length);
        if (keepLast)
        {
            for (var i = lines.Length - 1; i >= 0; i--)
            {
                if (seen.Add(lines[i]))
                {
                    kept.Add(lines[i]);
                }
            }

            kept.Reverse();
            return Join(kept);
        }

        foreach (var line in lines)
        {
            if (seen.Add(line))
            {
                kept.Add(line);
            }
        }

        return Join(kept);
    }

    private static string FilterLines(string text, Func<string, bool> keep) =>
        Join(Lines(text).Where(keep));

    private static string CollapseBlankLines(string text)
    {
        var builder = new List<string>();
        var blank = false;
        foreach (var line in Lines(text))
        {
            if (line.Length == 0)
            {
                if (!blank)
                {
                    builder.Add(line);
                }

                blank = true;
            }
            else
            {
                builder.Add(line);
                blank = false;
            }
        }

        return Join(builder);
    }

    private static string Transpose(string text)
    {
        var lines = Lines(text).Where(static line => line.Length > 0).ToArray();
        if (lines.Length == 0)
        {
            return text;
        }

        var separator = lines.Any(static line => line.Contains('\t')) ? '\t' : ',';
        var cells = lines.Select(line => line.Split(separator)).ToArray();
        var width = cells.Max(static row => row.Length);
        var output = new StringBuilder();
        for (var column = 0; column < width; column++)
        {
            if (column > 0)
            {
                output.Append(Environment.NewLine);
            }

            for (var row = 0; row < cells.Length; row++)
            {
                if (row > 0)
                {
                    output.Append(separator);
                }

                output.Append(column < cells[row].Length ? cells[row][column] : string.Empty);
            }
        }

        return output.ToString();
    }
}
