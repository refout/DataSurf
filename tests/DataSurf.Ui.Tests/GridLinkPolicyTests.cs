using DataSurf.Desktop.Grid.Actions;

namespace DataSurf.Ui.Tests;

/// <summary>
/// URL 点击设置：四类链接默认全部关闭，逐项勾选后才放行对应协议；全关时任何链接都不允许打开。
/// </summary>
public sealed class GridLinkPolicyTests
{
    [Fact]
    public void DefaultPolicyBlocksEveryLinkKind()
    {
        var policy = LinkOpenPolicy.Default;

        Assert.False(policy.CanOpenUrl("https://example.com", out _));
        Assert.False(policy.CanOpenUrl("http://example.com", out _));
        Assert.False(policy.CanOpenUrl("file:///C:/notes.txt", out _));
        Assert.False(policy.CanOpenUrl("example.com", out _));
        Assert.False(policy.CanOpenLocalFile("C:/notes.txt"));
    }

    [Fact]
    public void SecureSwitchOnlyOpensHttps()
    {
        var policy = new LinkOpenPolicy(true, false, false, false);

        Assert.True(policy.CanOpenUrl("https://example.com", out _));
        Assert.False(policy.CanOpenUrl("http://example.com", out _));
    }

    [Fact]
    public void HttpSwitchOnlyOpensHttp()
    {
        var policy = new LinkOpenPolicy(false, true, false, false);

        Assert.True(policy.CanOpenUrl("http://example.com", out _));
        Assert.False(policy.CanOpenUrl("https://example.com", out _));
    }

    [Fact]
    public void LocalFileSwitchOpensFileSchemeAndLocalPath()
    {
        var policy = new LinkOpenPolicy(false, false, true, false);

        Assert.True(policy.CanOpenUrl("file:///C:/notes.txt", out _));
        Assert.True(policy.CanOpenLocalFile("C:/notes.txt"));
        Assert.False(policy.CanOpenUrl("http://example.com", out _));
    }

    [Fact]
    public void AssumeHttpResolvesBareHostToHttpAndStillRequiresHttpSwitch()
    {
        var assumeWithHttp = new LinkOpenPolicy(false, true, false, true);
        Assert.True(assumeWithHttp.CanOpenUrl("example.com", out var resolved));
        Assert.Equal("http://example.com/", resolved);

        var assumeWithoutHttp = new LinkOpenPolicy(false, false, false, true);
        Assert.False(assumeWithoutHttp.CanOpenUrl("example.com", out _));

        var httpWithoutAssume = new LinkOpenPolicy(false, true, false, false);
        Assert.False(httpWithoutAssume.CanOpenUrl("example.com", out _));
    }
}
