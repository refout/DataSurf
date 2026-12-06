using System.Globalization;
using System.Text.Json;
using DataSurf.Core.Localization;
using DataSurf.Core.Schema;

namespace DataSurf.Core.Settings;

/// <summary>
/// 界面偏好：主题、ER 图是否显示列。写失败不抛，读不到就用默认值。
/// </summary>
public sealed class UiSettings
{
    private readonly string _path;

    public UiSettings(string path)
    {
        _path = path;
    }

    public bool DarkTheme { get; set; } = true;

    /// <summary>主题口径：system / dark / light。旧配置只有 darkTheme 时按它折算。</summary>
    public string ThemeMode { get; set; } = "dark";

    /// <summary>表数据页默认取多少行；新开的页生效，已打开的不变。</summary>
    public int DefaultRowLimit { get; set; } = 500;

    /// <summary>建立连接的默认超时秒数。</summary>
    public int ConnectTimeoutSeconds { get; set; } = 15;

    /// <summary>单条命令的默认超时秒数；0 表示不设上限。</summary>
    public int CommandTimeoutSeconds { get; set; }

    /// <summary>日志级别：debug / info / warn / error。</summary>
    public string LogLevel { get; set; } = "info";

    /// <summary>界面语言：zh-CN / en-US / qps-ploc（伪本地化自检）；读取时归一化。</summary>
    public string Language { get; set; } = Languages.ZhCn;

    /// <summary>时间显示时区；空表示跟随系统。</summary>
    public string TimeZone { get; set; } = string.Empty;

    /// <summary>启动时是否提示恢复上次会话。</summary>
    public bool RestoreSession { get; set; } = true;

    /// <summary>键位映射：default / idea / vscode。</summary>
    public string Keymap { get; set; } = "default";

    /// <summary>网格行高，20–60。</summary>
    public int GridRowHeight { get; set; } = 28;

    /// <summary>网格字号，10–20。</summary>
    public double GridFontSize { get; set; } = 12;

    /// <summary>导出默认格式：csv / json / insert。</summary>
    public string ExportFormat { get; set; } = "csv";

    /// <summary>导出默认编码：utf-8 / utf-8-bom / utf-16。</summary>
    public string ExportEncoding { get; set; } = "utf-8";

    /// <summary>CSV 导出分隔符：, / ; / \t / |。</summary>
    public string CsvDelimiter { get; set; } = ",";

    /// <summary>CSV 导出引号字符：" / ' / 空串表示不加引号。</summary>
    public string CsvQuoteChar { get; set; } = "\"";

    /// <summary>CSV 导出是否带表头行。</summary>
    public bool CsvIncludeHeader { get; set; } = true;

    /// <summary>CSV 导出编码：utf-8 / utf-8-bom / utf-16。</summary>
    public string CsvEncoding { get; set; } = "utf-8";

    /// <summary>CSV 导出换行符：crlf / lf。</summary>
    public string CsvLineEnding { get; set; } = "crlf";

    /// <summary>CSV 导出 NULL 占位文本；空串表示留空。</summary>
    public string CsvNullText { get; set; } = string.Empty;

    /// <summary>生成 INSERT / 导入时是否跳过计算列（表达式生成的值不能由客户端写入）。</summary>
    public bool GridSkipComputedColumns { get; set; } = true;

    /// <summary>生成 INSERT / 导入时是否跳过生成列（数据库生成的标识/默认列）。</summary>
    public bool GridSkipGeneratedColumns { get; set; } = true;

    /// <summary>偏好文件读坏过，界面启动时提示一次。</summary>
    public bool LoadFailed { get; private set; }

    public bool DiagramShowsColumns { get; set; } = true;

    /// <summary>编辑器字号。</summary>
    public double EditorFontSize { get; set; } = 13;

    public bool ShowLineNumbers { get; set; } = true;

    /// <summary>编辑器内检查：错误类（表名、列名、括号）单独开关。</summary>
    public bool CheckErrors { get; set; } = true;

