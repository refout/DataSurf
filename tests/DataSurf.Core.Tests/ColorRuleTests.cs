using DataSurf.Core.Schema.Model;

namespace DataSurf.Core.Tests;

/// <summary>配色规则的类型过滤与名称通配匹配。</summary>
public sealed class ColorRuleTests
{
    [Theory]
    [InlineData("table", "table", true)]
    [InlineData("view", "table", false)]
    [InlineData("*", "table", true)]
    [InlineData("", "table", true)]
    public void KindFilterMatchesCaseInsensitive(string kind, string targetKind, bool expected)
    {
        var rule = new ColorRule(kind, "*", "#3574F0");
        Assert.Equal(expected, rule.Matches(targetKind, "demo_customer"));
    }

    [Theory]
    [InlineData("demo_*", "demo_customer", true)]
    [InlineData("demo_*", "order_items", false)]
    [InlineData("*_customer", "demo_customer", true)]
    [InlineData("DEMO_*", "Demo_Account", true)]
    [InlineData("pay*ent", "payment", true)]
    public void PatternWildcardMatches(string pattern, string name, bool expected)
    {
        var rule = new ColorRule("table", pattern, "#3574F0");
        Assert.Equal(expected, rule.Matches("table", name));
    }
}
