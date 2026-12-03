using DataSurf.Abstractions;

namespace DataSurf.Core.Diagnostics;

/// <summary>一条指标：标题、取数 SQL、来源说明；不支持时给原因而不是 0。</summary>
public sealed record MetricDefinition(string Key, string Label, string Sql, string Source);

/// <summary>单个库的状态采集清单。只列该库真有的系统视图，缺的一律说明原因。</summary>
public sealed record MetricSet(IReadOnlyList<MetricDefinition> Metrics, string? UnsupportedReason)
{
    public bool Supported => Metrics.Count > 0;
}

public static class ServerMetrics
{
    public const string PostgresVersion = """
        select version()
        """;

    public const string PostgresUptime = """
        select date_trunc('second', now() - pg_postmaster_start_time())::text
        """;

    public const string PostgresConnections = """
        select count(*) filter (where state = 'active') as active,
               count(*) filter (where state = 'idle') as idle,
               current_setting('max_connections') as max_connections
        from pg_stat_activity
        where backend_type = 'client backend'
        """;

    public const string PostgresTransactions = """
        select xact_commit, xact_rollback
        from pg_stat_database
        where datname = current_database()
        """;

    public const string PostgresCacheHit = """
        select round(100.0 * blks_hit / nullif(blks_hit + blks_read, 0), 2)::text
        from pg_stat_database
        where datname = current_database()
        """;

    public const string PostgresDatabaseSize = """
        select pg_size_pretty(pg_database_size(current_database()))
        """;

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

    public static MetricSet For(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => new MetricSet(PostgresMetrics, null),
        "sqlite" => new MetricSet([], "SQLite 是本地文件库，没有运行时长、连接数这类服务器指标；库大小请在文件上查看"),
        "redis" => new MetricSet([], "Redis 的版本、内存与命中率来自 INFO 管理命令；当前未开启管理命令，开启后才会采集"),
        _ => new MetricSet([], providerId + " 没有声明 Metrics 能力"),
    };

    public static string Describe(ProviderDescriptor descriptor) =>
        descriptor.Has(Abstractions.Capabilities.Metrics) ? "支持" : "未声明 Metrics";
}
