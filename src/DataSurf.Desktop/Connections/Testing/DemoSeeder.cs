using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Connections.Testing;

/// <summary>一张演示表的回读统计：表名与实际行数。</summary>
public sealed record DemoTableStat(string Name, int Rows);

/// <summary>示例库装配结果：文件路径、连接串与回读统计表。</summary>
public sealed record DemoSeedResult(
    string DatabasePath,
    string ConnectionString,
    IReadOnlyList<DemoTableStat> Tables,
    bool ReusedExisting);

/// <summary>
/// 内置 SQLite 示例库装配：先按 <see cref="DemoDatabaseDefinition"/> 建表插样例，
/// 再通过 provider 会话回读表名与行数。不落假提示，打不开就在这里抛异常。
/// </summary>
internal static class DemoSeeder
{
    public const string DemoConnectionName = "内置示例库";

    public static string ConnectionStringFor(string path) => "Data Source=" + path;

    /// <summary>
    /// 确保示例库就绪。<paramref name="force"/> 为真时先删旧文件重建，保证自检拿到确定的表与行数；
    /// 不传开库委托时只解析路径，不触碰数据库。
    /// </summary>
    public static async Task<DemoSeedResult> EnsureSeededAsync(
        Func<ConnectionProfile, Task<IDbSession>>? openAsync,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        var path = DemoDatabaseDefinition.ResolveDatabasePath();
        var reused = File.Exists(path);
        if (force && File.Exists(path))
        {
            File.Delete(path);
            reused = false;
        }

        if (openAsync is null)
        {
            return new DemoSeedResult(path, ConnectionStringFor(path), Array.Empty<DemoTableStat>(), reused);
        }

        if (!File.Exists(path))
        {
            await SeedAsync(openAsync, path, cancellationToken);
        }

        var stats = await ReadStatsAsync(openAsync, path, cancellationToken);
        return new DemoSeedResult(path, ConnectionStringFor(path), stats, reused);
    }

    private static async Task SeedAsync(
        Func<ConnectionProfile, Task<IDbSession>> openAsync,
        string path,
        CancellationToken cancellationToken)
    {
        var profile = new ConnectionProfile("sqlite", "demo-seed", ConnectionStringFor(path));
        await using var session = await openAsync(profile);
        foreach (var table in DemoDatabaseDefinition.Tables)
        {
            await session.ExecuteAsync(DemoDatabaseDefinition.CreateTableSql(table), cancellationToken);
            foreach (var insert in DemoDatabaseDefinition.InsertStatements(table))
            {
                await session.ExecuteAsync(insert, cancellationToken);
            }
        }
    }

    private static async Task<IReadOnlyList<DemoTableStat>> ReadStatsAsync(
        Func<ConnectionProfile, Task<IDbSession>> openAsync,
        string path,
        CancellationToken cancellationToken)
    {
        var profile = new ConnectionProfile("sqlite", "demo-read", ConnectionStringFor(path));
        await using var session = await openAsync(profile);
        var objects = await session.GetObjectsAsync("main", cancellationToken);
        var stats = new List<DemoTableStat>();
        foreach (var obj in objects.Where(static item => item.Kind == "table"))
        {
            var count = await session.ExecuteAsync("select count(*) from \"" + obj.Name + "\"", cancellationToken);
            var rows = count.Rows.Count > 0 && count.Rows[0].Length > 0 ? Convert.ToInt32(count.Rows[0][0]) : 0;
            stats.Add(new DemoTableStat(obj.Name, rows));
        }

        return stats.OrderBy(static item => item.Name, StringComparer.Ordinal).ToArray();
    }
}
