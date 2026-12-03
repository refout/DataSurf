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
               left(query, 120) as query,
               pid = pg_backend_pid() as is_self
        from pg_stat_activity
        where backend_type = 'client backend'
        order by query_start nulls last
        """;

    public const string PostgresLocks = """
        select blocker.pid as blocker_pid,
               blocker.usename as blocker_user,
               blocked.pid as blocked_pid,
               blocked.usename as blocked_user,
               blocked.datname,
               l.locktype,
               l.mode,
               left(blocker.query, 120) as blocker_query,
               left(blocked.query, 120) as blocked_query,
               blocked.state
        from pg_stat_activity blocked
        cross join lateral unnest(pg_blocking_pids(blocked.pid)) as bp(pid)
        join pg_stat_activity blocker on blocker.pid = bp.pid
        left join pg_locks l on l.pid = blocked.pid and not l.granted
        where blocked.pid <> pg_backend_pid()
        order by blocked.query_start nulls last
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
