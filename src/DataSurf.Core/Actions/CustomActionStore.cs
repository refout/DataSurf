using System.Text.Json;
using DataSurf.Abstractions;

namespace DataSurf.Core.Actions;

/// <summary>绑定到连接或某个表节点的动作；语句里用 F22 的占位符。</summary>
public sealed record CustomAction(
    string Id,
    string Name,
    string? Description,
    string Scope,
    string? Connection,
    string? Schema,
    string? Table,
    string Sql);

/// <summary>
/// 动作的落盘与导入导出。文件是 JSON，读取一律用 JsonDocument，NativeAOT 下不需要反射。
/// </summary>
public sealed class CustomActionStore
{
    private readonly string _path;

    /// <summary>以指定 JSON 文件路径构造动作存储。</summary>
    /// <param name="path">动作 JSON 文件路径。</param>
    public CustomActionStore(string path) => _path = path;

    /// <summary>用户目录下默认的动作存储实例。</summary>
    public static CustomActionStore Default { get; } = new(Path.Combine(
        DataSurf.Core.Connections.ConnectionStore.DefaultDirectory(),
        "actions.json"));

    /// <summary>读取全部已保存动作；文件缺失或损坏时返回空列表。</summary>
    /// <returns>动作列表。</returns>
    public IReadOnlyList<CustomAction> List()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return Array.Empty<CustomAction>();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<CustomAction>();
            }

            return document.RootElement.EnumerateArray().Select(Read).Where(static a => a.Id.Length > 0).ToArray();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return Array.Empty<CustomAction>();
        }
    }

    /// <summary>新增或覆盖一条动作；同 id 的既有动作被替换。</summary>
    /// <param name="action">要保存的动作。</param>
    public void Save(CustomAction action)
    {
        var actions = List().Where(item => !item.Id.Equals(action.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        actions.Add(action.Id.Length == 0 ? action with { Id = NewId() } : action);
        Write(actions);
    }

    /// <summary>按 id 删除动作。</summary>
    /// <param name="id">要删除的动作 id。</param>
    /// <returns>删到条目时为 true；列表里没有该 id 时为 false。</returns>
    public bool Remove(string id)
    {
        var actions = List().ToList();
        if (actions.RemoveAll(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) == 0)
        {
            return false;
        }

        Write(actions);
        return true;
    }

    /// <summary>导入只追加不覆盖：同 id 的既有动作保持原样。</summary>
    public int Import(string path)
    {
        var incoming = ReadFile(path);
        var existing = List().Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = incoming.Where(item => !existing.Contains(item.Id)).ToList();
        if (added.Count == 0)
        {
            return 0;
        }

        Write(List().Concat(added).ToList());
        return added.Count;
    }

    /// <summary>把全部动作写到指定文件，便于备份或迁移。</summary>
    /// <param name="path">导出文件路径。</param>
    public void Export(string path) => WriteTo(path, List());

    /// <summary>生成带 act- 前缀的新动作 id。</summary>
    /// <returns>新动作 id。</returns>
    public static string NewId() => "act-" + Guid.NewGuid().ToString("N")[..10];

    private IReadOnlyList<CustomAction> ReadFile(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement.ValueKind == JsonValueKind.Object
                       && document.RootElement.TryGetProperty("actions", out var inner)
                ? inner
                : document.RootElement;
            return root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray().Select(Read).Where(static a => a.Id.Length > 0).ToArray()
                : Array.Empty<CustomAction>();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "动作文件无法解析：" + ex.Message, ex);
        }
    }

    private static CustomAction Read(JsonElement item) => new(
        ReadString(item, "id") ?? string.Empty,
        ReadString(item, "name") ?? "未命名",
        ReadString(item, "description"),
        ReadString(item, "scope") ?? "connection",
        ReadString(item, "connection"),
        ReadString(item, "schema"),
        ReadString(item, "table"),
        ReadString(item, "sql") ?? string.Empty);

    private void Write(IReadOnlyList<CustomAction> actions) => WriteTo(_path, actions);

    private static void WriteTo(string path, IReadOnlyList<CustomAction> actions)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartArray();
        foreach (var action in actions)
        {
            writer.WriteStartObject();
            writer.WriteString("id", action.Id);
            writer.WriteString("name", action.Name);
            if (action.Description is { Length: > 0 })
            {
                writer.WriteString("description", action.Description);
            }

            writer.WriteString("scope", action.Scope);
            if (action.Connection is { Length: > 0 })
            {
                writer.WriteString("connection", action.Connection);
            }

            if (action.Schema is { Length: > 0 })
            {
                writer.WriteString("schema", action.Schema);
            }

            if (action.Table is { Length: > 0 })
            {
                writer.WriteString("table", action.Table);
            }

            writer.WriteString("sql", action.Sql);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.Flush();
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
