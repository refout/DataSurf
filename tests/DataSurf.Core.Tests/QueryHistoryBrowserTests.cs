using DataSurf.Core.History;

namespace DataSurf.Core.Tests;

public sealed class QueryHistoryBrowserTests
{
    [Fact]
    public void StartsAtDraftAndRestoresIt()
    {
        var browser = new QueryHistoryBrowser(new[] { "select 2", "select 1" });

        Assert.True(browser.AtDraft);
        Assert.Equal(string.Empty, browser.Current);

        Assert.True(browser.Previous("draft"));
        Assert.Equal("select 2", browser.Current);
        Assert.Equal(1, browser.Position);

        Assert.True(browser.Next());
        Assert.True(browser.AtDraft);
        Assert.Equal("draft", browser.Current);
    }

    [Fact]
    public void WalksBackToOldestAndStops()
    {
        var browser = new QueryHistoryBrowser(new[] { "c", "b", "a" });

        Assert.True(browser.Previous("draft"));
        Assert.True(browser.Previous("ignored"));
        Assert.True(browser.Previous("ignored"));

        Assert.Equal("a", browser.Current);
        Assert.Equal(3, browser.Position);
        Assert.False(browser.Previous("ignored"));
        Assert.Equal("a", browser.Current);
    }

    [Fact]
    public void NextAtDraftDoesNothing()
    {
        var browser = new QueryHistoryBrowser(new[] { "select 1" });

        Assert.False(browser.Next());
        Assert.True(browser.AtDraft);
        Assert.Equal(string.Empty, browser.Current);
    }

    [Fact]
    public void EmptyHistoryKeepsDraft()
    {
        var browser = new QueryHistoryBrowser(Array.Empty<string>());

        Assert.False(browser.Previous("select 42"));
        Assert.True(browser.AtDraft);
        Assert.Equal("select 42", browser.Current);
        Assert.Equal(0, browser.Count);
    }
}
