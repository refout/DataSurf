using DataSurf.Abstractions;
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
            var light = theme.Equals("light", StringComparison.OrdinalIgnoreCase);
            settings.DarkTheme = !light;
            settings.ThemeMode = light ? "light" : "dark";
        }

        // 自检/截图用：用环境变量覆盖启动语言，便于在不写持久化设置的情况下核对 en-US / 伪本地化。
        if (Environment.GetEnvironmentVariable("DS_LANGUAGE") is { Length: > 0 } language)
        {
            settings.Language = Languages.Normalize(language);
        }

        LocalizationService.Instance.Apply(settings.Language);
        ThemeManager.Apply(settings);
        DataSurf.Core.Diagnostics.Log.SetLevel(settings.LogLevel);
        ProviderLimits.ResultRowLimit = ProviderLimits.ClampResultRowLimit(settings.ResultRowLimit);
        return settings;
    }
}
