using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Usage;

/// <summary>一条跨对象全文检索命中：对象名、所在容器、类型与定义文本片段。</summary>
public sealed record DefinitionSearchHit(string Schema, string Name, string Kind, string Snippet);

/// <summary>
/// 跨对象全文检索：在对象名与服务器定义文本（函数/过程体、视图定义、模块正文）里
/// 按关键词检索。三方言各走自己的系统目录，SQL 只出现在本层，界面层只消费命中列表。
/// </summary>
public static class DefinitionSearch
{
    /// <summary>检索关键词为空时直接返回空列表，不打目录查询。</summary>
    public static async Task<IReadOnlyList<DefinitionSearchHit>> SearchAsync(
        IDbSession session,
        string keyword,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return Array.Empty<DefinitionSearchHit>();
        }

        var query = BuildQuery(session.Descriptor.Id, keyword);
        if (query is null)
        {
            return Array.Empty<DefinitionSearchHit>();
        }

        QueryResult result;
        try
        {
            result = await session.ExecuteAsync(query, cancellationToken);
        }
        catch (ProviderException)
        {
            return Array.Empty<DefinitionSearchHit>();
        }

        var hits = new List<DefinitionSearchHit>(result.Rows.Count);
        foreach (var row in result.Rows)
        {
            var schema = Convert.ToString(row.ElementAtOrDefault(0)) ?? string.Empty;
            var name = Convert.ToString(row.ElementAtOrDefault(1)) ?? string.Empty;
            var kind = Convert.ToString(row.ElementAtOrDefault(2)) ?? string.Empty;
            var snippet = Convert.ToString(row.ElementAtOrDefault(3)) ?? string.Empty;
            if (name.Length == 0)
            {
                continue;
            }

            hits.Add(new DefinitionSearchHit(schema, name, kind, snippet));
        }

        return hits;
    }

    /// <summary>按方言构造检索语句；不支持定义目录的方言返回 null。测试用它核对目录出处。</summary>
    public static string? BuildQuery(string providerId, string keyword)
    {
        var like = LikeLiteral(keyword);
        return providerId?.ToLowerInvariant() switch
        {
            "postgres" => $@"
                select n.nspname as schema_name,
                       p.proname as object_name,
                       case p.prokind when 'p' then 'procedure' else 'function' end as kind,
                       left(coalesce(p.prosrc, ''), 240) as snippet
                from pg_proc p
                join pg_namespace n on n.oid = p.pronamespace
                where n.nspname not in ('pg_catalog', 'information_schema')
                  and (p.prosrc ilike {like} or p.proname ilike {like})
                union all
                select v.schemaname, v.viewname, 'view', left(coalesce(v.definition, ''), 240)
                from pg_views v
                where v.schemaname not in ('pg_catalog', 'information_schema')
                  and (v.definition ilike {like} or v.viewname ilike {like})
                order by 1, 2",
            "mysql" => $@"
                select routine_schema as schema_name,
                       routine_name as object_name,
                       lower(routine_type) as kind,
                       left(coalesce(routine_definition, ''), 240) as snippet
                from information_schema.routines
                where routine_schema not in ('information_schema', 'mysql', 'performance_schema', 'sys')
                  and (routine_definition like {like} or routine_name like {like})
                union all
                select table_schema, table_name, 'view', left(coalesce(view_definition, ''), 240)
                from information_schema.views
                where table_schema not in ('information_schema', 'mysql', 'performance_schema', 'sys')
                  and (view_definition like {like} or table_name like {like})
                order by 1, 2",
            "sqlserver" or "mssql" => $@"
                select s.name as schema_name,
                       o.name as object_name,
                       lower(o.type_desc) as kind,
                       left(coalesce(convert(nvarchar(max), m.definition), ''), 240) as snippet
                from sys.sql_modules m
                join sys.objects o on o.object_id = m.object_id
                join sys.schemas s on s.schema_id = o.schema_id
                where o.type in ('V', 'P', 'FN', 'IF', 'TF', 'TR')
                  and (m.definition like {like} or o.name like {like})
                order by 1, 2",
            "sqlite" => $@"
                select 'main' as schema_name,
                       name as object_name,
                       'view' as kind,
                       substr(coalesce(sql, ''), 1, 240) as snippet
                from sqlite_master
                where type = 'view'
                  and (sql like {like} or name like {like})
                order by 1, 2",
            _ => null,
        };
    }

    /// <summary>把关键词包成 LIKE 字面量：单引号翻倍，两端补 % 做子串匹配。</summary>
    public static string LikeLiteral(string keyword)
    {
        var escaped = keyword.Replace("'", "''", StringComparison.Ordinal);
        return "'%" + escaped + "%'";
    }
}
