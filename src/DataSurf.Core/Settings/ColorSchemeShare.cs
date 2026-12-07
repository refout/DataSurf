using System.Text.Json;
using DataSurf.Core.Schema.Model;

namespace DataSurf.Core.Settings;

/// <summary>
/// 配色方案导出 / 导入：把对象标记色、批量规则与传播开关写到独立配置文件，
/// 再在另一份设置（另一连接）里读回，渲染口径保持一致。
/// </summary>
public static class ColorSchemeShare
{
    private const string FormatVersion = "DataSurfColorScheme/1";

    /// <summary>把当前配色方案写到指定文件。</summary>
    public static void Export(UiSettings settings, string path)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("format", FormatVersion);
        writer.WriteBoolean("colorPropagateToSchema", settings.ColorPropagateToSchema);
        writer.WriteBoolean("colorShareAcrossConnections", settings.ColorShareAcrossConnections);

        writer.WriteStartObject("objectColorTags");
        foreach (var (tagged, color) in settings.ObjectColorTags)
        {
            writer.WriteString(tagged, color);
        }

        writer.WriteEndObject();

        writer.WriteStartArray("colorRules");
        foreach (var rule in settings.ColorRules)
        {
            writer.WriteStartObject();
            writer.WriteString("kind", rule.Kind);
            writer.WriteString("pattern", rule.Pattern);
            writer.WriteString("color", rule.Color);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
    }

    /// <summary>从文件导入配色方案；合并标记色、替换规则。返回导入的规则条数。</summary>
    public static int Import(UiSettings settings, string path)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("配色方案文件不存在", path);
        }

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        if (root.TryGetProperty("colorPropagateToSchema", out var propagate))
        {
            settings.ColorPropagateToSchema = propagate.GetBoolean();
        }

        if (root.TryGetProperty("colorShareAcrossConnections", out var share))
        {
            settings.ColorShareAcrossConnections = share.GetBoolean();
        }

        if (root.TryGetProperty("objectColorTags", out var tags) && tags.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in tags.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.String)
                {
                    settings.ObjectColorTags[entry.Name] = entry.Value.GetString() ?? string.Empty;
                }
            }
        }

        var importedRules = new List<ColorRule>();
        if (root.TryGetProperty("colorRules", out var rules) && rules.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in rules.EnumerateArray())
            {
                var kind = ReadString(item, "kind");
                var pattern = ReadString(item, "pattern");
                var color = ReadString(item, "color");
                if (!string.IsNullOrWhiteSpace(color))
                {
                    importedRules.Add(new ColorRule(kind ?? string.Empty, pattern ?? string.Empty, color));
                }
            }
        }

        settings.ColorRules = importedRules;
        return importedRules.Count;
    }

    private static string? ReadString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
