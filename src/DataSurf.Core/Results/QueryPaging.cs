using DataSurf.Abstractions;
using DataSurf.Sql.Structure;

namespace DataSurf.Core.Results;

/// <summary>
/// 一批取数的包装结果：原 SQL 原样保留供“查看 SQL”，分页 SQL 是本页真正发到服务器的语句。
/// </summary>
public sealed record PagingPlan(string OriginalSql, string PageSql, int Limit, int Offset, bool WrappedDerivedTable);

/// <summary>能否分批的判定结论；拒绝时 Reason 是给用户看的中文原因。</summary>
public sealed record PagingDecision(bool CanPage, string? Reason, PagingPlan? Plan)
{
    /// <summary>构造一个拒绝分批的判定结论，原因面向用户展示。</summary>
    /// <param name="reason">不能分批的中文原因。</param>
    /// <returns>标记为不可分批的判定结论。</returns>
    public static PagingDecision Reject(string reason) => new(false, reason, null);
}

/// <summary>
/// 服务端分批取数的判定与 SQL 包装。只处理单条 SELECT（含 WITH）；
/// 多条语句、写操作、DDL、explain/pragma、锁定子句等一律拒绝并给出可读原因，
/// 不在界面层静默放行。本类不碰连接，纯文本判定，便于无网络环境单测。
/// </summary>
public static class QueryPaging
{
    /// <summary>每批默认行数。界面与探针都可以覆盖。</summary>
    public const int DefaultBatchSize = 1000;

    private static readonly HashSet<string> RejectedHeads = new(StringComparer.OrdinalIgnoreCase)
    {
        "insert", "update", "delete", "merge", "create", "alter", "drop", "truncate",
        "grant", "revoke", "comment", "copy", "vacuum", "reindex", "refresh", "call", "do",
        "explain", "pragma", "set", "begin", "commit", "rollback", "use", "show", "analyze",
    };

    /// <summary>判定语句能否服务端分批；不执行、不碰连接。</summary>
    public static PagingDecision Classify(string? sql, ISqlDialect dialect)
    {
        var original = (sql ?? string.Empty).Trim();
        if (original.Length == 0)
        {
            return PagingDecision.Reject("空语句，无法分批取数");
        }

        var statements = StatementSplitter.Split(original);
        if (statements.Count > 1)
        {
            return PagingDecision.Reject("包含多条语句，只对单条 SELECT 分批取数");
        }

        if (!TryCleanBody(original, out var body, out var cleanReason))
        {
            return PagingDecision.Reject(cleanReason!);
        }

        var tokens = SqlLexer.Tokenize(original);
        var headToken = tokens.FirstOrDefault(static token => token.Kind == SqlTokenKind.Word);
        var head = headToken.Length == 0 ? null : headToken.TextOf(original);
        if (head is null)
        {
            return PagingDecision.Reject("语句解析不出关键字，无法分批取数");
        }

        if (head.Equals("with", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryGetCteMainVerb(tokens, original, out var mainVerb, out var cteReason))
            {
                return PagingDecision.Reject(cteReason!);
            }

            if (!mainVerb!.Equals("select", StringComparison.OrdinalIgnoreCase))
            {
                return PagingDecision.Reject("WITH 之后的主语句是 " + mainVerb.ToUpperInvariant() + "，不是 SELECT，不支持分批取数");
            }
        }
        else if (!head.Equals("select", StringComparison.OrdinalIgnoreCase))
        {
            return RejectedHeads.Contains(head)
                ? PagingDecision.Reject(head.ToUpperInvariant() + " 语句不是 SELECT，不支持分批取数")
                : PagingDecision.Reject("语句以 " + head.ToUpperInvariant() + " 开头，不是 SELECT，无法安全分批");
        }

        if (HasLockingClause(tokens, original))
        {
            return PagingDecision.Reject("SELECT 带 FOR UPDATE / FOR SHARE 锁定子句，不能包进派生表分批取数");
        }

        if (dialect.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase) && !HasTopLevelOrderBy(tokens, original))
        {
            return PagingDecision.Reject("SQL Server 的 OFFSET/FETCH 必须带 ORDER BY，当前语句没有顶层 ORDER BY，已拒绝分批");
        }

