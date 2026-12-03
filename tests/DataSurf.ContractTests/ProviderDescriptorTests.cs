using DataSurf.Abstractions;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.Redis;
using DataSurf.Providers.Sqlite;

namespace DataSurf.ContractTests;

/// <summary>
/// 契约测试的静态部分：三个 provider 的能力声明必须自洽。
/// 需要真实数据库的用例在 CI 里带连接串运行。
/// </summary>
public sealed class ProviderDescriptorTests
{
    public static TheoryData<IProviderFactory> Factories => new()
    {
        new PostgresProviderFactory(),
        new SqliteProviderFactory(),
        new RedisProviderFactory()
    };

    [Theory]
    [MemberData(nameof(Factories))]
    public void ProviderIdIsStable(IProviderFactory factory)
    {
        Assert.False(string.IsNullOrWhiteSpace(factory.Descriptor.Id));
        Assert.Equal(factory.Descriptor.Id, factory.Descriptor.Id.ToLowerInvariant());
    }

    [Theory]
    [MemberData(nameof(Factories))]
    public void EveryProviderCanQuery(IProviderFactory factory)
    {
        Assert.True(factory.Descriptor.Has(Capabilities.Query));
    }

    [Fact]
    public void SqlProvidersDeclareFactsAndRedisDoesNot()
    {
        Assert.True(new PostgresProviderFactory().Descriptor.Has(Capabilities.SqlFacts));
        Assert.True(new SqliteProviderFactory().Descriptor.Has(Capabilities.SqlFacts));
        Assert.False(new RedisProviderFactory().Descriptor.Has(Capabilities.SqlFacts));
    }

    [Fact]
    public void SqlProvidersEnforceReadOnlyOnServerAndRedisGuardsCommands()
    {
        // PG 用 default_transaction_read_only，SQLite 用 pragma query_only；Redis 靠命令白名单
        Assert.True(new PostgresProviderFactory().Descriptor.Has(Capabilities.ServerEnforcedReadOnly));
        Assert.True(new SqliteProviderFactory().Descriptor.Has(Capabilities.ServerEnforcedReadOnly));
        Assert.False(new RedisProviderFactory().Descriptor.Has(Capabilities.ServerEnforcedReadOnly));
    }
}
