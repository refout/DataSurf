using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// KEYMAP-HELP 无人值守自检：打开「帮助 → 键盘快捷键」窗，核对条目 / 分组 / 截断，
/// 并按浅 / 深 × 缩放矩阵拍摄帮助窗、状态栏反馈与展开的主菜单。
/// 环境变量：<c>DS_UI_KEYMAPHELP=1</c>，<c>DS_UI_KEYMAPHELP_THEME</c>、<c>DS_UI_KEYMAPHELP_SCALE</c>、
/// <c>DS_UI_KEYMAPHELP_SHOT</c>、<c>DS_UI_KEYMAPHELP_STATUS_SHOT</c>、<c>DS_UI_KEYMAPHELP_MENU_SHOT</c>。
/// </summary>
internal static class KeymapHelpSelfCheck
{
    /// <summary>本批接到状态栏通道的瞬时反馈调用点数。</summary>
    private const int WiredFeedbackCount = 17;

    public static async Task RunAsync(ShellWindow window)
    {
        var theme = Environment.GetEnvironmentVariable("DS_UI_KEYMAPHELP_THEME") ?? "dark";
        ThemeManager.Apply(theme.Equals("light", StringComparison.OrdinalIgnoreCase) is false);

        var scale = double.TryParse(Environment.GetEnvironmentVariable("DS_UI_KEYMAPHELP_SCALE"), out var parsed) ? parsed : 1.0;
        var settings = window.SettingsForTest;
        var help = new KeymapHelpWindow(settings.Keymap, settings.ShortcutOverrides);
        help.Show();
        await Task.Delay(400);

        var entries = help.EntriesForTest.Count;
        var groups = help.GroupCountForTest;
        var clipped = help.MeasureClippedCount();
        var checkedText = help.CheckedTextCount;

        Console.WriteLine("KEYMAPHELP entries=" + entries +
            " groups=" + groups +
            " feedback=" + WiredFeedbackCount +
            " clipped=" + clipped +
            " checked=" + checkedText);

        var helpShot = Environment.GetEnvironmentVariable("DS_UI_KEYMAPHELP_SHOT");
        if (!string.IsNullOrWhiteSpace(helpShot))
        {
            RenderTo(help, helpShot, scale);
            Console.WriteLine("SHOT=" + helpShot + " keymap-help");
        }

        help.Close();

        await CaptureStatusAsync(window, scale);
        await CaptureMenuAsync(window, scale);
    }

    private static async Task CaptureStatusAsync(ShellWindow window, double scale)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_KEYMAPHELP_STATUS_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        window.SetStatusForTest(Ui.T("Result Query Copied"));
        await Task.Delay(200);
        RenderTo(window, shot, scale);
        Console.WriteLine("SHOT=" + shot + " keymap-help-status");
    }

    private static async Task CaptureMenuAsync(ShellWindow window, double scale)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_KEYMAPHELP_MENU_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        window.ShowMainMenuForTest();
        await Task.Delay(300);
        RenderTo(window, shot, scale);
        Console.WriteLine("SHOT=" + shot + " keymap-help-menu");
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
