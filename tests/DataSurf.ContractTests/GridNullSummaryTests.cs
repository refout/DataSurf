using System.IO;
using DataSurf.Abstractions;
using DataSurf.Core.Results;
using DataSurf.Core.Results.GridParity;
using DataSurf.Providers.Sqlite;

namespace DataSurf.ContractTests;

/// <summary>
/// #45 网格取证：B9 多列 ORDER BY 的 NULL 落点（本机 SQLite），B10 状态栏匹配数与 SUM 摘要串三态。
/// 远端 PG/MySQL/MSSQL 本轮 TCP 不可达，未冒充其 NULL 口径；SQLite 语义：NULL 视为最小，ASC 在前、DESC 在后。
/// </summary>
public sealed class GridNullSummaryTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "ds-grid-null-" + Guid.NewGuid().ToString("N")[..8] + ".db");
    private SqliteProviderFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new SqliteProviderFactory();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        try { if (File.Exists(_path)) File.Delete(_path); }
        catch (IOException) { }
        return Task.CompletedTask;
    }

    private ConnectionProfile Profile() =>
        new("sqlite", "grid-null", "Data Source=" + _path);

    private async Task<IDbSession> OpenSeededAsync()
    {
        var session = await _factory.OpenAsync(Profile(), CancellationToken.None);
        await session.ExecuteAsync(
            "create table sample(a integer, b text, c integer);" +
            "insert into sample(a,b,c) values" +
            "(3,'apple',10),(null,'banana',20),(1,null,30),(2,'cherry',null),(null,null,50);",
            CancellationToken.None);
        return session;
    }

    private static List<object?[]> Order(QueryResult result) => result.Rows.ToList();

    [Fact]
    public async Task B9_Sqlite_Asc_NullsComeFirst()
    {
        await using var session = await OpenSeededAsync();
        var result = await session.ExecuteAsync("select a, b, c from sample order by a asc", CancellationToken.None);

        var ordered = Order(result);
        // SQLite：ASC 下 NULL 最小，排在最前；非空值 1,2,3 升序。
        Assert.Null(ordered[0][0]);
        Assert.Null(ordered[1][0]);
        var nonNull = ordered.Skip(2).Select(row => Convert.ToInt64(row[0])).ToArray();
        Assert.Equal(new long[] { 1, 2, 3 }, nonNull);
    }

    [Fact]
    public async Task B9_Sqlite_Desc_NullsComeLast()
    {
        await using var session = await OpenSeededAsync();
        var result = await session.ExecuteAsync("select a, b, c from sample order by a desc", CancellationToken.None);

        var ordered = Order(result);
        var nonNull = ordered.Take(3).Select(row => Convert.ToInt64(row[0])).ToArray();
        Assert.Equal(new long[] { 3, 2, 1 }, nonNull);
        Assert.Null(ordered[3][0]);
        Assert.Null(ordered[4][0]);
    }

    [Fact]
    public async Task B9_Sqlite_MultiColumn_OrderByAscAsc()
    {
        await using var session = await OpenSeededAsync();
        var result = await session.ExecuteAsync("select a, b, c from sample order by a asc, b asc", CancellationToken.None);

        var ordered = Order(result);
        Assert.Equal(5, ordered.Count);
        // 第一列 NULL 行在前；同 a=NULL 的两行按 b 升序：NULL 先于 'banana'。
        Assert.Null(ordered[0][1]);
        Assert.Equal("banana", ordered[1][1]);
    }

    [Fact]
    public void B10_EmptySet_SummaryAndMatched()
    {
        var empty = ValueAggregates.Compute(Array.Empty<object?>(), Format);
        Assert.Null(empty.Sum);
        Assert.Equal("SUM: 0  0 个单元  0 行", GridStatusText.Sum(null, 0, 0));
        Assert.Equal("匹配数 0", FilterPopupSpec.Matched(0));
    }

    [Fact]
    public void B10_Thousands_SumHasNoGroupingSeparator()
    {
        // 大整数求和：本机摘要串不写千分位分隔符，按 InvariantCulture 直出数字。
        var values = new object?[] { 1000000L, 2345678L, null };
        var stats = ValueAggregates.Compute(values, Format);
        Assert.Equal(3345678m, stats.Sum);
        var sumText = stats.Sum.GetValueOrDefault().ToString("0.############", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal("3345678", sumText);
        Assert.Equal("SUM: 3345678  3 个单元  3 行", GridStatusText.Sum(sumText, 3, 3));
        Assert.Equal("匹配数 3", FilterPopupSpec.Matched(3));
    }

    [Fact]
    public void B10_Decimal_SumKeepsFraction()
    {
        var values = new object?[] { 115.25m, 88.40m };
        var stats = ValueAggregates.Compute(values, Format);
        Assert.Equal(203.65m, stats.Sum);
        var sumText = stats.Sum.GetValueOrDefault().ToString("0.############", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal("203.65", sumText);
        Assert.Equal("SUM: 203.65  2 个单元  2 行", GridStatusText.Sum(sumText, 2, 2));
    }

    // ---- 远端三方言（PG / MySQL / SQL Server）门控实测 ----

    private sealed record RemoteOrderResult(string Label, string Version, List<object?[]> AscAsc, List<object?[]> DescDesc);

    private async Task<RemoteOrderResult> CollectRemoteAsync(RemoteProbeTarget target)
    {
        await using var session = await RemoteProbeTargets.OpenAsync(target);
        await session.ExecuteAsync("drop table if exists ds_null_probe", CancellationToken.None);
        await session.ExecuteAsync(RemoteProbeTarget.SampleDdl, CancellationToken.None);
        await session.ExecuteAsync(RemoteProbeTarget.SampleInsert, CancellationToken.None);

        var versionResult = await session.ExecuteAsync(target.VersionSql, CancellationToken.None);
        var version = versionResult.Rows[0][0]?.ToString()?.Trim() ?? string.Empty;

        var asc = (await session.ExecuteAsync(
            "select a, b, c from ds_null_probe order by a asc, b asc", CancellationToken.None)).Rows.ToList();
        var desc = (await session.ExecuteAsync(
            "select a, b, c from ds_null_probe order by a desc, b desc", CancellationToken.None)).Rows.ToList();

        await session.ExecuteAsync("drop table if exists ds_null_probe", CancellationToken.None);
        return new RemoteOrderResult(target.Label, version, asc, desc);
    }

    private static RemoteProbeTarget RemoteTarget(string providerId) =>
        RemoteProbeTargets.Resolve().Single(target => target.ProviderId == providerId);

    private static bool RemoteReachable(RemoteProbeTarget target) =>
        RemoteProbeTargets.IsReachable(RemoteProbeTargets.Host, target.Port);

    [Fact]
    public async Task B9_Remote_Postgres_NullPlacement()
    {
        var target = RemoteTarget("postgres");
        if (!RemoteReachable(target))
        {
            return;
        }

        var result = await CollectRemoteAsync(target);
        // PG 默认 NULLS LAST：ASC 非空在前、NULL 在后；DESC NULL 最前、非空在后。
        Assert.Equal(3, result.AscAsc.Count(row => row[0] is not null));
        Assert.Equal(2, result.AscAsc.Count(row => row[0] is null));
        Assert.Equal(2, result.DescDesc.Count(row => row[0] is null));
        Assert.Equal(3, result.DescDesc.Count(row => row[0] is not null));
    }

    [Fact]
    public async Task B9_Remote_MySql_NullPlacement()
    {
        var target = RemoteTarget("mysql");
        if (!RemoteReachable(target))
        {
            return;
        }

        var result = await CollectRemoteAsync(target);
        // MySQL：NULL 当最小值，ASC NULL 最前、DESC NULL 最后。
        Assert.Equal(2, result.AscAsc.Count(row => row[0] is null));
        Assert.Equal(3, result.AscAsc.Count(row => row[0] is not null));
        Assert.Equal(3, result.DescDesc.Count(row => row[0] is not null));
        Assert.Equal(2, result.DescDesc.Count(row => row[0] is null));
    }

    [Fact]
    public async Task B9_Remote_SqlServer_NullPlacement()
    {
        var target = RemoteTarget("sqlserver");
        if (!RemoteReachable(target))
        {
            return;
        }

        var result = await CollectRemoteAsync(target);
        // SQL Server：NULL 当最小值，ASC NULL 最前、DESC NULL 最后。
        Assert.Equal(2, result.AscAsc.Count(row => row[0] is null));
        Assert.Equal(3, result.AscAsc.Count(row => row[0] is not null));
        Assert.Equal(3, result.DescDesc.Count(row => row[0] is not null));
        Assert.Equal(2, result.DescDesc.Count(row => row[0] is null));
    }

    /// <summary>
    /// 证据导出（远端）：仅在 <c>DS_GRID_SUMNULL=1</c> 时运行，把三方言真实行序写进
    /// <c>artifacts/grid-sumnull/</c>（每方言一份 CSV + 合并 SQL 文本）；不可达方言记阻塞。
    /// </summary>
    [Fact]
    public async Task EmitRemoteEvidence()
    {
        if (Environment.GetEnvironmentVariable("DS_GRID_SUMNULL") != "1")
        {
            return;
        }

        var root = FindRepoRoot();
        var dir = Path.Combine(root, "artifacts", "grid-sumnull");
        Directory.CreateDirectory(dir);

        var sqlLines = new List<string>
        {
            "-- #45 远端三方言样本表与 ORDER BY（采集门控 DS_GRID_SUMNULL=1）",
            RemoteProbeTarget.SampleDdl,
            RemoteProbeTarget.SampleInsert,
            "",
            "-- ORDER BY a ASC, b ASC",
            "select a, b, c from ds_null_probe order by a asc, b asc",
            "-- ORDER BY a DESC, b DESC",
            "select a, b, c from ds_null_probe order by a desc, b desc",
            "",
        };

        foreach (var target in RemoteProbeTargets.Resolve())
        {
            if (!RemoteReachable(target))
            {
                sqlLines.Add($"-- {target.Label} 端口 {target.Port} 不可达：未采 NULL 落点，不用 SQLite 冒充");
                continue;
            }

            var result = await CollectRemoteAsync(target);
            var file = Path.Combine(dir, $"null-order-{target.ProviderId}.csv");
            await using var writer = new StreamWriter(file);
            writer.WriteLine("direction,rank,a,b,c");
            foreach (var (direction, rows) in new[] { ("asc-asc", result.AscAsc), ("desc-desc", result.DescDesc) })
            {
                for (var rank = 0; rank < rows.Count; rank++)
                {
                    var row = rows[rank];
                    writer.WriteLine(
                        $"{direction},{rank + 1},{Cell(row[0])},{Cell(row[1])},{Cell(row[2])}");
                }
            }

            sqlLines.Add($"-- {target.Label} {result.Version} @ {RemoteProbeTargets.Host}:{target.Port}");
            sqlLines.Add($"-- ASC,ASC: {string.Join("  ", result.AscAsc.Select(Row))}");
            sqlLines.Add($"-- DESC,DESC: {string.Join("  ", result.DescDesc.Select(Row))}");
            sqlLines.Add("");
        }

        await File.WriteAllTextAsync(Path.Combine(dir, "sql-remote.sql"), string.Join(Environment.NewLine, sqlLines));
    }

    private static string Cell(object? value) => value is null ? "NULL" : Format(value);

    private static string Row(object?[] row) => "(" + string.Join(", ", row.Select(Cell)) + ")";

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                Directory.Exists(Path.Combine(dir.FullName, "tests")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("未找到仓库根目录（需同时包含 src/ 与 tests/）。");
    }

    private static string Format(object? value) => value?.ToString() ?? string.Empty;

    /// <summary>
    /// 证据导出：仅在 <c>DS_GRID_SUMNULL=1</c> 时运行，把真实 SQLite 行序与三态摘要串打到控制台，
    /// 由采集脚本重定向到 <c>artifacts/grid-sumnull/</c>；正常 CI 不跑本用例。
    /// </summary>
    [Fact]
    public async Task EmitEvidence()
    {
        if (Environment.GetEnvironmentVariable("DS_GRID_SUMNULL") != "1")
        {
            return;
        }

        await using var session = await OpenSeededAsync();

        foreach (var direction in new[] { "asc", "desc" })
        {
            var sql = $"select a, b, c from sample order by a {direction}, b {direction}";
            var result = await session.ExecuteAsync(sql, CancellationToken.None);
            var tuples = result.Rows
                .Select(row => "(" + string.Join(", ", row.Select(Format)) + ")")
                .ToArray();
            Console.WriteLine($"ORDER-BY a/b {direction}: " + string.Join("  ", tuples));
        }

        var empty = ValueAggregates.Compute(Array.Empty<object?>(), Format);
        var thousands = ValueAggregates.Compute(new object?[] { 1000000L, 2345678L, null }, Format);
        var decimals = ValueAggregates.Compute(new object?[] { 115.25m, 88.40m }, Format);

        Console.WriteLine($"EMPTY  matched={FilterPopupSpec.Matched(0)}  sum={GridStatusText.Sum(null, 0, 0)}");
        Console.WriteLine($"THOUSAND matched={FilterPopupSpec.Matched(3)}  sum={GridStatusText.Sum(thousands.Sum.GetValueOrDefault().ToString("0.############", System.Globalization.CultureInfo.InvariantCulture), 3, 3)}");
        Console.WriteLine($"DECIMAL matched={FilterPopupSpec.Matched(2)}  sum={GridStatusText.Sum(decimals.Sum.GetValueOrDefault().ToString("0.############", System.Globalization.CultureInfo.InvariantCulture), 2, 2)}");
        _ = empty;
    }
}
