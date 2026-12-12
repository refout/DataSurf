using Avalonia.Controls.Documents;
using Avalonia.Threading;
using DataSurf.Core.Audit;
using DataSurf.Core.History;
using DataSurf.Core.Safety;
using DataSurf.Workspace;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 状态提示、输出面板、意图/审批通道与历史记录。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>右下角的轻提示：不抢焦点、不拦鼠标，5 秒后自动消失。</summary>
    private void ShowToast(string text)
    {
        _toastText.Text = text;
        _toast.IsVisible = true;
        _toastTimer?.Dispose();
        _toastTimer = DispatcherTimer.RunOnce(() => _toast.IsVisible = false, TimeSpan.FromSeconds(5));
    }

    /// <summary>开意图通道；界面在的时候同机上的 CLI/MCP 才能把结果送到眼前。</summary>
    internal void StartIntentServer()
    {
        _intentServer ??= new IntentChannel.Server(HandleIntentAsync);
        _intentServer.Start();
    }

    /// <summary>开审批通道：智能体的写操作要人在这里点批准。</summary>
    internal void StartApprovalServer()
    {
        _approvalServer ??= new ApprovalChannel.Server(HandleApprovalAsync);
        _approvalServer.Start();
    }

    /// <summary>把审批请求变成弹窗，结论连同来源一起写审计。</summary>
    internal async Task<ApprovalDecision> HandleApprovalAsync(ApprovalRequest request)
    {
        var approved = await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var window = new ApprovalWindow(request, ApprovalChannel.DefaultTimeout);
            window.Show(this);
            return await window.Result;
        });

        var decision = approved
            ? ApprovalDecision.Allow("用户已批准")
            : ApprovalDecision.Deny("用户拒绝或超时");

        try
        {
            AuditStore.Default.Append(new AuditEntry(
                Guid.NewGuid().ToString("N"),
                DateTimeOffset.Now,
                "approval",
                request.Connection,
                Environment.UserName,
                _sessionId,
                request.Statement,
                0,
                0,
                approved ? "approved" : "denied",
                true,
                request.Source + " · " + decision.Reason));
        }
        catch (AuditUnavailableException)
        {
            // 审批已经给出结论，审计写不进去只影响留痕，不再倒回去改判
        }

        return decision;
    }

    /// <summary>处理一条意图：草稿开新页、聚焦定位节点、提示走侧栏轻提示。绝不自动执行。</summary>
    internal Task<string> HandleIntentAsync(AgentIntent intent)
    {
        // 通道线程不能直接碰控件，统一切回界面线程再处理
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                completion.SetResult(await HandleIntentCoreAsync(intent));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });
        return completion.Task;
    }

    private async Task<string> HandleIntentCoreAsync(AgentIntent intent)
    {
        var source = string.IsNullOrWhiteSpace(intent.Source) ? "agent" : intent.Source;
        if (IsThrottled(source))
        {
            return "OK 已合并";
        }

        string title;
        string sql;
        try
        {
            using var payload = System.Text.Json.JsonDocument.Parse(
                string.IsNullOrWhiteSpace(intent.Payload) ? "{}" : intent.Payload);
            var root = payload.RootElement;

            title = root.TryGetProperty("title", out var titleValue) ? titleValue.GetString() ?? "智能体草稿" : "智能体草稿";
            sql = root.TryGetProperty("sql", out var sqlValue) ? sqlValue.GetString() ?? string.Empty : string.Empty;

            switch (intent.Kind)
            {
                case IntentKinds.Tip:
                    var tip = root.TryGetProperty("text", out var tipValue)
                        ? tipValue.GetString() ?? string.Empty
                        : sql;
                    ShowToast(source + "：" + tip);
                    AppendOutput("[" + source + "] " + tip);
                    SetStatus("收到来自 " + source + " 的提示");
                    return "OK tip";

                case IntentKinds.Focus:
                    var schema = root.TryGetProperty("schema", out var schemaValue) ? schemaValue.GetString() ?? "public" : "public";
                    var table = root.TryGetProperty("table", out var tableValue) ? tableValue.GetString() ?? string.Empty : string.Empty;
                    var found = await _tree.RevealAsync(schema, table);
                    return found ? "OK focus" : "ERR 结构树里没有 " + schema + "." + table;

                case IntentKinds.Draft:
                    if ((_editor.IsFocused || _editor.TextArea.IsFocused) && !string.IsNullOrWhiteSpace(_editor.Text))
                    {
                        _queuedDrafts.Add((title, sql, source));
                        ShowToast("收到 " + source + " 的草稿，正在输入，已排到第 " + _queuedDrafts.Count + " 位");
                        return "OK queued";
                    }

                    ApplyAgentDraft(title, sql, source);
                    return "OK draft";
            }

            return "ERR 未知意图类型：" + intent.Kind;
        }
        catch (System.Text.Json.JsonException ex)
        {
            return "ERR 载荷格式错误：" + ex.Message;
        }
    }

    /// <summary>同一来源 1 秒超过 3 条就合并成一条提示，避免刷屏。</summary>
    private bool IsThrottled(string source)
    {
        var now = DateTime.UtcNow;
        if (!_intentThrottle.TryGetValue(source, out var state) || (now - state.At).TotalSeconds >= 1)
        {
            _intentThrottle[source] = (now, 1);
            return false;
        }

        var count = state.Count + 1;
        _intentThrottle[source] = (state.At, count);
        if (count == 4)
        {
            ShowToast(source + " 1 秒内发了 " + count + " 条意图，后续合并处理");
        }

        return count >= 4;
    }

    /// <summary>落到界面：新标签、来源角标、整段作为一个撤销单元、光标在末尾、不执行。</summary>
    internal void ApplyAgentDraft(string title, string sql, string source)
    {
        var index = AddQueryTab();
        var doc = _queryDocs[^1];
        doc.Title = "[" + source + "] " + title;
        if (doc.HeaderText is { } label)
        {
            label.Text = doc.Title;
        }

        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.CaretOffset = _editor.Document.TextLength;
        _editor.Focus();
        ShowDocument(index);
        _editor.CaretOffset = _editor.Document.TextLength;
        SetStatus("已收到来自 " + source + " 的草稿，未执行");
    }

    /// <summary>编辑器失焦时把排队的草稿依次落成标签。</summary>
    private void FlushQueuedDrafts()
    {
        if (_queuedDrafts.Count == 0)
        {
            return;
        }

        var queued = _queuedDrafts.ToArray();
        _queuedDrafts.Clear();
        foreach (var (title, sql, source) in queued)
        {
            ApplyAgentDraft(title, sql, source);
        }

        SetStatus("已补上排队的 " + queued.Length + " 个草稿");
    }

    private void SetFindStatus(string text, bool error = false)
    {
        _findStatus.Text = text;
        _findStatus.Foreground = error ? Palette.Error : Palette.Success;
    }

    /// <summary>往输出页签追加一行。时间戳用本地时间，和状态栏口径一致。</summary>
    private void AppendOutput(string message)
    {
        var line = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
        var isFailure = message.StartsWith("失败：", StringComparison.Ordinal);
        var run = new Run(line)
        {
            Foreground = isFailure ? Palette.Error : Palette.Muted,
        };
        if (_outputLog.Inlines is { Count: > 0 })
        {
            _outputLog.Inlines.Add(new LineBreak());
        }

        _outputLog.Inlines?.Add(run);
        _outputScroll.ScrollToEnd();
    }

    private static string Preview(string sql)
    {
        var single = sql.Replace("\r", " ").Replace("\n", " ").Trim();
        while (single.Contains("  ", StringComparison.Ordinal))
        {
            single = single.Replace("  ", " ", StringComparison.Ordinal);
        }

        return single.Length <= 120 ? single : single[..120] + "…";
    }

    /// <summary>执行前预检：判得出危险就写一行警告，但不拦执行（生产环境由管线拦）。</summary>
    private void WarnRisk(string sql)
    {
        var (risk, reason) = SqlRisk.Classify(sql);
        if (risk == StatementRisk.None || string.IsNullOrEmpty(reason))
        {
            return;
        }

        AppendOutput("警告：" + reason);
        SetStatus("危险语句：" + reason, error: true);
    }

    internal string DebugHistory()
    {
        var original = _editor.Text ?? string.Empty;
        NavigateHistory(-1);
        var first = _editor.Text ?? string.Empty;
        NavigateHistory(-1);
        var second = _editor.Text ?? string.Empty;
        NavigateHistory(1);
        var back = _editor.Text ?? string.Empty;
        NavigateHistory(1);
        var draft = _editor.Text ?? string.Empty;
        var result = "HISTORY count=" + (_historyBrowser?.Count ?? 0)
                                    + " first=" + first.Length
                                    + " second=" + second.Length
                                    + " back=" + back.Length
                                    + " draft=" + draft.Length
                                    + " restored=" + (draft == original ? 1 : 0);
        _editor.Document.Replace(0, _editor.Document.TextLength, original);
        return result;
    }

    /// <summary>在当前控制台里上下翻查询历史；到最新条目后继续向下，回到未翻阅时的草稿。</summary>
    private void NavigateHistory(int direction)
    {
        var entries = _history.Snapshot()
            .Where(entry => string.IsNullOrEmpty(_connectionName)
                            || entry.Connection.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
            .Select(static entry => entry.Sql)
            .ToArray();
        if (entries.Length == 0)
        {
            entries = _history.Snapshot().Select(static entry => entry.Sql).ToArray();
        }

        if (entries.Length == 0)
        {
            SetStatus("当前连接没有查询历史", error: true);
            return;
        }

        if (_historyBrowser is null || (_historyBrowser.AtDraft && direction < 0))
        {
            _historyBrowser = new QueryHistoryBrowser(entries);
        }

        var moved = direction < 0
            ? _historyBrowser.Previous(_editor.Text ?? string.Empty)
            : _historyBrowser.Next();
        if (!moved)
        {
            SetStatus(direction < 0 ? "已经到最早一条历史语句" : "已经在最新草稿");
            return;
        }

        var sql = _historyBrowser.Current;
        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.TextArea.Caret.Offset = sql.Length;
        SetStatus(_historyBrowser.AtDraft
            ? "已回到翻历史前的草稿"
            : "历史 " + _historyBrowser.Position + " / " + _historyBrowser.Count);
    }

    /// <summary>把审计导出成 CSV，写完在状态栏给出落点。</summary>
    private async Task ExportAuditAsync(string path)
    {
        try
        {
            var text = AuditStore.ToCsv(AuditStore.Default.Read("write", 100_000));
            await File.WriteAllTextAsync(path, text, new System.Text.UTF8Encoding(true));
            SetStatus("审计已导出：" + path);
        }
        catch (Exception ex)
        {
            SetStatus("导出失败：" + ex.Message);
        }
    }

    /// <summary>连接收尾时落一条会话摘要，记录这次会话跑了多少语句。</summary>
    private void WriteSessionSummary()
    {
        if (string.IsNullOrEmpty(_sessionId))
        {
            return;
        }

        try
        {
            AuditStore.Default.Append(new AuditEntry(
                Guid.NewGuid().ToString("N"),
                DateTimeOffset.Now,
                "session",
                _connectionName,
                Environment.UserName,
                _sessionId,
                "statements=" + (_pipeline?.StatementCount ?? 0),
                0,
                _pipeline?.StatementCount ?? 0,
                "ok",
                false,
                "started=" + _sessionStarted.ToString("O")));
        }
        catch (AuditUnavailableException)
        {
            // 会话摘要写不进去不影响已经完成的执行
        }
        finally
        {
            _sessionId = string.Empty;
        }
    }



    private void ToggleHistoryPanel()
    {
        if (_showHistory.IsChecked == true)
        {
            _historyPanel.ShowPanel();
        }
        else
        {
            _historyPanel.HidePanel();
        }
    }

    /// <summary>双击历史条目：语句回编辑器，光标落在末尾，不执行。</summary>
    private void OpenHistoryEntry(HistoryEntry entry)
    {
        ShowQueryEditor();
        SetSql(entry.Sql);
        _editor.TextArea.Caret.Offset = _editor.Text?.Length ?? 0;
        _editor.Focus();
        SetStatus("已从历史放回：" + Preview(entry.Sql));
    }

    /// <summary>重跑历史条目：新开查询页签写入语句并执行，结果进新页签。</summary>
    private void RerunHistoryEntry(HistoryEntry entry)
    {
        AddQueryTab();
        SetSql(entry.Sql);
        _ = ExecuteAsync();
        SetStatus("已在新页签重跑：" + Preview(entry.Sql));
    }


    /// <summary>执行成功后记一条历史；写入失败只提示一次，不影响执行。</summary>
    private void RecordHistory(string sql, TimeSpan elapsed, int rows)
    {
        _history.Add(HistoryEntry.Success(ConnectionName, ProviderId, sql, elapsed, rows));
        AfterHistoryWrite();
    }

    /// <summary>执行失败后记一条带错误的记录。</summary>
    private void RecordHistoryFailure(string sql, string error)
    {
        _history.Add(HistoryEntry.Failure(ConnectionName, ProviderId, sql, TimeSpan.Zero, error));
        AfterHistoryWrite();
    }

    private void AfterHistoryWrite()
    {
        if (_historyPanel.IsOpen)
        {
            _historyPanel.Refresh();
        }

        if (_history.LastWriteError is { Length: > 0 } error)
        {
            SetStatus("历史写入失败：" + error, error: true);
        }
    }



    /// <summary>状态条是否粘住一条错误：未被下一次主动执行成功解除前，就绪/刷新提示不得覆盖。</summary>
    private bool _statusErrorSticky;

    private void SetStatus(string message, bool error = false)
    {
        if (error)
        {
            _statusErrorSticky = true;
            _status.Text = message;
            _status.Foreground = Palette.Error;
            _statusDot.Fill = Palette.Error;
            return;
        }

        // 粘滞错误期间，异步就绪/刷新/信息提示不得覆盖错误文案；解除只走 SetStatusSuccess。
        if (_statusErrorSticky)
        {
            return;
        }

        _status.Text = message;
        _status.Foreground = Palette.Muted;
        _statusDot.Fill = Palette.Success;
    }

    /// <summary>主动执行成功后写入就绪状态并解除粘滞错误；就绪/刷新提示不走此入口。</summary>
    private void SetStatusSuccess(string message)
    {
        _statusErrorSticky = false;
        _status.Text = message;
        _status.Foreground = Palette.Muted;
        _statusDot.Fill = Palette.Success;
    }

    internal string StatusText => _status.Text ?? string.Empty;

    /// <summary>自检用：回读状态栏当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string StatusTextForTest => StatusText;

}
