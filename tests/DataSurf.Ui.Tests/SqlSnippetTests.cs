using DataSurf.Editor;

namespace DataSurf.Ui.Tests;

public sealed class SqlSnippetTests
{
    [Fact]
    public void CatalogHasTenRequiredSnippets()
    {
        var prefixes = SqlSnippetCatalog.All.Select(static snippet => snippet.Prefix).ToArray();

        foreach (var required in new[] { "sel", "ins", "upd", "del", "cte", "join", "case", "tx", "idx", "fn" })
        {
            Assert.Contains(required, prefixes);
        }

        Assert.Equal(10, SqlSnippetCatalog.All.Count);
    }

    [Fact]
    public void MatchPrefixIsCaseInsensitive()
    {
        Assert.NotNull(SqlSnippetCatalog.MatchPrefix("SEL"));
        Assert.Null(SqlSnippetCatalog.MatchPrefix("xxx"));
    }

    [Fact]
    public void ExpandReplacesPlaceholdersAndReportsOffsets()
    {
        var snippet = SqlSnippetCatalog.MatchPrefix("sel")!;
        var expansion = SqlSnippetCatalog.Expand(snippet);

        Assert.Contains("column_list", expansion.Text);
        Assert.NotEmpty(expansion.Placeholders);
        Assert.Equal(expansion.Placeholders[0].Offset, expansion.CaretOffset);

        foreach (var placeholder in expansion.Placeholders)
        {
            var value = expansion.Text.Substring(placeholder.Offset, placeholder.Length);
            Assert.Equal(placeholder.Hint, value);
        }
    }

    [Fact]
    public void RepeatedPlaceholderKeepsAllSegments()
    {
        var snippet = SqlSnippetCatalog.MatchPrefix("cte")!;
        var expansion = SqlSnippetCatalog.Expand(snippet);

        Assert.Equal(2, expansion.Placeholders.Count(static p => p.Index == 1));
    }

    [Fact]
    public void ExpandKeepsSnippetBodyLineBreaks()
    {
        var snippet = SqlSnippetCatalog.MatchPrefix("tx")!;
        var expansion = SqlSnippetCatalog.Expand(snippet);

        Assert.Contains("\n", expansion.Text);
    }
}
