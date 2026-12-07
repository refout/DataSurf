using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DataSurf.Abstractions;
using DataSurf.Core.Actions;

namespace DataSurf.Core.Config;

/// <summary>导出到包里的连接：不带任何口令，导入后首次连接要重新输。</summary>
public sealed record PackConnection(
    string Id,
    string Name,
    string ProviderId,
    string ConnectionString,
    string? Environment,
    bool ReadOnly,
    SshTunnelOptions? Tunnel,
    TlsOptions? Tls,
    ProxyOptions? Proxy);

/// <summary>包里能带走的东西：连接、动作、设置片段。</summary>
public sealed record ConfigPayload(
    IReadOnlyList<PackConnection> Connections,
    IReadOnlyList<CustomAction> Actions,
    IReadOnlyDictionary<string, string> Settings);

/// <summary>配置包读取结果的状态。</summary>
public enum ConfigPackStatus
{
    /// <summary>签名与版本校验通过，载荷可导入。</summary>
    Ok,

    /// <summary>包未签名，来源未经签名验证。</summary>
    Unsigned,

    /// <summary>签名校验失败，包在传输或存放过程中被改动。</summary>
    BadSignature,

    /// <summary>包要求的程序版本高于当前版本。</summary>
    RequiresNewer,

    /// <summary>包结构不完整或无法解析。</summary>
    Malformed,
}

/// <summary>读取配置包的结果：状态、解析出的载荷与说明信息。</summary>
public sealed record ConfigPackResult(ConfigPackStatus Status, ConfigPayload? Payload, string Message);

/// <summary>包格式与签名。签的是 payload 的原始字节，改一个字节就验不过。</summary>
public static class ConfigPackage
{
    /// <summary>配置包首行魔数，标识文件格式与版本。</summary>
    public const string Magic = "DATASURF-CONFIG 1";

    /// <summary>本机签名密钥；首次导出时生成，存 PEM，不随包外发。</summary>
    public static RSA LoadOrCreateKey(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "pack-key.pem");
        var rsa = RSA.Create(2048);
        if (File.Exists(path))
        {
            rsa.ImportFromPem(File.ReadAllText(path));
            return rsa;
        }

