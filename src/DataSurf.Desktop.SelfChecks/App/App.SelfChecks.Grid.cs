using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.SelfChecks.App;

internal sealed partial class SelfCheckRunner
{
    private static async Task<(bool Stop, int Failed)> RunGridQuickChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var selfCheckFailed = 0;
        var sql = Environment.GetEnvironmentVariable("DS_UI_SQL");
        if (!string.IsNullOrWhiteSpace(sql))
        {
            window.SetSql(sql);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_RUN") == "1")
        {
            // 自动连接是异步的，执行前先等会话就绪
            for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
            {
                await Task.Delay(100);
            }

            await window.RunVisibleAsync();

            if (Environment.GetEnvironmentVariable("DS_UI_OUTPUT_TAB") == "1")
            {
                // 取证用：执行失败后切到输出页签，把“失败：…”日志留在帧里；仅自检链路调用。
                await Task.Delay(400);
                window.ShowResultTabForTest("output");
                Console.WriteLine("ERR_STATUS=" + window.StatusTextForTest);
                Console.WriteLine("ERR_OUTPUT=" + window.OutputTextForTest.Replace("\r", " ").Replace("\n", " | "));
                await Task.Delay(200);
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DIAGNOSTIC") == "1")
        {
            // 取证用：不执行 SQL，只跑编辑器静态诊断并把第一条错误提示气泡展开，便于编辑器错误态入帧。
            // 仅自检链路调用，不影响生产行为。
            for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
            {
                await Task.Delay(100);
            }

            // 元数据快照没就绪时表/列比对会被跳过，先等表清单落格再跑诊断。
            for (var wait = 0; wait < 60 && window.SnapshotTableCountForTest == 0; wait++)
            {
                await Task.Delay(100);
            }

            window.RunDiagnosticsForTest();
            window.ShowFirstDiagnosticTipForTest();
            Console.WriteLine("DIAG_ERRORS=" + window.ErrorDiagnosticCountForTest);
            Console.WriteLine("DIAG_MSG=" + window.FirstErrorDiagnosticMessageForTest());
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SCRIPT_RUN") == "1")
        {
            for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
            {
                await Task.Delay(100);
            }

            await window.DebugExecuteScriptAsync();
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_RESULTMENU") == "1")
        {
            await Task.Delay(300);
            window.DebugOpenResultMenu();
            await Task.Delay(500);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_RESULTACTIONS") == "1")
        {
            await Task.Delay(400);
            Console.WriteLine("RESULT_ACTIONS=" + window.DebugResultGridActions());
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TABS") == "1")
        {
            await Task.Delay(200);
            Console.WriteLine("TABS=" + window.DebugCloseTabs());
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TABNAV") == "1")
        {
            await Task.Delay(200);
            Console.WriteLine("TABNAV=" + window.DebugTabNavigation());
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_EDITOR") == "1")
        {
            await Task.Delay(200);
            Console.WriteLine("EDITOR_OPS=" + window.DebugEditorOps());
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_GOTOROW") is { Length: > 0 } gotoRow
            && int.TryParse(gotoRow, out var rowNumber))
        {
            await Task.Delay(200);
            Console.WriteLine("GOTO_ROW=" + window.DebugGoToRow(rowNumber));
        }

        if (Environment.GetEnvironmentVariable("DS_UI_HIDEEMPTY") == "1")
        {
            await Task.Delay(300);
            var hidden = window.DebugHideEmptyColumns();
            Console.WriteLine("HIDE_EMPTY=" + hidden);
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_AGGREGATE") == "1")
        {
            await Task.Delay(400);
            window.DebugToggleAggregation();
            await Task.Delay(400);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_RESULTFILTER") is { Length: > 0 } resultFilter)
        {
            await Task.Delay(300);
            window.DebugFilterResult(resultFilter);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_RESULTSORT") is { Length: > 0 } resultSort)
        {
            await Task.Delay(300);
            window.DebugSortResult(int.Parse(resultSort));
        }

        if (Environment.GetEnvironmentVariable("DS_UI_LAYOUT") == "1")
        {
            window.LogLayout();
        }

        if (Environment.GetEnvironmentVariable("DS_UI_MENU") == "1")
        {
            window.OpenMenuForTest();
            await Task.Delay(600);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_HISTORY") == "1")
        {
            window.ShowHistoryForTest();
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_COMPLETE") == "1")
        {
            var count = await window.CountCompletionsAsync();
            Console.WriteLine("COMPLETIONS=" + count);
            if (count == 0)
            {
                selfCheckFailed = 1;
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_CHECK") == "1")
        {
            window.CheckVisible();
        }

        if (Environment.GetEnvironmentVariable("DS_UI_OPEN") is { Length: > 0 } open)
        {
            var openParts = open.Split('/', 2);
            await window.OpenTableDocumentForTestAsync(
                openParts.Length == 2 ? openParts[0] : "public",
                openParts[^1]);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_OPEN_SELECT") == "1")
        {
            // 取证用：开窗落格后选中首行，便于整行选中态入帧。仅自检链路调用。
            // 必须取当前文档的 ActiveGrid（table.Grid），外壳壳层 _grid 是空壳。
            var grid = window.CurrentGridForTest;
            var rowsReady = false;
            for (var wait = 0; wait < 30 && !rowsReady; wait++)
            {
                await Task.Delay(100);
                rowsReady = grid.VisibleRowCount > 0;
            }

            var selected = grid.GoToRow(1);
            Console.WriteLine("OPEN_SELECT rows=" + grid.VisibleRowCount + " goto=" + selected);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_COLFILTER") is { Length: > 0 } colFilter)
        {
            // 格式：public/users:4:false
            var parts = colFilter.Split(':');
            var table = parts[0].Split('/', 2);
            var document = await window.OpenTableDocumentForTestAsync(
                table.Length == 2 ? table[0] : "public",
                table[^1]);
            await Task.Delay(600);
            if (document is not null)
            {
                var column = int.Parse(parts.Length > 1 ? parts[1] : "0");
                var value = parts.Length > 2 ? parts[2] : "false";
                document.DebugFilterColumn(column, value);
                if (Environment.GetEnvironmentVariable("DS_UI_COLFILTER2") is { Length: > 0 } second)
                {
                    var secondParts = second.Split(':');
                    if (secondParts.Length == 2)
                    {
                        document.DebugFilterColumn(int.Parse(secondParts[0]), secondParts[1]);
                    }
                }

                if (Environment.GetEnvironmentVariable("DS_UI_COLFILTER_SORT") == "1")
                {
                    await document.DebugSortColumnAsync(column);
                }
            }

            await Task.Delay(400);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_COLDRAG") is { Length: > 0 } dragTarget)
        {
            // 格式：public/users:2:0（列序号 → 目标显示位置）
            var parts = dragTarget.Split(':');
            var table = parts[0].Split('/', 2);
            var dragDocument = await window.OpenTableDocumentForTestAsync(
                table.Length == 2 ? table[0] : "public",
                table[^1]);
            await Task.Delay(600);
            if (dragDocument is not null)
            {
                await dragDocument.DebugDragColumnAsync(
                    int.Parse(parts.Length > 1 ? parts[1] : "1"),
                    int.Parse(parts.Length > 2 ? parts[2] : "0"));
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_COLUMNS") is { Length: > 0 } columnsTarget)
        {
            var parts = columnsTarget.Split('/', 2);
            var document = await window.OpenTableDocumentForTestAsync(
                parts.Length == 2 ? parts[0] : "public",
                parts[^1]);
            await Task.Delay(800);
            document?.DebugOpenColumns();
            await Task.Delay(600);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DETAIL") is { Length: > 0 } target)
        {
            var parts = target.Split('/', 2);
            await window.ShowObjectDetailAsync(parts.Length == 2 ? parts[0] : "public", parts[^1]);
            if (Environment.GetEnvironmentVariable("DS_UI_DETAIL_TAB") is { Length: > 0 } detailTab)
            {
                await Task.Delay(500);
                window.ShowDetailTabForDebug(detailTab);
                await Task.Delay(2000);
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DDL") == "1")
        {
            await window.DebugShowDdlAsync();
        }

        if (Environment.GetEnvironmentVariable("DS_UI_PACK") == "1")
        {
            var packWindow = new ConfigPackWindow(
                DataSurf.Core.Connections.ConnectionStore.Default,
                DataSurf.Core.Actions.CustomActionStore.Default,
                DataSurf.Core.Connections.ConnectionStore.DefaultDirectory());
            packWindow.Show();
            await Task.Delay(500);
            if (Environment.GetEnvironmentVariable("DS_UI_PACK_SHOT") is { Length: > 0 } packShot)
            {
                using var packBitmap = new RenderTargetBitmap(new PixelSize(780, 620), new Vector(96, 96));
                packBitmap.Render(packWindow);
                packBitmap.Save(packShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + packShot + " 780x620 pack");
            }

            packWindow.Close();
        }
        return (false, selfCheckFailed);
    }

    private static async Task<(bool Stop, int Failed)> RunGridViewChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var selfCheckFailed = 0;
        if (Environment.GetEnvironmentVariable("DS_UI_GRIDVIEW") is { Length: > 0 } gridView)
        {
            var parts = gridView.Split(':', 2);
            Console.WriteLine("GRIDVIEW " + await window.DebugGridViewAsync(
                parts.Length > 1 ? parts[0] : "public",
                parts.Length > 1 ? parts[1] : parts[0]));
            if (Environment.GetEnvironmentVariable("DS_UI_RENAMECOL") is { Length: > 0 } renameAlias)
            {
                Console.WriteLine(window.DebugRenameColumn(renameAlias));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_HIDECOLS") is { Length: > 0 })
            {
                Console.WriteLine(window.DebugHideOtherColumns());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_GROUPS") is { Length: > 0 })
            {
                Console.WriteLine(window.DebugGroupSummary());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_MULTISORT") is { Length: > 0 })
            {
                Console.WriteLine(window.DebugMultiSort());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TREE") is { Length: > 0 })
            {
                Console.WriteLine(window.DebugTreeTable());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_ACTIONS") is { Length: > 0 })
            {
                Console.WriteLine(window.DebugGridActions());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RENAMETAB") is { Length: > 0 } tabName)
            {
                window.AddQueryTabForTest(string.Empty);
                Console.WriteLine(window.DebugRenameTab(tabName));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TREE_SHOT") is { Length: > 0 } treeShot)
            {
                var treeWindow = GridTreeWindow.ForTest("id", window.CurrentGridForTest.BuildTreeNodes(0));
                treeWindow.Show();
                await Task.Delay(400);
                using var treeBitmap = new RenderTargetBitmap(new PixelSize(680, 560), new Vector(96, 96));
                treeBitmap.Render(treeWindow);
                treeBitmap.Save(treeShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + treeShot + " 680x560 tree");
                treeWindow.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_REFERENCING_SHOT") is { Length: > 0 } referencingShot)
            {
                var referencingWindow = ReferencingWindow.ForTest(new[]
                {
                    new ReferencingWindow.Option(
                        "public.orders (user_id) · orders_user_id_fkey",
                        "select * from \"public\".\"orders\" where \"user_id\" = 1 limit 200;"),
                    new ReferencingWindow.Option(
                        "public.order_items (order_id) · order_items_order_id_fkey",
                        "select * from \"public\".\"order_items\" where \"order_id\" = 3 limit 200;"),
                });
                referencingWindow.Show();
                await Task.Delay(400);
                using var referencingBitmap = new RenderTargetBitmap(new PixelSize(520, 460), new Vector(96, 96));
                referencingBitmap.Render(referencingWindow);
                referencingBitmap.Save(referencingShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + referencingShot + " 520x460 referencing");
                referencingWindow.Close();
            }


            if (Environment.GetEnvironmentVariable("DS_UI_GROUP_SHOT") is { Length: > 0 } groupShot)
            {
                var groupWindow = GridGroupWindow.ForTest("id", window.CurrentGridForTest.GroupSummaryForTest());
                groupWindow.Show();
                await Task.Delay(400);
                using var groupBitmap = new RenderTargetBitmap(new PixelSize(460, 520), new Vector(96, 96));
                groupBitmap.Render(groupWindow);
                groupBitmap.Save(groupShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + groupShot + " 460x520 groups");
                groupWindow.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RECORD_SHOT") is { Length: > 0 } recordShot)
            {
                var recordWindow = GridRecordWindow.ForTest(window.CurrentGridForTest);
                recordWindow.Show();
                await Task.Delay(400);
                using var recordBitmap = new RenderTargetBitmap(new PixelSize(620, 560), new Vector(96, 96));
                recordBitmap.Render(recordWindow);
                recordBitmap.Save(recordShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + recordShot + " 620x560 record");
                recordWindow.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COLUMNS_SHOT") is { Length: > 0 } columnsShot)
            {
                var columnsWindow = GridColumnsWindow.ForTest(window.CurrentGridForTest);
                columnsWindow.Show();
                await Task.Delay(400);
                using var columnsBitmap = new RenderTargetBitmap(new PixelSize(420, 560), new Vector(96, 96));
                columnsBitmap.Render(columnsWindow);
                columnsBitmap.Save(columnsShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + columnsShot + " 420x560 columns");
                columnsWindow.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_CHART_SHOT") is { Length: > 0 } chartShot)
            {
                var chartWindow = GridChartWindow.ForTest(window.CurrentGridForTest);
                if (Environment.GetEnvironmentVariable("DS_UI_CHART_ORDER") is { Length: > 0 } chartOrder
                    && int.TryParse(chartOrder, out var orderIndex))
                {
                    chartWindow.OrderForTest = orderIndex;
                }

                chartWindow.Show();
                await Task.Delay(500);
                Console.WriteLine("CHART " + chartWindow.SummaryForTest);
                using var chartBitmap = new RenderTargetBitmap(new PixelSize(820, 620), new Vector(96, 96));
                chartBitmap.Render(chartWindow);
                chartBitmap.Save(chartShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + chartShot + " 820x620 chart");
                chartWindow.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_CELLCMP_SHOT") is { Length: > 0 } cellCompareShot)
            {
                var cellCompare = CellCompareWindow.ForTest(
                    "note",
                    Environment.GetEnvironmentVariable("DS_UI_CELLCMP_LEFT") ?? "select 1",
                    Environment.GetEnvironmentVariable("DS_UI_CELLCMP_RIGHT") ?? "select 2");
                cellCompare.Show();
                await Task.Delay(300);
                Console.WriteLine("CELLCMP " + cellCompare.SummaryForTest);
                using var cellCompareBitmap = new RenderTargetBitmap(new PixelSize(980, 560), new Vector(96, 96));
                cellCompareBitmap.Render(cellCompare);
                cellCompareBitmap.Save(cellCompareShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + cellCompareShot + " 980x560 cellcmp");
                cellCompare.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TRANSPOSE_SHOT") is { Length: > 0 } transposeShot)
            {
                var transposeWindow = GridTransposeWindow.ForTest(window.CurrentGridForTest);
                transposeWindow.Show();
                await Task.Delay(400);
                Console.WriteLine("TRANSPOSE lines=" + transposeWindow.TextForTest.Split('\n').Length
                                                   + " chars=" + transposeWindow.TextForTest.Length);
                using var transposeBitmap = new RenderTargetBitmap(new PixelSize(880, 560), new Vector(96, 96));
                transposeBitmap.Render(transposeWindow);
                transposeBitmap.Save(transposeShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + transposeShot + " 880x560 transpose");
                transposeWindow.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_DMLPREVIEW") is { Length: > 0 } dmlPreview)
            {
                var dml = dmlPreview.Split(':', 3);
                Console.WriteLine("DML " + window.DebugDmlPreview(
                    int.Parse(dml[0]),
                    int.Parse(dml[1]),
                    dml.Length > 2 ? dml[2] : "1"));
            }

            await Task.Delay(200);
        }
        return (false, selfCheckFailed);
    }
}
