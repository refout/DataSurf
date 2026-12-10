using System.Text.Json;

namespace DataSurf.Core.Settings;

/// <summary>
/// 企业策略文件：只锁少数项，锁了就以它为准，不改回用户偏好。
/// 文件放在数据目录的 policy.json，形如 {"locked":{"theme":"light"}}。
/// </summary>
public sealed class PolicySettings
{
    private readonly Dictionary<string, string> _locked;

    private PolicySettings(Dictionary<string, string> locked) => _locked = locked;

    /// <summary>从数据目录读取 policy.json 的锁定项；文件缺失或损坏时返回空策略。</summary>
    /// <param name="directory">policy.json 所在目录。</param>
    /// <returns>解析后的策略设置。</returns>
    public static PolicySettings Load(string directory)
    {
        var path = Path.Combine(directory, "policy.json");
        if (!File.Exists(path))
        {
            return new PolicySettings(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var locked = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (document.RootElement.TryGetProperty("locked", out var section) && section.ValueKind == JsonValueKind.Object)
            {
                foreach (var item in section.EnumerateObject())
                {
                    locked[item.Name] = item.Value.ValueKind switch
                    {
                        JsonValueKind.String => item.Value.GetString() ?? string.Empty,
                        JsonValueKind.Number => item.Value.GetRawText(),
                        _ => string.Empty,
                    };
                }
            }

            return new PolicySettings(locked);
        }
        catch (Exception error) when (error is IOException or JsonException)
        {
            return new PolicySettings(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        }
    }

    /// <summary>判断指定偏好项是否被策略锁定。</summary>
    /// <param name="key">偏好项键名。</param>
    /// <returns>被锁定返回 <see langword="true"/>。</returns>
    public bool IsLocked(string key) => _locked.ContainsKey(key);

    /// <summary>取锁定项的策略值；未锁定时返回 <see langword="null"/>。</summary>
    /// <param name="key">偏好项键名。</param>
    /// <returns>策略值；未锁定为空。</returns>
    public string? Value(string key) => _locked.TryGetValue(key, out var value) ? value : null;

    /// <summary>把锁定项盖到偏好上；返回被覆盖的键，设置页据此标注来源。</summary>
    public IReadOnlyList<string> Apply(UiSettings settings)
    {
        var applied = new List<string>();
        if (Value("theme") is { Length: > 0 } theme)
        {
            settings.ThemeMode = theme;
            settings.DarkTheme = !theme.Equals("light", StringComparison.OrdinalIgnoreCase);
            applied.Add("主题");
        }

        if (Value("defaultRowLimit") is { Length: > 0 } limit && int.TryParse(limit, out var rows) && rows >= 50)
        {
            settings.DefaultRowLimit = rows;
            applied.Add("默认行数上限");
        }

        if (Value("connectTimeout") is { Length: > 0 } connect && int.TryParse(connect, out var connectSeconds) && connectSeconds > 0)
        {
            settings.ConnectTimeoutSeconds = Math.Clamp(connectSeconds, 1, 300);
            applied.Add("连接超时");
        }

        if (Value("commandTimeout") is { Length: > 0 } command && int.TryParse(command, out var commandSeconds) && commandSeconds >= 0)
        {
            settings.CommandTimeoutSeconds = Math.Clamp(commandSeconds, 0, 3600);
            applied.Add("命令超时");
        }

        if (Value("logLevel") is { Length: > 0 } level)
        {
            settings.LogLevel = level.ToLowerInvariant();
            applied.Add("日志级别");
        }

        if (Value("language") is { Length: > 0 } language)
        {
            settings.Language = language;
            applied.Add("语言");
        }

        if (Value("timeZone") is { Length: > 0 } timeZone)
        {
            settings.TimeZone = timeZone;
            applied.Add("默认时区");
        }

        if (Value("restoreSession") is { Length: > 0 } restore)
        {
            settings.RestoreSession = !restore.Equals("false", StringComparison.OrdinalIgnoreCase);
            applied.Add("恢复策略");
        }

        if (Value("keymap") is { Length: > 0 } keymap)
        {
            settings.Keymap = keymap.ToLowerInvariant();
            applied.Add("键位映射");
        }

        if (Value("gridRowHeight") is { Length: > 0 } rowHeight && int.TryParse(rowHeight, out var height))
        {
            settings.GridRowHeight = Math.Clamp(height, 20, 60);
            applied.Add("网格行高");
        }

        if (Value("gridFontSize") is { Length: > 0 } gridFont
            && double.TryParse(gridFont, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var font))
        {
            settings.GridFontSize = Math.Clamp(font, 10, 20);
            applied.Add("网格字号");
        }

        if (Value("exportFormat") is { Length: > 0 } exportFormat)
        {
            settings.ExportFormat = exportFormat.ToLowerInvariant();
            applied.Add("导出格式");
        }

        if (Value("exportEncoding") is { Length: > 0 } exportEncoding)
        {
            settings.ExportEncoding = exportEncoding.ToLowerInvariant();
            applied.Add("导出编码");
        }

        return applied;
    }
}
