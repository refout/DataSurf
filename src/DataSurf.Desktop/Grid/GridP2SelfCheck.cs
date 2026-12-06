using Avalonia;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.Grid;

/// <summary>
/// 结果网格 P2 动作的无人值守自检。App 在 DS_UI_GRIDP2=1 时调用 <see cref="RunAsync"/>，
/// 逐项回读 CSV 配置、克隆列、列语言/编码标记与回送控制台的查询；可选 DS_UI_GRIDP2_SHOT 截图。
/// </summary>
internal static class GridP2SelfCheck
{
    /// <summary>入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    internal static async Task RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_GRIDP2") != "1")
        {
            return;
        }

        var report = new Dictionary<string, int>();
        try
        {
            var connect = Environment.GetEnvironmentVariable("DS_UI_GRIDP2_CONN");
            if (window.SessionForDebug is null && !string.IsNullOrWhiteSpace(connect))
            {
                await window.ConnectSavedForTestAsync(connect);
            }

            for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
            {
                await Task.Delay(100);
            }

            var sql = Environment.GetEnvironmentVariable("DS_UI_GRIDP2_SQL");
            if (!string.IsNullOrWhiteSpace(sql) && window.SessionForDebug is not null)
            {
                window.SetSql(sql);
                await window.RunVisibleAsync();
                await Task.Delay(800);
            }

            var grid = window.CurrentGridForTest;
            if (grid is null)
            {
                Console.WriteLine("GRIDP2 NO_GRID");
                return;
            }

            Console.WriteLine("GRIDP2_RESULT rows=" + grid.LoadedRowCount + " cols=" + grid.ColumnCount);
            if (grid.LoadedRowCount == 0)
            {
                Console.WriteLine("GRIDP2_OUTPUT=" + Escape(window.OutputTextForTest));
            }

            var headerName = grid.ColumnNames.FirstOrDefault() ?? string.Empty;
            var comma = CsvExportOptions.Default;

            // CSV：逗号 + 表头
            var commaText = grid.DebugCsvWithOptions(comma);
            report["csvComma"] = commaText.Contains(',') && commaText.Contains(headerName) ? 1 : 0;
            Console.WriteLine("GRIDP2_CSV_COMMA=" + Escape(commaText));

            // CSV：分号、无表头
            var semicolon = comma with { Delimiter = ";", IncludeHeader = false };
            var semiText = grid.DebugCsvWithOptions(semicolon);
            report["csvSemicolon"] = semiText.Contains(';') && !semiText.Contains(headerName) ? 1 : 0;
            Console.WriteLine("GRIDP2_CSV_SEMI=" + Escape(semiText));

            // CSV：制表符、无表头
            var tab = comma with { Delimiter = "\t", IncludeHeader = false };
            var tabText = grid.DebugCsvWithOptions(tab);
            report["csvTab"] = tabText.Contains('\t') ? 1 : 0;
            Console.WriteLine("GRIDP2_CSV_TAB=" + Escape(tabText));

            // CSV：表头开关两相对照
            var noHeaderText = grid.DebugCsvWithOptions(comma with { IncludeHeader = false });
            report["csvHeader"] = !noHeaderText.Contains(headerName) && commaText.Contains(headerName) ? 1 : 0;

            // CSV：选项落既有 UiSettings，回读后还原默认，避免污染后续自检。
            var persisted = comma with { Delimiter = "|", NullText = "NULL" };
            ResultGridView.DebugSaveCsvOptions(persisted);
            var saved = ResultGridView.DebugCurrentCsvOptions();
            report["csvPersist"] = saved.Delimiter == "|" && saved.NullText == "NULL" ? 1 : 0;
            ResultGridView.DebugSaveCsvOptions(comma);

            // 克隆列：定格副本、列头标注来源、选中副本可删除，原始列顺序不动。
            grid.SelectCell(0, 0);
            grid.DebugCloneCurrentColumn();
            var cloneCountAfter = grid.DebugCloneColumnCount();
            var cloneNames = grid.DebugCloneColumnNames();
            report["clone"] = cloneCountAfter == 1 && cloneNames.Contains("副本", StringComparison.Ordinal) ? 1 : 0;
            Console.WriteLine("GRIDP2_CLONE=" + cloneNames);
            grid.DebugSelectClone(0);
            grid.DebugRemoveCurrentClone();
            report["cloneRemove"] = grid.DebugCloneColumnCount() == 0 ? 1 : 0;

            // 列语言标记：能标、能回读、能清空。
            grid.DebugSetColumnLanguage(0, "json");
            var language = grid.DebugColumnLanguage(0);
            grid.DebugClearColumnLanguage(0);
            report["language"] = language == "json" && grid.DebugColumnLanguage(0) == string.Empty ? 1 : 0;

            // 列编码标记：能标、能回读、能清空。
            grid.DebugSetColumnEncoding(0, "utf-16");
            var encoding = grid.DebugColumnEncoding(0);
            grid.DebugClearColumnEncoding(0);
            report["encoding"] = encoding == "utf-16" && grid.DebugColumnEncoding(0) == string.Empty ? 1 : 0;

            // ColumnsList.PinUpToHere / UnpinColumns：冻结到此列区间，再全部取消固定。
            try
            {
                grid.FreezeThroughColumn(0);
                var pinned = grid.PinnedColumnCount >= 1;
                grid.UnpinAllColumns();
                report["pin"] = pinned && grid.PinnedColumnCount == 0 ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDP2 pin_err=" + ex.GetType().Name);
                report["pin"] = 0;
            }

            // ColumnLocalFilterToggle：本地筛选启停开关。
            try
            {
                var enabled = grid.FiltersEnabled;
                grid.FiltersEnabled = !enabled;
                var toggled = grid.FiltersEnabled != enabled;
                grid.FiltersEnabled = enabled;
                report["filterToggle"] = toggled ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDP2 filterToggle_err=" + ex.GetType().Name);
                report["filterToggle"] = 0;
            }

            // ShowPaginationAction：分页状态文本非空。
            report["pageStatus"] = !string.IsNullOrWhiteSpace(grid.PageStatus()) ? 1 : 0;

            // SetDefault.Fallback：当前单元格置 DEFAULT，DML 预览含 DEFAULT 后回退改动。
            try
            {
                var editColumn = grid.ColumnCount > 1 ? 1 : 0;
                grid.SetCellValue(0, editColumn, DefaultCellValue.Instance);
                var preview = window.DebugBuildDmlPreview();
                grid.ClearEdits();
                report["setDefault"] = preview.Contains("DEFAULT", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDP2 setDefault_err=" + ex.GetType().Name);
                report["setDefault"] = 0;
            }

            // 复制查询到控制台：只写编辑器，不执行；回读编辑器文本。
            var source = grid.DebugSourceQuery();
            await grid.DebugCopyQueryToConsoleAsync();
            var editor = window.EditorTextForTest;
            report["queryToConsole"] = !string.IsNullOrWhiteSpace(source)
                && editor.Trim().Equals(source.Trim(), StringComparison.Ordinal) ? 1 : 0;
            Console.WriteLine("GRIDP2_QUERY=" + Escape(editor));
        }
        catch (Exception ex)
        {
            Console.WriteLine("GRIDP2_ERR=" + ex.GetType().Name + ":" + ex.Message);
        }

        var parts = new[]
        {
            "csvComma=" + report.GetValueOrDefault("csvComma"),
            "csvSemicolon=" + report.GetValueOrDefault("csvSemicolon"),
            "csvTab=" + report.GetValueOrDefault("csvTab"),
            "csvHeader=" + report.GetValueOrDefault("csvHeader"),
            "csvPersist=" + report.GetValueOrDefault("csvPersist"),
            "clone=" + report.GetValueOrDefault("clone"),
            "cloneRemove=" + report.GetValueOrDefault("cloneRemove"),
            "language=" + report.GetValueOrDefault("language"),
            "encoding=" + report.GetValueOrDefault("encoding"),
            "pin=" + report.GetValueOrDefault("pin"),
            "filterToggle=" + report.GetValueOrDefault("filterToggle"),
            "pageStatus=" + report.GetValueOrDefault("pageStatus"),
            "setDefault=" + report.GetValueOrDefault("setDefault"),
            "queryToConsole=" + report.GetValueOrDefault("queryToConsole"),
        };
        Console.WriteLine("GRIDP2 " + string.Join(" ", parts));

        var shot = Environment.GetEnvironmentVariable("DS_UI_GRIDP2_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        try
        {
            var width = (int)Math.Max(window.Bounds.Width, 320);
            var height = (int)Math.Max(window.Bounds.Height, 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(shot, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + shot + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("GRIDP2_SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static string Escape(string text) =>
        text.Replace("\r", "\\r").Replace("\n", "\\n");
}
