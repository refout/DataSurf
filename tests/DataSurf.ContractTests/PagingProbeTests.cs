using DataSurf.Abstractions;
using DataSurf.Core.Results;
using DataSurf.Providers.Postgres;

namespace DataSurf.ContractTests;

/// <summary>
/// 真实 PostgreSQL 服务端分批自检。仅当环境变量 DS_PG_PROBE=1 时连接
/// 10.0.0.10:54321/datasurf_probe；未设置时直接跳过，CI 不依赖网络。
/// </summary>
public sealed class PagingProbeTests
{
    private const string ConnectionString =
        "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe";

    [Fact]
    public async Task ServerPagingTwoBatchesHaveNoOverlapAndMatchBaseline()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var factory = new PostgresProviderFactory();
        await using var session = await factory.OpenAsync(
            new ConnectionProfile("postgres", "paging-probe", ConnectionString),
            CancellationToken.None);

        const string table = "ds_paging_probe";
        await session.ExecuteAsync($"drop table if exists {table}", CancellationToken.None);
        await session.ExecuteAsync($"create table {table}(id int primary key, v text)", CancellationToken.None);
        for (var i = 1; i <= 4; i++)
        {
            await session.ExecuteAsync($"insert into {table} values ({i}, 'row{i}')", CancellationToken.None);
        }

        try
        {
            const string baseSql = $"select id, v from {table} order by id";

            var baseline = await session.ExecuteAsync(baseSql, CancellationToken.None);
            var baselineIds = baseline.Rows.Select(static row => Convert.ToInt32(row[0])).ToArray();

            var dialect = session.Dialect;
            var firstPlan = QueryPaging.BuildPlan(baseSql, dialect, 2, 0);
            var first = await session.ExecuteAsync(firstPlan.PageSql, CancellationToken.None);
            var firstIds = first.Rows.Select(static row => Convert.ToInt32(row[0])).ToArray();

            var secondPlan = QueryPaging.BuildPlan(baseSql, dialect, 2, first.Rows.Count);
            var second = await session.ExecuteAsync(secondPlan.PageSql, CancellationToken.None);
            var secondIds = second.Rows.Select(static row => Convert.ToInt32(row[0])).ToArray();

            Console.WriteLine($"第一页 {first.Rows.Count} 行 / 第二页 {second.Rows.Count} 行");
            Console.WriteLine($"第一页 ids=[{string.Join(",", firstIds)}] 第二页 ids=[{string.Join(",", secondIds)}]");

            Assert.Equal(2, first.Rows.Count);
            Assert.Equal(2, second.Rows.Count);
            Assert.Empty(firstIds.Intersect(secondIds));
            Assert.Equal(baselineIds.Take(4), firstIds.Concat(secondIds));

            Console.WriteLine("无重叠 / 合并等于基查询前 4 行");
            Console.WriteLine("PAGE_PROBE=PASS");
        }
        finally
        {
            await session.ExecuteAsync($"drop table if exists {table}", CancellationToken.None);
        }
    }
}
