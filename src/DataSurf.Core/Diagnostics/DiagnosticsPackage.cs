using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using DataSurf.Core.Connections;
using DataSurf.Core.History;

namespace DataSurf.Core.Diagnostics;

/// <summary>诊断包要放哪些部分；界面按这个清单让用户逐项勾选。</summary>
public sealed record DiagnosticsOptions(
    bool IncludeLogs = true,
    bool IncludeConnections = true,
    bool IncludeSettings = true,
    bool IncludeLocalStore = true,
    bool IncludeStatements = false);

/// <summary>导出结果：包里实际写了什么、多大，界面照着显示。</summary>
public sealed record DiagnosticsResult(string Path, IReadOnlyList<string> Items, long Bytes);

/// <summary>
/// 诊断包：版本、平台、启动模式、最近日志、去密连接配置、本地库结构版本与符号标识。
/// 默认不含语句原文与结果值；语句只有用户显式勾选才附最近 20 条。
/// </summary>
public static class DiagnosticsPackage
{
    /// <summary>本地数据模型版本；落盘格式变一次加一。</summary>
    public const int LocalStoreVersion = 1;

    /// <summary>仅供测试覆盖打包暂存目录所在根；生产环境保持 <see langword="null"/>，路径解析行为不变。</summary>
    internal static string? TestTempRootOverride { get; set; }

