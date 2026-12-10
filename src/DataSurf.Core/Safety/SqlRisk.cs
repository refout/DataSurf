using DataSurf.Sql.Structure;

namespace DataSurf.Core.Safety;

/// <summary>语句危险等级。用于生产环境的写保护与执行前预检。</summary>
/// <summary>语句危险等级。用于生产环境的写保护与执行前预检。</summary>
public enum StatementRisk
{
    /// <summary>读语句或未纳入风险分类的语句。</summary>
    None,

    /// <summary>带条件的写语句，会改数据但有 where 限定。</summary>
    Guarded,

    /// <summary>不可逆的结构/权限变更，或无 where 命中全表的写语句。</summary>
    Destructive,
}

/// <summary>
/// 执行前的语句预检。规则只做到“确定能判”的程度：
/// 无 where 的 update/delete、truncate/drop/alter、权限变更。
/// 判断不了的（比如带 CTE 的写法）不在这里拦，交给数据库与只读兜底。
/// </summary>
public static class SqlRisk
{
    private static readonly HashSet<string> Destructive = new(StringComparer.OrdinalIgnoreCase)
    {
        "drop", "truncate", "alter", "grant", "revoke",
    };

    private static readonly HashSet<string> Guarded = new(StringComparer.OrdinalIgnoreCase)
    {
        "update", "delete",
    };

    private static readonly HashSet<string> Writes = new(StringComparer.OrdinalIgnoreCase)
    {
        "insert", "update", "delete", "merge", "truncate", "drop", "alter",
        "create", "grant", "revoke", "comment", "copy", "refresh",
    };

    /// <summary>是不是写语句；审计只对写留痕，读不进审计。</summary>
    public static bool IsWrite(string sql)
    {
        var tokens = SqlLexer.Tokenize(sql ?? string.Empty);
        foreach (var token in tokens)
        {
            if (token.Kind != SqlTokenKind.Word)
            {
                continue;
            }

            return Writes.Contains(token.TextOf(sql!));
        }

        return false;
    }

    /// <summary>
    /// 按语句首词与是否带 where 判定风险等级；判不准的写法不在这里拦截，交由数据库与只读兜底。
    /// </summary>
    /// <param name="sql">待预检语句。</param>
    /// <returns>风险等级与面向用户的原因；无风险时原因为空。</returns>
    public static (StatementRisk Risk, string? Reason) Classify(string sql)
    {
        var tokens = SqlLexer.Tokenize(sql ?? string.Empty)
            .Where(static token => token.Kind == SqlTokenKind.Word)
            .Select(token => token.TextOf(sql!))
            .ToArray();
        if (tokens.Length == 0)
        {
            return (StatementRisk.None, null);
        }

        var head = tokens[0];
        if (Destructive.Contains(head))
        {
            return (StatementRisk.Destructive, head.ToUpperInvariant() + " 会不可逆地改变结构或权限");
        }

        if (!Guarded.Contains(head))
        {
            return (StatementRisk.None, null);
        }

        var hasWhere = tokens.Any(static token => string.Equals(token, "where", StringComparison.OrdinalIgnoreCase));
        var hasFrom = head.Equals("delete", StringComparison.OrdinalIgnoreCase) &&
            tokens.Any(static token => string.Equals(token, "from", StringComparison.OrdinalIgnoreCase));
        if (!hasWhere)
        {
            return (StatementRisk.Destructive, head.ToUpperInvariant() + " 没有 where，会命中整张表" + (hasFrom ? string.Empty : "（或影响所有行）"));
        }

        return (StatementRisk.Guarded, head.ToUpperInvariant() + " 带条件，仍会改数据");
    }
}
