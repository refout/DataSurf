using DataSurf.Core.Schema;

namespace DataSurf.Core.Tests;

public sealed class UsageTextScannerTests
{
    [Fact]
    public void CollectsLineMatchesWithContextAndSpans()
    {
        var text = "create view v_x as\nselect c.id\nfrom demo_customer c\njoin demo_order o on c.id = o.customer_id\nwhere c.id = 1";

        var matches = UsageTextScanner.Scan(text, "demo_customer");

        Assert.Single(matches);
        var match = matches[0];
        Assert.Equal(3, match.LineNumber);
        Assert.Equal("from demo_customer c", match.LineText);
        Assert.Equal("select c.id", match.ContextBefore);
        Assert.Equal("join demo_order o on c.id = o.customer_id", match.ContextAfter);
        Assert.Single(match.Highlights);
        Assert.Equal(5, match.Highlights[0].Start);
        Assert.Equal("demo_customer".Length, match.Highlights[0].Length);
    }

    [Fact]
    public void IgnoresSubstringInsideLongerIdentifier()
    {
        var matches = UsageTextScanner.Scan("select demo_customer2 from t", "demo_customer");

        Assert.Empty(matches);
    }

    [Fact]
    public void IsCaseInsensitive()
    {
        var matches = UsageTextScanner.Scan("FROM DEMO_CUSTOMER", "demo_customer");

        Assert.Single(matches);
    }

    [Fact]
    public void EmptyNeedleReturnsEmpty()
    {
        Assert.Empty(UsageTextScanner.Scan("demo_customer", string.Empty));
    }
}
