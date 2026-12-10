using System.Text.Json;
using DataSurf.Core.Connections;

namespace DataSurf.Core.History;

/// <summary>编辑器本地历史快照：时间戳 + 原文内容，按文档来源分组。</summary>
public sealed record EditorHistoryEntry(string Id, DateTimeOffset At, string Source, string Content);

/// <summary>
/// SQL 编辑器本地历史：每次保存 / 执行留一份快照，落盘持久化、重启后回读。
/// 同一来源连续两次内容相同则不重复留痕；按来源条数上限淘汰最旧快照。
/// </summary>
public sealed class EditorHistoryStore
{
    /// <summary>每个文档来源默认保留的快照条数，超出后淘汰最旧快照。</summary>
    public const int DefaultLimitPerSource = 50;

    private readonly object _gate = new();
    private readonly string? _path;
    private readonly List<EditorHistoryEntry> _entries = new();
    private readonly int _limitPerSource;

    /// <summary>从指定持久化文件载入历史；路径为空时只在内存中保留。</summary>
    /// <param name="path">历史 JSON 文件路径，可为空。</param>
    /// <param name="limitPerSource">每个来源保留条数，小于 1 时按 1 处理。</param>
    public EditorHistoryStore(string? path, int limitPerSource = DefaultLimitPerSource)
    {
        _path = path;
        _limitPerSource = Math.Max(1, limitPerSource);
        Load();
    }

    /// <summary>按默认目录初始化的单例历史存储。</summary>
    public static EditorHistoryStore Default { get; } =
        new(Path.Combine(ConnectionStore.DefaultDirectory(), "editor-history.json"));

    /// <summary>持久化文件路径；内存模式下为空。</summary>
    public string? FilePath => _path;

    /// <summary>指定来源的快照，新的在前。</summary>
    public IReadOnlyList<EditorHistoryEntry> List(string source)
    {
        lock (_gate)
        {
            return _entries
                .Where(entry => entry.Source.Equals(source, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
    }

    /// <summary>留一份快照；内容与最新一份相同时跳过。</summary>
    public void Snapshot(string source, string content)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrEmpty(content))
        {
            return;
        }

        lock (_gate)
        {
            var latest = _entries.FirstOrDefault(
                entry => entry.Source.Equals(source, StringComparison.OrdinalIgnoreCase));
            if (latest is not null && latest.Content == content)
            {
                return;
            }

            _entries.Insert(0, new EditorHistoryEntry(
                Guid.NewGuid().ToString("n"),
                DateTimeOffset.Now,
                source,
                content));

            TrimUnlocked(source);
            SaveUnlocked();
        }
    }

    /// <summary>按 id 读取某份快照内容；找不到返回 <see langword="null"/>。</summary>
    public string? Read(string source, string id)
    {
        lock (_gate)
        {
            var match = _entries.FirstOrDefault(
                entry => entry.Id == id
                    && entry.Source.Equals(source, StringComparison.OrdinalIgnoreCase));
            return match?.Content;
        }
    }

    private void TrimUnlocked(string source)
    {
        var group = _entries
            .Where(entry => entry.Source.Equals(source, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (group.Count <= _limitPerSource)
        {
            return;
        }

        foreach (var stale in group.Skip(_limitPerSource))
        {
            _entries.Remove(stale);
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
                if (item.ValueKind != JsonValueKind.Object
                    || ReadString(item, "id") is not { } id
                    || ReadString(item, "source") is not { } source)
                {
                    continue;
                }

                var at = item.TryGetProperty("at", out var atValue)
                    && atValue.ValueKind == JsonValueKind.String
                    && atValue.TryGetDateTimeOffset(out var parsed)
                    ? parsed
                    : DateTimeOffset.MinValue;
                var content = ReadString(item, "content") ?? string.Empty;
                _entries.Add(new EditorHistoryEntry(id, at, source, content));
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 历史文件损坏时从空列表开始，不阻断启动
            LastWriteError = ex.Message;
        }
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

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
                    writer.WriteString("source", entry.Source);
                    writer.WriteString("content", entry.Content);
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

    /// <summary>最近一次落盘失败的原因；成功写入后清空。</summary>
    public string? LastWriteError { get; private set; }
}
