using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace EditorProbe;

public partial class App : Application
{
    public static bool SelfTest { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;

            if (SelfTest)
            {
                window.Opened += async (_, _) => await RunSelfTestAsync(desktop, window);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static async Task RunSelfTestAsync(IClassicDesktopStyleApplicationLifetime desktop, MainWindow window)
    {
        var failed = 0;
        await Task.Delay(600);

        // 1. 拼写与列名检查：应当恰好一条，且建议 name
        window.Editor.Text = "select * from users where nsme = '111';";
        var diags = window.RunCheck();
        failed += Assert("spell_single", diags.Count == 1, "count=" + diags.Count);
        failed += Assert("spell_word", diags.Count == 1 && diags[0].Word == "nsme", diags.Count > 0 ? diags[0].Word : "-");
        failed += Assert("spell_suggest", diags.Count == 1 && diags[0].Suggestion == "name", diags.Count > 0 ? diags[0].Suggestion ?? "null" : "-");

        // 2. 合法语句：零诊断
        window.Editor.Text = "select id, name from users where status = 'active';";
        var clean = window.RunCheck();
        failed += Assert("clean_zero", clean.Count == 0, "count=" + clean.Count);

        // 3. 限定列名写错：一条，且是 usr_id
        window.Editor.Text = "select o.usr_id from users o;";
        var qualified = window.RunCheck();
        failed += Assert("qualified_single", qualified.Count == 1, "count=" + qualified.Count);
        failed += Assert("qualified_word", qualified.Count == 1 && qualified[0].Word == "usr_id", qualified.Count > 0 ? qualified[0].Word : "-");

        // 4. 补全弹窗在 AOT 下能弹出来
        window.Editor.Text = "select * from users where ";
        var completion = window.ShowCompletion();
        await Task.Delay(300);
        var visible = completion is { IsVisible: true };
        failed += Assert("completion_visible", visible, visible ? "visible" : "not visible");

        if (completion is not null)
        {
            try
            {
                await Task.Delay(400);

                var target = completion.CompletionList as Control;
                if (target is not null && target.Bounds.Width < 1)
                {
                    target.Measure(Size.Infinity);
                    target.Arrange(new Rect(target.DesiredSize));
                }

                var cw = target?.Bounds.Width ?? 0;
                var ch = target?.Bounds.Height ?? 0;
                Console.WriteLine($"POPUP_LIST={cw:F0}x{ch:F0}");

                var pw = (int)Math.Max(cw, 80);
                var ph = (int)Math.Max(ch, 40);
                using var popupShot = new RenderTargetBitmap(new PixelSize(pw, ph), new Vector(96, 96));
                if (target is not null) popupShot.Render(target);
                popupShot.Save("selftest-popup.png");
                Console.WriteLine("SHOT_POPUP=selftest-popup.png " + pw + "x" + ph);
            }
            catch (Exception ex)
            {
                failed += Assert("popup_screenshot", false, ex.GetType().Name);
            }

            completion.Close();
        }

        // 5. 截图留证
        await Task.Delay(300);
        try
        {
            var w = (int)Math.Max(window.Bounds.Width, 320);
            var h = (int)Math.Max(window.Bounds.Height, 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save("selftest.png");
            Console.WriteLine("SHOT=selftest.png " + w + "x" + h);
        }
        catch (Exception ex)
        {
            failed += Assert("screenshot", false, ex.GetType().Name + ":" + ex.Message);
        }

        Console.WriteLine(failed == 0 ? "SELFTEST=PASS" : "SELFTEST=FAIL failed=" + failed);
        desktop.Shutdown(failed == 0 ? 0 : 1);
    }

    private static int Assert(string name, bool ok, string detail)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + " (" + detail + ")");
        return ok ? 0 : 1;
    }
}
