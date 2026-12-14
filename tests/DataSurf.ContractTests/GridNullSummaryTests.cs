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
