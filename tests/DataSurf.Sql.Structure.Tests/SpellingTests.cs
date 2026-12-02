using DataSurf.Sql.Structure;

namespace DataSurf.Sql.Structure.Tests;

public sealed class SpellingTests
{
    [Fact]
    public void SuggestReturnsNearestKeyword()
    {
        var suggestion = Spelling.Suggest("wheer", Spelling.Keywords);

        Assert.Equal("where", suggestion);
    }

    [Fact]
    public void SuggestGivesUpWhenTooFar()
    {
        var suggestion = Spelling.Suggest("zzzzzzzz", Spelling.Keywords);

        Assert.Null(suggestion);
    }

    [Fact]
    public void SuggestGivesUpOnAmbiguity()
    {
        // 与两个候选距离相同即是歧义，不给建议
        var suggestion = Spelling.Suggest("ab", new[] { "aa", "ac" });

        Assert.Null(suggestion);
    }
}
