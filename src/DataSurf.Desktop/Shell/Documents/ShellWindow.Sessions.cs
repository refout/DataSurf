using Avalonia.Controls;
using Avalonia.Input;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Audit;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Diagnostics;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 连接/断连、数据库与 schema 切换、事务与会话恢复。
/// </summary>
internal sealed partial class ShellWindow
{
    private async Task ActivateDataSourceAsync(SavedConnection saved)
    {
        if (_session is not null && saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_openSessions.TryGetValue(saved.Name, out var openSession)
            && _openProfiles.TryGetValue(saved.Name, out var openProfile))
        {
            await ActivateTreeConnectionAsync(saved.Name, openSession, openProfile);
            return;
        }

        await ConnectSavedAsync(saved, _tree.SavedNodeForTest(saved.Name));
    }

    /// <summary>数据源切换后读库名；失败只影响下拉里的库列表，不打断当前查询。</summary>
    private async Task RefreshDatabaseListAsync()
    {
        var session = _session;
        var profile = _profile;
        if (session is null || profile is null)
        {
            _databaseNames = Array.Empty<string>();
            _schemaNames = Array.Empty<string>();
            _databaseListLoaded = false;
            return;
        }

        try
        {
            var names = await LoadDatabaseNamesAsync(session, profile);
            var containers = await session.GetContainersAsync(CancellationToken.None);
            var schemas = containers
                .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                .Select(static container => container.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(static name => name.Equals("public", StringComparison.OrdinalIgnoreCase))
                .ThenBy(static name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (ReferenceEquals(_session, session))
            {
                _databaseNames = names;
                _schemaNames = schemas;
                _databaseListLoaded = true;
                if (schemas.Length > 0
                    && !schemas.Contains(_currentSchema, StringComparer.OrdinalIgnoreCase))
                {
                    _currentSchema = schemas[0];
                }
            }
        }
        catch (ProviderException)
        {
            _databaseNames = new[] { DatabaseName(profile) };
            _databaseListLoaded = false;
        }
        catch (Exception)
        {
            _databaseNames = new[] { DatabaseName(profile) };
            _databaseListLoaded = false;
        }
    }

    /// <summary>
    /// 库名候选查询：按方言给出查库列表的 SQL。
    /// SQLite 是单文件库、Redis 无库概念，返回空串走「只显示当前库」。
    /// MySQL 的 schema 即 database；SQL Server 用 sys.databases，database_id &gt; 4 排除四个系统库。
    /// </summary>
    internal static string DatabaseListSql(string providerId) =>
        providerId.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" =>
                "select datname from pg_database where datistemplate = false order by datname",
            "mysql" or "mariadb" =>
                "select schema_name from information_schema.schemata "
                + "where schema_name not in ('mysql', 'information_schema', 'performance_schema', 'sys') "
                + "order by schema_name",
            "sqlserver" or "mssql" =>
                "select name from sys.databases where database_id > 4 order by name",
            _ => string.Empty,
        };

    private static async Task<IReadOnlyList<string>> LoadDatabaseNamesAsync(
        IDbSession session,
        ConnectionProfile profile)
    {
        var current = DatabaseName(profile);
        var sql = DatabaseListSql(profile.ProviderId);
        if (sql.Length == 0)
        {
            return new[] { current };
        }

        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        var names = result.Rows
            .Select(row => row.Length == 0 ? null : Convert.ToString(row[0]))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return names.Length == 0 ? new[] { current } : names;
    }

    private async Task SwitchDatabaseAsync(string database)
    {
        if (_profile is null)
        {
            await ShowConnectAsync();
            return;
        }

        if (database.Equals(DatabaseName(_profile), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var changed = _profile with { ConnectionString = ReplaceDatabase(_profile, database) };
        await ConnectAsync(changed, remember: false);
    }

    /// <summary>
    /// 切当前 schema。除了改标题，PostgreSQL 还会改会话的 search_path，
    /// 这样未写 schema 的 SQL 也会落到用户刚选的 schema，而不是继续用 public。
    /// </summary>
    private async Task SwitchSchemaAsync(string schema)
    {
        if (_session is null || _profile is null)
        {
            return;
        }

        var session = _session;
        var profile = _profile;
        _currentSchema = schema;
        if (profile.ProviderId.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            || profile.ProviderId.Equals("postgresql", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var quoted = "\"" + schema.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
                await session.ExecuteAsync("set search_path to " + quoted + ", public", CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                SetStatus("切换 schema 失败：" + ex.Message, error: true);
                return;
            }
        }

        try
        {
            // 结构快照跟着当前 schema 走，右下角的表/列计数和补全才知道切到了哪一层。
            var snapshot = await SchemaSnapshot.LoadAsync(session, schema, 500, CancellationToken.None);
            if (ReferenceEquals(_session, session)
                && schema.Equals(_currentSchema, StringComparison.OrdinalIgnoreCase))
            {
                _schema = snapshot;
                _infoLabel.Text = snapshot.TableCount + " 表 / " + snapshot.ColumnCount + " 列";
                RunDiagnostics(silent: true);
            }
        }
        catch (ProviderException)
        {
            // schema 已切过去；元数据读取失败不回滚 search_path，也不挡住标题更新。
        }

        var database = DatabaseName(profile);
        _breadcrumb.Text = "Database > " + _connectionName + " > " + database + " > " + schema;
        _databaseLabel.Text = database;
        UpdateDatabaseChipTip();
        SetStatus("当前 schema：" + schema);
    }

    /// <summary>把连接串里的库名换掉；不重新拼整条串，密码、TLS、代理参数都原样保留。</summary>
    private static string ReplaceDatabase(ConnectionProfile profile, string database)
    {
        if (profile.ProviderId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            return profile.ConnectionString;
        }

        var key = profile.ProviderId.Equals("redis", StringComparison.OrdinalIgnoreCase)
            ? "defaultDatabase"
            : "Database";
        var parts = profile.ConnectionString.Split(';').ToList();
        var found = false;
        for (var i = 0; i < parts.Count; i++)
        {
            var pair = parts[i].Split('=', 2);
            if (pair.Length != 2 || !pair[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            parts[i] = pair[0].Trim() + "=" + database;
            found = true;
            break;
        }

        if (!found && parts.Count > 0 && !string.IsNullOrWhiteSpace(parts[^1]))
        {
            parts.Add(key + "=" + database);
        }

        return string.Join(';', parts);
    }

    private async Task RunTransactionAsync(string done, Func<IDbSession, CancellationToken, Task> action)
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        try
        {
            await action(_session, CancellationToken.None);
            SetStatus(done);
            AppendOutput(done);
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("事务失败：" + ex.Message);
        }
        finally
        {
            UpdateTransactionBar();
        }
    }

    private void UpdateTransactionBar()
    {
        var inTransaction = _session?.InTransaction == true;
        _txButton.Content = inTransaction ? "事务：进行中" : TransactionModeLabel();
        _txButton.IsEnabled = _session is not null;

        var enabled = _session is not null;
        _beginTxItem.IsEnabled = enabled && !inTransaction;
        _commitTxItem.IsEnabled = enabled && inTransaction;
        _rollbackTxItem.IsEnabled = enabled && inTransaction;
        _commitButton.IsEnabled = enabled && inTransaction;
        _rollbackButton.IsEnabled = enabled && inTransaction;
    }

    /// <summary>断线后按当前连接参数重开隧道，新连接接管旧会话引用。</summary>
    private async Task ReconnectTunnelAsync()
    {
        if (_profile is null || _tunneled is null)
        {
            return;
        }

        if (_session?.InTransaction == true)
        {
            SetStatus("存在未提交事务，不能重连；请先回滚", error: true);
            return;
        }

        SetStatus("重连中：" + _profile.Name);
        try
        {
            if (await _host.OpenAsync(_profile, CancellationToken.None) is not DataSurf.Core.Tunneling.TunneledSession fresh)
            {
                throw new ProviderException(ProviderErrorKind.Unreachable, "重连未拿到隧道会话");
            }

            await _tunneled.ReattachAsync(fresh);
            _reconnect.IsVisible = false;
            SetStatus("隧道已恢复：" + _profile.Name);
            AppendOutput("隧道已恢复，可以继续查询");
            await ReloadTreeAsync();
        }
        catch (ProviderException ex)
        {
            SetStatus("重连失败：" + ex.Message, error: true);
            AppendOutput("重连失败：" + ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus("重连失败：" + ex.GetType().Name + "：" + ex.Message, error: true);
        }
    }

    /// <summary>连接级异常后判断是否值得提示重连；有事务时只报错，不给入口。</summary>
    private void OfferReconnect(Exception ex)
    {
        if (_tunneled is null || _profile is null)
        {
            return;
        }

        if (!LooksLikeDisconnect(ex))
        {
            return;
        }

        if (_session?.InTransaction == true)
        {
            SetStatus("连接中断，且存在未提交事务，无法重连：" + ex.Message, error: true);
            AppendOutput("连接中断，事务已不可用，未提供重连");
            _reconnect.IsVisible = false;
            return;
        }

        _reconnect.IsVisible = true;
        AppendOutput("隧道连接中断，点工具栏插头图标可重连");
    }

    private static bool LooksLikeDisconnect(Exception ex)
    {
        var message = ex.Message ?? string.Empty;
        if (ex is ProviderException provider && provider.Kind == ProviderErrorKind.Unreachable)
        {
            return true;
        }

        return message.Contains("connection", StringComparison.OrdinalIgnoreCase)
               || message.Contains("连接", StringComparison.Ordinal)
               || message.Contains("socket", StringComparison.OrdinalIgnoreCase)
               || message.Contains("broken pipe", StringComparison.OrdinalIgnoreCase)
               || message.Contains("已关闭", StringComparison.Ordinal);
    }

    private async Task AutoConnectAsync()
    {
        var connection = EnvSwitches.Connection;
        if (connection is null)
        {
            SetStatus(EnvSwitches.ShowVariableHints
                ? "未自动连接。点「连接」选择数据源，或设置 DS_CONN 环境变量"
                : "未自动连接。点「连接」选择数据源。");
            return;
        }

        var provider = EnvSwitches.ProviderId ?? "postgres";
        var environment = EnvSwitches.EnvironmentName;
        var proxy = ParseProxyForTest(EnvSwitches.Proxy);
        await ConnectAsync(new ConnectionProfile(
            provider, "临时连接", connection, _readOnly.IsChecked == true, environment, Proxy: proxy), remember: false);
    }

    /// <summary>DDL 后只重载这条连接对应的子树，不重建别的连接。</summary>
    private async Task ReloadConnectionAsync(IDbSession session)
    {
        var name = _openSessions.FirstOrDefault(pair => ReferenceEquals(pair.Value, session)).Key;
        if (name is null && ReferenceEquals(_session, session))
        {
            name = _connectionName;
        }

        if (name is null)
        {
            return;
        }

        if (_tree.SavedNodeForTest(name) is { } node)
        {
            await _tree.LoadConnectionAsync(session, node, HiddenSchemasFor(name));
            _tree.SetConnectionState(name, TreeConnectionState.Connected);
        }

        if (!ReferenceEquals(_session, session))
        {
            return;
        }

        try
        {
            var container = await PickContainerAsync(session);
            _schema = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
            _breadcrumb.Text = "Database > " + name + " > " + DatabaseName(_profile ?? new ConnectionProfile(session.Descriptor.Id, name, string.Empty)) + " > " + container;
            _infoLabel.Text = _schema.TableCount + " 表 / " + _schema.ColumnCount + " 列";
        }
        catch (ProviderException)
        {
            // 结构变了但快照刷新失败，不影响树已经刷新
        }
    }

    private static string Qualified(ObjectRef reference) =>
        Quote(reference.Container) + "." + Quote(reference.Name);

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static SavedConnection ToSaved(ConnectionProfile profile, string id) =>
        new(
            id,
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
            profile.SavePassword,
            profile.AuthMethod,
            profile.JdbcUrl,
            profile.StartupScript,
            profile.IntrospectionScope,
            profile.IdleDisconnectSeconds,
            profile.TrustStore,
            profile.Properties,
            profile.VmOptions,
            SchemaControl: profile.SchemaControl,
            KeepAliveEnabled: profile.KeepAliveEnabled,
            KeepAliveTimeoutSeconds: profile.KeepAliveTimeoutSeconds,
            AutoCloseEnabled: profile.AutoCloseEnabled,
            AutoCloseTimeoutSeconds: profile.AutoCloseTimeoutSeconds,
            SingleDatabaseMode: profile.SingleDatabaseMode,
            ConnectionMode: profile.ConnectionMode,
            AutoSync: profile.AutoSync,
            IntrospectionLevel: profile.IntrospectionLevel,
            SourceLoading: profile.SourceLoading,
            SessionTemplate: profile.SessionTemplate,
            WarnOutdated: profile.WarnOutdated,
            TrackNamespaces: profile.TrackNamespaces,
            UseMiniCat: profile.UseMiniCat,
            ExternalModelData: profile.ExternalModelData,
            CodeStyle: profile.CodeStyle,
            SchemasPattern: profile.SchemasPattern,
            ObjectFilter: profile.ObjectFilter,
            Comment: profile.Comment,
            ColorTag: profile.ColorTag);

    private SavedConnection? CurrentSavedConnection() =>
        SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase));

    private async Task EditCurrentConnectionAsync()
    {
        if (CurrentSavedConnection() is { } saved)
        {
            RecordEntryDialogForTest("EditConnection");
            await EditConnectionAsync(saved);
            return;
        }

        // 临时连接且无对应已保存数据源：打开数据源对话框按当前参数预填供另存，不再弹红字。
        await OpenSaveAsDataSourceAsync();
    }

    private async Task ChooseCurrentSchemasAsync()
    {
        if (CurrentSavedConnection() is { } saved)
        {
            RecordEntryDialogForTest("SchemaPicker");
            await ChooseSchemasAsync(saved);
            return;
        }

        await OpenSaveAsDataSourceAsync();
    }

    private async Task ShowConnectAsync()
    {
        var result = await ConnectDialog.ShowAsync(
            this,
            _providers,
            "postgres",
            existingNames: SavedConnections().Select(static c => c.Name).ToArray());
        if (result?.Profile is not { } profile)
        {
            return;
        }

        await ConnectAsync(profile with { ReadOnly = _readOnly.IsChecked == true });
    }

    /// <summary>首次连接未知主机的报错，用来决定是否弹出指纹确认。</summary>
    private static bool IsUnknownHost(string message) =>
        message.Contains("主机指纹", StringComparison.Ordinal) && message.Contains("未确认", StringComparison.Ordinal);

    /// <summary>连接按设置里的超时取消，避免地址黑洞时一直转。</summary>
    private async Task<IDbSession> OpenWithTimeoutAsync(ConnectionProfile profile)
    {
        var seconds = profile.ConnectTimeoutSeconds ?? _settings.ConnectTimeoutSeconds;
        var sessionProfile = WithSessionDefaults(profile);
        using var timeout = new CancellationTokenSource();
        if (seconds > 0)
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        }

        try
        {
            return await _host.OpenAsync(sessionProfile, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new ProviderException(
                ProviderErrorKind.Timeout,
                "连接超时（" + seconds + " 秒）：" + profile.Name + "，检查地址、网络与跳板机");
        }
    }

    /// <summary>当前会话实际连到的数据库名；SQLite 取文件名，Redis 取库号。</summary>
    private static string DatabaseName(ConnectionProfile profile)
    {
        if (profile.ProviderId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var file = ConnectionValue(profile.ConnectionString, "Data Source");
            return string.IsNullOrWhiteSpace(file) ? "main" : Path.GetFileNameWithoutExtension(file);
        }

        if (profile.ProviderId.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            var database = profile.ConnectionString
                .Split(',')
                .Select(static part => part.Split('=', 2))
                .FirstOrDefault(static pair => pair.Length == 2
                                               && pair[0].Trim().Equals("defaultDatabase", StringComparison.OrdinalIgnoreCase));
            return "db" + (database is { Length: 2 } ? database[1].Trim() : "0");
        }

        return ConnectionValue(profile.ConnectionString, "Database") ?? "postgres";
    }

    private static string? ConnectionValue(string connection, string key)
    {
        foreach (var part in connection.Split(';'))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return pair[1].Trim();
            }
        }

        return null;
    }

    /// <summary>工具条上的库名与页签提示一起换，避免查错库还不知道。</summary>
    private void SetDatabaseContext(ConnectionProfile profile)
    {
        var database = DatabaseName(profile);
        _databaseLabel.Text = database;
        _databaseLabel.Foreground = Palette.Text;
        _windowDatabaseLabel.Text = database;
        _windowDatabaseLabel.Foreground = Palette.TextStrong;
        _databaseNames = _databaseNames.Count == 0 ? new[] { database } : _databaseNames;
        UpdateDatabaseChipTip();
    }

    private void UpdateDatabaseChipTip()
    {
        if (_profile is null)
        {
            ToolTip.SetTip(_databaseChip, "还没有连接数据源，点这里选择");
            if (_windowDatabaseChip is not null)
            {
                ToolTip.SetTip(_windowDatabaseChip, "还没有连接数据源，点这里选择");
            }

            return;
        }

        var tip = _connectionName + " → " + DatabaseName(_profile) + " / " + _currentSchema
                  + "；点这里切换数据源、数据库或当前 schema";
        ToolTip.SetTip(_databaseChip, tip);
        if (_windowDatabaseChip is not null)
        {
            ToolTip.SetTip(_windowDatabaseChip, tip);
        }
    }

    private async Task ConnectAsync(ConnectionProfile profile, bool remember = true)
    {
        await DisconnectAsync();
        _tree.SetConnectionState(profile.Name, TreeConnectionState.Connecting);
        SetStatus("连接中：" + profile.Name);

        try
        {
            _session = await OpenWithTimeoutAsync(profile);
        }
        catch (ProviderException ex) when (IsUnknownHost(ex.Message) && profile.Tunnel is { } tunnel)
        {
            // 首次连接未知跳板机：把指纹摆出来让人确认，确认后才写入已知主机
            var accepted = await ConfirmWindow.ShowAsync(
                this,
                "主机指纹未确认",
                "首次连接 " + tunnel.Host + ":" + tunnel.Port + "，确认指纹无误后再继续。",
                ex.Message);
            if (!accepted)
            {
                _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
                SetStatus("已取消：主机指纹未确认", error: true);
                return;
            }

            try
            {
                _session = await OpenWithTimeoutAsync(
                    profile with { Tunnel = tunnel with { AcceptUnknownHostKey = true } });
            }
            catch (ProviderException retry)
            {
                _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
                SetStatus("连接失败：" + retry.Message, error: true);
                return;
            }
        }
        catch (ProviderException ex)
        {
            _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
            SetStatus("连接失败：" + ex.Message, error: true);
            return;
        }
        catch (Exception ex)
        {
            _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
            SetStatus("连接失败：" + ex.GetType().Name + "：" + ex.Message, error: true);
            return;
        }

        var descriptor = _session.Descriptor;
        _profile = profile;
        _openSessions[profile.Name] = _session;
        _openProfiles[profile.Name] = profile;
        ResultGridView.DisplayTimeZone = ResolveTimeZone(profile.TimeZone ?? _settings.TimeZone);
        _tunneled = _session as DataSurf.Core.Tunneling.TunneledSession;
        _reconnect.IsVisible = false;
        _connectionName = profile.Name;
        _hiddenSchemas = HiddenSchemasFor(profile.Name);
        _extraSearchEntries.Clear();
        _databaseListLoaded = false;
        _tabTitle.Text = DatabaseName(profile) + " [" + profile.Name + "]";
        _tabBrand.Content = ProviderBrand.View(descriptor.Id, 14);
        SetDatabaseContext(profile);
        _environment = profile.Environment;
        _sessionId = Guid.NewGuid().ToString("N");
        _sessionStarted = DateTimeOffset.Now;
        DataSurf.Core.Diagnostics.Log.Info("connect", "connected", 0, profile.Name + " " + profile.ProviderId);
        _pipeline = new ExecutionPipeline(
            _environment,
            audit: AuditStore.Default,
            connectionName: profile.Name,
            sessionId: _sessionId);
        _envBadge.IsVisible = IsProduction;

        if (remember)
        {
            RememberConnection(profile);
        }
        await _tree.LoadAsync(_session, profile.Name, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
        SyncTreeConnectionStates();
        RefreshEmptyStateVisibility();
        SetStatus("已连接，正在载入元数据…");

        var session = _session;
        var container = await PickContainerAsync(session);
        _currentSchema = container;
        UpdateDatabaseChipTip();
        var snapshot = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
        _schema = snapshot;

        _breadcrumb.Text = "Database > " + profile.Name + " > " + DatabaseName(profile) + " > " + container;
        if (profile.Tunnel is { } tunnelPath)
        {
            _breadcrumb.Text += " · 经 SSH 隧道 " + tunnelPath.Host + ":" + tunnelPath.Port;
        }
        else if (profile.Proxy is { Kind: not ProxyKind.None } proxyPath)
        {
            _breadcrumb.Text += " · 经代理 " + proxyPath.Host + ":" + proxyPath.Port;
        }
        _infoLabel.Text = snapshot.TableCount + " 表 / " + snapshot.ColumnCount + " 列";
        SetStatus("已连接 · 打字即检查，输入字母或点号自动补全");
        UpdateTransactionBar();
        AppendOutput("已连接 " + descriptor.DisplayName + " · " + container + " · " + snapshot.TableCount + " 表 / " + snapshot.ColumnCount + " 列 · 元数据 "
                     + snapshot.LoadedIn.TotalMilliseconds.ToString("F0") + " ms");
        RunDiagnostics(silent: true);
        _ = RefreshDatabaseListAsync();
    }

    /// <summary>
    /// 只取一个容器做元数据快照：优先 public，其次第一个非系统 schema。
    /// PG 的容器列表里混着 pg_toast_temp_* 这类临时 schema，直接取第一个会拿到空的。
    /// </summary>
    private static async Task<string> PickContainerAsync(IDbSession session)
    {
        var containers = await session.GetContainersAsync(CancellationToken.None);
        if (containers.Count == 0)
        {
            return string.Empty;
        }

        var preferred = containers.FirstOrDefault(static c => c.Name.Equals("public", StringComparison.OrdinalIgnoreCase));
        if (preferred is not null)
        {
            return preferred.Name;
        }

        var usable = containers.FirstOrDefault(static c =>
            !c.Name.StartsWith("pg_", StringComparison.OrdinalIgnoreCase)
            && !c.Name.Equals("information_schema", StringComparison.OrdinalIgnoreCase));

        return (usable ?? containers[0]).Name;
    }

    private async Task DisconnectAsync()
    {
        if (_session is null && _openSessions.Count == 0)
        {
            return;
        }

        var closing = new HashSet<IDbSession>(_openSessions.Values);
        if (_session is not null)
        {
            closing.Add(_session);
        }

        foreach (var session in closing)
        {
            try
            {
                await session.DisposeAsync();
            }
            catch
            {
                // 关闭失败不阻断后续重连
            }
        }

        _openSessions.Clear();
        _openProfiles.Clear();
        _session = null;
        _profile = null;
        RefreshEmptyStateVisibility();
        ResultGridView.DisplayTimeZone = ResolveTimeZone(_settings.TimeZone);
        _tunneled = null;
        _reconnect.IsVisible = false;
        _schema = SchemaSnapshot.Empty;
        _tree.InvalidateObjectCache();
        _environment = null;
        WriteSessionSummary();
        _pipeline = new ExecutionPipeline();
        _envBadge.IsVisible = false;
        _grid.SetResult(null);
        ResetPagingState();
        _resultSummary.Text = string.Empty;
        _resultFlags.Text = string.Empty;
        _tabTitle.Text = "DataSurf";
        _tabBrand.Content = Icons.View("database", 13);
        _databaseLabel.Text = "未连接";
        _databaseLabel.Foreground = Palette.Muted;
        _windowDatabaseLabel.Text = "未连接";
        _windowDatabaseLabel.Foreground = Palette.Muted;
        _databaseNames = Array.Empty<string>();
        _databaseListLoaded = false;
        _schemaNames = Array.Empty<string>();
        _currentSchema = "public";
        ToolTip.SetTip(_databaseChip, "还没有连接数据源，点这里选择");
        if (_windowDatabaseChip is not null)
        {
            ToolTip.SetTip(_windowDatabaseChip, "还没有连接数据源，点这里选择");
        }
        _infoLabel.Text = string.Empty;
        _tree.ShowSavedConnections(SavedConnections());
        AppendOutput("已断开连接");
        UpdateTransactionBar();
    }

    /// <summary>把活动查询页写进恢复日志；没有改动就清掉旧日志。</summary>
    private void SaveRecoverySnapshot()
    {
        if (_activeQuery is not { } doc)
        {
            return;
        }

        if (!HasUnsavedChanges
            || string.Equals(_editor.Text ?? string.Empty, DefaultQueryText, StringComparison.Ordinal))
        {
            SessionRecovery.Clear();
            return;
        }

        SessionRecovery.Save(new RecoverySnapshot(
            doc.Title,
            _editor.Text ?? string.Empty,
            _filePath,
            _savedText,
            Math.Max(0, _editor.TextArea.Caret.Offset)));
    }

    /// <summary>关闭状态下重启时问一次要不要恢复上次未保存的查询。</summary>
    private async Task RestoreRecoveryAsync()
    {
        var snapshot = SessionRecovery.Load();
        if (snapshot is null)
        {
            return;
        }

        if (!_settings.RestoreSession
            || string.IsNullOrWhiteSpace(snapshot.Text)
            || !string.Equals(_editor.Text ?? string.Empty, DefaultQueryText, StringComparison.Ordinal)
            || string.Equals(snapshot.Text, DefaultQueryText, StringComparison.Ordinal))
        {
            SessionRecovery.Clear();
            return;
        }

        var lines = snapshot.Text.Split('\n');
        var preview = string.Join("\n", lines.Take(6)) + (lines.Length > 6 ? "\n…" : string.Empty);
        var restore = await RecoveryWindow.ShowAsync(
            this,
            "上次退出时有未保存的查询（" + snapshot.Text.Length + " 字），要恢复吗？",
            preview);
        if (!restore)
        {
            SessionRecovery.Clear();
            return;
        }

        _editor.Text = snapshot.Text;
        _savedText = snapshot.SavedText;
        _filePath = snapshot.FilePath;
        _fileStamp = snapshot.FilePath is { } path && File.Exists(path) ? File.GetLastWriteTime(path) : default;
        if (_activeQuery is { } doc)
        {
            doc.Text = snapshot.Text;
            doc.SavedText = snapshot.SavedText;
            doc.FilePath = snapshot.FilePath;
            doc.FileStamp = _fileStamp;
        }

        UpdateFileTitle();
        _editor.TextArea.Caret.Offset = Math.Clamp(snapshot.Caret, 0, snapshot.Text.Length);
        SessionRecovery.Clear();
        SetStatus("已恢复上次未保存的查询");
    }

    /// <summary>树里展开/双击一条已保存的连接：已有会话就直接展开，没有就新开一条，不动其它连接。</summary>
    private async Task ConnectSavedAsync(SavedConnection saved, DataSurf.Desktop.Schema.Tree.SchemaNode? node)
    {
        var profile = ConnectionStore.Default.ToProfile(saved.Name);

        // 已经有一条连接时，展开别的连接只往那棵子树里填，不再重建整棵树。
        if (_session is not null && node is not null
            && !saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
        {
            _tree.SetConnectionState(saved.Name, TreeConnectionState.Connecting);
            try
            {
                if (!_openSessions.TryGetValue(saved.Name, out var session))
                {
                    session = await OpenWithTimeoutAsync(profile);
                    _openSessions[saved.Name] = session;
                    _openProfiles[saved.Name] = profile;
                }

                await _tree.LoadConnectionAsync(session, node, HiddenSchemasFor(saved.Name));
                _tree.SetConnectionState(saved.Name, TreeConnectionState.Connected);
                await ActivateTreeConnectionAsync(saved.Name, session, profile);
            }
            catch (ProviderException ex)
            {
                _tree.SetConnectionState(saved.Name, TreeConnectionState.Failed);
                SetStatus("连接失败：" + ex.Message, error: true);
            }

            return;
        }

        try
        {
            await ConnectAsync(profile);
        }
        catch (ProviderException ex)
        {
            SetStatus("连接失败：" + ex.Message, error: true);
        }
    }

    /// <summary>树里切到另一条已经展开的连接，只换当前会话，不重画树。</summary>
    private async Task ActivateTreeConnectionAsync(string name, IDbSession session, ConnectionProfile profile)
    {
        _session = session;
        _profile = profile;
        _connectionName = name;
        _hiddenSchemas = HiddenSchemasFor(name);
        _tunneled = session as DataSurf.Core.Tunneling.TunneledSession;
        _reconnect.IsVisible = false;
        _environment = profile.Environment;
        _envBadge.IsVisible = IsProduction;
        _sessionId = Guid.NewGuid().ToString("N");
        _sessionStarted = DateTimeOffset.Now;
        _pipeline = new ExecutionPipeline(
            _environment,
            audit: AuditStore.Default,
            connectionName: name,
            sessionId: _sessionId);
        _tabTitle.Text = DatabaseName(profile) + " [" + name + "]";
        _tabBrand.Content = ProviderBrand.View(session.Descriptor.Id, 14);
        _databaseNames = Array.Empty<string>();
        _databaseListLoaded = false;
        _schemaNames = Array.Empty<string>();
        _currentSchema = "public";
        SetDatabaseContext(profile);
        ResultGridView.DisplayTimeZone = ResolveTimeZone(profile.TimeZone ?? _settings.TimeZone);
        _tree.SetConnectionState(name, TreeConnectionState.Connected);
        SetStatus("已切换到 " + name);

        try
        {
            var container = await PickContainerAsync(session);
            _currentSchema = container;
            UpdateDatabaseChipTip();
            _schema = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
            _breadcrumb.Text = name + " / " + DatabaseName(profile) + " / " + container;
            _infoLabel.Text = _schema.TableCount + " 表 / " + _schema.ColumnCount + " 列";
            _ = RefreshDatabaseListAsync();
        }
        catch (ProviderException)
        {
            // 结构快照失败不影响已经展开的树
        }
    }

    /// <summary>树重建后把当前所有活着的会话重新点亮，非活动连接保持绿点。</summary>
    private void SyncTreeConnectionStates()
    {
        foreach (var name in _openSessions.Keys)
        {
            _tree.SetConnectionState(name, TreeConnectionState.Connected);
        }

        if (_session is not null)
        {
            _tree.SetConnectionState(_connectionName, TreeConnectionState.Connected);
        }
    }

    /// <summary>已保存的连接列表；读不出来就当空，不让列表错误影响主界面。</summary>
    private static IReadOnlyList<SavedConnection> SavedConnections()
    {
        try
        {
            return ConnectionStore.Default.List();
        }
        catch (Exception)
        {
            return Array.Empty<SavedConnection>();
        }
    }

    /// <summary>
    /// 连接成功后落一条记录：同名视为同一条，只更新连接串，不重复堆。
    /// 密码由 ConnectionStore 拆出来单独存，connections.json 里不留明文。
    /// </summary>
    private static void RememberConnection(ConnectionProfile profile)
    {
        try
        {
            var store = ConnectionStore.Default;
            var existing = store.Find(profile.Name);
            store.Save(
                ToSaved(profile, existing?.Id ?? string.Empty),
                sshPassword: profile.Tunnel?.Password,
                proxyPassword: profile.Proxy?.Password,
                saveDatabasePassword: profile.SavePassword);
        }
        catch (Exception ex)
        {
            Console.WriteLine("SAVE_CONN=" + ex.Message);
        }
    }

    private string ConnectionName => _session?.Descriptor.DisplayName ?? "未连接";

    private string ProviderId => _session?.Descriptor.Id ?? string.Empty;
}
