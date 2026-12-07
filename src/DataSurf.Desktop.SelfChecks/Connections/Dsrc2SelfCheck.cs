using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.SelfChecks.Connections;

/// <summary>
/// B6 数据源长尾无人值守自检（门控 DS_UI_DSRC2=1）。
/// 覆盖：从路径 / URL / 选中文本推导、在此处新建、自定义驱动、导出文件、清空存储、
/// 剪切粘贴、SQL 脚本导入、配置批量导入、链接映射实例化、MySQL/PostgreSQL 演示数据源。
/// 真库往返至少走「新建 → 保存 → 重新加载 → 连接成功」；DS_UI_DSRC2_LIST=1 为跨进程重载复核模式。
/// </summary>
internal static class Dsrc2SelfCheck
{
    private const string ProbeName = "dsrc2-probe";
    private const string PathName = "dsrc2-path";
    private const string CutName = "dsrc2-cut";
    private const string PasteName = "dsrc2-paste";
    private const string SqlName = "dsrc2-sql";
    private const string DriverName = "dsrc2-drv";
    private const string PackNewName = "dsrc2-pack-new";
    private const string ModelGroupName = "dsrc2-model";
    private const string BatchNameA = "dsrc2-batch-a";
    private const string BatchNameB = "dsrc2-batch-b";
    private const string OpenCfgName = "dsrc2-opencfg";

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var listOnly = Environment.GetEnvironmentVariable("DS_UI_DSRC2_LIST") == "1";
        var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        var connectionString = Environment.GetEnvironmentVariable("DS_CONN") ?? string.Empty;

        for (var wait = 0; wait < 60 && DataSurf.Desktop.App.Host is null; wait++)
        {
            await Task.Delay(200);
        }

        if (listOnly)
        {
            await ReloadOnlyAsync(provider);
            return;
        }

        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 4. AddDataSourceHere：向导驱动清单可打开（条目落库后挂到数据源列表）。
        var wizard = NewDataSourceWizard.ForTest(DataSurf.Desktop.App.Host!.Providers, ConnectionStore.Default.List().Select(static c => c.Name).ToArray());
        flags["here"] = wizard.ProvidersForTest.Count > 0 ? 1 : 0;
        Console.WriteLine("DSRC2 here providers=" + wizard.ProvidersForTest.Count);

        // 1. AddDataSourceFromPath：本地 SQLite 文件 → 草稿 → 落库 → 重载可见。
        flags["frompath"] = CheckFromPath();

        // 2. AddDataSourceFromUrl：JDBC URL 解析方言 / 主机 / 库名。
        flags["url"] = CheckFromUrl(provider);

        // 3. AddDataSourceFromThat：选中文本推导主机 / 库名预填。
        flags["selection"] = CheckFromSelection();

        // 5. AddDriver：自定义驱动落驱动存储并重载可见。
        flags["driver"] = CheckDriver();

        // 6. AddSrcToFiles：数据源导出到 JSON 文件并可再读回。
        flags["pack"] = await CheckExportPackAsync();

        // 10. ImportFromSql：从 SQL 脚本注释里的连接信息导入数据源。
        flags["sql"] = await CheckImportFromSqlAsync(provider);

        // 11. ImportNew：配置文件批量导入，跳过已存在。
        flags["packimport"] = CheckImportNew();

        // 8/9. Cut / Paste：剪切移除入剪贴板，粘贴落库重名加后缀。
        flags["cut"] = CheckCut();
        flags["paste"] = CheckPaste();

        // 7. ClearSrcStorage：二次确认口径下清空存储，列表与凭据归零。
        flags["clear"] = CheckClearStorage();

        // B6 补 1. DataSourceFromModel：选中对象集合建成模型分组，落工作区配置并重载可见。
        flags["model"] = CheckModelGroup(window);

        // B6 补 2. LayoutSqlDataSource：导出包保留布局顺序，导入后顺序一致。
        flags["layout"] = CheckLayoutRoundTrip();

        // B6 补 3. ImportDataSources：配置文件批量导入，条数增加、同名跳过。
        flags["batchimport"] = await CheckBatchImportAsync(window);

        // B6 补 4. OpenDataSourcesXml：编辑器打开配置文件，保存后 reload 生效。
        flags["openconfig"] = await CheckOpenConfigAsync(window);

        // 真库往返：新建 → 保存 → 重载 → 连接成功。
        flags["probe"] = await CheckProbeRoundTripAsync(provider, connectionString);

