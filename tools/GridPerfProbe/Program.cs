using System.Diagnostics;
using System.Globalization;
using System.Text;
using DataSurf.Core.Results;
using DataSurf.Core.Results.GridParity;

namespace GridPerfProbe;

/// <summary>
/// 网格装饰层复核探针：纯控制台，不引 Avalonia、不引 Desktop，只引用 <c>DataSurf.Core</c>。
/// 度量 10 万行 × 6 列数据侧的排序 / 筛选 / 聚合摘要，以及 ORDER BY 条文本刷新、
/// 列高亮 class 增删两类装饰操作；每项 20 轮，丢首轮预热，取 P50 / P95 耗时与每轮分配字节。
/// 装饰代码本体在 Desktop 程序集内，控制台无法直接引用；这里按其纯计算口径等价复刻，
/// 复刻口径与 <c>ResultGridView.RebuildRows</c> / <c>RefreshOrderBar</c> / <c>ApplyColumnHighlight</c> 对齐。
/// </summary>
internal static class Program
{
    private const int RowCount = 100_000;
    private const int ColumnCount = 6;
    private const int Rounds = 20;
    private const int DecorIterations = 1_000;
    private const string CsvName = "grid-decor-20261207.csv";

    private static object?[][] _rows = [];
    private static long _sink;

    private static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        BuildDataset();

        Console.WriteLine($"PROBE=grid-decor-20261207");
        Console.WriteLine($"OS={Environment.OSVersion}");
        Console.WriteLine($"RUNTIME={System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"PROCESSORS={Environment.ProcessorCount}");
        Console.WriteLine($"ROWS={RowCount} COLS={ColumnCount} ROUNDS={Rounds} DECOR_ITERS={DecorIterations}");

        var scenarios = new (string Key, string Label, Action Action, bool IsDecor)[]
        {
            ("sort_single", "单列排序（amount 降序）", SortSingle, false),
            ("sort_multi", "多列追加排序（category 升序 + amount 降序）", SortMulti, false),
            ("filter_valueset", "值集合筛选（category 命中三类）+ 计数", FilterValueSet, false),
            ("aggregate_summary", "三列聚合摘要（SUM / 单元数 / 行数）", AggregateSummary, false),
            ("decor_orderbar_refresh", "ORDER BY 条文本刷新（1000 次）", DecorOrderBarRefresh, true),
            ("decor_column_highlight", "列高亮 class 增删（1000 次切列）", DecorColumnHighlight, true),
        };

        var allRecords = new List<Record>();
        foreach (var scenario in scenarios)
        {
            scenario.Action(); // 首轮预热，不计入统计。

            var msList = new List<double>(Rounds);
            var allocList = new List<long>(Rounds);
            for (var round = 1; round <= Rounds; round++)
            {
                var (ms, allocBytes) = Measure(scenario.Action);
                var record = new Record(scenario.Key, round, ms, allocBytes);
                allRecords.Add(record);
                msList.Add(ms);
                allocList.Add(allocBytes);
            }

            var msSorted = msList.OrderBy(static value => value).ToArray();
            var allocSorted = allocList.OrderBy(static value => value).ToArray();
            var p50 = Percentile(msSorted, 50);
            var p95 = Percentile(msSorted, 95);
            var allocMedian = Median(allocSorted);
            var allocMean = (long)Math.Round(allocList.Average());
            Console.WriteLine(
                $"SUMMARY scenario={scenario.Key} label=\"{scenario.Label}\" ms_p50={p50.ToString("0.###", CultureInfo.InvariantCulture)}"
                + $" ms_p95={p95.ToString("0.###", CultureInfo.InvariantCulture)}"
                + $" alloc_median={allocMedian.ToString(CultureInfo.InvariantCulture)}"
                + $" alloc_mean={allocMean.ToString(CultureInfo.InvariantCulture)}");
        }

        var csvPath = ResolveCsvPath();
        Directory.CreateDirectory(Path.GetDirectoryName(csvPath)!);
        var lines = new List<string> { "scenario,round,ms,alloc_bytes" };
        foreach (var record in allRecords)
        {
            lines.Add(
                $"{record.Scenario},{record.Round},{record.Ms.ToString("0.######", CultureInfo.InvariantCulture)},"
                + record.AllocBytes.ToString(CultureInfo.InvariantCulture));
        }

        await File.WriteAllLinesAsync(csvPath, lines, new UTF8Encoding(false));
        Console.WriteLine($"CSV={csvPath}");
        Console.WriteLine($"SINK={_sink}");
    }

    private static void BuildDataset()
    {
        var rng = new Random(20261207);
        _rows = new object?[RowCount][];
        for (var i = 1; i <= RowCount; i++)
        {
            _rows[i - 1] =
            [
                (long)i,
                "label-" + (i % 1000).ToString(CultureInfo.InvariantCulture),
                Math.Round((decimal)rng.NextDouble() * 5000m, 2),
                "cat-" + (i % 10).ToString(CultureInfo.InvariantCulture),
                new DateTime(2026, 1, 1).AddMinutes(i),
                "note-" + (i % 500).ToString(CultureInfo.InvariantCulture),
            ];
        }
    }

