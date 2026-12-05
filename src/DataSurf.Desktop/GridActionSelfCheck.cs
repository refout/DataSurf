using Avalonia;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop;

/// <summary>
/// 结果网格新动作的无人值守自检。App 在 DS_UI_GRIDACT=1 时调用 <see cref="RunAsync"/>，
/// 逐项驱动网格与外壳动作，把可断言的结果汇成一行 GRIDACT 输出；可选 DS_UI_GRIDACT_SHOT 截图。
/// </summary>
internal static class GridActionSelfCheck
{
    /// <summary>入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    internal static async Task RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_GRIDACT") != "1")
        {
            return;
        }

        var report = new Dictionary<string, int>();
        try
        {
            for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
            {
                await Task.Delay(100);
            }

            var grid = window.CurrentGridForTest;
            // 预览/编辑选第一个非主键列：主键列不允许就地改，planner 会直接拒绝。
            var editColumn = grid.ColumnCount > 1 ? 1 : 0;

            // Console.TableResult.Reload：重新执行产生当前结果的 SQL。
            try
            {
                await window.DebugReloadResultAsync();
                report["reload"] = grid.Result is not null ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT reload_err=" + ex.GetType().Name);
                report["reload"] = 0;
            }

            // Console.TableResult.ColumnsList.RestoreOriginalOrder：拖动错位后恢复原始顺序。
            try
            {
                if (grid.ColumnCount >= 2)
                {
                    grid.MoveColumn(1, 0);
                    var desynced = !grid.OrderIsOriginal;
                    grid.RestoreOriginalOrder();
                    report["order"] = desynced && grid.OrderIsOriginal ? 1 : 0;
                }
                else
                {
                    report["order"] = 1;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT order_err=" + ex.GetType().Name);
                report["order"] = 0;
            }

            // Console.TableResult.ColumnsList.PinUpToHere / UnpinSelected：固定与取消当前列固定。
            try
            {
                grid.SelectCell(0, editColumn);
                var pinned = grid.PinCurrentColumn();
                var afterPin = grid.PinnedColumnCount >= 1;
                grid.UnpinSelectedColumn();
                report["pin"] = pinned && afterPin ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT pin_err=" + ex.GetType().Name);
                report["pin"] = 0;
            }

            // Console.TableResult.ClearCell：清空当前单元格待提交改动，回到原始值。
            try
            {
                grid.SelectCell(0, 0);
                grid.SetCellValue(0, 0, "__selfcheck__");
                var before = grid.EditCount;
                grid.ClearCurrentCellEdit();
                report["clear"] = before > 0 && grid.EditCount == 0 ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT clear_err=" + ex.GetType().Name);
                report["clear"] = 0;
            }

            // Console.TableResult.SetNull：走 DML 预览链路，预览语句含 SET 与 WHERE。
            try
            {
                grid.SetCellValue(0, editColumn, null);
                var text = window.DebugBuildDmlPreview();
                grid.ClearEdits();
                report["nullPrev"] = text.Contains("SET", StringComparison.OrdinalIgnoreCase)
                    && text.Contains("WHERE", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT nullPrev_err=" + ex.GetType().Name);
                report["nullPrev"] = 0;
            }

            // Console.TableResult.SetDefault：走 DML 预览链路，预览语句含 = DEFAULT。
            try
            {
                grid.SetCellValue(0, editColumn, DefaultCellValue.Instance);
                var text = window.DebugBuildDmlPreview();
                grid.ClearEdits();
                report["defaultPrev"] = text.Contains("DEFAULT", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT defaultPrev_err=" + ex.GetType().Name);
                report["defaultPrev"] = 0;
            }

            // Console.TableResult.SubmitAndCommit：提交修改并结束事务态。
            try
            {
                await window.DebugSubmitAndCommitAsync();
                report["submitCommit"] = 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT submitCommit_err=" + ex.GetType().Name);
                report["submitCommit"] = 0;
            }

            // Console.TableResult.ToggleFilters：筛选行可见性开关。
            try
            {
                var visible = grid.FilterRowVisible;
                grid.FilterRowVisible = !visible;
                var toggled = grid.FilterRowVisible != visible;
                grid.FilterRowVisible = visible;
                report["filterRow"] = toggled ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT filterRow_err=" + ex.GetType().Name);
                report["filterRow"] = 0;
            }

            // Console.TableResult.ColumnLocalFilter：按列录入本地包含条件。
            try
            {
                grid.SetColumnCondition(0, "selfcheck");
                var has = grid.SnapshotColumnConditions().Any(pair => pair.Condition == "selfcheck");
                grid.SetColumnCondition(0, null);
                report["columnFilter"] = has ? 1 : 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT columnFilter_err=" + ex.GetType().Name);
                report["columnFilter"] = 0;
            }

            // Console.TableResult.ShowQueryForResultSet.Execute：编辑器打开并执行结果查询。
            try
            {
                await window.DebugOpenExecuteResultSetQueryAsync();
                report["openExecute"] = 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT openExecute_err=" + ex.GetType().Name);
                report["openExecute"] = 0;
            }

            // Console.TableResult.ShowQueryForResultSet.Highlight：高亮编辑器中的结果查询。
            try
            {
                window.DebugHighlightResultSetQuery();
                report["highlight"] = 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GRIDACT highlight_err=" + ex.GetType().Name);
                report["highlight"] = 0;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("GRIDACT_ERR=" + ex.GetType().Name + ":" + ex.Message);
        }

        var parts = new[]
        {
            "reload=" + report.GetValueOrDefault("reload"),
            "order=" + report.GetValueOrDefault("order"),
            "pin=" + report.GetValueOrDefault("pin"),
            "clear=" + report.GetValueOrDefault("clear"),
            "nullPrev=" + report.GetValueOrDefault("nullPrev"),
            "defaultPrev=" + report.GetValueOrDefault("defaultPrev"),
            "submitCommit=" + report.GetValueOrDefault("submitCommit"),
            "filterRow=" + report.GetValueOrDefault("filterRow"),
            "columnFilter=" + report.GetValueOrDefault("columnFilter"),
            "openExecute=" + report.GetValueOrDefault("openExecute"),
            "highlight=" + report.GetValueOrDefault("highlight"),
        };
        Console.WriteLine("GRIDACT " + string.Join(" ", parts));

        var shot = Environment.GetEnvironmentVariable("DS_UI_GRIDACT_SHOT");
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
            Console.WriteLine("GRIDACT_SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }
}
