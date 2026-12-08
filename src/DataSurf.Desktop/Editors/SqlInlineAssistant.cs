using DataSurf.Editor;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// WHERE / ORDER BY 这类“表内片段”的补全。
/// 片段本身没有 FROM，所以候选固定围绕当前表展开：列名、表名、SQL 关键字与函数；
/// 候选排序与主 SQL 编辑器复用同一套 <see cref="CompletionItem"/> 排名口径，不另起一套引擎。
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

            AddFunctions(items, seen, SqlFunctionCatalog.All, prefix);
            AddFunctions(items, seen, SqlFunctionCatalogMore.All, prefix);
        }

        return items.OrderBy(static item => item.Rank)
            .ThenBy(static item => item.Text, StringComparer.OrdinalIgnoreCase)
            .Take(80)
            .ToArray();
    }

    private static void AddFunctions(
        List<CompletionItem> items,
        HashSet<string> seen,
        IReadOnlyList<SqlFunction> functions,
        string prefix)
    {
        foreach (var function in functions)
        {
            if (Accept(function.Name, prefix) && seen.Add("f:" + function.Name))
            {
                items.Add(new CompletionItem(function.Name, "function", function.Category + "()", Rank: 3));
            }
        }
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
