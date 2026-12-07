using DataSurf.Abstractions;
using DataSurf.Core.Schema.Diff;

namespace DataSurf.Core.Tests;

public sealed class SchemaActionsTests
{
    private static readonly ISqlDialect Ansi = SqlDialects.For("postgres");
    private static readonly ISqlDialect MySql = SqlDialects.For("mysql");

    [Fact]
    public void QuoteQualifiedUsesDialectWrappedNames()
    {
        Assert.Equal("\"public\".\"orders\"", SchemaActions.QuoteQualified(Ansi, "public", "orders"));
        Assert.Equal("`public`.`orders`", SchemaActions.QuoteQualified(MySql, "public", "orders"));
        Assert.Equal("\"orders\"", SchemaActions.QuoteQualified(Ansi, string.Empty, "orders"));
    }

    [Theory]
    [InlineData("\"orders\"", "orders")]
    [InlineData("`orders`", "orders")]
    [InlineData("[orders]", "orders")]
    [InlineData("orders", "orders")]
    [InlineData("\"order\"\"s\"", "order\"s")]
    public void UnquoteStripsMatchingSurroundingQuotes(string input, string expected)
    {
        Assert.Equal(expected, SchemaActions.Unquote(input));
    }

    [Fact]
    public void RoutineCallSelectsFunctionAndCallsProcedure()
    {
        Assert.Equal("select \"public\".\"fn\"();", SchemaActions.RoutineCall(Ansi, "public", "fn", "function"));
        Assert.Equal("call \"public\".\"proc\"();", SchemaActions.RoutineCall(Ansi, "public", "proc", "procedure"));
    }

    [Fact]
    public void QuoteThenUnquoteRoundTripsPlainIdentifier()
    {
        var quoted = SchemaActions.QuoteQualified(Ansi, "public", "orders");
        Assert.Equal("public.orders", SchemaActions.Unquote(quoted));
    }

    [Fact]
    public void CopyTableAsStructuralOnlyAddsWhereOneZero()
    {
        var sql = SchemaActions.CopyTableAs(Ansi, "public", "orders", "orders_copy", withData: false);
        Assert.Equal("create table \"public\".\"orders_copy\" as select * from \"public\".\"orders\" where 1=0;", sql);
    }

    [Fact]
    public void CopyTableAsWithDataOmitsFilter()
    {
        var sql = SchemaActions.CopyTableAs(MySql, "public", "orders", "orders_copy", withData: true);
        Assert.Equal("create table `public`.`orders_copy` as select * from `public`.`orders`;", sql);
    }

    [Fact]
    public void CountByKindGroupsCaseInsensitively()
    {
        var counts = SchemaActions.CountByKind(new[] { "table", "view", "TABLE", "function", "view" });
        Assert.Equal(2, counts["table"]);
        Assert.Equal(2, counts["view"]);
        Assert.Equal(1, counts["function"]);
    }
}
