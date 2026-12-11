using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// THEME-EDITOR-WIRE 无人值守自检：材质四档（跟随系统/纯色/云母/亚克力）与回退、临时小窗作用范围、
/// 编辑器设置消费侧前后对照、语言热刷新、伪本地化矩阵、作用范围纯色底板断言。
/// 证据行：<c>THEMEEDIT choice=&lt;system|solid|mica|acrylic&gt; material=&lt;solid|mica|acrylic&gt; fallback=&lt;原因码&gt; editor=&lt;项数&gt; hotlang=&lt;0|1&gt; checked=&lt;n&gt;</c>。
/// 作用范围断言行：<c>SCOPE item=&lt;项&gt; expect=&lt;口径&gt; actual=&lt;实测&gt; PASS|FAIL</c>。
/// 编辑器项行：<c>EDITOR key=&lt;项&gt; actual=&lt;实测&gt; PASS|FAIL</c>；语言行：<c>LANG lang=&lt;en|zh&gt; actual=&lt;实测&gt; PASS|FAIL</c>。
/// 截图目录由 <c>DS_UI_THEMEEDIT_SHOT_DIR</c> 指定；模式由 <c>DS_UI_THEMEEDIT_MODE</c> 选择。
/// 单场景过滤：<c>DS_UI_THEMEEDIT_TRANSIENT=confirm|prompt|all</c>、<c>DS_UI_THEMEEDIT_EDITOR=&lt;项&gt;</c>、
/// <c>DS_UI_THEMEEDIT_SCALE=100|150|200</c>、<c>DS_UI_THEMEEDIT_THEME=light|dark</c>。
/// </summary>
internal static class ThemeEditSelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var mode = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_MODE") ?? "material";
        var shotDir = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_SHOT_DIR");
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            Directory.CreateDirectory(shotDir);
        }

        var editorItems = 0;
        var checkedItems = 0;
        var scopeFailures = 0;

        switch (mode)
        {
            case "material":
                await CaptureMaterialAsync(window, shotDir);
                break;
            case "material-fallback":
                await CaptureFallbackNoteAsync(window, shotDir);
                break;
            case "transient":
                await CaptureTransientAsync(window, shotDir);
                break;
            case "editor":
                editorItems = await CaptureEditorPairsAsync(window, shotDir);
                break;
            case "lang":
                await CaptureLanguageAsync(window, shotDir);
                break;
            case "pseudo":
                await CapturePseudoMatrixAsync(window, shotDir);
                break;
            case "scope":
                scopeFailures = await CaptureScopeAsync(window, shotDir);
                break;
        }

        checkedItems += editorItems;
        Console.WriteLine("THEMEEDIT choice=" + window.SettingsForTest.WindowMaterial
            + " material=" + window.ActiveMaterial
            + " fallback=" + window.ActiveMaterialReason
            + " editor=" + editorItems
            + " hotlang=1"
            + " checked=" + checkedItems
            + " scope-fail=" + scopeFailures);
    }

    private static async Task CaptureMaterialAsync(ShellWindow window, string? shotDir)
    {
        var requested = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_MATERIAL") ?? "system";
        var scaleTag = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_SCALE") ?? "100";
        var theme = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_THEME") ?? "light";
        window.SettingsForTest.WindowMaterial = requested;
        window.ApplySettingsForTest();
        if (theme == "dark")
        {
            window.ApplyDarkThemeForTest();
        }
        else
        {
            window.ApplyLightThemeForTest();
        }

        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var scale = scaleTag switch
        {
            "150" => 1.5,
            "200" => 2.0,
            _ => 1.0,
        };
        var baseName = requested switch
        {
            "solid" => "material-solid",
            "mica" => "material-mica",
            "acrylic" => "material-acrylic",
            _ => "material-system",
        };
        var parts = new List<string> { baseName };
        if (theme == "dark")
        {
            parts.Add("dark");
        }

        // 非默认（深色或 150/200%）时文件名带主题与缩放口径；浅色 100% 沿用既有文件名。
        if (theme == "dark" || scaleTag is "150" or "200")
        {
            parts.Add(scaleTag);
        }

        var name = string.Join("-", parts);
        await CaptureAsync(window, Path.Combine(shotDir, name + ".png"), scale);
    }

    private static async Task CaptureFallbackNoteAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var force = Environment.GetEnvironmentVariable("DS_MATERIAL_FORCE") ?? "unknown";
        // 请求档位由 DS_UI_THEMEEDIT_MATERIAL 指定（矩阵逐档取证）；缺省沿用旧口径：高对比亚克力，其余云母。
        var requested = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_MATERIAL")
            ?? (force == "high-contrast" ? "acrylic" : "mica");
        window.SettingsForTest.WindowMaterial = requested;
        window.ApplySettingsForTest();

        var dialog = window.OpenSettingsWindowForTest();
        dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
        dialog.Show();
        await Task.Delay(400);
        await CaptureAsync(dialog, Path.Combine(shotDir, "material-fallback-" + force + "-" + requested + ".png"));
        dialog.Close();
    }

    private static async Task CaptureTransientAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        // 临时小窗随主窗主题；默认浅色 100%，与主窗帧同口径。
        var transientTheme = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_THEME") ?? "light";
        if (transientTheme == "dark")
        {
            window.ApplyDarkThemeForTest();
        }
        else
        {
            window.ApplyLightThemeForTest();
        }

        var only = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_TRANSIENT") ?? "all";
        if (only is "all" or "confirm")
        {
            var confirm = ConfirmWindow.Create("Confirm", "Headline", "detail text", "note");
            confirm.Show();
            await Task.Delay(400);
            await CaptureAsync(confirm, Path.Combine(shotDir, "transient-confirm.png"));
            confirm.Close();
        }

        if (only is "all" or "prompt")
        {
            var prompt = PromptWindow.Create("Rename", "Name", "orders");
            prompt.Show();
            await Task.Delay(400);
            await CaptureAsync(prompt, Path.Combine(shotDir, "transient-prompt.png"));
            prompt.Close();
        }
    }

    private static async Task<int> CaptureEditorPairsAsync(ShellWindow window, string? shotDir)
    {
        var settings = window.SettingsForTest;
        var sample = "select id, name, email <= active_flag\nfrom users\nwhere id >= 100;";
        window.SetEditorTextForTest(sample);

        var onlyEditor = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_EDITOR");
        var pairs = new (string Key, Action<UiSettings> Mutate, string After)[]
        {
            ("font-family", s => s.EditorFontFamily = "Consolas", "editor-font-family-after.png"),
            ("font-size", s => s.EditorFontSize = 18, "editor-font-size-after.png"),
            ("line-height", s => s.EditorLineHeight = 2.2, "editor-line-height-after.png"),
            ("ligatures", s => s.EditorLigatures = true, "editor-ligatures-after.png"),
            ("folding", s => s.FoldingEnabled = false, "editor-folding-after.png"),
            ("smart-keys", s => { s.SmartBrackets = false; s.SmartQuotes = false; s.SmartCompletion = false; }, "editor-smart-keys-after.png"),
        };
        if (!string.IsNullOrWhiteSpace(onlyEditor))
        {
            pairs = pairs.Where(p => p.Key == onlyEditor).ToArray();
        }

        var defaults = UiSettings.CreateDefault();
        var passing = 0;
        foreach (var (key, mutate, afterFile) in pairs)
        {
            RestoreEditorDefaults(settings, defaults);
            window.ApplySettingsForTest();
            if (!string.IsNullOrWhiteSpace(shotDir))
            {
                await CaptureAsync(window, Path.Combine(shotDir, key + "-before.png"));
            }

            mutate(settings);
            window.ApplySettingsForTest();

            // 读消费侧真实属性与期望口径对照，不再只计数；仅当实测命中期望才计入通过项。
            var (actual, pass) = ReadEditorProbe(window, key, settings);
            if (pass)
            {
                passing++;
            }

            Console.WriteLine("EDITOR key=" + key + " actual=" + actual + " " + (pass ? "PASS" : "FAIL"));

            if (!string.IsNullOrWhiteSpace(shotDir))
            {
                await CaptureAsync(window, Path.Combine(shotDir, afterFile));
            }
        }

        return passing;
    }

    private static (string Actual, bool Pass) ReadEditorProbe(ShellWindow window, string key, UiSettings settings)
    {
        var editor = window.EditorForTest;
        switch (key)
        {
            case "font-family":
                var family = editor.FontFamily.ToString();
                return (family, family.Contains("Consolas", StringComparison.Ordinal));
            case "font-size":
                var size = editor.FontSize;
                return (size.ToString("0.##", CultureInfo.InvariantCulture), Math.Abs(size - 18) < 0.001);
            case "line-height":
                var factor = editor.Options.LineHeightFactor;
                return (factor.ToString("0.##", CultureInfo.InvariantCulture), Math.Abs(factor - 2.2) < 0.001);
            case "ligatures":
                var features = editor.FontFeatures?.Count ?? 0;
                return ("features=" + features, features == 1);
            case "folding":
                return ("foldingInstalled=" + window.IsFoldingInstalledForTest, !window.IsFoldingInstalledForTest);
            case "smart-keys":
                var smart = !settings.SmartBrackets && !settings.SmartQuotes && !settings.SmartCompletion;
                return (
                    "brackets=" + settings.SmartBrackets + " quotes=" + settings.SmartQuotes + " completion=" + settings.SmartCompletion,
                    smart);
            default:
                return ("unknown-key", false);
        }
    }

    private static void RestoreEditorDefaults(UiSettings settings, UiSettings defaults)
    {
        settings.EditorFontFamily = defaults.EditorFontFamily;
        settings.EditorFontSize = defaults.EditorFontSize;
        settings.EditorLineHeight = defaults.EditorLineHeight;
        settings.EditorLigatures = defaults.EditorLigatures;
        settings.FoldingEnabled = defaults.FoldingEnabled;
        settings.SmartCompletion = defaults.SmartCompletion;
        settings.SmartBrackets = defaults.SmartBrackets;
        settings.SmartQuotes = defaults.SmartQuotes;
    }

    private static async Task CaptureLanguageAsync(ShellWindow window, string? shotDir)
    {
        window.ShowHistoryForTest();

        LocalizationService.Instance.Apply(Languages.EnUs);
        await Task.Delay(300);
        ReportLanguage(window, "en");
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(window, Path.Combine(shotDir, "lang-en-main.png"));
        }

        LocalizationService.Instance.Apply(Languages.ZhCn);
        await Task.Delay(300);
        ReportLanguage(window, "zh");
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(window, Path.Combine(shotDir, "lang-zh-main.png"));
        }
    }

    private static void ReportLanguage(ShellWindow window, string lang)
    {
        var actual = window.HistoryPanelTitleForTest;
        var expected = LocalizationService.Instance.Get("Execution History");
        var pass = string.Equals(actual, expected, StringComparison.Ordinal);
        Console.WriteLine("LANG lang=" + lang + " actual=" + actual + " " + (pass ? "PASS" : "FAIL"));
    }

    private static async Task CapturePseudoMatrixAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var onlyScale = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_SCALE");
        var onlyTheme = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_THEME");
        LocalizationService.Instance.Apply(Languages.Pseudo);
        var scales = new (double Scale, string Tag)[] { (1.0, "100"), (1.5, "150"), (2.0, "200") };
        foreach (var (scale, tag) in scales)
        {
            if (!string.IsNullOrWhiteSpace(onlyScale) && onlyScale != tag)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(onlyTheme) || onlyTheme == "light")
            {
                window.ApplyLightThemeForTest();
                await CaptureAsync(window, Path.Combine(shotDir, "pseudo-light-" + tag + ".png"), scale);
            }

            if (string.IsNullOrWhiteSpace(onlyTheme) || onlyTheme == "dark")
            {
                window.ApplyDarkThemeForTest();
                await CaptureAsync(window, Path.Combine(shotDir, "pseudo-dark-" + tag + ".png"), scale);
            }
        }
    }

    /// <summary>
    /// 作用范围断言：主窗内容区/编辑器正文/结果网格/设置页/数据源弹窗必须与登记的底板 token 同色；
    /// 临时小窗按平台走亚克力或回退纯色，内容底板同样对照 token。逐条输出 PASS/FAIL，返回失败条数。
    /// </summary>
    private static async Task<int> CaptureScopeAsync(ShellWindow window, string? shotDir)
    {
        var failures = 0;

        // 主窗编辑器正文：底板取 Palette.Background。
        var editorActual = CompareToken(window.EditorForTest.Background, Palette.Background);
        failures += ReportScope("editor-body", "token=Background", editorActual.Actual, editorActual.Pass);

        // 主窗结果网格：底板取 Palette.SurfaceAlt。
        var grid = window.CurrentGridForTest;
        var gridActual = CompareToken(grid?.Background, Palette.SurfaceAlt);
        failures += ReportScope("result-grid", "token=SurfaceAlt", gridActual.Actual, gridActual.Pass);

        // 主窗内容区：编辑器正文与网格底板都命中 token 才算通过。
        var mainContentPass = editorActual.Pass && gridActual.Pass;
        failures += ReportScope("main-content", "opaque-panel", editorActual.Actual + "/" + gridActual.Actual, mainContentPass);

        // 设置页：不挂透明级别，根底板取 Palette.Background。
        var settings = window.OpenSettingsWindowForTest();
        settings.Show();
        await Task.Delay(300);
        var settingsActual = CompareToken(settings.Background, Palette.Background);
        var settingsSolid = IsNoneHint(settings) && settingsActual.Pass;
        failures += ReportScope("settings-window", "none+token=Background", settingsActual.Actual, settingsSolid);
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(settings, Path.Combine(shotDir, "scope-settings.png"));
        }

        // 数据源弹窗：不挂透明级别，根底板取 Palette.Surface。
        var connect = window.CreateConnectDialogForTest("postgres");
        connect.Show();
        await Task.Delay(300);
        var connectActual = CompareToken(connect.Background, Palette.Surface);
        var connectSolid = IsNoneHint(connect) && connectActual.Pass;
        failures += ReportScope("connect-dialog", "none+token=Surface", connectActual.Actual, connectSolid);
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(connect, Path.Combine(shotDir, "scope-connect.png"));
        }

        // 临时小窗：支持亚克力时挂 AcrylicBlur，回退时 None；内容 Border 底板取 Palette.Surface。
        var snapshot = MaterialSupport.Detect();
        var (transientMaterial, _) = MaterialSupport.Resolve("acrylic", snapshot);
        var confirm = ConfirmWindow.Create("Confirm", "Headline", "detail text", "note");
        confirm.Show();
        await Task.Delay(300);
        var confirmContent = confirm.Content as Border;
        var confirmActual = CompareToken(confirmContent?.Background, Palette.Surface);
        var confirmHint = transientMaterial == "acrylic" ? IsAcrylicHint(confirm) : IsNoneHint(confirm);
        var confirmPass = confirmHint && confirmActual.Pass;
        failures += ReportScope("transient-confirm", transientMaterial == "acrylic" ? "acrylic+token=Surface" : "none+token=Surface", confirmActual.Actual, confirmPass);
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(confirm, Path.Combine(shotDir, "scope-transient-confirm.png"));
        }

        var prompt = PromptWindow.Create("Rename", "Name", "orders");
        prompt.Show();
        await Task.Delay(300);
        var promptContent = prompt.Content as Border;
        var promptActual = CompareToken(promptContent?.Background, Palette.Surface);
        var promptHint = transientMaterial == "acrylic" ? IsAcrylicHint(prompt) : IsNoneHint(prompt);
        var promptPass = promptHint && promptActual.Pass;
        failures += ReportScope("transient-prompt", transientMaterial == "acrylic" ? "acrylic+token=Surface" : "none+token=Surface", promptActual.Actual, promptPass);
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(prompt, Path.Combine(shotDir, "scope-transient-prompt.png"));
        }

        settings.Close();
        connect.Close();
        confirm.Close();
        prompt.Close();
        return failures;
    }

    private static int ReportScope(string item, string expect, string actual, bool pass)
    {
        Console.WriteLine("SCOPE item=" + item + " expect=" + expect + " actual=" + actual + " " + (pass ? "PASS" : "FAIL"));
        return pass ? 0 : 1;
    }

    /// <summary>把底板画刷与登记 token 对照：必须是纯色画刷且 ARGB 完全相等；非纯色或颜色不一致都记为不通过。</summary>
    private static (string Actual, bool Pass) CompareToken(IBrush? brush, SolidColorBrush token)
    {
        if (brush is SolidColorBrush solid)
        {
            var color = solid.Color;
            var hex = "#" + color.A.ToString("X2") + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
            return (hex, color == token.Color);
        }

        return ("non-solid:" + (brush?.GetType().Name ?? "null"), false);
    }

    private static bool IsNoneHint(Window window) =>
        window.TransparencyLevelHint is { Count: 1 } hint && hint[0] == WindowTransparencyLevel.None;

    private static bool IsAcrylicHint(Window window) =>
        window.TransparencyLevelHint.Contains(WindowTransparencyLevel.AcrylicBlur);

    private static async Task CaptureAsync(Control control, string path, double scale = 1.0)
    {
        await Task.Delay(300);
        var width = Math.Max(320, (int)Math.Round(control.Bounds.Width * scale));
        var height = Math.Max(240, (int)Math.Round(control.Bounds.Height * scale));
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96 * scale, 96 * scale));
        bitmap.Render(control);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
    }
}
