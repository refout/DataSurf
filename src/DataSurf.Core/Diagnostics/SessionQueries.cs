using DataSurf.Abstractions;

namespace DataSurf.Core.Diagnostics;

/// <summary>
/// 会话与锁的观察查询。这两块各库差异大，用 SQL 直接表达比再造一层接口划算：
/// 目前只给 PostgreSQL 版本，其它 provider 明确返回“没有这项能力”。
/// </summary>
public static class SessionQueries
{
    public const string PostgresSessions = """
        select pid,
               usename,
               datname,
               state,
               wait_event_type,
               wait_event,
               now() - query_start as running_for,
               left(query, 120) as query
        from pg_stat_activity
        where backend_type = 'client backend'
        order by query_start nulls last
        """;

    public const string PostgresLocks = """
        select a.pid,
               a.usename,
               a.datname,
               l.locktype,
               l.mode,
               l.granted,
               c.relname,
               left(a.query, 120) as query
        from pg_locks l
        join pg_stat_activity a on a.pid = l.pid
        left join pg_class c on c.oid = l.relation
        where a.pid <> pg_backend_pid()
        order by l.granted, a.pid
        """;

    public static string? Sessions(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => PostgresSessions,
        _ => null,
    };

    public static string? Locks(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => PostgresLocks,
        _ => null,
    };

    public static string Unsupported(string providerId, string what) =>
        providerId + " 没有暴露" + what + "的视图；目前只有 PostgreSQL 实现";
}
