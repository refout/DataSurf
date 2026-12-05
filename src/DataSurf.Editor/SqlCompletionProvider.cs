using DataSurf.Sql.Structure;

namespace DataSurf.Editor;

/// <summary>
/// 补全候选：先列当前语句涉及的表有哪些列，再给表名和关键字。
/// 排序刻意把列放最前——写 SQL 时十次有九次是要写列名。
/// </summary>
public sealed class SqlCompletionProvider : ICompletionProvider
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _schema;

    public SqlCompletionProvider(IReadOnlyDictionary<string, IReadOnlyList<string>> schema) => _schema = schema;

    public Task<IReadOnlyList<CompletionItem>> GetAsync(CompletionRequest request, CancellationToken cancellationToken)
    {
        var text = request.Text ?? string.Empty;
        var caret = Math.Clamp(request.CaretOffset, 0, text.Length);
        var prefix = ReadPrefix(text, caret);

        var items = new List<CompletionItem>(64);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var scope = SqlScope.Analyze(text[..caret]);
        foreach (var table in scope.Tables)
        {
            if (!_schema.TryGetValue(table.Name, out var columns))
            {
                continue;
            }

            foreach (var column in columns)
            {
                if (Accept(column, prefix) && seen.Add("c:" + column))
                {
                    items.Add(new CompletionItem(column, "column", table.Name, Rank: 0));
                }
            }
        }

        foreach (var table in _schema.Keys)
        {
            if (Accept(table, prefix) && seen.Add("t:" + table))
            {
                items.Add(new CompletionItem(table, "table", null, Rank: 1));
            }
        }

        foreach (var keyword in SqlKeywordCatalog.All)
        {
            if (Accept(keyword.Name, prefix) && seen.Add("k:" + keyword.Name))
            {
                items.Add(new CompletionItem(keyword.Name, "keyword", keyword.Category, Rank: 2));
            }
        }

        foreach (var function in SqlFunctionCatalog.All)
        {
            if (Accept(function.Name, prefix) && seen.Add("f:" + function.Name))
            {
                items.Add(new CompletionItem(function.Name, "function", function.Category, Rank: 3));
            }
        }

        foreach (var function in SqlFunctionCatalogMore.All)
        {
            if (Accept(function.Name, prefix) && seen.Add("f:" + function.Name))
            {
                items.Add(new CompletionItem(function.Name, "function", function.Category, Rank: 3));
            }
        }

        foreach (var keyword in Spelling.Keywords)
        {
            if (Accept(keyword, prefix) && seen.Add("k:" + keyword))
            {
                items.Add(new CompletionItem(keyword, "keyword", null, Rank: 2));
            }
        }

        return Task.FromResult<IReadOnlyList<CompletionItem>>(
            items.OrderBy(i => i.Rank).Take(200).ToArray());
    }

    private static bool Accept(string candidate, string prefix) =>
        prefix.Length == 0 || candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>光标左侧正在输入的词。空串表示刚敲完空白，应列全量。</summary>
    private static string ReadPrefix(string text, int caret)
    {
        var start = caret;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$'))
        {
            start--;
        }

        return text[start..caret];
    }
}