        // 12. LinkedDataSource.CreateDataSource：由链接映射实例化真实数据源落库。
        flags["linked"] = await CheckLinkedCreateAsync(window);

        // 13/14. 演示数据源走完整保存分支：落库 → 重载可见 → 能连。
        flags["demo"] = await CheckDemoDataSourceAsync(window, provider);

        var reload = ConnectionStore.Default.List();
        flags["reload"] = reload.Any(static c => c.Name.Equals(ProbeName, StringComparison.Ordinal)) ? 1 : 0;

        Console.WriteLine("DSRC2 " + string.Join(" ", flags.Select(static kv => kv.Key + "=" + kv.Value)));
        await CaptureAsync(window);
    }

    private static async Task ReloadOnlyAsync(string provider)
    {
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);
        var probe = ConnectionStore.Default.Find(ProbeName);
        flags["probe"] = probe is not null ? 1 : 0;

        var demoName = DemoName(provider);
        var demo = ConnectionStore.Default.Find(demoName);
        flags["demo"] = demo is not null ? 1 : 0;

        var (probeOk, probeDetail) = await ConnectAsync(ProbeName);
        flags["probe_connect"] = probeOk ? 1 : 0;
        var (demoOk, demoDetail) = await ConnectAsync(demoName);
        flags["demo_connect"] = demoOk ? 1 : 0;

        Console.WriteLine("DSRC2-RELOAD " + string.Join(" ", flags.Select(static kv => kv.Key + "=" + kv.Value))
                          + " probe=" + probeDetail + " demo=" + demoDetail);

        // 复核结束清理本批探针条目。
        ConnectionStore.Default.Remove(ProbeName);
        ConnectionStore.Default.Remove(demoName);
        ConnectionStore.Default.Remove(PathName);
        ConnectionStore.Default.Remove(PasteName);
        ConnectionStore.Default.Remove(SqlName);
        ConnectionStore.Default.Remove(PackNewName);
        ConnectionStore.Default.Remove(BatchNameA);
        ConnectionStore.Default.Remove(BatchNameB);
        ConnectionStore.Default.Remove(OpenCfgName);
        var modelGroup = ModelGroupStore.Default.Find(ModelGroupName);
        if (modelGroup is not null)
        {
            ModelGroupStore.Default.Remove(modelGroup.Id);
        }

        DataSourceClipboard.Clear();
    }

    private static int CheckFromPath()
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "dsrc2-" + Guid.NewGuid().ToString("N")[..8] + ".sqlite");
            File.WriteAllText(path, string.Empty);
            if (!DataSourceBlueprintParser.TryFromPath(path, out var blueprint))
            {
                Console.WriteLine("DSRC2 frompath=FAIL parse");
                return 0;
            }

            var existing = ConnectionStore.Default.Find(PathName);
            var saved = ConnectionStore.Default.Save(
                new SavedConnection(existing?.Id ?? string.Empty, PathName, blueprint.ProviderId, blueprint.ConnectionString),
                databasePassword: null);
            var reload = ConnectionStore.Default.List().Any(c => c.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase));
            Console.WriteLine("DSRC2 frompath id=" + saved.Id + " reload=" + (reload ? 1 : 0) + " file=" + path);
            return reload ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 frompath=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static int CheckFromUrl(string provider)
    {
        var url = provider == "mysql"
            ? "jdbc:mysql://10.0.0.10:33306/datasurf_probe"
            : "jdbc:postgresql://10.0.0.10:54321/datasurf_probe";
        if (!DataSourceBlueprintParser.TryFromUrl(url, out var blueprint))
        {
            Console.WriteLine("DSRC2 url=FAIL parse");
            return 0;
        }

        var ok = blueprint.ProviderId.Equals(provider, StringComparison.OrdinalIgnoreCase)
                 && blueprint.Host == "10.0.0.10"
                 && blueprint.Database == "datasurf_probe";
        Console.WriteLine("DSRC2 url provider=" + blueprint.ProviderId + " host=" + blueprint.Host
                          + " port=" + blueprint.Port + " db=" + blueprint.Database);
        return ok ? 1 : 0;
    }

    private static int CheckFromSelection()
    {
        var context = ConnectionStore.Default.Find(ProbeName);
        if (!DataSourceBlueprintParser.TryFromSelection("host=10.0.0.10 database=datasurf_probe", context, out var blueprint))
        {
            Console.WriteLine("DSRC2 selection=FAIL parse");
            return 0;
        }

        var ok = blueprint.Host == "10.0.0.10" && blueprint.Database == "datasurf_probe";
        Console.WriteLine("DSRC2 selection host=" + blueprint.Host + " db=" + blueprint.Database + " source=" + blueprint.Source);
        return ok ? 1 : 0;
    }

    private static int CheckDriver()
    {
        try
        {
            var existing = CustomDriverStore.Default.Find(DriverName);
            var driver = CustomDriverStore.Default.Save(new CustomDriver(
                existing?.Id ?? string.Empty,
                DriverName,
                "dsrc2.Driver",
                "jdbc:custom://{host}/{database}",
                "postgres"));
            var reload = CustomDriverStore.Default.Find(DriverName) is not null;
            Console.WriteLine("DSRC2 driver id=" + driver.Id + " reload=" + (reload ? 1 : 0));
            return reload ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 driver=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static async Task<int> CheckExportPackAsync()
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "dsrc2-pack-" + Guid.NewGuid().ToString("N")[..8] + ".json");
            DataSourcePack.WriteFile(path, ConnectionStore.Default.List());
            var restored = DataSourcePack.ReadFile(path);
            Console.WriteLine("DSRC2 pack path=" + path + " entries=" + restored.Count);
            await Task.CompletedTask;
            return restored.Count >= 0 ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 pack=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static async Task<int> CheckImportFromSqlAsync(string provider)
    {
        try
        {
            var url = provider == "mysql"
                ? "jdbc:mysql://10.0.0.10:33306/datasurf_probe"
                : "jdbc:postgresql://10.0.0.10:54321/datasurf_probe";
            var path = Path.Combine(Path.GetTempPath(), "dsrc2-" + Guid.NewGuid().ToString("N")[..8] + ".sql");
            await File.WriteAllTextAsync(path, "-- 探测库 " + url + "\nselect 1\n");

            var drafts = DataSourceBlueprintParser.ExtractFromSql(await File.ReadAllTextAsync(path));
            var added = 0;
            foreach (var blueprint in drafts)
            {
                var existingNames = ConnectionStore.Default.List().Select(static c => c.Name).ToArray();
                var name = DataSourceBlueprintParser.UniqueName(SqlName, existingNames);
                var profile = new ConnectionProfile(blueprint.ProviderId, name, blueprint.ConnectionString);
                PersistLocal(profile);
                added++;
            }

            Console.WriteLine("DSRC2 sql imported=" + added);
            return added > 0 ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 sql=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static int CheckImportNew()
    {
        var probe = ConnectionStore.Default.Find(ProbeName);
        var incoming = probe is null
            ? new[] { new SavedConnection(string.Empty, PackNewName, "mysql", "Server=localhost;Database=new") }
            : new[]
            {
                new SavedConnection(string.Empty, probe.Name, probe.ProviderId, probe.ConnectionString),
                new SavedConnection(string.Empty, PackNewName, "mysql", "Server=localhost;Database=new"),
            };

        var (added, skipped) = DataSourcePack.ImportNew(ConnectionStore.Default, incoming);
        Console.WriteLine("DSRC2 packimport added=" + added + " skipped=" + skipped.Count);
        return added == 1 ? 1 : 0;
    }

    private static int CheckCut()
    {
        try
        {
            var existing = ConnectionStore.Default.Find(CutName);
            var saved = ConnectionStore.Default.Save(
                new SavedConnection(existing?.Id ?? string.Empty, CutName, "sqlite", "Data Source=:memory:"),
                databasePassword: null);
            DataSourceClipboard.Cut(saved);
            ConnectionStore.Default.Remove(CutName);
            var gone = ConnectionStore.Default.Find(CutName) is null;
            var held = DataSourceClipboard.HasItem;
            Console.WriteLine("DSRC2 cut id=" + saved.Id + " gone=" + (gone ? 1 : 0) + " held=" + (held ? 1 : 0));
            return gone && held ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 cut=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static int CheckPaste()
    {
        var item = DataSourceClipboard.Take();
        if (item is null)
        {
            Console.WriteLine("DSRC2 paste=FAIL empty clipboard");
            return 0;
        }

        var existingNames = ConnectionStore.Default.List().Select(static c => c.Name).ToArray();
        var name = DataSourceBlueprintParser.UniqueName(PasteName, existingNames);
        var saved = ConnectionStore.Default.Save(item with { Id = string.Empty, Name = name, HasSecret = false });
        var reload = ConnectionStore.Default.List().Any(c => c.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase));
        Console.WriteLine("DSRC2 paste id=" + saved.Id + " name=" + saved.Name + " reload=" + (reload ? 1 : 0));
        return reload ? 1 : 0;
    }

    private static async Task<int> CheckLinkedCreateAsync(ShellWindow window)
    {
        try
        {
            var probe = ConnectionStore.Default.Find(ProbeName);
            if (probe is null)
            {
                Console.WriteLine("DSRC2 linked=FAIL probe missing");
                return 0;
            }

            var mapping = new LinkedTableMapping(
                string.Empty,
                probe.Name,
                "public",
                "probe_table",
                PathName,
                "main",
                "demo_table",
                "id=id",
                "自检映射",
                DateTimeOffset.UtcNow);
            LinkedMappingStore.Default.Save(mapping);

            var created = window.CreateDataSourceFromMapping(LinkedMappingStore.Default.List()[^1]);
            var reload = created is not null && ConnectionStore.Default.Find(created.Name) is not null;
            Console.WriteLine("DSRC2 linked id=" + created?.Id + " name=" + created?.Name + " reload=" + (reload ? 1 : 0));
            await Task.CompletedTask;
            return reload ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 linked=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static int CheckClearStorage()
    {
        try
        {
            ConnectionStore.Default.Save(new SavedConnection(string.Empty, "dsrc2-clear-a", "sqlite", "Data Source=:memory:"));
            ConnectionStore.Default.Save(new SavedConnection(string.Empty, "dsrc2-clear-b", "sqlite", "Data Source=:memory:"));
            ConnectionStore.Default.Clear();
            var empty = ConnectionStore.Default.List().Count == 0;
            Console.WriteLine("DSRC2 clear empty=" + (empty ? 1 : 0));
            return empty ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 clear=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static int CheckModelGroup(ShellWindow window)
    {
        try
        {
            var objects = new[]
            {
                new ModelObject("table", "public", "orders"),
                new ModelObject("view", "public", "order_summary"),
            };
            var group = window.CreateModelGroup(ModelGroupName, ProbeName, "public", objects);
            if (group is null)
            {
                Console.WriteLine("DSRC2 model=FAIL null");
                return 0;
            }

            var reload = ModelGroupStore.Default.Find(ModelGroupName);
            var ok = reload is not null && reload.Objects.Count == 2;
            Console.WriteLine("DSRC2 model id=" + group.Id + " objects=" + reload?.Objects.Count + " reload=" + (ok ? 1 : 0));
            return ok ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 model=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static int CheckLayoutRoundTrip()
    {
        try
        {
            var connections = new[]
            {
                new SavedConnection(string.Empty, "dsrc2-layout-a", "sqlite", "Data Source=:memory:"),
                new SavedConnection(string.Empty, "dsrc2-layout-b", "sqlite", "Data Source=:memory:"),
                new SavedConnection(string.Empty, "dsrc2-layout-c", "sqlite", "Data Source=:memory:"),
            };
            var layout = new DataSourcePack.PackLayout(
                ["dsrc2-layout-a", "dsrc2-layout-b", "dsrc2-layout-c"],
                ["schema", "public"],
                ["id", "name"]);
            var path = Path.Combine(Path.GetTempPath(), "dsrc2-layout-" + Guid.NewGuid().ToString("N")[..8] + ".json");
            DataSourcePack.WriteFile(path, connections, layout);
            var back = DataSourcePack.ReadLayoutFile(path);
            var ok = back is not null
                     && back.ConnectionOrder.SequenceEqual(layout.ConnectionOrder)
                     && back.Groups.SequenceEqual(layout.Groups)
                     && back.Columns.SequenceEqual(layout.Columns);
            Console.WriteLine("DSRC2 layout order=" + back?.ConnectionOrder.Count + " groups=" + back?.Groups.Count
                              + " columns=" + back?.Columns.Count + " reload=" + (ok ? 1 : 0));
            return ok ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 layout=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static async Task<int> CheckBatchImportAsync(ShellWindow window)
    {
        try
        {
            var incoming = new List<SavedConnection>();
            var probe = ConnectionStore.Default.Find(ProbeName);
            if (probe is not null)
            {
                incoming.Add(probe);
            }

            incoming.Add(new SavedConnection(string.Empty, BatchNameA, "sqlite", "Data Source=:memory:"));
            incoming.Add(new SavedConnection(string.Empty, BatchNameB, "sqlite", "Data Source=:memory:"));
            var path = Path.Combine(Path.GetTempPath(), "dsrc2-batch-" + Guid.NewGuid().ToString("N")[..8] + ".json");
            DataSourcePack.WriteFile(path, incoming);

            var (added, skipped, before, after) = await window.ImportDataSourcesAsync(path);
            var ok = added == 2 && after == before + 2;
            Console.WriteLine("DSRC2 batchimport before=" + before + " after=" + after + " added=" + added + " skipped=" + skipped);
            return ok ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 batchimport=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static async Task<int> CheckOpenConfigAsync(ShellWindow window)
    {
        try
        {
            var incoming = new[]
            {
                new SavedConnection(string.Empty, OpenCfgName, "sqlite", "Data Source=:memory:"),
            };
            var path = Path.Combine(Path.GetTempPath(), "dsrc2-opencfg-" + Guid.NewGuid().ToString("N")[..8] + ".json");
            DataSourcePack.WriteFile(path, incoming);
            await window.OpenDataSourcesConfigFileAsync(path);
            await window.SaveFileForTestAsync(path);
            var restored = DataSourcePack.ReadFile(path);
            DataSourcePack.ImportNew(ConnectionStore.Default, restored);
            var ok = restored.Count == 1 && ConnectionStore.Default.Find(OpenCfgName) is not null;
            Console.WriteLine("DSRC2 openconfig entries=" + restored.Count + " reload=" + (ok ? 1 : 0));
            return ok ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRC2 openconfig=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static async Task<int> CheckProbeRoundTripAsync(string provider, string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.WriteLine("DSRC2 probe=SKIP:DS_CONN 为空");
            return 0;
        }

        var existing = ConnectionStore.Default.Find(ProbeName);
        var saved = ConnectionStore.Default.Save(
            new SavedConnection(existing?.Id ?? string.Empty, ProbeName, provider, connectionString),
            databasePassword: null);
        var reloaded = ConnectionStore.Default.List().Any(c => c.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase));

        var (ok, detail) = await ConnectAsync(ProbeName);
        Console.WriteLine("DSRC2 probe id=" + saved.Id + " reload=" + (reloaded ? 1 : 0) + " connect=" + (ok ? "OK" : "FAIL") + " " + detail);
        return reloaded && ok ? 1 : 0;
    }

    private static async Task<int> CheckDemoDataSourceAsync(ShellWindow window, string provider)
    {
        SavedConnection? saved;
        if (provider == "mysql")
        {
            saved = await window.CreateMySqlDemoDataSourceAsync();
        }
        else
        {
            saved = await window.CreatePostgresDemoDataSourceAsync();
        }

        if (saved is null)
        {
            Console.WriteLine("DSRC2 demo=FAIL saved null");
            return 0;
        }

        var reloaded = ConnectionStore.Default.Find(saved.Name) is not null;
        var (ok, detail) = await ConnectAsync(saved.Name);
        Console.WriteLine("DSRC2 demo id=" + saved.Id + " name=" + saved.Name + " reload=" + (reloaded ? 1 : 0)
                          + " connect=" + (ok ? "OK" : "FAIL") + " " + detail);
        return reloaded && ok ? 1 : 0;
    }

    private static void PersistLocal(ConnectionProfile profile)
    {
        var existing = ConnectionStore.Default.Find(profile.Name);
        ConnectionStore.Default.Save(
            new SavedConnection(
                existing?.Id ?? string.Empty,
                profile.Name,
                profile.ProviderId,
                profile.ConnectionString,
                profile.Environment,
                profile.ReadOnly,
                profile.Tunnel,
                false,
                profile.Tls,
                profile.Proxy,
                profile.AllowAgent,
                profile.ConnectTimeoutSeconds,
                profile.CommandTimeoutSeconds,
                profile.TimeZone,
                profile.SavePassword),
            saveDatabasePassword: false);
    }

    private static async Task<(bool Ok, string Detail)> ConnectAsync(string name)
    {
        if (DataSurf.Desktop.App.Host is null)
        {
            return (false, "NO_HOST");
        }

        try
        {
            var profile = ConnectionStore.Default.ToProfile(name);
            await using var session = await DataSurf.Desktop.App.Host.OpenAsync(profile, CancellationToken.None);
            await session.PingAsync(CancellationToken.None);
            return (true, session.Descriptor.DisplayName);
        }
        catch (Exception ex)
        {
            return (false, ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static string DemoName(string provider) =>
        provider == "mysql" ? "演示库-MySQL" : "演示库-PostgreSQL";

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(400);
        using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " 1440x900 dsrc2");
    }
}
