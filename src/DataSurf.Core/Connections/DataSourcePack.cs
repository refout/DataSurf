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

    /// <summary>序列化成包文本；不含任何凭据。</summary>
    public static string Serialize(IReadOnlyList<SavedConnection> connections)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("format", FormatName);
        writer.WriteNumber("version", FormatVersion);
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

    /// <summary>写出包文件；目录不存在则创建。</summary>
    public static void WriteFile(string path, IReadOnlyList<SavedConnection> connections)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, Serialize(connections));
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
}
