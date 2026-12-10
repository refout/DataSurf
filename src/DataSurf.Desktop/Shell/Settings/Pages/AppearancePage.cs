using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings.Pages;

/// <summary>
/// 外观页：主题、紧凑度、材质、界面字号、工具窗字体与界面语言；
/// 主题即时预览只换当前窗口配色，草稿仍等 Apply 落盘。
/// </summary>
internal sealed class AppearancePage : ISettingsPage
{
    private ComboBox _theme = null!;
    private ComboBox _density = null!;
    private ComboBox _material = null!;
    private ComboBox _zoom = null!;
    private TextBlock _materialNote = null!;
    private ComboBox _uiFontSize = null!;
    private TextBox _toolWindowFont = null!;
    private ComboBox _language = null!;
    private Draft _draft = null!;

    // 语言名按惯例保留原生写法，不随界面语言本地化；伪语言标记保留固定口径。
    private static readonly string[] LanguageOptions = ["简体中文", "English", "qps-ploc"];

    public string Key => SettingsWindow.AppearancePageKey;

    public string Title => "Appearance";

    public string Icon => "palette";

    public string[] Keywords =>
        ["theme", "color", "density", "font size", "tool window font", "language", "zoom", "缩放"];

    public string Description => "Appearance Page Description";

    public Control BuildContent(SettingsPageContext context)
    {
        _draft = context.Draft;
        return context.Page(BuildAppearanceCard(context), _materialNote, BuildInterfaceCard(context));
    }

    private Control BuildAppearanceCard(SettingsPageContext context)
    {
        var draft = context.Draft;

        _theme = context.Choice(
            new[] { Ui.T("Theme System"), Ui.T("Theme Dark"), Ui.T("Theme Light") },
            ThemeIndex(draft.ThemeMode));
        _theme.SelectionChanged += (_, _) =>
        {
            draft.ThemeMode = _theme.SelectedIndex switch
            {
                0 => "system",
                2 => "light",
                _ => "dark",
            };
            // 主题即时预览：只换当前窗口配色，草稿仍等 Apply 落盘。
            var probe = new UiSettings(string.Empty) { ThemeMode = draft.ThemeMode };
            ThemeManager.Apply(ThemeManager.ResolveDark(probe));
            context.MarkDirty();
        };

        _density = context.Choice(
            new[] { Ui.T("Density Compact"), Ui.T("Density Standard"), Ui.T("Density Comfortable") },
            DensityIndex(draft.GridRowHeight));
        _density.SelectionChanged += (_, _) =>
        {
            draft.GridRowHeight = _density.SelectedIndex switch
            {
                0 => 24,
                1 => 28,
                _ => 36,
            };
            if (context.GridRowHeightField is not null)
            {
                context.GridRowHeightField.SelectedIndex = GridHeightIndex(draft.GridRowHeight);
            }

            context.MarkDirty();
        };
        context.DensityField = _density;

        _material = context.Choice(
            new[] { Ui.T("Material System"), Ui.T("Material Solid"), Ui.T("Material Mica"), Ui.T("Material Acrylic") },
            MaterialIndex(draft.WindowMaterial));
        _material.SelectionChanged += (_, _) =>
        {
            draft.WindowMaterial = _material.SelectedIndex switch
            {
                1 => "solid",
                2 => "mica",
                3 => "acrylic",
                _ => "system",
            };
            _materialNote.Text = MaterialNote(context);
            context.MarkDirty();
        };
        _materialNote = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(180, -4, 0, 0),
            Text = MaterialNote(context),
        };

        _zoom = context.Choice(
            UiScale.Levels.Select(level => level + "%").ToArray(),
            ZoomIndex(draft.ZoomPercent));
        _zoom.SelectionChanged += (_, _) =>
        {
            draft.ZoomPercent = ZoomValue(_zoom.SelectedIndex);
            context.MarkDirty();
        };

