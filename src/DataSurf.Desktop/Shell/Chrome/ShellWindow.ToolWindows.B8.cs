using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B8 工具窗激活动作：项目视图 / 结构树 / 数据源 / 运行结果 / 问题列表 / 层次视图。
/// 六条都复用既有面板或窗口本体，不另造空壳；关闭后再次激活按同一入口重新打开。
/// </summary>
internal sealed partial class ShellWindow
{
    private LinkedDataSourcePanel? _servicesPanel;

    private ProblemsListView? _problemsView;

    private HierarchyWindow? _hierarchyWindow;

    /// <summary>激活项目视图（Workspace/ProjectViewPanel），复用既有面板装配。</summary>
    private void ActivateProjectToolWindow() => ActivateProjectView();

    /// <summary>激活结构树（Schema/SchemaTree）：聚焦树并跟随当前编辑器定位对象。</summary>
    private void ActivateStructureToolWindow()
    {
        _tree.FocusTree();
        var table = ActiveTableDocument();
        if (table is not null)
        {
            _ = _tree.RevealAsync(table.Schema, table.Table);
        }
    }

    /// <summary>激活数据源 / Services 面板（Connections/LinkedDataSourcePanel）。</summary>
    private void ActivateServicesToolWindow()
    {
        if (_servicesPanel is { IsLoaded: true } panel && panel.IsVisible)
        {
            panel.Activate();
            return;
        }

        _servicesPanel = new LinkedDataSourcePanel(SavedConnections(), OpenLinkedSessionAsync, LinkedMappingStore.Default);
        _servicesPanel.NavigateRequested += name =>
        {
            var saved = SavedConnections()
                .FirstOrDefault(connection => string.Equals(connection.Name, name, StringComparison.OrdinalIgnoreCase));
            if (saved is not null)
            {
                _ = ActivateDataSourceAsync(saved);
            }
        };
        _servicesPanel.Closed += (_, _) => _servicesPanel = null;
        _servicesPanel.Show(this);
    }

    /// <summary>激活运行 / 结果区：展开结果面板并把焦点交给当前结果网格。</summary>
    private void ActivateRunToolWindow()
    {
        if (_resultCollapsed)
        {
            ToggleResultCollapsed();
        }

        if (_resultPanel is not null)
        {
            _resultPanel.IsVisible = true;
        }

        ActiveGrid.FocusGrid();
    }

    /// <summary>激活问题列表：汇总编辑器覆盖层上的诊断，双击 / 回车跳回编辑器。</summary>
    private void ActivateProblemsViewToolWindow()
    {
        if (_problemsView is null)
        {
            _problemsView = new ProblemsListView(JumpToDiagnostic);
            _problemsView.Closed += (_, _) => _problemsView = null;
        }

        _problemsView.Reload(_overlay.CurrentDiagnostics, DiagnosticLocation);
        _problemsView.Show(this);
        _problemsView.Activate();
    }

    /// <summary>激活层次视图（Schema/HierarchyWindow）：已有实例则聚焦，否则按当前选中对象开窗；树未展开时回落到目录查询取首个表。</summary>
    private void ActivateHierarchyToolWindow()
    {
        if (_hierarchyWindow is { IsLoaded: true } existing && existing.IsVisible)
        {
            existing.Activate();
            return;
        }

        var reference = _tree.SelectedObject ?? _tree.LoadedObjects().FirstOrDefault();
        if (reference is not null)
        {
            OpenHierarchyWindow(reference);
            return;
        }

        if (_session is null)
        {
            SetStatus("没有可打开层次视图的对象");
            return;
        }

        _ = ResolveAndOpenHierarchyAsync();
    }

