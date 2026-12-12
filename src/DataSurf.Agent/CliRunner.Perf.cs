using System.Diagnostics;
using System.Globalization;
using DataSurf.Core;

namespace DataSurf.Agent;

/// <summary>
/// PERF 子命令：连接复用稳定性 + 10 万行结果集的首屏 / 排序 / 过滤耗时测量。
/// 数据侧耗时在 CLI 侧采集；网格渲染帧率与滚动帧数以桌面自检为准（见 docs/perf-baseline.md）。
/// </summary>
public static partial class CliRunner
{
    private const string PerfTableName = "ds_perf_100k";
    private const int PerfTargetRows = 100_000;

    private static async Task<int> RunPerfAsync(
        SessionHost host,
        Dictionary<string, string> options,
        CancellationToken cancellationToken)
    {
        var profile = BuildProfile(options);
        // connect_ms 口径：Provider/CLI 层 OpenAsync 建会话到 PingAsync 探活成功；不含桌面界面布局。
        var connectWatch = Stopwatch.StartNew();
        await using var session = await host.OpenAsync(profile, cancellationToken);
        await session.PingAsync(cancellationToken);
        connectWatch.Stop();
        var connectMs = connectWatch.Elapsed.TotalMilliseconds;

        // 连接复用：整轮只开一个会话，命令复用其底层连接；连续 10 次轻量查询看耗时稳定性。
        await session.ExecuteAsync("select 1", cancellationToken);
        var queryMs = new List<double>();
        for (var i = 0; i < 10; i++)
        {
            var sw = Stopwatch.StartNew();
            await session.ExecuteAsync("select 1", cancellationToken);
            sw.Stop();
            queryMs.Add(sw.Elapsed.TotalMilliseconds);
        }

        queryMs.Sort();
        var queryMin = queryMs[0];
        var queryMedian = queryMs[queryMs.Count / 2];
        var queryMax = queryMs[^1];

        long rows = 0;
        long returnedRows = 0;
        double firstMs = 0;
        double sortMs = 0;
        double filterMs = 0;

        if (profile.ProviderId.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            await session.ExecuteAsync(
                """
                create table if not exists ds_perf_100k(
                    id bigint primary key,
                    label text,
                    amount numeric,
                    created_at timestamptz)
                """,
                cancellationToken);

            var existing = await session.ExecuteAsync($"select count(*) from {PerfTableName}", cancellationToken);
            var existingRows = existing.Rows.Count == 0
                ? 0
                : Convert.ToInt64(existing.Rows[0][0], CultureInfo.InvariantCulture);
            if (existingRows < PerfTargetRows)
            {
                await session.ExecuteAsync($"truncate table {PerfTableName}", cancellationToken);
                await session.ExecuteAsync(
                    """
                    insert into ds_perf_100k(id, label, amount, created_at)
                    select g, 'row-' || g, (random() * 10000)::numeric, now() - (g || ' seconds')::interval
                    from generate_series(1, 100000) g
                    """,
                    cancellationToken);
            }

            var countAfter = await session.ExecuteAsync($"select count(*) from {PerfTableName}", cancellationToken);
            rows = countAfter.Rows.Count == 0
                ? 0
                : Convert.ToInt64(countAfter.Rows[0][0], CultureInfo.InvariantCulture);

            var firstWatch = Stopwatch.StartNew();
            var full = await session.ExecuteAsync(
                $"select id, label, amount, created_at from {PerfTableName} order by id",
                cancellationToken);
            firstWatch.Stop();
            firstMs = firstWatch.Elapsed.TotalMilliseconds;
            returnedRows = full.Rows.Count;

            var sortWatch = Stopwatch.StartNew();
            await session.ExecuteAsync(
                $"select id, label, amount, created_at from {PerfTableName} order by amount desc limit 1000",
                cancellationToken);
            sortWatch.Stop();
            sortMs = sortWatch.Elapsed.TotalMilliseconds;

            var filterWatch = Stopwatch.StartNew();
            await session.ExecuteAsync(
                $"select id, label, amount, created_at from {PerfTableName} where amount between 1 and 5000 order by id limit 1000",
                cancellationToken);
            filterWatch.Stop();
            filterMs = filterWatch.Elapsed.TotalMilliseconds;
        }

        Console.WriteLine(
            $"PERF provider={profile.ProviderId} connect_ms={connectMs:F1} rows={rows} returned={returnedRows} first_ms={firstMs:F1} fetch_ms={firstMs:F1} sort_ms={sortMs:F1} filter_ms={filterMs:F1}");
        Console.WriteLine(
            $"PERF query_stability min={queryMin:F1} median={queryMedian:F1} max={queryMax:F1} " +
            "(ms, 10x select 1, same session/connection)");
        return 0;
    }
}
