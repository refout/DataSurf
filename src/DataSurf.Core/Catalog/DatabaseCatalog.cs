using DataSurf.Abstractions;

namespace DataSurf.Core.Catalog;

/// <summary>服务器目录条目。名称与详情都保留数据库原文，展示层只做筛选。</summary>
public sealed record CatalogItem(string Group, string Name, string Detail, string Extra = "");

/// <summary>
/// PostgreSQL 服务器目录快照：函数、设置、排序规则、类型。
/// 全部来自 pg_catalog，不维护本地清单，避免版本升级后目录漂移。
/// </summary>
public sealed class DatabaseCatalog
{
    private DatabaseCatalog(
        IReadOnlyList<CatalogItem> functions,
        IReadOnlyList<CatalogItem> settings,
        IReadOnlyList<CatalogItem> collations,
        IReadOnlyList<CatalogItem> types)
    {
        Functions = functions;
        Settings = settings;
        Collations = collations;
        Types = types;
    }

    /// <summary>pg_proc 中读到的函数与过程条目。</summary>
    public IReadOnlyList<CatalogItem> Functions { get; }

    /// <summary>pg_settings 中读到的服务器配置项。</summary>
    public IReadOnlyList<CatalogItem> Settings { get; }

    /// <summary>pg_collation 中读到的排序规则。</summary>
    public IReadOnlyList<CatalogItem> Collations { get; }

    /// <summary>pg_type 中读到的数据类型。</summary>
    public IReadOnlyList<CatalogItem> Types { get; }

    /// <summary>四类条目合计条数。</summary>
    public int Total => Functions.Count + Settings.Count + Collations.Count + Types.Count;

    /// <summary>
    /// 通过指定会话查询 pg_catalog，一次性读出函数、设置、排序规则与类型并组装成本快照。
    /// </summary>
    /// <param name="session">已连接的会话。</param>
    /// <param name="cancellationToken">取消查询的令牌。</param>
    /// <returns>填充完毕的服务器目录快照。</returns>
    public static async Task<DatabaseCatalog> LoadPostgresAsync(IDbSession session, CancellationToken cancellationToken)
    {
        var functions = await ReadAsync(session, FunctionsSql, cancellationToken);
        var settings = await ReadAsync(session, SettingsSql, cancellationToken);
        var collations = await ReadAsync(session, CollationsSql, cancellationToken);
        var types = await ReadAsync(session, TypesSql, cancellationToken);
        return new DatabaseCatalog(functions, settings, collations, types);
    }

    /// <summary>按名称、详情、额外信息做不区分大小写的包含匹配；空白查询返回全部。</summary>
    public static IReadOnlyList<CatalogItem> Filter(IReadOnlyList<CatalogItem> items, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return items;
        }

        var needle = query.Trim();
        return items
            .Where(item =>
                item.Name.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                item.Detail.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                item.Extra.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private static async Task<IReadOnlyList<CatalogItem>> ReadAsync(
        IDbSession session,
        string sql,
        CancellationToken cancellationToken)
    {
        var result = await session.ExecuteAsync(sql, cancellationToken);
        var items = new List<CatalogItem>(result.Rows.Count);
        foreach (var row in result.Rows)
        {
            items.Add(Map(row));
        }

        return items;
    }

    private static CatalogItem Map(object?[] row)
    {
        string Text(int index) => row.Length > index ? row[index]?.ToString() ?? string.Empty : string.Empty;
        return new CatalogItem(Text(0), Text(1), Text(2), Text(3));
    }

    private const string FunctionsSql =
        "select '函数' as grp, n.nspname || '.' || p.proname as name, " +
        "pg_get_function_identity_arguments(p.oid) || ' → ' || pg_get_function_result(p.oid) as detail, " +
        "l.lanname || ' · ' || case p.prokind when 'p' then '过程' when 'a' then '聚合' when 'w' then '窗口' else '函数' end as extra " +
        "from pg_proc p join pg_namespace n on n.oid = p.pronamespace " +
        "join pg_language l on l.oid = p.prolang order by n.nspname, p.proname";

    private const string SettingsSql =
        "select '设置' as grp, name, short_desc, " +
        "coalesce(nullif(setting, ''), '(空)') || coalesce(' ' || unit, '') || ' · ' || context || ' · ' || vartype || ' · 默认 ' || coalesce(boot_val, '') as extra " +
        "from pg_settings order by name";

    private const string CollationsSql =
        "select '排序规则' as grp, collname, " +
        "collprovider::text || ' · 编码 ' || collencoding || ' · LC_COLLATE ' || coalesce(collcollate, '') || ' · LC_CTYPE ' || coalesce(collctype, '') as detail, " +
        "(case collprovider when 'c' then 'libc' when 'i' then 'icu' when 'd' then '默认' else collprovider::text end) as extra " +
        "from pg_collation order by collname";

    private const string TypesSql =
        "select '类型' as grp, n.nspname || '.' || t.typname, " +
        "format_type(t.oid, null) || ' · 类别 ' || t.typcategory::text || ' · ' || " +
        "(case t.typtype when 'b' then '基础' when 'c' then '复合' when 'd' then '域' when 'e' then '枚举' when 'r' then '范围' when 'm' then '多范围' when 'p' then '伪类型' else t.typtype::text end) as detail, " +
        "coalesce(obj_description(t.oid, 'pg_type'), '') as extra " +
        "from pg_type t join pg_namespace n on n.oid = t.typnamespace order by n.nspname, t.typname";
}
