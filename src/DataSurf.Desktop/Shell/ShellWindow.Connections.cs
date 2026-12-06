using Avalonia.Automation;
using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Shell;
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
        add.Click += (_, _) => _ = ShowConnectAsync();
        flyout.Items.Add(add);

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

    /// <summary>自检用代理串：socks5://host:port 或 http://host:port。</summary>
    private static ProxyOptions? ParseProxyForTest(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var kind = text.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)
            ? ProxyKind.Socks5
            : text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                ? ProxyKind.HttpConnect
                : ProxyKind.None;
        if (kind == ProxyKind.None)
        {
            return null;
        }

        var rest = text[(text.IndexOf("://", StringComparison.Ordinal) + 3)..];
        var hostPort = rest.Split('/')[0];
        var colon = hostPort.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(hostPort[(colon + 1)..], out var port))
        {
            return null;
        }

        return new ProxyOptions(kind, hostPort[..colon], port);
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
        if (Environment.GetEnvironmentVariable("DS_UI_CONN_EDIT") is { Length: > 0 })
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

    /// <summary>自检用：造一个连接对话框但不连，用来截图核对字段布局。</summary>
    internal ConnectDialog CreateConnectDialogForTest(string provider) =>
        new(_providers, provider, existingNames: SavedConnections().Select(static c => c.Name).ToArray());

    /// <summary>自检用：按已保存连接造一个编辑对话框，检查回填与布局。</summary>
    internal ConnectDialog? CreateEditDialogForTest(
        string connectionName,
        IReadOnlyList<string>? schemas = null)
    {
        var saved = SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(connectionName, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            return null;
        }

        var profile = ConnectionStore.Default.ToProfile(saved.Name);
        var names = SavedConnections()
            .Where(connection => !connection.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase))
            .Select(static connection => connection.Name)
            .ToArray();
        return new ConnectDialog(
            _providers,
            profile.ProviderId,
            profile,
            names,
            "编辑数据源",
            "保存",
            schemas,
            schemas is null ? null : new[] { "pg_catalog" });
    }

    /// <summary>自检用：按库里的真实 schema 造一个选择窗，不写设置。</summary>
    internal async Task<Window?> CreateSchemaPickerForTestAsync(string connectionName)
    {
        var saved = SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(connectionName, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            return null;
        }

        var session = saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase)
            ? _session
            : _openSessions.GetValueOrDefault(saved.Name);
        var temporary = session is null;
        if (session is null)
        {
            var profile = ConnectionStore.Default.ToProfile(saved.Name);
            session = await _host.OpenAsync(profile, CancellationToken.None);
        }
        try
        {
            var containers = await session.GetContainersAsync(CancellationToken.None);
            var all = containers
                .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                .Select(static container => container.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var window = SchemaPickerWindow.ForTest(saved.Name, all, HiddenSchemasFor(saved.Name));
            window.Show(this);
            return window;
        }
        finally
        {
            if (temporary)
            {
                await session.DisposeAsync();
            }
        }
    }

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

    /// <summary>自检用：已保存连接的名字，确认换连接后旧的还在。</summary>
    internal string SavedConnectionNamesForTest() =>
        string.Join("|", SavedConnections().Select(static c => c.Name + ":" + c.ProviderId));

    internal async Task ConnectSavedForTestAsync(string name)
    {
        var saved = SavedConnections().FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (saved is not null)
        {
            await ConnectSavedAsync(saved, _tree.SavedNodeForTest(saved.Name));
        }
    }

    internal async Task<string> BeginTransactionForTestAsync()
    {
        if (_session is null)
        {
            return "NO_SESSION";
        }

        try
        {
            await _session.BeginAsync(CancellationToken.None);
            UpdateTransactionBar();
            return "OK";
        }
        catch (Exception ex)
        {
            return "ERR " + ex.Message;
        }
    }

    internal async Task RollbackForTestAsync()
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            await _session.RollbackAsync(CancellationToken.None);
        }
        finally
        {
            UpdateTransactionBar();
        }
    }

    internal Task ReconnectForTestAsync() => ReconnectTunnelAsync();
}
