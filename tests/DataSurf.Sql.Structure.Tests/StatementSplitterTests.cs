namespace DataSurf.Sql.Structure.Tests;

public sealed class StatementSplitterTests
{
    [Fact]
    public void SplitsPlainStatements()
    {
        var ranges = StatementSplitter.Split("select 1; select 2;");

        Assert.Equal(2, ranges.Count);
        Assert.Equal("select 1", ranges[0].Slice("select 1; select 2;"));
        Assert.Equal("select 2", ranges[1].Slice("select 1; select 2;"));
    }

    [Fact]
    public void SemicolonInsideStringIsNotSeparator()
    {
        const string text = "insert into t values ('a;b'); select 1;";
        var ranges = StatementSplitter.Split(text);

        Assert.Equal(2, ranges.Count);
        Assert.Equal("insert into t values ('a;b')", ranges[0].Slice(text));
    }

    [Fact]
    public void DollarQuotedBlockIsSingleStatement()
    {
        const string text = "do $$ begin perform 1; end $$; select 1;";
        var ranges = StatementSplitter.Split(text);

        Assert.Equal(2, ranges.Count);
        Assert.StartsWith("do $$", ranges[0].Slice(text), StringComparison.Ordinal);
    }

    [Fact]
    public void CommentsAndTrailingWhitespaceAreExcluded()
    {
        const string text = "select 1 -- trailing; comment\n;   \nselect 2";
        var ranges = StatementSplitter.Split(text);

        Assert.Equal(2, ranges.Count);
        Assert.Equal("select 1 -- trailing; comment", ranges[0].Slice(text));
        Assert.Equal("select 2", ranges[1].Slice(text));
    }

    [Fact]
    public void UnclosedQuoteDoesNotThrow()
    {
        const string text = "select 'abc";
        var ranges = StatementSplitter.Split(text);

        Assert.Single(ranges);
    }

    [Fact]
    public void GoLineSeparatesBatches()
    {
        const string text = "select 1\ngo\nselect 2\nGO";
        var ranges = StatementSplitter.Split(text);

        Assert.Equal(2, ranges.Count);
        Assert.Equal("select 1", ranges[0].Slice(text));
        Assert.Equal("select 2", ranges[1].Slice(text));
    }

    [Fact]
    public void SemicolonInsideBlockCommentIsNotSeparator()
    {
        const string text = "select 1 /* ; */; select 2;";
        var ranges = StatementSplitter.Split(text);

        Assert.Equal(2, ranges.Count);
        Assert.Equal("select 1 /* ; */", ranges[0].Slice(text));
    }

    [Fact]
    public void SemicolonInsideLineCommentIsNotSeparator()
    {
        const string text = "select 1 -- ;\n; select 2;";
        var ranges = StatementSplitter.Split(text);

        Assert.Equal(2, ranges.Count);
    }
}
