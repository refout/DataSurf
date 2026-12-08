namespace DataSurf.Core.Connections;

/// <summary>
/// 高级页单个驱动属性：键 + 说明。.NET 连接串 builder 不暴露驱动元数据说明，
/// 取不到说明时留空，不编造文案（对标 DriverPropertyInfo.description 缺失留空口径）。
/// </summary>
public sealed record AdvancedPropertyEntry(string Key, string Description);

/// <summary>
/// 各 provider 高级页可选属性目录。键来自五个连接串 builder 识别的关键字
/// （Npgsql / MySqlConnector / SqlClient / Sqlite / StackExchange.Redis），
/// 一行一项；不把属性拼成 Key=Value; 连接串，也不拿连接串回灌界面。
/// </summary>
public static class AdvancedPropertyCatalog
{
    // 取证：docs/decompile/advanced.md · DriverPropertiesComponent.java:88-90
    // PROHIBITED_PROPERTIES_NAMES（不区分大小写）：主表单已采集的连接要素不再进属性表。
    private static readonly HashSet<string> Prohibited = new(StringComparer.OrdinalIgnoreCase)
    {
        "user", "password", "host", "port", "dbname", "database", "pwd", "uid", "pghost", "pgport", "pgdbname",
    };

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<AdvancedPropertyEntry>> Catalog =
        new Dictionary<string, IReadOnlyList<AdvancedPropertyEntry>>(StringComparer.OrdinalIgnoreCase)
        {
            ["postgres"] = Build(
                "Application Name",
                "Auto Prepare Min Usages",
                "Cancellation Timeout",
                "Check Certificate Revocation",
                "Client Encoding",
                "Command Timeout",
                "Connection Idle Lifetime",
                "Connection Lifetime",
                "Connection Pruning Interval",
                "Database",
                "Encoding",
                "Enlist",
                "Gss Encryption Mode",
                "Host Recheck Seconds",
                "Include Error Detail",
                "Include Failed Batched Command",
                "Include Realm",
                "Internal Command Timeout",
                "Keep Alive",
                "Kerberos Service Name",
                "Load Balance Hosts",
                "Load Table Composites",
                "Log Parameters",
                "Max Auto Prepare",
                "Max Pool Size",
                "Min Pool Size",
                "No Reset On Close",
                "Passfile",
                "Persist Security Info",
                "Pooling",
                "Read Buffer Size",
                "Require Auth",
                "Root Certificate",
                "Search Path",
                "Server Compatibility Mode",
                "Socket Receive Buffer Size",
                "Socket Send Buffer Size",
                "Ssl Certificate",
                "Ssl Key",
                "Ssl Mode",
                "Ssl Negotiation",
                "Ssl Password",
                "Target Session Attributes",
                "Tcp Keep Alive",
                "Tcp Keep Alive Interval",
                "Tcp Keep Alive Time",
                "Timeout",
                "Timezone",
                "Trust Server Certificate",
                "Write Buffer Size"),
            ["mysql"] = Build(
                "Allow Load Local Infile",
                "Allow Public Key Retrieval",
                "Allow User Variables",
                "Allow Zero DateTime",
                "Application Name",
                "Auto Enlist",
                "CA Certificate File",
                "Cancellation Timeout",
                "Certificate File",
                "Certificate Password",
                "Certificate Store Location",
                "Certificate Thumbprint",
                "Character Set",
                "Connection Idle Ping Time",
                "Connection Idle Timeout",
                "Connection Life Time",
                "Connection Protocol",
                "Connection Reset",
                "Connection Timeout",
                "Convert Zero DateTime",
                "DateTime Kind",
                "Default Command Timeout",
                "Defer Connection Reset",
                "Dns Check Interval",
                "Force Synchronous",
                "Guid Format",
                "Ignore Command Transaction",
                "Ignore Prepare",
                "Interactive Session",
                "Keepalive",
                "Load Balance",
                "Maximum Pool Size",
                "Minimum Pool Size",
                "No Backslash Escapes",
                "Old Guids",
                "Persist Security Info",
                "Pipe Name",
                "Pipelining",
                "Pooling",
                "Server Redirection Mode",
                "Server RSA Public Key File",
                "Server SPN",
                "Skip Certificate Revocation Check",
                "Ssl Ca",
                "Ssl Cert",
                "Ssl Key",
                "Ssl Mode",
                "Tls Cipher Suites",
                "Tls Version",
                "Treat Tiny As Boolean",
                "Use Affected Rows",
                "Use Compression",
                "Use Xa Transactions"),
            ["sqlserver"] = Build(
                "Application Intent",
                "Application Name",
                "AttachDbFilename",
                "Pool Blocking Period",
                "Command Timeout",
                "Connect Timeout",
                "Current Language",
                "Encrypt",
                "Enlist",
                "Host Name In Certificate",
                "Server Certificate",
                "Integrated Security",
                "Load Balance Timeout",
                "Connection Idle Timeout",
                "Multiple Active Result Sets",
                "Max Pool Size",
                "Min Pool Size",
                "Multi Subnet Failover",
                "Packet Size",
                "Persist Security Info",
                "Pooling",
                "Replication",
                "Transaction Binding",
                "Trust Server Certificate",
                "Type System Version",
                "User Instance",
                "Workstation ID",
                "Connect Retry Count",
                "Connect Retry Interval",
                "Authentication",
                "Column Encryption Setting",
                "Enclave Attestation Url",
                "Attestation Protocol",
                "IP Address Preference",
                "Server SPN",
                "Failover Partner SPN"),
            ["sqlite"] = Build(
                "Mode",
                "Cache",
                "Foreign Keys",
                "Recursive Triggers",
                "Default Timeout",
                "Pooling",
                "Vfs",
                "Command Timeout"),
            ["redis"] = Build(
                "abortConnect",
                "allowAdmin",
                "asyncTimeout",
                "channelPrefix",
                "checkCertificateRevocation",
                "configCheckSeconds",
                "connectRetry",
                "connectTimeout",
                "defaultVersion",
                "heartbeatInterval",
                "highIntegrity",
                "keepAlive",
                "proxy",
                "resolveDns",
                "responseTimeout",
                "serviceName",
                "ssl",
                "sslHost",
                "syncTimeout",
                "tieBreaker",
                "writeBuffer"),
        };

    /// <summary>按 provider 取属性目录；未知 provider 返回空列表。</summary>
    public static IReadOnlyList<AdvancedPropertyEntry> ForProvider(string? providerId)
    {
        if (providerId is not null && Catalog.TryGetValue(providerId, out var entries))
        {
            return entries;
        }

        return Array.Empty<AdvancedPropertyEntry>();
    }

    private static IReadOnlyList<AdvancedPropertyEntry> Build(params string[] keys) =>
        keys.Where(static key => !Prohibited.Contains(key))
            .Select(static key => new AdvancedPropertyEntry(key, string.Empty))
            .ToArray();
}
