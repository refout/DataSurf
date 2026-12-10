namespace DataSurf.Desktop.Shell.Settings.Models;

/// <summary>
/// 设置窗草稿：把控件上的改动先落在这份副本上，Apply 才写回既有偏好存储，
/// Cancel 直接丢弃，不触碰 <see cref="Core.Settings.UiSettings"/>。
/// </summary>
internal sealed class Draft
{
    public string ThemeMode { get; set; } = "dark";

    public string WindowMaterial { get; set; } = "system";

    public double UiFontSize { get; set; } = 12;

    public string ToolWindowFont { get; set; } = string.Empty;

    public double EditorFontSize { get; set; } = 13;

    public string EditorFontFamily { get; set; } = "Cascadia Code, Consolas, Menlo, monospace";

    public double EditorLineHeight { get; set; } = 1.5;

    public bool EditorLigatures { get; set; }

    public string CursorStyle { get; set; } = "line";

    public bool CursorBlink { get; set; } = true;

    public bool FoldingEnabled { get; set; } = true;

    public bool SmartCompletion { get; set; } = true;

    public bool SmartBrackets { get; set; } = true;

    public bool SmartQuotes { get; set; } = true;

    public int EditorTabWidth { get; set; } = 4;

    public bool EditorSoftWrap { get; set; }

    public bool EditorShowWhitespace { get; set; }

    public bool ShowLineNumbers { get; set; } = true;

    public bool CheckErrors { get; set; } = true;

    public bool CheckWarnings { get; set; } = true;

    public int DefaultRowLimit { get; set; } = 500;

    /// <summary>单次结果集读取行数上限；默认 20 000，硬上限 100 万，超出即截断并提示。</summary>
    public int ResultRowLimit { get; set; } = 20_000;

    public int ConnectTimeoutSeconds { get; set; } = 15;

    public int CommandTimeoutSeconds { get; set; }

    public string DriverDirectory { get; set; } = string.Empty;

    public string DefaultSchema { get; set; } = string.Empty;

    public string DefaultDialect { get; set; } = string.Empty;

    public string SchemaSearchPath { get; set; } = string.Empty;

    public string TransactionMode { get; set; } = "auto";

    public bool ConfirmBeforeExecute { get; set; }

    public int GridRowHeight { get; set; } = 28;

    public double GridFontSize { get; set; } = 12;

    /// <summary>IDE 缩放百分比，档位见 <see cref="Core.Settings.UiScale.Levels"/>。</summary>
    public int ZoomPercent { get; set; } = Core.Settings.UiScale.DefaultPercent;

    public bool ValueEditorWrap { get; set; } = true;

    public int ValueEditorMaxLines { get; set; } = 20;

    public string NullDisplay { get; set; } = "NULL";

    public string BinaryDisplay { get; set; } = "hex";

    /// <summary>分页控件位置：gridCenter / gridLeft / gridRight / editorToolbar。</summary>
    public string PagingControlPosition { get; set; } = "gridRight";

    /// <summary>新开网格默认每页行数；0 表示不分页（All）。</summary>
    public int DefaultPageSize { get; set; } = 500;

    // ---- D25 ----

    public bool SortViaOrderBy { get; set; } = true;

    public string NumericPrimaryKeySort { get; set; } = "asc";

    public string SortAppendModifier { get; set; } = "alt";

    public bool SubmitChangesImmediately { get; set; }

    public bool AllowEditJoinQueries { get; set; } = true;

    public bool ShowDmlPreviewBeforeJoinCommit { get; set; } = true;

    public bool OpenSecureLinks { get; set; }

    public bool OpenHttpLinks { get; set; }

    public bool OpenLocalFileLinks { get; set; }

    public bool AssumeHttpWhenProtocolMissing { get; set; }

    public string DateTimeFormat { get; set; } = "yyyy-MM-dd HH:mm:ss";

    public string DateTimeWithZoneFormat { get; set; } = "yyyy-MM-dd HH:mm:ss Z";

    public string TimeFormat { get; set; } = "HH:mm:ss";

    public string TimeWithZoneFormat { get; set; } = "HH:mm:ss Z";

    public string DateFormat { get; set; } = "yyyy-MM-dd";

    public string TimeZoneFormat { get; set; } = "Z";

    public string ExportFormat { get; set; } = "csv";

    public string ExportEncoding { get; set; } = "utf-8";

    public string Keymap { get; set; } = "default";

    public Dictionary<string, string> ShortcutOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string LogLevel { get; set; } = "info";

    public bool RestoreSession { get; set; } = true;

    public string TimeZone { get; set; } = string.Empty;

