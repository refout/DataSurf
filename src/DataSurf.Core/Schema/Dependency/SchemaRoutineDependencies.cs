using System.Text.RegularExpressions;
using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Dependency;

/// <summary>
/// 例程（函数 / 存储过程）的双向依赖：以当前例程为根，向上是调用它的例程，
/// 向下是它调用的例程。关系库没有面向对象的方法重写链，层次视图落到例程调用树上。
/// </summary>
public static class SchemaRoutineDependencies
{
    private static readonly Regex WordToken = new("[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Compiled);

    /// <summary>
    /// 按方言解析例程依赖。PG 走 <c>pg_proc/pg_depend</c>；MySQL 读
    /// <c>information_schema.ROUTINES</c> 的定义体做名称匹配；MSSQL 走
    /// <c>sys.sql_expression_dependencies</c>，并用 <c>sys.sql_modules</c> 定义体补扫。
    /// </summary>
    public static async Task<IReadOnlyList<DependencyEntry>> LoadAsync(
        IDbSession session,
        string container,
        string name,
        string kind,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Dialect.Id switch
        {
            "postgres" => await LoadPostgresAsync(session, container, name, cancellationToken),
            "mysql" => await LoadMySqlAsync(session, container, name, cancellationToken),
            "sqlserver" => await LoadSqlServerAsync(session, container, name, cancellationToken),
            _ => Array.Empty<DependencyEntry>(),
        };
    }

    /// <summary>是否为函数 / 过程类例程节点。</summary>
    public static bool IsRoutineKind(string? kind) =>
        string.Equals(kind, "function", StringComparison.OrdinalIgnoreCase)
        || string.Equals(kind, "procedure", StringComparison.OrdinalIgnoreCase);

    private static async Task<IReadOnlyList<DependencyEntry>> LoadPostgresAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        const string referencingSql = """
            select case when p2.prokind = 'p' then 'procedure' else 'function' end as kind,
                   n2.nspname || '.' || p2.proname as display
            from pg_depend d
            join pg_proc p1 on p1.oid = d.refobjid
            join pg_namespace n1 on n1.oid = p1.pronamespace
            join pg_proc p2 on p2.oid = d.objid
            join pg_namespace n2 on n2.oid = p2.pronamespace
            where n1.nspname = @p1 and p1.proname = @p2
            """;
        const string referencedSql = """
            select case when p2.prokind = 'p' then 'procedure' else 'function' end as kind,
                   n2.nspname || '.' || p2.proname as display
            from pg_depend d
            join pg_proc p1 on p1.oid = d.objid
            join pg_namespace n1 on n1.oid = p1.pronamespace
            join pg_proc p2 on p2.oid = d.refobjid
            join pg_namespace n2 on n2.oid = p2.pronamespace
            where n1.nspname = @p1 and p1.proname = @p2
            """;

        var referencing = await QueryEntriesAsync(
            session, referencingSql, container, name, "引用者", cancellationToken);
        var referenced = await QueryEntriesAsync(
            session, referencedSql, container, name, "被引用", cancellationToken);
        return Merge(referencing, referenced);
    }

    private static async Task<IReadOnlyList<DependencyEntry>> LoadMySqlAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        const string targetSql = """
            select routine_definition
            from information_schema.routines
            where routine_schema = @p1 and routine_name = @p2
            """;
        const string allSql = """
            select routine_name, routine_type, routine_definition
            from information_schema.routines
            where routine_schema = @p1
            """;

        var targetResult = await session.ExecuteWithParametersAsync(
            targetSql, new object?[] { container, name }, SqlParameterStyle.Named, cancellationToken);
        var targetBody = targetResult.Rows.Count > 0 && targetResult.Rows[0].Length > 0
            ? Convert.ToString(targetResult.Rows[0][0]) ?? string.Empty
            : string.Empty;

        var allResult = await session.ExecuteWithParametersAsync(
            allSql, new object?[] { container }, SqlParameterStyle.Named, cancellationToken);
        var candidates = new List<RoutineCandidate>();
        foreach (var row in allResult.Rows)
        {
            var candidateName = row.Length > 0 ? Convert.ToString(row[0]) ?? string.Empty : string.Empty;
            var candidateType = row.Length > 1 ? Convert.ToString(row[1]) ?? string.Empty : string.Empty;
            var candidateBody = row.Length > 2 ? Convert.ToString(row[2]) ?? string.Empty : string.Empty;
            if (!string.IsNullOrEmpty(candidateName)
                && !candidateName.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(new RoutineCandidate(candidateName, NormalizeMySqlKind(candidateType), candidateBody));
            }
        }

