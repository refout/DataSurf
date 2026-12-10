using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DataSurf.Abstractions;
using DataSurf.Core.Connections.Secrets;

namespace DataSurf.Core.Connections;

/// <summary>
/// 连接与凭据的落盘。连接串里不留密码；密码经单一 <see cref="ISecretStore"/> 入口密封，
/// credentials.json 只存带 scheme 前缀的密文 blob 或原生凭据库引用，绝不落明文。
/// 平台安全存储不可用时不保存密码，连接时现场询问，不回落明文。
/// </summary>
public sealed class ConnectionStore
{
    private readonly string _connectionsPath;
    private readonly string _credentialsPath;
    private readonly string _directory;
    private readonly ISecretStore _secretStore;

    /// <summary>以指定用户数据目录构造连接存储；连接与凭据分别落在该目录下的 JSON 文件。</summary>
    /// <param name="directory">连接与凭据 JSON 所在的目录。</param>
    public ConnectionStore(string directory)
        : this(directory, SecretStoreFactory.Default)
    {
    }

    /// <summary>测试注入用构造：允许替换凭据存储后端。</summary>
    /// <param name="directory">连接与凭据 JSON 所在的目录。</param>
    /// <param name="secretStore">凭据存储后端。</param>
    internal ConnectionStore(string directory, ISecretStore secretStore)
    {
        _directory = directory;
        _connectionsPath = Path.Combine(directory, "connections.json");
        _credentialsPath = Path.Combine(directory, "credentials.json");
        _secretStore = secretStore;
    }

    /// <summary>用户数据目录下的默认连接存储实例。</summary>
    public static ConnectionStore Default { get; } = new(DefaultDirectory());

    /// <summary>当前平台凭据存储后端；供界面与命令行如实提示加密能力。</summary>
    public ISecretStore SecretStore => _secretStore;

