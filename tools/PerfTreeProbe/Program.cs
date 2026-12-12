using System.Diagnostics;
using System.Globalization;
using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Providers.Postgres;

namespace PerfTreeProbe;

/// <summary>
/// 结构树加载性能取证探针：纯控制台，不引 Avalonia / Desktop。
/// 度量两段：快照重抓（<see cref="SchemaSnapshot.LoadAsync"/> Level3）+ 树全展开按需子树
/// （对齐 <c>LoadObjectChildrenAsync</c>：列 / 外键 / 索引）。每段按目录调用记往返条数，
/// 批量往返与逐条往返分开计数，输出阶段耗时拆解与样本 CSV，供前后对照。
/// </summary>
internal static class Program
{
    private const string ConnectionString =
        "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe";

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var stage = Arg(args, "stage", "before");
        var reps = int.TryParse(Arg(args, "reps", "5"), CultureInfo.InvariantCulture, out var parsed) ? parsed : 5;
        var outDir = Arg(args, "out", "artifacts/perf-tree");

        if (args.Contains("--diag"))
        {
            await RunDiagnosticsAsync();
            return 0;
        }

        var factory = new PostgresProviderFactory();
        var connectSw = Stopwatch.StartNew();
        await using var innerSession = await factory.OpenAsync(
            new ConnectionProfile("postgres", "perf-tree-probe", ConnectionString), CancellationToken.None);
        connectSw.Stop();
        var session = new CountingSession(innerSession);

        var containers = await session.GetContainersAsync(CancellationToken.None);
        var container = containers.FirstOrDefault(c => c.Name.Equals("public", StringComparison.OrdinalIgnoreCase))?.Name
                        ?? containers[0].Name;

