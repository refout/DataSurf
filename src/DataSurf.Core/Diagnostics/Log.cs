using System.Text;
using System.Text.RegularExpressions;

namespace DataSurf.Core.Diagnostics;

/// <summary>日志严重级别，数值越小越详细；低于 <see cref="Log.MinLevel"/> 的记录不落盘。</summary>
public enum LogLevel
{
    /// <summary>排错用的细粒度事件，默认级别下被过滤。</summary>
    Debug,

    /// <summary>常规运行事件，默认落盘级别。</summary>
    Info,

    /// <summary>不影响主流程但需要留意的异常情况。</summary>
    Warn,

    /// <summary>出错或失败事件。</summary>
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
    private static string? _testRootOverride;

    /// <summary>仅供测试覆盖日志所在的数据目录；生产环境保持 <see langword="null"/>，路径解析行为不变。</summary>
    internal static string? TestRootOverride
    {
        get => _testRootOverride;
        set
        {
            _testRootOverride = value;
            _folder = null;
        }
    }

    /// <summary>低于这个级别的日志不落盘；默认 Info，设置页可调到 Debug。</summary>
    public static LogLevel MinLevel { get; set; } = LogLevel.Info;

    /// <summary>按名称设置级别，认不出就当 Info。</summary>
    public static void SetLevel(string level) =>
        MinLevel = level.Trim().ToLowerInvariant() switch
        {
            "debug" => LogLevel.Debug,
            "warn" or "warning" => LogLevel.Warn,
            "error" => LogLevel.Error,
            _ => LogLevel.Info,
        };

    /// <summary>按天落盘的日志目录；首次访问时创建。</summary>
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
            // 旧日志文件无权限删除时留着，不影响启动与后续新日志写入
        }
    }

    /// <summary>记录一条常规运行事件。</summary>
    /// <param name="module">产生事件的模块名。</param>
    /// <param name="event">事件标识。</param>
    /// <param name="elapsedMs">耗时（毫秒），为 0 时不写耗时字段。</param>
    /// <param name="detail">附加细节，落盘前会做密码类脱敏。</param>
    public static void Info(string module, string @event, double elapsedMs = 0, string? detail = null) =>
        Write(LogLevel.Info, module, @event, elapsedMs, detail);

    /// <summary>只排错时用的细粒度事件，默认级别下不落盘。</summary>
    public static void Debug(string module, string @event, double elapsedMs = 0, string? detail = null) =>
        Write(LogLevel.Debug, module, @event, elapsedMs, detail);

    /// <summary>记录一条需要留意但主流程未中断的告警。</summary>
    /// <param name="module">产生告警的模块名。</param>
    /// <param name="event">事件标识。</param>
    /// <param name="detail">附加细节，落盘前会做密码类脱敏。</param>
    public static void Warn(string module, string @event, string? detail = null) =>
        Write(LogLevel.Warn, module, @event, 0, detail);

    /// <summary>记录一条出错事件，细节取异常类型名与消息。</summary>
    /// <param name="module">出错的模块名。</param>
    /// <param name="event">事件标识。</param>
    /// <param name="error">触发记录的异常。</param>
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

    private static readonly Regex SecretAssignment = new(
        @"(?i)(password|pwd|secret|token)\s*=\s*[^;\s,]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static void Write(LogLevel level, string module, string @event, double elapsedMs, string? detail)
    {
        if (level < MinLevel)
        {
            return;
        }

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
                line.Append(" detail=").Append(Redact(detail).ReplaceLineEndings(" "));
            }

            lock (Gate)
            {
                File.AppendAllText(CurrentFile(), line.AppendLine().ToString(), Encoding.UTF8);
            }
        }
        catch (IOException)
        {
            System.Diagnostics.Debug.WriteLine("log write failed");
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>把日志细节里的密码类赋值片段换成掩码；异常消息可能顺带带出连接串，统一在落盘前脱敏。</summary>
    private static string Redact(string detail) => SecretAssignment.Replace(detail, "$1=***");

    private static string CurrentFile() =>
        Path.Combine(Folder, "datasurf-" + DateTime.Now.ToString("yyyyMMdd") + ".log");

    private static string EnsureFolder()
    {
        var folder = _testRootOverride is { Length: > 0 } root
            ? Path.Combine(root, "logs")
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DataSurf",
                "logs");
        Directory.CreateDirectory(folder);
        return folder;
    }
}
