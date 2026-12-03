using DataSurf.Core.Diagnostics;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class ServerMetricsTests
{
    [Fact]
    public void PostgresDeclaresMetricPerCard()
    {
        var set = ServerMetrics.For("postgres");
        Assert.True(set.Supported);
        Assert.Equal(6, set.Metrics.Count);
        Assert.All(set.Metrics, metric => Assert.NotEmpty(metric.Source));
    }

    [Fact]
    public void SqliteExplainsWhyNothingIsCollected()
    {
        var set = ServerMetrics.For("sqlite");
        Assert.False(set.Supported);
        Assert.Contains("本地文件", set.UnsupportedReason);
    }

    [Fact]
    public void RedisAsksForAdminCommand()
    {
        var set = ServerMetrics.For("redis");
        Assert.False(set.Supported);
        Assert.Contains("管理命令", set.UnsupportedReason);
    }
}
