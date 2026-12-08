using Avalonia.Automation;
using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Diagnostics;
using DataSurf.Desktop.Localization;
using DataSurf.Desktop.Schema.Tree.FilterPopup;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 已保存连接的编辑、schema 选择与连接档读取。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>点数据库胶囊：先列数据源，再列当前数据源里的库；所有项都能直接落下去。</summary>
    private async Task ShowDatabasePickerAsync(Button? anchor = null)
    {
        if (_session is not null && (!_databaseListLoaded || _databaseNames.Count == 0))
        {
            await RefreshDatabaseListAsync();
        }

        var flyout = new MenuFlyout();
        var saved = SavedConnections();
        flyout.Items.Add(new MenuItem
        {
            Header = "数据源",
            IsEnabled = false,
            FontSize = 11,
            Foreground = Palette.Faint,
        });

        if (saved.Count == 0)
        {
            flyout.Items.Add(new MenuItem { Header = "还没有保存的数据源", IsEnabled = false });
        }
        else
        {
            foreach (var connection in saved)
            {
                var active = _session is not null
                             && connection.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase);
                var item = new MenuItem
                {
                    Header = new TextBlock { Text = connection.Name, FontSize = 12 },
                    Icon = active
                        ? Icons.View("check", 13, Palette.Accent)
                        : Icons.View("database", 13, Palette.Muted),
                };
                AutomationProperties.SetName(item, connection.Name);
                item.Click += async (_, _) => await ActivateDataSourceAsync(connection);
                flyout.Items.Add(item);
            }
        }

        flyout.Items.Add(new Separator());
        if (_session is null)
        {
            var connect = new MenuItem
            {
                Header = "连接数据源…",
                Icon = Icons.View("plug", 13, Palette.Muted),
            };
            connect.Click += (_, _) => _ = ShowConnectAsync();
            flyout.Items.Add(connect);
        }
        else
        {
            flyout.Items.Add(new MenuItem
            {
                Header = "数据库",
                IsEnabled = false,
                FontSize = 11,
                Foreground = Palette.Faint,
            });

            var currentDatabase = _profile is null ? string.Empty : DatabaseName(_profile);
            foreach (var database in _databaseNames)
            {
                var item = new MenuItem
                {
                    Header = new TextBlock { Text = database, FontSize = 12 },
                    Icon = database.Equals(currentDatabase, StringComparison.OrdinalIgnoreCase)
                        ? Icons.View("check", 13, Palette.Accent)
                        : Icons.View("database", 13, Palette.Faint),
                };
                AutomationProperties.SetName(item, database);
                item.Click += async (_, _) => await SwitchDatabaseAsync(database);
                flyout.Items.Add(item);
            }

            if (_databaseNames.Count == 0)
            {
                flyout.Items.Add(new MenuItem { Header = "未读到数据库列表", IsEnabled = false });
            }

            if (_schemaNames.Count > 0)
            {
                flyout.Items.Add(new Separator());
                flyout.Items.Add(new MenuItem
                {
                    Header = "当前 schema",
                    IsEnabled = false,
                    FontSize = 11,
                    Foreground = Palette.Faint,
                });
                foreach (var schema in _schemaNames)
                {
                    var item = new MenuItem
                    {
                        Header = new TextBlock { Text = schema, FontSize = 12 },
                        Icon = schema.Equals(_currentSchema, StringComparison.OrdinalIgnoreCase)
                            ? Icons.View("check", 13, Palette.Accent)
                            : Icons.View("folder", 13, Palette.Faint),
                    };
                    AutomationProperties.SetName(item, schema);
                    item.Click += async (_, _) => await SwitchSchemaAsync(schema);
                    flyout.Items.Add(item);
                }
            }
        }

        flyout.Items.Add(new Separator());
        var edit = new MenuItem
        {
            Header = "编辑当前数据源…",
            Icon = Icons.View("settings", 13, Palette.Muted),
            IsEnabled = CurrentSavedConnection() is not null,
        };
        edit.Click += async (_, _) => await EditCurrentConnectionAsync();
        flyout.Items.Add(edit);

        var schemas = new MenuItem
        {
            Header = "选择显示的 schema…",
            IsEnabled = _session is not null && CurrentSavedConnection() is not null,
        };
        schemas.Click += async (_, _) => await ChooseCurrentSchemasAsync();
        flyout.Items.Add(schemas);

        var add = new MenuItem
        {
            Header = "新建数据源…",
            Icon = Icons.View("plus", 13, Palette.Muted),
        };
        add.Click += (_, _) => _ = ShowNewDataSourceWizardAsync();
        flyout.Items.Add(add);

        var longTail = new MenuItem
        {
            Header = "数据源长尾",
            Icon = Icons.View("folder", 13, Palette.Muted),
        };
        longTail.Items.Add(LongTailItem("从路径新建…", "file-text", async () => await AddDataSourceFromPathAsync()));
        longTail.Items.Add(LongTailItem("从 URL 新建…", "plug", async () => await AddDataSourceFromUrlAsync()));
        longTail.Items.Add(LongTailItem("从选中文本新建…", "file-text", async () => await AddDataSourceFromThatAsync()));
        longTail.Items.Add(LongTailItem("在此处新建…", "plus", async () => await AddDataSourceHereAsync()));
        longTail.Items.Add(LongTailItem("新增驱动…", "settings", () => AddDriver()));
        longTail.Items.Add(LongTailItem("导出数据源到文件…", "file-text", async () => await ExportDataSourcesToFileAsync()));
        longTail.Items.Add(LongTailItem("从 SQL 脚本导入…", "file-text", async () => await ImportFromSqlFileAsync()));
        longTail.Items.Add(LongTailItem("从配置文件导入…", "file-text", async () => await ImportDataSourcesFromFileAsync()));
        longTail.Items.Add(LongTailItem("从模型新建数据源…", "folder", async () => await AddDataSourceFromModelAsync()));
        longTail.Items.Add(LongTailItem("批量导入数据源…", "file-text", async () => await ImportDataSourcesAsync()));
        longTail.Items.Add(LongTailItem("打开数据源配置…", "file-text", async () => await OpenDataSourcesConfigFileAsync()));
        longTail.Items.Add(LongTailItem("剪切当前数据源", "file-text", () =>
        {
            var current = CurrentSavedConnection();
            if (current is not null)
            {
                CutDataSource(current);
            }
        }));
        longTail.Items.Add(LongTailItem("粘贴数据源", "file-text", async () => await PasteDataSourceAsync()));
        longTail.Items.Add(LongTailItem("清空数据源存储…", "unplug", async () => await ClearSrcStorageAsync()));
        flyout.Items.Add(longTail);

        if (_session is not null)
        {
            var disconnect = new MenuItem
            {
                Header = "断开连接",
                Icon = Icons.View("unplug", 13, Palette.Muted),
            };
            disconnect.Click += async (_, _) => await DisconnectAsync();
            flyout.Items.Add(disconnect);
        }

        var target = anchor ?? _databaseChip;
        target.Flyout = flyout;
        flyout.ShowAt(target);
    }


    /// <summary>编辑已保存连接：同一 Id 覆盖，名字变了就迁移隐藏 schema 设置。</summary>
    private async Task EditConnectionAsync(SavedConnection saved)
    {
        ConnectionProfile profile;
        try
        {
            profile = ConnectionStore.Default.ToProfile(saved.Name);
        }
        catch (ProviderException ex)
        {
            SetStatus("读取连接失败：" + ex.Message, error: true);
            return;
        }

        var names = SavedConnections()
            .Where(connection => !connection.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase))
            .Select(static connection => connection.Name)
            .ToArray();
        IReadOnlyList<string>? schemas = null;
        IDbSession? editSession = null;
        if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase) && _session is not null)
        {
            editSession = _session;
            try
            {
                var containers = await _session.GetContainersAsync(CancellationToken.None);
                schemas = containers
                    .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                    .Select(static container => container.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (ProviderException)
            {
                // 读不到模式列表时，属性窗退化成“连接后到结构树里选”
            }
        }

        IReadOnlyList<string>? databases = null;
        Func<string, Task<IReadOnlyList<string>>>? schemaLoader = null;
        if (editSession is not null)
        {
            try
            {
                databases = await LoadDatabaseNamesAsync(editSession, profile);
            }
            catch (ProviderException)
            {
                // 列不出库时只显示当前库，模式页仍可手改连接里的数据库
            }

            schemaLoader = async database =>
            {
                IReadOnlyList<ContainerInfo> containers;
                if (database.Equals(DatabaseName(profile), StringComparison.OrdinalIgnoreCase))
                {
                    containers = await editSession.GetContainersAsync(CancellationToken.None);
                }
                else
                {
                    var tempProfile = profile with
                    {
                        ConnectionString = ReplaceDatabase(profile, database),
                        ConnectTimeoutSeconds = 8,
                    };
                    await using var temp = await OpenWithTimeoutAsync(tempProfile);
                    containers = await temp.GetContainersAsync(CancellationToken.None);
                }

                return containers
                    .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                    .Select(static container => container.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(static name => name.Equals("public", StringComparison.OrdinalIgnoreCase))
                    .ThenBy(static name => name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            };
        }

        var dialog = new ConnectDialog(
            _providers,
            profile.ProviderId,
            profile,
            names,
            "编辑数据源",
            "保存",
            schemas,
            HiddenSchemasFor(saved.Name),
            saved.SavePassword,
            databases,
            DatabaseName(profile),
            schemaLoader);
        if (EnvSwitches.UiConnEdit is not null)
        {
            dialog.Show(this);
            DebugConnectionDialog = dialog;
            return;
        }

        var result = await dialog.ShowDialog<ConnectDialog.ConnectionEditResult?>(this);
        if (result?.Profile is not { } edited)
        {
            return;
        }

        try
        {
            // 外壳侧与对话框同一套重名校验：改名/保存时排除自身 Id，重名就地拦截，不落库覆盖。
            if (DuplicateNameForTest(edited.Name, saved.Id) is { } duplicate)
            {
                SetStatus(duplicate, error: true);
                return;
            }

            var store = ConnectionStore.Default;
            store.Save(
                ToSaved(edited, saved.Id) with { SavePassword = edited.SavePassword },
                sshPassword: edited.Tunnel?.Password,
                proxyPassword: edited.Proxy?.Password,
                saveDatabasePassword: edited.SavePassword);

            if (!saved.Name.Equals(edited.Name, StringComparison.OrdinalIgnoreCase))
            {
                if (_settings.HiddenSchemas.Remove(saved.Name, out var hidden))
                {
                    _settings.HiddenSchemas[edited.Name] = hidden;
                    _settings.Save();
                }
            }

            if (result.HiddenSchemas is not null)
            {
                PersistHiddenSchemas(edited.Name, result.HiddenSchemas);
            }

            var wasActive = saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase);
            if (_openSessions.Remove(saved.Name, out var oldSession))
            {
                try
                {
                    await oldSession.DisposeAsync();
                }
                catch
                {
                    // 旧会话关不掉不影响保存后的重连
                }
            }

            _openProfiles.Remove(saved.Name);
            if (wasActive)
            {
                _session = null;
                _connectionName = edited.Name;
                await ConnectAsync(edited);
            }
            else
            {
                if (_session is not null)
                {
                    await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
                    SyncTreeConnectionStates();
                }
                else
                {
                    _tree.ShowSavedConnections(SavedConnections());
                }

                SetStatus("连接已更新：" + edited.Name);
            }
        }
        catch (ProviderException ex)
        {
            SetStatus("保存连接失败：" + ex.Message, error: true);
        }
    }

    /// <summary>选择这条连接显示哪些 schema；未连接时临时开会话读列表，读完就关。</summary>
    private async Task ChooseSchemasAsync(SavedConnection saved)
    {
        IDbSession? session = null;
        var temporary = false;
        try
        {
            if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
            {
                session = _session;
            }
            else
            {
                _openSessions.TryGetValue(saved.Name, out session);
            }

            if (session is null)
            {
                session = await OpenWithTimeoutAsync(ConnectionStore.Default.ToProfile(saved.Name));
                temporary = true;
            }

            var containers = await session.GetContainersAsync(CancellationToken.None);
            var all = containers
                .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                .Select(static container => container.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var hidden = await SchemaPickerWindow.ShowAsync(this, saved.Name, all, HiddenSchemasFor(saved.Name));
            if (hidden is null)
            {
                return;
            }

            PersistHiddenSchemas(saved.Name, hidden);
            if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase) && _session is not null)
            {
                _hiddenSchemas = hidden;
                if (_tree.SavedNodeForTest(saved.Name) is { } activeNode)
                {
                    await _tree.LoadConnectionAsync(_session, activeNode, hidden);
                }

                SyncTreeConnectionStates();
            }
            else if (!temporary && _tree.SavedNodeForTest(saved.Name) is { } node)
            {
                await _tree.LoadConnectionAsync(session, node, hidden);
                _tree.SetConnectionState(saved.Name, TreeConnectionState.Connected);
            }

            SetStatus(hidden.Count == 0 ? "已显示全部 schema" : "已隐藏 " + hidden.Count + " 个 schema");
        }
        catch (ProviderException ex)
        {
            SetStatus("读取 schema 失败：" + ex.Message, error: true);
        }
        finally
        {
            if (temporary && session is not null)
            {
                await session.DisposeAsync();
            }
        }
    }

    /// <summary>树数据源行徽标回调：返回该连接的已勾选/总数汇总；未连上或无列表时返回 null（徽标隐藏）。</summary>
    private (int Shown, int Total)? FilterDatabaseSummary(SavedConnection saved) =>
        _filterSummaryCache.TryGetValue(saved.Name, out var summary) ? summary : null;

    /// <summary>树数据源行徽标点击：打开数据库筛选浮层，勾选立即写回共享的 SchemasPattern 状态。</summary>
    private async Task ChooseDatabasesAsync(SavedConnection saved)
    {
        IDbSession? session = null;
        var temporary = false;
        ConnectionProfile profile;
        IReadOnlyList<string> databases;
        string current;
        try
        {
            profile = ConnectionStore.Default.ToProfile(saved.Name);
            if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
            {
                session = _session;
            }
            else
            {
                _openSessions.TryGetValue(saved.Name, out session);
            }

            if (session is null)
            {
                session = await OpenWithTimeoutAsync(profile);
                temporary = true;
            }

            databases = await LoadDatabaseNamesAsync(session, profile);
            current = DatabaseName(profile);
        }
        catch (ProviderException ex)
        {
            SetStatus(Ui.T("Database Filter Load Failed", ex.Message), error: true);
            if (temporary && session is not null)
            {
                await session.DisposeAsync();
            }

            return;
        }

        var entries = DatabaseScopeSelection.Build(databases, current, profile.SchemasPattern);
        var popup = new DatabaseFilterPopup(entries);
        var flyout = new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            Content = popup,
        };

        popup.SelectionChanged += checkedNames => ApplyDatabaseFilter(saved, profile, databases, current, checkedNames);
        popup.CloseRequested += () => flyout.Hide();

        var anchor = _tree.FilterBadgeAnchorForTest(saved.Name);
        if (anchor is null)
        {
            return;
        }

        flyout.ShowAt(anchor);

        _filterSummaryCache[saved.Name] = (entries.Count(static entry => entry.IsChecked), entries.Count);
        _tree.RefreshFilterBadges();

        if (temporary)
        {
            await session.DisposeAsync();
        }
    }

    private void ApplyDatabaseFilter(
        SavedConnection saved,
        ConnectionProfile profile,
        IReadOnlyList<string> databases,
        string current,
        IReadOnlyList<string> checkedNames)
    {
        var entries = databases
            .Select(name => new DatabaseScopeEntry(
                name,
                name.Equals(current, StringComparison.OrdinalIgnoreCase),
                checkedNames.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .ToArray();
        var updatedProfile = profile with { SchemasPattern = DatabaseScopeSelection.Serialize(entries) };

        ConnectionStore.Default.Save(
            ToSaved(updatedProfile, saved.Id) with { SavePassword = saved.SavePassword });

        _filterSummaryCache[saved.Name] = (checkedNames.Count, databases.Count);
        _tree.RefreshFilterBadges();

        if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase)
            && _session is not null
            && _tree.SavedNodeForTest(saved.Name) is { } activeNode)
        {
            _ = _tree.LoadConnectionAsync(_session, activeNode, _hiddenSchemas);
        }

        SetStatus(checkedNames.Count == 0
            ? Ui.T("Database Filter Status Hidden All")
            : Ui.T("Database Filter Status Shown", checkedNames.Count));
    }

    /// <summary>隐藏集合按连接名写到设置；供 schema 选择器与右键隐藏共用。</summary>
    private void PersistHiddenSchemas(string connectionName, IReadOnlyList<string> hidden)
    {
        if (hidden.Count == 0)
        {
            _settings.HiddenSchemas.Remove(connectionName);
        }
        else
        {
            _settings.HiddenSchemas[connectionName] = hidden.ToList();
        }

        _settings.Save();
    }

    private static bool CanEditSchema(IDbSession session) =>
        session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);




    /// <summary>自检：数据源属性对话框。</summary>
    internal async Task DebugEditConnectionAsync(string name)
    {
        var saved = SavedConnections()
            .FirstOrDefault(connection => connection.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            Console.WriteLine("CONN_EDIT=NOT_FOUND " + name);
            return;
        }

        await EditConnectionAsync(saved);
    }

    /// <summary>自检：数据库属性对话框。</summary>
    internal async Task<Window?> DebugShowDatabaseEditorAsync(bool create, string database)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await DatabaseEditorWindow.CreateForDebugAsync(_session, create, database);
        window.Show(this);
        return window;
    }






    // --- F01 连接长尾：重名校验与连接失败分类 ---

    /// <summary>连接失败归类：认证失败、库不存在、其他；文案与分类由外壳统一给出。</summary>
    internal enum ConnectFailureKind
    {
        Other,
        Authentication,
        DatabaseMissing,
    }


    /// <summary>把 provider 原始错误归成认证失败 / 库不存在 / 其他；不吞掉原始消息。</summary>
    internal static ConnectFailureKind ClassifyConnectFailure(ProviderException ex)
    {
        var message = ex.Message ?? string.Empty;
        if (ex.Kind == ProviderErrorKind.Authentication || IsAuthMessage(message))
        {
            return ConnectFailureKind.Authentication;
        }

        return IsMissingDatabaseMessage(message)
            ? ConnectFailureKind.DatabaseMissing
            : ConnectFailureKind.Other;
    }

    /// <summary>按归类生成状态区/日志文案，provider 原文完整保留在冒号之后。</summary>
    internal static string DescribeConnectFailure(ProviderException ex) =>
        ClassifyConnectFailure(ex) switch
        {
            ConnectFailureKind.Authentication => "认证失败：" + (ex.Message ?? string.Empty),
            ConnectFailureKind.DatabaseMissing => "数据库不存在：" + (ex.Message ?? string.Empty),
            _ => ex.Message ?? string.Empty,
        };

    private static bool IsAuthMessage(string message) =>
        message.Contains("password authentication failed", StringComparison.OrdinalIgnoreCase)
        || message.Contains("Access denied for user", StringComparison.OrdinalIgnoreCase)
        || message.Contains("Login failed for user", StringComparison.OrdinalIgnoreCase);

    private static bool IsMissingDatabaseMessage(string message) =>
        (message.Contains("does not exist", StringComparison.OrdinalIgnoreCase)
         && message.Contains("database", StringComparison.OrdinalIgnoreCase))
        || message.Contains("Unknown database", StringComparison.OrdinalIgnoreCase)
        || message.Contains("Cannot open database", StringComparison.OrdinalIgnoreCase);



    /// <summary>数据源长尾子菜单项：统一图标与点击派发。</summary>
    private static MenuItem LongTailItem(string header, string icon, Action onClick)
    {
        var item = new MenuItem { Header = header, Icon = Icons.View(icon, 13, Palette.Muted) };
        item.Click += (_, _) => onClick();
        return item;
    }
}
