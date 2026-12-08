using System.Text.Json;

namespace DataSurf.Core.Connections;

/// <summary>
/// 一条链接数据源映射：把源连接的一张表映射到目标连接的一张表，
/// 列映射按 "源列=目标列" 逐行记录；DDL 预览与落库由界面层决定，本层只持久化定义。
/// </summary>
public sealed record LinkedTableMapping(
    string Id,
    string SourceConnection,
    string SourceSchema,
    string SourceTable,
    string TargetConnection,
    string TargetSchema,
    string TargetTable,
    string ColumnMappings,
    string Note,
    DateTimeOffset CreatedAt);

/// <summary>
/// 链接映射的落盘文件（linked-mappings.json）。读取一律走 JsonDocument，
/// NativeAOT 下不靠反射装配；同名 id 保存即覆盖，清除按连接名级联。
/// </summary>
public sealed class LinkedMappingStore
{
    private readonly string _path;

    /// <summary>以指定 JSON 文件路径构造链接映射存储。</summary>
    /// <param name="path">链接映射 JSON 文件路径。</param>
    public LinkedMappingStore(string path) => _path = path;

    /// <summary>用户数据目录下默认的链接映射存储实例。</summary>
    public static LinkedMappingStore Default { get; } = new(
        Path.Combine(ConnectionStore.DefaultDirectory(), "linked-mappings.json"));

    /// <summary>读取全部已保存链接映射；文件缺失或损坏时返回空列表。</summary>
    /// <returns>链接映射列表。</returns>
    public IReadOnlyList<LinkedTableMapping> List()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return Array.Empty<LinkedTableMapping>();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<LinkedTableMapping>();
            }

            return document.RootElement.EnumerateArray()
                .Select(Read)
                .Where(static mapping => mapping.Id.Length > 0)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return Array.Empty<LinkedTableMapping>();
        }
    }

    /// <summary>已保存链接映射的条数。</summary>
    public int Count => List().Count;

    /// <summary>新增或覆盖一条链接映射；同 id 的既有映射被替换，id 为空时分配新 id。</summary>
    /// <param name="mapping">要保存的链接映射。</param>
    /// <returns>落盘后的链接映射（含分配到的 id）。</returns>
    public LinkedTableMapping Save(LinkedTableMapping mapping)
    {
        var entries = List()
            .Where(item => !item.Id.Equals(mapping.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var saved = mapping.Id.Length == 0 ? mapping with { Id = NewId() } : mapping;
        entries.Add(saved);
        Write(entries);
        return saved;
    }

    /// <summary>按 id 删除链接映射。</summary>
    /// <param name="id">要删除的映射 id。</param>
    /// <returns>删到条目时为 true；列表里没有该 id 时为 false。</returns>
    public bool Remove(string id)
    {
        var entries = List().ToList();
        var removed = entries.RemoveAll(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (removed == 0)
        {
            return false;
        }

        Write(entries);
        return true;
    }

    /// <summary>清除挂在某个连接名上的全部映射（源或目标任一端命中即清除）。</summary>
    public int ClearForConnection(string connectionName)
    {
        var entries = List();
        var kept = entries
            .Where(item => !item.SourceConnection.Equals(connectionName, StringComparison.OrdinalIgnoreCase)
                           && !item.TargetConnection.Equals(connectionName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var removed = entries.Count - kept.Count;
        if (removed > 0)
        {
            Write(kept);
        }

        return removed;
    }

    /// <summary>生成一个新的映射 id（带 map- 前缀）。</summary>
    /// <returns>全局唯一的映射 id 字符串。</returns>
    public static string NewId() => "map-" + Guid.NewGuid().ToString("N")[..10];

    private static LinkedTableMapping Read(JsonElement item) => new(
        ReadString(item, "id") ?? string.Empty,
        ReadString(item, "sourceConnection") ?? string.Empty,
        ReadString(item, "sourceSchema") ?? string.Empty,
        ReadString(item, "sourceTable") ?? string.Empty,
        ReadString(item, "targetConnection") ?? string.Empty,
        ReadString(item, "targetSchema") ?? string.Empty,
        ReadString(item, "targetTable") ?? string.Empty,
        ReadString(item, "columnMappings") ?? string.Empty,
        ReadString(item, "note") ?? string.Empty,
        ReadCreatedAt(item));

    private void Write(IReadOnlyList<LinkedTableMapping> mappings)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(_path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartArray();
        foreach (var mapping in mappings)
        {
            writer.WriteStartObject();
            writer.WriteString("id", mapping.Id);
            writer.WriteString("sourceConnection", mapping.SourceConnection);
            writer.WriteString("sourceSchema", mapping.SourceSchema);
            writer.WriteString("sourceTable", mapping.SourceTable);
            writer.WriteString("targetConnection", mapping.TargetConnection);
            writer.WriteString("targetSchema", mapping.TargetSchema);
            writer.WriteString("targetTable", mapping.TargetTable);
            writer.WriteString("columnMappings", mapping.ColumnMappings);
            writer.WriteString("note", mapping.Note);
            writer.WriteString("createdAt", mapping.CreatedAt.ToString("O"));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.Flush();
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset ReadCreatedAt(JsonElement item) =>
        ReadString(item, "createdAt") is { Length: > 0 } text
        && DateTimeOffset.TryParse(text, null, System.Globalization.DateTimeStyles.RoundtripKind, out var parsed)
            ? parsed
            : DateTimeOffset.UtcNow;
}
