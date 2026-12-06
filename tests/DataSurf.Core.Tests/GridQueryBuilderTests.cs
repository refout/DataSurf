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
}
