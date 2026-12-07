using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Editor;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// EDIT-ADV 无人值守自检：补全/别名/配对/折叠/正则替换/诊断/模板逐项计数。
/// 多光标受 AvaloniaEdit 单光标模型限制本批不做，flag 记 0，理由见交付报告。
/// 证据行：<c>EDITADV complete=… alias=… bracket=… fold=… multicursor=… replaceregex=… lint=… snippet=… checked=…</c>。
/// 截图目录由 <c>DS_UI_EDITADV_SHOT_DIR</c> 指定，按状态逐张渲染主窗。
/// </summary>
internal static class EditAdvSelfCheck
{
    /// <summary>自检入口：环境变量 <c>DS_UI_EDITADV=1</c> 触发。</summary>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // 补全：未连接降级为关键字与函数，不应返回空列表。
        var keywordProvider = new SqlCompletionProvider(
            new Dictionary<string, IReadOnlyList<string>>(), "postgres", connected: false);
        var keywordItems = await keywordProvider
            .GetAsync(new CompletionRequest("sel", 3, null, null), CancellationToken.None);
        flags["complete"] = keywordItems.Count;

        // 别名推断：from users u 之后 u. 应只出 users 的列，不出 orders 的列。
        var schema = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["users"] = new[] { "id", "name", "email" },
            ["orders"] = new[] { "order_id", "total" },
        };
        var aliasText = "select * from users u where u.";
        var aliasProvider = new SqlCompletionProvider(schema, "postgres", connected: true);
        var aliasItems = await aliasProvider
            .GetAsync(new CompletionRequest(aliasText, aliasText.Length, null, null), CancellationToken.None);
        flags["alias"] = aliasItems.Count(static item => item.Kind == "column" && item.Text == "email");

        // 括号配对：光标落在左括号上应能取到闭合对。
        var pairText = "select (1 + 2)";
        flags["bracket"] = SqlPairMatcher.At(pairText, pairText.IndexOf('(')) is null ? 0 : 1;

        // 折叠：CASE/END 块应被识别为一个折叠区。
        window.SetEditorTextForTest("select case when a then 1 else 2 end from t");
        window.RebuildEditorFoldings();
        flags["fold"] = window.EditorFoldingCountForTest;

        // 多光标：AvaloniaEdit 12 TextArea 仅单 Caret / 单 Selection，无多光标 API，本批不做。
        flags["multicursor"] = 0;

        // 正则替换：a\\d 应命中 a1、a2 两处。
        var regexOptions = new EditorSearchOptions(Regex: true, CaseSensitive: false, WholeWord: false, SelectionOnly: false);
        flags["replaceregex"] = EditorSearchEngine.Matches("a1 a2 ab", "a\\d", regexOptions).Count;

        // 实时诊断：未闭合字符串引号应被标出。
        window.SetEditorTextForTest("select name from users where name = 'abc");
        window.RunDiagnosticsForTest();
        flags["lint"] = window.CurrentDiagnosticCountForTest;

        // 模板：输入 sel 按 Tab 展开，占位符应落在编辑器里。
        window.SetEditorTextForTest("sel");
        window.MoveCaretToEndForTest();
        window.TryHandleEditorTab();
        flags["snippet"] = window.SnippetPlaceholderCountForTest;

        var checkedItems = flags.Values.Sum();
        Console.WriteLine("EDITADV " + Format(flags) + " checked=" + checkedItems);

        await CaptureStatesAsync(window);
    }

    private static async Task CaptureStatesAsync(ShellWindow window)
    {
        var shotDir = Environment.GetEnvironmentVariable("DS_UI_EDITADV_SHOT_DIR");
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        Directory.CreateDirectory(shotDir);

        // 1. 补全触发态：别名限定后的 u. 输入位置。候选浮层是 AvaloniaEdit 独立顶层窗，
        //    无人值守位图管线不布局/不渲染它（见交付报告“已知限制”）；候选内容由单测覆盖。
        window.SetEditorTextForTest("select * from users u where u.");
        window.MoveCaretToEndForTest();
        await window.OpenCompletionForTestAsync();
        await CaptureAsync(window, Path.Combine(shotDir, "01-completion-popup.png"));

        // 2. 括号/引号配对高亮：光标停在左括号上。
        window.CloseCompletionForTest();

        // 2. 括号/引号配对高亮：光标停在左括号上。
        var pairSample = "select (id, name) from users where name = 'active'";
        window.SetEditorTextForTest(pairSample);
        window.SetCaretOffsetForTest(pairSample.IndexOf('('));
        window.RefreshPairHighlightForTest();
        await CaptureAsync(window, Path.Combine(shotDir, "02-pair-highlight.png"));

        // 3. 折叠：CTE 块与 CASE/END 块。
        window.SetEditorTextForTest(
            "with recent as (\n    select id, name from users\n)\n" +
            "select case when id > 1 then name else 'x' end\nfrom recent;");
        window.RebuildEditorFoldings();
        await CaptureAsync(window, Path.Combine(shotDir, "03-folding.png"));

        // 4. 查找替换浮层：正则/大小写/全词/选区选项齐备。
        window.SetEditorTextForTest("select name, email from users where name = 'a'");
        window.ShowFindForTest(replace: true);
        window.PopulateFindForTest("name", "email");
        await CaptureAsync(window, Path.Combine(shotDir, "04-find-replace.png"));

        // 5. 实时诊断：未闭合引号 + 拼写错误列名。
        window.CloseFindBarForTest();
        window.SetEditorTextForTest("select nsme from users where name = 'abc");
        window.RunDiagnosticsForTest();
        await CaptureAsync(window, Path.Combine(shotDir, "05-lint.png"));

        // 6. 模板展开：sel 展开后的占位符选区。
        window.CloseFindBarForTest();
        window.SetEditorTextForTest("sel");
        window.MoveCaretToEndForTest();
        window.TryHandleEditorTab();
        await CaptureAsync(window, Path.Combine(shotDir, "06-snippet.png"));

        // 7. 深色主窗。
        window.SetEditorTextForTest("select id, name, email from users where status = 'active';");
        await CaptureAsync(window, Path.Combine(shotDir, "07-main-dark.png"));

        // 8. 浅色主窗。
        window.ApplyLightThemeForTest();
        await CaptureAsync(window, Path.Combine(shotDir, "08-main-light.png"));
    }

    private static async Task CaptureAsync(Avalonia.Controls.Control control, string path)
    {
        await Task.Delay(300);
        var width = (int)Math.Max(control.Bounds.Width, 320);
        var height = (int)Math.Max(control.Bounds.Height, 200);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(control);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(" ", flags.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .Select(static pair => pair.Key + "=" + pair.Value));
}
