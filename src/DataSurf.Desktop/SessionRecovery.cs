using System.Text.Json;

namespace DataSurf.Desktop;

/// <summary>一次未保存查询的快照：正文、来源文件、上次保存的正文与光标位置。</summary>
internal sealed record RecoverySnapshot(string Title, string Text, string? FilePath, string SavedText, int Caret);

/// <summary>
/// 恢复日志：只保留最近一次未保存的查询页，退出或定时覆盖写。
/// 位置在 %APPDATA%\DataSurf\recovery\last-query.json，和偏好同一层。
/// </summary>
internal static class SessionRecovery
{
    private static string Folder => Path.Combine(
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

            return JsonSerializer.Deserialize<RecoverySnapshot>(File.ReadAllText(FilePath));
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            // 恢复日志坏了就当没有，不影响启动
            return null;
        }
    }

    public static void Save(RecoverySnapshot snapshot)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(snapshot));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // 写不进去只影响下一次恢复，不打断编辑
        }
    }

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
        }
    }
}