        File.WriteAllText(path, rsa.ExportPkcs8PrivateKeyPem());
        return rsa;
    }

    /// <summary>把连接、动作与设置序列化成包载荷 JSON。</summary>
    /// <param name="connections">待导出的已保存连接。</param>
    /// <param name="actions">待导出的自定义动作。</param>
    /// <param name="settings">随包导出的设置片段，可空。</param>
    /// <returns>载荷的 JSON 文本。</returns>
    public static string BuildPayload(
        IEnumerable<SavedConnection> connections,
        IEnumerable<CustomAction> actions,
        IReadOnlyDictionary<string, string>? settings = null)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("connections");
            foreach (var connection in connections)
            {
                WriteConnection(writer, connection);
            }

            writer.WriteEndArray();
            writer.WriteStartArray("actions");
            foreach (var action in actions)
            {
                writer.WriteStartObject();
                writer.WriteString("id", action.Id);
                writer.WriteString("name", action.Name);
                writer.WriteString("description", action.Description);
                writer.WriteString("scope", action.Scope);
                writer.WriteString("connection", action.Connection);
                writer.WriteString("schema", action.Schema);
                writer.WriteString("table", action.Table);
                writer.WriteString("sql", action.Sql);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartObject("settings");
            foreach (var pair in settings ?? new Dictionary<string, string>())
            {
                writer.WriteString(pair.Key, pair.Value);
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>写包：头、payload、签名三段。payload 用 base64 放一行，避免换行被改。</summary>
    public static void Save(string path, string payload, string appVersion, string keyDirectory, string? requiredVersion = null)
    {
        var bytes = Encoding.UTF8.GetBytes(payload);
        using var rsa = LoadOrCreateKey(keyDirectory);
        var signature = rsa.SignData(bytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var text = string.Join(
            "\n",
            Magic,
            "app=" + appVersion,
            "required=" + (requiredVersion ?? appVersion),
            "payload=" + Convert.ToBase64String(bytes),
            "signature=" + Convert.ToBase64String(signature),
            string.Empty);
        File.WriteAllText(path, text);
    }

    /// <summary>读取并校验配置包；返回状态、载荷与可读说明。</summary>
    /// <param name="path">包文件路径。</param>
    /// <param name="currentVersion">当前程序版本，用于版本下限比对。</param>
    /// <param name="keyDirectory">本机签名密钥所在目录。</param>
    /// <returns>包读取结果；载荷仅在状态可接受时存在。</returns>
    public static ConfigPackResult Read(string path, string currentVersion, string keyDirectory)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch (IOException error)
        {
            return new ConfigPackResult(ConfigPackStatus.Malformed, null, "读不了文件：" + error.Message);
        }

        if (lines.Length < 4 || lines[0] != Magic)
        {
            return new ConfigPackResult(ConfigPackStatus.Malformed, null, "不是 DataSurf 配置包");
        }

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in lines.Skip(1))
        {
            var split = line.IndexOf('=');
            if (split > 0)
            {
                fields[line[..split]] = line[(split + 1)..];
            }
        }

        if (!fields.TryGetValue("payload", out var payloadText))
        {
            return new ConfigPackResult(ConfigPackStatus.Malformed, null, "包内没有 payload");
        }

        byte[] payloadBytes;
        try
        {
            payloadBytes = Convert.FromBase64String(payloadText);
        }
        catch (FormatException)
        {
            return new ConfigPackResult(ConfigPackStatus.Malformed, null, "payload 不是合法 base64，文件可能被改动");
        }

        var status = ConfigPackStatus.Ok;
        string message;
        if (!fields.TryGetValue("signature", out var signatureText) || signatureText.Length == 0)
        {
            status = ConfigPackStatus.Unsigned;
            message = "包未签名，来源未验证；确认来源可信后再导入";
        }
        else
        {
            try
            {
                using var rsa = LoadOrCreateKey(keyDirectory);
                if (!rsa.VerifyData(payloadBytes, Convert.FromBase64String(signatureText), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                {
                    return new ConfigPackResult(ConfigPackStatus.BadSignature, null, "签名校验失败，包在传输或存放过程中被改动过");
                }

                message = "签名校验通过";
            }
            catch (Exception error) when (error is CryptographicException or FormatException)
            {
                return new ConfigPackResult(ConfigPackStatus.BadSignature, null, "签名校验失败：" + error.Message);
            }
        }

        var required = fields.TryGetValue("required", out var value) ? value : null;
        if (required is { Length: > 0 } && CompareVersions(currentVersion, required) < 0)
        {
            return new ConfigPackResult(ConfigPackStatus.RequiresNewer, null, "包要求程序版本不低于 " + required + "，当前是 " + currentVersion);
        }

        try
        {
            return new ConfigPackResult(status, ReadPayload(Encoding.UTF8.GetString(payloadBytes)), message);
        }
        catch (JsonException error)
        {
            return new ConfigPackResult(ConfigPackStatus.Malformed, null, "payload 结构不完整：" + error.Message);
        }
    }

    /// <summary>主版本不同的直接判低，避免 1.10 被当成小于 1.9。</summary>
    private static int CompareVersions(string current, string required)
    {
        var left = current.Split('.');
        var right = required.Split('.');
        for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            var a = i < left.Length && int.TryParse(left[i], out var x) ? x : 0;
            var b = i < right.Length && int.TryParse(right[i], out var y) ? y : 0;
            if (a != b)
            {
                return a.CompareTo(b);
            }
        }

        return 0;
    }

    private static void WriteConnection(Utf8JsonWriter writer, SavedConnection connection)
    {
        writer.WriteStartObject();
        writer.WriteString("id", connection.Id);
        writer.WriteString("name", connection.Name);
        writer.WriteString("provider", connection.ProviderId);
        writer.WriteString("connectionString", connection.ConnectionString);
        writer.WriteString("environment", connection.Environment);
        writer.WriteBoolean("readOnly", connection.ReadOnly);

        if (connection.Tunnel is { } tunnel)
        {
            writer.WriteStartObject("tunnel");
            writer.WriteString("host", tunnel.Host);
            writer.WriteNumber("port", tunnel.Port);
            writer.WriteString("user", tunnel.User);
            writer.WriteString("privateKeyPath", tunnel.PrivateKeyPath);
            writer.WriteBoolean("acceptUnknownHostKey", tunnel.AcceptUnknownHostKey);
            writer.WriteEndObject();
        }

        if (connection.Tls is { } tls)
        {
            writer.WriteStartObject("tls");
            writer.WriteString("mode", tls.Mode.ToString());
            writer.WriteString("rootCertificate", tls.RootCertificate);
            writer.WriteString("clientCertificate", tls.ClientCertificate);
            writer.WriteString("clientKey", tls.ClientKey);
            writer.WriteEndObject();
        }

        if (connection.Proxy is { } proxy)
        {
            writer.WriteStartObject("proxy");
            writer.WriteString("kind", proxy.Kind.ToString());
            writer.WriteString("host", proxy.Host);
            writer.WriteNumber("port", proxy.Port);
            writer.WriteString("user", proxy.User);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    private static ConfigPayload ReadPayload(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var connections = new List<PackConnection>();
        if (root.TryGetProperty("connections", out var connectionArray))
        {
            foreach (var item in connectionArray.EnumerateArray())
            {
                connections.Add(ReadConnection(item));
            }
        }

        var actions = new List<CustomAction>();
        if (root.TryGetProperty("actions", out var actionArray))
        {
            foreach (var item in actionArray.EnumerateArray())
            {
                actions.Add(new CustomAction(
                    Text(item, "id") ?? string.Empty,
                    Text(item, "name") ?? string.Empty,
                    Text(item, "description"),
                    Text(item, "scope") ?? "connection",
                    Text(item, "connection"),
                    Text(item, "schema"),
                    Text(item, "table"),
                    Text(item, "sql") ?? string.Empty));
            }
        }

        var settings = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty("settings", out var settingsObject))
        {
            foreach (var item in settingsObject.EnumerateObject())
            {
                settings[item.Name] = item.Value.GetString() ?? string.Empty;
            }
        }

        return new ConfigPayload(connections, actions, settings);
    }

    private static PackConnection ReadConnection(JsonElement item)
    {
        SshTunnelOptions? tunnel = null;
        if (item.TryGetProperty("tunnel", out var tunnelJson) && tunnelJson.ValueKind == JsonValueKind.Object)
        {
            tunnel = new SshTunnelOptions(
                Text(tunnelJson, "host") ?? string.Empty,
                Number(tunnelJson, "port") ?? 22,
                Text(tunnelJson, "user"),
                PrivateKeyPath: Text(tunnelJson, "privateKeyPath"),
                AcceptUnknownHostKey: Boolean(tunnelJson, "acceptUnknownHostKey"));
        }

        TlsOptions? tls = null;
        if (item.TryGetProperty("tls", out var tlsJson) && tlsJson.ValueKind == JsonValueKind.Object)
        {
            tls = new TlsOptions(
                Enum.TryParse<TlsMode>(Text(tlsJson, "mode"), out var mode) ? mode : TlsMode.Prefer,
                Text(tlsJson, "rootCertificate"),
                Text(tlsJson, "clientCertificate"),
                Text(tlsJson, "clientKey"));
        }

        ProxyOptions? proxy = null;
        if (item.TryGetProperty("proxy", out var proxyJson) && proxyJson.ValueKind == JsonValueKind.Object)
        {
            proxy = new ProxyOptions(
                Enum.TryParse<ProxyKind>(Text(proxyJson, "kind"), out var kind) ? kind : ProxyKind.None,
                Text(proxyJson, "host") ?? string.Empty,
                Number(proxyJson, "port") ?? 1080,
                Text(proxyJson, "user"));
        }

        return new PackConnection(
            Text(item, "id") ?? string.Empty,
            Text(item, "name") ?? string.Empty,
            Text(item, "provider") ?? string.Empty,
            Text(item, "connectionString") ?? string.Empty,
            Text(item, "environment"),
            Boolean(item, "readOnly"),
            tunnel,
            tls,
            proxy);
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : null;

    private static bool Boolean(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}

