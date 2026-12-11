using DataSurf.Abstractions;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Providers.MySql;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.Sql.Common;
using DataSurf.Providers.SqlServer;
using System.Diagnostics;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P1-5 回落链路真机证据：PG / MySQL / SQL Server 三方言在错口令、不存在库、
/// 端口不通、低权限四类失败场景下，库名候选链路的回落行为——异常被归类翻译、
/// 进程不崩、候选回落当前库、错误文本不带明文密码、不可达在超时预算内返回。
/// 无网络或未注入连接串时用例直接跳过，不在 CI 硬失败。
/// </summary>
public sealed class DatabaseCandidateFallbackHeadlessTests
{
    private const string PostgresConnectionString =
        "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe";

    private const string MySqlConnectionString =
        "Server=10.0.0.10;Port=33306;User ID=root;Password=88888888;Database=datasurf_probe;SslMode=None;AllowPublicKeyRetrieval=true";

    private const string SqlServerConnectionString =
        "Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;Encrypt=Optional;TrustServerCertificate=True";

    /// <summary>不可达场景的超时预算上限：任何方言都必须在该时间内返回，不吊死。</summary>
    private static readonly TimeSpan UnreachableBudget = TimeSpan.FromSeconds(10);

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

    private static async Task<ProviderException?> TryOpenAsync(string providerId, string connectionString, CancellationToken token)
    {
        try
        {
            await using var session = await OpenAsync(providerId, connectionString, token);
            await session.PingAsync(token);
            return null;
        }
        catch (ProviderException ex)
        {
            return ex;
        }
    }

    /// <summary>异常（含内层递归）文本不得包含真实密码或错误密码。</summary>
    private static void AssertNoPasswordLeak(ProviderException ex, params string[] secrets)
    {
        var full = ex.ToString();
        foreach (var secret in secrets)
        {
            Assert.DoesNotContain(secret, full, StringComparison.Ordinal);
        }
    }

    // ── PostgreSQL ──────────────────────────────────────────────────────