    /// <summary>编辑器内检查：关键字拼写这类警告单独开关。</summary>
    public bool CheckWarnings { get; set; } = true;

    /// <summary>结构树里被隐藏的模式，按连接名分开存；没有条目就是全显示。</summary>
    public Dictionary<string, List<string>> HiddenSchemas { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>对象标记色：键 容器/对象（schema 节点键为 @容器），值为 #RRGGBB；空表表示未标记。</summary>
    public Dictionary<string, string> ObjectColorTags { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>标记色是否向同 schema 下未单独着色的对象传播（继承）。</summary>
    public bool ColorPropagateToSchema { get; set; }

    /// <summary>标记色是否跨数据源按对象名共享。</summary>
    public bool ColorShareAcrossConnections { get; set; }

    /// <summary>按类型 / 名称模式批量上色的规则；先命中者生效，顺序即列表顺序。</summary>
    public List<ColorRule> ColorRules { get; set; } = new();

    /// <summary>数据源级默认内省级别：Level1 / Level2 / Level3，供 Inherited 继承。</summary>
    public string DefaultIntrospectionLevel { get; set; } = "Level2";

    /// <summary>列内容语言标记：键 表/列，值 json/sql/xml/text；空表表示未标记。</summary>
    public Dictionary<string, string> ColumnLanguageTags { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>收藏对象清单（编码后的引用串），由收藏模型读写。</summary>
    public List<string> FavoriteRefs { get; set; } = new();

    /// <summary>查找用法：结果里是否显示注释引用。</summary>
    public bool UsageFilterComments { get; set; } = true;

    /// <summary>查找用法：结果里是否显示数据库自动生成对象的引用。</summary>
    public bool UsageFilterGeneratedCode { get; set; } = true;

    /// <summary>查找用法：结果里是否显示导入 / 引用声明子句。</summary>
    public bool UsageFilterImports { get; set; } = true;

    /// <summary>查找用法：结果里是否显示读访问引用。</summary>
    public bool UsageFilterReadAccess { get; set; } = true;

    /// <summary>查找用法：结果里是否显示写访问引用。</summary>
    public bool UsageFilterWriteAccess { get; set; } = true;

    /// <summary>查找用法分组方式，取值见 <c>UsageGroupingMode</c> 名称。</summary>
    public string UsageGrouping { get; set; } = "Object";

    /// <summary>最近查找用法记录（容器:对象:命中数:时间），由用法模型读写。</summary>
    public List<string> UsageRecent { get; set; } = new();

    /// <summary>被停用的数据源名；配置保留，重连后才可再次激活。</summary>
    public List<string> DeactivatedConnections { get; set; } = new();

    /// <summary>SQL 解析作用域：是否把当前文件里出现过的对象纳入补全 / 解析。</summary>
    public bool ResolveUseFileScope { get; set; } = true;

    /// <summary>SQL 解析作用域里被关闭的 schema 搜索路径名。</summary>
    public List<string> ResolveDisabledPaths { get; set; } = new();

    /// <summary>默认落在 %APPDATA%\DataSurf\ui.json。</summary>
    public static UiSettings CreateDefault()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "ui.json");
        var loaded = Load(path);
        PolicySettings.Load(Path.GetDirectoryName(path) ?? ".").Apply(loaded);
        return loaded;
    }

    public static UiSettings Load(string path)
    {
        var settings = new UiSettings(path);
        if (!File.Exists(path))
        {
            return settings;
        }

        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (root.TryGetProperty("darkTheme", out var dark))
            {
                settings.DarkTheme = dark.GetBoolean();
                settings.ThemeMode = settings.DarkTheme ? "dark" : "light";
            }

            if (root.TryGetProperty("themeMode", out var mode) && mode.ValueKind == JsonValueKind.String)
            {
                settings.ThemeMode = mode.GetString() ?? settings.ThemeMode;
                settings.DarkTheme = !settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
            }

            if (root.TryGetProperty("defaultRowLimit", out var rowLimit) && rowLimit.TryGetInt32(out var limit))
            {
                settings.DefaultRowLimit = Math.Max(50, limit);
            }

            if (root.TryGetProperty("connectTimeoutSeconds", out var connectTimeout) && connectTimeout.TryGetInt32(out var connectSeconds))
            {
                settings.ConnectTimeoutSeconds = Math.Clamp(connectSeconds, 1, 300);
            }

            if (root.TryGetProperty("commandTimeoutSeconds", out var commandTimeout) && commandTimeout.TryGetInt32(out var commandSeconds))
            {
                settings.CommandTimeoutSeconds = Math.Clamp(commandSeconds, 0, 3600);
            }

            if (root.TryGetProperty("logLevel", out var logLevel) && logLevel.ValueKind == JsonValueKind.String)
            {
                settings.LogLevel = (logLevel.GetString() ?? "info").ToLowerInvariant();
            }

            if (root.TryGetProperty("diagramShowsColumns", out var columns))
            {
                settings.DiagramShowsColumns = columns.GetBoolean();
            }

            if (root.TryGetProperty("editorFontSize", out var fontSize))
            {
                settings.EditorFontSize = fontSize.GetDouble();
            }

            if (root.TryGetProperty("showLineNumbers", out var lineNumbers))
            {
                settings.ShowLineNumbers = lineNumbers.GetBoolean();
            }

            if (root.TryGetProperty("checkErrors", out var checkErrors))
            {
                settings.CheckErrors = checkErrors.GetBoolean();
            }

            if (root.TryGetProperty("checkWarnings", out var checkWarnings))
            {
                settings.CheckWarnings = checkWarnings.GetBoolean();
            }

            if (root.TryGetProperty("language", out var language) && language.ValueKind == JsonValueKind.String)
            {
                settings.Language = Languages.Normalize(language.GetString());
            }

            if (root.TryGetProperty("timeZone", out var timeZone) && timeZone.ValueKind == JsonValueKind.String)
            {
                settings.TimeZone = timeZone.GetString() ?? string.Empty;
            }

            if (root.TryGetProperty("restoreSession", out var restore))
            {
                settings.RestoreSession = restore.GetBoolean();
            }

            if (root.TryGetProperty("keymap", out var keymap) && keymap.ValueKind == JsonValueKind.String)
            {
                settings.Keymap = (keymap.GetString() ?? "default").ToLowerInvariant();
            }

            if (root.TryGetProperty("gridRowHeight", out var rowHeight) && rowHeight.TryGetInt32(out var rowHeightValue))
            {
                settings.GridRowHeight = Math.Clamp(rowHeightValue, 20, 60);
            }

            if (root.TryGetProperty("gridFontSize", out var gridFont) && gridFont.TryGetDouble(out var gridFontValue))
            {
                settings.GridFontSize = Math.Clamp(gridFontValue, 10, 20);
            }

            if (root.TryGetProperty("exportFormat", out var exportFormat) && exportFormat.ValueKind == JsonValueKind.String)
            {
                settings.ExportFormat = (exportFormat.GetString() ?? "csv").ToLowerInvariant();
            }

            if (root.TryGetProperty("exportEncoding", out var exportEncoding) && exportEncoding.ValueKind == JsonValueKind.String)
            {
                settings.ExportEncoding = (exportEncoding.GetString() ?? "utf-8").ToLowerInvariant();
            }

            if (root.TryGetProperty("csvDelimiter", out var csvDelimiter) && csvDelimiter.ValueKind == JsonValueKind.String)
            {
                settings.CsvDelimiter = csvDelimiter.GetString() ?? ",";
            }

            if (root.TryGetProperty("csvQuoteChar", out var csvQuote) && csvQuote.ValueKind == JsonValueKind.String)
            {
                settings.CsvQuoteChar = csvQuote.GetString() ?? "\"";
            }

            if (root.TryGetProperty("csvIncludeHeader", out var csvHeader) && csvHeader.ValueKind == JsonValueKind.True)
            {
                settings.CsvIncludeHeader = csvHeader.GetBoolean();
            }

            if (root.TryGetProperty("csvEncoding", out var csvEncoding) && csvEncoding.ValueKind == JsonValueKind.String)
            {
                settings.CsvEncoding = (csvEncoding.GetString() ?? "utf-8").ToLowerInvariant();
            }

            if (root.TryGetProperty("csvLineEnding", out var csvEnding) && csvEnding.ValueKind == JsonValueKind.String)
            {
                settings.CsvLineEnding = (csvEnding.GetString() ?? "crlf").ToLowerInvariant();
            }

            if (root.TryGetProperty("csvNullText", out var csvNull) && csvNull.ValueKind == JsonValueKind.String)
            {
                settings.CsvNullText = csvNull.GetString() ?? string.Empty;
            }

            if (root.TryGetProperty("gridSkipComputedColumns", out var skipComputed))
            {
                settings.GridSkipComputedColumns = skipComputed.GetBoolean();
            }

            if (root.TryGetProperty("gridSkipGeneratedColumns", out var skipGenerated))
            {
                settings.GridSkipGeneratedColumns = skipGenerated.GetBoolean();
            }

            if (root.TryGetProperty("hiddenSchemas", out var hidden) && hidden.ValueKind == JsonValueKind.Object)
            {
                foreach (var connection in hidden.EnumerateObject())
                {
                    if (connection.Value.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    var names = connection.Value.EnumerateArray()
                        .Select(static item => item.GetString())
                        .Where(static name => !string.IsNullOrWhiteSpace(name))
                        .Select(static name => name!)
                        .ToList();
                    settings.HiddenSchemas[connection.Name] = names;
                }
            }

            if (root.TryGetProperty("objectColorTags", out var colorTags) && colorTags.ValueKind == JsonValueKind.Object)
            {
                foreach (var entry in colorTags.EnumerateObject())
                {
                    if (entry.Value.ValueKind == JsonValueKind.String)
                    {
                        settings.ObjectColorTags[entry.Name] = entry.Value.GetString() ?? string.Empty;
                    }
                }
            }

            if (root.TryGetProperty("colorPropagateToSchema", out var propagate))
            {
                settings.ColorPropagateToSchema = propagate.GetBoolean();
            }

            if (root.TryGetProperty("colorShareAcrossConnections", out var share))
            {
                settings.ColorShareAcrossConnections = share.GetBoolean();
            }

            if (root.TryGetProperty("colorRules", out var rules) && rules.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in rules.EnumerateArray())
                {
                    var kind = item.TryGetProperty("kind", out var kindValue) && kindValue.ValueKind == JsonValueKind.String
                        ? kindValue.GetString() ?? string.Empty
                        : string.Empty;
                    var pattern = item.TryGetProperty("pattern", out var patternValue) && patternValue.ValueKind == JsonValueKind.String
                        ? patternValue.GetString() ?? string.Empty
                        : string.Empty;
                    var color = item.TryGetProperty("color", out var colorValue) && colorValue.ValueKind == JsonValueKind.String
                        ? colorValue.GetString() ?? string.Empty
                        : string.Empty;
                    if (!string.IsNullOrWhiteSpace(color))
                    {
                        settings.ColorRules.Add(new ColorRule(kind, pattern, color));
                    }
                }
            }

            if (root.TryGetProperty("defaultIntrospectionLevel", out var level)
                && level.ValueKind == JsonValueKind.String)
            {
                settings.DefaultIntrospectionLevel = level.GetString() ?? "Level2";
            }

            if (root.TryGetProperty("columnLanguageTags", out var languageTags) && languageTags.ValueKind == JsonValueKind.Object)
            {
                foreach (var entry in languageTags.EnumerateObject())
                {
                    if (entry.Value.ValueKind == JsonValueKind.String)
                    {
                        settings.ColumnLanguageTags[entry.Name] = entry.Value.GetString() ?? string.Empty;
                    }
                }
            }

            if (root.TryGetProperty("favoriteRefs", out var favorites) && favorites.ValueKind == JsonValueKind.Array)
            {
                settings.FavoriteRefs = favorites.EnumerateArray()
                    .Select(static item => item.GetString())
                    .Where(static reference => !string.IsNullOrWhiteSpace(reference))
                    .Select(static reference => reference!)
                    .ToList();
            }

            if (root.TryGetProperty("usageFilterComments", out var usageComments))
            {
                settings.UsageFilterComments = usageComments.GetBoolean();
            }

            if (root.TryGetProperty("usageFilterGeneratedCode", out var usageGenerated))
            {
                settings.UsageFilterGeneratedCode = usageGenerated.GetBoolean();
            }

            if (root.TryGetProperty("usageFilterImports", out var usageImports))
            {
                settings.UsageFilterImports = usageImports.GetBoolean();
            }

            if (root.TryGetProperty("usageFilterReadAccess", out var usageRead))
            {
                settings.UsageFilterReadAccess = usageRead.GetBoolean();
            }

            if (root.TryGetProperty("usageFilterWriteAccess", out var usageWrite))
            {
                settings.UsageFilterWriteAccess = usageWrite.GetBoolean();
            }

            if (root.TryGetProperty("usageGrouping", out var usageGrouping)
                && usageGrouping.ValueKind == JsonValueKind.String)
            {
                settings.UsageGrouping = usageGrouping.GetString() ?? "Object";
            }

            if (root.TryGetProperty("usageRecent", out var usageRecent) && usageRecent.ValueKind == JsonValueKind.Array)
            {
                settings.UsageRecent = usageRecent.EnumerateArray()
                    .Select(static item => item.GetString())
                    .Where(static entry => !string.IsNullOrWhiteSpace(entry))
                    .Select(static entry => entry!)
                    .ToList();
            }

            if (root.TryGetProperty("deactivatedConnections", out var deactivated) && deactivated.ValueKind == JsonValueKind.Array)
            {
                settings.DeactivatedConnections = deactivated.EnumerateArray()
                    .Select(static item => item.GetString())
                    .Where(static entry => !string.IsNullOrWhiteSpace(entry))
                    .Select(static entry => entry!)
                    .ToList();
            }

            if (root.TryGetProperty("resolveUseFileScope", out var resolveFileScope))
            {
                settings.ResolveUseFileScope = resolveFileScope.GetBoolean();
            }

            if (root.TryGetProperty("resolveDisabledPaths", out var resolvePaths) && resolvePaths.ValueKind == JsonValueKind.Array)
            {
                settings.ResolveDisabledPaths = resolvePaths.EnumerateArray()
                    .Select(static item => item.GetString())
                    .Where(static entry => !string.IsNullOrWhiteSpace(entry))
                    .Select(static entry => entry!)
                    .ToList();
            }
        }
        catch (JsonException)
        {
            // 配置坏了按默认值走，由界面提示一次
            settings.LoadFailed = true;
        }
        catch (IOException)
        {
            // 读不到也按默认值走
        }

        return settings;
    }

