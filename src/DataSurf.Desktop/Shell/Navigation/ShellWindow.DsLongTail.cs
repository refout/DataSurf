using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B6 数据源长尾的外壳接线：从路径 / URL / 选中文本新建、自定义驱动、导出导入、
/// 剪切粘贴、清空存储、链接映射实例化与 MySQL/PostgreSQL 演示数据源。
/// 保存一律落 <see cref="ConnectionStore"/>，刷新走既有结构树与空态显隐。
/// </summary>
internal sealed partial class ShellWindow
{
    private static ConnectionStore DsStore => ConnectionStore.Default;

    // 1. DatabaseView.AddDataSourceFromPath：本地 DB 文件或连接串文件 → 落库并连接。
    internal async Task AddDataSourceFromPathAsync(string? explicitPath = null)
    {
        var path = explicitPath ?? await DataSurf.Desktop.Connections.Wizard.DataSourcePromptWindow.ShowAsync(
            this,
            "从路径新建数据源",
            "本地数据库文件，或写有连接串的文本文件路径",
            "D:\\data\\app.db");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (!DataSourceBlueprintParser.TryFromPath(path, out var blueprint))
        {
            SetStatus("无法从该路径识别数据源：" + path, error: true);
            return;
        }

        await SaveBlueprintAsync(blueprint, connect: true);
    }

    // 2. DatabaseView.AddDataSourceFromUrl：JDBC / scheme URL → 解析方言与库名 → 落库并连接。
    internal async Task AddDataSourceFromUrlAsync(string? explicitUrl = null)
    {
        var url = explicitUrl ?? await DataSurf.Desktop.Connections.Wizard.DataSourcePromptWindow.ShowAsync(
            this,
            "从 URL 新建数据源",
            "JDBC URL 或标准连接 URL",
            "jdbc:postgresql://10.0.0.10:54321/datasurf_probe");
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        if (!DataSourceBlueprintParser.TryFromUrl(url, out var blueprint))
        {
            SetStatus("无法解析该 URL：" + url, error: true);
            return;
        }

        await SaveBlueprintAsync(blueprint, connect: true);
    }

    // 3. DatabaseView.AddDataSourceFromThat：从当前选中文本 / 当前连接上下文推导预填。
    internal async Task AddDataSourceFromThatAsync()
    {
        var selected = _editor.SelectedText ?? string.Empty;
        var context = CurrentSavedConnection();
        if (!DataSourceBlueprintParser.TryFromSelection(selected, context, out var blueprint))
        {
            SetStatus("当前选不中可推导的数据源信息", error: true);
            return;
        }

        await SaveBlueprintAsync(blueprint, connect: false);
    }

    // 4. DatabaseView.AddDataSourceHere：在当前位置打开新建向导（条目落库后挂到数据源列表）。
    internal Task AddDataSourceHereAsync() => ShowNewDataSourceWizardAsync();

    // 5. DatabaseView.AddDriver：新增自定义驱动条目，落驱动存储并可被选用。
    internal void AddDriver()
    {
        DataSurf.Desktop.Connections.Dialog.CustomDriverDialog.ShowAsync(this, _providers, _ => RefreshSavedConnections());
    }

