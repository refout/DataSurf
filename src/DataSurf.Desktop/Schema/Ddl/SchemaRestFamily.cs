using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Ddl;
/// <summary>
/// 对象家族（相关对象）查询：被哪些视图引用、被哪些外键引用。
/// 树菜单“相关对象（家族）”与详情面板“依赖”页共用同一份目录 SQL，避免两处口径漂移。
/// </summary>
internal static class SchemaRestFamily
{
    /// <summary>加载引用当前对象的视图与外键；方言不支持目录查询时返回空列表，不抛错。</summary>
    public static async Task<IReadOnlyList<(string Kind, string Name)>> LoadAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        if (!ReferencingRows.SupportsCatalog(session.Dialect))
        {
            return Array.Empty<(string Kind, string Name)>();
        }

        var result = await session.ExecuteWithParametersAsync(
            """
            select distinct vn.nspname || '.' || v.relname, '视图'
            from pg_depend d
            join pg_rewrite r on r.oid = d.objid
            join pg_class v on v.oid = r.ev_class
            join pg_namespace vn on vn.oid = v.relnamespace
            where d.refobjid = to_regclass(format('%I.%I', @p1, @p2))
              and v.oid <> d.refobjid
            union all
            select fn.nspname || '.' || t.relname, '外键'
            from pg_constraint f
            join pg_class t on t.oid = f.conrelid
            join pg_namespace fn on fn.oid = t.relnamespace
            where f.contype = 'f'
              and f.confrelid = to_regclass(format('%I.%I', @p1, @p2))
            order by 2, 1
            """,
            new object?[] { container, name },
            SqlParameterStyle.Named,
            cancellationToken);

        return result.Rows
            .Select(static row => (
                Kind: Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty,
                Name: Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty))
            .ToArray();
    }
}