    /// <summary>
    /// 按勾选范围收集环境、日志、连接、设置与本地库结构，打成 zip 诊断包；默认不含语句原文。
    /// </summary>
    /// <param name="targetPath">输出 zip 的完整路径。</param>
    /// <param name="options">要纳入诊断包的部分清单。</param>
    /// <param name="launchMode">本次启动模式。</param>
    /// <param name="statements">要附加的语句文本；为空且勾选语句时，取最近 20 条历史语句。</param>
    /// <returns>导出结果，含包路径、写入条目清单与字节数。</returns>
    public static DiagnosticsResult Export(
        string targetPath,
        DiagnosticsOptions options,
        string launchMode,
        string? statements = null)
    {
        var items = new List<string>();
        var tempRoot = TestTempRootOverride ?? Path.GetTempPath();
        var temp = Path.Combine(tempRoot, "datasurf-diag-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);

        try
        {
            Add(temp, "environment.txt", EnvironmentText(launchMode), items);

            if (options.IncludeLogs)
            {
                Add(temp, "logs.txt", string.Join(Environment.NewLine, Log.Recent(200)), items);
            }

            if (options.IncludeConnections)
            {
                Add(temp, "connections.json", Connections(), items);
            }

            if (options.IncludeSettings)
            {
                var ui = Path.Combine(ConnectionStore.DefaultDirectory(), "ui.json");
                Add(temp, "settings.json", File.Exists(ui) ? File.ReadAllText(ui) : "{}", items);
            }

            if (options.IncludeLocalStore)
            {
                Add(temp, "local-store.txt", LocalStore(), items);
            }

            if (options.IncludeStatements)
            {
                var text = statements ?? RecentStatements();
                Add(temp, "statements.txt", text, items);
            }

            Add(temp, "manifest.json", Manifest(launchMode, options, items), items);

            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            ZipFile.CreateFromDirectory(temp, targetPath, CompressionLevel.Optimal, includeBaseDirectory: false);
            var bytes = new FileInfo(targetPath).Length;
            Log.Info("diagnostics", "package-exported", 0, "items=" + items.Count + " bytes=" + bytes);
            return new DiagnosticsResult(targetPath, items, bytes);
        }
        finally
        {
            try
            {
                Directory.Delete(temp, recursive: true);
            }
            catch (IOException)
            {
                // 临时目录删不掉就留在系统临时目录，已导出的诊断包不受影响；不回滚导出结果
            }
        }
    }

    /// <summary>最近 20 条历史语句；只有用户勾选附加语句时才取。</summary>
    public static string RecentStatements()
    {
        var entries = QueryHistoryStore.Default.Query().Take(20).Reverse().ToArray();
        var builder = new StringBuilder();
        foreach (var entry in entries)
        {
            builder.Append(entry.At.ToString("O")).Append(" · ").Append(entry.Connection).AppendLine();
            builder.AppendLine(entry.Sql);
            builder.AppendLine();
        }

        return builder.ToString();
    }

    /// <summary>可附加进诊断包的历史语句条数，上限 20。</summary>
    public static int StatementCount() => Math.Min(20, QueryHistoryStore.Default.Query().Count);

    private static void Add(string folder, string name, string content, List<string> items)
    {
        File.WriteAllText(Path.Combine(folder, name), content, new UTF8Encoding(false));
        items.Add(name + "（" + Encoding.UTF8.GetByteCount(content) + " B）");
    }

    private static string Manifest(string launchMode, DiagnosticsOptions options, IReadOnlyList<string> items)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("application", "DataSurf");
            writer.WriteString("version", AppInfo.Version);
            writer.WriteString("symbolsId", AppInfo.SymbolsId);
            writer.WriteString("platform", RuntimeInformation.OSDescription);
            writer.WriteString("runtime", RuntimeInformation.FrameworkDescription);
            writer.WriteString("architecture", RuntimeInformation.ProcessArchitecture.ToString());
            writer.WriteString("launchMode", launchMode);
            writer.WriteString("generatedAt", DateTimeOffset.Now.ToString("O"));
            writer.WriteNumber("localStoreVersion", LocalStoreVersion);
            writer.WriteBoolean("containsStatements", options.IncludeStatements);
            writer.WriteStartArray("items");
            foreach (var item in items)
            {
                writer.WriteStringValue(item);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static string EnvironmentText(string launchMode)
    {
        var builder = new StringBuilder();
        builder.AppendLine("version=" + AppInfo.Version);
        builder.AppendLine("symbols=" + AppInfo.SymbolsId);
        builder.AppendLine("launchMode=" + launchMode);
        builder.AppendLine("os=" + RuntimeInformation.OSDescription);
        builder.AppendLine("runtime=" + RuntimeInformation.FrameworkDescription);
        builder.AppendLine("arch=" + RuntimeInformation.ProcessArchitecture);
        builder.AppendLine("processors=" + Environment.ProcessorCount);
        builder.AppendLine("user=" + Environment.UserName);
        builder.AppendLine("dataFolder=" + ConnectionStore.DefaultDirectory());
        return builder.ToString();
    }

    /// <summary>连接配置去掉密码与凭据路径细节，只留定位问题要用的字段。</summary>
    private static string Connections()
    {
        var entries = ConnectionStore.Default.List();
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartArray();
            foreach (var entry in entries)
            {
                writer.WriteStartObject();
                writer.WriteString("name", entry.Name);
                writer.WriteString("provider", entry.ProviderId);
                writer.WriteString("environment", entry.Environment ?? string.Empty);
                writer.WriteBoolean("readOnly", entry.ReadOnly);
                writer.WriteBoolean("hasSecret", entry.HasSecret);
                writer.WriteString("connectionString", StripSecrets(entry.ConnectionString));
                if (entry.Tunnel is { } tunnel)
                {
                    writer.WriteStartObject("tunnel");
                    writer.WriteString("host", tunnel.Host);
                    writer.WriteNumber("port", tunnel.Port);
                    writer.WriteString("user", tunnel.User ?? string.Empty);
                    writer.WriteBoolean("hasKey", !string.IsNullOrWhiteSpace(tunnel.PrivateKeyPath));
                    writer.WriteBoolean("hasPassword", !string.IsNullOrEmpty(tunnel.Password));
                    writer.WriteEndObject();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>去掉连接串里的密码类字段；诊断包只留定位问题要用的部分。</summary>
    public static string StripSecrets(string connectionString)
    {
        var parts = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var kept = parts.Where(part =>
        {
            var key = part.Split('=', 2)[0].Trim();
            return !key.Contains("password", StringComparison.OrdinalIgnoreCase)
                   && !key.Contains("pwd", StringComparison.OrdinalIgnoreCase)
                   && !key.Contains("secret", StringComparison.OrdinalIgnoreCase)
                   && !key.Contains("token", StringComparison.OrdinalIgnoreCase);
        });
        return string.Join(";", kept);
    }

    private static string LocalStore()
    {
        var folder = ConnectionStore.DefaultDirectory();
        var builder = new StringBuilder();
        builder.AppendLine("localStoreVersion=" + LocalStoreVersion);
        foreach (var name in new[] { "connections.json", "history.json", "ui.json", "credentials.json" })
        {
            var path = Path.Combine(folder, name);
            builder.AppendLine(name + "=" + (File.Exists(path) ? new FileInfo(path).Length + " B" : "缺失"));
        }

        var audit = Path.Combine(folder, "audit");
        builder.AppendLine("audit=" + (Directory.Exists(audit) ? Directory.GetFiles(audit).Length + " 个文件" : "缺失"));
        return builder.ToString();
    }
}

/// <summary>版本与符号标识，诊断包与关于页共用。</summary>
public static class AppInfo
{
    /// <summary>当前程序集的三段版本号；取不到时为 <c>0.0.0</c>。</summary>
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>AOT 下没有 PDB 版本号，用模块 MVID 当符号标识。</summary>
    public static string SymbolsId { get; } =
        typeof(AppInfo).Assembly.ManifestModule.ModuleVersionId.ToString("N")[..12];

    /// <summary>当前进程编号的字符串形式，用于诊断包区分多次启动。</summary>
    public static string ProcessId => Environment.ProcessId.ToString();
}
