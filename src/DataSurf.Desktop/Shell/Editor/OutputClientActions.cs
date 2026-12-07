namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B-OUTPUT 输出客户端链路：选择目标、新编辑器打开、重命名页签、转发工作区控制台。
/// 投递承载全部复用现有控制台页 / 输出日志，不另起假会话或外部工具。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>Database.Output.ChooseClient：选择输出客户端。</summary>
    internal const string OutputChooseClientId = "Database.Output.ChooseClient";

    /// <summary>Database.Output.OpenClientInEditor：在编辑器页打开输出客户端内容。</summary>
    internal const string OutputOpenClientInEditorId = "Database.Output.OpenClientInEditor";

    /// <summary>Database.Output.RenameTab：重命名输出页签。</summary>
    internal const string OutputRenameTabId = "Database.Output.RenameTab";

    /// <summary>Database.SendQueryToWorkspaceConsole：发送查询到工作区控制台。</summary>
    internal const string SendQueryToWorkspaceConsoleId = "Database.SendQueryToWorkspaceConsole";

    private string? _outputClientChoice;
    private int _outputEditorOpenCount;
    private int _outputTabRenameCount;
    private int _workspaceForwardCount;

    /// <summary>Database.Output.ChooseClient：弹出选择器，把当前内容投递到所选承载。</summary>
    private async Task ChooseOutputClientAsync()
    {
        var payload = CurrentOutputPayload();
        if (string.IsNullOrWhiteSpace(payload))
        {
            SetStatus("没有可发送的内容", error: true);
            return;
        }

        var key = await OutputClientPanel.ShowAsync(this);
        if (key is null)
        {
            return;
        }

        _outputClientChoice = key;
        RouteToOutputClient(key, payload);
    }

    private void RouteToOutputClient(string key, string payload)
    {
        switch (key)
        {
            case OutputClient.Editor:
                OpenOutputInEditor(payload);
                break;
            case OutputClient.Panel:
                AppendOutput(payload);
                break;
            default:
                SendQueryToWorkspaceConsole(payload);
                break;
        }
    }

    /// <summary>Database.Output.OpenClientInEditor：输出内容进独立新查询页签。</summary>
    private void OpenOutputInEditor(string payload)
    {
        AddQueryTab();
        SetSql(payload);
        _outputEditorOpenCount++;
        SetStatus("输出内容已在新编辑器页打开");
    }

    /// <summary>Database.Output.RenameTab：复用现有查询页签重命名链路。</summary>
    private Task RenameOutputTabAsync() => RenameActiveTabAsync();

    /// <summary>Database.SendQueryToWorkspaceConsole：把查询送到工作区控制台页。</summary>
    private void SendQueryToWorkspaceConsole(string? payload = null)
    {
        var text = payload ?? _editor.Text ?? string.Empty;
        OpenConsole();
        SetSql(text);
        _workspaceForwardCount++;
        SetStatus("已发送到工作区控制台");
    }

    private string CurrentOutputPayload()
    {
        if (_editor.SelectionLength > 0)
        {
            return _editor.SelectedText ?? string.Empty;
        }

        var editorText = _editor.Text ?? string.Empty;
        return !string.IsNullOrWhiteSpace(editorText) ? editorText : ActiveGrid.CurrentRowText();
    }

    /// <summary>自检回读：所选客户端、各链路计数。</summary>
    internal string DebugOutputChannel() =>
        "output=1 choice=" + (_outputClientChoice ?? "NONE")
        + " editor=" + _outputEditorOpenCount
        + " rename=" + _outputTabRenameCount
        + " workspace=" + _workspaceForwardCount;

    /// <summary>自检：绕开模态弹窗，直接按所选客户端投递；可选顺带重命名新页签。</summary>
    internal async Task OutputChannelForTestAsync(string clientKey, string payload, string? renameTo)
    {
        _outputClientChoice = clientKey;
        RouteToOutputClient(clientKey, payload);
        if (renameTo is not null && _activeQuery is not null)
        {
            _activeQuery.Title = renameTo;
            if (_activeQuery.HeaderText is { } label)
            {
                label.Text = renameTo;
            }

            _outputTabRenameCount++;
        }

        await Task.CompletedTask;
    }
}
