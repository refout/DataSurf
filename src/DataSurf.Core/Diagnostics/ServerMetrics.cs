using DataSurf.Abstractions;

namespace DataSurf.Core.Diagnostics;

/// <summary>一条指标：标题、取数 SQL、来源说明；不支持时给原因而不是 0。</summary>
public sealed record MetricDefinition(string Key, string Label, string Sql, string Source);

/// <summary>单个库的状态采集清单。只列该库真有的系统视图，缺的一律说明原因。</summary>
public sealed record MetricSet(IReadOnlyList<MetricDefinition> Metrics, string? UnsupportedReason)
{
    /// <summary>该库是否真有可采集的指标清单；为 false 时看 <see cref="UnsupportedReason"/>。</summary>
    public bool Supported => Metrics.Count > 0;
}

/// <summary>按数据库方言组装服务器状态指标清单，并给出不支持时的原因。</summary>
public static class ServerMetrics
{
    /// <summary>PostgreSQL 版本号查询语句。</summary>
    public const string PostgresVersion = """
        select version()
        """;

    /// <summary>PostgreSQL 主进程启动至今运行时长查询语句。</summary>
    public const string PostgresUptime = """
        select date_trunc('second', now() - pg_postmaster_start_time())::text
        """;

    /// <summary>PostgreSQL 当前活跃、空闲客户端连接数与连接上限查询语句。</summary>
    public const string PostgresConnections = """
        select count(*) filter (where state = 'active') as active,
               count(*) filter (where state = 'idle') as idle,
               current_setting('max_connections') as max_connections
        from pg_stat_activity
        where backend_type = 'client backend'
        """;

    /// <summary>当前库事务提交与回滚次数查询语句。</summary>
    public const string PostgresTransactions = """
        select xact_commit, xact_rollback
        from pg_stat_database
        where datname = current_database()
        """;

    /// <summary>当前库共享缓存命中率（百分比，保留两位小数）查询语句。</summary>
    public const string PostgresCacheHit = """
        select round(100.0 * blks_hit / nullif(blks_hit + blks_read, 0), 2)::text
        from pg_stat_database
        where datname = current_database()
        """;

    /// <summary>当前库占用磁盘大小（人类可读）查询语句。</summary>
    public const string PostgresDatabaseSize = """
        select pg_size_pretty(pg_database_size(current_database()))
        """;

    /// <summary>占用空间前 20 的用户表及其表数据、索引大小查询语句。</summary>
    public const string PostgresTopTables = """
        select n.nspname as schema,
               c.relname as table,
               pg_size_pretty(pg_total_relation_size(c.oid)) as total_size,
               pg_size_pretty(pg_relation_size(c.oid)) as table_size,
               pg_size_pretty(pg_total_relation_size(c.oid) - pg_relation_size(c.oid)) as index_size
        from pg_class c
        join pg_namespace n on n.oid = c.relnamespace
        where c.relkind = 'r'
          and n.nspname not in ('pg_catalog', 'information_schema')
        order by pg_total_relation_size(c.oid) desc
        limit 20
        """;

    private static readonly MetricDefinition[] PostgresMetrics =
    [
        new("version", "版本", PostgresVersion, "pg_catalog.version()"),
        new("uptime", "运行时长", PostgresUptime, "pg_postmaster_start_time()"),
        new("connections", "连接数", PostgresConnections, "pg_stat_activity"),
        new("transactions", "事务提交 / 回滚", PostgresTransactions, "pg_stat_database"),
        new("cache", "缓存命中率", PostgresCacheHit, "pg_stat_database 的 blks_hit / blks_read"),
        new("size", "当前库大小", PostgresDatabaseSize, "pg_database_size()"),
    ];

    /// <summary>
    /// 按提供方标识返回指标清单；方言不支持服务器指标时给出不支持原因，而不是空指标 0 值。
    /// </summary>
    /// <param name="providerId">提供方标识，如 postgres、sqlite、redis。</param>
    /// <returns>该方言对应的采集清单或不支持说明。</returns>
    public static MetricSet For(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => new MetricSet(PostgresMetrics, null),
        "sqlite" => new MetricSet([], "SQLite 是本地文件库，没有运行时长、连接数这类服务器指标；库大小请在文件上查看"),
        "redis" => new MetricSet([], "Redis 的版本、内存与命中率来自 INFO 管理命令；当前未开启管理命令，开启后才会采集"),
        _ => new MetricSet([], providerId + " 没有声明 Metrics 能力"),
    };

    /// <summary>根据提供方声明的能力返回界面展示用的支持状态文案。</summary>
    /// <param name="descriptor">提供方描述符。</param>
    /// <returns>“支持”或未声明 Metrics 能力的提示文案。</returns>
    public static string Describe(ProviderDescriptor descriptor) =>
        descriptor.Has(Abstractions.Capabilities.Metrics) ? "支持" : "未声明 Metrics";
}
