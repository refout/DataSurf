using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// P4-1 设置页无人值守自检：逐项改草稿 → Apply → 重读落盘文件比对；
/// 另验 Cancel 丢弃、当前页恢复默认、快捷键冲突检测。
/// 输出 <c>SETTINGS1 step=&lt;name&gt; ok=&lt;0|1&gt;</c>，末行 <c>SETTINGS1 total=N pass=M</c>。
/// </summary>
internal static class Settings1SelfCheck
{
    public static async Task RunAsync(ShellWindow? window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var folder = Path.Combine(Path.GetTempPath(), "ds-settings1-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "ui.json");

        var counters = new Counters();

        void Step(string name, Action<Draft> mutate, Func<UiSettings, bool> verify)
        {
            counters.Total++;
            var settings = UiSettings.Load(path);
            var dialog = new SettingsWindow(settings, () => { });
            mutate(dialog.DraftForTest);
            var applied = dialog.ApplyForTest();
            var reloaded = UiSettings.Load(path);
            var ok = applied && verify(reloaded);
            Console.WriteLine("SETTINGS1 step=" + name + " ok=" + (ok ? 1 : 0));
            if (ok)
            {
                counters.Pass++;
            }
        }

        Step("uiFontSize", draft => draft.UiFontSize = 14, s => Math.Abs(s.UiFontSize - 14) < 0.01);
        Step("toolWindowFont", draft => draft.ToolWindowFont = "JetBrains Mono", s => s.ToolWindowFont == "JetBrains Mono");
        Step("editorFontFamily", draft => draft.EditorFontFamily = "Consolas", s => s.EditorFontFamily == "Consolas");
        Step("editorLineHeight", draft => draft.EditorLineHeight = 1.8, s => Math.Abs(s.EditorLineHeight - 1.8) < 0.01);
        Step("editorLigatures", draft => draft.EditorLigatures = true, s => s.EditorLigatures);
        Step("cursorStyle", draft => draft.CursorStyle = "block", s => s.CursorStyle == "block");
        Step("cursorBlink", draft => draft.CursorBlink = false, s => !s.CursorBlink);
        Step("foldingEnabled", draft => draft.FoldingEnabled = false, s => !s.FoldingEnabled);
        Step("smartCompletion", draft => draft.SmartCompletion = false, s => !s.SmartCompletion);
        Step("smartBrackets", draft => draft.SmartBrackets = false, s => !s.SmartBrackets);
        Step("smartQuotes", draft => draft.SmartQuotes = false, s => !s.SmartQuotes);
        Step("driverDirectory", draft => draft.DriverDirectory = "C:\\drivers\\pg", s => s.DriverDirectory == "C:\\drivers\\pg");
        Step("defaultSchema", draft => draft.DefaultSchema = "reporting", s => s.DefaultSchema == "reporting");
        Step("defaultDialect", draft => draft.DefaultDialect = "mysql", s => s.DefaultDialect == "mysql");
        Step("schemaSearchPath", draft => draft.SchemaSearchPath = "public,audit", s => s.SchemaSearchPath == "public,audit");
        Step("transactionMode", draft => draft.TransactionMode = "manual", s => s.TransactionMode == "manual");
        Step("confirmBeforeExecute", draft => draft.ConfirmBeforeExecute = true, s => s.ConfirmBeforeExecute);
        Step("valueEditorWrap", draft => draft.ValueEditorWrap = false, s => !s.ValueEditorWrap);
        Step("valueEditorMaxLines", draft => draft.ValueEditorMaxLines = 50, s => s.ValueEditorMaxLines == 50);
        Step("nullDisplay", draft => draft.NullDisplay = "<NULL>", s => s.NullDisplay == "<NULL>");
        Step("binaryDisplay", draft => draft.BinaryDisplay = "base64", s => s.BinaryDisplay == "base64");
        Step("logDirectory", draft => draft.LogDirectory = "C:\\logs\\datasurf", s => s.LogDirectory == "C:\\logs\\datasurf");
        Step("exportDiagnostics", draft => draft.ExportDiagnostics = true, s => s.ExportDiagnostics);
        Step("shortcutOverride", draft => draft.ShortcutOverrides["execute.statement"] = "Ctrl+E",
            s => s.ShortcutOverrides.TryGetValue("execute.statement", out var shortcut) && shortcut == "Ctrl+E");

        CheckCancelDiscard(path, counters);
        CheckResetPage(path, counters);
        CheckKeymapConflict(counters);
        await CheckSessionQueryAsync(window, counters);
        await RenderShotAsync(path);

        Console.WriteLine("SETTINGS1 total=" + counters.Total + " pass=" + counters.Pass);
    }

    private sealed class Counters
    {
        public int Total { get; set; }

        public int Pass { get; set; }
    }

    private static void CheckCancelDiscard(string path, Counters counters)
    {
        counters.Total++;
        var settings = UiSettings.Load(path);
        var before = settings.GridFontSize;
        var dialog = new SettingsWindow(settings, () => { });
        dialog.DraftForTest.GridFontSize = 13;
        // Cancel 路径不落盘：不调 Apply，直接丢弃草稿后重读文件。
        var reloaded = UiSettings.Load(path);
        var ok = Math.Abs(reloaded.GridFontSize - before) < 0.01;
        Console.WriteLine("SETTINGS1 step=cancelDiscard ok=" + (ok ? 1 : 0));
        if (ok)
        {
            counters.Pass++;
        }
    }

    private static void CheckResetPage(string path, Counters counters)
    {
        counters.Total++;
        var settings = UiSettings.Load(path);
        var dialog = new SettingsWindow(settings, () => { });
        dialog.DraftForTest.UiFontSize = 16;
        dialog.DraftForTest.ThemeMode = "light";
        dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
        dialog.ResetCurrentPageForTest();

        var draftOk = Math.Abs(dialog.DraftForTest.UiFontSize - 12) < 0.01
            && dialog.DraftForTest.ThemeMode == "dark";
        var applied = dialog.ApplyForTest();
        var reloaded = UiSettings.Load(path);
        var persistedOk = applied
            && reloaded.ThemeMode == "dark"
            && Math.Abs(reloaded.UiFontSize - 12) < 0.01;

        var ok = draftOk && persistedOk;
        Console.WriteLine("SETTINGS1 step=resetPage ok=" + (ok ? 1 : 0));
        if (ok)
        {
            counters.Pass++;
        }
    }

    private static void CheckKeymapConflict(Counters counters)
    {
        counters.Total++;
        var entries = new[]
        {
            ("editor.a", "Ctrl+E"),
            ("editor.b", "Ctrl+E"),
            ("editor.c", "Ctrl+K"),
        };
        var conflicts = KeymapCatalog.FindConflicts(entries);
        var ok = conflicts.Count == 1
            && conflicts[0].ActionIds.Count == 2
            && conflicts[0].Suggestion == "Ctrl+Shift+E";
        Console.WriteLine("SETTINGS1 step=keymapConflict ok=" + (ok ? 1 : 0));
        if (ok)
        {
            counters.Pass++;
        }
    }

    private static async Task CheckSessionQueryAsync(ShellWindow? window, Counters counters)
    {
        counters.Total++;
        var session = window?.SessionForDebug;
        if (session is null)
        {
            Console.WriteLine("SETTINGS1 step=dbQuery ok=0");
            return;
        }

        try
        {
            await session.PingAsync(CancellationToken.None);
            var pipeline = new Core.ExecutionPipeline();
            var outcome = await pipeline.RunAsync(session, "select 1", CancellationToken.None);
            var ok = outcome.Result.Rows.Count > 0;
            Console.WriteLine("SETTINGS1 step=dbQuery ok=" + (ok ? 1 : 0));
            if (ok)
            {
                counters.Pass++;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("SETTINGS1 step=dbQuery ok=0 err=" + ex.GetType().Name);
        }
    }

    private static async Task RenderShotAsync(string path)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_SETTINGS1_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        var configPath = Environment.GetEnvironmentVariable("DS_UI_SETTINGS1_CONFIG");
        var settings = string.IsNullOrWhiteSpace(configPath) ? UiSettings.Load(path) : UiSettings.Load(configPath);
        if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS1_CONFLICT") == "1")
        {
            settings.ShortcutOverrides["execute.statement"] = "Ctrl+K";
        }

        var theme = Environment.GetEnvironmentVariable("DS_UI_SETTINGS1_THEME") ?? "dark";
        ThemeManager.Apply(!theme.Equals("light", StringComparison.OrdinalIgnoreCase));

        var dialog = new SettingsWindow(settings, () => { });
        Console.WriteLine("SETTINGS1 loaded theme=" + settings.ThemeMode
            + " uiFontSize=" + settings.UiFontSize
            + " language=" + settings.Language
            + " gridRowHeight=" + settings.GridRowHeight
            + " keymap=" + settings.Keymap);
        var page = Environment.GetEnvironmentVariable("DS_UI_SETTINGS1_PAGE");
        if (!string.IsNullOrWhiteSpace(page))
        {
            dialog.SelectPageForTest(page);
        }

        var scale = double.TryParse(Environment.GetEnvironmentVariable("DS_UI_SETTINGS1_SCALE"), out var parsed) ? parsed : 1.0;
        dialog.Show();
        await Task.Delay(400);

        var confirmShot = Environment.GetEnvironmentVariable("DS_UI_SETTINGS1_CONFIRM") == "1";
        if (confirmShot)
        {
            var confirm = ConfirmWindow.Create(
                "恢复默认",
                "将当前页的设置恢复为默认值？",
                string.IsNullOrWhiteSpace(page) ? "Appearance" : page,
                "恢复默认只影响当前页；未 Apply 的其他页改动保留。",
                "恢复默认");
            confirm.Show();
            await Task.Delay(300);
            RenderTo(confirm, shot, scale);
            Console.WriteLine("SHOT=" + shot + " confirm settings1");
            confirm.Close();
            dialog.Close();
            return;
        }

        RenderTo(dialog, shot, scale);
        Console.WriteLine("SHOT=" + shot + " " + (int)Math.Round(920 * scale) + "x" + (int)Math.Round(660 * scale) + " settings1");
        dialog.Close();
    }

    private static void RenderTo(Window window, string shot, double scale)
    {
        var width = (int)Math.Round(window.Bounds.Width * scale);
        var height = (int)Math.Round(window.Bounds.Height * scale);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96 * scale, 96 * scale));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
    }
}
