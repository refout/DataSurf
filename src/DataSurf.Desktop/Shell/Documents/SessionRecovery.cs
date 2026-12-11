using System.Text.Json;

namespace DataSurf.Desktop.Shell.Documents;
/// <summary>一次未保存查询的快照：正文、来源文件、上次保存的正文与光标位置。</summary>
internal sealed record RecoverySnapshot(string Title, string Text, string? FilePath, string SavedText, int Caret);

/// <summary>
/// 恢复日志：只保留最近一次未保存的查询页，退出或定时覆盖写。
/// 位置在 %APPDATA%\DataSurf\recovery\last-query.json，和偏好同一层。
/// 手写 JSON：AOT 下反射序列化不可用，也不值得为一条记录引入源生成上下文。
/// </summary>
internal static class SessionRecovery
{
    private static string? _testRootOverride;

    /// <summary>仅供测试覆盖恢复日志所在的数据目录；生产环境保持 <see langword="null"/>，路径解析行为不变。</summary>
    internal static string? TestRootOverride
    {
        get => _testRootOverride;
        set => _testRootOverride = value;
    }

    private static string Folder => _testRootOverride is { Length: > 0 } root
        ? Path.Combine(root, "recovery")
        : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "recovery");

    private static string FilePath => Path.Combine(Folder, "last-query.json");

    public static bool Exists => File.Exists(FilePath);

    public static RecoverySnapshot? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(FilePath));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var text = ReadString(root, "Text");
            if (text is null)
            {
                return null;
            }

            return new RecoverySnapshot(
                ReadString(root, "Title") ?? "查询",
                text,
                ReadString(root, "FilePath"),
                ReadString(root, "SavedText") ?? string.Empty,
                root.TryGetProperty("Caret", out var caret) && caret.TryGetInt32(out var position) ? position : 0);
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            // 恢复日志坏了就当没有，不影响启动
            return null;
        }
    }

    /// <summary>覆盖写入最近一次未保存查询的快照；写失败不打断编辑。</summary>
    /// <param name="snapshot">要保存的快照。</param>
    public static void Save(RecoverySnapshot snapshot)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            using var stream = File.Create(FilePath);
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            writer.WriteStartObject();
            writer.WriteString("Title", snapshot.Title);
            writer.WriteString("Text", snapshot.Text);
            if (snapshot.FilePath is { Length: > 0 } path)
            {
                writer.WriteString("FilePath", path);
            }

            writer.WriteString("SavedText", snapshot.SavedText);
            writer.WriteNumber("Caret", snapshot.Caret);
            writer.WriteEndObject();
            writer.Flush();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // 写不进去只影响下一次恢复，不打断编辑
        }
    }

    /// <summary>删除恢复日志；删不掉留给下次覆盖。</summary>
    public static void Clear()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // 删不掉也只是一条过期日志，下次会被覆盖
        }
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
