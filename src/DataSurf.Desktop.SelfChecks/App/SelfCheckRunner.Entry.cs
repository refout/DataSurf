using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.SelfChecks.App;

/// <summary>
/// 自检程序集唯一入口：宿主在 Debug 或显式开关下调用 <see cref="RunAsync"/>，
/// 依次跑各批次无人值守界面检查，最后把主窗渲成 PNG 并退出。
/// 依赖方向：DataSurf（宿主）→ SelfChecks → DataSurf.Desktop，反向禁止。
/// </summary>
internal sealed partial class SelfCheckRunner
{
    /// <summary>连库、写 SQL、（可选）检查与执行，再把窗口渲成 PNG 后退出。</summary>
    internal static async Task RunAsync(
        ShellWindow window,
        IClassicDesktopStyleApplicationLifetime desktop,
        string path)
    {
        DataSurf.Desktop.App.SnapshotSink = new UiSnapshotSink();
        var failed = 0;
        try
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_EDGE_CASE")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Edge.EdgeUiSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_MENU_STATES")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.MenuStates.MenuStatesSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_MENU_SUBMENU")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.MenuSubmenu.MenuSubmenuEvidenceSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_MENU_CHECK")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.MenuCheckInk.MenuCheckInkSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_HEADER_INK")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Grid.HeaderIconInkSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_DGICONS")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.IconEvidence.DgIconSetSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_BUTTON_SPEC")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.ButtonSpec.ButtonSpecSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_BUTTON_BAND")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Evidence.ButtonBandEvidenceSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_TRISTATE")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Evidence.ButtonTristateEvidenceSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_MINWIDTH")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Evidence.ButtonMinWidthEvidenceSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_LIGHT_BATCH")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Evidence.LightThemeEvidenceSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_PARITY_CASE")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Parity.ParityInteractionSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_RENDERBAND")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.RenderBands.RenderBandSelfCheck.RunAsync(window, desktop, path);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_TREE_STATES")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Tree.TreeStatesSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_CARET_FOLD")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Parity.CaretFoldSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_ICON30")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Parity.IconSizeSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_TAB_SPEC")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.TabSpec.TabSpecSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_PERF")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.PerfBaselineRunner.RunAsync(window);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_SPLITTER32")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Splitter.SplitterSelfCheck.RunAsync(window, desktop);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DS_UI_SPACING33")))
            {
                await DataSurf.Desktop.SelfChecks.Shell.Spacing.SpacingSelfCheck.RunAsync(window, desktop);
                return;
            }

            await Task.Delay(1500);

            var gridQuickResult = await RunGridQuickChecksAsync(window, path, desktop);
            failed |= gridQuickResult.Failed;
            if (gridQuickResult.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            var schemaResult = await RunSchemaChecksAsync(window, path, desktop);
            failed |= schemaResult.Failed;
            if (schemaResult.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            var gridViewResult = await RunGridViewChecksAsync(window, path, desktop);
            failed |= gridViewResult.Failed;
            if (gridViewResult.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            var editorConsoleResult = await RunEditorConsoleChecksAsync(window, path, desktop);
            failed |= editorConsoleResult.Failed;
            if (editorConsoleResult.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            var consoleResult = await RunConsoleChecksAsync(window, path, desktop);
            failed |= consoleResult.Failed;
            if (consoleResult.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            var dialectResult = await RunDialectParamChecksAsync(window, path, desktop);
            failed |= dialectResult.Failed;
            if (dialectResult.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            var b1Result = await RunB1ChecksAsync(window, path, desktop);
            failed |= b1Result.Failed;
            if (b1Result.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            var gridFixResult = await RunGridFixChecksAsync(window, path, desktop);
            failed |= gridFixResult.Failed;
            if (gridFixResult.Stop)
            {
                desktop.Shutdown(0);
                return;
            }

            await Task.Delay(800);

            var scale = 1.0;
            if (double.TryParse(Environment.GetEnvironmentVariable("DS_UI_SHOT_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var shotScale))
            {
                scale = Math.Clamp(shotScale, 0.5, 3.0);
            }

            var width = (int)Math.Max(Math.Round(window.Bounds.Width * scale), 320);
            var height = (int)Math.Max(Math.Round(window.Bounds.Height * scale), 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96 * scale, 96 * scale));
            bitmap.Render(window);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            failed = 1;
            Console.WriteLine("SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }

        Console.WriteLine(failed == 0 ? "UI_SHOT=PASS" : "UI_SHOT=FAIL");
        if (Environment.GetEnvironmentVariable("DS_UI_HOLD") == "1")
        {
            return;
        }

        desktop.Shutdown(failed);
    }
}
