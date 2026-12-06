using System;
using System.Linq;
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
                popupShot.Save("selftest-popup.png", PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT_POPUP=selftest-popup.png " + pw + "x" + ph);
            }
            catch (Exception ex)
            {
                failed += Assert("popup_screenshot", false, ex.GetType().Name);
            }

            completion.Close();
        }

        // 5. 真实元数据：从 PG 拉列，再跑检查与补全
        var pgConn = Environment.GetEnvironmentVariable("PG_CONN");
        if (!string.IsNullOrWhiteSpace(pgConn))
        {
            try
            {
                var (schema, metaMs) = await PgMetadata.LoadAsync(pgConn);
                Console.WriteLine($"PG_META_TABLES={schema.Count} PG_META_MS={metaMs:F1}");
                window.Schema = schema;

                var hasUsers = schema.TryGetValue("users", out var userCols);
                var expected = new[] { "id", "name", "email", "status", "is_active", "created_at" };
                var allPresent = hasUsers && expected.All(c => userCols!.Contains(c, StringComparer.OrdinalIgnoreCase));
                failed += Assert("pg_columns", hasUsers && userCols!.Length == 6,
                    hasUsers ? "count=" + userCols!.Length : "no users table");
                failed += Assert("pg_columns_named", allPresent, hasUsers ? string.Join(",", userCols!) : "-");

                window.Editor.Text = "select * from users where nsme = '111' and created_at > '2026-01-01';";
                var real = window.RunCheck();
                failed += Assert("pg_spell_single", real.Count == 1, "count=" + real.Count);
                failed += Assert("pg_spell_suggest", real.Count == 1 && real[0].Suggestion == "name",
                    real.Count > 0 ? real[0].Suggestion ?? "null" : "-");
                failed += Assert("pg_column_ok", real.All(d => d.Word != "created_at"),
                    "created_at 被误报=" + real.Any(d => d.Word == "created_at"));

                // 已知短板：函数名会被当成列名。这里只报数，不作断言。
                window.Editor.Text = "select * from users where created_at > now() and nsme = '1';";
                Console.WriteLine("FUNC_FP=" + window.RunCheck().Count + " (now + nsme)");

                var completionReal = window.ShowCompletion();
                await Task.Delay(200);
                failed += Assert("pg_completion", completionReal is { IsVisible: true },
                    completionReal is null ? "no popup" : "visible");
                completionReal?.Close();
            }
            catch (Exception ex)
            {
                failed += Assert("pg_metadata", false, ex.GetType().Name + ":" + ex.Message);
            }
        }
        else
        {
            Console.WriteLine("SKIP pg_metadata (PG_CONN 未设置)");
        }

        // 6. 结构检查耗时基线：2 KB / 12 KB / 48 KB 的大语句
        var perfSchema = PerfProbe.BuildSchema();
        foreach (var target in new[] { 2000, 12000, 48000 })
        {
            var sql = PerfProbe.BuildSql(target);
            var iterations = target > 20000 ? 20 : 60;
            var stats = PerfProbe.Measure(sql, perfSchema, iterations);
            Console.WriteLine(
                $"PERF chars={stats.Chars} n={stats.Iterations} p50={stats.P50:F2}ms p95={stats.P95:F2}ms max={stats.Max:F2}ms diags={stats.Diagnostics}");

            var name = "perf_p95_" + (target / 1000) + "k";
            failed += Assert(name, stats.P95 <= 100, stats.P95.ToString("F2") + "ms");
        }

        // 7. 截图留证
        await Task.Delay(300);
        try
        {
            var w = (int)Math.Max(window.Bounds.Width, 320);
            var h = (int)Math.Max(window.Bounds.Height, 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save("selftest.png", PngBitmapEncoderOptions.Default);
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