    /// <summary>解析连接数据所在的默认目录：优先 ApplicationData，取不到时退回用户主目录下的 .config。</summary>
    /// <returns>DataSurf 配置目录的完整路径。</returns>
    public static string DefaultDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(appData))
        {
            appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        return Path.Combine(appData, "DataSurf");
    }

    /// <summary>读取全部已保存连接，并补齐每条是否持有密码的标记。</summary>
    /// <returns>已保存连接列表；文件缺失或损坏时返回空列表。</returns>
    public IReadOnlyList<SavedConnection> List()
    {
        MigrateLegacyIfNeeded();
        var entries = ReadConnections();
        var secrets = ReadRecords();
        return entries
            .OrderBy(static entry => entry.DisplayOrder ?? int.MaxValue)
            .ThenBy(static entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Select(entry => entry with
            {
                HasSecret = secrets.ContainsKey(Key(entry.Id, "db"))
                            || secrets.ContainsKey(Key(entry.Id, "ssh"))
                            || secrets.ContainsKey(Key(entry.Id, "proxy"))
                            || secrets.ContainsKey(Key(entry.Id, "sshKeyPass"))
                            || secrets.ContainsKey(Key(entry.Id, "tlsKeyPass")),
            })
            .ToArray();
    }

    /// <summary>按 id 或名称（不区分大小写）查找一条已保存连接。</summary>
    /// <param name="nameOrId">连接 id 或显示名称。</param>
    /// <returns>命中的连接；未找到时为 null。</returns>
    public SavedConnection? Find(string nameOrId)
    {
        var entries = List();
        return entries.FirstOrDefault(entry => string.Equals(entry.Id, nameOrId, StringComparison.OrdinalIgnoreCase))
            ?? entries.FirstOrDefault(entry => string.Equals(entry.Name, nameOrId, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>保存一条连接：连接串里剥离密码后落盘，各类密码按是否需要分别写入凭据库；同 id 既有条目被覆盖。</summary>
    /// <param name="connection">要保存的连接定义。</param>
    /// <param name="databasePassword">数据库密码；为空时取连接串里内联的密码。</param>
    /// <param name="sshPassword">SSH 隧道密码，为空则不写入。</param>
    /// <param name="proxyPassword">代理密码，为空则不写入。</param>
    /// <param name="saveDatabasePassword">是否保存数据库密码；false 时清掉既有数据库密码。</param>
    /// <returns>落盘后的连接定义，含最新的密码持有标记。</returns>
    public SavedConnection Save(
        SavedConnection connection,
        string? databasePassword = null,
        string? sshPassword = null,
        string? proxyPassword = null,
        bool saveDatabasePassword = true)
    {
        var (sanitized, inlineDatabasePassword) = ConnectionSecretSplitter.Split(connection.ProviderId, connection.ConnectionString);
        var effectiveDatabasePassword = databasePassword ?? inlineDatabasePassword;

        var stored = connection with
        {
            Id = string.IsNullOrWhiteSpace(connection.Id) ? NewId() : connection.Id,
            ConnectionString = sanitized,
            HasSecret = false,
        };

        var entries = ReadConnections().Where(entry => !string.Equals(entry.Id, stored.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        entries.Add(stored);
        WriteConnections(entries);

        if (saveDatabasePassword && effectiveDatabasePassword is { Length: > 0 })
        {
            PersistSecret(Key(stored.Id, "db"), effectiveDatabasePassword);
        }
        else if (!saveDatabasePassword)
        {
            RemoveSecret(Key(stored.Id, "db"));
        }

        if (sshPassword is { Length: > 0 })
        {
            PersistSecret(Key(stored.Id, "ssh"), sshPassword);
        }

        if (proxyPassword is { Length: > 0 })
        {
            PersistSecret(Key(stored.Id, "proxy"), proxyPassword);
        }

        // 私钥口令与 SSH 口令同属凭据：不进 connections.json，统一走凭据库；清空时一并移除既有条目。
        var sshKeyPassphrase = stored.Tunnel?.PrivateKeyPassphrase;
        if (sshKeyPassphrase is { Length: > 0 })
        {
            PersistSecret(Key(stored.Id, "sshKeyPass"), sshKeyPassphrase);
        }
        else
        {
            RemoveSecret(Key(stored.Id, "sshKeyPass"));
        }

        // 客户端 TLS 密钥口令同属凭据：只进凭据库，connections.json 的 tls 段不落明文；清空时移除既有条目。
        var tlsKeyPassphrase = stored.Tls?.ClientKeyPassphrase;
        if (tlsKeyPassphrase is { Length: > 0 })
        {
            PersistSecret(Key(stored.Id, "tlsKeyPass"), tlsKeyPassphrase);
        }
        else
        {
            RemoveSecret(Key(stored.Id, "tlsKeyPass"));
        }

        return stored with
        {
            HasSecret = saveDatabasePassword && effectiveDatabasePassword is { Length: > 0 }
                        || sshPassword is { Length: > 0 }
                        || proxyPassword is { Length: > 0 }
                        || sshKeyPassphrase is { Length: > 0 }
                        || tlsKeyPassphrase is { Length: > 0 },
        };
    }

    /// <summary>清空全部数据源条目与凭据；二次确认由界面层负责。</summary>
    public void Clear()
    {
        WriteConnections(new List<SavedConnection>());
        WriteRecords(new Dictionary<string, SecretRecord>());
    }

    /// <summary>按 id 或名称删除一条连接及其关联的数据库、SSH、代理凭据。</summary>
    /// <param name="nameOrId">要删除的连接 id 或显示名称。</param>
    /// <returns>删到条目时为 true；列表里没有该连接时为 false。</returns>
    public bool Remove(string nameOrId)
    {
        var target = Find(nameOrId);
        if (target is null)
        {
            return false;
        }

        var entries = ReadConnections()
            .Where(entry => !string.Equals(entry.Id, target.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();
        WriteConnections(entries);
        RemoveSecret(Key(target.Id, "db"));
        RemoveSecret(Key(target.Id, "ssh"));
        RemoveSecret(Key(target.Id, "proxy"));
        RemoveSecret(Key(target.Id, "sshKeyPass"));
        RemoveSecret(Key(target.Id, "tlsKeyPass"));
        return true;
    }

    /// <summary>
    /// 把一条保存的连接还原成可用的连接配置。密码从凭据库取；
    /// 传了覆盖值就用覆盖值（命令行现场输入优先于落盘）。
    /// </summary>
    public ConnectionProfile ToProfile(string nameOrId, string? databasePassword = null, bool? readOnlyOverride = null)
    {
        MigrateLegacyIfNeeded();
        var saved = Find(nameOrId) ?? throw new ProviderException(ProviderErrorKind.Unknown, "没有这条保存的连接：" + nameOrId);
        var storedPassword = databasePassword ?? GetSecret(Key(saved.Id, "db"));
        var connectionString = ConnectionSecretSplitter.Merge(saved.ProviderId, saved.ConnectionString, storedPassword);

        var tunnel = saved.Tunnel;
        if (tunnel is not null)
        {
            var sshPassword = GetSecret(Key(saved.Id, "ssh"));
            if (sshPassword is { Length: > 0 })
            {
                tunnel = tunnel with { Password = sshPassword };
            }

            var sshKeyPassphrase = GetSecret(Key(saved.Id, "sshKeyPass"));
            if (sshKeyPassphrase is { Length: > 0 })
            {
                tunnel = tunnel with { PrivateKeyPassphrase = sshKeyPassphrase };
            }
        }

        var proxy = saved.Proxy;
        if (proxy is not null)
        {
            var proxyPassword = GetSecret(Key(saved.Id, "proxy"));
            if (proxyPassword is { Length: > 0 })
            {
                proxy = proxy with { Password = proxyPassword };
            }
        }

        var tls = saved.Tls;
        if (tls is not null)
        {
            var tlsKeyPassphrase = GetSecret(Key(saved.Id, "tlsKeyPass"));
            if (tlsKeyPassphrase is { Length: > 0 })
            {
                tls = tls with { ClientKeyPassphrase = tlsKeyPassphrase };
            }
        }

        return new ConnectionProfile(
            saved.ProviderId,
            saved.Name,
            connectionString,
            readOnlyOverride ?? saved.ReadOnly,
            saved.Environment,
            tunnel,
            tls,
            proxy,
            saved.AllowAgent,
            saved.ConnectTimeoutSeconds,
            saved.CommandTimeoutSeconds,
            saved.TimeZone,
            saved.SavePassword,
            saved.AuthMethod,
            saved.JdbcUrl,
            saved.StartupScript,
            saved.IntrospectionScope,
            saved.IdleDisconnectSeconds,
            saved.TrustStore,
            saved.Properties,
            saved.VmOptions,
            SchemaControl: saved.SchemaControl,
            KeepAliveEnabled: saved.KeepAliveEnabled,
            KeepAliveTimeoutSeconds: saved.KeepAliveTimeoutSeconds,
            AutoCloseEnabled: saved.AutoCloseEnabled,
            AutoCloseTimeoutSeconds: saved.AutoCloseTimeoutSeconds,
            SingleDatabaseMode: saved.SingleDatabaseMode,
            ConnectionMode: saved.ConnectionMode,
            AutoSync: saved.AutoSync,
            IntrospectionLevel: saved.IntrospectionLevel,
            SourceLoading: saved.SourceLoading,
            SessionTemplate: saved.SessionTemplate,
            WarnOutdated: saved.WarnOutdated,
            TrackNamespaces: saved.TrackNamespaces,
            UseMiniCat: saved.UseMiniCat,
            ExternalModelData: saved.ExternalModelData,
            CodeStyle: saved.CodeStyle,
            SchemasPattern: saved.SchemasPattern,
            ObjectFilter: saved.ObjectFilter,
            Comment: saved.Comment,
            ColorTag: saved.ColorTag);
    }

    private static string NewId() => "conn-" + Guid.NewGuid().ToString("N")[..12];

    private static string Key(string id, string kind) => id + ":" + kind;

    private void EnsureDirectory()
    {
        Directory.CreateDirectory(_directory);
        TryRestrictPermissions(_credentialsPath);
    }

    private static void TryRestrictPermissions(string path)
    {
        if (OperatingSystem.IsWindows() || !File.Exists(path))
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch (IOException)
        {
            // 权限设置失败不影响功能，凭据仍然可用
        }
    }

    private List<SavedConnection> ReadConnections()
    {
        try
        {
            if (!File.Exists(_connectionsPath))
            {
                return new List<SavedConnection>();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_connectionsPath));
            var result = new List<SavedConnection>();
            if (!document.RootElement.TryGetProperty("connections", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var item in items.EnumerateArray())
            {
                result.Add(new SavedConnection(
                    ReadString(item, "id") ?? NewId(),
                    ReadString(item, "name") ?? "unnamed",
                    ReadString(item, "provider") ?? "postgres",
                    ReadString(item, "connectionString") ?? string.Empty,
                    ReadString(item, "environment"),
                    item.TryGetProperty("readOnly", out var readOnly) && readOnly.ValueKind == JsonValueKind.True,
                    ReadTunnel(item),
                    false,
                    ReadTls(item),
                    ReadProxy(item),
                    !item.TryGetProperty("allowAgent", out var allowAgent) || allowAgent.ValueKind != JsonValueKind.False,
                    (int?)ReadNumber(item, "connectTimeoutSeconds"),
                    (int?)ReadNumber(item, "commandTimeoutSeconds"),
                    ReadString(item, "timeZone"),
                    true,
                    ReadString(item, "authMethod"),
                    ReadString(item, "jdbcUrl"),
                    ReadString(item, "startupScript"),
                    ReadString(item, "introspectionScope"),
                    (int?)ReadNumber(item, "idleDisconnectSeconds"),
                    ReadString(item, "trustStore"),
                    ReadProperties(item),
                    ReadString(item, "vmOptions"),
                    ReadString(item, "schemaControl"),
                    ReadNullableBool(item, "keepAliveEnabled"),
                    (int?)ReadNumber(item, "keepAliveTimeoutSeconds"),
                    ReadNullableBool(item, "autoCloseEnabled"),
                    (int?)ReadNumber(item, "autoCloseTimeoutSeconds"),
                    ReadNullableBool(item, "singleDatabaseMode"),
                    ReadString(item, "connectionMode"),
                    ReadNullableBool(item, "autoSync"),
                    ReadString(item, "introspectionLevel"),
                    ReadString(item, "sourceLoading"),
                    ReadString(item, "sessionTemplate"),
                    ReadNullableBool(item, "warnOutdated"),
                    ReadNullableBool(item, "trackNamespaces"),
                    ReadNullableBool(item, "useMiniCat"),
                    ReadString(item, "externalModelData"),
                    ReadString(item, "codeStyle"),
                    ReadString(item, "schemasPattern"),
                    ReadString(item, "objectFilter"),
                    ReadString(item, "comment"),
                    ReadString(item, "colorTag"),
                    (int?)ReadNumber(item, "displayOrder")));
            }

            return result;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return new List<SavedConnection>();
        }
    }

    private static SshTunnelOptions? ReadTunnel(JsonElement item)
    {
        if (!item.TryGetProperty("tunnel", out var tunnel) || tunnel.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new SshTunnelOptions(
            ReadString(tunnel, "host") ?? string.Empty,
            (int?)ReadNumber(tunnel, "port") ?? 22,
            ReadString(tunnel, "user"),
            null,
            ReadString(tunnel, "keyPath"),
            null,
            tunnel.TryGetProperty("acceptUnknownHostKey", out var accept) && accept.ValueKind == JsonValueKind.True);
    }

    private static TlsOptions? ReadTls(JsonElement item)
    {
        if (!item.TryGetProperty("tls", out var tls) || tls.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var mode = ReadString(tls, "mode") switch
        {
            "disable" => TlsMode.Disable,
            "require" => TlsMode.Require,
            "verifyCA" or "verify-ca" => TlsMode.VerifyCA,
            "verifyFull" or "verify-full" => TlsMode.VerifyFull,
            _ => TlsMode.Prefer,
        };
        return new TlsOptions(
            mode,
            ReadString(tls, "rootCertificate"),
            ReadString(tls, "clientCertificate"),
            ReadString(tls, "clientKey"),
            ReadString(tls, "trustStore"));
    }

    private static ProxyOptions? ReadProxy(JsonElement item)
    {
        if (!item.TryGetProperty("proxy", out var proxy) || proxy.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var kind = ReadString(proxy, "kind") switch
        {
            "socks5" => ProxyKind.Socks5,
            "httpConnect" => ProxyKind.HttpConnect,
            _ => ProxyKind.None,
        };
        if (kind == ProxyKind.None)
        {
            return null;
        }

        return new ProxyOptions(
            kind,
            ReadString(proxy, "host") ?? string.Empty,
            (int?)ReadNumber(proxy, "port") ?? (kind == ProxyKind.Socks5 ? 1080 : 8080),
            ReadString(proxy, "user"));
    }

    private void WriteConnections(List<SavedConnection> entries)
    {
        EnsureDirectory();
        using var stream = File.Create(_connectionsPath);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteStartArray("connections");
        foreach (var entry in entries
                     .OrderBy(static entry => entry.DisplayOrder ?? int.MaxValue)
                     .ThenBy(static entry => entry.Name, StringComparer.OrdinalIgnoreCase))
        {
            writer.WriteStartObject();
            writer.WriteString("id", entry.Id);
            writer.WriteString("name", entry.Name);
            writer.WriteString("provider", entry.ProviderId);
            writer.WriteString("connectionString", entry.ConnectionString);
            if (entry.Environment is { Length: > 0 })
            {
                writer.WriteString("environment", entry.Environment);
            }

            writer.WriteBoolean("readOnly", entry.ReadOnly);
            writer.WriteBoolean("allowAgent", entry.AllowAgent);
            if (entry.ConnectTimeoutSeconds is { } connectTimeout)
            {
                writer.WriteNumber("connectTimeoutSeconds", connectTimeout);
            }

            if (entry.CommandTimeoutSeconds is { } commandTimeout)
            {
                writer.WriteNumber("commandTimeoutSeconds", commandTimeout);
            }

            if (entry.TimeZone is { Length: > 0 } timeZone)
            {
                writer.WriteString("timeZone", timeZone);
            }

            if (entry.AuthMethod is { Length: > 0 })
            {
                writer.WriteString("authMethod", entry.AuthMethod);
            }

            if (entry.JdbcUrl is { Length: > 0 })
            {
                writer.WriteString("jdbcUrl", entry.JdbcUrl);
            }

            if (entry.StartupScript is { Length: > 0 })
            {
                writer.WriteString("startupScript", entry.StartupScript);
            }

            if (entry.IntrospectionScope is { Length: > 0 })
            {
                writer.WriteString("introspectionScope", entry.IntrospectionScope);
            }

            if (entry.IdleDisconnectSeconds is { } idleDisconnect)
            {
                writer.WriteNumber("idleDisconnectSeconds", idleDisconnect);
            }

            if (entry.TrustStore is { Length: > 0 })
            {
                writer.WriteString("trustStore", entry.TrustStore);
            }

            if (entry.Properties is { Count: > 0 })
            {
                writer.WriteStartObject("properties");
                foreach (var (key, value) in entry.Properties)
                {
                    writer.WriteString(key, value ?? string.Empty);
                }

                writer.WriteEndObject();
            }

            if (entry.VmOptions is { Length: > 0 })
            {
                writer.WriteString("vmOptions", entry.VmOptions);
            }

            if (entry.SchemaControl is { Length: > 0 })
            {
                writer.WriteString("schemaControl", entry.SchemaControl);
            }

            if (entry.KeepAliveEnabled is { } keepAliveEnabled)
            {
                writer.WriteBoolean("keepAliveEnabled", keepAliveEnabled);
            }

            if (entry.KeepAliveTimeoutSeconds is { } keepAliveTimeout)
            {
                writer.WriteNumber("keepAliveTimeoutSeconds", keepAliveTimeout);
            }

            if (entry.AutoCloseEnabled is { } autoCloseEnabled)
            {
                writer.WriteBoolean("autoCloseEnabled", autoCloseEnabled);
            }

            if (entry.AutoCloseTimeoutSeconds is { } autoCloseTimeout)
            {
                writer.WriteNumber("autoCloseTimeoutSeconds", autoCloseTimeout);
            }

            if (entry.SingleDatabaseMode is { } singleDatabaseMode)
            {
                writer.WriteBoolean("singleDatabaseMode", singleDatabaseMode);
            }

            if (entry.ConnectionMode is { Length: > 0 })
            {
                writer.WriteString("connectionMode", entry.ConnectionMode);
            }

            if (entry.AutoSync is { } autoSync)
            {
                writer.WriteBoolean("autoSync", autoSync);
            }

            if (entry.IntrospectionLevel is { Length: > 0 })
            {
                writer.WriteString("introspectionLevel", entry.IntrospectionLevel);
            }

            if (entry.SourceLoading is { Length: > 0 })
            {
                writer.WriteString("sourceLoading", entry.SourceLoading);
            }

            if (entry.SessionTemplate is { Length: > 0 })
            {
                writer.WriteString("sessionTemplate", entry.SessionTemplate);
            }

            if (entry.WarnOutdated is { } warnOutdated)
            {
                writer.WriteBoolean("warnOutdated", warnOutdated);
            }

            if (entry.TrackNamespaces is { } trackNamespaces)
            {
                writer.WriteBoolean("trackNamespaces", trackNamespaces);
            }

            if (entry.UseMiniCat is { } useMiniCat)
            {
                writer.WriteBoolean("useMiniCat", useMiniCat);
            }

            if (entry.ExternalModelData is { Length: > 0 })
            {
                writer.WriteString("externalModelData", entry.ExternalModelData);
            }

            if (entry.CodeStyle is { Length: > 0 })
            {
                writer.WriteString("codeStyle", entry.CodeStyle);
            }

            if (entry.SchemasPattern is { Length: > 0 })
            {
                writer.WriteString("schemasPattern", entry.SchemasPattern);
            }

            if (entry.ObjectFilter is { Length: > 0 })
            {
                writer.WriteString("objectFilter", entry.ObjectFilter);
            }

            if (entry.Comment is { Length: > 0 })
            {
                writer.WriteString("comment", entry.Comment);
            }

            if (entry.ColorTag is { Length: > 0 })
            {
                writer.WriteString("colorTag", entry.ColorTag);
            }

            if (entry.DisplayOrder is { } displayOrder)
            {
                writer.WriteNumber("displayOrder", displayOrder);
            }

            if (entry.Tunnel is { } tunnel)
            {
                writer.WriteStartObject("tunnel");
                writer.WriteString("host", tunnel.Host);
                writer.WriteNumber("port", tunnel.Port);
                if (tunnel.User is { Length: > 0 })
                {
                    writer.WriteString("user", tunnel.User);
                }

                if (tunnel.PrivateKeyPath is { Length: > 0 })
                {
                    writer.WriteString("keyPath", tunnel.PrivateKeyPath);
                }

                writer.WriteBoolean("acceptUnknownHostKey", tunnel.AcceptUnknownHostKey);
                writer.WriteEndObject();
            }

            if (entry.Tls is { } tls)
            {
                writer.WriteStartObject("tls");
                writer.WriteString("mode", tls.Mode switch
                {
                    TlsMode.Disable => "disable",
                    TlsMode.Require => "require",
                    TlsMode.VerifyCA => "verifyCA",
                    TlsMode.VerifyFull => "verifyFull",
                    _ => "prefer",
                });
                if (tls.RootCertificate is { Length: > 0 })
                {
                    writer.WriteString("rootCertificate", tls.RootCertificate);
                }

                if (tls.ClientCertificate is { Length: > 0 })
                {
                    writer.WriteString("clientCertificate", tls.ClientCertificate);
                }

                if (tls.ClientKey is { Length: > 0 })
                {
                    writer.WriteString("clientKey", tls.ClientKey);
                }

                if (tls.TrustStore is { Length: > 0 })
                {
                    writer.WriteString("trustStore", tls.TrustStore);
                }

                writer.WriteEndObject();
            }

            if (entry.Proxy is { } proxy && proxy.Kind != ProxyKind.None)
            {
                writer.WriteStartObject("proxy");
                writer.WriteString("kind", proxy.Kind == ProxyKind.Socks5 ? "socks5" : "httpConnect");
                writer.WriteString("host", proxy.Host);
                writer.WriteNumber("port", proxy.Port);
                if (proxy.User is { Length: > 0 })
                {
                    writer.WriteString("user", proxy.User);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
    }

    private Dictionary<string, SecretRecord> ReadRecords()
    {
        var result = new Dictionary<string, SecretRecord>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(_credentialsPath))
            {
                return result;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_credentialsPath));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var scheme = ReadString(property.Value, "scheme");
                var blob = ReadString(property.Value, "blob");
                if (scheme is not null && blob is not null)
                {
                    result[property.Name] = new SecretRecord(ParseKind(scheme), blob);
                }
            }

            return result;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return result;
        }
    }

    private Dictionary<string, string> ReadLegacySecrets()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(_credentialsPath))
            {
                return result;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_credentialsPath));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                // 新格式条目不是迁移源。
                if (property.Value.TryGetProperty("scheme", out _))
                {
                    continue;
                }

                var legacyValue = ReadString(property.Value, "value");
                if (legacyValue is null)
                {
                    continue;
                }

                var legacyProtected = property.Value.TryGetProperty("protected", out var flag) && flag.ValueKind == JsonValueKind.True;
                string? plaintext;
                if (legacyProtected)
                {
                    if (!OperatingSystem.IsWindows())
                    {
                        continue;
                    }

                    plaintext = WindowsDpapiSecretStore.UnprotectLegacy(Convert.FromBase64String(legacyValue));
                }
                else
                {
                    plaintext = Encoding.UTF8.GetString(Convert.FromBase64String(legacyValue));
                }

                if (plaintext is { Length: > 0 })
                {
                    result[property.Name] = plaintext;
                }
            }

            return result;
        }
        catch (Exception ex) when (ex is IOException or JsonException or FormatException or CryptographicException)
        {
            return result;
        }
    }

    /// <summary>
    /// 一次性迁移：读到旧格式明文/旧 DPAPI 条目时立即经当前后端重封并落盘，
    /// 迁移后旧明文字段不再出现在 credentials.json。后端不可用时不重写明文，保留原条目并走降级提示。
    /// </summary>
    private void MigrateLegacyIfNeeded()
    {
        var legacy = ReadLegacySecrets();
        if (legacy.Count == 0)
        {
            return;
        }

        if (!_secretStore.IsAvailable)
        {
            return;
        }

        var records = ReadRecords();
        foreach (var (key, plaintext) in legacy)
        {
            records[key] = _secretStore.Save(key, plaintext);
        }

        WriteRecords(records);
    }

    private void WriteRecords(Dictionary<string, SecretRecord> secrets)
    {
        EnsureDirectory();
        using var stream = File.Create(_credentialsPath);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        foreach (var (key, record) in secrets)
        {
            writer.WriteStartObject(key);
            writer.WriteString("scheme", Scheme(record.Kind));
            writer.WriteString("blob", record.Blob);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        writer.Flush();
        TryRestrictPermissions(_credentialsPath);
    }

    private void PersistSecret(string key, string secret)
    {
        var record = _secretStore.Save(key, secret);
        var records = ReadRecords();
        records[key] = record;
        WriteRecords(records);
    }

    private void RemoveSecret(string key)
    {
        var records = ReadRecords();
        if (records.Remove(key))
        {
            WriteRecords(records);
        }
    }

    private string? GetSecret(string key)
    {
        if (!ReadRecords().TryGetValue(key, out var record))
        {
            return null;
        }

        try
        {
            return _secretStore.Load(record);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or CryptographicException)
        {
            throw new ProviderException(ProviderErrorKind.Authentication, "凭据解不开：" + ex.Message, ex);
        }
    }

    private static SecretStoreKind ParseKind(string scheme) => scheme switch
    {
        "dpapi1" => SecretStoreKind.Dpapi,
        "keychain1" => SecretStoreKind.Keychain,
        "ss1" => SecretStoreKind.SecretService,
        _ => SecretStoreKind.Unavailable,
    };

    private static string Scheme(SecretStoreKind kind) => kind switch
    {
        SecretStoreKind.Dpapi => "dpapi1",
        SecretStoreKind.Keychain => "keychain1",
        SecretStoreKind.SecretService => "ss1",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long? ReadNumber(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : null;

    private static bool? ReadNullableBool(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    private static IReadOnlyDictionary<string, string>? ReadProperties(JsonElement item)
    {
        if (!item.TryGetProperty("properties", out var properties) || properties.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in properties.EnumerateObject())
        {
            result[property.Name] = property.Value.ValueKind == JsonValueKind.String
                ? property.Value.GetString() ?? string.Empty
                : property.Value.ToString();
        }

        return result.Count == 0 ? null : result;
    }
}
