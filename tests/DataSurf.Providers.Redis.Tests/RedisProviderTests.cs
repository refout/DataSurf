using System.Diagnostics;
using DataSurf.Abstractions;
using StackExchange.Redis;
using Xunit.Abstractions;

namespace DataSurf.Providers.Redis.Tests;

/// <summary>
/// Redis provider 的静态契约与不可达超时行为：关闭端口必须在阈值内抛错并归类为
/// <see cref="ProviderErrorKind.Unreachable"/>，错误文案不得带出明文口令；真实探针由
/// <c>DS_REDIS_CONN</c> 门控，缺失时跳过而不是假装通过。
/// </summary>
public class RedisProviderTests
{
    private const string ProbePassword = "secret-redis-password-9f3";
    private const int FailureTimeoutSeconds = 8;

    private readonly ITestOutputHelper _out;

    public RedisProviderTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Descriptor_UsesRedisId_SoDialectResolves()
    {
        var factory = new RedisProviderFactory();

        Assert.Equal("redis", factory.Descriptor.Id);
        Assert.Equal("Redis", factory.Descriptor.DisplayName);
        Assert.True(factory.Descriptor.Has(Capabilities.KeyValue));
        Assert.True(factory.Descriptor.Has(Capabilities.CommandConsole));
    }

    [Fact]
    public async Task ClosedPort_FailsWithinTimeout_PrintsMeasuredElapsed()
    {
        // 本机关闭端口 127.0.0.1:1：连接立即被拒，不依赖外部网络。
        var profile = new ConnectionProfile(
            "redis",
            "closed-port",
            "127.0.0.1:1,password=" + ProbePassword);
        var factory = new RedisProviderFactory();

        var stopwatch = Stopwatch.StartNew();
        ProviderException? failure = null;
        try
        {
            await using var session = await factory.OpenAsync(profile, CancellationToken.None);
            Assert.Fail("关闭端口不应建立会话");
        }
        catch (ProviderException ex)
        {
            failure = ex;
        }

        stopwatch.Stop();
        var elapsed = stopwatch.Elapsed;
        _out.WriteLine($"不可达耗时={elapsed.TotalMilliseconds:F0}ms");

        Assert.NotNull(failure);
        Assert.True(elapsed <= TimeSpan.FromSeconds(FailureTimeoutSeconds),
            $"不可达耗时 {elapsed.TotalSeconds:F1}s 超出 {FailureTimeoutSeconds}s 上限");
    }

    [Fact]
    public async Task ClosedPort_ClassifiedUnreachable_InnerIsRedisConnectionException_AndHidesPassword()
    {
        var profile = new ConnectionProfile(
            "redis",
            "closed-port",
            "127.0.0.1:1,password=" + ProbePassword);
        var factory = new RedisProviderFactory();

        ProviderException? failure = null;
        try
        {
            await using var session = await factory.OpenAsync(profile, CancellationToken.None);
            Assert.Fail("关闭端口不应建立会话");
        }
        catch (ProviderException ex)
        {
            failure = ex;
        }

        Assert.NotNull(failure);
        // 归类为不可达。
        Assert.Equal(ProviderErrorKind.Unreachable, failure!.Kind);
        // 异常类型为 ProviderException，内层是驱动的 RedisConnectionException。
        Assert.IsType<ProviderException>(failure);
        Assert.IsType<RedisConnectionException>(failure.InnerException);
        // 错误文案（含 ToString）不含明文口令。
        Assert.DoesNotContain(ProbePassword, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ProbePassword, failure.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RealInstance_ConnectsAndPings_WhenConnectionProvided()
    {
        var connectionString = Environment.GetEnvironmentVariable("DS_REDIS_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var profile = new ConnectionProfile("redis", "probe", connectionString);
        await using var session = await new RedisProviderFactory().OpenAsync(profile, CancellationToken.None);

        await session.PingAsync(CancellationToken.None);
        Assert.Equal("redis", session.Descriptor.Id);
    }
}
