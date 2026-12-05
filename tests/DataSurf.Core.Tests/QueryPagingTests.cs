using DataSurf.Abstractions;
using DataSurf.Core.Results;

namespace DataSurf.Core.Tests;

public sealed class QueryPagingTests
{
    private static readonly ISqlDialect Ansi = new AnsiSqlDialect();
    private static readonly ISqlDialect SqlServer = new SqlServerDialect();
    private static readonly ISqlDialect MySql = new MySqlDialect();

    [Fact]
    public void PlainSelectIsWrappedInDerivedTableAndPaged()
    {
        var decision = QueryPaging.TryBuild("select id, name from t order by id", Ansi, 2, 0);

        Assert.True(decision.CanPage);
        Assert.NotNull(decision.Plan);
        Assert.True(decision.Plan!.WrappedDerivedTable);
        Assert.Contains("select * from (select id, name from t order by id) ds_page", decision.Plan.PageSql, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("limit 2", decision.Plan.PageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("offset 0", decision.Plan.PageSql, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("select id, name from t order by id", decision.Plan.OriginalSql);
    }

    [Fact]
    public void WithCteIsAcceptedAndWrapped()
    {
        var sql = "with x as (select id from t) select * from x";
        var decision = QueryPaging.TryBuild(sql, Ansi, 100, 0);

        Assert.True(decision.CanPage);
        Assert.Contains("select * from (with x as", decision.Plan!.PageSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SecondPageOffsetFollowsLoadedRowCount()
    {
        var decision = QueryPaging.TryBuild("select * from t", MySql, 2, 2);

        Assert.True(decision.CanPage);
        Assert.EndsWith("limit 2 offset 2", decision.Plan!.PageSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TrailingSemicolonIsStrippedFromBodyButKeptInOriginal()
    {
        var decision = QueryPaging.TryBuild("select * from t;", Ansi, 5, 0);

        Assert.True(decision.CanPage);
        Assert.DoesNotContain(") ds_page;", decision.Plan!.PageSql, StringComparison.Ordinal);
        Assert.Equal("select * from t;", decision.Plan.OriginalSql);
    }

    [Theory]
    [InlineData("insert into t values (1)")]
    [InlineData("update t set a = 1")]
    [InlineData("delete from t")]
    [InlineData("drop table t")]
    [InlineData("create table t (id int)")]
    [InlineData("explain select * from t")]
    [InlineData("pragma table_info(t)")]
    [InlineData("set search_path to public")]
    public void NonSelectStatementsAreRejected(string sql)
    {
        var decision = QueryPaging.TryBuild(sql, Ansi, 10, 0);

        Assert.False(decision.CanPage);
        Assert.False(string.IsNullOrWhiteSpace(decision.Reason));
        Assert.Null(decision.Plan);
    }

    [Fact]
    public void MultipleStatementsAreRejected()
    {
        var decision = QueryPaging.TryBuild("select * from a; select * from b", Ansi, 10, 0);

        Assert.False(decision.CanPage);
        Assert.Contains("多条语句", decision.Reason);
    }

    [Fact]
    public void EmptyStatementIsRejected()
    {
        Assert.False(QueryPaging.TryBuild("   ", Ansi, 10, 0).CanPage);
        Assert.False(QueryPaging.TryBuild(null, Ansi, 10, 0).CanPage);
    }

    [Fact]
    public void SqlServerWithOrderByAppendsFetchDirectlyWithoutDerivedTable()
    {
        var decision = QueryPaging.TryBuild("select id, name from t order by id", SqlServer, 2, 0);

        Assert.True(decision.CanPage);
        Assert.False(decision.Plan!.WrappedDerivedTable);
        Assert.DoesNotContain("ds_page", decision.Plan.PageSql, StringComparison.Ordinal);
        Assert.EndsWith("offset 0 rows fetch next 2 rows only", decision.Plan.PageSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SqlServerWithoutTopLevelOrderByIsRejected()
    {
        var decision = QueryPaging.TryBuild("select id, name from t", SqlServer, 2, 0);

        Assert.False(decision.CanPage);
        Assert.Contains("ORDER BY", decision.Reason);
    }

    [Fact]
    public void OrderByInsideSubqueryDoesNotCountAsTopLevelForSqlServer()
    {
        var sql = "select * from (select top 10 id from t order by id) x";
        var decision = QueryPaging.TryBuild(sql, SqlServer, 2, 0);

        Assert.False(decision.CanPage);
        Assert.Contains("ORDER BY", decision.Reason);
    }

    [Fact]
    public void TrailingLineCommentIsStrippedFromWrappedBody()
    {
        var decision = QueryPaging.TryBuild("select 1 -- note", Ansi, 5, 0);

        Assert.True(decision.CanPage);
        Assert.DoesNotContain("--", decision.Plan!.PageSql, StringComparison.Ordinal);
        Assert.Contains("select * from (select 1) ds_page", decision.Plan.PageSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TrailingBlockCommentIsStrippedFromWrappedBody()
    {
        var decision = QueryPaging.TryBuild("select 1 /* note */", Ansi, 5, 0);

        Assert.True(decision.CanPage);
        Assert.DoesNotContain("/*", decision.Plan!.PageSql, StringComparison.Ordinal);
        Assert.Contains("select * from (select 1) ds_page", decision.Plan.PageSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnterminatedTrailingBlockCommentIsRejected()
    {
        var decision = QueryPaging.TryBuild("select 1 /* note", Ansi, 5, 0);

        Assert.False(decision.CanPage);
        Assert.Contains("注释", decision.Reason);
        Assert.Null(decision.Plan);
    }

    [Fact]
    public void CteFollowedByInsertIsRejected()
    {
        var decision = QueryPaging.TryBuild("with x as (select 1) insert into t select * from x", Ansi, 10, 0);

        Assert.False(decision.CanPage);
        Assert.Contains("主语句", decision.Reason);
        Assert.Null(decision.Plan);
    }

    [Theory]
    [InlineData("select * from t for update")]
    [InlineData("select * from t for share")]
    public void LockingClausesAreRejected(string sql)
    {
        var decision = QueryPaging.TryBuild(sql, Ansi, 10, 0);

        Assert.False(decision.CanPage);
        Assert.Contains("FOR UPDATE", decision.Reason);
        Assert.Null(decision.Plan);
    }
}
