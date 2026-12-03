using Avalonia;
using Avalonia.Styling;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop;

/// <summary>主题切换：FluentAvalonia 变体与自有配色一起换。</summary>
internal static class ThemeManager
{
    public static void Apply(bool dark)
    {
        Palette.Apply(dark);
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        }
    }

    /// <summary>切换并落盘，返回新的状态说明。</summary>
    public static string Toggle(UiSettings settings)
    {
        settings.DarkTheme = !settings.DarkTheme;
        Apply(settings.DarkTheme);
        settings.Save();
        return settings.DarkTheme ? "深色" : "浅色";
    }
}
