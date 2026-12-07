using DataSurf.Core.Sql;

namespace DataSurf.Core.Tests;

public class GridQueryBuilderTests
{
    [Fact]
    public void BuildWhereEqualQuotesIdentifierAndLiteralForPostgres()
    {
        var where = GridQueryBuilder.BuildWhere("id", GridQueryBuilder.FilterOperator.Equal, 7, SqlDialect.Postgres);

        Assert.Equal("\"id\" = 7", where);
    }

    [Fact]
    public void BuildWhereStringEscapesQuote()
    {
        var where = GridQueryBuilder.BuildWhere("name", GridQueryBuilder.FilterOperator.NotEqual, "a'b", SqlDialect.MySql);

        Assert.Equal("`name` <> 'a''b'", where);
    }

    [Fact]
    public void BuildLikePatternWrapsPercent()
    {
        Assert.Equal("%abc%", GridQueryBuilder.LikePattern("abc"));
        Assert.Equal("%abc%", GridQueryBuilder.LikePattern("%abc%"));
    }

    [Fact]
    public void BuildOrderByPreservesColumnOrderAndDirection()
    {
        var orders = new[]
        {
            ("b", false),
            ("a", true),
        };

        var orderBy = GridQueryBuilder.BuildOrderBy(orders, SqlDialect.SqlServer);

        Assert.Equal("[b] asc, [a] desc", orderBy);
    }

    [Fact]
    public void BuildOrderBySkipsEmptyColumnNames()
    {
        var orders = new[] { ("", false), ("id", true) };

        var orderBy = GridQueryBuilder.BuildOrderBy(orders, SqlDialect.Postgres);

        Assert.Equal("\"id\" desc", orderBy);
    }

    [Fact]
    public void BuildOrderByNullsPostgresPutsNullsLastAscFirstDesc()
    {
        var asc = GridQueryBuilder.BuildOrderByNulls(new[] { ("name", false) }, SqlDialect.Postgres);
        var desc = GridQueryBuilder.BuildOrderByNulls(new[] { ("name", true) }, SqlDialect.Postgres);

        Assert.Equal("\"name\" asc nulls last", asc);
        Assert.Equal("\"name\" desc nulls first", desc);
    }

    [Fact]
    public void BuildOrderByNullsMySqlAndSqliteUseIsNullExpression()
    {
        var asc = GridQueryBuilder.BuildOrderByNulls(new[] { ("label", false) }, SqlDialect.MySql);
        var desc = GridQueryBuilder.BuildOrderByNulls(new[] { ("label", true) }, SqlDialect.Sqlite);

        Assert.Equal("(`label` is null) asc, `label` asc", asc);
        Assert.Equal("(\"label\" is null) desc, \"label\" desc", desc);
    }

    [Fact]
    public void BuildOrderByNullsSqlServerUsesCaseExpression()
    {
        var asc = GridQueryBuilder.BuildOrderByNulls(new[] { ("note", false) }, SqlDialect.SqlServer);
        var desc = GridQueryBuilder.BuildOrderByNulls(new[] { ("note", true) }, SqlDialect.SqlServer);

        Assert.Equal("(case when [note] is null then 1 else 0 end) asc, [note] asc", asc);
        Assert.Equal("(case when [note] is null then 0 else 1 end) asc, [note] desc", desc);
    }

    [Fact]
    public void NextOrderCyclesAscDescNoneAndAppendsShift()
    {
        var empty = Array.Empty<(string Column, bool Descending)>();

        var first = GridQueryBuilder.NextOrder(empty, "a", append: false);
        Assert.Equal(("a", false), Assert.Single(first));

        var second = GridQueryBuilder.NextOrder(first, "a", append: false);
        Assert.Equal(("a", true), Assert.Single(second));

        var third = GridQueryBuilder.NextOrder(second, "a", append: false);
        Assert.Empty(third);

        var appended = GridQueryBuilder.NextOrder(second, "b", append: true);
        Assert.Equal(new[] { ("a", true), ("b", false) }, appended);

        var toggleAppended = GridQueryBuilder.NextOrder(appended, "b", append: true);
        Assert.Equal(new[] { ("a", true), ("b", true) }, toggleAppended);

        var removeAppended = GridQueryBuilder.NextOrder(toggleAppended, "b", append: true);
        Assert.Equal(new[] { ("a", true) }, removeAppended);
    }

    [Fact]
    public void BuildDefaultKeyOrderAppliesDirectionToNumericKeyOnly()
    {
        var keys = new[] { ("id", true), ("code", false) };

        var descending = GridQueryBuilder.BuildDefaultKeyOrder(keys, descending: true, SqlDialect.Postgres, out var eligibleDesc);
        var ascending = GridQueryBuilder.BuildDefaultKeyOrder(keys, descending: false, SqlDialect.Postgres, out var eligibleAsc);

        Assert.True(eligibleDesc);
        Assert.True(eligibleAsc);
        Assert.Equal("\"id\" desc, \"code\" asc", descending);
        Assert.Equal("\"id\" asc, \"code\" asc", ascending);
    }

    [Fact]
    public void BuildDefaultKeyOrderReportsNoNumericEligibleForTextKey()
    {
        var keys = new[] { ("name", false) };

        var order = GridQueryBuilder.BuildDefaultKeyOrder(keys, descending: true, SqlDialect.MySql, out var eligible);

        Assert.False(eligible);
        Assert.Equal("`name` asc", order);
    }

    [Fact]
    public void BuildDefaultKeyOrderEmptyWithoutPrimaryKey()
    {
        var order = GridQueryBuilder.BuildDefaultKeyOrder(
            Array.Empty<(string Column, bool Numeric)>(), descending: false, SqlDialect.Postgres, out var eligible);

        Assert.False(eligible);
        Assert.Equal(string.Empty, order);
    }
}
