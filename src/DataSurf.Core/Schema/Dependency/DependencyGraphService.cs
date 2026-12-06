using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Dependency;

/// <summary>
/// 引用图装配：目录条目来自 <see cref="SchemaDependencies"/>；SQLite 与 MySQL 的
/// 视图 / 例程正文引用由本服务补扫（目录不暴露），只在已知名单内做词法匹配。
/// </summary>
public static class DependencyGraphService
{
    /// <summary>以种子对象为根构建双向引用图。</summary>
    public static async Task<DepGraph> BuildAsync(
        IDbSession session,
        DbObject seed,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(seed);

        var entries = new List<DependencyEntry>(await SchemaDependencies.LoadAsync(
            session, seed.Schema, seed.Name, seed.Kind, cancellationToken));

        switch (session.Dialect.Id)
        {
            case "sqlite":
                await SupplementSqliteAsync(session, seed, entries, cancellationToken);
                break;
            case "mysql":
                await SupplementMySqlAsync(session, seed, entries, cancellationToken);
                break;
        }

        return DepGraphBuilder.Build(seed, entries);
    }

    private static async Task SupplementSqliteAsync(
        IDbSession session,
        DbObject seed,
        List<DependencyEntry> entries,
        CancellationToken cancellationToken)
    {
        var objects = await ListObjectsAsync(session, seed.Schema, cancellationToken);
        var knownNames = objects.Select(static o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownKinds = objects.ToDictionary(o => o.Name, o => o.Kind, StringComparer.OrdinalIgnoreCase);

        QueryResult result;
        try
        {
            result = await session.ExecuteAsync(
                "select name, type, sql from sqlite_master where lower(sql) is not null",
                cancellationToken);
        }
        catch (ProviderException)
        {
            return;
        }

        string? seedSql = null;
        foreach (var row in result.Rows)
        {
            var name = Convert.ToString(row.ElementAtOrDefault(0)) ?? string.Empty;
            var type = Convert.ToString(row.ElementAtOrDefault(1)) ?? string.Empty;
            var sql = Convert.ToString(row.ElementAtOrDefault(2)) ?? string.Empty;
            if (name.Equals(seed.Name, StringComparison.OrdinalIgnoreCase))
            {
                seedSql = sql;
                continue;
            }

            var referenced = SqliteReferenceParser.Extract(sql, knownNames).ToList();
            if (referenced.Contains(seed.Name, StringComparer.OrdinalIgnoreCase))
            {
                entries.Add(new DependencyEntry("引用者", type, seed.Schema + "." + name, "sqlite_master.sql 解析"));
            }
        }

        if (!string.IsNullOrWhiteSpace(seedSql))
        {
            foreach (var referenced in SqliteReferenceParser.Extract(seedSql, knownNames))
            {
                if (!referenced.Equals(seed.Name, StringComparison.OrdinalIgnoreCase)
                    && knownKinds.TryGetValue(referenced, out var kind))
                {
                    entries.Add(new DependencyEntry("被引用", kind, seed.Schema + "." + referenced, "sqlite_master.sql 解析"));
                }
            }
        }
    }

    private static async Task SupplementMySqlAsync(
        IDbSession session,
        DbObject seed,
        List<DependencyEntry> entries,
        CancellationToken cancellationToken)
    {
        var objects = await ListObjectsAsync(session, seed.Schema, cancellationToken);
        var knownNames = objects.Select(static o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownKinds = objects.ToDictionary(o => o.Name, o => o.Kind, StringComparer.OrdinalIgnoreCase);

        var views = await RunTextCatalogAsync(session,
            "select table_name, view_definition from information_schema.views where table_schema = @p1",
            seed.Schema, cancellationToken);
        var routines = await RunTextCatalogAsync(session,
            "select routine_name, routine_definition from information_schema.routines where routine_schema = @p1",
            seed.Schema, cancellationToken);

        string? seedBody = null;
        foreach (var (name, body) in views.Concat(routines))
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                continue;
            }

            if (name.Equals(seed.Name, StringComparison.OrdinalIgnoreCase))
            {
                seedBody = body;
                continue;
            }

            var referenced = SqliteReferenceParser.Extract(body, knownNames).ToList();
            if (referenced.Contains(seed.Name, StringComparer.OrdinalIgnoreCase))
            {
                entries.Add(new DependencyEntry("引用者", "view", seed.Schema + "." + name, "视图定义解析"));
            }
        }

        if (!string.IsNullOrWhiteSpace(seedBody))
        {
            foreach (var referenced in SqliteReferenceParser.Extract(seedBody, knownNames))
            {
                if (!referenced.Equals(seed.Name, StringComparison.OrdinalIgnoreCase)
                    && knownKinds.TryGetValue(referenced, out var kind))
                {
                    entries.Add(new DependencyEntry("被引用", kind, seed.Schema + "." + referenced, "定义正文解析"));
                }
            }
        }
    }

    private static async Task<IReadOnlyList<DbObject>> ListObjectsAsync(
        IDbSession session,
        string container,
        CancellationToken cancellationToken)
    {
        try
        {
            return await session.GetObjectsAsync(container, cancellationToken);
        }
        catch (ProviderException)
        {
            return Array.Empty<DbObject>();
        }
    }

    private static async Task<List<(string Name, string Body)>> RunTextCatalogAsync(
        IDbSession session,
        string sql,
        string container,
        CancellationToken cancellationToken)
    {
        QueryResult result;
        try
        {
            result = await session.ExecuteWithParametersAsync(
                sql, new object?[] { container }, SqlParameterStyle.Named, cancellationToken);
        }
        catch (ProviderException)
        {
            return new List<(string, string)>();
        }

        var rows = new List<(string, string)>();
        foreach (var row in result.Rows)
        {
            var name = Convert.ToString(row.ElementAtOrDefault(0)) ?? string.Empty;
            var body = Convert.ToString(row.ElementAtOrDefault(1)) ?? string.Empty;
            rows.Add((name, body));
        }

        return rows;
    }
}
