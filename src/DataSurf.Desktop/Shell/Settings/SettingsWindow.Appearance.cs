using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private ComboBox _theme = null!;
    private ComboBox _density = null!;
    private ComboBox _material = null!;
    private TextBlock _materialNote = null!;

    // 语言名按惯例保留原生写法，不随界面语言本地化；伪语言标记保留固定口径。
    private static readonly string[] LanguageOptions = ["简体中文", "English", "qps-ploc"];

    private Control BuildAppearancePage()
    {
        _theme = Choice(new[] { Ui.T("Theme System"), Ui.T("Theme Dark"), Ui.T("Theme Light") }, ThemeIndex(_draft.ThemeMode));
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

        _density = Choice(new[] { Ui.T("Density Compact"), Ui.T("Density Standard"), Ui.T("Density Comfortable") }, DensityIndex(_draft.GridRowHeight));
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

        _material = Choice(
            new[] { Ui.T("Material Solid"), Ui.T("Material Mica"), Ui.T("Material Acrylic") },
            MaterialIndex(_draft.WindowMaterial));
        _material.SelectionChanged += (_, _) =>
        {
            _draft.WindowMaterial = _material.SelectedIndex switch
            {
                1 => "mica",
                2 => "acrylic",
                _ => "solid",
            };
            _materialNote.Text = MaterialNote();
            MarkDirty();
        };
        _materialNote = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(180, -4, 0, 0),
            Text = MaterialNote(),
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
            Card(Ui.T("Appearance Card"),
                RegisterRow(AppearancePageKey, Ui.T("Theme"), _theme, "theme", new[] { "theme", "color", "dark", "light" },
                    Ui.T("Theme Hint")),
                RegisterRow(AppearancePageKey, Ui.T("Density"), _density, null, new[] { "density", "row height", "compact" },
                    Ui.T("Density Hint")),
                RegisterRow(AppearancePageKey, Ui.T("Material"), _material, null, new[] { "material", "mica", "acrylic", "blur" },
                    Ui.T("Material Hint"))),
            _materialNote,
            Card(Ui.T("Interface Card"),
                RegisterRow(AppearancePageKey, Ui.T("Interface Font Size"), uiFontSize, null, new[] { "font size", "ui font" },
                    Ui.T("Ui Font Hint")),
                RegisterRow(AppearancePageKey, Ui.T("Tool Window Font"), toolFont, null, new[] { "tool window", "font" },
                    Ui.T("Tool Window Font Hint")),
                RegisterRow(AppearancePageKey, Ui.T("Interface Language"), language, "language", new[] { "language", "locale" },
                    Ui.T("Language Hint"))));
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

    private static int MaterialIndex(string material) => material switch
    {
        "mica" => 1,
        "acrylic" => 2,
        _ => 0,
    };

    private string MaterialNote()
    {
        var caps = MaterialSupport.Detect();
        var (_, reason) = MaterialSupport.Resolve(_draft.WindowMaterial, caps);
        if (reason.Length == 0)
        {
            return Ui.T("Material Hint");
        }

        var reasonText = reason switch
        {
            "non-windows" => Ui.T("Material Fallback NonWindows"),
            "rdp" => Ui.T("Material Fallback Rdp"),
            "high-contrast" => Ui.T("Material Fallback HighContrast"),
            "transparency-off" => Ui.T("Material Fallback Transparency"),
            "win10" => Ui.T("Material Fallback Win10"),
            _ => Ui.T("Material Hint"),
        };
        return Ui.T("Material Fallback Note", reasonText);
    }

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
