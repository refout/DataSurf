using System.Text.Json;
using DataSurf.Abstractions;

namespace DataSurf.Core.Connections;

/// <summary>
/// 数据源配置包：把已保存数据源导出成可再导入的 JSON 文件。
/// 凭据永远不进包（连接串里本就不含密码）；导入时同名跳过，新条目由存储分配新 id。
/// </summary>
public static class DataSourcePack
{
    private const string FormatName = "datasurf-datasources";
    private const int FormatVersion = 1;

    /// <summary>
    /// 导入/导出保留的布局：数据源条目顺序、分组顺序与列顺序。
    /// 再次导入时按这份顺序还原，避免列序 / 分组顺序被打乱。
    /// </summary>
    public sealed record PackLayout(
        IReadOnlyList<string> ConnectionOrder,
        IReadOnlyList<string> Groups,
        IReadOnlyList<string> Columns);

    /// <summary>序列化成包文本；不含任何凭据。</summary>
    public static string Serialize(IReadOnlyList<SavedConnection> connections, PackLayout? layout = null)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("format", FormatName);
        writer.WriteNumber("version", FormatVersion);
        WriteLayout(writer, layout);
        writer.WriteStartArray("connections");
        foreach (var connection in connections)
        {
            WriteConnection(writer, connection);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>解析包文本；格式不符或损坏时返回空列表，不抛异常打断导入流程。</summary>
    public static IReadOnlyList<SavedConnection> Deserialize(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("connections", out var items)
                || items.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<SavedConnection>();
            }

            var result = new List<SavedConnection>();
            foreach (var item in items.EnumerateArray())
            {
                var provider = ReadString(item, "provider") ?? "postgres";
                var name = ReadString(item, "name");
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                result.Add(new SavedConnection(
                    string.Empty,
                    name,
                    provider,
                    ReadString(item, "connectionString") ?? string.Empty,
                    ReadString(item, "environment"),
                    item.TryGetProperty("readOnly", out var readOnly) && readOnly.ValueKind == JsonValueKind.True,
                    null,
                    false,
                    null,
                    null,
                    !item.TryGetProperty("allowAgent", out var allowAgent) || allowAgent.ValueKind != JsonValueKind.False,
                    (int?)ReadNumber(item, "connectTimeoutSeconds"),
                    (int?)ReadNumber(item, "commandTimeoutSeconds"),
                    ReadString(item, "timeZone"),
                    SavePassword: false));
            }

            return result;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return Array.Empty<SavedConnection>();
        }
    }

    /// <summary>解析包里的布局；没有 layout 段时返回 null。</summary>
    public static PackLayout? ReadLayout(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("layout", out var layoutElement)
                || layoutElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new PackLayout(
                ReadStringArray(layoutElement, "connectionOrder"),
                ReadStringArray(layoutElement, "groups"),
                ReadStringArray(layoutElement, "columns"));
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }

    /// <summary>读出包文件里的布局；读不出返回 null。</summary>
    public static PackLayout? ReadLayoutFile(string path) =>
        File.Exists(path) ? ReadLayout(File.ReadAllText(path)) : null;

    /// <summary>写出包文件；目录不存在则创建。</summary>
    public static void WriteFile(string path, IReadOnlyList<SavedConnection> connections, PackLayout? layout = null)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, Serialize(connections, layout));
    }

    /// <summary>读取包文件；读不出就返回空列表。</summary>
    public static IReadOnlyList<SavedConnection> ReadFile(string path)
    {
        if (!File.Exists(path))
        {
            return Array.Empty<SavedConnection>();
        }

        return Deserialize(File.ReadAllText(path));
    }

    /// <summary>
    /// 批量导入新数据源：按名称（忽略大小写）跳过已存在的条目；新条目落库并分配新 id。
    /// </summary>
    public static (int Added, IReadOnlyList<string> Skipped) ImportNew(
        ConnectionStore store,
        IEnumerable<SavedConnection> incoming)
    {
        var existing = store.List()
            .Select(static connection => connection.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var skipped = new List<string>();
        var added = 0;

        foreach (var connection in incoming)
        {
            if (existing.Contains(connection.Name))
            {
                skipped.Add(connection.Name);
                continue;
            }

            store.Save(connection with { Id = string.Empty, HasSecret = false, SavePassword = false });
            existing.Add(connection.Name);
            added++;
        }

        return (added, skipped);
    }

    private static void WriteLayout(Utf8JsonWriter writer, PackLayout? layout)
    {
        writer.WriteStartObject("layout");
        WriteStringArray(writer, "connectionOrder", layout?.ConnectionOrder ?? Array.Empty<string>());
        WriteStringArray(writer, "groups", layout?.Groups ?? Array.Empty<string>());
        WriteStringArray(writer, "columns", layout?.Columns ?? Array.Empty<string>());
        writer.WriteEndObject();
    }

    private static void WriteConnection(Utf8JsonWriter writer, SavedConnection connection)
    {
        writer.WriteStartObject();
        writer.WriteString("id", connection.Id);
        writer.WriteString("name", connection.Name);
        writer.WriteString("provider", connection.ProviderId);
        writer.WriteString("connectionString", connection.ConnectionString);
        if (connection.Environment is { Length: > 0 })
        {
            writer.WriteString("environment", connection.Environment);
        }

        writer.WriteBoolean("readOnly", connection.ReadOnly);
        writer.WriteBoolean("allowAgent", connection.AllowAgent);
        if (connection.ConnectTimeoutSeconds is { } connectTimeout)
        {
            writer.WriteNumber("connectTimeoutSeconds", connectTimeout);
        }

        if (connection.CommandTimeoutSeconds is { } commandTimeout)
        {
            writer.WriteNumber("commandTimeoutSeconds", commandTimeout);
        }

        if (connection.TimeZone is { Length: > 0 } timeZone)
        {
            writer.WriteString("timeZone", timeZone);
        }

        writer.WriteEndObject();
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long? ReadNumber(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : null;

    private static void WriteStringArray(Utf8JsonWriter writer, string name, IReadOnlyList<string> values)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
    }

    private static IReadOnlyList<string> ReadStringArray(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        return element.EnumerateArray()
            .Where(static value => value.ValueKind == JsonValueKind.String)
            .Select(static value => value.GetString() ?? string.Empty)
            .ToArray();
    }
}
