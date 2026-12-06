using System.Text.Json;

namespace DataSurf.Core.Actions;

/// <summary>一条保存下来的命名查询：名字、说明、SQL 原文、适用方言（空表示不限）。</summary>
public sealed record NamedQuery(
    string Id,
    string Name,
    string? Description,
    string Sql,
    string? Provider);

/// <summary>
/// 命名查询的落盘与列表：JSON 文件，读取一律走 JsonDocument，NativeAOT 下不反射装配。
/// 与自定义动作分开存，命名查询面向编辑器片段复用，动作面向节点绑定执行。
/// </summary>
public sealed class NamedQueryStore
{
    private readonly string _path;

    public NamedQueryStore(string path) => _path = path;

    public static NamedQueryStore Default { get; } = new(Path.Combine(
        DataSurf.Core.Connections.ConnectionStore.DefaultDirectory(),
        "named-queries.json"));

    public IReadOnlyList<NamedQuery> List()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return Array.Empty<NamedQuery>();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<NamedQuery>();
            }

            return document.RootElement.EnumerateArray()
                .Select(Read)
                .Where(static query => query.Id.Length > 0)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return Array.Empty<NamedQuery>();
        }
    }

    public void Save(NamedQuery query)
    {
        var queries = List().Where(item => !item.Id.Equals(query.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        queries.Add(query.Id.Length == 0 ? query with { Id = NewId() } : query);
        Write(queries);
    }

    public bool Remove(string id)
    {
        var queries = List().ToList();
        if (queries.RemoveAll(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) == 0)
        {
            return false;
        }

        Write(queries);
        return true;
    }

    public static string NewId() => "nq-" + Guid.NewGuid().ToString("N")[..10];

    private static NamedQuery Read(JsonElement item) => new(
        ReadString(item, "id") ?? string.Empty,
        ReadString(item, "name") ?? "未命名查询",
        ReadString(item, "description"),
        ReadString(item, "sql") ?? string.Empty,
        ReadString(item, "provider"));

    private void Write(IReadOnlyList<NamedQuery> queries)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(_path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartArray();
        foreach (var query in queries)
        {
            writer.WriteStartObject();
            writer.WriteString("id", query.Id);
            writer.WriteString("name", query.Name);
            if (query.Description is { Length: > 0 })
            {
                writer.WriteString("description", query.Description);
            }

            writer.WriteString("sql", query.Sql);
            if (query.Provider is { Length: > 0 })
            {
                writer.WriteString("provider", query.Provider);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.Flush();
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