    private async Task ResolveAndOpenHierarchyAsync()
    {
        if (_session is null)
        {
            return;
        }

        ObjectRef? reference = null;
        try
        {
            var containers = await _session.GetContainersAsync(CancellationToken.None);
            foreach (var container in containers)
            {
                IReadOnlyList<DbObject> objects;
                try
                {
                    objects = await _session.GetObjectsAsync(container.Name, CancellationToken.None);
                }
                catch (ProviderException)
                {
                    continue;
                }

                var first = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
                            ?? objects.FirstOrDefault();
                if (first is not null)
                {
                    reference = new ObjectRef(container.Name, first.Name, first.Kind);
                    break;
                }
            }
        }
        catch (ProviderException ex)
        {
            SetStatus("层次视图目录查询失败：" + ex.Message);
            return;
        }

        if (reference is null)
        {
            SetStatus("没有可打开层次视图的对象");
            return;
        }

        OpenHierarchyWindow(reference);
    }

    private void OpenHierarchyWindow(ObjectRef reference)
    {
        if (_session is null)
        {
            return;
        }

        _hierarchyWindow = new HierarchyWindow(OpenTable, _session, reference, HierarchyKind.Call, HierarchyDirection.Both);
        _hierarchyWindow.Closed += (_, _) => _hierarchyWindow = null;
        _hierarchyWindow.Show(this);
    }

    private TableDocument? ActiveTableDocument() =>
        _docOrder.FirstOrDefault(static doc => doc is TableDocument { IsVisible: true }) as TableDocument;

    private string? DiagnosticLocation(SqlDiagnostic diagnostic)
    {
        if (_editor.Document is null)
        {
            return null;
        }

        var line = _editor.Document.GetLineByOffset(Math.Clamp(diagnostic.Start, 0, _editor.Document.TextLength)).LineNumber + 1;
        return "行 " + line;
    }

    private void JumpToDiagnostic(SqlDiagnostic diagnostic)
    {
        var length = _editor.Document?.TextLength ?? 0;
        _editor.TextArea.Caret.Offset = Math.Clamp(diagnostic.Start, 0, length);
        _editor.Focus();
    }

    // ------------------------------------------------------------------ 自检回读

    internal void ActivateProjectToolWindowForTest() => ActivateProjectToolWindow();

    internal void ActivateStructureToolWindowForTest() => ActivateStructureToolWindow();

    internal void ActivateServicesToolWindowForTest() => ActivateServicesToolWindow();

    internal void ActivateRunToolWindowForTest() => ActivateRunToolWindow();

    internal void ActivateProblemsViewToolWindowForTest() => ActivateProblemsViewToolWindow();

    internal void ActivateHierarchyToolWindowForTest() => ActivateHierarchyToolWindow();

    internal bool ProjectViewOpenForTest => _projectView?.IsOpen == true;

    internal bool ProjectViewFilterFocusedForTest => _projectView?.FilterFocusedForTest == true;

    internal bool StructureTreeVisibleForTest => _tree.View.IsVisible;

    internal bool StructureTreeFocusedForTest => _tree.FocusTreeAndReportForTest();

    internal bool ServicesPanelOpenForTest => _servicesPanel is { IsVisible: true };

    internal bool ResultPanelOpenForTest => _resultPanel?.IsVisible == true && !_resultCollapsed;

    internal bool ProblemsViewOpenForTest => _problemsView is { IsVisible: true };

    internal int ProblemsCountForTest => _problemsView?.CountForTest ?? 0;

    internal bool HierarchyWindowOpenForTest => _hierarchyWindow is { IsVisible: true };

    /// <summary>自检：往覆盖层塞一条合成诊断，验证问题列表的汇总与跳转链路。</summary>
    internal void SeedProblemsDiagnosticForTest()
    {
        _overlay.SetDiagnostics(new[]
        {
            new SqlDiagnostic(0, 6, "probe", "自检合成诊断：对象不存在", null, SqlDiagnosticSeverity.Error),
        });
    }

    internal void ProblemsJumpFirstForTest() => _problemsView?.JumpFirstForTest();

    /// <summary>自检：关闭数据源面板，验证再次激活能重新打开。</summary>
    internal void CloseServicesPanelForTest() => _servicesPanel?.Close();
}