    public string Language { get; set; } = "zh-CN";

    public string LogDirectory { get; set; } = string.Empty;

    public bool ExportDiagnostics { get; set; }

    /// <summary>筛选 / 排序字段历史保留条数，默认 10。</summary>
    public int FilterHistorySize { get; set; } = 10;

    public static Draft Capture(Core.Settings.UiSettings settings) => new()
    {
        ThemeMode = settings.ThemeMode,
        WindowMaterial = settings.WindowMaterial,
        UiFontSize = settings.UiFontSize,
        ToolWindowFont = settings.ToolWindowFont,
        EditorFontSize = settings.EditorFontSize,
        EditorFontFamily = settings.EditorFontFamily,
        EditorLineHeight = settings.EditorLineHeight,
        EditorLigatures = settings.EditorLigatures,
        CursorStyle = settings.CursorStyle,
        CursorBlink = settings.CursorBlink,
        FoldingEnabled = settings.FoldingEnabled,
        SmartCompletion = settings.SmartCompletion,
        SmartBrackets = settings.SmartBrackets,
        SmartQuotes = settings.SmartQuotes,
        EditorTabWidth = settings.EditorTabWidth,
        EditorSoftWrap = settings.EditorSoftWrap,
        EditorShowWhitespace = settings.EditorShowWhitespace,
        ShowLineNumbers = settings.ShowLineNumbers,
        CheckErrors = settings.CheckErrors,
        CheckWarnings = settings.CheckWarnings,
        DefaultRowLimit = settings.DefaultRowLimit,
        ResultRowLimit = settings.ResultRowLimit,
        ConnectTimeoutSeconds = settings.ConnectTimeoutSeconds,
        CommandTimeoutSeconds = settings.CommandTimeoutSeconds,
        DriverDirectory = settings.DriverDirectory,
        DefaultSchema = settings.DefaultSchema,
        DefaultDialect = settings.DefaultDialect,
        SchemaSearchPath = settings.SchemaSearchPath,
        TransactionMode = settings.TransactionMode,
        ConfirmBeforeExecute = settings.ConfirmBeforeExecute,
        GridRowHeight = settings.GridRowHeight,
        GridFontSize = settings.GridFontSize,
        ZoomPercent = settings.ZoomPercent,
        ValueEditorWrap = settings.ValueEditorWrap,
        ValueEditorMaxLines = settings.ValueEditorMaxLines,
        NullDisplay = settings.NullDisplay,
        BinaryDisplay = settings.BinaryDisplay,
        PagingControlPosition = settings.PagingControlPosition,
        DefaultPageSize = settings.DefaultPageSize,
        SortViaOrderBy = settings.SortViaOrderBy,
        NumericPrimaryKeySort = settings.NumericPrimaryKeySort,
        SortAppendModifier = settings.SortAppendModifier,
        SubmitChangesImmediately = settings.SubmitChangesImmediately,
        AllowEditJoinQueries = settings.AllowEditJoinQueries,
        ShowDmlPreviewBeforeJoinCommit = settings.ShowDmlPreviewBeforeJoinCommit,
        OpenSecureLinks = settings.OpenSecureLinks,
        OpenHttpLinks = settings.OpenHttpLinks,
        OpenLocalFileLinks = settings.OpenLocalFileLinks,
        AssumeHttpWhenProtocolMissing = settings.AssumeHttpWhenProtocolMissing,
        DateTimeFormat = settings.DateTimeFormat,
        DateTimeWithZoneFormat = settings.DateTimeWithZoneFormat,
        TimeFormat = settings.TimeFormat,
        TimeWithZoneFormat = settings.TimeWithZoneFormat,
        DateFormat = settings.DateFormat,
        TimeZoneFormat = settings.TimeZoneFormat,
        ExportFormat = settings.ExportFormat,
        ExportEncoding = settings.ExportEncoding,
        Keymap = settings.Keymap,
        ShortcutOverrides = new Dictionary<string, string>(settings.ShortcutOverrides, StringComparer.OrdinalIgnoreCase),
        LogLevel = settings.LogLevel,
        RestoreSession = settings.RestoreSession,
        TimeZone = settings.TimeZone,
        Language = settings.Language,
        LogDirectory = settings.LogDirectory,
        ExportDiagnostics = settings.ExportDiagnostics,
        FilterHistorySize = settings.FilterHistorySize,
    };