    // 6. DatabaseView.AddSrcToFiles：把数据源配置导出成可再导入的 JSON 文件（保留布局顺序）。
    internal async Task<string?> ExportDataSourcesToFileAsync(string? explicitPath = null, DataSourcePack.PackLayout? layout = null)
    {
        var path = explicitPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "导出数据源配置",
                SuggestedFileName = "datasurf-datasources.json",
                DefaultExtension = "json",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("DataSurf 数据源配置") { Patterns = new[] { "*.json" } },
                },
            });
            path = file?.TryGetLocalPath();
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var connections = SavedConnections();
        var resolvedLayout = layout ?? new DataSourcePack.PackLayout(
            connections.Select(static c => c.Name).ToArray(),
            Array.Empty<string>(),
            Array.Empty<string>());
        DataSourcePack.WriteFile(path, connections, resolvedLayout);
        SetStatus("已导出 " + connections.Count + " 个数据源到 " + path);
        return path;
    }

    // 7. DatabaseView.ClearSrcStorage：二次确认后清空全部数据源与凭据。
    internal async Task ClearSrcStorageAsync(bool confirm = true)
    {
        if (confirm)
        {
            var accepted = await ConfirmWindow.ShowAsync(
                this,
                "清空数据源存储",
                "确认清空全部已保存数据源？",
                "清空后列表为空，保存的凭据一并移除；此操作不可撤销。");
            if (!accepted)
            {
                return;
            }
        }

        DsStore.Clear();
        RefreshSavedConnections();
        SetStatus("数据源存储已清空");
    }

    // 8. DatabaseView.DataSourceCutAction：剪切数据源：原位置移除并进入剪贴板。
    internal void CutDataSource(SavedConnection connection)
    {
        DataSourceClipboard.Cut(connection);
        DsStore.Remove(connection.Name);
        RefreshSavedConnections();
        SetStatus("已剪切数据源：" + connection.Name);
    }

    // 9. DatabaseView.DataSourcePasteAction：粘贴数据源，重名加后缀。
    internal Task PasteDataSourceAsync()
    {
        var item = DataSourceClipboard.Take();
        if (item is null)
        {
            SetStatus("剪贴板里没有待粘贴的数据源", error: true);
            return Task.CompletedTask;
        }

        var existingNames = SavedConnections().Select(static connection => connection.Name).ToArray();
        var name = DataSourceBlueprintParser.UniqueName(item.Name, existingNames);
        var saved = DsStore.Save(item with { Id = string.Empty, Name = name, HasSecret = false });
        RefreshSavedConnections();
        SetStatus("已粘贴数据源：" + saved.Name);
        return Task.CompletedTask;
    }

    // 10. DatabaseView.ImportFromSql：从 SQL 脚本注释 / 文本里的连接信息导入数据源。
    internal async Task<int> ImportFromSqlFileAsync(string? explicitPath = null)
    {
        var path = explicitPath ?? await PickOpenFileAsync("SQL 脚本", "*.sql");
        if (string.IsNullOrWhiteSpace(path))
        {
            return 0;
        }

        var text = await File.ReadAllTextAsync(path);
        var blueprints = DataSourceBlueprintParser.ExtractFromSql(text);
        var added = 0;
        foreach (var blueprint in blueprints)
        {
            var existingNames = SavedConnections().Select(static connection => connection.Name).ToArray();
            var name = DataSourceBlueprintParser.UniqueName(blueprint.Name, existingNames);
            var profile = new ConnectionProfile(blueprint.ProviderId, name, blueprint.ConnectionString);
            PersistProfile(profile, savePassword: false);
            added++;
        }

        RefreshSavedConnections();
        SetStatus("从 SQL 脚本导入 " + added + " 个数据源");
        return added;
    }

    // 11. DatabaseView.ImportNew：从配置文件批量导入新数据源，跳过已存在。
    internal async Task<(int Added, IReadOnlyList<string> Skipped)> ImportDataSourcesFromFileAsync(string? explicitPath = null)
    {
        var path = explicitPath ?? await PickOpenFileAsync("数据源配置", "*.json");
        if (string.IsNullOrWhiteSpace(path))
        {
            return (0, Array.Empty<string>());
        }

        var incoming = DataSourcePack.ReadFile(path);
        var result = DataSourcePack.ImportNew(DsStore, incoming);
        RefreshSavedConnections();
        SetStatus("导入新增 " + result.Added + " 个，跳过已存在 " + result.Skipped.Count + " 个");
        return result;
    }

    // 12. DatabaseView.LinkedDataSource.CreateDataSource：由链接映射实例化真实数据源落库。
    internal SavedConnection? CreateDataSourceFromMapping(LinkedTableMapping mapping)
    {
        var source = SavedConnections()
            .FirstOrDefault(connection => connection.Name.Equals(mapping.SourceConnection, StringComparison.OrdinalIgnoreCase));
        if (source is null)
        {
            return null;
        }

        var existingNames = SavedConnections().Select(static connection => connection.Name).ToArray();
        var name = DataSourceBlueprintParser.UniqueName(
            "映射-" + mapping.SourceConnection + "." + mapping.SourceTable,
            existingNames);
        var saved = DsStore.Save(source with { Id = string.Empty, Name = name, HasSecret = false });
        RefreshSavedConnections();
        return saved;
    }

    // B6 补 1. DatabaseView.DataSourceFromModel：选中的表/视图集合建成逻辑数据源（模型分组）落工作区配置。
    internal Task<ModelGroup?> AddDataSourceFromModelAsync()
    {
        var objects = new List<ModelObject>();
        if (_tree.SelectedObject is { } selected)
        {
            objects.Add(new ModelObject(selected.Kind, selected.Container, selected.Name));
        }

        if (objects.Count == 0)
        {
            objects.AddRange(_tree.LoadedObjects()
                .Select(static o => new ModelObject(o.Kind, o.Container, o.Name)));
        }

        return Task.FromResult(CreateModelGroup(null, null, null, objects));
    }

    /// <summary>自检/复用入口：按显式对象集合建模型分组并落库。</summary>
    internal ModelGroup? CreateModelGroup(string? name, string? sourceConnection, string? container, IReadOnlyList<ModelObject> objects)
    {
        if (objects.Count == 0)
        {
            SetStatus("模型里没有可选对象", error: true);
            return null;
        }

        var source = sourceConnection ?? CurrentSavedConnection()?.Name ?? string.Empty;
        var modelContainer = container ?? _tree.CurrentContainer;
        var existingNames = ModelGroupStore.Default.List().Select(static group => group.Name).ToArray();
        var groupName = DataSourceBlueprintParser.UniqueName(
            string.IsNullOrWhiteSpace(name) ? "模型-" + modelContainer : name,
            existingNames);
        var group = ModelGroupStore.Default.Save(new ModelGroup(
            string.Empty,
            groupName,
            source,
            modelContainer,
            objects,
            DateTimeOffset.UtcNow));
        RefreshSavedConnections();
        SetStatus("已创建模型数据源：" + group.Name + "（" + objects.Count + " 个对象）");
        return group;
    }

    /// <summary>当前已保存的模型分组（重载自工作区配置）。</summary>
    internal IReadOnlyList<ModelGroup> ModelGroups() => ModelGroupStore.Default.List();

    // B6 补 3. DatabaseView.ImportDataSources：从配置文件批量导入数据源，列表条数增加、同名跳过。
    internal async Task<(int Added, int Skipped, int Before, int After)> ImportDataSourcesAsync(string? explicitPath = null)
    {
        var path = explicitPath ?? await PickOpenFileAsync("数据源配置", "*.json");
        var before = SavedConnections().Count;
        if (string.IsNullOrWhiteSpace(path))
        {
            return (0, 0, before, before);
        }

        var incoming = DataSourcePack.ReadFile(path);
        var result = DataSourcePack.ImportNew(DsStore, incoming);
        RefreshSavedConnections();
        SetStatus("批量导入新增 " + result.Added + " 个，跳过已存在 " + result.Skipped.Count + " 个");
        return (result.Added, result.Skipped.Count, before, SavedConnections().Count);
    }

    // B6 补 4. DatabaseView.OpenDataSourcesXml：在编辑器里打开数据源 XML/JSON 配置，可直接保存，reload 后生效。
    internal async Task<string?> OpenDataSourcesConfigFileAsync(string? explicitPath = null)
    {
        var path = explicitPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "打开数据源配置",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("数据源配置") { Patterns = new[] { "*.json", "*.xml" } },
                },
            });
            path = files.Count == 0 ? null : files[0].TryGetLocalPath();
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        await LoadFileAsync(path);
        SetStatus("已打开数据源配置：" + Path.GetFileName(path));
        return path;
    }

    // 13. DatabaseView.EmptyState.CreateMySqlDemoDataSource：MySQL 演示数据源走完整保存分支。
    internal Task<SavedConnection?> CreateMySqlDemoDataSourceAsync() => CreateDemoDataSourceAsync("mysql");

    // 14. DatabaseView.EmptyState.CreatePostgresDemoDataSource：PostgreSQL 演示数据源走完整保存分支。
    internal Task<SavedConnection?> CreatePostgresDemoDataSourceAsync() => CreateDemoDataSourceAsync("postgres");

    private async Task<SavedConnection?> CreateDemoDataSourceAsync(string providerId)
    {
        var profile = BuildDemoProfile(providerId);
        var existing = DsStore.Find(profile.Name);
        var saved = DsStore.Save(
            ToSaved(profile, existing?.Id ?? string.Empty),
            databasePassword: null,
            saveDatabasePassword: true);
        RefreshSavedConnections();
        try
        {
            await ConnectAsync(profile);
        }
        catch (Exception ex)
        {
            // 自检/快速重连场景下会话竞争不该把创建流程带崩；连接结果由自检回读复核。
            SetStatus("演示数据源连接：" + ex.Message, error: true);
        }

        return saved;
    }

    private async Task<SavedConnection?> SaveBlueprintAsync(DataSourceBlueprint blueprint, bool connect)
    {
        var existingNames = SavedConnections().Select(static connection => connection.Name).ToArray();
        var name = DataSourceBlueprintParser.UniqueName(blueprint.Name, existingNames);
        var profile = new ConnectionProfile(blueprint.ProviderId, name, blueprint.ConnectionString);

        if (blueprint.ProviderId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var saved = PersistProfile(profile);
            RefreshSavedConnections();
            if (connect)
            {
                await ConnectAsync(profile);
            }

            return saved;
        }

        var dialog = new ConnectDialog(
            _providers,
            blueprint.ProviderId,
            profile,
            existingNames,
            "新建数据源 · " + blueprint.ProviderId,
            "保存并完成");
        var result = await dialog.ShowDialog<ConnectDialog.ConnectionEditResult?>(this);
        if (result?.Profile is not { } edited)
        {
            return null;
        }

        var persisted = PersistProfile(edited, result.SavePassword);
        RefreshSavedConnections();
        if (connect)
        {
            await ConnectAsync(edited);
        }

        return persisted;
    }

    private SavedConnection PersistProfile(ConnectionProfile profile, bool savePassword = true)
    {
        var existing = DsStore.Find(profile.Name);
        return DsStore.Save(
            ToSaved(profile, existing?.Id ?? string.Empty),
            sshPassword: profile.Tunnel?.Password,
            proxyPassword: profile.Proxy?.Password,
            saveDatabasePassword: savePassword);
    }

    private void RefreshSavedConnections()
    {
        _tree.ShowSavedConnections(SavedConnections());
        RefreshEmptyStateVisibility();
    }

    private async Task<string?> PickOpenFileAsync(string title, string pattern)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType(title) { Patterns = new[] { pattern } } },
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    private static ConnectionProfile BuildDemoProfile(string providerId)
    {
        var overridden = Environment.GetEnvironmentVariable("DS_CONN");
        var name = DemoName(providerId);
        if (!string.IsNullOrWhiteSpace(overridden))
        {
            return new ConnectionProfile(providerId, name, overridden);
        }

        var host = Environment.GetEnvironmentVariable("DS_DEMO_HOST") ?? "10.0.0.10";
        var portText = Environment.GetEnvironmentVariable("DS_DEMO_PORT");
        var database = Environment.GetEnvironmentVariable("DS_DEMO_DB") ?? "datasurf_probe";
        var user = Environment.GetEnvironmentVariable("DS_DEMO_USER") ?? (providerId == "mysql" ? "root" : "postgres");
        var password = Environment.GetEnvironmentVariable("DS_DEMO_PASSWORD") ?? "88888888";
        var port = int.TryParse(portText, out var parsedPort) ? parsedPort : (providerId == "mysql" ? 33306 : 54321);

        var connectionString = providerId == "mysql"
            ? "Server=" + host + ";Port=" + port
              + ";Database=" + database
              + ";User ID=" + user
              + ";Password=" + password
              + ";Connection Timeout=15"
            : "Host=" + host + ";Port=" + port
              + ";Username=" + user
              + ";Password=" + password
              + ";Database=" + database
              + ";Timeout=15";
        return new ConnectionProfile(providerId, name, connectionString);
    }

    private static string DemoName(string providerId) =>
        providerId == "mysql" ? "演示库-MySQL" : "演示库-PostgreSQL";
}
