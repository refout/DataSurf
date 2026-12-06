using System.Text.Json;

namespace DataSurf.Core.Connections;

/// <summary>
/// 自定义驱动的落盘文件（drivers.json）。读取一律走 JsonDocument，NativeAOT 下不靠反射装配；
/// 同名 id 保存即覆盖，删除按 id 精确命中。
/// </summary>
public sealed class CustomDriverStore
{
    private readonly string _path;

    public CustomDriverStore(string path) => _path = path;

    public static CustomDriverStore Default { get; } = new(
        Path.Combine(ConnectionStore.DefaultDirectory(), "drivers.json"));

    public IReadOnlyList<CustomDriver> List()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return Array.Empty<CustomDriver>();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<CustomDriver>();
            }

            return document.RootElement.EnumerateArray()
                .Select(Read)
                .Where(static driver => driver.Id.Length > 0)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return Array.Empty<CustomDriver>();
        }
    }

    public int Count => List().Count;

    public CustomDriver? Find(string nameOrId) =>
        List().FirstOrDefault(driver => driver.Id.Equals(nameOrId, StringComparison.OrdinalIgnoreCase))
        ?? List().FirstOrDefault(driver => driver.Name.Equals(nameOrId, StringComparison.OrdinalIgnoreCase));

    public CustomDriver Save(CustomDriver driver)
    {
        var entries = List()
            .Where(item => !item.Id.Equals(driver.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var saved = driver.Id.Length == 0 ? driver with { Id = NewId() } : driver;
        entries.Add(saved);
        Write(entries);
        return saved;
    }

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

    public static string NewId() => "drv-" + Guid.NewGuid().ToString("N")[..10];

    private static CustomDriver Read(JsonElement item) => new(
        ReadString(item, "id") ?? string.Empty,
        ReadString(item, "name") ?? string.Empty,
        ReadString(item, "driverClass") ?? string.Empty,
        ReadString(item, "urlTemplate") ?? string.Empty,
        ReadString(item, "provider") ?? "postgres");

    private void Write(IReadOnlyList<CustomDriver> drivers)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(_path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartArray();
        foreach (var driver in drivers)
        {
            writer.WriteStartObject();
            writer.WriteString("id", driver.Id);
            writer.WriteString("name", driver.Name);
            writer.WriteString("driverClass", driver.DriverClass);
            writer.WriteString("urlTemplate", driver.UrlTemplate);
            writer.WriteString("provider", driver.ProviderId);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.Flush();
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
