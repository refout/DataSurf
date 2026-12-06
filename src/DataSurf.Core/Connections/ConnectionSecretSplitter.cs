namespace DataSurf.Core.Connections;

/// <summary>
/// 连接串里的密码单独拆出来存。各 provider 的写法不同，只处理我们支持的三种，
/// 拆不出来就原样返回——不猜，也不偷偷改动用户给的连接串。
/// </summary>
public static class ConnectionSecretSplitter
{
    /// <summary>返回不含密码的连接串与密码（没有则 null）。</summary>
    public static (string Sanitized, string? Secret) Split(string providerId, string connectionString) =>
        providerId.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" or "mysql" or "sqlserver" or "sqlserverms" => SplitKeyValue(connectionString, "password"),
            "redis" => SplitRedis(connectionString),
            _ => (connectionString, null),
        };

    /// <summary>把密码放回去。密码里的特殊字符按连接串语法转义。</summary>
    public static string Merge(string providerId, string connectionString, string? secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return connectionString;
        }

        return providerId.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" or "mysql" or "sqlserver" or "sqlserverms" => AppendKeyValue(connectionString, "Password", secret),
            "redis" => AppendRedis(connectionString, secret),
            _ => connectionString,
        };
    }

    private static (string, string?) SplitKeyValue(string connectionString, string key)
    {
        var kept = new List<string>();
        string? secret = null;
        foreach (var segment in connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = segment.Split('=', 2);
            if (parts.Length == 2 && string.Equals(parts[0].Trim(), key, StringComparison.OrdinalIgnoreCase))
            {
                secret = parts[1].Trim().Trim('"', '\'');
                continue;
            }

            kept.Add(segment.Trim());
        }

        return (string.Join(';', kept) + ";", secret);
    }

    private static string AppendKeyValue(string connectionString, string key, string value)
    {
        var text = connectionString.TrimEnd(';') + ";";
        var quoted = value.Contains(';', StringComparison.Ordinal) || value.Contains('"', StringComparison.Ordinal)
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
        return text + key + "=" + quoted + ";";
    }

    private static (string, string?) SplitRedis(string connectionString)
    {
        // 支持 host:port,password=xxx 与 host=...;password=... 两种写法
        if (!connectionString.Contains('=', StringComparison.Ordinal))
        {
            return (connectionString, null);
        }

        var separator = connectionString.Contains(';', StringComparison.Ordinal) ? ';' : ',';
        var kept = new List<string>();
        string? secret = null;
        foreach (var segment in connectionString.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = segment.Split('=', 2);
            if (parts.Length == 2 && string.Equals(parts[0].Trim(), "password", StringComparison.OrdinalIgnoreCase))
            {
                secret = parts[1].Trim();
                continue;
            }

            kept.Add(segment.Trim());
        }

        return (string.Join(separator, kept), secret);
    }

    private static string AppendRedis(string connectionString, string secret) =>
        connectionString + (connectionString.Contains('=', StringComparison.Ordinal) ? ";" : ",") + "password=" + secret;
}
