using System.Globalization;
using System.Text.Json;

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

    /// <summary>默认落在 %APPDATA%\DataSurf\ui.json。</summary>
    public static UiSettings CreateDefault()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "ui.json");
        return Load(path);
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
        }
        catch (JsonException)
        {
            // 配置坏了按默认值走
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
