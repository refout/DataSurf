namespace DataSurf.Desktop.Shell;

/// <summary>
/// 设置窗草稿：把控件上的改动先落在这份副本上，Apply 才写回既有偏好存储，
/// Cancel 直接丢弃，不触碰 <see cref="Core.Settings.UiSettings"/>。
/// </summary>
internal sealed class Draft
{
    public string ThemeMode { get; set; } = "dark";

    public double EditorFontSize { get; set; } = 13;

    public bool ShowLineNumbers { get; set; } = true;

    public bool CheckErrors { get; set; } = true;

    public bool CheckWarnings { get; set; } = true;

    public int DefaultRowLimit { get; set; } = 500;

    public int ConnectTimeoutSeconds { get; set; } = 15;

    public int CommandTimeoutSeconds { get; set; }

    public int GridRowHeight { get; set; } = 28;

    public double GridFontSize { get; set; } = 12;

    public string ExportFormat { get; set; } = "csv";

    public string ExportEncoding { get; set; } = "utf-8";

    public string Keymap { get; set; } = "default";

    public string LogLevel { get; set; } = "info";

    public bool RestoreSession { get; set; } = true;

    public string TimeZone { get; set; } = string.Empty;

    public string Language { get; set; } = "zh-CN";

    public static Draft Capture(Core.Settings.UiSettings settings) => new()
    {
        ThemeMode = settings.ThemeMode,
        EditorFontSize = settings.EditorFontSize,
        ShowLineNumbers = settings.ShowLineNumbers,
        CheckErrors = settings.CheckErrors,
        CheckWarnings = settings.CheckWarnings,
        DefaultRowLimit = settings.DefaultRowLimit,
        ConnectTimeoutSeconds = settings.ConnectTimeoutSeconds,
        CommandTimeoutSeconds = settings.CommandTimeoutSeconds,
        GridRowHeight = settings.GridRowHeight,
        GridFontSize = settings.GridFontSize,
        ExportFormat = settings.ExportFormat,
        ExportEncoding = settings.ExportEncoding,
        Keymap = settings.Keymap,
        LogLevel = settings.LogLevel,
        RestoreSession = settings.RestoreSession,
        TimeZone = settings.TimeZone,
        Language = settings.Language,
    };

    /// <summary>把草稿写回偏好对象；主题明暗按 ThemeMode 重新折算。纯数据映射，不落盘。</summary>
    public static void ApplyTo(Core.Settings.UiSettings settings, Draft draft)
    {
        settings.ThemeMode = draft.ThemeMode;
        settings.DarkTheme = ThemeManager.ResolveDark(settings);
        settings.EditorFontSize = draft.EditorFontSize;
        settings.ShowLineNumbers = draft.ShowLineNumbers;
        settings.CheckErrors = draft.CheckErrors;
        settings.CheckWarnings = draft.CheckWarnings;
        settings.DefaultRowLimit = draft.DefaultRowLimit;
        settings.ConnectTimeoutSeconds = draft.ConnectTimeoutSeconds;
        settings.CommandTimeoutSeconds = draft.CommandTimeoutSeconds;
        settings.GridRowHeight = draft.GridRowHeight;
        settings.GridFontSize = draft.GridFontSize;
        settings.ExportFormat = draft.ExportFormat;
        settings.ExportEncoding = draft.ExportEncoding;
        settings.Keymap = draft.Keymap;
        settings.LogLevel = draft.LogLevel;
        settings.RestoreSession = draft.RestoreSession;
        settings.TimeZone = draft.TimeZone;
        settings.Language = draft.Language;
    }
}