    private static void SortSingle()
    {
        var ordered = new List<(int Number, object?[] Values)>(_rows.Length);
        for (var i = 0; i < _rows.Length; i++)
        {
            ordered.Add((i + 1, _rows[i]));
        }

        ordered.Sort((left, right) => -CompareValues(left.Values[2], right.Values[2]));
        _sink += ordered[0].Number;
    }

    private static void SortMulti()
    {
        var ordered = new List<(int Number, object?[] Values)>(_rows.Length);
        for (var i = 0; i < _rows.Length; i++)
        {
            ordered.Add((i + 1, _rows[i]));
        }

        ordered.Sort((left, right) =>
        {
            var primary = CompareValues(left.Values[3], right.Values[3]);
            if (primary != 0)
            {
                return primary;
            }

            var secondary = -CompareValues(left.Values[2], right.Values[2]);
            return secondary != 0 ? secondary : left.Number.CompareTo(right.Number);
        });
        _sink += ordered[0].Number;
    }

    private static void FilterValueSet()
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal) { "cat-2", "cat-5", "cat-7" };
        var count = 0;
        foreach (var values in _rows)
        {
            if (allowed.Contains(Format(values[3])))
            {
                count++;
            }
        }

        _sink += count;
    }

    private static void AggregateSummary()
    {
        int[] selectedColumns = [0, 2, 3];
        decimal grandSum = 0;
        foreach (var column in selectedColumns)
        {
            var values = _rows.Select(row => row[column]).ToList();
            var stats = ValueAggregates.Compute(values, Format);
            grandSum += stats.Sum ?? 0m;
        }

        var cells = _rows.Length * selectedColumns.Length;
        var text = GridStatusText.Sum(
            grandSum.ToString("0.############", CultureInfo.InvariantCulture), cells, _rows.Length);
        _sink += text.Length;
    }

    private static void DecorOrderBarRefresh()
    {
        var orders = new List<(string Column, bool Descending)>
        {
            ("amount", true),
            ("id", false),
            ("category", true),
        };

        var text = string.Empty;
        for (var i = 0; i < DecorIterations; i++)
        {
            var hasOrder = orders.Count > 0;
            text = hasOrder ? OrderBarSpec.Prefix + OrderByBarText(orders) : string.Empty;
        }

        _sink += text.Length;
    }

    private static string OrderByBarText(IReadOnlyList<(string Column, bool Descending)> orders) =>
        string.Join(", ", orders.Select(order => OrderByLabel.Render(order.Column, order.Descending)));

    private static void DecorColumnHighlight()
    {
        var classes = new HashSet<string>[ColumnCount];
        for (var col = 0; col < ColumnCount; col++)
        {
            classes[col] = new HashSet<string>(StringComparer.Ordinal);
        }

        for (var i = 0; i < DecorIterations; i++)
        {
            var selected = i % ColumnCount;
            for (var col = 0; col < ColumnCount; col++)
            {
                var active = col == selected;
                if (active)
                {
                    classes[col].Add(ColumnSelectionSpec.Class);
                }
                else
                {
                    classes[col].Remove(ColumnSelectionSpec.Class);
                }
            }
        }

        _sink += classes.Sum(static set => set.Count);
    }

    private static (double Ms, long AllocBytes) Measure(Action body)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var sw = Stopwatch.StartNew();
        var before = GC.GetAllocatedBytesForCurrentThread();
        body();
        var after = GC.GetAllocatedBytesForCurrentThread();
        sw.Stop();

        return (sw.Elapsed.TotalMilliseconds, after - before);
    }

    private static int CompareValues(object? left, object? right)
    {
        if (left is null)
        {
            return right is null ? 0 : 1;
        }

        if (right is null)
        {
            return -1;
        }

        return left is IComparable comparable && left.GetType() == right.GetType()
            ? comparable.CompareTo(right)
            : string.Compare(Format(left), Format(right), StringComparison.OrdinalIgnoreCase);
    }

    private static string Format(object? value) => value switch
    {
        null => "NULL",
        bool flag => flag ? "true" : "false",
        DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static double Percentile(IReadOnlyList<double> sorted, double percentile)
    {
        var n = sorted.Count;
        if (n == 1)
        {
            return sorted[0];
        }

        var rank = percentile / 100.0 * (n - 1);
        var lo = (int)Math.Floor(rank);
        var hi = Math.Min(lo + 1, n - 1);
        var fraction = rank - lo;
        return sorted[lo] + (sorted[hi] - sorted[lo]) * fraction;
    }

    private static long Median(IReadOnlyList<long> sorted)
    {
        var n = sorted.Count;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2;
    }

    private static string ResolveCsvPath()
    {
        var overridePath = Environment.GetEnvironmentVariable("DS_PERF_CSV");
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return overridePath;
        }

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DataSurf.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? Directory.GetCurrentDirectory();
        return Path.Combine(root, "artifacts", "perf", CsvName);
    }

    private sealed record Record(string Scenario, int Round, double Ms, long AllocBytes);
}
