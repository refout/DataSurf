using DataSurf.Abstractions;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 隧道目标：从连接串里取出真实主机与端口，并在隧道建立后把连接串改写成回环地址。
/// provider 不感知隧道，只拿到一条到 127.0.0.1:本地端口的连接串。
/// </summary>
public static class TunnelTarget
{
    /// <summary>从连接串解析隧道目标的主机与端口。</summary>
    /// <param name="providerId">provider 标识，如 postgres、mysql、sqlserver、redis。</param>
    /// <param name="connectionString">原始连接串。</param>
    /// <returns>解析出的目标主机与端口。</returns>
    /// <exception cref="ProviderException">连接串缺少主机，或该 provider 不支持隧道。</exception>
    public static (string Host, int Port) Resolve(string providerId, string connectionString) =>
        providerId.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" => ResolveEndpoint(connectionString, 5432, "host"),
            "mysql" => ResolveEndpoint(connectionString, 3306, "server", "host"),
            "sqlserver" or "sqlserverms" => ResolveSqlServer(connectionString),
            "redis" => ResolveRedis(connectionString, 6379),
            "sqlite" => throw new ProviderException(
                ProviderErrorKind.Unknown,
                "SQLite 是本地文件，不需要也不支持 SSH 隧道"),
            _ => throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 未定义隧道目标：" + providerId),
        };

    /// <summary>把连接串里的主机与端口替换为回环地址上的转发端口，其余参数原样保留。</summary>
    /// <param name="providerId">provider 标识，如 postgres、mysql、sqlserver、redis。</param>
    /// <param name="connectionString">原始连接串。</param>
    /// <param name="localPort">本地转发端口。</param>
    /// <returns>指向 127.0.0.1 本地转发端口的改写后连接串。</returns>
    /// <exception cref="ProviderException">该 provider 未定义隧道改写规则。</exception>
    public static string Rewrite(string providerId, string connectionString, int localPort) =>
        providerId.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" => RewriteEndpoint(connectionString, localPort, "Host"),
            "mysql" => RewriteEndpoint(connectionString, localPort, "Server"),
            "sqlserver" or "sqlserverms" => RewriteSqlServer(connectionString, localPort),
            "redis" => RewriteRedis(connectionString, localPort),
            _ => throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 未定义隧道改写规则：" + providerId),
        };

    private static (string Host, int Port) ResolveEndpoint(string connectionString, int defaultPort, params string[] hostKeys)
    {
        var map = ParseKeyValue(connectionString);
        string? host = null;
        foreach (var key in hostKeys)
        {
            if (map.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                host = value;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "连接串缺少 Host，无法确定隧道目标");
        }

        var port = defaultPort;
        if (map.TryGetValue("port", out var raw) && int.TryParse(raw, out var parsed) && parsed > 0)
        {
            port = parsed;
        }

        return (host, port);
    }

    private static (string Host, int Port) ResolveSqlServer(string connectionString)
    {
        var map = ParseKeyValue(connectionString);
        if (!map.TryGetValue("server", out var server) || string.IsNullOrWhiteSpace(server))
        {
            if (!map.TryGetValue("host", out server) || string.IsNullOrWhiteSpace(server))
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "连接串缺少 Server，无法确定隧道目标");
            }
        }

        var port = 1433;
        var comma = server.IndexOf(',', StringComparison.Ordinal);
        if (comma >= 0)
        {
            var portText = server[(comma + 1)..];
            server = server[..comma];
            if (int.TryParse(portText, out var inlinePort) && inlinePort > 0)
            {
                port = inlinePort;
            }
        }

        if (map.TryGetValue("port", out var raw) && int.TryParse(raw, out var parsed) && parsed > 0)
        {
            port = parsed;
        }

        return (server, port);
    }

    private static string RewriteEndpoint(string connectionString, int localPort, string hostLabel)
    {
        var pairs = StripEndpointSegments(connectionString)
            .Select(static pair => pair.Key + "=" + pair.Value)
            .ToList();

        pairs.Insert(0, "Port=" + localPort);
        pairs.Insert(0, hostLabel + "=127.0.0.1");
        return string.Join(';', pairs) + ";";
    }

    private static string RewriteSqlServer(string connectionString, int localPort)
    {
        var kept = StripEndpointSegments(connectionString)
            .Select(static pair => pair.Key + "=" + pair.Value)
            .ToList();

        kept.Insert(0, "Server=127.0.0.1," + localPort);
        return string.Join(';', kept) + ";";
    }

    private static List<(string Key, string Value)> StripEndpointSegments(string connectionString) =>
        connectionString
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(static segment => segment.Split('=', 2))
            .Where(static parts => parts.Length == 2)
            .Select(static parts => (Key: parts[0].Trim(), Value: parts[1].Trim()))
            .Where(static pair => !IsEndpointKey(pair.Key))
            .ToList();

    private static (string Host, int Port) ResolveRedis(string connectionString, int defaultPort)
    {
        // 支持 host:port、host、host:port,password=xxx、以及 host=...;port=... 两种写法
        if (LooksLikeKeyValue(connectionString))
        {
            var map = ParseRedisOptions(connectionString);
            var host = map.GetValueOrDefault("host") ?? map.GetValueOrDefault("server");
            if (string.IsNullOrWhiteSpace(host))
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "连接串缺少 Host，无法确定隧道目标");
            }

            var port = map.TryGetValue("port", out var raw) && int.TryParse(raw, out var parsed) ? parsed : defaultPort;
            return (host, port);
        }

        var head = connectionString.Split(',')[0].Trim();
        var colon = head.LastIndexOf(':');
        if (colon < 0)
        {
            return (head, defaultPort);
        }

        if (!int.TryParse(head[(colon + 1)..], out var portValue) || portValue <= 0)
        {
            return (head, defaultPort);
        }

        return (head[..colon], portValue);
    }

    private static string RewriteRedis(string connectionString, int localPort)
    {
        if (LooksLikeKeyValue(connectionString))
        {
            var separator = connectionString.Contains(';', StringComparison.Ordinal) ? ";" : ",";
            var kept = connectionString
                .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(static segment => !IsEndpointKey(segment))
                .ToList();
            kept.Insert(0, "port=" + localPort);
            kept.Insert(0, "host=127.0.0.1");
            return string.Join(separator, kept);
        }

        var segments = connectionString.Split(',');
        var tail = segments.Length > 1 ? string.Concat(segments.Skip(1).Select(static s => "," + s)) : string.Empty;
        return "127.0.0.1:" + localPort + tail;
    }

    /// <summary>兼容 host=...;port=... 与 host=...,port=... 两种写法；host:port 不算键值形式。</summary>
    private static Dictionary<string, string> ParseRedisOptions(string connectionString)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in connectionString.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = segment.Split('=', 2);
            if (parts.Length == 2)
            {
                map[parts[0].Trim()] = parts[1].Trim();
            }
        }

        return map;
    }

    private static bool LooksLikeKeyValue(string connectionString)
    {
        foreach (var segment in connectionString.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = segment.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var key = segment[..separator].Trim();
            if (string.Equals(key, "host", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "server", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "port", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsEndpointKey(string key) =>
        string.Equals(key, "host", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "server", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "port", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string> ParseKeyValue(string connectionString)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = segment.Split('=', 2);
            if (parts.Length == 2)
            {
                map[parts[0].Trim()] = parts[1].Trim();
            }
        }

        return map;
    }
}
