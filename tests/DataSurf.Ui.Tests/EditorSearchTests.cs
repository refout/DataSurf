using DataSurf.Editor;

namespace DataSurf.Ui.Tests;

public sealed class EditorSearchTests
{
    private static readonly EditorSearchOptions IgnoreCase = new(Regex: false, CaseSensitive: false, WholeWord: false, SelectionOnly: false);
    private static readonly EditorSearchOptions CaseSensitive = new(Regex: false, CaseSensitive: true, WholeWord: false, SelectionOnly: false);
    private static readonly EditorSearchOptions Regex = new(Regex: true, CaseSensitive: false, WholeWord: false, SelectionOnly: false);
    private static readonly EditorSearchOptions WholeWord = new(Regex: false, CaseSensitive: false, WholeWord: true, SelectionOnly: false);

    [Fact]
    public void LiteralMatchIsCaseInsensitiveByDefault()
    {
        var matches = EditorSearchEngine.Matches("a A a", "a", IgnoreCase);
        Assert.Equal(3, matches.Count);
    }

    [Fact]
    public void CaseSensitiveMatchCountsLowercaseOnly()
    {
        var matches = EditorSearchEngine.Matches("a A a", "a", CaseSensitive);
        Assert.Equal(2, matches.Count);
    }

    [Fact]
    public void RegexMatchUsesPattern()
    {
        var matches = EditorSearchEngine.Matches("a1 a2 ab", "a\\d", Regex);
        Assert.Equal(2, matches.Count);
    }

    [Fact]
    public void WholeWordDoesNotMatchInsideIdentifier()
    {
        var whole = EditorSearchEngine.Matches("ab abc", "ab", WholeWord);
        Assert.Single(whole);

        var loose = EditorSearchEngine.Matches("ab abc", "ab", IgnoreCase);
        Assert.Equal(2, loose.Count);
    }

    [Fact]
    public void SelectionOnlyKeepsMatchesInsideSelection()
    {
        var options = new EditorSearchOptions(false, false, false, SelectionOnly: true);
        var matches = EditorSearchEngine.Matches("a b a", "a", options, (0, 3));
        Assert.Single(matches);
        Assert.Equal(0, matches[0].Start);
    }

    [Fact]
    public void ReplaceAllCountsAndRewrites()
    {
        var result = EditorSearchEngine.ReplaceAll("a A a", "a", "x", IgnoreCase, null, out var count);

        Assert.Equal(3, count);
        Assert.Equal("x x x", result);
    }

    [Fact]
    public void CaseSensitiveReplaceKeepsOtherCase()
    {
        var result = EditorSearchEngine.ReplaceAll("a A a", "a", "x", CaseSensitive, null, out var count);

        Assert.Equal(2, count);
        Assert.Equal("x A x", result);
    }

    [Fact]
    public void RegexReplaceSupportsGroupReference()
    {
        var result = EditorSearchEngine.ReplaceAll("id=1 id=2", @"id=(\d)", "col_$1", Regex, null, out var count);

        Assert.Equal(2, count);
        Assert.Equal("col_1 col_2", result);
    }

    [Fact]
    public void SelectionOnlyReplaceDoesNotTouchOutside()
    {
        var options = new EditorSearchOptions(false, false, false, SelectionOnly: true);
        var result = EditorSearchEngine.ReplaceAll("a a a", "a", "x", options, (0, 3), out var count);

        Assert.Equal(2, count);
        Assert.Equal("x x a", result);
    }

    [Fact]
    public void InvalidRegexYieldsNoMatches()
    {
        var matches = EditorSearchEngine.Matches("abc", "([a-z)", Regex);
        Assert.Empty(matches);
    }
}
