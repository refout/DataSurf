using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Dependency;

/// <summary>一条依赖关系：方向、对方类型、限定名与补充说明。</summary>
public sealed record DependencyEntry(string Direction, string Kind, string QualifiedName, string Detail);

/// <summary>
/// 对象依赖与引用关系查询。结果全部来自真实系统目录：
/// PG 走 pg_depend / pg_rewrite / pg_proc，SQL Server 走 sys.sql_expression_dependencies，
/// MySQL 走 information_schema 外键；目录不覆盖的关系返回空集，不编造。
/// </summary>
public static class SchemaDependencies
{
    /// <summary>该方言是否提供依赖目录查询；其余方言调用方直接展示"不支持"。</summary>
    public static bool SupportsCatalog(ISqlDialect dialect) =>
        dialect.Id is "postgres" or "sqlserver" or "mysql";

    /// <summary>
    /// 加载引用当前对象的对象（引用者）与当前对象引用的对象（被引用）。
    /// </summary>
    /// <param name="session">当前会话。</param>
    /// <param name="container">对象所在容器。</param>
    /// <param name="name">对象名。</param>
    /// <param name="kind">对象类型。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>依赖条目列表；目录不支持或查不到时为空列表。</returns>
    public static async Task<IReadOnlyList<DependencyEntry>> LoadAsync(
        IDbSession session,
        string container,
        string name,
        string kind,
        CancellationToken cancellationToken)
    {
        if (!SupportsCatalog(session.Dialect))
        {
            return Array.Empty<DependencyEntry>();
        }

        return session.Dialect.Id switch
        {
            "postgres" => await LoadPostgresAsync(session, container, name, cancellationToken),
            "sqlserver" => await LoadSqlServerAsync(session, container, name, cancellationToken),
            "mysql" => await LoadMySqlAsync(session, container, name, cancellationToken),
            _ => Array.Empty<DependencyEntry>(),
        };
    }

    private static async Task<IReadOnlyList<DependencyEntry>> LoadPostgresAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        var entries = new List<DependencyEntry>();

        var referencing = await session.ExecuteWithParametersAsync(
            PostgresReferencingSql,
            new object?[] { container, name },
            SqlParameterStyle.Named,
            cancellationToken);
        foreach (var row in referencing.Rows)
        {
            var kind = Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty;
            var qualified = Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty;
            entries.Add(new DependencyEntry("引用者", kind, qualified, string.Empty));
        }

        var referenced = await session.ExecuteWithParametersAsync(
            PostgresReferencedSql,
            new object?[] { container, name },
            SqlParameterStyle.Named,
            cancellationToken);
        foreach (var row in referenced.Rows)
        {
            var kind = Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty;
            var qualified = Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty;
            entries.Add(new DependencyEntry("被引用", kind, qualified, string.Empty));
        }

        return entries.Distinct().ToList();
    }

    private static async Task<IReadOnlyList<DependencyEntry>> LoadSqlServerAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        var entries = new List<DependencyEntry>();

        var referencing = await session.ExecuteWithParametersAsync(
            SqlServerReferencingSql,
            new object?[] { container, name },
            SqlParameterStyle.Named,
            cancellationToken);
        foreach (var row in referencing.Rows)
        {
            var kind = Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty;
            var qualified = Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty;
            entries.Add(new DependencyEntry("引用者", kind, qualified, string.Empty));
        }

        var referenced = await session.ExecuteWithParametersAsync(
            SqlServerReferencedSql,
            new object?[] { container, name },
            SqlParameterStyle.Named,
            cancellationToken);
        foreach (var row in referenced.Rows)
        {
            var kind = Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty;
            var qualified = Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty;
            entries.Add(new DependencyEntry("被引用", kind, qualified, string.Empty));
        }

        return entries.Distinct().ToList();
    }

    private static async Task<IReadOnlyList<DependencyEntry>> LoadMySqlAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        var entries = new List<DependencyEntry>();
        var referencing = await session.ExecuteWithParametersAsync(
            MySqlReferencingForeignKeySql,
            new object?[] { container, name },
            SqlParameterStyle.Named,
            cancellationToken);
        foreach (var row in referencing.Rows)
        {
            var constraint = Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty;
            var schema = Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty;
            var table = Convert.ToString(row.Length > 2 ? row[2] : null) ?? string.Empty;
            entries.Add(new DependencyEntry("引用者", "外键", schema + "." + table, constraint));
        }

        // MySQL 目录不暴露视图/例程正文里的表引用，被引用方向如实留空，不解析正文猜。
        return entries.Distinct().ToList();
    }

    /// <summary>PG：哪些视图、例程依赖目标表/视图。</summary>
    public const string PostgresReferencingSql = """
        select 'view' as kind, n.nspname || '.' || c.relname as object
        from pg_depend d
        join pg_rewrite r on r.oid = d.objid
        join pg_class c on c.oid = r.ev_class
        join pg_namespace n on n.oid = c.relnamespace
        where d.classid = 'pg_rewrite'::regclass
          and d.refobjid = to_regclass(format('%I.%I', @p1, @p2))
          and c.relkind in ('v', 'm')
        union
        select 'routine', n.nspname || '.' || p.proname
        from pg_depend d
        join pg_proc p on p.oid = d.objid
        join pg_namespace n on n.oid = p.pronamespace
        where d.classid = 'pg_proc'::regclass
          and d.refobjid = to_regclass(format('%I.%I', @p1, @p2))
        order by 1, 2
        """;

    /// <summary>PG：目标视图/例程依赖哪些表与视图。</summary>
    public const string PostgresReferencedSql = """
        select case c.relkind when 'v' then 'view' when 'm' then 'view' else 'table' end as kind,
               fn.nspname || '.' || c.relname as object
        from pg_depend d
        join pg_class c on c.oid = d.refobjid
        join pg_namespace fn on fn.oid = c.relnamespace
        where d.objid in (
            select r.oid
            from pg_rewrite r
            where r.ev_class = to_regclass(format('%I.%I', @p1, @p2))
            union
            select p.oid
            from pg_proc p
            join pg_namespace n on n.oid = p.pronamespace
            where n.nspname = @p1
              and p.proname = @p2
        )
        and c.relkind in ('r', 'p', 'v', 'm')
        order by 1, 2
        """;

    /// <summary>SQL Server：哪些对象的表达式引用了目标对象。</summary>
    public const string SqlServerReferencingSql = """
        select o.type_desc, s.name + '.' + o.name
        from sys.sql_expression_dependencies d
        join sys.objects o on o.object_id = d.referencing_id
        join sys.schemas s on s.schema_id = o.schema_id
        where d.referenced_schema_name = @p1
          and d.referenced_entity_name = @p2
        """;

    /// <summary>SQL Server：目标对象的表达式引用了哪些对象。</summary>
    public const string SqlServerReferencedSql = """
        select o.type_desc, s.name + '.' + o.name
        from sys.sql_expression_dependencies d
        join sys.objects o on o.object_id = d.referenced_id
        join sys.schemas s on s.schema_id = o.schema_id
        where d.referencing_id = object_id(@p1 + '.' + @p2)
        """;

    /// <summary>MySQL：哪些子表的外键指向目标表。</summary>
    public const string MySqlReferencingForeignKeySql = """
        select distinct kcu.constraint_name, kcu.table_schema, kcu.table_name
        from information_schema.key_column_usage kcu
        where kcu.referenced_table_schema = @p1
          and kcu.referenced_table_name = @p2
        """;
}
