using DataSurf.Core.Schema.Ddl;

namespace DataSurf.Core.Tests;

/// <summary>注入面板文本变换：子查询包装与比较表达式翻转。</summary>
public class ExpressionTransformsTests
{
    [Fact]
    public void ToSubqueryWrapsBareExpression()
    {
        Assert.Equal("(select a.id)", ExpressionTransforms.ToSubquery("a.id"));
    }

    [Fact]
    public void ToSubqueryKeepsAlreadyParenthesized()
    {
        Assert.Equal("(select x)", ExpressionTransforms.ToSubquery("(select x)"));
    }

    [Fact]
    public void FlipSwapsSidesAndReversesInequality()
    {
        Assert.Equal("18 < age", ExpressionTransforms.Flip("age > 18"));
        Assert.Equal("y >= x", ExpressionTransforms.Flip("x <= y"));
    }

    [Fact]
    public void FlipKeepsEqualityDirection()
    {
        Assert.Equal("b = a", ExpressionTransforms.Flip("a = b"));
    }

    [Fact]
    public void FlipReturnsOriginalWithoutComparator()
    {
        Assert.Equal("count(*)", ExpressionTransforms.Flip("count(*)"));
    }
}