        return new PagingDecision(true, null, null);
    }

    /// <summary>
    /// 按判定结论生成分页 SQL。非 SQL Server 用派生表包一层：
    /// select * from (原 SQL) ds_page，再由方言补 limit/offset；
    /// SQL Server 已有顶层 ORDER BY，分页子句直接接在原句后，不包派生表。
    /// </summary>
    public static PagingPlan BuildPlan(string? sql, ISqlDialect dialect, int limit, int offset)
    {
        var original = (sql ?? string.Empty).Trim();
        TryCleanBody(original, out var body, out _);
        var safeLimit = Math.Max(1, limit);
        var safeOffset = Math.Max(0, offset);

        if (dialect.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            return new PagingPlan(original, dialect.Page(body, safeLimit, safeOffset), safeLimit, safeOffset, false);
        }

        var wrapped = "select * from (" + body + ") ds_page";
        return new PagingPlan(original, dialect.Page(wrapped, safeLimit, safeOffset), safeLimit, safeOffset, true);
    }

    /// <summary>分类通过后直接生成分页 SQL；不通过时返回拒绝原因。</summary>
    public static PagingDecision TryBuild(string? sql, ISqlDialect dialect, int limit, int offset)
    {
        var decision = Classify(sql, dialect);
        if (!decision.CanPage)
        {
            return decision;
        }

        return new PagingDecision(true, null, BuildPlan(sql, dialect, limit, offset));
    }

    /// <summary>
    /// 剥掉结尾的分号、行注释与块注释。块注释未闭合、或语句只剩注释时返回失败原因；
    /// 包装前必须走这里，避免把 `-- note` 或未闭合的 `/*` 拼进派生表。
    /// </summary>
    private static bool TryCleanBody(string sql, out string body, out string? reason)
    {
        var trimmed = sql.TrimEnd();
        while (trimmed.EndsWith(";", StringComparison.Ordinal))
        {
            trimmed = trimmed[..^1].TrimEnd();
        }

        var tokens = SqlLexer.Tokenize(trimmed);
        var lastMeaningful = -1;
        for (var i = tokens.Count - 1; i >= 0; i--)
        {
            if (tokens[i].Kind != SqlTokenKind.Comment)
            {
                lastMeaningful = i;
                break;
            }
        }

        if (lastMeaningful < 0)
        {
            body = string.Empty;
            reason = "语句只有注释，无法分批取数";
            return false;
        }

        for (var i = lastMeaningful + 1; i < tokens.Count; i++)
        {
            if (tokens[i].Kind != SqlTokenKind.Comment)
            {
                continue;
            }

            var comment = trimmed.Substring(tokens[i].Start, tokens[i].Length);
            if (comment.StartsWith("/*", StringComparison.Ordinal) &&
                !comment.Contains("*/", StringComparison.Ordinal))
            {
                body = string.Empty;
                reason = "结尾的块注释未闭合，无法安全包装成分页语句";
                return false;
            }
        }

        body = trimmed[..(tokens[lastMeaningful].Start + tokens[lastMeaningful].Length)].TrimEnd();
        reason = null;
        return true;
    }

    /// <summary>
    /// 跳过 WITH 后面的 CTE 定义（别名、可选列清单、AS、括号主体、逗号分隔），
    /// 取顶层主语句的首词；解析不动时返回失败原因。
    /// </summary>
    private static bool TryGetCteMainVerb(
        IReadOnlyList<SqlToken> tokens,
        string source,
        out string? mainVerb,
        out string? reason)
    {
        mainVerb = null;
        reason = null;
        var i = 1;

        while (i < tokens.Count)
        {
            // CTE 别名
            if (tokens[i].Kind != SqlTokenKind.Word)
            {
                reason = "WITH 子句解析不出 CTE 别名，无法分批取数";
                return false;
            }

            i++;
            // 可选列清单：(a, b)
            if (i < tokens.Count && IsParen(tokens[i], source, '('))
            {
                if (!SkipBalancedParen(tokens, source, ref i))
                {
                    reason = "WITH 子句括号未闭合，无法分批取数";
                    return false;
                }
            }

            if (i >= tokens.Count || !tokens[i].TextOf(source).Equals("as", StringComparison.OrdinalIgnoreCase))
            {
                reason = "WITH 子句缺少 AS，无法分批取数";
                return false;
            }

            i++;
            // CTE 主体括号
            if (i >= tokens.Count || !IsParen(tokens[i], source, '('))
            {
                reason = "WITH 子句缺少 CTE 主体括号，无法分批取数";
                return false;
            }

            if (!SkipBalancedParen(tokens, source, ref i))
            {
                reason = "WITH 子句括号未闭合，无法分批取数";
                return false;
            }

            // 逗号 → 下一个 CTE；否则结束 CTE 列表
            if (i < tokens.Count && IsPunctuation(tokens[i], source, ','))
            {
                i++;
                continue;
            }

            break;
        }

        for (; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == SqlTokenKind.Word)
            {
                mainVerb = tokens[i].TextOf(source);
                return true;
            }
        }

        reason = "WITH 之后解析不出主语句，无法分批取数";
        return false;
    }

    /// <summary>顶层出现 FOR UPDATE / FOR SHARE 即视为锁定子句。</summary>
    private static bool HasLockingClause(IReadOnlyList<SqlToken> tokens, string source)
    {
        var depth = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind == SqlTokenKind.Punctuation)
            {
                var ch = source[token.Start];
                if (ch == '(')
                {
                    depth++;
                }
                else if (ch == ')')
                {
                    depth--;
                }

                continue;
            }

            if (depth == 0 &&
                token.Kind == SqlTokenKind.Word &&
                token.TextOf(source).Equals("for", StringComparison.OrdinalIgnoreCase) &&
                i + 1 < tokens.Count &&
                tokens[i + 1].Kind == SqlTokenKind.Word)
            {
                var next = tokens[i + 1].TextOf(source);
                if (next.Equals("update", StringComparison.OrdinalIgnoreCase) ||
                    next.Equals("share", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>括号深度为 0 的位置出现 order by 才算顶层排序；子查询里的不算。</summary>
    private static bool HasTopLevelOrderBy(IReadOnlyList<SqlToken> tokens, string source)
    {
        var depth = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind == SqlTokenKind.Punctuation)
            {
                var ch = source[token.Start];
                if (ch == '(')
                {
                    depth++;
                }
                else if (ch == ')')
                {
                    depth--;
                }

                continue;
            }

            if (depth == 0 &&
                token.Kind == SqlTokenKind.Word &&
                token.TextOf(source).Equals("order", StringComparison.OrdinalIgnoreCase) &&
                i + 1 < tokens.Count &&
                tokens[i + 1].Kind == SqlTokenKind.Word &&
                tokens[i + 1].TextOf(source).Equals("by", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SkipBalancedParen(IReadOnlyList<SqlToken> tokens, string source, ref int index)
    {
        var depth = 0;
        while (index < tokens.Count)
        {
            var token = tokens[index];
            if (token.Kind == SqlTokenKind.Punctuation)
            {
                var ch = source[token.Start];
                if (ch == '(')
                {
                    depth++;
                }
                else if (ch == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        index++;
                        return true;
                    }
                }
            }

            index++;
        }

        return depth == 0;
    }

    private static bool IsParen(SqlToken token, string source, char ch) =>
        token.Kind == SqlTokenKind.Punctuation && source[token.Start] == ch;

    private static bool IsPunctuation(SqlToken token, string source, char ch) =>
        token.Kind == SqlTokenKind.Punctuation && source[token.Start] == ch;
}
