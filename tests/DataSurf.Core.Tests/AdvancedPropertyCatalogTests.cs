using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

/// <summary>
/// 高级页属性目录：五个 provider 均有非零属性项；主表单已采集的连接要素
/// （用户/密码/主机/端口/库名）不进属性表（取证：advanced.md · DriverPropertiesComponent.java:88-90）。
/// </summary>
public class AdvancedPropertyCatalogTests
{
    public static IEnumerable<object[]> KnownProviders() =>
        [
            ["postgres"],
            ["mysql"],
            ["sqlserver"],
            ["sqlite"],
            ["redis"],
        ];

    [Theory]
    [MemberData(nameof(KnownProviders))]
    public void KnownProvider_HasNonEmptyCatalog(string providerId)
    {
        var entries = AdvancedPropertyCatalog.ForProvider(providerId);

        Assert.NotEmpty(entries);
        Assert.All(entries, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Key)));
    }

    [Fact]
    public void UnknownProvider_ReturnsEmpty()
    {
        Assert.Empty(AdvancedPropertyCatalog.ForProvider("dust"));
    }

    [Theory]
    [MemberData(nameof(KnownProviders))]
    public void ProhibitedMainFormKeys_AreExcluded(string providerId)
    {
        var prohibited = new[] { "user", "password", "host", "port", "dbname", "database", "pwd", "uid" };
        var keys = AdvancedPropertyCatalog.ForProvider(providerId).Select(entry => entry.Key).ToArray();

        Assert.DoesNotContain(keys, key => prohibited.Contains(key, StringComparer.OrdinalIgnoreCase));
    }
}
