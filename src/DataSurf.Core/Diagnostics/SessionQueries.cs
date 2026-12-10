namespace DataSurf.Core.Diagnostics;

/// <summary>
/// 会话与锁的观察查询。这两块各库差异大，用 SQL 直接表达比再造一层接口划算：
/// 仅提供 PostgreSQL 版本，其它 provider 明确返回“没有这项能力”。
/// </summary>
public static class SessionQueries
{
    /// <summary>PostgreSQL 客户端会话及其等待事件、运行时长与语句片段查询语句。</summary>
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

    /// <summary>PostgreSQL 阻塞者与被阻塞会话的等待链查询语句。</summary>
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

    /// <summary>返回指定方言的会话观察查询；非 PostgreSQL 返回 <see langword="null"/>。</summary>
    /// <param name="providerId">提供方标识。</param>
    /// <returns>会话查询语句；方言不支持时为空。</returns>
    public static string? Sessions(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => PostgresSessions,
        _ => null,
    };

    /// <summary>返回指定方言的锁等待链观察查询；非 PostgreSQL 返回 <see langword="null"/>。</summary>
    /// <param name="providerId">提供方标识。</param>
    /// <returns>锁查询语句；方言不支持时为空。</returns>
    public static string? Locks(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => PostgresLocks,
        _ => null,
    };

    /// <summary>生成方言不支持某类观察能力时的提示文案。</summary>
    /// <param name="providerId">提供方标识。</param>
    /// <param name="what">缺失能力的名称，如会话、锁。</param>
    /// <returns>面向界面的不支持说明。</returns>
    public static string Unsupported(string providerId, string what) =>
        providerId + " 没有暴露" + what + "的视图；目前只有 PostgreSQL 实现";
}
