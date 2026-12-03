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

    public bool IsLocked(string key) => _locked.ContainsKey(key);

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

        return applied;
    }
}
