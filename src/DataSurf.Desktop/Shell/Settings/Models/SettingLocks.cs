using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings.Models;

/// <summary>
/// 锁定来源解析：策略文件是当前唯一既有来源；配置包与用户锁定暂未落地，
/// 没有数据时汇总文案写“无锁定来源数据”，不臆造来源。Labels 存资源键，渲染时经 <c>Ui.T</c> 取串。
/// </summary>
internal static class SettingLocks
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["theme"] = "Theme",
        ["defaultRowLimit"] = "Default Row Limit",
        ["connectTimeout"] = "Connect Timeout",
        ["commandTimeout"] = "Command Timeout",
        ["logLevel"] = "Log Level",
        ["language"] = "Interface Language",
        ["timeZone"] = "Default Time Zone",
        ["restoreSession"] = "Restore Session Check",
        ["keymap"] = "Mapping Scheme",
        ["gridRowHeight"] = "Row Height",
        ["gridFontSize"] = "Grid Font Size",
        ["pagingControlPosition"] = "Grid Paging Position",
        ["defaultPageSize"] = "Grid Default Page Size",
        ["exportFormat"] = "Default Format",
        ["exportEncoding"] = "Encoding",
    };

    public static bool IsLocked(PolicySettings policy, string key) => policy.IsLocked(key);

    public static string? Source(PolicySettings policy, string key) =>
        policy.IsLocked(key) ? Ui.T("Lock Source Policy") : null;

    public static IReadOnlyDictionary<string, string> Sources(PolicySettings policy)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in Labels.Keys)
        {
            if (policy.IsLocked(key))
            {
                result[key] = Ui.T("Lock Source Policy");
            }
        }

        return result;
    }

    public static string Describe(PolicySettings policy)
    {
        var locked = Sources(policy);
        if (locked.Count == 0)
        {
            return Ui.T("No Lock Source Data");
        }

        var names = locked.Keys.Select(key => Labels.TryGetValue(key, out var label) ? Ui.T(label) : key);
        return Ui.T("Locked By Prefix") + string.Join("、", names);
    }
}
