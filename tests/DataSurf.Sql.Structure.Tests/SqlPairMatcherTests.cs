namespace DataSurf.Sql.Structure.Tests;

public sealed class SqlPairMatcherTests
{
    [Fact]
    public void ParenPairIsMatched()
    {
        var pairs = SqlPairMatcher.Scan("select (1 + 2)");

        var pair = Assert.Single(pairs, static p => p.Kind == SqlPairKind.Paren);
        Assert.True(pair.Closed);
        Assert.Equal(7, pair.Open);
        Assert.Equal(13, pair.Close);
    }

    [Fact]
    public void BracketPairIsMatched()
    {
        var pairs = SqlPairMatcher.Scan("select [order] from t");

        var pair = Assert.Single(pairs, static p => p.Kind == SqlPairKind.Bracket);
        Assert.True(pair.Closed);
    }

    [Fact]
    public void SingleQuoteClosedIsNotUnclosed()
    {
        var pairs = SqlPairMatcher.Scan("where name = 'active'");

        var pair = Assert.Single(pairs, static p => p.Kind == SqlPairKind.SingleQuote);
        Assert.True(pair.Closed);
        Assert.Empty(SqlPairMatcher.Unclosed("where name = 'active'"));
    }

    [Fact]
    public void UnclosedSingleQuoteIsReported()
    {
        var unclosed = SqlPairMatcher.Unclosed("where name = 'active");

        var pair = Assert.Single(unclosed);
        Assert.Equal(SqlPairKind.SingleQuote, pair.Kind);
        Assert.False(pair.Closed);
        Assert.Equal(-1, pair.Close);
    }

    [Fact]
    public void DoubleQuoteIdentifierIsPaired()
    {
        var closed = SqlPairMatcher.Scan("select \"order\" from t");
        var pair = Assert.Single(closed, static p => p.Kind == SqlPairKind.DoubleQuote);
        Assert.True(pair.Closed);
    }

    [Fact]
    public void DollarQuoteIsPaired()
    {
        var pairs = SqlPairMatcher.Scan("as $$ select 1 $$");

        var pair = Assert.Single(pairs, static p => p.Kind == SqlPairKind.DollarQuote);
        Assert.True(pair.Closed);
    }

    [Fact]
    public void UnmatchedCloserIsRecorded()
    {
        var pairs = SqlPairMatcher.Scan("select 1)");

        var pair = Assert.Single(pairs);
        Assert.Equal(-1, pair.Open);
        Assert.True(pair.Close >= 0);
        Assert.False(pair.Closed);
    }

    [Fact]
    public void AtReturnsPairAroundCaret()
    {
        var text = "select (1 + 2)";
        var pair = SqlPairMatcher.At(text, text.IndexOf('('));

        Assert.NotNull(pair);
        Assert.True(pair!.Closed);
    }

    [Fact]
    public void QuoteInsideStringDoesNotPair()
    {
        // 字符串里的单引号已翻倍转义，词法层剥掉后不应产生多余配对。
        var pairs = SqlPairMatcher.Scan("where name = 'o''brien'");
        Assert.All(pairs, static p => Assert.True(p.Closed));
    }
}
