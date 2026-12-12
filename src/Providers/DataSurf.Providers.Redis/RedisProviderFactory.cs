using System.Net;
using System.Security.Cryptography.X509Certificates;
using DataSurf.Abstractions;
using StackExchange.Redis;

namespace DataSurf.Providers.Redis;

/// <summary>Redis 的 provider 入口；按命令清单区分只读与写入命令。</summary>
public sealed class RedisProviderFactory : IProviderFactory
{
    /// <summary>Redis provider 的静态描述：标识、显示名与已声明的能力位。</summary>
    public static readonly ProviderDescriptor RedisDescriptor = new(
        "redis",
        "Redis",
        Capabilities.Query | Capabilities.KeyValue | Capabilities.CommandConsole | Capabilities.Metrics);

    private static readonly HashSet<string> ReadCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "PING", "GET", "MGET", "STRLEN", "EXISTS", "TTL", "PTTL", "TYPE", "SCAN",
        "HGET", "HGETALL", "HMGET", "HLEN", "HKEYS", "HVALS",
        "LLEN", "LRANGE", "SMEMBERS", "SCARD", "ZCARD", "ZRANGE", "ZSCORE",
        "DBSIZE", "INFO"
    };

    /// <summary>连接阶段等待上限（毫秒）；不可达时在该预算内快速失败。</summary>
    public const int ConnectTimeoutMs = 5000;

    private const int CommandTimeoutMs = 5000;
    private const int ConnectRetryAttempts = 1;
    private const int KeepAliveSeconds = 30;

    /// <inheritdoc />
    public ProviderDescriptor Descriptor => RedisDescriptor;

    /// <inheritdoc />
    public async Task<IDbSession> OpenAsync(ConnectionProfile profile, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ConfigurationOptions options;
        try
        {
            options = ConfigurationOptions.Parse(profile.ConnectionString);
        }
        catch (Exception ex)
        {
            throw new ProviderException(ProviderErrorKind.Unreachable, "连接配置无法解析：" + ex.Message, ex);
        }

        // 快速失败口径：AbortOnConnectFail=true 让不可达在初始连接阶段就抛错，不保留后台无限重连；
        // 初始连接只试一次，连接/命令等待均封顶 5s，避免测试连接或打开会话在不可达场景下长时间挂起。
        options.AbortOnConnectFail = true;
        options.ConnectTimeout = ConnectTimeoutMs;
        options.SyncTimeout = CommandTimeoutMs;
        options.AsyncTimeout = CommandTimeoutMs;
        options.ConnectRetry = ConnectRetryAttempts;
        options.KeepAlive = KeepAliveSeconds;

        if (profile.Tls is { } tls)
        {
            options.Ssl = true;
            options.SslHost = options.EndPoints.FirstOrDefault() is DnsEndPoint dns ? dns.Host : null;
            if (tls.Mode == TlsMode.VerifyFull)
            {
                options.CertificateValidation += (_, certificate, chain, errors) =>
                    ChainTrust.Verify(certificate as X509Certificate2, chain, errors, tls.RootCertificate);
            }
            else if (tls.Mode == TlsMode.Require)
            {
                options.CertificateValidation += (_, _, _, _) => true;
            }
        }

        ConnectionMultiplexer? multiplexer = null;
        try
        {
            multiplexer = await ConnectionMultiplexer.ConnectAsync(options);
            return new RedisSession(multiplexer, profile.ReadOnly);
        }
        catch (RedisConnectionException ex)
        {
            await ReleaseMultiplexerAsync(multiplexer);
            throw new ProviderException(ProviderErrorKind.Unreachable, ex.Message, ex);
        }
        catch (Exception ex)
        {
            await ReleaseMultiplexerAsync(multiplexer);
            throw new ProviderException(ProviderErrorKind.Unknown, ex.Message, ex);
        }
    }

    /// <summary>
    /// 失败路径释放多路复用器：连接抛错后工厂仍持有内部实例引用，若不显式关闭，
    /// 其后台重连/心跳线程会继续驻留进程；关闭并 Dispose 以释放定时器与线程。
    /// </summary>
    private static async Task ReleaseMultiplexerAsync(ConnectionMultiplexer? multiplexer)
    {
        if (multiplexer is null)
        {
            return;
        }

        try
        {
            await multiplexer.CloseAsync();
        }
        catch
        {
            // 释放阶段的次级异常不再向外抛。
        }

        try
        {
            multiplexer.Dispose();
        }
        catch
        {
            // 释放阶段的次级异常不再向外抛。
        }
    }

    internal static bool IsReadCommand(string command) => ReadCommands.Contains(command);
}

