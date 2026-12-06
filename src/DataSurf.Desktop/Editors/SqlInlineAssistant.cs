using DataSurf.Editor;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// WHERE / ORDER BY 这类“表内片段”的补全与结构检查。
/// 片段本身没有 FROM，所以先把当前表补成一条完整 SELECT，再复用 SQL 结构层的诊断；
/// 补全只给当前表的列、表名和关键字，避免把整个库的候选塞进一个单行输入框。
/// </summary>
internal sealed class SqlInlineAssistant
{
    private readonly string _table;
    private readonly Func<IReadOnlyList<string>> _columns;

    public SqlInlineAssistant(string table, Func<IReadOnlyList<string>> columns)
    {
        _table = table;
        _columns = columns;
    }

    /// <summary>在光标处解析前缀，返回可插入的补全候选。</summary>
    /// <param name="text">当前正文。</param>
    /// <param name="caret">光标位置。</param>
    /// <returns>补全候选列表。</returns>
    public IReadOnlyList<CompletionItem> Complete(string text, int caret)
    {
        text ??= string.Empty;
        caret = Math.Clamp(caret, 0, text.Length);
        var (start, prefix) = ReadPrefix(text, caret);
        var items = new List<CompletionItem>(64);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var columns = _columns();

        // 点号后面只列列名，别把关键字也塞进来。
        var qualified = start > 0 && text[start - 1] == '.';
        foreach (var column in columns)
        {
            if (Accept(column, prefix) && seen.Add("c:" + column))
            {
                items.Add(new CompletionItem(column, "column", _table, Rank: 0));
            }
        }

        if (!qualified)
        {
            if (Accept(_table, prefix) && seen.Add("t:" + _table))
            {
                items.Add(new CompletionItem(_table, "table", null, Rank: 1));
            }

            foreach (var keyword in Spelling.Keywords)
            {
                if (Accept(keyword, prefix) && seen.Add("k:" + keyword))
                {
                    items.Add(new CompletionItem(keyword, "keyword", null, Rank: 2));
                }
            }
        }

        return items.OrderBy(static item => item.Rank)
            .ThenBy(static item => item.Text, StringComparer.OrdinalIgnoreCase)
            .Take(80)
            .ToArray();
    }

    /// <summary>
    /// 把 WHERE / ORDER BY 片段套进完整 SELECT 后检查，再把诊断偏移移回片段坐标。
    /// 空片段、刚敲到运算符的片段不报，避免打字过程中整行变红。
    /// </summary>
    public IReadOnlyList<SqlDiagnostic> Diagnose(string text, bool orderBy)
    {
        text ??= string.Empty;
        if (text.Length == 0 || EndsWithOpenOperator(text))
        {
            return Array.Empty<SqlDiagnostic>();
        }

        var prefix = "select * from " + _table + (orderBy ? " order by " : " where ");
        var schema = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [_table] = _columns(),
        };

        IReadOnlyList<SqlDiagnostic> found;
        try
        {
            found = SqlDiagnostics.Run(prefix + text, schema);
        }
        catch
        {
            // 半截 SQL 不该把输入框打断；诊断失败就当作没有诊断。
            return Array.Empty<SqlDiagnostic>();
        }

        var offset = prefix.Length;
        return found
            .Where(diagnostic => diagnostic.Start >= offset)
            .Select(diagnostic => diagnostic with
            {
                Start = diagnostic.Start - offset,
                Length = Math.Min(diagnostic.Length, Math.Max(0, text.Length - (diagnostic.Start - offset))),
            })
            .Where(diagnostic => diagnostic.Length > 0)
            .ToArray();
    }

    private static bool EndsWithOpenOperator(string text)
    {
        var trimmed = text.TrimEnd();
        return trimmed.Length > 0 && trimmed[^1] is '=' or '<' or '>' or '!' or '+' or '-' or '*' or '/' or ',' or '(';
    }

    private static (int Start, string Prefix) ReadPrefix(string text, int caret)
    {
        var start = caret;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$'))
        {
            start--;
        }

        return (start, text[start..caret]);
    }

    private static bool Accept(string candidate, string prefix) =>
        prefix.Length == 0 || candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}