    /// <summary>把草稿写回偏好对象；主题明暗按 ThemeMode 重新折算。纯数据映射，不落盘。</summary>
    public static void ApplyTo(Core.Settings.UiSettings settings, Draft draft)
    {
        settings.ThemeMode = draft.ThemeMode;
        settings.WindowMaterial = draft.WindowMaterial;
        settings.DarkTheme = ThemeManager.ResolveDark(settings);
        settings.UiFontSize = draft.UiFontSize;
        settings.ToolWindowFont = draft.ToolWindowFont;
        settings.EditorFontSize = draft.EditorFontSize;
        settings.EditorFontFamily = draft.EditorFontFamily;
        settings.EditorLineHeight = draft.EditorLineHeight;
        settings.EditorLigatures = draft.EditorLigatures;
        settings.CursorStyle = draft.CursorStyle;
        settings.CursorBlink = draft.CursorBlink;
        settings.FoldingEnabled = draft.FoldingEnabled;
        settings.SmartCompletion = draft.SmartCompletion;
        settings.SmartBrackets = draft.SmartBrackets;
        settings.SmartQuotes = draft.SmartQuotes;
        settings.EditorTabWidth = draft.EditorTabWidth;
        settings.EditorSoftWrap = draft.EditorSoftWrap;
        settings.EditorShowWhitespace = draft.EditorShowWhitespace;
        settings.ShowLineNumbers = draft.ShowLineNumbers;
        settings.CheckErrors = draft.CheckErrors;
        settings.CheckWarnings = draft.CheckWarnings;
        settings.DefaultRowLimit = draft.DefaultRowLimit;
        settings.ResultRowLimit = draft.ResultRowLimit;
        settings.ConnectTimeoutSeconds = draft.ConnectTimeoutSeconds;
        settings.CommandTimeoutSeconds = draft.CommandTimeoutSeconds;
        settings.DriverDirectory = draft.DriverDirectory;
        settings.DefaultSchema = draft.DefaultSchema;
        settings.DefaultDialect = draft.DefaultDialect;
        settings.SchemaSearchPath = draft.SchemaSearchPath;
        settings.TransactionMode = draft.TransactionMode;
        settings.ConfirmBeforeExecute = draft.ConfirmBeforeExecute;
        settings.GridRowHeight = draft.GridRowHeight;
        settings.GridFontSize = draft.GridFontSize;
        settings.ZoomPercent = draft.ZoomPercent;
        settings.ValueEditorWrap = draft.ValueEditorWrap;
        settings.ValueEditorMaxLines = draft.ValueEditorMaxLines;
        settings.NullDisplay = draft.NullDisplay;
        settings.BinaryDisplay = draft.BinaryDisplay;
        settings.PagingControlPosition = draft.PagingControlPosition;
        settings.DefaultPageSize = draft.DefaultPageSize;
        settings.SortViaOrderBy = draft.SortViaOrderBy;
        settings.NumericPrimaryKeySort = draft.NumericPrimaryKeySort;
        settings.SortAppendModifier = draft.SortAppendModifier;
        settings.SubmitChangesImmediately = draft.SubmitChangesImmediately;
        settings.AllowEditJoinQueries = draft.AllowEditJoinQueries;
        settings.ShowDmlPreviewBeforeJoinCommit = draft.ShowDmlPreviewBeforeJoinCommit;
        settings.OpenSecureLinks = draft.OpenSecureLinks;
        settings.OpenHttpLinks = draft.OpenHttpLinks;
        settings.OpenLocalFileLinks = draft.OpenLocalFileLinks;
        settings.AssumeHttpWhenProtocolMissing = draft.AssumeHttpWhenProtocolMissing;
        settings.DateTimeFormat = draft.DateTimeFormat;
        settings.DateTimeWithZoneFormat = draft.DateTimeWithZoneFormat;
        settings.TimeFormat = draft.TimeFormat;
        settings.TimeWithZoneFormat = draft.TimeWithZoneFormat;
        settings.DateFormat = draft.DateFormat;
        settings.TimeZoneFormat = draft.TimeZoneFormat;
        settings.ExportFormat = draft.ExportFormat;
        settings.ExportEncoding = draft.ExportEncoding;
        settings.Keymap = draft.Keymap;
        settings.ShortcutOverrides = new Dictionary<string, string>(draft.ShortcutOverrides, StringComparer.OrdinalIgnoreCase);
        settings.LogLevel = draft.LogLevel;
        settings.RestoreSession = draft.RestoreSession;
        settings.TimeZone = draft.TimeZone;
        settings.Language = draft.Language;
        settings.LogDirectory = draft.LogDirectory;
        settings.ExportDiagnostics = draft.ExportDiagnostics;
        settings.FilterHistorySize = draft.FilterHistorySize;
    }
}
