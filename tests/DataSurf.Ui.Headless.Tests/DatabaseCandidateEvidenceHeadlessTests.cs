using DataSurf.Abstractions;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Providers.MySql;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.Sql.Common;
using DataSurf.Providers.SqlServer;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P1-5 真机证据：三方言连上探针库后，<see cref="ShellWindow.DatabaseListSql"/> 给出的候选库名，
/// 与服务器独立目录查询取到的真实库清单集合相等；SQLite / Redis 无跨库概念，回落空串只显示当前库。
/// 无网络或未注入连接串时用例直接跳过，不在 CI 硬失败。
/// </summary>
public sealed class DatabaseCandidateEvidenceHeadlessTests
{
    private const string ProbeDatabase = "datasurf_probe";

    private const string PostgresConnectionString =
        "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe";

    private static readonly string[] MySqlSystemDatabases =
        { "mysql", "information_schema", "performance_schema", "sys" };

    private static async Task<IDbSession> OpenAsync(string providerId, string connectionString, CancellationToken token)
    {
        RelationalProviderFactory factory = providerId switch
        {
            "postgres" => new PostgresProviderFactory(),
            "mysql" => new MySqlProviderFactory(),
            "sqlserver" => new SqlServerProviderFactory(),
            _ => throw new ArgumentOutOfRangeException(nameof(providerId))
        };
        return await factory.OpenAsync(new ConnectionProfile(providerId, "probe", connectionString), token);
    }

    /// <summary>PostgreSQL 候选库名与 pg_database 真实清单集合相等，且含探针库。</summary>
    [Fact]
    public async Task PostgresCandidatesMatchRealCatalog()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var token = CancellationToken.None;
        await using var session = await OpenAsync("postgres", PostgresConnectionString, token);

        var candidateSql = ShellWindow.DatabaseListSql("postgres");
        var candidates = await ReadNamesAsync(session, candidateSql, token);

        var realSql = "select datname from pg_database where datistemplate = false";
        var real = await ReadNamesAsync(session, realSql, token);

        AssertEqualSets(candidates, real);
        Assert.Contains(real, n => n.Equals(ProbeDatabase, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>MySQL 候选库名与 SHOW DATABASES 过滤系统库后的真实清单集合相等，且含探针库。</summary>
    [Fact]
    public async Task MySqlCandidatesMatchRealCatalog()
    {
        var connectionString = Environment.GetEnvironmentVariable("DS_MYSQL_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var token = CancellationToken.None;
        await using var session = await OpenAsync("mysql", connectionString, token);

        var candidateSql = ShellWindow.DatabaseListSql("mysql");
        var candidates = await ReadNamesAsync(session, candidateSql, token);

        var realRaw = await ReadNamesAsync(session, "SHOW DATABASES", token);
        var real = realRaw
            .Where(n => !MySqlSystemDatabases.Contains(n, StringComparer.OrdinalIgnoreCase))
            .ToArray();

        AssertEqualSets(candidates, real);
        Assert.Contains(real, n => n.Equals(ProbeDatabase, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>SQL Server 候选库名与 sys.databases 过滤系统库后的真实清单集合相等，且含探针库。</summary>
    [Fact]
    public async Task SqlServerCandidatesMatchRealCatalog()
    {
        var connectionString = Environment.GetEnvironmentVariable("DS_MSSQL_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var token = CancellationToken.None;
        await using var session = await OpenAsync("sqlserver", connectionString, token);

        var candidateSql = ShellWindow.DatabaseListSql("sqlserver");
        var candidates = await ReadNamesAsync(session, candidateSql, token);

        var realSql = "select name from sys.databases where database_id > 4";
        var real = await ReadNamesAsync(session, realSql, token);

        AssertEqualSets(candidates, real);
        Assert.Contains(real, n => n.Equals(ProbeDatabase, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>SQLite 单文件、Redis 无库概念：候选 SQL 为空串，界面只显示当前库。</summary>
    [Theory]
    [InlineData("sqlite")]
    [InlineData("redis")]
    public void SingleDatabaseDialectsReturnEmptySql(string providerId)
    {
        Assert.Equal(string.Empty, ShellWindow.DatabaseListSql(providerId));
    }

    private static async Task<string[]> ReadNamesAsync(IDbSession session, string sql, CancellationToken token)
    {
        var result = await session.ExecuteAsync(sql, token);
        return result.Rows
            .Select(row => row.Length == 0 ? null : Convert.ToString(row[0]))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void AssertEqualSets(string[] actual, string[] expected)
    {
        var actualSet = new HashSet<string>(actual, StringComparer.OrdinalIgnoreCase);
        var expectedSet = new HashSet<string>(expected, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(expectedSet.Count, actualSet.Count);
        Assert.True(actualSet.IsSubsetOf(expectedSet), "候选集合超出真实清单。");
        Assert.True(expectedSet.IsSubsetOf(actualSet), "真实清单存在未被候选覆盖的库。");
    }
}
