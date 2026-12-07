using System.Text.Json;
using DataSurf.Core.Connections;

namespace DataSurf.Core.History;

/// <summary>
/// 一条执行记录。语句原文照存，不做脱敏——规则覆盖不全反而误导。
/// </summary>
public sealed record HistoryEntry(
    string Id,
    DateTimeOffset At,
    string Connection,
    string Provider,
    string Sql,
    bool Succeeded,
    string? Error,
    long DurationMs,
    int Rows)
{
    public static HistoryEntry Success(
        string connection,
        string provider,
        string sql,
        TimeSpan duration,
        int rows) =>
        new(
            Guid.NewGuid().ToString("n"),
            DateTimeOffset.Now,
            connection,
            provider,
            sql,
            true,
            null,
            (long)duration.TotalMilliseconds,
            rows);

    public static HistoryEntry Failure(
        string connection,
        string provider,
        string sql,
        TimeSpan duration,
        string error) =>
        new(
            Guid.NewGuid().ToString("n"),
            DateTimeOffset.Now,
            connection,
            provider,
            sql,
            false,
            error,
            (long)duration.TotalMilliseconds,
            0);
}

/// <summary>
/// 查询历史：新的在前，按条数上限淘汰最旧的。落盘失败不影响执行，只在 <see cref="LastWriteError"/> 留痕。
/// </summary>
public sealed class QueryHistoryStore
{
    public const int DefaultLimit = 200;

    private readonly object _gate = new();
    private readonly string? _path;
    private readonly List<HistoryEntry> _entries = new();

    public QueryHistoryStore(string? path, int limit = DefaultLimit)
    {
        _path = path;
        Limit = Math.Max(1, limit);
        Load();
    }

    public static QueryHistoryStore Default { get; } =
        new(Path.Combine(ConnectionStore.DefaultDirectory(), "history.json"));

    /// <summary>关闭后不再新增，既有记录仍可查看。</summary>
    public bool Enabled { get; set; } = true;

    public int Limit { get; }

    /// <summary>最近一次落盘失败的原因；成功写入后清空。</summary>
    public string? LastWriteError { get; private set; }

    public string? FilePath => _path;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    public IReadOnlyList<HistoryEntry> Snapshot()
    {
        lock (_gate)
        {
            return _entries.ToArray();
        }
    }

    public void Add(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_gate)
        {
            if (!Enabled)
            {
                return;
            }

            _entries.Insert(0, entry);
            if (_entries.Count > Limit)
            {
                _entries.RemoveRange(Limit, _entries.Count - Limit);
            }

            SaveUnlocked();
        }
    }

    /// <summary>按连接、成功与否、文本子串过滤；三个条件都为 null 时返回全部。</summary>
    public IReadOnlyList<HistoryEntry> Query(string? connection = null, bool? succeeded = null, string? text = null)
    {
        lock (_gate)
        {
            IEnumerable<HistoryEntry> items = _entries;
            if (!string.IsNullOrWhiteSpace(connection))
            {
                items = items.Where(e => string.Equals(e.Connection, connection, StringComparison.OrdinalIgnoreCase));
            }

            if (succeeded is { } ok)
            {
                items = items.Where(e => e.Succeeded == ok);
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                items = items.Where(
                    e => e.Sql.Contains(text, StringComparison.OrdinalIgnoreCase)
                         || e.Connection.Contains(text, StringComparison.OrdinalIgnoreCase));
            }

            return items.ToArray();
        }
    }

    public bool Remove(string id)
    {
        lock (_gate)
        {
            var removed = _entries.RemoveAll(e => e.Id == id) > 0;
            if (removed)
            {
                SaveUnlocked();
            }

            return removed;
        }
    }

    /// <summary>清空；给了时间点就只删早于该时间点的记录。</summary>
    public int Clear(DateTimeOffset? before = null)
    {
        lock (_gate)
        {
            var removed = before is { } cutoff
                ? _entries.RemoveAll(e => e.At < cutoff)
                : _entries.RemoveAll(static _ => true);

            if (removed > 0)
            {
                SaveUnlocked();
            }

            return removed;
        }
    }

    private void Load()
    {
        if (string.IsNullOrWhiteSpace(_path) || !File.Exists(_path))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var item in document.RootElement.EnumerateArray())
            {
                var entry = ReadEntry(item);
                if (entry is not null)
                {
                    _entries.Add(entry);
                }
            }

            if (_entries.Count > Limit)
            {
                _entries.RemoveRange(Limit, _entries.Count - Limit);
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 历史文件损坏时从空列表开始，不阻断启动
            LastWriteError = ex.Message;
        }
    }

    private static HistoryEntry? ReadEntry(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || ReadString(item, "id") is not { } id
            || ReadString(item, "sql") is not { } sql)
        {
            return null;
        }

        return new HistoryEntry(
            id,
            item.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.String && at.TryGetDateTimeOffset(out var parsed)
                ? parsed
                : DateTimeOffset.MinValue,
            ReadString(item, "connection") ?? string.Empty,
            ReadString(item, "provider") ?? string.Empty,
            sql,
            item.TryGetProperty("succeeded", out var ok) && ok.ValueKind == JsonValueKind.True,
            ReadString(item, "error"),
            ReadLong(item, "durationMs"),
            (int)ReadLong(item, "rows"));
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long ReadLong(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
            ? number
            : 0;

    private void SaveUnlocked()
    {
        if (string.IsNullOrWhiteSpace(_path))
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temp = _path + ".tmp";
            using (var stream = File.Create(temp))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartArray();
                foreach (var entry in _entries)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", entry.Id);
                    writer.WriteString("at", entry.At);
                    writer.WriteString("connection", entry.Connection);
                    writer.WriteString("provider", entry.Provider);
                    writer.WriteString("sql", entry.Sql);
                    writer.WriteBoolean("succeeded", entry.Succeeded);
                    if (entry.Error is null)
                    {
                        writer.WriteNull("error");
                    }
                    else
                    {
                        writer.WriteString("error", entry.Error);
                    }

                    writer.WriteNumber("durationMs", entry.DurationMs);
                    writer.WriteNumber("rows", entry.Rows);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            File.Move(temp, _path, overwrite: true);
            LastWriteError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastWriteError = ex.Message;
        }
    }
}
