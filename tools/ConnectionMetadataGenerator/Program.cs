using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

namespace ConnectionMetadataGenerator;

/// <summary>
/// 构建期连接串驱动元数据生成器：在生成/本机开发阶段反射各驱动的连接串 builder，
/// 把关键字、官方说明、分类、默认值与只读标记快照成 JSON 打进程序集。
/// 运行时严禁再走 <see cref="TypeDescriptor"/> 或任何反射取元数据（NativeAOT 会裁剪），
/// 本工具只负责离线产生成物，不进入桌面运行时。
/// </summary>
/// <remarks>
/// 重跑方式（仓库根目录）：
/// <c>dotnet run --project tools/ConnectionMetadataGenerator</c>
/// 可选 <c>--output &lt;路径&gt;</c> 覆盖 JSON 默认输出位置；重复运行幂等覆盖同一文件。
/// 可选 <c>--report &lt;路径&gt;</c> 覆盖过滤结论 Markdown（默认 docs/decompile/advanced.md 标记区间）。
/// 驱动版本与 <c>Directory.Packages.props</c> 中央包版本一致：
/// Npgsql 11.0.0、MySqlConnector 2.6.2、Microsoft.Data.SqlClient 7.1.2、
/// Microsoft.Data.Sqlite 11.0.0、StackExchange.Redis 3.4.35。
/// 升级驱动后请重跑本工具，并用生成物与 advanced.md 报告核对条数与说明。
/// </remarks>
internal static class Program
{
    private const string PostgresDriver = "Npgsql 11.0.0";
    private const string MySqlDriver = "MySqlConnector 2.6.2";
    private const string SqlServerDriver = "Microsoft.Data.SqlClient 7.1.2";
    private const string SqliteDriver = "Microsoft.Data.Sqlite 11.0.0";
    private const string RedisDriver = "StackExchange.Redis 3.4.35";

    private const string ReportStartMarker = "<!-- metadata-filter:start -->";
    private const string ReportEndMarker = "<!-- metadata-filter:end -->";

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        // 驱动说明取自本地化资源；固定 en-US，保证生成物是中性英文，不随生成机器文化漂移。
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        var (outputPath, reportPath, repoRoot) = ResolvePaths(args);

        var builders = new (string Id, string Driver, Func<DbConnectionStringBuilder> Factory)[]
        {
            ("postgres", PostgresDriver, () => new NpgsqlConnectionStringBuilder()),
            ("mysql", MySqlDriver, () => new MySqlConnectionStringBuilder()),
            ("sqlserver", SqlServerDriver, () => new SqlConnectionStringBuilder()),
            ("sqlite", SqliteDriver, () => new SqliteConnectionStringBuilder()),
        };

        var providers = new Dictionary<string, List<MetadataEntry>>(StringComparer.OrdinalIgnoreCase);
        var drivers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var reports = new List<ProviderReport>();

        foreach (var (id, driver, factory) in builders)
        {
            var report = Probe(id, driver, factory());
            providers[id] = report.Included.ToList();
            drivers[id] = driver;
            reports.Add(report);
        }

        // Redis 侧配置类型是 ConfigurationOptions，没有连接串 builder；生成物留空节，
        // 条目由手写补表 connection-metadata.manual.json 提供。
        providers["redis"] = new List<MetadataEntry>();
        drivers["redis"] = RedisDriver;
        reports.Add(new ProviderReport("redis", RedisDriver, Array.Empty<MetadataEntry>(), Array.Empty<ExcludedEntry>()));

        var document = new MetadataDocument
        {
            SchemaVersion = 1,
            Generated = new GeneratedInfo
            {
                Tool = "tools/ConnectionMetadataGenerator",
                RuntimeNote = "Build-time snapshot; the desktop runtime must not reflect over driver builders.",
                Drivers = drivers,
            },
            Providers = providers,
        };

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        await File.WriteAllTextAsync(outputPath, Serialize(document), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        WriteFilterReport(reportPath, reports);

        foreach (var report in reports)
        {
            Console.WriteLine($"{report.Id}: included={report.Included.Count} excluded={report.Excluded.Count}");
        }

        Console.WriteLine($"generated={outputPath}");
        Console.WriteLine($"report={reportPath}");
        return 0;
    }

    private static ProviderReport Probe(string id, string driver, DbConnectionStringBuilder builder)
    {
        var included = new List<MetadataEntry>();
        var excluded = new List<ExcludedEntry>();
        foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(builder))
        {
            var defaultValue = SafeGetValue(builder, property);
            var entry = new MetadataEntry(
                Keyword: property.DisplayName ?? string.Empty,
                Description: property.Description ?? string.Empty,
                Category: property.Category ?? string.Empty,
                DefaultValue: defaultValue,
                IsReadOnly: property.IsReadOnly);

            if (property.IsBrowsable)
            {
                included.Add(entry);
            }
            else
            {
                excluded.Add(new ExcludedEntry(
                    Keyword: property.DisplayName ?? string.Empty,
                    PropertyName: property.Name,
                    DeclaringType: property.ComponentType?.FullName ?? string.Empty,
                    Browsable: property.IsBrowsable));
            }
        }

