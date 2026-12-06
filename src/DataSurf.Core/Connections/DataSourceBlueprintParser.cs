using System.Text.RegularExpressions;
using DataSurf.Abstractions;

namespace DataSurf.Core.Connections;

/// <summary>
/// 从路径 / URL / 选中文本 / SQL 注释里推导新建数据源草稿的纯逻辑。
/// 不碰 UI、不碰存储；解析口径与连接表单 <c>ConnectDialog</c> 拼出的连接串保持一致。
/// </summary>
public static class DataSourceBlueprintParser
{
    private static readonly string[] SqliteExtensions = [".db", ".sqlite", ".sqlite3", ".db3", ".s3db"];
    private static readonly string[] TextExtensions = [".txt", ".ini", ".env", ".conf", ".cfg", ".properties"];

    private static readonly Regex UrlPattern = new(
        @"((?:jdbc:)?(?:postgresql|postgres|mysql|mariadb|sqlserver|mssql|sqlite)://[^\s""'<>]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>按 provider 给默认端口；未知返回 null。</summary>
    public static int? DefaultPort(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => 5432,
        "mysql" or "mariadb" => 3306,
        "sqlserver" or "mssql" => 1433,
        _ => null,
    };

    /// <summary>本地路径：SQLite/DB 文件直接成草稿；文本文件里再找一行连接串或 URL。</summary>
    public static bool TryFromPath(string? path, out DataSourceBlueprint blueprint)
    {
        blueprint = default!;
        var trimmed = (path ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        var normalized = trimmed.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        var extension = Path.GetExtension(normalized).ToLowerInvariant();
        if (SqliteExtensions.Contains(extension))
        {
            var name = Path.GetFileNameWithoutExtension(normalized);
            blueprint = new DataSourceBlueprint(
                "sqlite",
                string.IsNullOrWhiteSpace(name) ? "SQLite 文件" : name,
                "Data Source=" + trimmed,
                Source: "path");
            return true;
        }

        if (TextExtensions.Contains(extension) && File.Exists(trimmed))
        {
            string? line = null;
            try
            {
                line = File.ReadLines(trimmed).FirstOrDefault(static candidate =>
                    ContainsUrl(candidate) || LooksLikeConnectionString(candidate));
            }
            catch (IOException)
            {
                return false;
            }

            if (line is null)
            {
                return false;
            }

            if (TryFromUrl(line, out var fromUrl))
            {
                blueprint = fromUrl with { Source = "path" };
                return true;
            }

            if (TryFromConnectionString(line, out var fromString))
            {
                var fileName = Path.GetFileNameWithoutExtension(trimmed);
                blueprint = fromString with { Name = fileName, Source = "path" };
                return true;
            }
        }

        return false;
    }

    /// <summary>从 JDBC URL 或标准 scheme URL 解析方言、主机、端口与库名。</summary>
    public static bool TryFromUrl(string? url, out DataSourceBlueprint blueprint)
    {
        blueprint = default!;
        var trimmed = (url ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        if (trimmed.StartsWith("jdbc:sqlite:", StringComparison.OrdinalIgnoreCase))
        {
            var sqlitePath = trimmed["jdbc:sqlite:".Length..];
            blueprint = new DataSourceBlueprint(
                "sqlite",
                Path.GetFileNameWithoutExtension(sqlitePath),
                "Data Source=" + sqlitePath,
                Database: sqlitePath,
                Source: "url");
            return true;
        }

        var match = UrlPattern.Match(trimmed);
        if (!match.Success)
        {
            return false;
        }

        var candidate = match.Groups[1].Value;
        var providerId = DetectProvider(candidate, out var schemeRest);
        if (providerId is null)
        {
            return false;
        }

        if (providerId == "sqlite")
        {
            var sqlitePath = ExtractSqlitePath(schemeRest);
            if (sqlitePath.Length == 0)
            {
                return false;
            }

            blueprint = new DataSourceBlueprint(
                "sqlite",
                Path.GetFileNameWithoutExtension(sqlitePath),
                "Data Source=" + sqlitePath,
                Database: sqlitePath,
                Source: "url");
            return true;
        }

        if (!TryParseAuthority(schemeRest, out var user, out var password, out var host, out var port, out var database, out var query))
        {
            return false;
        }

        database ??= QueryValue(query, "database") ?? QueryValue(query, "databasename") ?? QueryValue(query, "db");
        user ??= QueryValue(query, "user") ?? QueryValue(query, "username");
        password ??= QueryValue(query, "password");

        var connectionString = BuildServerString(providerId, host, port, database, user, password);
        var name = database ?? host ?? providerId;
        blueprint = new DataSourceBlueprint(
            providerId,
            name,
            connectionString,
            host,
            port,
            database,
            user,
            Source: "url");
        return true;
    }

    /// <summary>从当前选中文本推导；文本里没有可用信息时退回当前连接上下文预填。</summary>
    public static bool TryFromSelection(string? text, SavedConnection? context, out DataSourceBlueprint blueprint)
    {
        blueprint = default!;
        var trimmed = (text ?? string.Empty).Trim();

        if (trimmed.Length > 0 && TryFromUrl(trimmed, out var fromUrl))
        {
            blueprint = fromUrl with { Source = "selection" };
            return true;
        }

        if (trimmed.Length > 0 && TryParseKeyedText(trimmed, context?.ProviderId ?? "postgres", out var fromText))
        {
            blueprint = fromText with { Source = "selection" };
            return true;
        }

        if (context is null)
        {
            return false;
        }

        blueprint = new DataSourceBlueprint(
            context.ProviderId,
            context.Name + " 副本",
            context.ConnectionString,
            Database: DatabaseName(context.ConnectionString),
            Source: "selection");
        return true;
    }

    /// <summary>扫描 SQL 文本（含注释行）里的 URL 与连接串，去重后返回草稿列表。</summary>
    public static IReadOnlyList<DataSourceBlueprint> ExtractFromSql(string? sql)
    {
        var results = new List<DataSourceBlueprint>();
        if (string.IsNullOrWhiteSpace(sql))
        {
            return results;
        }

        foreach (Match match in UrlPattern.Matches(sql))
        {
            if (TryFromUrl(match.Value, out var blueprint) && results.All(existing =>
                    !existing.Name.Equals(blueprint.Name, StringComparison.OrdinalIgnoreCase)))
            {
                results.Add(blueprint with { Source = "sql" });
            }
        }

        foreach (var rawLine in sql.Split('\n'))
        {
            var line = StripSqlComment(rawLine);
            if (LooksLikeConnectionString(line) && TryFromConnectionString(line, out var blueprint)
                && results.All(existing => !existing.Name.Equals(blueprint.Name, StringComparison.OrdinalIgnoreCase)))
            {
                results.Add(blueprint with { Source = "sql" });
            }
        }

        return results;
    }

    /// <summary>重名时追加序号后缀：crm-prod → crm-prod 2 → crm-prod 3。</summary>
    public static string UniqueName(string baseName, IReadOnlyCollection<string> existingNames)
    {
        var trimmed = string.IsNullOrWhiteSpace(baseName) ? "数据源" : baseName.Trim();
        var candidate = trimmed;
        var suffix = 2;
        while (existingNames.Any(name => name.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = trimmed + " " + suffix;
            suffix++;
        }

        return candidate;
    }

    private static string? DetectProvider(string url, out string rest)
    {
        rest = url;
        var schemeSeparator = url.IndexOf("://", StringComparison.Ordinal);
        if (schemeSeparator < 0)
        {
            return null;
        }

        var scheme = url[..schemeSeparator].ToLowerInvariant();
        rest = url[(schemeSeparator + 3)..];
        if (scheme.StartsWith("jdbc:", StringComparison.OrdinalIgnoreCase))
        {
            scheme = scheme["jdbc:".Length..];
        }

        return scheme switch
        {
            "postgresql" or "postgres" => "postgres",
            "mysql" or "mariadb" => "mysql",
            "sqlserver" or "mssql" => "sqlserver",
            "sqlite" => "sqlite",
            _ => null,
        };
    }

    private static string ExtractSqlitePath(string rest)
    {
        if (rest.StartsWith("//", StringComparison.Ordinal))
        {
            rest = rest[2..];
        }

        var queryIndex = rest.IndexOf('?');
        if (queryIndex >= 0)
        {
            rest = rest[..queryIndex];
        }

        return rest.TrimStart('/');
    }

    private static bool TryParseAuthority(
        string rest,
        out string? user,
        out string? password,
        out string host,
        out int? port,
        out string? database,
        out string? query)
    {
        user = null;
        password = null;
        host = string.Empty;
        port = null;
        database = null;
        query = null;

        var queryIndex = rest.IndexOf('?');
        var authorityPart = rest;
        if (queryIndex >= 0)
        {
            authorityPart = rest[..queryIndex];
            query = rest[(queryIndex + 1)..];
        }

        var slashIndex = authorityPart.IndexOf('/');
        var authority = slashIndex >= 0 ? authorityPart[..slashIndex] : authorityPart;
        var pathPart = slashIndex >= 0 ? authorityPart[(slashIndex + 1)..] : string.Empty;
        if (pathPart.Length > 0)
        {
            database = pathPart.Split('/')[0];
        }

        var atIndex = authority.LastIndexOf('@');
        var hostPart = authority;
        if (atIndex >= 0)
        {
            var credential = authority[..atIndex];
            hostPart = authority[(atIndex + 1)..];
            var colon = credential.IndexOf(':');
            if (colon >= 0)
            {
                user = credential[..colon];
                password = credential[(colon + 1)..];
            }
            else
            {
                user = credential;
            }
        }

        var portColon = hostPart.LastIndexOf(':');
        if (portColon > 0 && int.TryParse(hostPart[(portColon + 1)..], out var parsedPort))
        {
            host = hostPart[..portColon];
            port = parsedPort;
        }
        else
        {
            host = hostPart;
        }

        return host.Length > 0;
    }

    private static string BuildServerString(
        string providerId,
        string host,
        int? port,
        string? database,
        string? user,
        string? password)
    {
        var resolvedPort = port ?? DefaultPort(providerId) ?? 0;
        var safeUser = user ?? string.Empty;
        var safePassword = password ?? string.Empty;
        var safeDatabase = database ?? string.Empty;

        return providerId switch
        {
            "mysql" => "Server=" + host
                       + ";Port=" + resolvedPort
                       + ";Database=" + safeDatabase
                       + ";User ID=" + safeUser
                       + ";Password=" + safePassword
                       + ";Connection Timeout=15",
            "sqlserver" => "Server=" + host + "," + resolvedPort
                          + ";Database=" + safeDatabase
                          + ";User ID=" + safeUser
                          + ";Password=" + safePassword
                          + ";Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15",
            _ => "Host=" + host
                 + ";Port=" + resolvedPort
                 + ";Username=" + safeUser
                 + ";Password=" + safePassword
                 + ";Database=" + safeDatabase
                 + ";Timeout=15",
        };
    }

    private static bool TryFromConnectionString(string text, out DataSourceBlueprint blueprint)
    {
        blueprint = default!;
        var normalized = text.Trim();
        var providerId = LooksLikeSqlServerString(normalized)
            ? "sqlserver"
            : normalized.StartsWith("Server=", StringComparison.OrdinalIgnoreCase)
                ? "mysql"
                : normalized.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase)
                    ? "sqlite"
                    : normalized.StartsWith("Host=", StringComparison.OrdinalIgnoreCase)
                        ? "postgres"
                        : null;

        if (providerId is null)
        {
            return false;
        }

        var values = ParseKeyValue(normalized);
        string host = values.GetValueOrDefault("Host") ?? values.GetValueOrDefault("Server") ?? string.Empty;
        var database = values.GetValueOrDefault("Database") ?? values.GetValueOrDefault("DatabaseName");
        var user = values.GetValueOrDefault("Username") ?? values.GetValueOrDefault("User ID") ?? values.GetValueOrDefault("User");
        var portText = values.GetValueOrDefault("Port");
        int? port = int.TryParse(portText, out var parsedPort) ? parsedPort : DefaultPort(providerId);

        blueprint = providerId == "sqlite"
            ? new DataSourceBlueprint("sqlite", database ?? "SQLite", normalized, Database: database, Source: "string")
            : new DataSourceBlueprint(
                providerId,
                database ?? host ?? providerId,
                normalized,
                host,
                port,
                database,
                user,
                Source: "string");
        return true;
    }

    private static bool TryParseKeyedText(string text, string fallbackProvider, out DataSourceBlueprint blueprint)
    {
        blueprint = default!;
        var values = ParseFreeTextTokens(text);
        var host = values.GetValueOrDefault("Host") ?? values.GetValueOrDefault("Server") ?? values.GetValueOrDefault("host");
        var database = values.GetValueOrDefault("Database") ?? values.GetValueOrDefault("DB") ?? values.GetValueOrDefault("db");
        if (string.IsNullOrEmpty(host) && string.IsNullOrEmpty(database))
        {
            return false;
        }

        var providerId = fallbackProvider;
        var portText = values.GetValueOrDefault("Port");
        int? port = int.TryParse(portText, out var parsedPort) ? parsedPort : DefaultPort(providerId);
        var user = values.GetValueOrDefault("User") ?? values.GetValueOrDefault("Username");
        var password = values.GetValueOrDefault("Password");
        var connectionString = BuildServerString(providerId, host ?? "localhost", port, database, user, password);
        blueprint = new DataSourceBlueprint(
            providerId,
            database ?? host ?? providerId,
            connectionString,
            host,
            port,
            database,
            user,
            Source: "selection");
        return true;
    }

    private static bool LooksLikeConnectionString(string text) =>
        text.Contains("Host=", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Server=", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Data Source=", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeSqlServerString(string text) =>
        text.StartsWith("Server=", StringComparison.OrdinalIgnoreCase) && text.Contains(",", StringComparison.Ordinal);

    private static Dictionary<string, string> ParseFreeTextTokens(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in text.Split([';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = token.IndexOf('=');
            if (equals > 0)
            {
                values[token[..equals].Trim()] = token[(equals + 1)..].Trim();
            }
        }

        return values;
    }

    private static Dictionary<string, string> ParseKeyValue(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = segment.IndexOf('=');
            if (equals > 0)
            {
                var key = segment[..equals].Trim();
                var value = segment[(equals + 1)..].Trim();
                values[key] = value;
            }
        }

        return values;
    }

    private static string? QueryValue(string? query, string key)
    {
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=');
            if (equals > 0 && pair[..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(pair[(equals + 1)..].Trim());
            }
        }

        return null;
    }

    private static string StripSqlComment(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith("--", StringComparison.Ordinal))
        {
            trimmed = trimmed[2..].Trim();
        }

        var blockStart = trimmed.IndexOf("/*", StringComparison.Ordinal);
        if (blockStart >= 0)
        {
            trimmed = trimmed[..blockStart].Trim();
        }

        return trimmed;
    }

    private static bool ContainsUrl(string text) => UrlPattern.IsMatch(text);

    private static string? DatabaseName(string connectionString) =>
        ParseKeyValue(connectionString).GetValueOrDefault("Database");
}
