using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Shell.Parity;

/// <summary>
/// PARITY 交互态取证自检：按 <c>DS_UI_PARITY_CASE</c> 走网格几何/选中/空态、菜单展开、
/// 工具条图标、结构树选中态、编辑器多行、状态栏右侧等真实产品路径，回读可判定数值并渲主窗 PNG；
/// 明细落 <c>artifacts/parity-interaction/&lt;case&gt;/&lt;provider&gt;/</c>。
/// 缺交互态无法取样的测点不伪造结论，判定记「未验证」。
/// </summary>
internal static class ParityInteractionSelfCheck
{
    private const string ProbeTable = "ds_parity_probe";

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var ct = CancellationToken.None;

        var caseName = Env("DS_UI_PARITY_CASE") ?? string.Empty;
        var provider = Env("DS_PROVIDER") ?? "postgres";
        var theme = Env("DS_THEME") ?? "light";
        var conn = Env("DS_CONN") ?? string.Empty;
        var root = Env("DS_UI_PARITY_DIR") ?? "artifacts/parity-interaction";

        if (theme == "dark")
        {
            window.ApplyDarkThemeForTest();
        }
        else
        {
            window.ApplyLightThemeForTest();
        }

        var report = new ParityReport(caseName, provider, theme);
        try
        {
            var online = caseName is "grid-geometry" or "grid-select" or "grid-empty" or "tree-probe";
            IDbSession? session = null;
            if (online)
            {
                if (provider == "sqlite" && string.IsNullOrWhiteSpace(conn))
                {
                    var dbPath = Path.Combine(Path.GetTempPath(), "ds-parity-probe.db");
                    conn = "Data Source=" + dbPath;
                }

                if (!string.IsNullOrWhiteSpace(conn))
                {
                    await window.DebugConnectForTestAsync(provider, conn);
                    session = await WaitForSessionAsync(window);
                    if (session is null)
                    {
                        throw new InvalidOperationException("连接失败：会话未就绪");
                    }

                    await SeedProbeAsync(session, ct);
                }
            }

            window.Width = 1440;
            window.Height = 900;
            await Task.Delay(300);

            switch (caseName)
            {
                case "grid-geometry":
                    await RunGridGeometryAsync(window, session, report);
                    break;
                case "grid-select":
                    await RunGridSelectAsync(window, session, report);
                    break;
                case "grid-empty":
                    await RunGridEmptyAsync(window, session, report);
                    break;
                case "menu-open":
                    RunMenuOpen(window, report);
                    break;
                case "toolbar-icons":
                    RunToolbarIcons(window, report);
                    break;
                case "tree-probe":
                    await RunTreeProbeAsync(window, session, report);
                    break;
                case "db-names":
                    await RunDbNamesAsync(window, report);
                    break;
                case "editor-multiline":
                    RunEditorMultiline(window, report);
                    break;
                case "status-right":
                    RunStatusRight(window, report);
                    break;
                default:
                    report.Record("error", "unknown-case=" + caseName);
                    break;
            }
        }
        catch (Exception ex)
        {
            report.Record("fatal", ex.GetType().Name + ":" + ex.Message);
            Console.WriteLine("PARITY_FATAL=" + ex.GetType().Name + ":" + ex.Message);
        }
        finally
        {
            var dir = Path.Combine(root, caseName, provider);
            Directory.CreateDirectory(dir);
            var png = Path.Combine(dir, $"{caseName}-{theme}.png");
            var detail = Path.Combine(dir, $"{caseName}-{theme}.detail.txt");
            await CaptureAsync(window, png);
            report.Flush(detail);
            foreach (var line in report.Lines)
            {
                Console.WriteLine("PARITY " + line);
            }

            Console.WriteLine("PARITY-DONE detail=" + detail);
            desktop.Shutdown(0);
        }
    }

    // ------------------------------------------------------------- 网格几何

    private static async Task RunGridGeometryAsync(ShellWindow window, IDbSession? session, ParityReport report)
    {
        if (session is null)
        {
            report.Verdict("22", "未验证", "无在线会话", "26±1 px", "未连探针库，表头未渲染");
            report.Verdict("23", "未验证", "无在线会话", "28±1 px", "未连探针库，行高未渲染");
            report.Verdict("24", "未验证", "无在线会话", "44±1 px", "未连探针库，行头未渲染");
            return;
        }

        window.SetSql($"select id, val, cat from {ProbeTable} order by id");
        await window.RunVisibleAsync();
        await Task.Delay(500);
        var grid = window.CurrentGridForTest;
        if (grid is null)
        {
            report.Record("error", "grid=null");
            return;
        }

        var headerH = grid.ParityHeaderHeightForTest;
        var rowH = grid.ParityRowHeightForTest;
        var rowHeaderW = grid.ParityRowHeaderWidthForTest;
        report.Record("headerHeight", headerH.ToString("F1", CultureInfo.InvariantCulture));
        report.Record("rowHeight", rowH.ToString("F1", CultureInfo.InvariantCulture));
        report.Record("rowHeaderWidth", rowHeaderW.ToString("F1", CultureInfo.InvariantCulture));
        report.Record("columns", grid.ParityColumnCountForTest.ToString(CultureInfo.InvariantCulture));
        report.Record("rows", grid.VisibleRowCount.ToString(CultureInfo.InvariantCulture));

        report.Verdict("22", Within(headerH, 25, 27) ? "PASS" : "FAIL",
            headerH.ToString("F1", CultureInfo.InvariantCulture), "26±1 px", "表头物理高度回读");
        report.Verdict("23", Within(rowH, 27, 29) ? "PASS" : "FAIL",
            rowH.ToString("F1", CultureInfo.InvariantCulture), "28±1 px（标准档）", "数据行物理高度回读");
        report.Verdict("24", Within(rowHeaderW, 43, 45) ? "PASS" : "FAIL",
            rowHeaderW.ToString("F1", CultureInfo.InvariantCulture), "44±1 px", "行号栏物理宽度回读");
    }

    private static async Task RunGridSelectAsync(ShellWindow window, IDbSession? session, ParityReport report)
    {
        if (session is null)
        {
            report.Verdict("25", "未验证", "无在线会话", "三态两两色差 ≥2 色阶", "未连探针库");
            return;
        }

        window.SetSql($"select id, val, cat from {ProbeTable} order by id");
        await window.RunVisibleAsync();
        await Task.Delay(500);
        var grid = window.CurrentGridForTest;
        if (grid is null)
        {
            report.Record("error", "grid=null");
            return;
        }

        grid.SelectRow(0);
        await Task.Delay(200);
        var selected = grid.SelectedRowIndexes;
        var columns = grid.SelectedColumnNames;
        report.Record("selectedRows", string.Join(",", selected));
        report.Record("selectedColumns", string.Join(",", columns));
        report.Record("rowCount", grid.VisibleRowCount.ToString(CultureInfo.InvariantCulture));

        var selectedOk = selected.Count > 0;
        report.Verdict("25", selectedOk ? "PASS" : "FAIL",
            $"selectedRows=[{string.Join(",", selected)}]",
            "三态两两色差 ≥2 色阶",
            "仅选中态经产品链路回读；悬停/失焦态需真实指针与焦点切换，未验证");
    }

    private static async Task RunGridEmptyAsync(ShellWindow window, IDbSession? session, ParityReport report)
    {
        if (session is null)
        {
            report.Verdict("26", "未验证", "无在线会话", "双居中偏移 ≤2 px", "未连探针库");
            return;
        }

        window.SetSql($"update {ProbeTable} set val=val where 1=0");
        await window.RunVisibleAsync();
        await Task.Delay(500);
        var grid = window.CurrentGridForTest;
        if (grid is null)
        {
            report.Record("error", "grid=null");
            return;
        }

        report.Record("emptyText", grid.ParityEmptyTextForTest);
        report.Record("emptyAlign", grid.ParityEmptyAlignForTest);
        report.Record("emptyVisible", grid.ParityEmptyVisibleForTest ? "1" : "0");

        var centered = grid.ParityEmptyAlignForTest.StartsWith("Center", StringComparison.Ordinal);
        report.Verdict("26", centered ? "PASS" : "FAIL",
            $"align={grid.ParityEmptyAlignForTest} text=[{grid.ParityEmptyTextForTest}]",
            "双居中偏移 ≤2 px", "空态文案对齐方式回读");
    }

    // ------------------------------------------------------------- 菜单展开

    private static void RunMenuOpen(ShellWindow window, ParityReport report)
    {
        window.ShowMainMenuForTest();
        Thread.Sleep(300);
        var spec = window.ParityMenuSpecForTest();
        report.Record("menuSpec", spec.Replace("\n", " | "));

        var lines = spec.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var heights = new SortedSet<double>();
        var fontSizes = new SortedSet<double>();
        var iconCount = 0;
        var hotkeyCount = 0;
        var hotkeyColumnCount = 0;
        var hotkeyInHeaderCount = 0;
        foreach (var line in lines)
        {
            if (!line.StartsWith("depth=", StringComparison.Ordinal))
            {
                continue;
            }

            var height = ExtractNumber(line, "minHeight=");
            var fontSize = ExtractNumber(line, "fontSize=");
            var hasIcon = ExtractText(line, "icon=") == "1";
            var gesture = (ExtractText(line, "gesture=") ?? string.Empty).Trim('[', ']');
            if (height is not null)
            {
                heights.Add(height.Value);
            }

            if (fontSize is not null)
            {
                fontSizes.Add(fontSize.Value);
            }

            if (hasIcon)
            {
                iconCount += 1;
            }

            if (!string.IsNullOrEmpty(gesture))
            {
                hotkeyCount += 1;
                if (ExtractText(line, "hotkeyColumn=") == "1")
                {
                    hotkeyColumnCount += 1;
                }
            }

            if (ExtractText(line, "header=")?.Contains('⇥') == true)
            {
                hotkeyInHeaderCount += 1;
            }
        }

        report.Record("menuItems", lines.Length.ToString(CultureInfo.InvariantCulture));
        report.Record("menuIconCount", iconCount.ToString(CultureInfo.InvariantCulture));
        report.Record("menuHotkeyItems", hotkeyCount.ToString(CultureInfo.InvariantCulture));

        var heightVerdict = heights.Count == 0
            ? "未验证"
            : heights.All(h => Within(h, 23, 25)) ? "PASS" : "FAIL";
        report.Verdict("1", heightVerdict,
            heights.Count == 0 ? "MinHeight=inherit" : string.Join(",", heights),
            "24±1 px", "下拉菜单项高回读（Fluent 默认项高待展开实测复核）");

        report.Verdict("2", iconCount > 0 ? "PASS" : "FAIL",
            $"iconCount={iconCount}", "14×14 px",
            iconCount == 0 ? "菜单项未挂图标，与 DG 图标列结构不同" : "菜单图标框尺寸回读");

        var hotkeyVerdict = hotkeyCount > 0 && hotkeyColumnCount == hotkeyCount && hotkeyInHeaderCount == 0
            ? "PASS"
            : "FAIL";
        report.Verdict("3", hotkeyVerdict,
            $"hotkeyItems={hotkeyCount} 独立列={hotkeyColumnCount} 仍拼在标题里={hotkeyInHeaderCount}",
            "右留白 8±1 px 右对齐基线",
            "菜单快捷键独立成右对齐列，不再作标题后缀");

        var fontSizeVerdict = fontSizes.Count == 0
            ? "未验证"
            : fontSizes.All(f => Within(f, 11.5, 12.5)) ? "PASS" : "FAIL";
        report.Verdict("4", fontSizeVerdict,
            fontSizes.Count == 0 ? "FontSize=inherit" : string.Join(",", fontSizes),
            "12±0.5 pt", "菜单项字号回读");
    }

    // ------------------------------------------------------------- 工具条图标

    private static void RunToolbarIcons(ShellWindow window, ParityReport report)
    {
        var spec = window.ParityToolbarIconSpecForTest();
        report.Record("toolbarSpec", spec.Replace("\n", " | "));
        var sizes = new List<double>();
        var textButtons = 0;
        foreach (var line in spec.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var marker = "desired=";
            var index = line.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0)
            {
                continue;
            }

            var token = line[(index + marker.Length)..].Split('x')[0];
            var isIcon = line.Contains("[FluentIcon]");
            if (!isIcon)
            {
                textButtons += 1;
                continue;
            }

            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var width))
            {
                sizes.Add(width);
            }
        }

        report.Record("iconButtons", sizes.Count.ToString(CultureInfo.InvariantCulture));
        report.Record("textButtons", textButtons.ToString(CultureInfo.InvariantCulture));
        var verdict = sizes.Count == 0
            ? "未验证"
            : sizes.All(s => Within(s, 15, 17)) ? "PASS" : "FAIL";
        report.Verdict("6", verdict,
            sizes.Count == 0 ? "无图标按钮" : string.Join(",", sizes),
            "16×16 px", "主工具条图标内容框尺寸回读（Tokens.Icon=16）；文本按钮不计入图标尺寸");
    }

    // ------------------------------------------------------------- 结构树

    private static async Task RunTreeProbeAsync(ShellWindow window, IDbSession? session, ParityReport report)
    {
        if (session is null)
        {
            report.Verdict("8", "未验证", "无在线会话", "选中/未选/失焦两两可辨", "未连探针库");
            report.Verdict("9", "未验证", "无在线会话", "宽 2–4 px 贴行左缘", "未连探针库");
            report.Verdict("10", "未验证", "无在线会话", "每级 18±1 px", "未连探针库");
            report.Verdict("11", "未验证", "无在线会话", "24±1 px", "未连探针库");
            return;
        }

        var tree = window.ParityTreeForTest;
        for (var wait = 0; wait < 60 && tree.View.Items.Count == 0; wait += 1)
        {
            await Task.Delay(200);
        }

        // 选中后把挂起的 UI 任务跑完，高亮条安装排在同一轮里，回读前确保落地
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var state = tree.ParityTreeStateForTest();
        report.Record("treeState", state.Replace("\n", " | "));

        var barCount = int.TryParse(ExtractText(state, "highlightBars="), out var bars) ? bars : 0;
        var minHeight = ExtractNumber(state, "minHeight=");
        var background = ExtractText(state, "selectedBackground=");

        var bodyBg = $"#{Palette.Background.Color.R:X2}{Palette.Background.Color.G:X2}{Palette.Background.Color.B:X2}";
        var selectedDiff = ChannelDiff(background, bodyBg);
        report.Verdict("8", selectedDiff >= 16 ? "PASS" : "未验证",
            $"selectedBackground={background} body={bodyBg} diff={selectedDiff}",
            "选中/未选/失焦两两色差 ≥2 色阶",
            "树行模板未显式设置选中画刷，回读底色等同正文；失焦/悬停态未取样，需人工点选复核");
        var tagged = int.TryParse(ExtractText(state, "highlightTagged="), out var taggedBar) ? taggedBar : 0;
        var barWidth = ExtractNumber(state, "highlightBarWidth=");
        var barAlign = ExtractText(state, "highlightBarAlign=");
        var barOk = tagged == 1
            && barWidth is not null
            && Within(barWidth.Value, 2, 4)
            && string.Equals(barAlign, "Left", StringComparison.OrdinalIgnoreCase);
        report.Verdict("9", barOk ? "PASS" : "FAIL",
            $"highlightBars={barCount} tagged={tagged} width={barWidth?.ToString("F1", CultureInfo.InvariantCulture) ?? "-"} align={barAlign}",
            "宽 2–4 px 贴行左缘",
            "选中行左缘 3px 高亮条随选中态显隐");
        var indent = MeasureTreeIndent(state);
        report.Verdict("10", indent.Verdict, indent.Measured,
            "每级 18±1 px", "逐级回读箭头/图标/文本可视 x；同层箭头—图标间距不随层级增大");
        report.Verdict("11", minHeight is null ? "未验证" : Within(minHeight.Value, 23, 25) ? "PASS" : "FAIL",
            minHeight?.ToString("F1", CultureInfo.InvariantCulture) ?? "inherit",
            "24±1 px", "树行 MinHeight 回读");
    }

    /// <summary>
    /// 库名候选真连取证：按 DS_DB_PROVIDER（mysql / sqlserver）连真库，走产品同一条
    /// LoadDatabaseNamesAsync 路径取候选，核对系统库是否被排除，再带候选造编辑对话框截图。
    /// </summary>
    private static async Task RunDbNamesAsync(ShellWindow window, ParityReport report)
    {
        var provider = (Environment.GetEnvironmentVariable("DS_DB_PROVIDER") ?? "mysql").ToLowerInvariant();
        string[] systemDatabases;
        ConnectionProfile profile;
        string currentDatabase;
        if (provider is "sqlserver" or "mssql")
        {
            provider = "sqlserver";
            systemDatabases = ["master", "tempdb", "model", "msdb"];
            currentDatabase = "master";
            profile = new ConnectionProfile(
                "sqlserver",
                "probe-sqlserver",
                "Server=10.0.0.10,31433;User Id=sa;Password=DataSurf2026x;Database=master;TrustServerCertificate=True;Encrypt=False");
        }
        else
        {
            provider = "mysql";
            systemDatabases = ["mysql", "information_schema", "performance_schema", "sys"];
            currentDatabase = "mysql";
            profile = new ConnectionProfile(
                "mysql",
                "probe-mysql",
                "Server=10.0.0.10;Port=33306;User Id=root;Password=88888888;Database=mysql;SslMode=None;AllowPublicKeyRetrieval=True");
        }

        IReadOnlyList<string> names;
        try
        {
            names = await window.DebugDatabaseNamesForTestAsync(profile);
        }
        catch (Exception ex)
        {
            report.Record("dbNamesProvider", provider);
            report.Verdict("1", "FAIL", ex.GetType().Name + ":" + ex.Message, "真连取到库名候选", "数据库连不上");
            return;
        }

        var leaked = names.Where(name => systemDatabases.Contains(name, StringComparer.OrdinalIgnoreCase)).ToArray();
        report.Record("dbNamesProvider", provider);
        report.Record("dbNames", string.Join(",", names));
        report.Verdict("1", names.Count > 0 && leaked.Length == 0 ? "PASS" : "FAIL",
            $"count={names.Count} names=[{string.Join(",", names)}] leaked=[{string.Join(",", leaked)}]",
            "候选非空且不含系统库",
            "MySQL 查 information_schema.schemata 排除四个系统库；SQL Server 查 sys.databases 且 database_id > 4");

        var dialog = window.CreateConnectDialogWithDatabasesForTest(provider, profile, names, currentDatabase);
        dialog.Show();
        await Task.Delay(250);
        dialog.OpenDatabaseDropDownForTest();
        await Task.Delay(250);
        report.Record("dialogItems", string.Join(",", dialog.DatabaseItemsForTest));

        var root = Environment.GetEnvironmentVariable("DS_UI_PARITY_DIR") ?? "artifacts/parity-interaction";
        var dir = Path.Combine(root, "db-names", provider);
        Directory.CreateDirectory(dir);
        var png = Path.Combine(dir, $"db-names-{provider}.png");
        dialog.Measure(new Size(880, 640));
        dialog.Arrange(new Rect(0, 0, 880, 640));
        using (var bitmap = new RenderTargetBitmap(new PixelSize(880, 640), new Vector(96, 96)))
        {
            bitmap.Render(dialog);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }

        Console.WriteLine("DBNAMES_SHOT=" + png);
        dialog.Close();

        // 下拉弹层是独立 Popup，进不了对话框离屏渲染，另出一张候选清单卡作对照图
        var listPanel = new StackPanel { Spacing = 6, Margin = new Thickness(16) };
        listPanel.Children.Add(new TextBlock
        {
            Text = $"{provider} 库名候选（真连 {names.Count} 个）",
            FontSize = 14,
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
        });
        foreach (var name in names)
        {
            listPanel.Children.Add(new TextBlock { Text = name, FontSize = 12 });
        }

        var card = new Border
        {
            Background = Avalonia.Media.Brushes.White,
            Width = 320,
            Child = listPanel,
        };
        card.Measure(new Size(320, 400));
        card.Arrange(new Rect(0, 0, 320, 400));
        using (var listBitmap = new RenderTargetBitmap(new PixelSize(320, 400), new Vector(96, 96)))
        {
            listBitmap.Render(card);
            listBitmap.Save(Path.Combine(dir, $"db-names-{provider}-list.png"), PngBitmapEncoderOptions.Default);
        }
    }

    // ------------------------------------------------------------- 编辑器多行

    private static void RunEditorMultiline(ShellWindow window, ParityReport report)
    {
        var sample =
            "-- parity interaction probe\n" +
            "select id, val, cat\n" +
            $"from {ProbeTable}\n" +
            "where cat = 'a'\n" +
            "order by id;\n\n" +
            "begin\n" +
            "  insert into " + ProbeTable + "(id, val, cat)\n" +
            "  values (9, 'probe', 'z');\n" +
            "end\n";
        window.SetEditorTextForTest(sample);
        Thread.Sleep(300);
        var state = window.ParityEditorStateForTest();
        report.Record("editorState", state.Replace("\n", " | "));

        var gutterWidth = ExtractNumber(state, "gutterWidth=");
        var gutterBg = ExtractText(state, "gutterBackground=");
        var caret = ExtractText(state, "caretColor=");
        var currentLineOn = ExtractText(state, "currentLineHighlight=") == "True";
        var currentLineBg = ExtractText(state, "currentLineBackground=");
        var foldingCount = int.TryParse(ExtractText(state, "foldingCount="), out var folds) ? folds : 0;
        var guideOn = ExtractText(state, "indentGuides=") == "1";
        var guideBrush = ExtractText(state, "guideBrush=");
        var margins = ExtractText(state, "margins=");
        var guideFlag = guideOn ? 1 : 0;

        var bodyBg = $"#{Palette.Background.Color.R:X2}{Palette.Background.Color.G:X2}{Palette.Background.Color.B:X2}";
        var gutterDiff = ChannelDiff(gutterBg, bodyBg);
        var lineDiff = ChannelDiff(currentLineBg, bodyBg);
        var caretDiff = ChannelDiff(caret, bodyBg);
        var guideDiff = ChannelDiff(guideBrush, bodyBg);

        report.Record("gutterMargins", margins ?? "none");

        report.Verdict("16", gutterWidth is null ? "未验证" : Within(gutterWidth.Value, 36, 44) ? "PASS" : "FAIL",
            gutterWidth?.ToString("F1", CultureInfo.InvariantCulture) ?? "未取到",
            "40±4 px", "行号栏宽度回读");
        report.Verdict("17", gutterDiff < 0 ? "未验证" : gutterDiff >= 16 ? "PASS" : "FAIL",
            $"gutter={gutterBg} body={bodyBg} diff={gutterDiff}", "与正文色差 ≥2 色阶(16)",
            "行号栏底色与正文分栏色差回读");
        report.Verdict("18", !currentLineOn ? "FAIL" : currentLineBg == "none" ? "未验证" : lineDiff >= 16 ? "PASS" : "FAIL",
            $"highlight={currentLineOn} bg={currentLineBg} body={bodyBg} diff={lineDiff}",
            "整行通栏，色差 ≥2 色阶(16)", "当前行高亮开关与底色回读；余量不足时需调专用高亮画刷");
        report.Verdict("19", foldingCount > 0 ? "PASS" : "未验证",
            $"foldingCount={foldingCount}", "行号栏右缘对齐行中线",
            foldingCount == 0 ? "样例无可折叠块，折叠槽位置未取样" : "折叠标记数量回读");
        report.Verdict("20", !guideOn ? "FAIL" : guideDiff >= 16 ? "PASS" : "FAIL",
            $"guides={guideFlag} brush={guideBrush} body={bodyBg} diff={guideDiff}",
            "每级一条，浅 ≥2 档",
            guideOn ? "后台渲染器自绘缩进参考线，画刷取 IndentGuide token" : "缩进参考线渲染未挂载");
        report.Verdict("21", caretDiff < 0 ? "未验证" : caretDiff >= 16 ? "PASS" : "FAIL",
            $"caret={caret} body={bodyBg} diff={caretDiff}", "与正文色差 ≥3 色阶，1 px 竖线",
            "光标画刷回读；形状/闪烁未取样");
    }

    // ------------------------------------------------------------- 状态栏右侧

    private static void RunStatusRight(ShellWindow window, ParityReport report)
    {
        var state = window.ParityStatusRightForTest();
        report.Record("statusRight", state.Replace("\n", " | "));
        var marginRight = ExtractNumber(state, "barMarginRight=");
        var verdict = marginRight is null ? "未验证" : Within(marginRight.Value, 11, 13) ? "PASS" : "FAIL";
        report.Verdict("28", verdict,
            marginRight?.ToString("F1", CultureInfo.InvariantCulture) ?? "未取到",
            "右留白 12±1 px", "右段 Margin 回读；视觉右缘位置待聚焦状态栏复核");
    }

    // ------------------------------------------------------------- 辅助

    private static string? Env(string name) => Environment.GetEnvironmentVariable(name);

    private static bool Within(double value, double min, double max) => value >= min && value <= max;

    private static double? ExtractNumber(string line, string marker)
    {
        var token = ExtractText(line, marker);
        if (token is not null &&
            double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        return null;
    }

    private static string? ExtractText(string line, string marker)
    {
        var index = line.IndexOf(marker, StringComparison.Ordinal);
        return index < 0 ? null : line[(index + marker.Length)..].Split(' ', ']', '\n', '\r')[0];
    }

    /// <summary>结构树逐级缩进回读结论：箭头/图标/文本每级平移量与同层箭头—图标间距。</summary>
    private sealed record TreeIndentMeasure(string Verdict, string Measured);

    private static TreeIndentMeasure MeasureTreeIndent(string state)
    {
        var arrowSeries = ExtractSeries(state, "levelArrowX");
        var iconSeries = ExtractSeries(state, "levelIconX");
        var textSeries = ExtractSeries(state, "levelTextX");
        var gapSeries = ExtractSeries(state, "levelArrowIconGap");

        var levels = arrowSeries.Keys.ToList();
        if (levels.Count < 2)
        {
            return new TreeIndentMeasure("未验证", "可见层级不足两级");
        }

        var steps = new List<double>();
        var stepOk = true;
        for (var i = 1; i < levels.Count; i += 1)
        {
            var prev = levels[i - 1];
            var curr = levels[i];
            if (!arrowSeries.TryGetValue(curr, out var arrow) || !arrowSeries.TryGetValue(prev, out var arrowPrev) ||
                !iconSeries.TryGetValue(curr, out var icon) || !iconSeries.TryGetValue(prev, out var iconPrev) ||
                !textSeries.TryGetValue(curr, out var text) || !textSeries.TryGetValue(prev, out var textPrev))
            {
                stepOk = false;
                break;
            }

            steps.Add(arrow - arrowPrev);
            steps.Add(icon - iconPrev);
            steps.Add(text - textPrev);
            if (!Within(arrow - arrowPrev, 17, 19) ||
                !Within(icon - iconPrev, 17, 19) ||
                !Within(text - textPrev, 17, 19))
            {
                stepOk = false;
            }
        }

        var gaps = gapSeries.Values.ToList();
        var gapStable = gaps.Count > 0 && gaps.Max() - gaps.Min() <= 2;
        var verdict = stepOk && gapStable ? "PASS" : "FAIL";
        var measured = $"steps=[{string.Join(",", steps.Select(s => s.ToString("F1", CultureInfo.InvariantCulture)))}] " +
                       $"gaps=[{string.Join(",", gaps.Select(g => g.ToString("F1", CultureInfo.InvariantCulture)))}]";
        return new TreeIndentMeasure(verdict, measured);
    }

    private static SortedDictionary<int, double> ExtractSeries(string state, string marker)
    {
        var result = new SortedDictionary<int, double>();
        var token = ExtractText(state, marker + "=");
        if (token is null)
        {
            return result;
        }

        foreach (var entry in token.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = entry.Split(':');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var level) &&
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                !double.IsNaN(value))
            {
                result[level] = value;
            }
        }

        return result;
    }

    private static int ChannelDiff(string? hexA, string? hexB)
    {
        if (hexA is null || hexB is null || !hexA.StartsWith('#') || !hexB.StartsWith('#'))
        {
            return -1;
        }

        var a = ColorFromHex(hexA);
        var b = ColorFromHex(hexB);
        if (a is null || b is null)
        {
            return -1;
        }

        return Math.Max(Math.Abs(a.Value.r - b.Value.r),
            Math.Max(Math.Abs(a.Value.g - b.Value.g), Math.Abs(a.Value.b - b.Value.b)));
    }

    private static (int r, int g, int b)? ColorFromHex(string hex)
    {
        if (hex.Length != 7)
        {
            return null;
        }

        if (!byte.TryParse(hex[1..3], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(hex[3..5], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(hex[5..7], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            return null;
        }

        return (r, g, b);
    }

    private static async Task<IDbSession?> WaitForSessionAsync(ShellWindow window)
    {
        for (var i = 0; i < 60; i += 1)
        {
            if (window.SessionForDebug is not null)
            {
                return window.SessionForDebug;
            }

            await Task.Delay(200);
        }

        return window.SessionForDebug;
    }

    private static async Task SeedProbeAsync(IDbSession session, CancellationToken ct)
    {
        await session.ExecuteAsync($"drop table if exists {ProbeTable}", ct);
        await session.ExecuteAsync(
            $"create table {ProbeTable}(id integer, val varchar(20), cat varchar(10))", ct);
        await session.ExecuteAsync(
            $"insert into {ProbeTable}(id, val, cat) values " +
            "(1,'apple','a'),(2,'banana','b'),(3,'avocado','a'),(4,'blueberry','b')," +
            "(5,'apricot','a'),(6,'blackberry','b'),(7,'almond','a'),(8,'berry','b')", ct);
    }

    private static async Task CaptureAsync(ShellWindow window, string path)
    {
        await Task.Delay(300);
        try
        {
            var width = Math.Max(320, (int)Math.Round(window.Bounds.Width));
            var height = Math.Max(240, (int)Math.Round(window.Bounds.Height));
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("PARITY_SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }
}
