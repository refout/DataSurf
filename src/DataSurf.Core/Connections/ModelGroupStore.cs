using System.Text.Json;

namespace DataSurf.Core.Connections;

/// <summary>
/// 模型分组（逻辑数据源）的落盘文件（model-groups.json）。读取走 JsonDocument，
/// NativeAOT 下不靠反射装配；同名 id 保存即覆盖，删除按 id 精确命中。
/// </summary>
public sealed class ModelGroupStore
{
    private readonly string _path;

    /// <summary>以指定 JSON 文件路径构造模型分组存储。</summary>
    /// <param name="path">模型分组 JSON 文件路径。</param>
    public ModelGroupStore(string path) => _path = path;

    /// <summary>用户数据目录下默认的模型分组存储实例。</summary>
    public static ModelGroupStore Default { get; } = new(
        Path.Combine(ConnectionStore.DefaultDirectory(), "model-groups.json"));

    /// <summary>读取全部已保存模型分组；文件缺失或损坏时返回空列表。</summary>
    /// <returns>模型分组列表。</returns>
    public IReadOnlyList<ModelGroup> List()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return Array.Empty<ModelGroup>();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<ModelGroup>();
            }

            return document.RootElement.EnumerateArray()
                .Select(Read)
                .Where(static group => group.Id.Length > 0)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return Array.Empty<ModelGroup>();
        }
    }

    /// <summary>已保存模型分组的条数。</summary>
    public int Count => List().Count;

    /// <summary>按 id 或名称（不区分大小写）查找一个模型分组。</summary>
    /// <param name="nameOrId">分组 id 或显示名称。</param>
    /// <returns>命中的分组；未找到时为 null。</returns>
    public ModelGroup? Find(string nameOrId) =>
        List().FirstOrDefault(group => group.Id.Equals(nameOrId, StringComparison.OrdinalIgnoreCase))
        ?? List().FirstOrDefault(group => group.Name.Equals(nameOrId, StringComparison.OrdinalIgnoreCase));

    /// <summary>新增或覆盖一个模型分组；同 id 的既有分组被替换，id 为空时分配新 id。</summary>
    /// <param name="group">要保存的模型分组。</param>
    /// <returns>落盘后的模型分组（含分配到的 id）。</returns>
    public ModelGroup Save(ModelGroup group)
    {
        var entries = List()
            .Where(item => !item.Id.Equals(group.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var saved = group.Id.Length == 0 ? group with { Id = NewId() } : group;
        entries.Add(saved);
        Write(entries);
        return saved;
    }

    /// <summary>按 id 删除模型分组。</summary>
    /// <param name="id">要删除的分组 id。</param>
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

    /// <summary>生成一个新的分组 id（带 mdl- 前缀）。</summary>
    /// <returns>全局唯一的分组 id 字符串。</returns>
    public static string NewId() => "mdl-" + Guid.NewGuid().ToString("N")[..10];

    private static ModelGroup Read(JsonElement item)
    {
        var objects = new List<ModelObject>();
        if (item.TryGetProperty("objects", out var objectsElement) && objectsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var obj in objectsElement.EnumerateArray())
            {
                objects.Add(new ModelObject(
                    ReadString(obj, "kind") ?? "table",
                    ReadString(obj, "container") ?? string.Empty,
                    ReadString(obj, "name") ?? string.Empty));
            }
        }

        return new ModelGroup(
            ReadString(item, "id") ?? string.Empty,
            ReadString(item, "name") ?? string.Empty,
            ReadString(item, "sourceConnection") ?? string.Empty,
            ReadString(item, "container") ?? string.Empty,
            objects,
            item.TryGetProperty("createdAt", out var createdAt) && createdAt.ValueKind == JsonValueKind.String
                ? createdAt.GetDateTimeOffset()
                : DateTimeOffset.UtcNow);
    }

    private void Write(IReadOnlyList<ModelGroup> groups)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(_path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartArray();
        foreach (var group in groups)
        {
            writer.WriteStartObject();
            writer.WriteString("id", group.Id);
            writer.WriteString("name", group.Name);
            writer.WriteString("sourceConnection", group.SourceConnection);
            writer.WriteString("container", group.Container);
            writer.WriteStartArray("objects");
            foreach (var obj in group.Objects)
            {
                writer.WriteStartObject();
                writer.WriteString("kind", obj.Kind);
                writer.WriteString("container", obj.Container);
                writer.WriteString("name", obj.Name);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteString("createdAt", group.CreatedAt);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.Flush();
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