        included.Sort(static (x, y) => string.Compare(x.Keyword, y.Keyword, StringComparison.OrdinalIgnoreCase));
        excluded.Sort(static (x, y) => string.Compare(x.Keyword, y.Keyword, StringComparison.OrdinalIgnoreCase));
        return new ProviderReport(id, driver, included, excluded);
    }

    private static string SafeGetValue(DbConnectionStringBuilder builder, PropertyDescriptor property)
    {
        try
        {
            return property.GetValue(builder)?.ToString() ?? string.Empty;
        }
        catch (Exception ex) when (ex is InvalidOperationException or TargetInvocationException or NotSupportedException)
        {
            return string.Empty;
        }
    }

    private static string Serialize(MetadataDocument document)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        var json = JsonSerializer.Serialize(document, options);
        // .editorconfig 要求 JSON 行尾 CRLF；先归一化 LF 再统一转 CRLF，避免重复转换。
        return json.Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    private static void WriteFilterReport(string reportPath, IReadOnlyList<ProviderReport> reports)
    {
        var section = BuildReportSection(reports);
        var existing = File.Exists(reportPath) ? File.ReadAllText(reportPath) : string.Empty;
        if (existing.Contains(ReportStartMarker) && existing.Contains(ReportEndMarker))
        {
            var startIndex = existing.IndexOf(ReportStartMarker, StringComparison.Ordinal);
            var endIndex = existing.IndexOf(ReportEndMarker, StringComparison.Ordinal);
            existing = existing[..startIndex] + section + existing[(endIndex + ReportEndMarker.Length)..];
        }
        else
        {
            existing = string.IsNullOrWhiteSpace(existing) ? section : existing.TrimEnd() + "\r\n\r\n" + section;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
        File.WriteAllText(reportPath, existing, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string BuildReportSection(IReadOnlyList<ProviderReport> reports)
    {
        var builder = new StringBuilder();
        builder.AppendLine(ReportStartMarker);
        builder.AppendLine("## 5. .NET 连接串 builder 元数据过滤（BrowsableAttribute，构建期快照）");
        builder.AppendLine();
        builder.AppendLine("> 本节由 `tools/ConnectionMetadataGenerator` 在标记区间内生成，重跑生成器自动刷新；请勿手改区间内容。");
        builder.AppendLine();
        builder.AppendLine("过滤口径：仅纳入 `TypeDescriptor.GetProperties(builder)` 中 `IsBrowsable = true` 的属性；判定只看驱动标注的 `BrowsableAttribute`，不维护手写排除表。");
        builder.AppendLine("过滤在构建期完成，运行时不反射驱动 builder。被滤键不静默丢弃，下表给出关键字、属性名、声明类型与 `Browsable` 实测值。");
        builder.AppendLine("注：`ConnectionString` 实测 `Browsable = true`（`DbConnectionStringBuilder` 基类属性），保留在生成物中；高级页 curated 属性表不收录该键。");
        builder.AppendLine();

        foreach (var report in reports)
        {
            builder.AppendLine($"### {report.Id}（{report.Driver}）：纳入 {report.Included.Count} 条；滤掉 {report.Excluded.Count} 条。");
            builder.AppendLine();
            if (report.Excluded.Count == 0)
            {
                builder.AppendLine("无被滤属性。");
                builder.AppendLine();
                continue;
            }

            builder.AppendLine("| 关键字 | 属性名 | 声明类型 | Browsable |");
            builder.AppendLine("| --- | --- | --- | --- |");
            foreach (var excluded in report.Excluded)
            {
                builder.AppendLine($"| {Escape(excluded.Keyword)} | {Escape(excluded.PropertyName)} | {Escape(excluded.DeclaringType)} | {excluded.Browsable} |");
            }

            builder.AppendLine();
        }

        builder.AppendLine(ReportEndMarker);
        return builder.ToString();
    }

    private static string Escape(string text) => text.Replace("|", "\\|");

    private static (string OutputPath, string ReportPath, string RepoRoot) ResolvePaths(string[] args)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var outputPath = Path.Combine(repoRoot, "src", "DataSurf.Core", "Connections", "Metadata", "connection-metadata.json");
        var reportPath = Path.Combine(repoRoot, "docs", "decompile", "advanced.md");

        for (var i = 0; i < args.Length - 1; i++)
        {
            switch (args[i])
            {
                case "--output":
                    outputPath = Path.GetFullPath(args[i + 1]);
                    break;
                case "--report":
                    reportPath = Path.GetFullPath(args[i + 1]);
                    break;
            }
        }

        return (outputPath, reportPath, repoRoot);
    }

    private sealed record ExcludedEntry(string Keyword, string PropertyName, string DeclaringType, bool Browsable);

    private sealed record ProviderReport(
        string Id,
        string Driver,
        IReadOnlyList<MetadataEntry> Included,
        IReadOnlyList<ExcludedEntry> Excluded);

    private sealed class GeneratedInfo
    {
        [JsonPropertyName("tool")]
        public string Tool { get; init; } = string.Empty;

        [JsonPropertyName("runtimeNote")]
        public string RuntimeNote { get; init; } = string.Empty;

        [JsonPropertyName("drivers")]
        public Dictionary<string, string> Drivers { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class MetadataDocument
    {
        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; init; }

        [JsonPropertyName("generated")]
        public GeneratedInfo Generated { get; init; } = new();

        [JsonPropertyName("providers")]
        public Dictionary<string, List<MetadataEntry>> Providers { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed record MetadataEntry(
        [property: JsonPropertyName("keyword")] string Keyword,
        [property: JsonPropertyName("description")] string Description,
        [property: JsonPropertyName("category")] string Category,
        [property: JsonPropertyName("default")] string DefaultValue,
        [property: JsonPropertyName("isReadOnly")] bool IsReadOnly);
}
