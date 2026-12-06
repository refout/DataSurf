using System.Globalization;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// MEM-SAFE 内存冒烟主控：打开 10 万行结果 → 滚动 → 排序 → 过滤 → 关闭页签，
/// 循环 N 轮；每轮强制 GC 后记录托管堆与 LOH 字节，末行汇总
/// <c>MEMORY total=&lt;n&gt; growth=&lt;MB&gt; monotonic=&lt;0/1&gt;</c>，
/// 另做关闭释放弱引用断言 <c>MEMORY released=&lt;0/1&gt;</c>。只做驱动与断言，不改业务行为。
/// </summary>
internal static class UiMemoryRunner
{
    private const string ProbeHost = "10.0.0.10";
    private const string ProbePort = "54321";
    private const string ProbeDatabase = "datasurf_probe";
    private const string ProbeUser = "postgres";
    private const string ProbePassword = "88888888";

    private const string MemTable = "ds_mem_probe";
    private const int DefaultRounds = 20;
    private const int SeedRows = 100_000;

    private static readonly string DefaultPg =
        "Host=" + ProbeHost + ";Port=" + ProbePort + ";Username=" + ProbeUser
        + ";Password=" + ProbePassword + ";Database=" + ProbeDatabase;

    /// <summary>跑完全部轮次，返回失败计数；非 0 时调度侧把自检判为失败。</summary>
    public static async Task<int> RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var outDir = Environment.GetEnvironmentVariable("DS_UI_MEMORY_OUT");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            outDir = Path.Combine("artifacts", "ui-memory", DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture));
        }

        Directory.CreateDirectory(outDir);
        var pgConnection = Environment.GetEnvironmentVariable("DS_SMOKE_PG") ?? DefaultPg;
        var rounds = ParseRounds(Environment.GetEnvironmentVariable("DS_MEM_ROUNDS"));

        var lines = new List<string>();
        var managedSamples = new List<long>();
        var lohSamples = new List<long>();
        var aliveFlags = new List<int>();
        var weakDocs = new List<WeakReference>();
        var weakGrids = new List<WeakReference>();
        var weakResults = new List<WeakReference>();
        var fail = 0;

        if (window.UiMemorySession is null)
        {
            await window.DebugConnectForTestAsync("postgres", pgConnection);
            for (var wait = 0; wait < 60 && window.UiMemorySession is null; wait++)
            {
                await Task.Delay(200);
            }
        }

        var session = window.UiMemorySession;
        if (session is null)
        {
            lines.Add("MEMORY session=0 connect-failed");
            File.WriteAllLines(Path.Combine(outDir, "memory-result.txt"), lines, Encoding.UTF8);
            return 1;
        }

        await SeedAsync(session);

        for (var round = 1; round <= rounds; round++)
        {
            var document = await window.UiMemoryOpenTableAsync("public", MemTable);
            if (document is null)
            {
                fail++;
                var line = "MEMORY round=" + round + " open=0";
                Console.WriteLine(line);
                lines.Add(line);
                continue;
            }

            ResultGridView? grid = null;
            for (var wait = 0; wait < 50; wait++)
            {
                grid = window.UiMemoryCurrentGrid;
                if (grid is { TotalRowCount: > 0 })
                {
                    break;
                }

                await Task.Delay(100);
            }

            if (grid is null || grid.TotalRowCount == 0)
            {
                fail++;
                var line = "MEMORY round=" + round + " grid=0";
                Console.WriteLine(line);
                lines.Add(line);
                window.UiMemoryCloseActiveDocument();
                CollectGarbage();
                continue;
            }

            // 滚动到本页中段 → 本地排序 → 本地筛选 → 清空筛选与排序，模拟一轮结果交互。
            var middle = Math.Max(1, Math.Min(grid.VisibleRowCount, grid.VisibleRowCount / 2));
            grid.GoToRow(middle);
            await Task.Delay(120);
            grid.SortLocal(0, descending: false);
            await Task.Delay(120);
            grid.SetFilter("row-1");
            await Task.Delay(120);
            grid.SetValueFilter(0, null);
            grid.ClearLocalView();
            grid.ClearLocalSort();
            await Task.Delay(120);

            var gridRef = grid;
            var resultRef = grid.Result;
            weakDocs.Add(new WeakReference(document));
            weakGrids.Add(new WeakReference(gridRef));
            weakResults.Add(new WeakReference(resultRef));

            // 先清掉驱动侧局部引用，避免状态机槽位把当轮对象误保持住，探活只反映业务根引用。
            document = null!;
            grid = null;
            gridRef = null!;
            resultRef = null!;

            window.UiMemoryCloseActiveDocument();

            // 等一轮 UI 调度排空挂起的布局/回调，再强制 GC，避免把瞬态保留误判成泄漏。
            await Task.Delay(300);
            CollectGarbage();
            var managed = GC.GetTotalMemory(true);
            var loh = LohBytes();
            managedSamples.Add(managed);
            lohSamples.Add(loh);
            var docAlive = weakDocs[^1].IsAlive;
            var gridAlive = weakGrids[^1].IsAlive;
            var resultAlive = weakResults[^1].IsAlive;
            aliveFlags.Add(docAlive ? 1 : 0);

            var roundLine = "MEMORY round=" + round + " managed=" + managed + " loh=" + loh
                + " docAlive=" + (docAlive ? 1 : 0) + " gridAlive=" + (gridAlive ? 1 : 0)
                + " resultAlive=" + (resultAlive ? 1 : 0);
            Console.WriteLine(roundLine);
            lines.Add(roundLine);
        }

        // 关闭释放断言：关掉全部页签 + 两轮 GC 后，文档 / 网格 / 结果集弱引用应全部不可达。
        window.CloseAllDocumentsForTest();
        await Task.Delay(300);
        CollectGarbage();
        var aliveDocs = weakDocs.Count(weak => weak.IsAlive);
        var aliveGrids = weakGrids.Count(weak => weak.IsAlive);
        var aliveResults = weakResults.Count(weak => weak.IsAlive);
        var aliveCount = aliveDocs + aliveGrids + aliveResults;
        var released = aliveCount == 0 ? 1 : 0;
        if (released == 0)
        {
            fail++;
        }

        long growthBytes = 0;
        var monotonic = 0;
        long median = 0;
        long medianDeviation = 0;
        if (managedSamples.Count > 0)
        {
            var first = managedSamples[0];
            var last = managedSamples[^1];
            growthBytes = last - first;
            monotonic = IsNonDecreasing(managedSamples) ? 1 : 0;
            median = Median(managedSamples);
            medianDeviation = median - first;
            if (monotonic == 1)
            {
                fail++;
            }
        }

        var growthMb = growthBytes / 1048576.0;
        var cache = Icons.IconCacheStatsForTest();
        lines.Add("MEMORY released=" + released + " alive=" + aliveCount
            + " aliveDocs=" + aliveDocs + " aliveGrids=" + aliveGrids + " aliveResults=" + aliveResults);
        lines.Add("MEMORY total=" + rounds + " growth=" + growthMb.ToString("F3", CultureInfo.InvariantCulture)
            + " MB monotonic=" + monotonic);
        lines.Add("MEMORY first=" + (managedSamples.Count > 0 ? managedSamples[0].ToString(CultureInfo.InvariantCulture) : "0")
            + " last=" + (managedSamples.Count > 0 ? managedSamples[^1].ToString(CultureInfo.InvariantCulture) : "0")
            + " median=" + median.ToString(CultureInfo.InvariantCulture)
            + " medianDeviation=" + medianDeviation.ToString(CultureInfo.InvariantCulture));
        lines.Add("MEMORY cache count=" + cache.Count + " capacity=" + cache.Capacity
            + " hits=" + cache.Hits + " misses=" + cache.Misses + " evictions=" + cache.Evictions);

        foreach (var line in lines)
        {
            Console.WriteLine(line);
        }

        WriteCurve(outDir, managedSamples, lohSamples, aliveFlags);
        File.WriteAllLines(Path.Combine(outDir, "memory-result.txt"), lines, Encoding.UTF8);
        return fail;
    }

    private static async Task SeedAsync(IDbSession session)
    {
        await session.ExecuteAsync("drop table if exists " + MemTable, CancellationToken.None);
        await session.ExecuteAsync(
            "create table " + MemTable + "(id int primary key, label varchar(64))",
            CancellationToken.None);
        await session.ExecuteAsync(
            "insert into " + MemTable + " select g, 'row-' || g from generate_series(1," + SeedRows + ") g",
            CancellationToken.None);
    }

    private static void WriteCurve(string outDir, IReadOnlyList<long> managed, IReadOnlyList<long> loh, IReadOnlyList<int> alive)
    {
        var csv = new List<string> { "round,managed,loh,docAlive" };
        for (var i = 0; i < managed.Count; i++)
        {
            csv.Add((i + 1) + "," + managed[i].ToString(CultureInfo.InvariantCulture) + ","
                + loh[i].ToString(CultureInfo.InvariantCulture) + "," + alive[i]);
        }

        File.WriteAllLines(Path.Combine(outDir, "memory-curve.csv"), csv, Encoding.UTF8);
    }

    private static void CollectGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private static long LohBytes()
    {
        var generations = GC.GetGCMemoryInfo().GenerationInfo.ToArray();
        // 代序固定为 Gen0、Gen1、Gen2、LOH（POH 视运行时在后）；LOH 取第 4 项。
        return generations.Length >= 4 ? generations[3].SizeAfterBytes : 0;
    }

    private static bool IsNonDecreasing(IReadOnlyList<long> samples)
    {
        for (var i = 1; i < samples.Count; i++)
        {
            if (samples[i] < samples[i - 1])
            {
                return false;
            }
        }

        return true;
    }

    private static long Median(IReadOnlyList<long> samples)
    {
        var ordered = samples.OrderBy(static value => value).ToArray();
        var middle = ordered.Length / 2;
        return ordered.Length % 2 == 1
            ? ordered[middle]
            : (ordered[middle - 1] + ordered[middle]) / 2;
    }

    private static int ParseRounds(string? raw)
    {
        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rounds) && rounds > 0)
        {
            return rounds;
        }

        return DefaultRounds;
    }
}
