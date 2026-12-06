using System.Text.Json;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Bookmarks;

/// <summary>一条编号 / 字母书签槽位：光标行、列与用户描述。</summary>
public sealed record BookmarkSlotEntry(int Line, int Column, string Description)
{
    /// <summary>描述为空时返回空串，避免界面拿到 null。</summary>
    public string DescriptionOrEmpty => Description ?? string.Empty;
}

/// <summary>
/// 书签槽位落盘：按文档键分组保存 0 与 C–Z 槽位的行、列与描述，
/// JSON 写在用户配置目录（%APPDATA%\DataSurf\bookmarks.json），跨进程重启有效。
/// 读写失败不抛断界面：损坏文件按空集合处理，写入错误留给调用方留痕。
/// </summary>
public sealed class BookmarkSlotStore
{
    private readonly string? _path;
    private readonly Dictionary<string, Dictionary<string, BookmarkSlotEntry>> _byDocument = new(StringComparer.Ordinal);

    /// <summary>默认实例：与连接、历史同一配置目录。</summary>
    public static BookmarkSlotStore Default { get; } =
        new(Path.Combine(ConnectionStore.DefaultDirectory(), "bookmarks.json"));

    /// <summary>测试可传入临时路径；传 null 则只在内存里维护。</summary>
    public BookmarkSlotStore(string? path)
    {
        _path = path;
        Load();
    }

    /// <summary>取某文档的全部槽位；没有则返回空字典。</summary>
    public IReadOnlyDictionary<string, BookmarkSlotEntry> ForDocument(string documentKey)
    {
        if (_byDocument.TryGetValue(documentKey, out var slots))
        {
            return slots;
        }

        return new Dictionary<string, BookmarkSlotEntry>(StringComparer.Ordinal);
    }

    /// <summary>读取指定文档的指定槽位；不存在返回 <see langword="false"/>。</summary>
    public bool TryGet(string documentKey, string slot, out BookmarkSlotEntry entry)
    {
        if (_byDocument.TryGetValue(documentKey, out var slots)
            && slots.TryGetValue(slot, out var found))
        {
            entry = found;
            return true;
        }

        entry = new BookmarkSlotEntry(0, 0, string.Empty);
        return false;
    }

    /// <summary>写入（或覆盖）一个槽位；行号必须为正。</summary>
    public void Set(string documentKey, string slot, int line, int column, string description)
    {
        if (string.IsNullOrEmpty(documentKey) || string.IsNullOrEmpty(slot) || line <= 0)
        {
            return;
        }

        if (!_byDocument.TryGetValue(documentKey, out var slots))
        {
            slots = new Dictionary<string, BookmarkSlotEntry>(StringComparer.Ordinal);
            _byDocument[documentKey] = slots;
        }

        slots[slot] = new BookmarkSlotEntry(line, Math.Max(1, column), description ?? string.Empty);
        Save();
    }

    /// <summary>移除指定槽位；不存在也视为成功。</summary>
    public void Remove(string documentKey, string slot)
    {
        if (_byDocument.TryGetValue(documentKey, out var slots) && slots.Remove(slot))
        {
            Save();
        }
    }

    /// <summary>移除某文档里落在给定行上的全部槽位（整行书签被清掉时用）。</summary>
    public void RemoveLine(string documentKey, int line)
    {
        if (!_byDocument.TryGetValue(documentKey, out var slots))
        {
            return;
        }

        var stale = slots.Where(pair => pair.Value.Line == line).Select(static pair => pair.Key).ToList();
        foreach (var key in stale)
        {
            slots.Remove(key);
        }

        if (stale.Count > 0)
        {
            Save();
        }
    }

    private void Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            foreach (var docProperty in document.RootElement.EnumerateObject())
            {
                if (docProperty.Value.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                var slots = new Dictionary<string, BookmarkSlotEntry>(StringComparer.Ordinal);
                foreach (var item in docProperty.Value.EnumerateArray())
                {
                    if (!item.TryGetProperty("slot", out var slotElement)
                        || slotElement.ValueKind != JsonValueKind.String
                        || !item.TryGetProperty("line", out var lineElement)
                        || lineElement.ValueKind != JsonValueKind.Number)
                    {
                        continue;
                    }

                    var column = item.TryGetProperty("column", out var columnElement)
                                 && columnElement.ValueKind == JsonValueKind.Number
                        ? columnElement.GetInt32()
                        : 1;
                    var description = item.TryGetProperty("description", out var descElement)
                                       && descElement.ValueKind == JsonValueKind.String
                        ? descElement.GetString() ?? string.Empty
                        : string.Empty;
                    slots[slotElement.GetString() ?? string.Empty] =
                        new BookmarkSlotEntry(lineElement.GetInt32(), column, description);
                }

                _byDocument[docProperty.Name] = slots;
            }
        }
        catch (JsonException)
        {
            // 损坏文件按空集合处理，不拖垮启动
        }
        catch (IOException)
        {
            // 读不到就当没有历史槽位
        }
    }

    private void Save()
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using var stream = File.Create(_path);
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            writer.WriteStartObject();
            foreach (var (documentKey, slots) in _byDocument)
            {
                writer.WriteStartArray(documentKey);
                foreach (var (slot, entry) in slots.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
                {
                    writer.WriteStartObject();
                    writer.WriteString("slot", slot);
                    writer.WriteNumber("line", entry.Line);
                    writer.WriteNumber("column", entry.Column);
                    writer.WriteString("description", entry.DescriptionOrEmpty);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
            writer.Flush();
        }
        catch (IOException)
        {
            // 落盘失败不打断界面动作，下次变更再试
        }
        catch (UnauthorizedAccessException)
        {
            // 配置目录不可写时只保留内存态
        }
    }
}
