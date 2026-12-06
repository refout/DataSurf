namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 对象 / 项目视图面板的外壳装配：面板本体自成文件，这里只挂回调与工具窗入口。
/// 表 / 视图复用 <see cref="OpenTable"/> 数据页路径；例程定义复用结构树的 DDL 预览本体。
/// </summary>
internal sealed partial class ShellWindow
{
    private ProjectViewPanel? _projectView;

    private ProjectViewPanel BuildProjectView()
    {
        var panel = new ProjectViewPanel(
            OpenTable,
            OpenProjectDefinition,
            message => SetStatus(message),
            OpenDdlInTab);
        panel.EnsureLoaded += RefreshProjectView;
        _projectView = panel;
        return panel;
    }

    /// <summary>把当前会话快照喂给项目视图面板；连接切换 / 刷新后复用同一入口。</summary>
    private void RefreshProjectView() =>
        _projectView?.LoadAsync(_session, _connectionName, SavedConnections());

    /// <summary>例程 / 其他对象：走结构树同一套 DDL 预览（SchemaDefinition + DdlPreviewWindow）。</summary>
    private async void OpenProjectDefinition(ObjectRef reference)
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        await _tree.ShowDdlPreviewAsync(reference, _session);
    }

    private void ActivateProjectView() => _projectView?.ShowPanel();

    internal ProjectViewPanel? ProjectViewPanelForTest => _projectView;

    internal void ActivateProjectViewForTest() => ActivateProjectView();

    internal int TableDocumentCountForTest => _tableDocs.Count;

    internal void RefreshProjectViewForTest() => RefreshProjectView();
}
