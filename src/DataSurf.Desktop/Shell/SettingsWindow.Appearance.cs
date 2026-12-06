using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private ComboBox _theme = null!;
    private ComboBox _density = null!;

    private static readonly string[] LanguageOptions = ["简体中文", "English", "qps-ploc 伪语言"];

    private Control BuildAppearancePage()
    {
        _theme = Choice(new[] { "跟随系统", "深色", "浅色" }, ThemeIndex(_draft.ThemeMode));
        _theme.SelectionChanged += (_, _) =>
        {
            _draft.ThemeMode = _theme.SelectedIndex switch
            {
                0 => "system",
                2 => "light",
                _ => "dark",
            };
            // 主题即时预览：只换当前窗口配色，草稿仍等 Apply 落盘。
            var probe = new UiSettings(string.Empty) { ThemeMode = _draft.ThemeMode };
            ThemeManager.Apply(ThemeManager.ResolveDark(probe));
            MarkDirty();
        };

        _density = Choice(new[] { "紧凑", "标准", "宽松" }, DensityIndex(_draft.GridRowHeight));
        _density.SelectionChanged += (_, _) =>
        {
            _draft.GridRowHeight = _density.SelectedIndex switch
            {
                0 => 24,
                1 => 28,
                _ => 36,
            };
            if (_gridRowHeight is not null)
            {
                _gridRowHeight.SelectedIndex = GridHeightIndex(_draft.GridRowHeight);
            }

            MarkDirty();
        };

        var uiFontSize = Choice(new[] { "10", "11", "12", "13", "14", "16" }, UiFontIndex(_draft.UiFontSize));
        uiFontSize.SelectionChanged += (_, _) =>
        {
            _draft.UiFontSize = UiFontValue(uiFontSize.SelectedIndex);
            MarkDirty();
        };

        var toolFont = TextBoxInput(_draft.ToolWindowFont);
        toolFont.TextChanged += (_, _) =>
        {
            _draft.ToolWindowFont = toolFont.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        var language = Choice(LanguageOptions, LanguageIndex(_draft.Language));
        language.SelectionChanged += (_, _) =>
        {
            _draft.Language = LanguageValue(language.SelectedIndex);
            MarkDirty();
        };

        return Page(
            Card("配色",
                RegisterRow(AppearancePageKey, "主题", _theme, "theme", new[] { "主题", "颜色", "theme" },
                    "切换后即时预览；跟随系统读取平台明暗口径。"),
                RegisterRow(AppearancePageKey, "密度", _density, null, new[] { "密度", "density" },
                    "密度落到网格行高，与“Grid & Export”页的行高同步。")),
            Card("界面",
                RegisterRow(AppearancePageKey, "界面字号", uiFontSize, null, new[] { "字号", "界面", "ui font" },
                    "新开的窗口与工具窗按该字号渲染。"),
                RegisterRow(AppearancePageKey, "工具窗字体", toolFont, null, new[] { "工具窗", "字体", "tool window font" },
                    "留空跟随系统默认字体。"),
                RegisterRow(AppearancePageKey, "界面语言", language, "language", new[] { "语言", "language" },
                    "切换后即时生效；尚未抽取的界面文案随后续批次更新。")));
    }

    private static int LanguageIndex(string code) => Languages.Normalize(code) switch
    {
        Languages.EnUs => 1,
        Languages.Pseudo => 2,
        _ => 0,
    };

    private static string LanguageValue(int index) => index switch
    {
        1 => Languages.EnUs,
        2 => Languages.Pseudo,
        _ => Languages.ZhCn,
    };

    private static int ThemeIndex(string mode) => mode.ToLowerInvariant() switch
    {
        "system" => 0,
        "light" => 2,
        _ => 1,
    };

    private static int DensityIndex(int rowHeight) => rowHeight switch
    {
        <= 24 => 0,
        <= 28 => 1,
        _ => 2,
    };

    private static int GridHeightIndex(int rowHeight) => rowHeight switch
    {
        <= 24 => 0,
        <= 28 => 1,
        32 => 2,
        _ => 3,
    };

    private static int UiFontIndex(double size) => size switch
    {
        <= 10 => 0,
        <= 11 => 1,
        <= 12 => 2,
        <= 13 => 3,
        <= 14 => 4,
        _ => 5,
    };

    private static double UiFontValue(int index) => index switch
    {
        0 => 10,
        1 => 11,
        2 => 12,
        3 => 13,
        4 => 14,
        _ => 16,
    };
}