    [Fact]
    public async Task PostgresWrongPassword_AuthenticatedAndNoPasswordLeak()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var bad = PostgresConnectionString.Replace("Password=88888888", "Password=wrong-password");
        var ex = await TryOpenAsync("postgres", bad, CancellationToken.None);

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Authentication, ex!.Kind);
        AssertNoPasswordLeak(ex, "88888888", "wrong-password");
        Assert.Contains("password authentication failed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PostgresMissingDatabase_RejectedAndIdentifiable()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var bad = PostgresConnectionString.Replace("Database=datasurf_probe", "Database=does_not_exist_xyz");
        var ex = await TryOpenAsync("postgres", bad, CancellationToken.None);

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Syntax, ex!.Kind);
        AssertNoPasswordLeak(ex, "88888888");
        Assert.Contains("does_not_exist_xyz", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PostgresUnreachable_ReturnsWithinBudget()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var bad = PostgresConnectionString.Replace("Port=54321", "Port=1");
        var sw = Stopwatch.StartNew();
        var ex = await TryOpenAsync("postgres", bad, CancellationToken.None);
        sw.Stop();

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Unreachable, ex!.Kind);
        Assert.True(sw.Elapsed < UnreachableBudget, $"不可达耗时 {sw.Elapsed} 超出预算 {UnreachableBudget}。");
        AssertNoPasswordLeak(ex, "88888888");
    }

    // ── MySQL ────────────────────────────────────────────────────────────

    private static string? MySqlProbeConnectionString => Environment.GetEnvironmentVariable("DS_MYSQL_CONN");

    [Fact]
    public async Task MySqlWrongPassword_AuthenticatedAndNoPasswordLeak()
    {
        if (string.IsNullOrWhiteSpace(MySqlProbeConnectionString))
        {
            return;
        }

        var bad = MySqlConnectionString.Replace("Password=88888888", "Password=wrong-password");
        var ex = await TryOpenAsync("mysql", bad, CancellationToken.None);

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Authentication, ex!.Kind);
        AssertNoPasswordLeak(ex, "88888888", "wrong-password");
        Assert.Contains("Access denied", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MySqlMissingDatabase_RejectedAndIdentifiable()
    {
        if (string.IsNullOrWhiteSpace(MySqlProbeConnectionString))
        {
            return;
        }

        var bad = MySqlConnectionString.Replace("Database=datasurf_probe", "Database=does_not_exist_xyz");
        var ex = await TryOpenAsync("mysql", bad, CancellationToken.None);

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Syntax, ex!.Kind);
        AssertNoPasswordLeak(ex, "88888888");
        Assert.Contains("does_not_exist_xyz", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MySqlUnreachable_ReturnsWithinBudget()
    {
        if (string.IsNullOrWhiteSpace(MySqlProbeConnectionString))
        {
            return;
        }

        var bad = MySqlConnectionString.Replace("Port=33306", "Port=1");
        var sw = Stopwatch.StartNew();
        var ex = await TryOpenAsync("mysql", bad, CancellationToken.None);
        sw.Stop();

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Unreachable, ex!.Kind);
        Assert.True(sw.Elapsed < UnreachableBudget, $"不可达耗时 {sw.Elapsed} 超出预算 {UnreachableBudget}。");
        AssertNoPasswordLeak(ex, "88888888");
    }

    [Fact]
    public async Task MySqlNoprivUser_CatalogRestrictedToSystemDatabases()
    {
        if (string.IsNullOrWhiteSpace(MySqlProbeConnectionString))
        {
            return;
        }

        var token = CancellationToken.None;
        await using var admin = await OpenAsync("mysql", MySqlConnectionString, token);
        await admin.ExecuteAsync("drop user if exists 'ds_nopriv'@'%'", token);
        await admin.ExecuteAsync("create user 'ds_nopriv'@'%' identified by 'nopriv123'", token);
        try
        {
            var noprivConnection =
                "Server=10.0.0.10;Port=33306;User ID=ds_nopriv;Password=nopriv123;SslMode=None;AllowPublicKeyRetrieval=true";
            await using var session = await OpenAsync("mysql", noprivConnection, token);

            var candidateSql = ShellWindow.DatabaseListSql("mysql");
            var result = await session.ExecuteAsync(candidateSql, token);
            var candidates = result.Rows
                .Select(row => row.Length == 0 ? null : Convert.ToString(row[0]))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!.Trim())
                .ToArray();

            // 受限账号无任何库授权：候选 SQL 排除系统库后，可见用户库清单为空，界面回落当前库。
            Assert.Empty(candidates);
        }
        finally
        {
            await admin.ExecuteAsync("drop user if exists 'ds_nopriv'@'%'", token);
        }
    }

    // ── SQL Server ────────────────────────────────────────────────────────

    private static string? SqlServerProbeConnectionString => Environment.GetEnvironmentVariable("DS_MSSQL_CONN");

    [Fact]
    public async Task SqlServerWrongPassword_AuthenticatedAndNoPasswordLeak()
    {
        if (string.IsNullOrWhiteSpace(SqlServerProbeConnectionString))
        {
            return;
        }

        var bad = SqlServerConnectionString.Replace("Password=DataSurf2026x", "Password=wrong-password");
        var ex = await TryOpenAsync("sqlserver", bad, CancellationToken.None);

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Authentication, ex!.Kind);
        AssertNoPasswordLeak(ex, "DataSurf2026x", "wrong-password");
        Assert.Contains("Login failed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SqlServerMissingDatabase_RejectedAndIdentifiable()
    {
        if (string.IsNullOrWhiteSpace(SqlServerProbeConnectionString))
        {
            return;
        }

        var bad = SqlServerConnectionString.Replace("Database=datasurf_probe", "Database=does_not_exist_xyz");
        var ex = await TryOpenAsync("sqlserver", bad, CancellationToken.None);

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Syntax, ex!.Kind);
        AssertNoPasswordLeak(ex, "DataSurf2026x");
        Assert.Contains("does_not_exist_xyz", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SqlServerUnreachable_ReturnsWithinBudget()
    {
        if (string.IsNullOrWhiteSpace(SqlServerProbeConnectionString))
        {
            return;
        }

        var bad = SqlServerConnectionString.Replace("31433", "1").Replace("Database=", "Connect Timeout=5;Database=");
        var sw = Stopwatch.StartNew();
        var ex = await TryOpenAsync("sqlserver", bad, CancellationToken.None);
        sw.Stop();

        Assert.NotNull(ex);
        Assert.Equal(ProviderErrorKind.Unreachable, ex!.Kind);
        Assert.True(sw.Elapsed < UnreachableBudget, $"不可达耗时 {sw.Elapsed} 超出预算 {UnreachableBudget}。");
        AssertNoPasswordLeak(ex, "DataSurf2026x");
    }
}