        return context.Card(Ui.T("Appearance Card"),
            context.RegisterRow(SettingsWindow.AppearancePageKey, Ui.T("Theme"), _theme, "theme",
                new[] { "theme", "color", "dark", "light" }, Ui.T("Theme Hint")),
            context.RegisterRow(SettingsWindow.AppearancePageKey, Ui.T("Density"), _density, null,
                new[] { "density", "row height", "compact" }, Ui.T("Density Hint")),
            context.RegisterRow(SettingsWindow.AppearancePageKey, Ui.T("Material"), _material, null,
                new[] { "material", "mica", "acrylic", "blur" }, Ui.T("Material Hint")),
            context.RegisterRow(SettingsWindow.AppearancePageKey, Ui.T("IDE Zoom"), _zoom, null,
                new[] { "zoom", "缩放", "ide zoom" }, Ui.T("Zoom Hint")));
    }

    private Control BuildInterfaceCard(SettingsPageContext context)
    {
        _uiFontSize = context.Choice(new[] { "10", "11", "12", "13", "14", "16" }, UiFontIndex(_draft.UiFontSize));
        _uiFontSize.SelectionChanged += (_, _) =>
        {
            _draft.UiFontSize = UiFontValue(_uiFontSize.SelectedIndex);
            context.MarkDirty();
        };

        _toolWindowFont = context.TextBoxInput(_draft.ToolWindowFont);
        _toolWindowFont.TextChanged += (_, _) =>
        {
            SyncToolWindowFontForTest();
            context.MarkDirty();
        };

        _language = context.Choice(LanguageOptions, LanguageIndex(_draft.Language));
        _language.SelectionChanged += (_, _) =>
        {
            _draft.Language = LanguageValue(_language.SelectedIndex);
            context.MarkDirty();
        };

        return context.Card(Ui.T("Interface Card"),
            context.RegisterRow(SettingsWindow.AppearancePageKey, Ui.T("Interface Font Size"), _uiFontSize, null,
                new[] { "font size", "ui font" }, Ui.T("Ui Font Hint")),
            context.RegisterRow(SettingsWindow.AppearancePageKey, Ui.T("Tool Window Font"), _toolWindowFont, null,
                new[] { "tool window", "font" }, Ui.T("Tool Window Font Hint")),
            context.RegisterRow(SettingsWindow.AppearancePageKey, Ui.T("Interface Language"), _language, "language",
                new[] { "language", "locale" }, Ui.T("Language Hint")));
    }

    /// <summary>自检钩子：按口径选中主题项，走下拉事件回写草稿并即时预览；产品代码不得调用。</summary>
    internal void SetThemeModeForTest(string mode) => _theme.SelectedIndex = mode.ToLowerInvariant() switch
    {
        "light" => 2,
        "system" => 0,
        _ => 1,
    };

    /// <summary>自检钩子：暴露缩放下拉，供无头回归核对选项与选中项；产品代码不得调用。</summary>
    internal ComboBox ZoomField => _zoom;

    /// <summary>自检钩子：按口径选中缩放档，走下拉事件回写草稿；产品代码不得调用。</summary>
    internal void SetZoomForTest(int percent) => _zoom.SelectedIndex = ZoomIndex(percent);

    /// <summary>自检钩子：按口径选中界面字号档，走下拉事件回写草稿；产品代码不得调用。</summary>
    internal void SetUiFontSizeForTest(double size) => _uiFontSize.SelectedIndex = UiFontIndex(size);

    /// <summary>自检钩子：写入工具窗字体文本，并按同一口径同步进草稿；产品代码不得调用。</summary>
    internal void SetToolWindowFontForTest(string font)
    {
        _toolWindowFont.Text = font;
        SyncToolWindowFontForTest();
    }

    /// <summary>
    /// 自检接缝：把工具窗字体控件当前值同步进草稿。未挂载到可视树时文本框 TextChanged 不触发，
    /// 无头回归经此接缝走与事件处理器相同的写入口径；产品代码不得调用。
    /// </summary>
    internal void SyncToolWindowFontForTest() =>
        _draft.ToolWindowFont = _toolWindowFont.Text?.Trim() ?? string.Empty;

    /// <summary>自检钩子：暴露工具窗字体文本框，供无头回读控件文本；产品代码不得调用。</summary>
    internal TextBox ToolWindowFontField => _toolWindowFont;

    /// <summary>自检钩子：按口径选中界面语言，走下拉事件回写草稿；产品代码不得调用。</summary>
    internal void SetLanguageForTest(string code) => _language.SelectedIndex = LanguageIndex(code);

    /// <summary>自检钩子：按行高口径选中紧凑度档，走下拉事件回写草稿；产品代码不得调用。</summary>
    internal void SetDensityForTest(int rowHeight) => _density.SelectedIndex = DensityIndex(rowHeight);

    private static int ZoomIndex(int percent)
    {
        var clamped = UiScale.Clamp(percent);
        var exact = Array.IndexOf(UiScale.Levels, clamped);
        if (exact >= 0)
        {
            return exact;
        }

        var best = 0;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < UiScale.Levels.Length; i++)
        {
            var distance = Math.Abs(UiScale.Levels[i] - clamped);
            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }

        return best;
    }

    private static int ZoomValue(int index) => UiScale.Levels[Math.Clamp(index, 0, UiScale.Levels.Length - 1)];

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
        "solid" => 1,
        "mica" => 2,
        "acrylic" => 3,
        _ => 0,
    };

    private string MaterialNote(SettingsPageContext context)
    {
        var snapshot = MaterialSupport.Detect();
        var (resolved, reason) = MaterialSupport.Resolve(context.Draft.WindowMaterial, snapshot);
        var current = Ui.T("Material Current", MaterialLabel(resolved));
        if (reason.Length == 0)
        {
            return current;
        }

        return current + " · " + Ui.T("Material Fallback Note", ReasonText(reason));
    }

    private static string MaterialLabel(string material) => material switch
    {
        "mica" => Ui.T("Material Mica"),
        "acrylic" => Ui.T("Material Acrylic"),
        _ => Ui.T("Material Solid"),
    };

    private static string ReasonText(string reason) => reason switch
    {
        "PLATFORM_NOT_WIN11" => Ui.T("Material Fallback NonWindows"),
        "RDP_SESSION" => Ui.T("Material Fallback Rdp"),
        "HIGH_CONTRAST" => Ui.T("Material Fallback HighContrast"),
        "TRANSPARENCY_OFF" => Ui.T("Material Fallback Transparency"),
        _ => Ui.T("Material Hint"),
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
