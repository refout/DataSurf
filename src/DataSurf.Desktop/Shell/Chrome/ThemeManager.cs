using Avalonia;
using Avalonia.Platform;
using Avalonia.Styling;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>主题切换：FluentAvalonia 变体与自有配色一起换。</summary>
internal static class ThemeManager
{
    /// <summary>按偏好算实际明暗；“跟随系统”读平台主题，读不到按深色。</summary>
    public static bool ResolveDark(UiSettings settings) => settings.ThemeMode.ToLowerInvariant() switch
    {
        "system" => SystemPrefersDark(),
        "light" => false,
        _ => true,
    };

    /// <summary>按给定明暗切换自有配色与 FluentAvalonia 主题变体。</summary>
    /// <param name="dark">为 <see langword="true"/> 用深色，否则用浅色。</param>
    public static void Apply(bool dark)
    {
        Palette.Apply(dark);
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        }
    }

    /// <summary>按偏好设置解析明暗后应用主题。</summary>
    /// <param name="settings">界面偏好。</param>
    public static void Apply(UiSettings settings) => Apply(ResolveDark(settings));

    /// <summary>切换并落盘，返回新的状态说明。跟随系统时切到显式浅色，避免点了没反应。</summary>
    public static string Toggle(UiSettings settings)
    {
        var dark = !ResolveDark(settings);
        settings.ThemeMode = dark ? "dark" : "light";
        settings.DarkTheme = dark;
        Apply(dark);
        settings.Save();
        return dark ? "深色" : "浅色";
    }

    private static bool SystemPrefersDark()
    {
        try
        {
            var platform = Application.Current?.PlatformSettings;
            return platform?.GetColorValues().ThemeVariant != PlatformThemeVariant.Light;
        }
        catch (Exception)
        {
            return true;
        }
    }
}