        var entries = new List<DependencyEntry>();
        foreach (RoutineCandidate candidate in candidates)
        {
            var qualified = container + "." + candidate.Name;
            if (BodyMentions(targetBody, candidate.Name))
            {
                entries.Add(new DependencyEntry("被引用", candidate.Kind, qualified, "定义体引用"));
            }

            if (BodyMentions(candidate.Body, name))
            {
                entries.Add(new DependencyEntry("引用者", candidate.Kind, qualified, "定义体引用"));
            }
        }

        return entries.Distinct().ToList();
    }

    private static async Task<IReadOnlyList<DependencyEntry>> LoadSqlServerAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        const string referencingSql = """
            select o.type_desc, s.name + '.' + o.name
            from sys.sql_expression_dependencies d
            join sys.objects o on o.object_id = d.referencing_id
            join sys.schemas s on s.schema_id = o.schema_id
            where d.referenced_schema_name = @p1 and d.referenced_entity_name = @p2
              and o.type in ('P', 'FN', 'IF', 'TF')
            """;
        const string referencedSql = """
            select o.type_desc, s.name + '.' + o.name
            from sys.sql_expression_dependencies d
            join sys.objects o on o.object_id = d.referenced_id
            join sys.schemas s on s.schema_id = o.schema_id
            where d.referencing_id = object_id(@p1 + '.' + @p2)
              and o.type in ('P', 'FN', 'IF', 'TF')
            """;
        const string modulesSql = """
            select o.name, m.definition
            from sys.sql_modules m
            join sys.objects o on o.object_id = m.object_id
            join sys.schemas s on s.schema_id = o.schema_id
            where s.name = @p1 and o.type in ('P', 'FN', 'IF', 'TF')
            """;

        var referencing = await QueryEntriesAsync(
            session, referencingSql, container, name, "引用者", cancellationToken);
        var referenced = await QueryEntriesAsync(
            session, referencedSql, container, name, "被引用", cancellationToken);

        var moduleResult = await session.ExecuteWithParametersAsync(
            modulesSql, new object?[] { container }, SqlParameterStyle.Named, cancellationToken);
        var targetBody = string.Empty;
        var others = new List<RoutineCandidate>();
        foreach (var row in moduleResult.Rows)
        {
            var candidateName = row.Length > 0 ? Convert.ToString(row[0]) ?? string.Empty : string.Empty;
            var candidateBody = row.Length > 1 ? Convert.ToString(row[1]) ?? string.Empty : string.Empty;
            if (candidateName.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                targetBody = candidateBody;
            }
            else if (!string.IsNullOrEmpty(candidateName))
            {
                others.Add(new RoutineCandidate(candidateName, "procedure", candidateBody));
            }
        }

        var supplement = new List<DependencyEntry>();
        foreach (RoutineCandidate candidate in others)
        {
            var qualified = container + "." + candidate.Name;
            if (BodyMentions(targetBody, candidate.Name))
            {
                supplement.Add(new DependencyEntry("被引用", candidate.Kind, qualified, "定义体补扫"));
            }

            if (BodyMentions(candidate.Body, name))
            {
                supplement.Add(new DependencyEntry("引用者", candidate.Kind, qualified, "定义体补扫"));
            }
        }

        return Merge(Merge(referencing, referenced), supplement);
    }

    private static async Task<IReadOnlyList<DependencyEntry>> QueryEntriesAsync(
        IDbSession session,
        string sql,
        string container,
        string name,
        string direction,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await session.ExecuteWithParametersAsync(
                sql, new object?[] { container, name }, SqlParameterStyle.Named, cancellationToken);
            var entries = new List<DependencyEntry>();
            foreach (var row in result.Rows)
            {
                var kind = row.Length > 0 ? Convert.ToString(row[0]) ?? string.Empty : string.Empty;
                var display = row.Length > 1 ? Convert.ToString(row[1]) ?? string.Empty : string.Empty;
                if (!string.IsNullOrWhiteSpace(display))
                {
                    entries.Add(new DependencyEntry(direction, kind, display, "目录依赖"));
                }
            }

            return entries;
        }
        catch (ProviderException)
        {
            // 方言目录视图不可用时按零命中处理，层次窗仍能打开。
            return Array.Empty<DependencyEntry>();
        }
    }

    private static IReadOnlyList<DependencyEntry> Merge(
        IReadOnlyList<DependencyEntry> first,
        IReadOnlyList<DependencyEntry> second) =>
        first.Concat(second).Distinct().ToList();

    private static bool BodyMentions(string body, string targetName)
    {
        if (string.IsNullOrWhiteSpace(body) || string.IsNullOrWhiteSpace(targetName))
        {
            return false;
        }

        foreach (Match match in WordToken.Matches(body))
        {
            if (match.Value.Equals(targetName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizeMySqlKind(string routineType) =>
        string.Equals(routineType, "FUNCTION", StringComparison.OrdinalIgnoreCase) ? "function" : "procedure";

    private sealed record RoutineCandidate(string Name, string Kind, string Body);
}
