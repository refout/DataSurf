using System.Net.Sockets;
using DataSurf.Abstractions;

namespace DataSurf.ContractTests;

/// <summary>
/// 远端探针连接口径。主机 / 端口 / 整条连接串均可由环境变量覆盖；缺省值指向 2026-12-15 重启后的新容器。
/// 旧端口 54321 / 33306 已作废，不再作为缺省。
/// </summary>
public static class RemoteProbeTargets
{
    /// <summary>探针主机，缺省 10.0.0.10，可用 <c>DS_PROBE_HOST</c> 覆盖。</summary>
    public static string Host =>
        Environment.GetEnvironmentVariable("DS_PROBE_HOST")?.Trim() is { Length: > 0 } host
            ? host
            : "10.0.0.10";

    /// <summary>按方言解析远端探针目标。整条连接串可用 <c>DS_PG_CONN</c> / <c>DS_MYSQL_CONN</c> / <c>DS_MSSQL_CONN</c> 覆盖。</summary>
    public static IReadOnlyList<RemoteProbeTarget> Resolve()
    {
        var pg = Environment.GetEnvironmentVariable("DS_PG_CONN")?.Trim();
        var mysql = Environment.GetEnvironmentVariable("DS_MYSQL_CONN")?.Trim();
        var mssql = Environment.GetEnvironmentVariable("DS_MSSQL_CONN")?.Trim();

        var pgPort = Port("DS_PG_PORT", "54322");
        var mysqlPort = Port("DS_MYSQL_PORT", "33307");
        var mssqlPort = Port("DS_MSSQL_PORT", "31433");

        return new[]
        {
            new RemoteProbeTarget(
                "postgres",
                "PostgreSQL",
                pgPort,
                pg ?? $"Host={Host};Port={pgPort};Username=postgres;Password=88888888;Database=postgres",
                "select version()"),
            new RemoteProbeTarget(
                "mysql",
                "MySQL",
                mysqlPort,
                mysql ?? $"Server={Host};Port={mysqlPort};User ID=root;Password=88888888;Database=datasurf_probe;SslMode=None;AllowPublicKeyRetrieval=true",
                "select version()"),
            new RemoteProbeTarget(
                "sqlserver",
                "SQL Server",
                mssqlPort,
                mssql ?? $"Server={Host},{mssqlPort};User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;Encrypt=Optional;TrustServerCertificate=True",
                "select @@VERSION"),
        };
    }

    private static string Port(string env, string fallback) =>
        Environment.GetEnvironmentVariable(env)?.Trim() is { Length: > 0 } value
            ? value
            : fallback;

    /// <summary>TCP 预检：能否在短超时内建立到探针主机:端口的连接。</summary>
    public static bool IsReachable(string host, string port)
    {
        if (!int.TryParse(port, out var numericPort))
        {
            return false;
        }

        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync(host, numericPort).Wait(TimeSpan.FromSeconds(4));
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>按 provider id 打开会话；调用方负责释放。</summary>
    public static async Task<IDbSession> OpenAsync(RemoteProbeTarget target)
    {
        var factory = target.ProviderId switch
        {
            "postgres" => (IProviderFactory)new Providers.Postgres.PostgresProviderFactory(),
            "mysql" => new Providers.MySql.MySqlProviderFactory(),
            "sqlserver" => new Providers.SqlServer.SqlServerProviderFactory(),
            _ => throw new ArgumentOutOfRangeException(nameof(target), target.ProviderId, "未知 provider"),
        };

        var profile = new ConnectionProfile(target.ProviderId, "remote-probe", target.ConnectionString);
        return await factory.OpenAsync(profile, CancellationToken.None);
    }
}

/// <summary>一个远端方言的探针目标。</summary>
public sealed record RemoteProbeTarget(
    string ProviderId,
    string Label,
    string Port,
    string ConnectionString,
    string VersionSql)
{
    /// <summary>样本表 DDL（方言内可移植类型）。</summary>
    public const string SampleDdl = """
        create table ds_null_probe(a int, b varchar(64), c int)
        """;

    /// <summary>样本数据，与 #45 本机 SQLite 用例保持一致。</summary>
    public const string SampleInsert = """
        insert into ds_null_probe(a,b,c) values
        (3,'apple',10),(null,'banana',20),(1,null,30),(2,'cherry',null),(null,null,50)
        """;
}
