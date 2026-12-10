using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DataSurf.Core.History;

/// <summary>一条版本记录：只带元信息，正文按需读。</summary>
public sealed record FileVersionInfo(string Id, DateTimeOffset SavedAt, int LineCount, int Added, int Removed);

/// <summary>
/// 文件级本地历史：每个文件一个目录，每次保存留一份快照。
/// 保留最近 50 份或 30 天，超过 5 MB 的文件只留 10 份。
/// </summary>
public sealed class FileHistoryStore
{
    /// <summary>普通文件每个保留的快照份数上限。</summary>
    public const int Limit = 50;

    /// <summary>超大文件每个保留的快照份数上限。</summary>
    public const int LargeFileLimit = 10;

    /// <summary>判定为超大文件的字节阈值，超过后按 <see cref="LargeFileLimit"/> 留份。</summary>
    public const long LargeFileBytes = 5 * 1024 * 1024;

    /// <summary>快照最长保留期限，超期后最旧版本先被淘汰。</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    private readonly string _root;

    /// <summary>用指定快照根目录初始化存储。</summary>
    /// <param name="root">各文件快照目录的父目录。</param>
    public FileHistoryStore(string root)
    {
        _root = root;
    }

    /// <summary>默认落在 %APPDATA%\DataSurf\file-history，和连接、历史同一层。</summary>
    public static FileHistoryStore CreateDefault()
    {
        var basePath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "file-history");
        return new FileHistoryStore(basePath);
    }

    /// <summary>写入失败不阻断保存，错误留给界面提示一次。</summary>
    public string? LastWriteError { get; private set; }

    /// <summary>留一份快照；内容为空或写失败都只是记下原因。</summary>
    public bool Snapshot(string filePath, string content, DateTimeOffset now)
    {
        LastWriteError = null;
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        try
        {
            var folder = FolderFor(filePath);
            Directory.CreateDirectory(folder);
            var id = now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            var path = System.IO.Path.Combine(folder, id + ".json");
            if (File.Exists(path))
            {
                id += "-" + Guid.NewGuid().ToString("N")[..4];
                path = System.IO.Path.Combine(folder, id + ".json");
            }

            using (var stream = File.Create(path))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
            {
                writer.WriteStartObject();
                writer.WriteString("path", filePath);
                writer.WriteString("savedAt", now.ToString("O", CultureInfo.InvariantCulture));
                writer.WriteNumber("bytes", Encoding.UTF8.GetByteCount(content));
                writer.WriteString("content", content);
                writer.WriteEndObject();
                writer.Flush();
            }

            Prune(filePath, now);
            return true;
        }
        catch (IOException ex)
        {
            LastWriteError = ex.Message;
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            LastWriteError = ex.Message;
            return false;
        }
    }

    /// <summary>按时间倒序列出版本，摘要带行数与相对上一版的增删行数。</summary>
    public IReadOnlyList<FileVersionInfo> List(string filePath)
    {
        var folder = FolderFor(filePath);
        if (!Directory.Exists(folder))
        {
            return Array.Empty<FileVersionInfo>();
        }

        var items = new List<(string Id, DateTimeOffset SavedAt, string Content)>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
        {
            var entry = Load(path);
            if (entry is null)
            {
                continue;
            }

            items.Add((System.IO.Path.GetFileNameWithoutExtension(path), entry.Value.SavedAt, entry.Value.Content));
        }

        items.Sort(static (a, b) => b.SavedAt.CompareTo(a.SavedAt));

        var result = new List<FileVersionInfo>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var current = items[i];
            var lines = CountLines(current.Content);
            var added = 0;
            var removed = 0;
            if (i + 1 < items.Count)
            {
                var diff = LineDiff.Compare(items[i + 1].Content, current.Content);
                added = diff.Count(static row => row.Kind == DiffKind.Added);
                removed = diff.Count(static row => row.Kind == DiffKind.Removed);
            }
            else
            {
                added = lines;
            }

            result.Add(new FileVersionInfo(current.Id, current.SavedAt, lines, added, removed));
        }

        return result;
    }

    /// <summary>取某一版正文；文件不见了返回 null。</summary>
    public string? Read(string filePath, string id)
    {
        var path = System.IO.Path.Combine(FolderFor(filePath), id + ".json");
        return File.Exists(path) ? Load(path)?.Content : null;
    }

    /// <summary>淘汰：按条数上限与 30 天期限，最旧的先走。</summary>
    public void Prune(string filePath, DateTimeOffset now)
    {
        var folder = FolderFor(filePath);
        if (!Directory.Exists(folder))
        {
            return;
        }

        var entries = new List<(string Path, DateTimeOffset SavedAt)>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
        {
            var entry = Load(path);
            if (entry is null)
            {
                File.Delete(path);
                continue;
            }

            entries.Add((path, entry.Value.SavedAt));
        }

        entries.Sort(static (a, b) => b.SavedAt.CompareTo(a.SavedAt));
        var limit = entries.Count > 0 && new FileInfo(entries[0].Path).Length > LargeFileBytes
            ? LargeFileLimit
            : Limit;

        for (var i = 0; i < entries.Count; i++)
        {
            var expired = now - entries[i].SavedAt > MaxAge;
            if (i < limit && !expired)
            {
                continue;
            }

            try
            {
                File.Delete(entries[i].Path);
            }
            catch (IOException)
            {
                // 删不掉就留到下次，不打断列表
            }
        }
    }

    /// <summary>清除指定文件的全部本地历史快照；快照目录一并删除。</summary>
    public void Clear(string filePath)
    {
        var folder = FolderFor(filePath);
        if (!Directory.Exists(folder))
        {
            return;
        }

        Directory.Delete(folder, recursive: true);
    }

    /// <summary>行数按编辑器的口径：末尾换行不算多一行。</summary>
    private static int CountLines(string content)
    {
        if (content.Length == 0)
        {
            return 0;
        }

        var lines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Length;
        return content.EndsWith('\n') ? lines - 1 : lines;
    }

    private (DateTimeOffset SavedAt, string Content)? Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (!root.TryGetProperty("savedAt", out var saved)
                || !root.TryGetProperty("content", out var content)
                || !DateTimeOffset.TryParse(saved.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at))
            {
                return null;
            }

            return (at, content.GetString() ?? string.Empty);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>路径哈希成目录名，避免路径里的非法字符。</summary>
    private string FolderFor(string filePath)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(filePath.ToUpperInvariant()));
        return System.IO.Path.Combine(_root, Convert.ToHexString(hash)[..16].ToLowerInvariant());
    }
}