internal sealed class RedisSession : IDbSession
{
    private readonly ConnectionMultiplexer _multiplexer;
    private readonly IDatabase _database;

    public RedisSession(ConnectionMultiplexer multiplexer, bool readOnly)
    {
        _multiplexer = multiplexer;
        _database = multiplexer.GetDatabase();
        ReadOnly = readOnly;
    }

    public ProviderDescriptor Descriptor => RedisProviderFactory.RedisDescriptor;

    public bool ReadOnly { get; }

    public Task PingAsync(CancellationToken cancellationToken) => _database.PingAsync();

    public async Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken)
    {
        var tokens = Tokenize(text);
        if (tokens.Count == 0)
        {
            return QueryResult.Empty(TimeSpan.Zero, "空命令");
        }

        var command = tokens[0];
        if (ReadOnly && !RedisProviderFactory.IsReadCommand(command))
        {
            throw new ProviderException(
                ProviderErrorKind.ReadOnlyViolation,
                "只读连接拒绝写命令：" + command + "（Redis 无 ACL 时由客户端拦截）");
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // 参数必须是 object[]：传 RedisValue[] 会被当成单个参数，驱动的命令处理器会直接失败
            var arguments = tokens.Skip(1).Select(static token => (object)token).ToArray();
            var result = await _database.ExecuteAsync(command, arguments).WaitAsync(cancellationToken);
            stopwatch.Stop();

            var columns = new[] { new ColumnInfo("result", "redis", true, 0) };
            var value = result.IsNull ? null : result.ToString();
            var rows = new[] { new object?[] { value } };
            return new QueryResult(columns, rows, 1, stopwatch.Elapsed, null);
        }
        catch (RedisServerException ex)
        {
            throw new ProviderException(ProviderErrorKind.Syntax, ex.Message, ex);
        }
        catch (RedisCommandException ex)
        {
            throw new ProviderException(ProviderErrorKind.Syntax, ex.Message, ex);
        }
        catch (RedisConnectionException ex)
        {
            throw new ProviderException(ProviderErrorKind.Unreachable, ex.Message, ex);
        }
    }

    public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ContainerInfo> result = new[]
        {
            new ContainerInfo("db" + _database.Database, "db" + _database.Database)
        };
        return Task.FromResult(result);
    }

    public async Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken)
    {
        var result = new List<DbObject>();
        var endpoints = _multiplexer.GetEndPoints();
        if (endpoints.Length == 0)
        {
            return result;
        }

        var server = _multiplexer.GetServer(endpoints[0]);
        await foreach (var key in server.KeysAsync(pattern: default, pageSize: 250).WithCancellation(cancellationToken))
        {
            result.Add(new DbObject(container, key.ToString(), "key"));
            if (result.Count >= 200)
            {
                break;
            }
        }

        return result;
    }

    public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

    public async ValueTask DisposeAsync()
    {
        await _multiplexer.CloseAsync();
        _multiplexer.Dispose();
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        var quote = '\0';

        foreach (var ch in text)
        {
            if (quote != '\0')
            {
                if (ch == quote)
                {
                    quote = '\0';
                }
                else
                {
                    current.Append(ch);
                }

                continue;
            }

            if (ch is '"' or '\'')
            {
                quote = ch;
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }
}
