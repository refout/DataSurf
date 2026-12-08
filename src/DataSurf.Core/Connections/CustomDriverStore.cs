using System.Text.Json;

namespace DataSurf.Core.Connections;

/// <summary>
/// 自定义驱动的落盘文件（drivers.json）。读取一律走 JsonDocument，NativeAOT 下不靠反射装配；
/// 同名 id 保存即覆盖，删除按 id 精确命中。
/// </summary>
public sealed class CustomDriverStore
{
    private readonly string _path;

    /// <summary>以指定 JSON 文件路径构造自定义驱动存储。</summary>
    /// <param name="path">驱动 JSON 文件路径。</param>
    public CustomDriverStore(string path) => _path = path;

    /// <summary>用户数据目录下默认的自定义驱动存储实例。</summary>
    public static CustomDriverStore Default { get; } = new(
        Path.Combine(ConnectionStore.DefaultDirectory(), "drivers.json"));

    /// <summary>读取全部已保存自定义驱动；文件缺失或损坏时返回空列表。</summary>
    /// <returns>自定义驱动列表。</returns>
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

    /// <summary>已保存自定义驱动的条数。</summary>
    public int Count => List().Count;

    /// <summary>按 id 或名称（不区分大小写）查找一条自定义驱动。</summary>
    /// <param name="nameOrId">驱动 id 或显示名称。</param>
    /// <returns>命中的驱动；未找到时为 null。</returns>
    public CustomDriver? Find(string nameOrId) =>
        List().FirstOrDefault(driver => driver.Id.Equals(nameOrId, StringComparison.OrdinalIgnoreCase))
        ?? List().FirstOrDefault(driver => driver.Name.Equals(nameOrId, StringComparison.OrdinalIgnoreCase));

    /// <summary>新增或覆盖一条自定义驱动；同 id 的既有驱动被替换，id 为空时分配新 id。</summary>
    /// <param name="driver">要保存的自定义驱动。</param>
    /// <returns>落盘后的自定义驱动（含分配到的 id）。</returns>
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

    /// <summary>按 id 删除自定义驱动。</summary>
    /// <param name="id">要删除的驱动 id。</param>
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

    /// <summary>生成一个新的驱动 id（带 drv- 前缀）。</summary>
    /// <returns>全局唯一的驱动 id 字符串。</returns>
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
