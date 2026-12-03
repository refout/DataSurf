using System.Diagnostics;
using System.Text;

namespace DataSurf.Core.Diagnostics;

public enum LogLevel
{
    Info,
    Warn,
    Error,
}

/// <summary>
/// 按天分文件的本地日志：只写事件、模块、耗时和错误类型，不写语句原文与结果值。
/// 启动时清掉 7 天前的文件，方便出问题时直接打包带走。
/// </summary>
public static class Log
{
    private const int RetainDays = 7;
    private static readonly object Gate = new();
    private static string? _folder;

    public static string Folder => _folder ??= EnsureFolder();

    /// <summary>清过期文件；程序启动时调一次。</summary>
    public static void Initialize()
    {
        try
        {
            var folder = Folder;
            var cutoff = DateTime.Now.Date.AddDays(-RetainDays);
            foreach (var path in Directory.EnumerateFiles(folder, "datasurf-*.log"))
            {
                var name = Path.GetFileNameWithoutExtension(path);
                if (name.Length == "datasurf-yyyyMMdd".Length
                    && DateTime.TryParseExact(name["datasurf-".Length..], "yyyyMMdd", null, default, out var day)
                    && day < cutoff)
                {
                    File.Delete(path);
                }
            }
        }
        catch (IOException)
        {
            // 删不掉就留着，不影响启动
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static void Info(string module, string @event, double elapsedMs = 0, string? detail = null) =>
        Write(LogLevel.Info, module, @event, elapsedMs, detail);

    public static void Warn(string module, string @event, string? detail = null) =>
        Write(LogLevel.Warn, module, @event, 0, detail);

    public static void Error(string module, string @event, Exception error) =>
        Write(LogLevel.Error, module, @event, 0, error.GetType().Name + ": " + error.Message);

    /// <summary>最近的日志行，诊断包取尾部 200 条用。</summary>
    public static IReadOnlyList<string> Recent(int maxLines = 200)
    {
        var path = CurrentFile();
        if (!File.Exists(path))
        {
            return Array.Empty<string>();
        }

        try
        {
            var lines = File.ReadAllLines(path);
            return lines.Length <= maxLines ? lines : lines[^maxLines..];
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
    }

    private static void Write(LogLevel level, string module, string @event, double elapsedMs, string? detail)
    {
        try
        {
            var line = new StringBuilder()
                .Append(DateTimeOffset.Now.ToString("O")).Append(' ')
                .Append(level.ToString().ToUpperInvariant()).Append(' ')
                .Append(module).Append(' ')
                .Append(@event);

            if (elapsedMs > 0)
            {
                line.Append(" elapsed=").Append(elapsedMs.ToString("F1")).Append("ms");
            }

            if (detail is { Length: > 0 })
            {
                line.Append(" detail=").Append(detail.ReplaceLineEndings(" "));
            }

            lock (Gate)
            {
                File.AppendAllText(CurrentFile(), line.AppendLine().ToString(), Encoding.UTF8);
            }
        }
        catch (IOException)
        {
            Debug.WriteLine("log write failed");
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string CurrentFile() =>
        Path.Combine(Folder, "datasurf-" + DateTime.Now.ToString("yyyyMMdd") + ".log");

    private static string EnsureFolder()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "logs");
        Directory.CreateDirectory(folder);
        return folder;
    }
}
