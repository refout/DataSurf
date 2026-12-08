using System.Text.Json;
using System.Text.RegularExpressions;
using DataSurf.Core.Connections.Metadata;

namespace DataSurf.Core.Tests;

/// <summary>
/// 连接串元数据目录：五库分节齐全、条数与生成物一致、JSON 可解析进模型；
/// PG `SSL Mode` 描述等于生成物原文，SQLite `Cache` 走手写补表，Redis 四条来自补表；
/// SqlClient `Packet Size` 描述为英文（无 CJK）。
/// </summary>
public class ConnectionMetadataCatalogTests
{
    private static readonly Regex Cjk = new("[㐀-䶿一-鿿]", RegexOptions.Compiled);

    private static ConnectionMetadataCatalog Catalog => ConnectionMetadataCatalog.Default;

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
    public void KnownProvider_SectionPresent_AndCountMatchesMergedMetadata(string providerId)
    {
        var generated = LoadGeneratedDocument();
        var manual = LoadManualDocument();
        var expected = MergedCount(generated, manual, providerId);

        Assert.Equal(expected, Catalog.CountForProvider(providerId));
        Assert.Contains(providerId, Catalog.ProviderIds);
    }

    [Fact]
    public void Postgres_SslMode_DescriptionEqualsGeneratedText()
    {
        var generated = LoadGeneratedDocument();
        var expected = FindDescription(generated, "postgres", "SSL Mode");

        Assert.False(string.IsNullOrWhiteSpace(expected));
        Assert.True(Catalog.TryGetDescription("postgres", "SSL Mode", out var actual));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Sqlite_Cache_DescriptionComesFromManualSupplement()
    {
        var manual = LoadManualDocument();
        var expected = FindDescription(manual, "sqlite", "Cache");

        Assert.False(string.IsNullOrWhiteSpace(expected));
        Assert.True(Catalog.TryGetDescription("sqlite", "Cache", out var actual));
        Assert.Equal(expected, actual);

        var entry = Catalog.ForProvider("sqlite").Single(item =>
            item.Keyword.Equals("Cache", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Microsoft Learn", entry.Source, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Redis_EntriesComeFromManualSupplement_FourEntries()
    {
        var manual = LoadManualDocument();
        var expectedKeys = manual.RootElement.GetProperty("providers").GetProperty("redis")
            .EnumerateArray()
            .Select(item => item.GetProperty("keyword").GetString())
            .ToArray();

        var entries = Catalog.ForProvider("redis");
        Assert.Equal(4, entries.Count);
        Assert.Equal(expectedKeys, entries.Select(item => item.Keyword).ToArray());
        Assert.All(entries, item => Assert.Contains("StackExchange.Redis", item.Source, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SqlServer_PacketSize_DescriptionIsEnglish_AndNonEmpty()
    {
        Assert.True(Catalog.TryGetDescription("sqlserver", "Packet Size", out var description));
        Assert.False(string.IsNullOrWhiteSpace(description));
        Assert.DoesNotMatch(Cjk, description);
    }

    [Fact]
    public void SqlServer_PersistSecurityInfo_IsBrowsableAndPresent()
    {
        // 实测：该属性 Browsable = true（见 docs/decompile/advanced.md 第 5 节），应保留在目录中。
        Assert.Contains(Catalog.ForProvider("sqlserver"), item =>
            item.Keyword.Equals("Persist Security Info", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Postgres_ListDoesNotContainDictionaryMetaMembers()
    {
        var keywords = Catalog.ForProvider("postgres").Select(item => item.Keyword);
        Assert.DoesNotContain(keywords, key => key.Equals("ConnectionString", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(keywords, key => key.Equals("Keys", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EntriesDeserializeIntoModel_WithRequiredFields()
    {
        foreach (var provider in KnownProviders().Select(data => (string)data[0]))
        {
            var entries = Catalog.ForProvider(provider);
            Assert.All(entries, item =>
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Keyword));
                Assert.NotNull(item.Description);
                Assert.NotNull(item.Category);
                Assert.NotNull(item.Default);
                Assert.NotNull(item.Source);
            });
        }
    }

    private static JsonDocument LoadGeneratedDocument() => LoadResource("connection-metadata.json");

    private static JsonDocument LoadManualDocument() => LoadResource("connection-metadata.manual.json");

    private static JsonDocument LoadResource(string fileName)
    {
        var assembly = typeof(ConnectionMetadataCatalog).Assembly;
        var resourceName = $"DataSurf.Core.Connections.Metadata.{fileName}";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"内嵌元数据资源缺失：{resourceName}");
        return JsonDocument.Parse(stream);
    }

    private static int MergedCount(JsonDocument generated, JsonDocument manual, string providerId)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddKeys(generated, providerId, keys);
        AddKeys(manual, providerId, keys);
        return keys.Count;
    }

    private static void AddKeys(JsonDocument document, string providerId, HashSet<string> keys)
    {
        if (!document.RootElement.TryGetProperty("providers", out var providers) ||
            !providers.TryGetProperty(providerId, out var section) ||
            section.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var item in section.EnumerateArray())
        {
            var keyword = item.GetProperty("keyword").GetString();
            if (!string.IsNullOrEmpty(keyword))
            {
                keys.Add(keyword);
            }
        }
    }

    private static string FindDescription(JsonDocument document, string providerId, string keyword)
    {
        var provider = document.RootElement.GetProperty("providers").GetProperty(providerId);
        foreach (var item in provider.EnumerateArray())
        {
            if (item.GetProperty("keyword").GetString()?.Equals(keyword, StringComparison.OrdinalIgnoreCase) == true)
            {
                return item.GetProperty("description").GetString() ?? string.Empty;
            }
        }

        return string.Empty;
    }
}
