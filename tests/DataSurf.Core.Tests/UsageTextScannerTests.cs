using DataSurf.Core.Schema.Usage;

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

    [Fact]
    public void FlagsCommentLineAndTrailingCommentHit()
    {
        var lineComment = UsageTextScanner.Scan("-- demo_customer", "demo_customer");
        Assert.True(lineComment[0].IsComment);

        var trailing = UsageTextScanner.Scan("select 1 -- demo_customer", "demo_customer");
        Assert.True(trailing[0].IsComment);
    }

    [Fact]
    public void ClassifiesReadWriteAndImport()
    {
        var read = UsageTextScanner.Scan("from demo_customer c", "demo_customer");
        Assert.Equal(UsageAccess.Read, read[0].Access);

        var write = UsageTextScanner.Scan("update demo_customer set x = 1", "demo_customer");
        Assert.Equal(UsageAccess.Write, write[0].Access);

        var import = UsageTextScanner.Scan("USING demo_customer", "demo_customer");
        Assert.True(import[0].IsImport);
    }
}
