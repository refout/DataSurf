using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 库名候选查询按方言取 SQL：PG / MySQL / SQL Server 各查各的系统表；
/// SQLite 单文件、Redis 无库概念，返回空串走「只显示当前库」。
/// </summary>
public sealed class DatabaseListSqlTests
{
    [Theory]
    [InlineData("postgres", "pg_database")]
    [InlineData("postgresql", "pg_database")]
    [InlineData("mysql", "information_schema.schemata")]
    [InlineData("mariadb", "information_schema.schemata")]
    [InlineData("sqlserver", "sys.databases")]
    [InlineData("mssql", "sys.databases")]
    public void KnownDialectsQueryTheirOwnCatalog(string providerId, string expectedTable)
    {
        var sql = ShellWindow.DatabaseListSql(providerId);

        Assert.False(string.IsNullOrWhiteSpace(sql));
        Assert.Contains(expectedTable, sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("order by", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("sqlite")]
    [InlineData("redis")]
    public void SingleDatabaseDialectsStayEmpty(string providerId)
    {
        Assert.Equal(string.Empty, ShellWindow.DatabaseListSql(providerId));
    }

    [Fact]
    public void MySqlAndSqlServerExcludeSystemDatabases()
    {
        var mysql = ShellWindow.DatabaseListSql("mysql");
        Assert.Contains("'mysql'", mysql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("'information_schema'", mysql, StringComparison.OrdinalIgnoreCase);

        var sqlServer = ShellWindow.DatabaseListSql("sqlserver");
        Assert.Contains("database_id > 4", sqlServer, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProviderIdIsCaseInsensitive()
    {
        Assert.Equal(
            ShellWindow.DatabaseListSql("mysql"),
            ShellWindow.DatabaseListSql("MySQL"));
    }
}
