using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>
/// ORDER BY 条录入表达式解析：列名 / asc|desc / 逗号多列 / 大小写不敏感；失败分支带确定错误键且不落列序。
/// </summary>
public class OrderByExpressionTests
{
    private static readonly IReadOnlyList<string> Columns = new[] { "id", "Name", "amount" };

    [Fact]
    public void BareColumnParsesAscending()
    {
        var result = OrderByExpression.Parse("amount", Columns);

        Assert.True(result.Ok);
        Assert.Single(result.Orders);
        Assert.Equal(("amount", false), result.Orders[0]);
    }

    [Theory]
    [InlineData("amount asc", "amount", false)]
    [InlineData("amount desc", "amount", true)]
    [InlineData("Amount DESC", "amount", true)]
    [InlineData("NAME Asc", "Name", false)]
    public void DirectionParsesCaseInsensitively(string expression, string column, bool descending)
    {
        var result = OrderByExpression.Parse(expression, Columns);

        Assert.True(result.Ok);
        Assert.Equal(column, result.Orders[0].Column);
        Assert.Equal(descending, result.Orders[0].Descending);
    }

    [Fact]
    public void CommaSeparatedMultipleColumnsKeepInputOrder()
    {
        var result = OrderByExpression.Parse("amount desc, id, Name", Columns);

        Assert.True(result.Ok);
        Assert.Equal(3, result.Orders.Count);
        Assert.Equal("amount", result.Orders[0].Column);
        Assert.True(result.Orders[0].Descending);
        Assert.Equal("id", result.Orders[1].Column);
        Assert.False(result.Orders[1].Descending);
        Assert.Equal("Name", result.Orders[2].Column);
    }

    [Fact]
    public void UnknownColumnFailsWithColumnArg()
    {
        var result = OrderByExpression.Parse("missing", Columns);

        Assert.False(result.Ok);
        Assert.Equal(OrderByExpression.ErrorUnknownColumn, result.ErrorKey);
        Assert.Equal("missing", result.ErrorArg);
        Assert.Empty(result.Orders);
    }

    [Theory]
    [InlineData("amount side")]
    [InlineData("amount desc extra")]
    public void MalformedTokenFailsWithTokenArg(string expression)
    {
        var result = OrderByExpression.Parse(expression, Columns);

        Assert.False(result.Ok);
        Assert.Equal(OrderByExpression.ErrorMalformed, result.ErrorKey);
        Assert.Equal(expression, result.ErrorArg);
        Assert.Empty(result.Orders);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptyExpressionFailsWithEmptyKey(string? expression)
    {
        var result = OrderByExpression.Parse(expression, Columns);

        Assert.False(result.Ok);
        Assert.Equal(OrderByExpression.ErrorEmpty, result.ErrorKey);
        Assert.Empty(result.Orders);
    }
}
