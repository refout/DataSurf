using System.Text;

namespace DataSurf.Core.Diagnostics;

/// <summary>
/// 崩溃留证：未处理异常写一份最小转储到 %APPDATA%\DataSurf\crash，下次启动提示导出诊断包。
/// 只写异常类型、消息与栈，不把语句原文带出去。
/// </summary>
public static class CrashReporter
{
    private static int _hooked;
    private static string? _testRootOverride;

    /// <summary>仅供测试覆盖崩溃转储所在的数据目录；生产环境保持 <see langword="null"/>，路径解析行为不变。</summary>
    internal static string? TestRootOverride
    {
        get => _testRootOverride;
        set => _testRootOverride = value;
    }

    /// <summary>崩溃转储文件所在目录。</summary>
    public static string Folder => Path.Combine(ConnectionStoreFolder, "crash");

    private static string ConnectionStoreFolder => _testRootOverride is { Length: > 0 } root
        ? root
        : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf");

    /// <summary>
    /// 挂接未处理异常与未观察到的任务异常回调；重复调用不会重复挂接。
    /// </summary>
    /// <param name="launchMode">本次启动模式，写入转储便于区分常规启动与自检等场景。</param>
    public static void Hook(string launchMode)
    {
        if (Interlocked.Exchange(ref _hooked, 1) == 1)
        {
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error)
            {
                Write(launchMode, error);
            }
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write(launchMode, e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>上次启动是否留下过转储；有就返回文件列表，界面据此提示。</summary>
    public static IReadOnlyList<string> PendingDumps()
    {
        try
        {
            return Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, "crash-*.txt").OrderByDescending(static path => path).ToArray()
                : Array.Empty<string>();
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// 把异常类型、消息与调用栈写成一份转储；目录不可写时静默放弃，不再向外抛异常。
    /// </summary>
    /// <param name="launchMode">本次启动模式。</param>
    /// <param name="error">触发留证的异常。</param>
    public static void Write(string launchMode, Exception error)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
            var builder = new StringBuilder();
            builder.AppendLine("version=" + AppInfo.Version);
            builder.AppendLine("symbols=" + AppInfo.SymbolsId);
            builder.AppendLine("launchMode=" + launchMode);
            builder.AppendLine("at=" + DateTimeOffset.Now.ToString("O"));
            builder.AppendLine("type=" + error.GetType().FullName);
            builder.AppendLine("message=" + error.Message.ReplaceLineEndings(" "));
            builder.AppendLine();
            builder.AppendLine(error.StackTrace ?? "(无栈)");
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
        }
        catch (IOException)
        {
            // 写不进去也不能再抛，否则崩溃处理本身又崩
        }
        catch (UnauthorizedAccessException)
        {
            // 转储目录无权限写入时同样不再抛，避免崩溃处理本身二次崩溃；本次不留转储文件
        }
    }
}
