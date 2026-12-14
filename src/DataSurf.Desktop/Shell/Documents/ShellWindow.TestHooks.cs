using Avalonia.Controls;
using DataSurf.Desktop.Diagnostics;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow
{
    /// <summary>自检用：按路径打开、保存，避免依赖文件选择框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task OpenFileForTestAsync(string path) => await LoadFileAsync(path);

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task SaveFileForTestAsync(string path)
    {
        _filePath = path;
        await SaveFileAsync(saveAs: false);
        Console.WriteLine("FILE_SAVE " + path + " " + (File.Exists(path) ? "PASS" : "FAIL"));
    }

    /// <summary>自检：写三次不同内容再开历史窗口，验证列表、diff 与恢复按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task FileHistoryForTestAsync(string path)
    {
        _editor.Text = "-- v1\nselect 1;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 2;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 2;\nselect 3;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 3;\n";

        var window = new FileHistoryWindow(
            _fileHistory,
            path,
            () => _editor.Text ?? string.Empty,
            content =>
            {
                _editor.Text = content;
                return Task.CompletedTask;
            });
        _historyWindow = window;
        window.Show(this);
        await Task.Delay(400);
        window.SelectForTest(0);
        Console.WriteLine("FHIST_WINDOW=" + window.Title + " " + window.Bounds.Width + "x" + window.Bounds.Height);
        var shot = EnvSwitches.UiFileHistoryShot;
        if (shot is not null)
        {
            var width = (int)Math.Max(window.Bounds.Width, 320);
            var height = (int)Math.Max(window.Bounds.Height, 240);
            App.SnapshotSink?.Capture(window, new UiSnapshotOptions("fhist", shot, width, height, "FHIST"));
            Console.WriteLine("FHIST_SHOT=" + shot);
        }

        if (EnvSwitches.UiFileHistoryRestore)
        {
            var versions = _fileHistory.List(path);
            var oldest = _fileHistory.Read(path, versions[^1].Id) ?? string.Empty;
            window.Close();
            await RestoreFileVersionAsync(oldest);
            var restored = File.ReadAllText(path);
            Console.WriteLine("FHIST_RESTORE=" + (restored == oldest ? "PASS" : "FAIL")
                              + " VERSIONS=" + _fileHistory.List(path).Count);
        }
    }

    /// <summary>自检用：新建查询页并写入一段文本，返回页签序号。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int AddQueryTabForTest(string text)
    {
        var index = AddQueryTab();
        if (!string.IsNullOrEmpty(text))
        {
            SetSql(text);
        }

        return index;
    }

    /// <summary>无人值守复核用：等价于在左树里双击一张表。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task<TableDocument?> OpenTableDocumentForTestAsync(string schema, string table) =>
        OpenTableDocumentAsync(schema, table);

    /// <summary>自检回读：当前打开的页签总数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int DocumentCountForTest => _docOrder.Count;

    /// <summary>自检回读：编辑器上方工具条整行。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal DockPanel? EditorToolbarBarForTest => _editorToolbarBar;

    /// <summary>自检回读：编辑器工具条左侧动作组。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal StackPanel? EditorToolbarLeftForTest => _editorToolbarLeft;

    /// <summary>自检回读：编辑器工具条右侧数据源/事务组。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal StackPanel? EditorToolbarRightForTest => _editorToolbarRight;

    /// <summary>自检回读：数据源胶囊（库名下拉）按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button? DatabaseChipForTest => _databaseChip;

    /// <summary>自检回读：执行键（工具条左侧首个图标按钮）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button? RunButtonForTest => _runButton;

    /// <summary>自检回读：当前是否有语句在执行（忙碌态）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsBusyForTest => _busy;

    /// <summary>自检回读：编辑器页签条（工具条上方那条）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal DockTabStrip DocumentTabsForTest => _docTabs;

    /// <summary>自检回读：当前查询页签标题。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ActiveQueryTitleForTest => _activeQuery?.Title ?? string.Empty;

    /// <summary>自检回读：空态标题当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string EmptyStateTitleForTest => _emptyTitle?.Text ?? string.Empty;

    /// <summary>自检回读：空态提示当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string EmptyStateHintForTest => _emptyHint?.Text ?? string.Empty;

    /// <summary>自检回读：空态新建按钮当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string EmptyStateNewForTest => _emptyNew?.Content as string ?? string.Empty;

    /// <summary>自检回读：历史面板标题当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string HistoryPanelTitleForTest => _historyPanel.TitleForTest;

    /// <summary>自检回读：审计面板标题当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string AuditPanelTitleForTest => _auditPanel.TitleForTest;

    /// <summary>自检回读：大纲面板标题当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string OutlineTitleForTest => _outline.TitleForTest;

    /// <summary>自检回读：当前编辑器文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ActiveQueryTextForTest => _editor.Text ?? string.Empty;

    /// <summary>自检回读：当前会话是否处于已连接状态。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool SessionConnectedForTest => _session is not null;

    /// <summary>自检用：关掉全部页签，验证空态。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void CloseAllDocumentsForTest()
    {
        while (_docOrder.Count > 0)
        {
            CloseDocument(_docOrder.Count - 1);
        }

        Console.WriteLine("DOCS=0 EMPTY=" + (_emptyDoc?.IsVisible == true));
    }

}
