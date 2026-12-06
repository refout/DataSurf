using DataSurf.Core.Localization;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop;

public partial class App
{

    /// <summary>读取界面偏好，应用主题变体并同步日志级别，返回开窗所需的设置。</summary>
    private static UiSettings CreateSettingsAndApplyTheme()
    {
        var settings = UiSettings.CreateDefault();
        if (Environment.GetEnvironmentVariable("DS_THEME") is { Length: > 0 } theme)
        {
            settings.DarkTheme = !theme.Equals("light", StringComparison.OrdinalIgnoreCase);
        }

        LocalizationService.Instance.Apply(settings.Language);
        ThemeManager.Apply(settings);
        DataSurf.Core.Diagnostics.Log.SetLevel(settings.LogLevel);
        return settings;
    }
}
