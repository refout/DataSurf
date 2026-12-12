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

        if (args.Contains("--plans"))
        {
            await RunPlansAsync(Arg(args, "plans", "before"));
            return 0;
        }

        if (args.Contains("--parity"))
        {
            await RunParityAsync();
            return 0;
        }

        if (args.Contains("--segments"))
        {
            await RunSegmentsAsync();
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
            + "snapshot_indexes_batch,snapshot_fk_batch,tree_columns_q,tree_indexes_q,tree_fk_q,total_trips,"
            + "batch_columns_ms,batch_indexes_ms,batch_fk_ms,objects_ms",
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
                + $"{s.SnapshotFkBatch},{s.TreeColumnsQ},{s.TreeIndexesQ},{s.TreeFkQ},{totalTrips},"
                + $"{Ms(s.BatchColumnsMs)},{Ms(s.BatchIndexesMs)},{Ms(s.BatchFkMs)},{Ms(s.ObjectsMs)}");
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
        var segCols = samples.Select(static s => s.BatchColumnsMs).OrderBy(x => x).ToArray();
        var segIdx = samples.Select(static s => s.BatchIndexesMs).OrderBy(x => x).ToArray();
        var segFk = samples.Select(static s => s.BatchFkMs).OrderBy(x => x).ToArray();
        var segObj = samples.Select(static s => s.ObjectsMs).OrderBy(x => x).ToArray();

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
            .AppendLine($"  分项中位/P95(ms): 列={Ms(Percentile(segCols,50))}/{Ms(Percentile(segCols,95))} "
                       + $"索引={Ms(Percentile(segIdx,50))}/{Ms(Percentile(segIdx,95))} "
                       + $"外键={Ms(Percentile(segFk,50))}/{Ms(Percentile(segFk,95))} "
                       + $"对象={Ms(Percentile(segObj,50))}/{Ms(Percentile(segObj,95))}")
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

        var typeRows = await session.ExecuteAsync(
            """
            select c.data_type as old_type,
                   format_type(a.atttypid, a.atttypmod) as new_type,
                   count(*)
            from information_schema.columns c
            join pg_namespace n on n.nspname = c.table_schema
            join pg_class cl on cl.relname = c.table_name and cl.relnamespace = n.oid
            join pg_attribute a on a.attrelid = cl.oid and a.attnum = c.ordinal_position
            where c.table_schema = 'public'
            group by 1, 2
            order by 1
            """,
            CancellationToken.None);
        Console.WriteLine("--- 类型标签对照（old information_schema.data_type | new format_type | 列数） ---");
        foreach (var row in typeRows.Rows)
        {
            Console.WriteLine($"  {row[0]} | {row[1]} | {row[2]}");
        }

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

    // 旧（information_schema）批量列 SQL 参考文本，仅用于取证探针做新旧对照，不进产品代码。
    private const string OldColumnsSql = """
        select c.column_name,
               case
                   when c.character_maximum_length is not null
                       then c.data_type || '(' || c.character_maximum_length || ')'
                   when c.data_type = 'numeric' and c.numeric_precision is not null
                       then c.data_type || '(' || c.numeric_precision || ',' || coalesce(c.numeric_scale, 0) || ')'
                   else c.data_type
               end as data_type,
               (coalesce(c.is_nullable, 'YES') = 'YES'),
               c.ordinal_position,
               exists (
                   select 1
                   from information_schema.table_constraints tc
                   join information_schema.key_column_usage k
                     on k.constraint_name = tc.constraint_name
                    and k.constraint_schema = tc.constraint_schema
                   where tc.constraint_type = 'PRIMARY KEY'
                     and tc.table_schema = c.table_schema
                     and tc.table_name = c.table_name
                     and k.column_name = c.column_name
               ) as is_primary_key,
               (coalesce(c.is_identity, 'NO') = 'YES' or coalesce(c.column_default, '') like 'nextval%') as is_identity,
               col_description((quote_ident(c.table_schema) || '.' || quote_ident(c.table_name))::regclass, c.ordinal_position) as comment,
               c.column_default,
               att.attgenerated::text,
               c.table_name
        from information_schema.columns c
        join pg_namespace n on n.nspname = c.table_schema
        join pg_class cl on cl.relname = c.table_name and cl.relnamespace = n.oid
        join pg_attribute att on att.attrelid = cl.oid and att.attnum = c.ordinal_position
        where c.table_schema = @schema
        order by c.table_name, c.ordinal_position
        """;

    // 新（pg_catalog 直连）批量列 SQL 参考文本，与产品代码 PostgresProviderFactory.Session.Batch.cs 保持一致。
    private const string NewColumnsSql = """
        select a.attname,
               format_type(a.atttypid, a.atttypmod) as data_type,
               (not a.attnotnull) as is_nullable,
               a.attnum,
               coalesce(pk.is_pk, false) as is_primary_key,
               coalesce((a.attidentity <> '' or pg_get_expr(ad.adbin, a.attrelid) like 'nextval%'), false) as is_identity,
               col_description(a.attrelid, a.attnum) as comment,
               pg_get_expr(ad.adbin, a.attrelid) as default_value,
               a.attgenerated::text,
               cl.relname as table_name
        from pg_class cl
        join pg_namespace n on n.oid = cl.relnamespace
        join pg_attribute a on a.attrelid = cl.oid and a.attnum > 0 and not a.attisdropped
        left join pg_attrdef ad on ad.adrelid = cl.oid and ad.adnum = a.attnum
        left join (
            select ix.indrelid, k.attnum, true as is_pk
            from pg_index ix
            join lateral unnest(ix.indkey) with ordinality as k(attnum, ord) on true
            where ix.indisprimary
        ) pk on pk.indrelid = cl.oid and pk.attnum = a.attnum
        where n.nspname = @schema
          and cl.relkind in ('r', 'p', 'v', 'm')
        order by cl.relname, a.attnum
        """;

    private const string IndexesReferenceSql = """
        select t.relname,
               i.relname,
               ix.indisunique,
               ix.indisprimary,
               a.attname
        from pg_index ix
        join pg_class i on i.oid = ix.indexrelid
        join pg_class t on t.oid = ix.indrelid
        join pg_namespace n on n.oid = t.relnamespace
        join lateral unnest(ix.indkey) with ordinality as k(attnum, ord) on true
        join pg_attribute a on a.attrelid = t.oid and a.attnum = k.attnum
        where n.nspname = @schema
        order by t.relname, i.relname, k.ord
        """;

    private const string ForeignKeysReferenceSql = """
        select cl.relname,
               con.conname,
               att.attname,
               fn.nspname,
               fcl.relname,
               fatt.attname
        from pg_constraint con
        join pg_class cl on cl.oid = con.conrelid
        join pg_namespace n on n.oid = cl.relnamespace
        join pg_class fcl on fcl.oid = con.confrelid
        join pg_namespace fn on fn.oid = fcl.relnamespace
        join lateral unnest(con.conkey, con.confkey) as k(attnum, fattnum) on true
        join pg_attribute att on att.attrelid = con.conrelid and att.attnum = k.attnum
        join pg_attribute fatt on fatt.attrelid = con.confrelid and fatt.attnum = k.fattnum
        where con.contype = 'f'
          and n.nspname = @schema
        order by cl.relname, con.conname, att.attnum
        """;

    private static async Task RunPlansAsync(string stage)
    {
        var factory = new PostgresProviderFactory();
        await using var session = await factory.OpenAsync(
            new ConnectionProfile("postgres", "perf-plans", ConnectionString), CancellationToken.None);

        var plans = new List<string>
        {
            $"PG 元数据查询执行计划（{stage}）  time={DateTime.Now:yyyy-MM-dd HH:mm:ss}",
            $"probe: public / datasurf_probe",
            string.Empty,
        };

        var columnsSql = stage.Equals("after", StringComparison.OrdinalIgnoreCase) ? NewColumnsSql : OldColumnsSql;
        var cases = new (string Label, string Sql)[]
        {
            ("columns（批量列）", columnsSql),
            ("indexes（批量索引）", IndexesReferenceSql),
            ("foreignKeys（批量外键）", ForeignKeysReferenceSql),
        };

        foreach (var (label, sql) in cases)
        {
            plans.Add($"===== {label} =====");
            var explain = "EXPLAIN (ANALYZE, BUFFERS) " + sql.Replace("@schema", "'public'");
            var result = await session.ExecuteAsync(explain, CancellationToken.None);
            foreach (var row in result.Rows)
            {
                plans.Add(row[0]?.ToString() ?? string.Empty);
            }

            plans.Add(string.Empty);
        }

        var root = ResolveRepoRoot();
        var outPath = Path.Combine(root, "artifacts", "perf-tree", $"pg-plans-{stage}.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        await File.WriteAllLinesAsync(outPath, plans, new UTF8Encoding(false));
        Console.WriteLine($"plans written: {outPath}");
    }

    private static async Task RunSegmentsAsync()
    {
        var factory = new PostgresProviderFactory();
        await using var session = await factory.OpenAsync(
            new ConnectionProfile("postgres", "perf-segments", ConnectionString), CancellationToken.None);

        const int reps = 5;
        var oldCols = await TimeSqlAsync(session, OldColumnsSql, reps);
        var newCols = await TimeSqlAsync(session, NewColumnsSql, reps);
        var idxRef = await TimeSqlAsync(session, IndexesReferenceSql, reps);
        var fkRef = await TimeSqlAsync(session, ForeignKeysReferenceSql, reps);

        var prodCols = await TimeProdAsync(() => session.GetColumnsByContainerAsync("public", CancellationToken.None), reps);
        var prodIdx = await TimeProdAsync(() => session.GetIndexesByContainerAsync("public", CancellationToken.None), reps);
        var prodFk = await TimeProdAsync(() => session.GetForeignKeysByContainerAsync("public", CancellationToken.None), reps);

        string Row(string label, double[] t) =>
            $"{label,-18} median={Ms(Percentile(t, 50)),7}  p95={Ms(Percentile(t, 95)),7}  samples=[{string.Join(",", t.Select(Ms))}]";

        var sb = new StringBuilder();
        sb.AppendLine("PG 元数据分项耗时直测（old information_schema vs new pg_catalog）  time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("probe: public / datasurf_probe  reps=" + reps + "（含首轮冷读，中位/P95 秩 1+(N-1)*0.95）");
        sb.AppendLine();
        sb.AppendLine(Row("columns-old", oldCols));
        sb.AppendLine(Row("columns-new", newCols));
        sb.AppendLine(Row("columns-prod", prodCols));
        sb.AppendLine(Row("indexes-ref", idxRef));
        sb.AppendLine(Row("indexes-prod", prodIdx));
        sb.AppendLine(Row("foreignKeys-ref", fkRef));
        sb.AppendLine(Row("foreignKeys-prod", prodFk));
        sb.AppendLine();
        sb.AppendLine($"columns 中位 {Ms(Percentile(oldCols,50))} → {Ms(Percentile(newCols,50))} ms，"
                     + $"P95 {Ms(Percentile(oldCols,95))} → {Ms(Percentile(newCols,95))} ms。");

        var root = ResolveRepoRoot();
        var outPath = Path.Combine(root, "artifacts", "perf-tree", "segment-breakdown.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        await File.WriteAllTextAsync(outPath, sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(sb.ToString().TrimEnd());
        Console.WriteLine($"segments written: {outPath}");
    }

    private static async Task<double[]> TimeProdAsync(Func<Task> body, int reps)
    {
        var timings = new List<double>();
        for (var i = 0; i < reps; i++)
        {
            var sw = Stopwatch.StartNew();
            await body();
            sw.Stop();
            timings.Add(sw.Elapsed.TotalMilliseconds);
        }

        return timings.OrderBy(x => x).ToArray();
    }

    private static async Task<double[]> TimeSqlAsync(IDbSession session, string sql, int reps)
    {
        var timings = new List<double>();
        for (var i = 0; i < reps; i++)
        {
            var sw = Stopwatch.StartNew();
            await session.ExecuteAsync(sql.Replace("@schema", "'public'"), CancellationToken.None);
            sw.Stop();
            timings.Add(sw.Elapsed.TotalMilliseconds);
        }

        return timings.OrderBy(x => x).ToArray();
    }

    private static async Task RunParityAsync()
    {
        var factory = new PostgresProviderFactory();
        await using var session = await factory.OpenAsync(
            new ConnectionProfile("postgres", "perf-parity", ConnectionString), CancellationToken.None);

        var oldRows = await session.ExecuteAsync(OldColumnsSql.Replace("@schema", "'public'"), CancellationToken.None);
        var newRows = await session.ExecuteAsync(NewColumnsSql.Replace("@schema", "'public'"), CancellationToken.None);

        var oldMap = ReadColumns(oldRows.Rows);
        var newMap = ReadColumns(newRows.Rows);

        var diffs = new List<string>();
        foreach (var key in oldMap.Keys.Where(k => !newMap.ContainsKey(k)).OrderBy(k => k))
        {
            diffs.Add($"[only-old] {key}");
        }

        foreach (var key in newMap.Keys.Where(k => !oldMap.ContainsKey(k)).OrderBy(k => k))
        {
            diffs.Add($"[only-new] {key}");
        }

        foreach (var key in oldMap.Keys.Where(newMap.ContainsKey).OrderBy(k => k))
        {
            var old = oldMap[key];
            var @new = newMap[key];
            var fields = new[] { "name", "type", "nullable", "ordinal", "pk", "identity", "comment", "default", "generated" };
            for (var i = 0; i < fields.Length; i++)
            {
                if (!string.Equals(old[i], @new[i], StringComparison.Ordinal))
                {
                    diffs.Add($"[field] {key} {fields[i]}: old='{old[i]}' new='{@new[i]}'");
                }
            }
        }

        // 索引 / 外键：参照 SQL 与产品批量方法逐条比对（SQL 未改，核验标记来源一致）。
        var indexRef = await session.ExecuteAsync(IndexesReferenceSql.Replace("@schema", "'public'"), CancellationToken.None);
        var fkRef = await session.ExecuteAsync(ForeignKeysReferenceSql.Replace("@schema", "'public'"), CancellationToken.None);
        var indexProduct = await session.GetIndexesByContainerAsync("public", CancellationToken.None);
        var fkProduct = await session.GetForeignKeysByContainerAsync("public", CancellationToken.None);

        var indexRefRows = indexRef.Rows
            .Select(r => $"{Str(r[0])}|{Str(r[1])}|{Str(r[4])}")
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();
        var indexProductRows = indexProduct
            .SelectMany(kv => kv.Value.SelectMany(idx => idx.Columns.Select(col => $"{kv.Key}|{idx.Name}|{col}")))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();
        var indexDiff = indexRefRows.Except(indexProductRows, StringComparer.Ordinal)
            .Concat(indexProductRows.Except(indexRefRows, StringComparer.Ordinal))
            .ToList();

        var fkRefRows = fkRef.Rows
            .Select(r => $"{Str(r[0])}|{Str(r[1])}|{Str(r[2])}|{Str(r[3])}|{Str(r[4])}|{Str(r[5])}")
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();
        var fkProductRows = fkProduct
            .SelectMany(kv => kv.Value.Select(f => $"{kv.Key}|{f.Name}|{f.Column}|{f.RefContainer}|{f.RefTable}|{f.RefColumn}"))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();
        var fkDiff = fkRefRows.Except(fkProductRows, StringComparer.Ordinal)
            .Concat(fkProductRows.Except(fkRefRows, StringComparer.Ordinal))
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("PG 元数据新旧实现逐字段比对（parity old vs new）  time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("probe: public / datasurf_probe");
        sb.AppendLine();
        sb.AppendLine($"columns: old={oldMap.Count}  new={newMap.Count}  field/key diffs={diffs.Count}");
        sb.AppendLine($"indexes: reference={indexRefRows.Count}  product={indexProductRows.Count}  row diffs={indexDiff.Count}");
        sb.AppendLine($"foreignKeys: reference={fkRefRows.Count}  product={fkProductRows.Count}  row diffs={fkDiff.Count}");
        sb.AppendLine();
        if (diffs.Count == 0 && indexDiff.Count == 0 && fkDiff.Count == 0)
        {
            sb.AppendLine("VERDICT: PASS — 全部字段 / 标记逐条一致，diff=0。");
        }
        else
        {
            sb.AppendLine("VERDICT: FAIL — 存在不一致，明细如下：");
            foreach (var d in diffs)
            {
                sb.AppendLine("  " + d);
            }

            foreach (var d in indexDiff)
            {
                sb.AppendLine("  [index] " + d);
            }

            foreach (var d in fkDiff)
            {
                sb.AppendLine("  [fk] " + d);
            }
        }

        var root = ResolveRepoRoot();
        var outPath = Path.Combine(root, "artifacts", "perf-tree", "parity-old-vs-new.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        await File.WriteAllTextAsync(outPath, sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(sb.ToString().TrimEnd());
        Console.WriteLine($"parity written: {outPath}");
    }

    private static Dictionary<string, string[]> ReadColumns(IReadOnlyList<object?[]> rows)
    {
        var map = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var table = Str(row[9]);
            var ordinal = Str(row[3]);
            var key = $"{table}#{ordinal}";
            map[key] = Enumerable.Range(0, 9).Select(i => Str(row[i])).ToArray();
        }

        return map;
    }

    private static string Str(object? value) =>
        value is null ? string.Empty : value is bool b ? (b ? "true" : "false") : value.ToString()!.Trim();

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