    /// <summary>落盘；失败只记在 LastError，不打断界面。</summary>
    public void Save()
    {
        try
        {
            var folder = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            using var stream = File.Create(_path);
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            writer.WriteStartObject();
            writer.WriteBoolean("darkTheme", DarkTheme);
            writer.WriteString("themeMode", ThemeMode);
            writer.WriteNumber("defaultRowLimit", DefaultRowLimit);
            writer.WriteNumber("connectTimeoutSeconds", ConnectTimeoutSeconds);
            writer.WriteNumber("commandTimeoutSeconds", CommandTimeoutSeconds);
            writer.WriteString("logLevel", LogLevel);
            writer.WriteString("language", Language);
            writer.WriteString("timeZone", TimeZone);
            writer.WriteBoolean("restoreSession", RestoreSession);
            writer.WriteString("keymap", Keymap);
            writer.WriteNumber("gridRowHeight", GridRowHeight);
            writer.WriteNumber("gridFontSize", GridFontSize);
            writer.WriteString("exportFormat", ExportFormat);
            writer.WriteString("exportEncoding", ExportEncoding);
            writer.WriteString("csvDelimiter", CsvDelimiter);
            writer.WriteString("csvQuoteChar", CsvQuoteChar);
            writer.WriteBoolean("csvIncludeHeader", CsvIncludeHeader);
            writer.WriteString("csvEncoding", CsvEncoding);
            writer.WriteString("csvLineEnding", CsvLineEnding);
            writer.WriteString("csvNullText", CsvNullText);
            writer.WriteBoolean("gridSkipComputedColumns", GridSkipComputedColumns);
            writer.WriteBoolean("gridSkipGeneratedColumns", GridSkipGeneratedColumns);
            writer.WriteBoolean("diagramShowsColumns", DiagramShowsColumns);
            writer.WriteNumber("editorFontSize", EditorFontSize);
            writer.WriteBoolean("showLineNumbers", ShowLineNumbers);
            writer.WriteBoolean("checkErrors", CheckErrors);
            writer.WriteBoolean("checkWarnings", CheckWarnings);
            writer.WriteStartObject("hiddenSchemas");
            foreach (var (connection, schemas) in HiddenSchemas)
            {
                writer.WriteStartArray(connection);
                foreach (var schema in schemas)
                {
                    writer.WriteStringValue(schema);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
            writer.WriteStartObject("objectColorTags");
            foreach (var (tagged, color) in ObjectColorTags)
            {
                writer.WriteString(tagged, color);
            }

            writer.WriteEndObject();
            writer.WriteBoolean("colorPropagateToSchema", ColorPropagateToSchema);
            writer.WriteBoolean("colorShareAcrossConnections", ColorShareAcrossConnections);
            writer.WriteStartArray("colorRules");
            foreach (var rule in ColorRules)
            {
                writer.WriteStartObject();
                writer.WriteString("kind", rule.Kind);
                writer.WriteString("pattern", rule.Pattern);
                writer.WriteString("color", rule.Color);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteString("defaultIntrospectionLevel", DefaultIntrospectionLevel);
            writer.WriteStartObject("columnLanguageTags");
            foreach (var (tagged, language) in ColumnLanguageTags)
            {
                writer.WriteString(tagged, language);
            }

            writer.WriteEndObject();
            writer.WriteStartArray("favoriteRefs");
            foreach (var reference in FavoriteRefs)
            {
                writer.WriteStringValue(reference);
            }

            writer.WriteEndArray();
            writer.WriteBoolean("usageFilterComments", UsageFilterComments);
            writer.WriteBoolean("usageFilterGeneratedCode", UsageFilterGeneratedCode);
            writer.WriteBoolean("usageFilterImports", UsageFilterImports);
            writer.WriteBoolean("usageFilterReadAccess", UsageFilterReadAccess);
            writer.WriteBoolean("usageFilterWriteAccess", UsageFilterWriteAccess);
            writer.WriteString("usageGrouping", UsageGrouping);
            writer.WriteStartArray("usageRecent");
            foreach (var entry in UsageRecent)
            {
                writer.WriteStringValue(entry);
            }

            writer.WriteEndArray();
            writer.WriteStartArray("deactivatedConnections");
            foreach (var entry in DeactivatedConnections)
            {
                writer.WriteStringValue(entry);
            }

            writer.WriteEndArray();
            writer.WriteBoolean("resolveUseFileScope", ResolveUseFileScope);
            writer.WriteStartArray("resolveDisabledPaths");
            foreach (var entry in ResolveDisabledPaths)
            {
                writer.WriteStringValue(entry);
            }

            writer.WriteEndArray();
            writer.WriteString("savedAt", DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture));
            writer.WriteEndObject();
            writer.Flush();
        }
        catch (IOException ex)
        {
            LastError = ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            LastError = ex.Message;
        }
    }

    public string? LastError { get; private set; }
}

