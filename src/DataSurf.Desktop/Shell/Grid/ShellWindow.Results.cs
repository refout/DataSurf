using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Console;
using DataSurf.Core.Export;
using DataSurf.Core.Results;
using DataSurf.Sql.Structure;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 结果区执行、脚本结果、分页、执行计划与基线比较。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>
    /// 导出当前结果。格式复用 CLI 那套 ResultWriter，界面不另写一份，
    /// 保证同一个结果从哪条入口导出都是同样的字面量。
    /// </summary>
    private async Task ExportAsync(string format, QueryResult? result = null)
    {
        result ??= _grid.Result;
        if (result is null || result.Columns.Count == 0)
        {
            SetStatus(Ui.T("Grid Run Query Before Export"), error: true);
            return;
        }

        var extension = format switch
        {
            "json" => "json",
            "insert" => "sql",
            "xlsx" => "xlsx",
            _ => "csv",
        };
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出结果",
            SuggestedFileName = "result." + extension,
            DefaultExtension = extension,
            FileTypeChoices = new[]
            {
                new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = new[] { "*." + extension } },
            },
        });

        if (file is null)
        {
            return;
        }

        if (format == "xlsx")
        {
            await using var workbook = await file.OpenWriteAsync();
            await workbook.WriteAsync(DataSurf.Core.Export.ExcelResultWriter.ToBytes(result));
            SetStatus(Ui.T("Grid Rows Exported To", result.Rows.Count, file.Name));
            AppendOutput("导出 XLSX：" + file.Path.LocalPath);
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        System.Text.Encoding encoding;
        if (format == "csv")
        {
            // CSV 导出吃网格 CSV 选项：分隔符 / 引号 / 表头 / 换行 / NULL 占位与编码都落到文件字节。
            // 逐行流式写，大结果集不在内存拼整串。
            var options = ResultGridView.CsvOptions;
            var headers = result.Columns.Select(static column => column.Name).ToArray();
            encoding = ResolveCsvEncoding(options.Encoding);
            await using var writer = new StreamWriter(stream, encoding);
            var exportRows = result.Rows.Select(row => Enumerable.Range(0, result.Columns.Count)
                .Select(index => row[index] is null or DBNull
                    ? options.NullText
                    : ExportCellText(row[index]))
                .ToArray());
            CsvExportOptions.Write(headers, exportRows, options, writer);
        }
        else if (format == "insert")
        {
            encoding = _settings.ExportEncoding switch
            {
                "utf-8-bom" => new System.Text.UTF8Encoding(true),
                "utf-16" => new System.Text.UnicodeEncoding(false, true),
                _ => new System.Text.UTF8Encoding(false),
            };
            await using var writer = new StreamWriter(stream, encoding);
            ResultWriter.WriteInsertStatements(GuessSchema(), GuessTable(), result, writer);
        }
        else
        {
            // JSON 是快照导出；小结果集整串写。
            string text = format == "json" ? ResultWriter.ToJson(result) : ResultWriter.ToCsv(result);
            encoding = _settings.ExportEncoding switch
            {
                "utf-8-bom" => new System.Text.UTF8Encoding(true),
                "utf-16" => new System.Text.UnicodeEncoding(false, true),
                _ => new System.Text.UTF8Encoding(false),
            };
            await using var writer = new StreamWriter(stream, encoding);
            await writer.WriteAsync(text);
        }

        SetStatus(Ui.T("Grid Rows Exported To", result.Rows.Count, file.Name));
        AppendOutput("导出 " + format.ToUpperInvariant() + "：" + file.Path.LocalPath);
    }

    private string GuessSchema() => string.IsNullOrEmpty(_breadcrumb.Text)
        ? "public"
        : _breadcrumb.Text.Split(new[] { '/', '>' }, StringSplitOptions.RemoveEmptyEntries)[^1].Trim();

    /// <summary>从当前语句里猜表名，猜不到就叫 exported_rows——INSERT 导出需要个落点。</summary>
    private string GuessTable()
    {
        var sql = " " + (_editor.Text ?? string.Empty).Replace("\n", " ", StringComparison.Ordinal) + " ";
        var index = sql.IndexOf(" from ", StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return "exported_rows";
        }

        var rest = sql[(index + 6)..].TrimStart();
        var end = rest.IndexOfAny(new[] { ' ', ',', ';', '(', '\t' });
        var name = end < 0 ? rest : rest[..end];
        name = name.Trim('"');
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[(dot + 1)..].Trim('"') : name;
    }

    private enum ResultTab
    {
        Data,
        Output,
        Plan,
    }

    /// <summary>结果区折叠只留标题行；展开时恢复用户拖过的高度。</summary>
    private void ToggleResultCollapsed()
    {
        if (_workGrid is null)
        {
            return;
        }

        if (!_resultCollapsed)
        {
            var actual = _workGrid.RowDefinitions[2].ActualHeight;
            if (actual > 60)
            {
                _resultHeight = actual;
            }

            _resultCollapsed = true;
        }
        else
        {
            _resultCollapsed = false;
        }

        ApplyResultLayout();
    }

    /// <summary>结果区底部的聚合条，和 DataGrip 一样按当前列统计。</summary>
    private void ToggleAggregation()
    {
        _aggregateEnabled = !_aggregateEnabled;
        _grid.AggregationVisible = _aggregateEnabled;
        if (_aggregateButton is not null)
        {
            _aggregateButton.Content = Icons.View(
                "aggregate",
                Tokens.Icon,
                _aggregateEnabled ? Palette.Accent : Palette.Muted);
            ToolTip.SetTip(_aggregateButton, _aggregateEnabled ? "隐藏聚合" : "显示聚合");
        }

        if (_resultCollapsed)
        {
            ToggleResultCollapsed();
        }
    }

    private void ApplyResultLayout()
    {
        if (_workGrid is null)
        {
            return;
        }

        var query = _showingQuery;
        if (_resultBody is not null)
        {
            _resultBody.IsVisible = query && !_resultCollapsed;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = query && !_resultCollapsed;
        }

        if (_resultCollapseButton is not null)
        {
            _resultCollapseButton.Content = Icons.View(
                _resultCollapsed ? "chevron-up" : "chevron-down",
                Tokens.Icon,
                Palette.Muted);
            ToolTip.SetTip(_resultCollapseButton, _resultCollapsed ? "展开结果" : "收起结果");
        }

        if (query)
        {
            _workGrid.RowDefinitions[1].Height = _resultCollapsed ? new GridLength(0) : new GridLength(3);
            _workGrid.RowDefinitions[2].Height = new GridLength(_resultCollapsed ? 34 : _resultHeight);
        }
        else
        {
            _workGrid.RowDefinitions[1].Height = new GridLength(0);
            _workGrid.RowDefinitions[2].Height = new GridLength(0);
        }
    }

    private void ShowResultTab(ResultTab tab)
    {
        _showingOutput = tab == ResultTab.Output;
        _grid.IsVisible = tab == ResultTab.Data;
        _outputScroll.IsVisible = tab == ResultTab.Output;
        _planView.IsVisible = tab == ResultTab.Plan;

        if (_resultTabs is not null && _resultTabs.SelectedIndex != (int)tab)
        {
            _resultTabs.SelectedIndex = (int)tab;
        }
    }

    private void ShowPlan(string sql, QueryResult plan)
    {
        string? json = null;
        if (plan.Rows.Count == 1
            && plan.Rows[0].Length == 1
            && plan.Rows[0][0] is string text
            && text.TrimStart().StartsWith('['))
        {
            json = text;
        }

        var lines = new System.Text.StringBuilder();
        lines.Append("语句  ").Append(Preview(sql)).Append('\n').Append('\n');
        if (plan.Columns.Count == 0)
        {
            lines.Append(plan.Message ?? "（没有返回执行计划）");
        }
        else if (json is not null)
        {
            lines.Append(PlanView.Pretty(json));
        }
        else
        {
            foreach (var row in plan.Rows)
            {
                lines.Append(string.Join("  ", row.Select(static v => v?.ToString() ?? "NULL"))).Append('\n');
            }
        }

        lines.Append('\n').Append("耗时 ").Append(plan.Elapsed.TotalMilliseconds.ToString("F1")).Append(" ms");

        var parsed = PlanTreeParser.Parse(ProviderId, PlanText(plan));
        _planView.Show(parsed, lines.ToString());
        ShowResultTab(ResultTab.Plan);
    }

    /// <summary>留住最近两份计划文本，供并排比较。</summary>
    private void KeepPlan(string sql, QueryResult plan)
    {
        var text = PlanText(plan);
        _previousPlan = _lastPlan;
        _lastPlan = (Preview(sql), text);
    }

    private static string PlanText(QueryResult plan)
    {
        var lines = new System.Text.StringBuilder();
        lines.Append(plan.Message ?? string.Empty);
        foreach (var row in plan.Rows)
        {
            lines.Append('\n').Append(string.Join("  ", row.Select(static v => v?.ToString() ?? "NULL")));
        }

        return lines.ToString();
    }

    /// <summary>并排比较最近两份计划；不足两份就提示先生成。</summary>
    private void ComparePlans()
    {
        if (_lastPlan is not { } right || _previousPlan is not { } left)
        {
            SetStatus(Ui.T("Grid Plan Compare Two First"), error: true);
            return;
        }

        var window = new PlanCompareWindow(left.Label, left.Text, right.Label, right.Text);
        _planCompareWindow = window;
        window.Show(this);
    }

    private void SetRunning(bool running)
    {
        if (_runButton is null)
        {
            return;
        }

        _runButton.Content = running
            ? Icons.Solid("stop", Tokens.Icon, Palette.Error)
            : Icons.Solid("play", Tokens.Icon, Palette.Run);
        ToolTip.SetTip(_runButton, running ? "停止当前执行" : "执行光标处语句或选中内容（F5 / Ctrl+Enter）");
    }

    /// <summary>
    /// 一次执行的生命周期起点：占住忙标记、建取消源、按连接或设置挂超时定时器。
    /// 所有执行入口共用同一取消源，停止按钮才能真正中断在飞语句；结束时交给 <see cref="EndExecution"/> 收尾。
    /// </summary>
    private (CancellationTokenSource Cts, Timer? Deadline, int TimeoutSeconds) BeginExecution()
    {
        _busy = true;
        _execution = new CancellationTokenSource();
        SetRunning(true);
        _commandTimedOut = false;
        var timeoutSeconds = _profile?.CommandTimeoutSeconds ?? _settings.CommandTimeoutSeconds;
        Timer? deadline = null;
        if (timeoutSeconds > 0)
        {
            var execution = _execution;
            deadline = new Timer(
                _ =>
                {
                    _commandTimedOut = true;
                    execution.Cancel();
                },
                null,
                TimeSpan.FromSeconds(timeoutSeconds),
                Timeout.InfiniteTimeSpan);
        }

        return (_execution, deadline, timeoutSeconds);
    }

    /// <summary>一次执行的生命周期收尾：复位忙标记、释放定时器与取消源、刷新事务条。</summary>
    private void EndExecution(Timer? deadline)
    {
        _busy = false;
        SetRunning(false);
        deadline?.Dispose();
        _execution?.Dispose();
        _execution = null;
        UpdateTransactionBar();
    }

    private async Task ExecuteAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_busy)
        {
            _execution?.Cancel();
            return;
        }

        var (execution, deadline, timeoutSeconds) = BeginExecution();
        var token = execution.Token;

        ShowQueryEditor();
        SetStatus("执行中…");
        AppendOutput("执行：" + Preview(_editor.TextArea.Selection.IsEmpty
            ? _editor.Text ?? string.Empty
            : _editor.TextArea.Selection.GetText()));

        try
        {
            var selection = _editor.TextArea.Selection;
            var executed = selection.IsEmpty ? _editor.Text ?? string.Empty : selection.GetText();
            var statement = selection.IsEmpty
                ? StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset)
                : executed;
            WarnRisk(selection.IsEmpty ? CurrentStatement() : executed);

            QueryResult result;
            string statementText;
            TimeSpan total;
            ParameterPlan? pagingPlan = null;
            var parameterKeys = SupportsParameters ? ParameterBinder.Describe(statement) : (IReadOnlyList<string>)Array.Empty<string>();
            if (parameterKeys.Count > 0)
            {
                var dialog = new ParameterDialog(parameterKeys);
                dialog.Show(this);
                var inputs = await dialog.Result;
                if (inputs is null)
                {
                    SetStatus("已取消");
                    AppendOutput("参数未填，未执行");
                    return;
                }

                pagingPlan = ParameterBinder.Plan(statement, _session.Descriptor.Id, inputs);
                var parameterOutcome = await _pipeline.RunWithParametersAsync(_session, statement, pagingPlan, token);
                result = parameterOutcome.Result;
                statementText = parameterOutcome.Statement;
                total = parameterOutcome.Total;
            }
            else
            {
                var outcome = selection.IsEmpty
                    ? await _pipeline.RunAtCaretAsync(_session, _editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset, token)
                    : await _pipeline.RunAsync(_session, selection.GetText(), token);
                result = outcome.Result;
                statementText = outcome.Statement;
                total = outcome.Total;
            }

            ApplyResult(result);
            _lastSql = selection.IsEmpty
                ? StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset)
                : executed;
            // 分批上下文以实际执行的语句为准：参数化时用绑定占位符后的 plan.Sql，下一批按同一套值重新绑定。
            var pagingSourceSql = pagingPlan?.Sql ?? statementText;
            var pagingDecision = QueryPaging.Classify(pagingSourceSql, _session.Dialect);
            _pagingCanPage = pagingDecision.CanPage;
            _pagingReason = pagingDecision.Reason;
            _pagingOriginalSql = pagingSourceSql;
            _pagingLastPageSql = null;
            _pagingEnded = false;
            _pagingPlan = pagingPlan;
            _grid.SetPagingContext(_pagingCanPage, _pagingReason);
            await RefreshEditabilityAsync(_lastSql);

            RecordHistory(statementText, total, ResultRowCount(result));
            SnapshotEditorHistory();
            DataSurf.Core.Diagnostics.Log.Info("execute", "statement-done", total.TotalMilliseconds);
            SetStatus("执行完成 · " + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
            AppendOutput(_resultSummary.Text ?? string.Empty);
        }
        catch (OperationCanceledException)
        {
            if (_commandTimedOut)
            {
                SetStatus("命令超时（" + timeoutSeconds + " 秒），已取消", error: true);
                AppendOutput("命令超时（" + timeoutSeconds + " 秒），已取消");
            }
            else
            {
                SetStatus("已取消");
                AppendOutput("执行已取消");
            }
        }
        catch (ProviderException ex)
        {
            var timedOut = ex.Kind == ProviderErrorKind.Timeout
                || (_commandTimedOut && ex.Kind == ProviderErrorKind.Cancelled);
            if (timedOut)
            {
                SetStatus("命令超时（" + timeoutSeconds + " 秒），已取消", error: true);
                AppendOutput("命令超时（" + timeoutSeconds + " 秒），已取消");
                RecordHistoryFailure(CurrentStatement(), "命令超时");
                return;
            }

            RecordHistoryFailure(CurrentStatement(), ex.Message);
            _grid.SetResult(null);
            ResetPagingState();
            _resultSummary.Text = string.Empty;
            _resultFlags.Text = string.Empty;
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            OfferReconnect(ex);
        }
        catch (Exception ex)
        {
            RecordHistoryFailure(CurrentStatement(), ex.Message);
            _grid.SetResult(null);
            ResetPagingState();
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("失败：" + ex.GetType().Name + "：" + ex.Message);
            OfferReconnect(ex);
        }
        finally
        {
            EndExecution(deadline);
        }
    }

    /// <summary>整段脚本逐条执行。任何一条失败都停下，前面的语句已经生效，界面如实显示停在哪。</summary>
    private async Task ExecuteScriptAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_busy)
        {
            SetStatus("已有语句在执行", error: true);
            return;
        }

        var (scriptExecution, scriptDeadline, _) = BeginExecution();
        var scriptToken = scriptExecution.Token;
        ShowQueryEditor();
        SetStatus("执行脚本…");
        AppendOutput("执行脚本：" + Preview(_editor.Text ?? string.Empty));

        try
        {
            WarnRisk(_editor.Text ?? string.Empty);
            var outcomes = await _pipeline.RunScriptAsync(_session, _editor.Text ?? string.Empty, scriptToken);
            ShowScriptResults(outcomes);
            ResetPagingState();

            foreach (var outcome in outcomes)
            {
                RecordHistory(outcome.Statement, outcome.Total, ResultRowCount(outcome.Result));
                AppendOutput(outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms  " + Preview(outcome.Statement));
            }

            SetStatus("脚本完成 · " + outcomes.Count + " 条");
            ShowResultTab(ResultTab.Data);
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
            AppendOutput("脚本已取消");
        }
        catch (ProviderException ex)
        {
            RecordHistoryFailure(_editor.Text ?? string.Empty, ex.Message);
            SetStatus(ex.Message, error: true);
            AppendOutput("脚本中断：" + ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("脚本中断：" + ex.GetType().Name + "：" + ex.Message);
        }
        finally
        {
            EndExecution(scriptDeadline);
        }
    }

    /// <summary>执行计划只看光标所在的那一条，不跑整段。</summary>
    /// <summary>把一次执行结果铺到界面上：网格、统计、截断标记，顺带复位待提交条。</summary>
    private void ApplyResult(QueryResult result)
    {
        _scriptResults.Clear();
        _scriptSelections.Clear();
        _activeScriptResult = -1;
        UpdateResultSetStrip();
        ShowResultInGrid(result);
    }

    /// <summary>脚本结果多于一条时，在结果区上方排一行结果集切换。</summary>
    private void ShowScriptResults(IReadOnlyList<ExecutionOutcome> outcomes)
    {
        _scriptResults.Clear();
        _scriptSelections.Clear();
        for (var index = 0; index < outcomes.Count; index++)
        {
            var result = outcomes[index].Result;
            if (result.Columns.Count == 0)
            {
                continue;
            }

            _scriptResults.Add(("结果 " + (_scriptResults.Count + 1), result));
        }

        if (_scriptResults.Count == 0)
        {
            ApplyResult(outcomes[^1].Result);
            return;
        }

        _activeScriptResult = _scriptResults.Count - 1;
        UpdateResultSetStrip();
        ShowScriptResult(_activeScriptResult);
    }

    private void UpdateResultSetStrip()
    {
        _resultSetStrip.Children.Clear();
        if (_resultSetStripHost is not null)
        {
            _resultSetStripHost.IsVisible = _scriptResults.Count > 1;
        }

        for (var index = 0; index < _scriptResults.Count; index++)
        {
            var captured = index;
            var selected = index == _activeScriptResult;
            var button = new Button
            {
                Content = _scriptResults[index].Label,
                FontSize = 12,
                Padding = new Thickness(9, 2),
                MinHeight = 24,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = selected ? Palette.Accent : Palette.Muted,
            };
            ToolTip.SetTip(button, "切换到 " + _scriptResults[index].Label);
            button.Click += (_, _) => ShowScriptResult(captured);
            _resultSetStrip.Children.Add(new Border
            {
                BorderBrush = selected ? Palette.Accent : Brushes.Transparent,
                BorderThickness = new Thickness(0, 0, 0, 2),
                Child = button,
            });
        }
    }

    private void ShowScriptResult(int index)
    {
        if (index < 0 || index >= _scriptResults.Count)
        {
            return;
        }

        if (_activeScriptResult >= 0)
        {
            _scriptSelections[_activeScriptResult] = _grid.SelectedRowIndex;
        }

        _activeScriptResult = index;
        UpdateResultSetStrip();
        ShowResultInGrid(_scriptResults[index].Result);
        if (_scriptSelections.TryGetValue(index, out var row))
        {
            _grid.RestoreRow(row);
        }

        ShowResultTab(ResultTab.Data);
    }

    /// <summary>Ctrl+G：按当前页的可见行号定位。</summary>
    private async Task GoToRowAsync()
    {
        if (_grid.VisibleRowCount == 0)
        {
            SetStatus(Ui.T("Grid No Row To Locate"), error: true);
            return;
        }

        var text = await PromptWindow.ShowAsync(
            this,
            "转到行",
            "行号（1 - " + _grid.VisibleRowCount + "）",
            string.Empty,
            "转到",
            "只在本页已加载并显示的行里定位，不重新查库。");
        if (text is null)
        {
            return;
        }

        if (!int.TryParse(text, out var number) || !_grid.GoToRow(number))
        {
            SetStatus(Ui.T("Grid Row Number Out Of Range", _grid.VisibleRowCount), error: true);
            return;
        }

        SetStatus(Ui.T("Grid Row Located", number));
    }

    private void ShowResultInGrid(QueryResult result)
    {
        _grid.ClearLocalView();
        _querySortIndex = -1;
        _querySortDesc = false;
        _grid.SortOrders = Array.Empty<(string Column, bool Descending)>();
        _grid.SetResult(result);
        UpdateEditBar();
        _resultBaseSummary = result.Columns.Count > 0
            ? Ui.T("Grid Result Summary Rows Cols", result.Rows.Count, result.Columns.Count, result.Elapsed.TotalMilliseconds.ToString("F1"))
            : Ui.T("Grid Result Summary Affected Rows", result.AffectedRows, result.Elapsed.TotalMilliseconds.ToString("F1"));
        _resultFlags.Text = result.Truncated ? Ui.T("Grid Result Truncated Flag") : string.Empty;
        UpdateResultSummary();
    }

    /// <summary>清空分批取数的上下文；换结果、断连或失败时调用。</summary>
    private void ResetPagingState()
    {
        _pagingCanPage = false;
        _pagingReason = null;
        _pagingOriginalSql = string.Empty;
        _pagingLastPageSql = null;
        _pagingEnded = false;
        _pagingPlan = null;
    }

    /// <summary>从服务器取下一批：offset=已加载行数，重新查库后追加到现有行集合。</summary>
    private async Task FetchNextBatchAsync()
    {
        if (_session is null)
        {
            SetStatus(Ui.T("Connect A Data Source First"), error: true);
            return;
        }

        if (_busy)
        {
            SetStatus("已有语句在执行", error: true);
            return;
        }

        if (!_pagingCanPage)
        {
            SetStatus(string.IsNullOrWhiteSpace(_pagingReason) ? Ui.T("Grid Paging Not Supported") : _pagingReason, error: true);
            return;
        }

        if (_pagingEnded)
        {
            SetStatus(Ui.T("Grid Last Page No More Rows"));
            return;
        }

        var dialect = _session.Dialect;
        var offset = _grid.LoadedRowCount;
        var plan = QueryPaging.BuildPlan(_pagingOriginalSql, dialect, QueryPaging.DefaultBatchSize, offset);

        var (execution, deadline, _) = BeginExecution();
        var token = execution.Token;
        try
        {
            // 参数化时必须为分页语句另建 plan：管道真正执行的是 plan.Sql（text 只用于留痕/风险判定），
            // 沿用首屏 plan 会把原始语句再发一次，导致重复行。值/风格/键沿用首屏绑定。
            var outcome = _pagingPlan is { Values.Count: > 0 }
                ? await _pipeline.RunWithParametersAsync(
                    _session,
                    plan.PageSql,
                    new ParameterPlan(plan.PageSql, _pagingPlan.Values, _pagingPlan.Style, _pagingPlan.Names),
                    token)
                : await _pipeline.RunAsync(_session, plan.PageSql, token);
            var append = _grid.AppendPage(outcome.Result, QueryPaging.DefaultBatchSize);
            if (!append.Ok)
            {
                var reason = append.Reason ?? Ui.T("Grid Append Structure Mismatch");
                SetStatus(reason, error: true);
                AppendOutput("下一批追加失败：" + reason);
                return;
            }

            _pagingLastPageSql = plan.PageSql;
            _pagingEnded = append.Ended;
            var total = _grid.LoadedRowCount;
            var columnCount = _grid.ColumnCount;
            _resultBaseSummary = append.Ended
                ? Ui.T("Grid Summary Last Page", total, columnCount)
                : Ui.T("Grid Summary Loaded More", total, columnCount);
            _resultFlags.Text = string.Empty;
            _grid.RefreshAggregation();
            UpdateResultSummary();
            SetStatus(append.Ended
                ? Ui.T("Grid Status Last Page", total)
                : Ui.T("Grid Status Appended Rows", outcome.Result.Rows.Count, total));
            AppendOutput("下一批：offset=" + offset + "，取 " + outcome.Result.Rows.Count + " 行");
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
            AppendOutput("取下一批已取消");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            OfferReconnect(ex);
        }
        catch (Exception ex)
        {
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("失败：" + ex.GetType().Name + "：" + ex.Message);
            OfferReconnect(ex);
        }
        finally
        {
            EndExecution(deadline);
        }
    }

    /// <summary>筛选或本页排序生效时，把命中数与排序方向补在统计后面。</summary>
    private void UpdateResultSummary()
    {
        if (_resultBaseSummary.Length == 0)
        {
            return;
        }

        if (!_grid.HasLocalView)
        {
            _resultSummary.Text = _resultBaseSummary;
            return;
        }

        var text = "本页命中 " + _grid.VisibleRowCount + " / " + _grid.TotalRowCount + " 行";
        if (_querySortIndex >= 0 && _querySortIndex < _grid.ColumnNames.Count)
        {
            text += " · 排序 " + _grid.ColumnNames[_querySortIndex] + (_querySortDesc ? " ↓" : " ↑");
        }

        _resultSummary.Text = text;
    }

    private async Task ExplainAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var statements = StatementSplitter.Split(document);

        TextRange? target = null;
        foreach (var statement in statements)
        {
            if (caret >= statement.Start && caret <= statement.Start + statement.Length)
            {
                target = statement;
                break;
            }
        }

        if (target is null && statements.Count > 0)
        {
            target = statements[^1];
        }

        if (target is not { } range)
        {
            SetStatus("光标处没有可分析的语句", error: true);
            return;
        }

        var sql = range.Slice(document);
        try
        {
            var plan = await _session.ExplainAsync(sql, CancellationToken.None);
            ShowPlan(sql, plan);
            KeepPlan(sql, plan);
            SetStatus("执行计划 · " + plan.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("执行计划失败：" + ex.Message);
        }
    }

    private async Task ExplainAnalyzeAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var sql = StatementAtCaret(document, _editor.TextArea.Caret.Offset);
        if (string.IsNullOrWhiteSpace(sql))
        {
            SetStatus("光标处没有可分析的语句", error: true);
            return;
        }

        var analyzeSql = _session.Dialect.ExplainAnalyzeJson(sql.Trim().TrimEnd(';'));
        if (analyzeSql is null)
        {
            SetStatus("该数据源不提供 Analyze 计划（JSON）", error: true);
            AppendOutput("该数据源不提供 Analyze 计划（JSON）：" + Preview(sql));
            return;
        }

        try
        {
            var plan = await _session.ExecuteAsync(
                analyzeSql,
                CancellationToken.None);
            ShowPlan(sql, plan);
            KeepPlan(sql, plan);
            SetStatus("执行计划（Analyze + Buffers）· " + plan.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("执行计划失败：" + ex.Message);
        }
    }

    /// <summary>自检：打开结果网格右键菜单，供截图核对入口。</summary>
    internal void DebugOpenResultMenu() => _grid.DebugOpenContextMenu();

    /// <summary>自检：结果网格列宽、排序方向、隐藏列的综合快照。</summary>
    internal string DebugResultGridActions()
    {
        _grid.DebugSelectFirstCell();
        var before = _grid.DebugColumnWidths();
        var copy = _grid.DebugCopySamples();
        _grid.DebugAutoFitColumns();
        var auto = _grid.DebugColumnWidths();
        _grid.DebugResetColumnWidths();
        var reset = _grid.DebugColumnWidths();
        _grid.DebugSortCurrentColumn(descending: true);
        var first = _grid.DebugFirstRow();
        var hit = _grid.DebugHitTestColumns();
        _grid.DebugSelectFirstCell();
        _grid.DebugHideCurrentColumn();
        var visible = _grid.DebugVisibleColumns();
        return "BEFORE=" + before + " AUTO=" + auto + " RESET=" + reset + " DESC_FIRST=" + first + " VISIBLE=" + visible + " HIT=" + hit + " COPY=" + copy;
    }

    /// <summary>把当前结果固定为比较基准。</summary>
    private void CaptureBaseline()
    {
        var result = _grid.Result;
        if (result is null || result.Columns.Count == 0)
        {
            SetStatus(Ui.T("Grid No Result To Pin"), error: true);
            return;
        }

        _baselineResult = result;
        _baselineLabel = Ui.T("Grid Baseline Label", result.Rows.Count, DateTime.Now.ToString("HH:mm:ss"));
        SetStatus(Ui.T("Grid Baseline Captured", _baselineLabel));
    }

    /// <summary>当前结果与基准比行级差异；只读窗口，没有执行入口。</summary>
    private void CompareWithBaseline()
    {
        var current = _grid.Result;
        if (_baselineResult is null)
        {
            SetStatus(Ui.T("Grid Capture Baseline First"), error: true);
            return;
        }

        if (current is null)
        {
            SetStatus(Ui.T("Grid Current No Result"), error: true);
            return;
        }

        var keys = current.Columns.Where(static column => column.IsPrimaryKey).Select(static column => column.Name).ToArray();
        var diff = DataSurf.Core.Results.ResultSetDiff.Compare(_baselineResult, current, keys);
        new ResultCompareWindow(diff, _baselineLabel, Ui.T("Grid Compare Current Label", current.Rows.Count)).Show(this);
        SetStatus(Ui.T("Grid Compare Done", diff.Rows.Count));
    }

    /// <summary>自检：折叠结果区。</summary>
    internal void DebugToggleResultCollapsed() => ToggleResultCollapsed();

    /// <summary>自检：打开聚合条并把当前单元格定到第一列。</summary>
    internal void DebugToggleAggregation()
    {
        if (!_aggregateEnabled)
        {
            ToggleAggregation();
        }

        _grid.SelectAllInColumn(0);
    }

    /// <summary>结果的行数：有结果集取行数，否则取影响行数。</summary>
    private static int ResultRowCount(QueryResult result) =>
        result.Rows.Count > 0 ? result.Rows.Count : result.AffectedRows;

}
