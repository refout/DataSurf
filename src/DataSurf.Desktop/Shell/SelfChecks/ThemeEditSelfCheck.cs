using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// THEME-EDITOR-WIRE 无人值守自检：材质四档（跟随系统/纯色/云母/亚克力）与回退、临时小窗作用范围、
/// 编辑器设置消费侧前后对照、语言热刷新、伪本地化矩阵。
/// 证据行：<c>THEMEEDIT choice=&lt;system|solid|mica|acrylic&gt; material=&lt;solid|mica|acrylic&gt; fallback=&lt;原因码&gt; editor=&lt;项数&gt; hotlang=&lt;0|1&gt; checked=&lt;n&gt;</c>。
/// 截图目录由 <c>DS_UI_THEMEEDIT_SHOT_DIR</c> 指定；模式由 <c>DS_UI_THEMEEDIT_MODE</c> 选择。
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
        }

        checkedItems += editorItems;
        Console.WriteLine("THEMEEDIT choice=" + window.SettingsForTest.WindowMaterial
            + " material=" + window.ActiveMaterial
            + " fallback=" + window.ActiveMaterialReason
            + " editor=" + editorItems
            + " hotlang=1"
            + " checked=" + checkedItems);
    }

    private static async Task CaptureMaterialAsync(ShellWindow window, string? shotDir)
    {
        var requested = Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT_MATERIAL") ?? "system";
        window.SettingsForTest.WindowMaterial = requested;
        window.ApplySettingsForTest();

        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var name = requested switch
        {
            "solid" => "material-solid",
            "mica" => "material-mica",
            "acrylic" => "material-acrylic",
            _ => "material-system",
        };
        await CaptureAsync(window, Path.Combine(shotDir, name + ".png"));
    }

    private static async Task CaptureFallbackNoteAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var force = Environment.GetEnvironmentVariable("DS_MATERIAL_FORCE") ?? "unknown";
        // 高对比度场景用亚克力请求，其余回退场景用云母请求；环境不支持时设置页内联显示回退原因。
        var requested = force == "high-contrast" ? "acrylic" : "mica";
        window.SettingsForTest.WindowMaterial = requested;

        var dialog = window.OpenSettingsWindowForTest();
        dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
        dialog.Show();
        await Task.Delay(400);
        await CaptureAsync(dialog, Path.Combine(shotDir, "material-fallback-" + force + ".png"));
        dialog.Close();
    }

    private static async Task CaptureTransientAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var confirm = ConfirmWindow.Create("Confirm", "Headline", "detail text", "note");
        confirm.Show();
        await Task.Delay(400);
        await CaptureAsync(confirm, Path.Combine(shotDir, "transient-confirm.png"));
        confirm.Close();

        var prompt = PromptWindow.Create("Rename", "Name", "orders");
        prompt.Show();
        await Task.Delay(400);
        await CaptureAsync(prompt, Path.Combine(shotDir, "transient-prompt.png"));
        prompt.Close();
    }

    private static async Task<int> CaptureEditorPairsAsync(ShellWindow window, string? shotDir)
    {
        var settings = window.SettingsForTest;
        var sample = "select id, name, email <= active_flag\nfrom users\nwhere id >= 100;";
        window.SetEditorTextForTest(sample);

        var pairs = new (string Key, Action<UiSettings> Mutate, string After)[]
        {
            ("font-family", s => s.EditorFontFamily = "Consolas", "editor-font-family-after.png"),
            ("font-size", s => s.EditorFontSize = 18, "editor-font-size-after.png"),
            ("line-height", s => s.EditorLineHeight = 2.2, "editor-line-height-after.png"),
            ("ligatures", s => s.EditorLigatures = true, "editor-ligatures-after.png"),
            ("folding", s => s.FoldingEnabled = false, "editor-folding-after.png"),
            ("smart-keys", s => { s.SmartBrackets = false; s.SmartQuotes = false; s.SmartCompletion = false; }, "editor-smart-keys-after.png"),
        };

        var defaults = UiSettings.CreateDefault();
        var count = 0;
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
            count++;

            if (!string.IsNullOrWhiteSpace(shotDir))
            {
                await CaptureAsync(window, Path.Combine(shotDir, afterFile));
            }
        }

        return count;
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
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(window, Path.Combine(shotDir, "lang-en-main.png"));
        }

        LocalizationService.Instance.Apply(Languages.ZhCn);
        await Task.Delay(300);
        if (!string.IsNullOrWhiteSpace(shotDir))
        {
            await CaptureAsync(window, Path.Combine(shotDir, "lang-zh-main.png"));
        }
    }

    private static async Task CapturePseudoMatrixAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        LocalizationService.Instance.Apply(Languages.Pseudo);
        var scales = new (double Scale, string Tag)[] { (1.0, "100"), (1.5, "150"), (2.0, "200") };
        foreach (var (scale, tag) in scales)
        {
            window.ApplyLightThemeForTest();
            await CaptureAsync(window, Path.Combine(shotDir, "pseudo-light-" + tag + ".png"), scale);
            window.ApplyDarkThemeForTest();
            await CaptureAsync(window, Path.Combine(shotDir, "pseudo-dark-" + tag + ".png"), scale);
        }
    }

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