        var objects = await session.GetObjectsAsync(container, CancellationToken.None);
        var kindGroups = objects
            .GroupBy(static o => o.Kind, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static g => g.Key, static g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var queryable = objects
            .Where(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                               || o.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var samples = new List<Sample>(reps);
        for (var round = 1; round <= reps; round++)
        {
            session.Reset();

            var snapshotSw = Stopwatch.StartNew();
            var snapshot = await SchemaSnapshot.LoadAsync(
                session, container, IntrospectionLevel.Level3, 500, CancellationToken.None);
            snapshotSw.Stop();

            var snapshotObjectsQ = session.Count("objects");
            var snapshotColumnsPerQ = session.Count("columns");
            var snapshotIndexesPerQ = session.Count("indexes");
            var snapshotFkPerQ = session.Count("foreignKeys");
            var snapshotColumnsBatch = session.Count("columnsBatch");
            var snapshotIndexesBatch = session.Count("indexesBatch");
            var snapshotFkBatch = session.Count("foreignKeysBatch");
            var batchColumnsMs = session.ElapsedMs("columnsBatch");
            var batchIndexesMs = session.ElapsedMs("indexesBatch");
            var batchFkMs = session.ElapsedMs("foreignKeysBatch");
            var objectsMs = session.ElapsedMs("objects");
            var snapshotLoadedInMs = snapshot.LoadedIn.TotalMilliseconds;

            var treeSw = Stopwatch.StartNew();
            if (stage.Equals("after", StringComparison.OrdinalIgnoreCase))
            {
                // 树侧复用快照明细：命中明细即不再逐表往返（对齐 SchemaTree 快照优先路径）。
                foreach (var item in queryable)
                {
                    snapshot.ColumnDetails.TryGetValue(item.Name, out var cols);
                    snapshot.IndexDetails.TryGetValue(item.Name, out var indexes);
                    snapshot.ForeignKeyDetails.TryGetValue(item.Name, out var fks);
                    _ = cols?.Count;
                    _ = indexes?.Count;
                    _ = fks?.Count;
                }
            }
            else
            {
                foreach (var item in queryable)
                {
                    await session.GetColumnsAsync(container, item.Name, CancellationToken.None);
                    await session.GetForeignKeysAsync(container, item.Name, CancellationToken.None);
                    await session.GetIndexesAsync(container, item.Name, CancellationToken.None);
                }
            }

            treeSw.Stop();

            samples.Add(new Sample(
                round,
                objects.Count,
                queryable.Length,
                snapshot.TableCount,
                snapshot.ColumnCount,
                snapshot.IndexCount,
                snapshotSw.Elapsed.TotalMilliseconds,
                treeSw.Elapsed.TotalMilliseconds,
                snapshotObjectsQ,
                snapshotColumnsPerQ,
                snapshotIndexesPerQ,
                snapshotFkPerQ,
                snapshotColumnsBatch,
                snapshotIndexesBatch,
                snapshotFkBatch,
                batchColumnsMs,
                batchIndexesMs,
                batchFkMs,
                objectsMs,
                snapshotLoadedInMs,
                session.Count("columns") - snapshotColumnsPerQ,
                session.Count("indexes") - snapshotIndexesPerQ,
                session.Count("foreignKeys") - snapshotFkPerQ));
        }

        var root = ResolveRepoRoot();
        var outPath = Path.IsPathRooted(outDir) ? outDir : Path.Combine(root, outDir);
        Directory.CreateDirectory(outPath);

        var csvPath = Path.Combine(outPath, $"tree-load-{stage}-samples.csv");
        var csvLines = new List<string>
        {
            "round,objects,queryable,tables,columns,indexes,snapshot_ms,tree_ms,snapshot_objects_q,"
            + "snapshot_columns_per_q,snapshot_indexes_per_q,snapshot_fk_per_q,snapshot_columns_batch,"
            + "snapshot_indexes_batch,snapshot_fk_batch,tree_columns_q,tree_indexes_q,tree_fk_q,total_trips",
        };
        foreach (var s in samples)
        {
            var totalTrips = s.SnapshotObjectsQ + s.SnapshotColumnsPerQ + s.SnapshotIndexesPerQ + s.SnapshotFkPerQ
                             + s.SnapshotColumnsBatch + s.SnapshotIndexesBatch + s.SnapshotFkBatch
                             + s.TreeColumnsQ + s.TreeIndexesQ + s.TreeFkQ;
            csvLines.Add(
                $"{s.Round},{s.Objects},{s.Queryable},{s.Tables},{s.Columns},{s.Indexes},"
                + $"{Ms(s.SnapshotMs)},{Ms(s.TreeMs)},{s.SnapshotObjectsQ},{s.SnapshotColumnsPerQ},"
                + $"{s.SnapshotIndexesPerQ},{s.SnapshotFkPerQ},{s.SnapshotColumnsBatch},{s.SnapshotIndexesBatch},"
                + $"{s.SnapshotFkBatch},{s.TreeColumnsQ},{s.TreeIndexesQ},{s.TreeFkQ},{totalTrips}");
        }

        await File.WriteAllLinesAsync(csvPath, csvLines, new UTF8Encoding(false));

        var summary = Summarize(stage, connectSw.Elapsed.TotalMilliseconds, containers.Count, container,
            objects.Count, kindGroups, queryable.Length, samples);
        var breakdownPath = Path.Combine(outPath, "timebreakdown.txt");
        await File.AppendAllTextAsync(breakdownPath, summary, new UTF8Encoding(false));

        Console.WriteLine(summary.TrimEnd());
        Console.WriteLine($"CSV={csvPath}");
        return 0;
    }

    private static string Summarize(
        string stage,
        double connectMs,
        int containerCount,
        string container,
        int objectCount,
        Dictionary<string, int> kindGroups,
        int queryableCount,
        IReadOnlyList<Sample> samples)
    {
        var snapshotMs = samples.Select(static s => s.SnapshotMs).ToArray();
        var treeMs = samples.Select(static s => s.TreeMs).ToArray();
        var totalMs = samples.Select(static s => s.SnapshotMs + s.TreeMs).ToArray();
        var totalTrips = samples.Select(static s => TotalTrips(s)).ToArray();

        var kindText = string.Join(" ", kindGroups.Select(static g => $"{g.Key}={g.Value}"));
        var first = samples[0];
        var sb = new StringBuilder();
        sb.AppendLine("================================================================");
        sb.AppendLine($"stage={stage}  reps={samples.Count}  time={DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"connect_ms={Ms(connectMs)}  containers={containerCount}  container={container}");
        sb.AppendLine($"objects={objectCount}  queryable(table|view)={queryableCount}  kinds: {kindText}");
        sb.AppendLine("--- 单次往返条数（首样本 / 均值） ---");
        sb.AppendLine($"  总 trips: 首={totalTrips[0]}  均值={totalTrips.Average():F1}");
        sb.AppendLine($"  快照段: objects={first.SnapshotObjectsQ} 逐条列={first.SnapshotColumnsPerQ} "
                       + $"逐条索引={first.SnapshotIndexesPerQ} 逐条外键={first.SnapshotFkPerQ} "
                       + $"批量列={first.SnapshotColumnsBatch} 批量索引={first.SnapshotIndexesBatch} 批量外键={first.SnapshotFkBatch}");
        sb.AppendLine($"  批量耗时(ms): 列={Ms(first.BatchColumnsMs)} 索引={Ms(first.BatchIndexesMs)} 外键={Ms(first.BatchFkMs)} 对象清单={Ms(first.ObjectsMs)}")
            .AppendLine($"  快照内部 LoadedIn={Ms(first.SnapshotLoadedInMs)}ms");
        sb.AppendLine($"  树段:   逐条列={first.TreeColumnsQ} 逐条索引={first.TreeIndexesQ} 逐条外键={first.TreeFkQ}");
        sb.AppendLine("--- 耗时中位 / P95（ms） ---");
        sb.AppendLine($"  snapshot: median={Ms(Percentile(snapshotMs, 50))}  p95={Ms(Percentile(snapshotMs, 95))}");
        sb.AppendLine($"  tree:     median={Ms(Percentile(treeMs, 50))}  p95={Ms(Percentile(treeMs, 95))}");
        sb.AppendLine($"  total:    median={Ms(Percentile(totalMs, 50))}  p95={Ms(Percentile(totalMs, 95))}");
        sb.AppendLine();
        return sb.ToString();
    }

    private static async Task RunDiagnosticsAsync()
    {
        Console.OutputEncoding = Encoding.UTF8;
        var factory = new PostgresProviderFactory();
        await using var session = await factory.OpenAsync(
            new ConnectionProfile("postgres", "perf-diag", ConnectionString), CancellationToken.None);

        var version = await session.ExecuteAsync("select version()", CancellationToken.None);
        Console.WriteLine($"PG version: {version.Rows[0][0]}");

        var objects = await session.GetObjectsAsync("public", CancellationToken.None);
        var tableNames = objects
            .Where(static o => o.Kind is "table" or "view")
            .Select(static o => o.Name)
            .ToArray();

        var rtts = new List<double>();
        for (var i = 0; i < 5; i++)
        {
            var sw = Stopwatch.StartNew();
            await session.PingAsync(CancellationToken.None);
            rtts.Add(sw.Elapsed.TotalMilliseconds);
        }

        Console.WriteLine($"RTT ping median={Ms(Percentile(rtts.OrderBy(x => x).ToArray(), 50))}ms tables={tableNames.Length}");

        var batchCols = new List<double>();
        var batchIdx = new List<double>();
        var batchFk = new List<double>();
        for (var i = 0; i < 3; i++)
        {
            var sw = Stopwatch.StartNew();
            var cols = await session.GetColumnsByContainerAsync("public", CancellationToken.None);
            batchCols.Add(sw.Elapsed.TotalMilliseconds);
            var colRows = cols.Values.Sum(static list => list.Count);

            sw = Stopwatch.StartNew();
            var idx = await session.GetIndexesByContainerAsync("public", CancellationToken.None);
            batchIdx.Add(sw.Elapsed.TotalMilliseconds);
            var idxRows = idx.Values.Sum(static list => list.Count);

            sw = Stopwatch.StartNew();
            var fk = await session.GetForeignKeysByContainerAsync("public", CancellationToken.None);
            batchFk.Add(sw.Elapsed.TotalMilliseconds);
            var fkRows = fk.Values.Sum(static list => list.Count);

            if (i == 2)
            {
                Console.WriteLine($"batch: columns={colRows} indexes={idxRows} fk={fkRows}");
            }
        }

        Console.WriteLine($"batch columns median={Ms(Percentile(batchCols.OrderBy(x => x).ToArray(), 50))}ms");
        Console.WriteLine($"batch indexes median={Ms(Percentile(batchIdx.OrderBy(x => x).ToArray(), 50))}ms");
        Console.WriteLine($"batch fk median={Ms(Percentile(batchFk.OrderBy(x => x).ToArray(), 50))}ms");

        var perCols = new List<double>();
        var perIdx = new List<double>();
        var perFk = new List<double>();
        foreach (var table in tableNames)
        {
            var sw = Stopwatch.StartNew();
            await session.GetColumnsAsync("public", table, CancellationToken.None);
            perCols.Add(sw.Elapsed.TotalMilliseconds);

            sw = Stopwatch.StartNew();
            await session.GetIndexesAsync("public", table, CancellationToken.None);
            perIdx.Add(sw.Elapsed.TotalMilliseconds);

            sw = Stopwatch.StartNew();
            await session.GetForeignKeysAsync("public", table, CancellationToken.None);
            perFk.Add(sw.Elapsed.TotalMilliseconds);
        }

        Console.WriteLine($"per-table columns total={Ms(perCols.Sum())} median={Ms(Percentile(perCols.OrderBy(x => x).ToArray(), 50))}ms");
        Console.WriteLine($"per-table indexes total={Ms(perIdx.Sum())} median={Ms(Percentile(perIdx.OrderBy(x => x).ToArray(), 50))}ms");
        Console.WriteLine($"per-table fk total={Ms(perFk.Sum())} median={Ms(Percentile(perFk.OrderBy(x => x).ToArray(), 50))}ms");
    }

    private static int TotalTrips(Sample s) =>
        s.SnapshotObjectsQ + s.SnapshotColumnsPerQ + s.SnapshotIndexesPerQ + s.SnapshotFkPerQ
        + s.SnapshotColumnsBatch + s.SnapshotIndexesBatch + s.SnapshotFkBatch
        + s.TreeColumnsQ + s.TreeIndexesQ + s.TreeFkQ;

    private static string Arg(string[] args, string name, string fallback)
    {
        var key = "--" + name;
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return fallback;
    }

    private static string ResolveRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DataSurf.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? Directory.GetCurrentDirectory();
    }

    private static string Ms(double value) => value.ToString("F1", CultureInfo.InvariantCulture);

    private static double Percentile(double[] sorted, double percentile)
    {
        var n = sorted.Length;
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

    private sealed record Sample(
        int Round,
        int Objects,
        int Queryable,
        int Tables,
        int Columns,
        int Indexes,
        double SnapshotMs,
        double TreeMs,
        int SnapshotObjectsQ,
        int SnapshotColumnsPerQ,
        int SnapshotIndexesPerQ,
        int SnapshotFkPerQ,
        int SnapshotColumnsBatch,
        int SnapshotIndexesBatch,
        int SnapshotFkBatch,
        double BatchColumnsMs,
        double BatchIndexesMs,
        double BatchFkMs,
        double ObjectsMs,
        double SnapshotLoadedInMs,
        int TreeColumnsQ,
        int TreeIndexesQ,
        int TreeFkQ);
}
