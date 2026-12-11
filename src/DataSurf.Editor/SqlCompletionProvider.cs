using DataSurf.Sql.Structure;

namespace DataSurf.Editor;

/// <summary>
/// 补全候选：先列限定别名/表名下的列，再给表与视图、CTE 名、关键字与函数。
/// 未连接时降级为关键字与函数，不出空列表；类型名来自可选的元数据字典，缺省只给列名。
/// </summary>
public sealed class SqlCompletionProvider : ICompletionProvider
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _schema;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<EditorColumn>>? _typed;
    private readonly string _dialectId;
    private readonly bool _connected;

    /// <summary>创建补全提供方。</summary>
    /// <param name="schema">表名到列名清单的元数据字典。</param>
    /// <param name="dialectId">方言标识，缺省 ansi。</param>
    /// <param name="typedColumns">带类型信息的列字典，可空。</param>
    /// <param name="connected">是否已连接数据库；未连接时只给关键字与函数。</param>
    public SqlCompletionProvider(
        IReadOnlyDictionary<string, IReadOnlyList<string>> schema,
        string? dialectId = null,
        IReadOnlyDictionary<string, IReadOnlyList<EditorColumn>>? typedColumns = null,
        bool connected = true)
    {
        _schema = schema;
        _typed = typedColumns;
        _dialectId = (dialectId ?? "ansi").ToLowerInvariant();
        _connected = connected;
    }

    /// <summary>是否带元数据；false 时候选只剩关键字与函数，界面应提示“未连接”。</summary>
    public bool HasSchema => _connected && _schema.Count > 0;

    /// <inheritdoc />
    public Task<IReadOnlyList<CompletionItem>> GetAsync(CompletionRequest request, CancellationToken cancellationToken)
    {
        var text = request.Text ?? string.Empty;
        var caret = Math.Clamp(request.CaretOffset, 0, text.Length);
        var (qualifier, prefix) = ReadQualifier(text, caret);

        var items = new List<CompletionItem>(64);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var scope = SqlScope.Analyze(text[..caret]);
        var aliasToTable = scope.Tables
            .Where(static table => table.Alias is not null)
            .ToDictionary(static table => table.Alias!, static table => table.Name, StringComparer.OrdinalIgnoreCase);

        var qualifierTable = ResolveQualifier(qualifier, aliasToTable);

        AddColumns(items, seen, qualifierTable is not null ? new[] { qualifierTable } : scope.Tables.Select(static t => t.Name).Distinct(), prefix);

        if (HasSchema)
        {
            foreach (var table in _schema.Keys)
            {
                if (Accept(table, prefix) && seen.Add("t:" + table))
                {
                    items.Add(new CompletionItem(table, "table", null, Rank: 1));
                }
            }
        }

        foreach (var cte in scope.CteNames)
        {
            if (Accept(cte, prefix) && seen.Add("c:" + cte))
            {
                items.Add(new CompletionItem(cte, "cte", "common table expression", Rank: 1));
            }
        }

        foreach (var keyword in SqlKeywordCatalog.All)
        {
            if (DialectHasIdentifier(keyword.Name) && Accept(keyword.Name, prefix) && seen.Add("k:" + keyword.Name))
            {
                items.Add(new CompletionItem(keyword.Name, "keyword", keyword.Category, Rank: 2));
            }
        }

        AddFunctions(items, seen, SqlFunctionCatalog.All, prefix);
        AddFunctions(items, seen, SqlFunctionCatalogMore.All, prefix);

        foreach (var keyword in Spelling.Keywords)
        {
            if (DialectHasIdentifier(keyword) && Accept(keyword, prefix) && seen.Add("k:" + keyword))
            {
                items.Add(new CompletionItem(keyword, "keyword", null, Rank: 2));
            }
        }

        return Task.FromResult<IReadOnlyList<CompletionItem>>(
            items.OrderBy(i => i.Rank).Take(200).ToArray());
    }

    private void AddColumns(
        List<CompletionItem> items,
        HashSet<string> seen,
        IEnumerable<string> tables,
        string prefix)
    {
        foreach (var table in tables)
        {
            if (_typed is not null && _typed.TryGetValue(table, out var typedColumns))
            {
                foreach (var column in typedColumns)
                {
                    if (Accept(column.Name, prefix) && seen.Add("c:" + column.Name))
                    {
                        items.Add(new CompletionItem(column.Name, "column", column.TypeName, Rank: 0));
                    }
                }

                continue;
            }

            if (_schema.TryGetValue(table, out var columns))
            {
                foreach (var column in columns)
                {
                    if (Accept(column, prefix) && seen.Add("c:" + column))
                    {
                        items.Add(new CompletionItem(column, "column", table, Rank: 0));
                    }
                }
            }
        }
    }

    private void AddFunctions(
        List<CompletionItem> items,
        HashSet<string> seen,
        IReadOnlyList<SqlFunction> functions,
        string prefix)
    {
        foreach (var function in functions)
        {
            if (DialectHasIdentifier(function.Name) && Accept(function.Name, prefix) && seen.Add("f:" + function.Name))
            {
                items.Add(new CompletionItem(function.Name, "function", function.Category + "()", Rank: 3));
            }
        }
    }

    private string? ResolveQualifier(string? qualifier, IReadOnlyDictionary<string, string> aliasToTable)
    {
        if (string.IsNullOrEmpty(qualifier))
        {
            return null;
        }

        if (aliasToTable.TryGetValue(qualifier, out var aliasTable))
        {
            return aliasTable;
        }

        return _schema.ContainsKey(qualifier) ? qualifier : null;
    }

    /// <summary>方言过滤：pg_* 系统标识符与 PostGIS ST_* 只在 PostgreSQL 方言出现。</summary>
    private bool DialectHasIdentifier(string name)
    {
        var pgOnly = name.StartsWith("pg_", StringComparison.OrdinalIgnoreCase)
                     || name.StartsWith("st_", StringComparison.OrdinalIgnoreCase);
        if (!pgOnly)
        {
            return true;
        }

        return _dialectId is "postgres" or "postgresql" or "ansi";
    }

    private static bool Accept(string candidate, string prefix) =>
        prefix.Length == 0 || candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 光标左侧正在输入的词。跨过 `别名.` / `表名.` 取点号后的片段；
    /// 返回 (点号前的限定名, 点号后的前缀)。空前缀表示刚敲完点号，应列全量列。
    /// </summary>
    private static (string? Qualifier, string Prefix) ReadQualifier(string text, int caret)
    {
        var start = caret;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$'))
        {
            start--;
        }

        var prefix = text[start..caret];
        if (start <= 0 || text[start - 1] != '.')
        {
            return (null, prefix);
        }

        var qualifierEnd = start - 1;
        var qualifierStart = qualifierEnd;
        while (qualifierStart > 0 && (char.IsLetterOrDigit(text[qualifierStart - 1]) || text[qualifierStart - 1] is '_' or '$'))
        {
            qualifierStart--;
        }

        return (text[qualifierStart..qualifierEnd], prefix);
    }
}
