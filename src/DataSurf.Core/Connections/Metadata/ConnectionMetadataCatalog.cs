using System.Text.Json;

namespace DataSurf.Core.Connections.Metadata;

/// <summary>
/// 连接串驱动元数据目录：加载构建期打进程序集的生成物与手写补表，按 provider + 关键字查说明。
/// 运行时不反射驱动 builder、不走 Type 或 Assembly.Load，
/// 元数据全部来自内嵌 JSON，NativeAOT 下可安全裁剪。
/// </summary>
public sealed class ConnectionMetadataCatalog
{
    private const string GeneratedResourceName = "DataSurf.Core.Connections.Metadata.connection-metadata.json";
    private const string ManualResourceName = "DataSurf.Core.Connections.Metadata.connection-metadata.manual.json";

    private readonly Dictionary<string, Dictionary<string, ConnectionMetadataEntry>> _entries;

    /// <summary>进程内共享的默认目录实例。</summary>
    public static ConnectionMetadataCatalog Default { get; } = new();

    private ConnectionMetadataCatalog()
    {
        _entries = Load();
    }

    /// <summary>返回已收录的全部 provider 标识。</summary>
    public IReadOnlyCollection<string> ProviderIds => _entries.Keys.ToArray();

    /// <summary>取指定 provider 的全部元数据条目；未知 provider 返回空列表。</summary>
    public IReadOnlyList<ConnectionMetadataEntry> ForProvider(string? providerId) =>
        providerId is not null && _entries.TryGetValue(providerId, out var entries)
            ? entries.Values.ToArray()
            : Array.Empty<ConnectionMetadataEntry>();

    /// <summary>取指定 provider 的条目条数；未知 provider 返回 0。</summary>
    public int CountForProvider(string? providerId) =>
        providerId is not null && _entries.TryGetValue(providerId, out var entries) ? entries.Count : 0;

    /// <summary>按 provider 与关键字查官方说明；查不到或说明为空时返回 false，调用方留空展示。</summary>
    public bool TryGetDescription(string? providerId, string? keyword, out string description)
    {
        description = string.Empty;
        if (string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(keyword))
        {
            return false;
        }

        if (_entries.TryGetValue(providerId, out var entries) &&
            entries.TryGetValue(keyword, out var entry) &&
            entry.Description.Length > 0)
        {
            description = entry.Description;
            return true;
        }

        return false;
    }

    private static Dictionary<string, Dictionary<string, ConnectionMetadataEntry>> Load()
    {
        var map = new Dictionary<string, Dictionary<string, ConnectionMetadataEntry>>(StringComparer.OrdinalIgnoreCase);
        Merge(map, ReadDocument(GeneratedResourceName), manual: false);
        Merge(map, ReadDocument(ManualResourceName), manual: true);
        return map;
    }

    private static void Merge(
        Dictionary<string, Dictionary<string, ConnectionMetadataEntry>> map,
        JsonDocument document,
        bool manual)
    {
        if (!document.RootElement.TryGetProperty("providers", out var providers) ||
            providers.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var provider in providers.EnumerateObject())
        {
            if (!map.TryGetValue(provider.Name, out var entries))
            {
                entries = new Dictionary<string, ConnectionMetadataEntry>(StringComparer.OrdinalIgnoreCase);
                map[provider.Name] = entries;
            }

            if (provider.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var item in provider.Value.EnumerateArray())
            {
                var entry = ParseEntry(item);
                if (entry.Keyword.Length == 0)
                {
                    continue;
                }

                if (entries.TryGetValue(entry.Keyword, out var existing))
                {
                    // 手写补表只回填生成物里为空的说明，不改写生成物已有字段，也不新增同键条目。
                    if (manual && existing.Description.Length == 0 && entry.Description.Length > 0)
                    {
                        entries[entry.Keyword] = existing with
                        {
                            Description = entry.Description,
                            Source = entry.Source,
                        };
                    }

                    continue;
                }

                entries[entry.Keyword] = entry;
            }
        }
    }

    private static JsonDocument ReadDocument(string resourceName)
    {
        var assembly = typeof(ConnectionMetadataCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"内嵌元数据资源缺失：{resourceName}");
        return JsonDocument.Parse(stream);
    }

    private static ConnectionMetadataEntry ParseEntry(JsonElement item)
    {
        var keyword = GetString(item, "keyword");
        var description = GetString(item, "description");
        var category = GetString(item, "category");
        var defaultValue = GetString(item, "default");
        var source = GetString(item, "source");
        var isReadOnly = item.TryGetProperty("isReadOnly", out var readOnly) && readOnly.ValueKind == JsonValueKind.True;
        return new ConnectionMetadataEntry(keyword, description, category, defaultValue, isReadOnly, source);
    }

    private static string GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
}
