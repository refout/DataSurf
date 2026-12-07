using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Model;

/// <summary>
/// 对象服务器定义（DDL）的补充目录查询。会话契约的 <see cref="IDbSession.GetObjectDefinitionAsync"/>
/// 先取视图、触发器、类型等原文；这里按方言补齐例程与索引的目录 SQL，正文仍由会话执行返回，
/// 不在桌面层拼任何方言目录函数名。
/// </summary>
public static class SchemaDefinition
{
    /// <summary>该方言是否提供例程（函数/过程）定义的目录查询。</summary>
    public static bool SupportsRoutineDefinition(ISqlDialect dialect) =>
        dialect.Id is "postgres" or "mysql" or "sqlserver";

    /// <summary>该方言是否提供索引定义的目录查询。</summary>
    public static bool SupportsIndexDefinition(ISqlDialect dialect) =>
        dialect.Id is "postgres";

    /// <summary>
    /// 取例程定义的目录 SQL；方言不支持时返回 null，调用方不得拿别的库目录去试。
    /// </summary>
    /// <param name="dialect">当前会话方言。</param>
    /// <param name="schema">模式（容器）名。</param>
    /// <param name="routineName">例程名。</param>
    /// <param name="kind">function 或 procedure，MySQL 据此选 SHOW CREATE 变体。</param>
    /// <returns>可执行的目录查询；不支持时为 null。</returns>
    public static string? RoutineDefinitionSql(ISqlDialect dialect, string schema, string routineName, string kind)
    {
        return dialect.Id switch
        {
            "postgres" => PostgresRoutineDefinitionSql(schema, routineName),
            "mysql" => MySqlShowCreateRoutine(kind, schema, routineName),
            "sqlserver" => SqlServerRoutineDefinitionSql(schema, routineName),
            _ => null,
        };
    }

    /// <summary>
    /// 取索引定义的目录 SQL；方言不支持时返回 null。
    /// </summary>
    /// <param name="dialect">当前会话方言。</param>
    /// <param name="schema">模式（容器）名。</param>
    /// <param name="indexName">索引名。</param>
    /// <returns>可执行的目录查询；不支持时为 null。</returns>
    public static string? IndexDefinitionSql(ISqlDialect dialect, string schema, string indexName)
    {
        return dialect.Id switch
        {
            "postgres" => PostgresIndexDefinitionSql(schema, indexName),
            _ => null,
        };
    }

    /// <summary>
    /// 取对象 DDL：先走 provider 的服务器定义，缺例程/索引时用方言目录查询补齐；
    /// 都取不到返回 null，由界面如实提示"没有可读的定义"，不返回假 SQL。
    /// </summary>
    /// <param name="session">当前会话。</param>
    /// <param name="container">对象所在容器。</param>
    /// <param name="name">对象名。</param>
    /// <param name="kind">对象类型（table/view/function/procedure/trigger/index 等）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>服务器原文或补齐后的定义；取不到为 null。</returns>
    public static async Task<string?> GetAsync(
        IDbSession session,
        string container,
        string name,
        string kind,
        CancellationToken cancellationToken)
    {
        string? definition = null;
        try
        {
            definition = await session.GetObjectDefinitionAsync(container, name, cancellationToken);
        }
        catch (ProviderException)
        {
            definition = null;
        }

        if (!string.IsNullOrWhiteSpace(definition))
        {
            return definition;
        }

        var isRoutine = kind.Equals("function", StringComparison.OrdinalIgnoreCase)
                        || kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
        if (isRoutine)
        {
            var sql = RoutineDefinitionSql(session.Dialect, container, name, kind);
            if (sql is null)
            {
                return null;
            }

            var result = await RunCatalogAsync(session, sql, container, name, cancellationToken);
            return ExtractScalar(result);
        }

        if (kind.Equals("index", StringComparison.OrdinalIgnoreCase))
        {
            var sql = IndexDefinitionSql(session.Dialect, container, name);
            if (sql is null)
            {
                return null;
            }

            var result = await RunCatalogAsync(session, sql, container, name, cancellationToken);
            return ExtractScalar(result);
        }

        return null;
    }

    /// <summary>PG：pg_get_functiondef 还原函数/过程完整定义。</summary>
    internal static string PostgresRoutineDefinitionSql(string schema, string routineName) =>
        """
        select pg_get_functiondef(p.oid)
        from pg_proc p
        join pg_namespace n on n.oid = p.pronamespace
        where n.nspname = @p1
          and p.proname = @p2
        """;

    /// <summary>PG：pg_get_indexdef 还原索引定义。</summary>
    internal static string PostgresIndexDefinitionSql(string schema, string indexName) =>
        """
        select pg_get_indexdef(ix.indexrelid)
        from pg_index ix
        join pg_class i on i.oid = ix.indexrelid
        join pg_namespace n on n.oid = i.relnamespace
        where n.nspname = @p1
          and i.relname = @p2
        """;

    /// <summary>MySQL：SHOW CREATE FUNCTION / PROCEDURE 取服务器原文例程 DDL。</summary>
    internal static string MySqlShowCreateRoutine(string kind, string schema, string routineName)
    {
        var keyword = kind.Equals("procedure", StringComparison.OrdinalIgnoreCase) ? "procedure" : "function";
        return "show create " + keyword + " " + QuoteIdentifier(schema) + "." + QuoteIdentifier(routineName);
    }

    /// <summary>SQL Server：OBJECT_DEFINITION 之外的 sp_helptext 等价路径，按列序号拼回正文。</summary>
    internal static string SqlServerRoutineDefinitionSql(string schema, string routineName) =>
        """
        select c.text
        from syscomments c
        join sys.objects o on o.object_id = c.id
        join sys.schemas s on s.schema_id = o.schema_id
        where s.name = @p1
          and o.name = @p2
        order by c.colid
        """;

    private static Task<QueryResult> RunCatalogAsync(
        IDbSession session,
        string sql,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        // PG 与 SQL Server 的目录查询走命名参数；MySQL 的 SHOW CREATE 不接受占位符，直接发原文。
        var parameterized = session.Dialect.Id is "postgres" or "sqlserver";
        return parameterized
            ? session.ExecuteWithParametersAsync(
                sql,
                new object?[] { container, name },
                SqlParameterStyle.Named,
                cancellationToken)
            : session.ExecuteAsync(sql, cancellationToken);
    }

    private static string? ExtractScalar(QueryResult result)
    {
        if (result.Rows.Count == 0 || result.Rows[0].Length == 0)
        {
            return null;
        }

        var index = ChooseDefinitionColumn(result);
        var value = result.Rows[0][index];
        if (value is not string body || body.Length == 0)
        {
            return null;
        }

        return body.Trim();
    }

    /// <summary>
    /// MySQL 的 SHOW CREATE 结果有多列（Function、sql_mode、Create Function…），
    /// 定义正文在表头含 Create 的那一列；单列结果直接取第一列。
    /// </summary>
    private static int ChooseDefinitionColumn(QueryResult result)
    {
        if (result.Columns.Count <= 1)
        {
            return 0;
        }

        for (var i = 0; i < result.Columns.Count; i++)
        {
            if (result.Columns[i].Name.Contains("Create", StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return 0;
    }

    private static string QuoteIdentifier(string identifier) =>
        "`" + identifier.Replace("`", "``", StringComparison.Ordinal) + "`";
}
