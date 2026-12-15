using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.VisualTree;
using DataSurf.Core.Settings;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow : Window
{
    /// <summary>自检复用外壳既有设置实例，保持用法面板偏好落同一文件。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal UiSettings SettingsForTest => _settings;

    // 仅供测试/自检使用：产品代码不得调用。
    internal ResultGridView CurrentGridForTest => ActiveGrid;

    /// <summary>自检用：构造设置窗但不走模态阻塞，便于截图后关闭。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal SettingsWindow OpenSettingsWindowForTest() =>
        new SettingsWindow(
            _settings,
            ApplySettings,
            SavedConnections(),
            saved => _ = EditConnectionAsync(saved),
            () => _ = ShowNewDataSourceWizardAsync());

    /// <summary>自检用：展开全局菜单。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenMenuForTest()
    {
        _menuButton?.Flyout?.ShowAt(_menuButton);
        var headers = (_menuButton?.Flyout as MenuFlyout)?.Items
            .OfType<MenuItem>()
            .Select(static item => item.Header?.ToString() ?? "-");
        Console.WriteLine("MENU open=" + (_menuButton?.Flyout?.IsOpen)
            + " items=" + (_menuButton?.Flyout as MenuFlyout)?.Items.Count
            + " headers=" + string.Join("|", headers ?? Array.Empty<string>()));
    }

    /// <summary>自检 / 截图用：展开主菜单弹出层。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowMainMenuForTest()
    {
        if (_menuButton?.Flyout is { } flyout)
        {
            flyout.ShowAt(_menuButton);
        }
    }

    /// <summary>自检回读：收集主菜单全部条目文案（含子菜单层级）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> MenuHeadersForTest()
    {
        var headers = new List<string>();
        CollectMenuHeaders(_menuButton?.Flyout as MenuFlyout, headers);
        return headers;
    }

    /// <summary>自检回读：主菜单浮层本体，供无头测试遍历条目骨架与实测布局。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal MenuFlyout? MainMenuFlyoutForTest => _menuButton?.Flyout as MenuFlyout;

    /// <summary>自检：打开审计侧栏。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowAuditForTest()
    {
        _showAudit.IsChecked = true;
        _auditPanel.ShowPanel();
    }

    /// <summary>自检：审计侧栏当前条数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int AuditRowCountForTest() => _auditPanel.RowCount;

    /// <summary>自检用：打开历史面板。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowHistoryForTest()
    {
        _showHistory.IsChecked = true;
        ToggleHistoryPanel();
        Console.WriteLine("HISTORY count=" + _history.Count);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string StatusForTest => _status.Text ?? string.Empty;

    /// <summary>自检回读：窗口级主工具条外壳，供无头几何回读（标题 / 页签条高度测点）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Border? MainToolbarBorderForTest => _toolbarBorder;

    /// <summary>自检回读：底部状态栏外壳，供无头几何回读（状态栏高度测点）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Border? StatusBarBorderForTest => _statusBarBorder;

    /// <summary>自检回读：状态栏文案块，供无头回读字号等真实属性。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBlock? StatusTextBlockForTest => _status;

    /// <summary>自检用：当前状态栏是否处于错误态。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool StatusIsErrorForTest => ReferenceEquals(_statusDot.Fill, Palette.Error);

    /// <summary>自检用：错误态是否处于粘滞（就绪/刷新提示不得覆盖）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool StatusErrorStickyForTest => _statusErrorSticky;

    /// <summary>自检回读：输出日志最后一条段落的前景画刷（失败行应为 Palette.Error）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IBrush? LastOutputBrushForTest =>
        _outputLog.Inlines?.OfType<Run>().LastOrDefault()?.Foreground;

    /// <summary>自检回读：输出日志最后一条段落文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string LastOutputTextForTest =>
        _outputLog.Inlines?.OfType<Run>().LastOrDefault()?.Text ?? string.Empty;

    /// <summary>自检用：写入一条错误状态（粘滞）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetStatusErrorForTest(string message) => SetStatus(message, error: true);

    /// <summary>自检用：写入一条就绪/刷新信息提示（粘滞错误期间应被拦截）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetStatusReadyForTest(string message) => SetStatus(message, error: false);

    /// <summary>自检用：写入成功就绪状态并解除粘滞错误。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetStatusSuccessForTest(string message) => SetStatusSuccess(message);

    /// <summary>自检用：往输出日志追加一条段落。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void AppendOutputForTest(string message) => AppendOutput(message);

    /// <summary>自检用：按 ToolTip 文案定位资源管理器工具条按钮，回读图标构成。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button? ExplorerToolbarButtonForTest(string tooltip) =>
        this.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(button => string.Equals(ToolTip.GetTip(button) as string, tooltip, StringComparison.Ordinal));

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ReconnectVisibleForTest => _reconnect.IsVisible;

    /// <summary>自检用：编辑器与结果区之间的分割条，回读热区宽度与常态 / 悬停画刷。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal GridSplitter? ResultSplitterForTest => _resultSplitter;

    /// <summary>自检 / 截图用：直接往状态栏通道写一条反馈文案（不弹模态）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetStatusForTest(string message, bool error = false) => SetStatus(message, error);

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SwitcherCountForTest => _switcher.CountForTest;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string SwitcherSelectedTitleForTest => _switcher.SelectedTitleForTest;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenSwitcherForTest() => OpenSwitcher();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SwitcherMoveForTest(int delta) => SwitcherMove(delta);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateProjectToolWindowForTest() => ActivateProjectToolWindow();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateStructureToolWindowForTest() => ActivateStructureToolWindow();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateServicesToolWindowForTest() => ActivateServicesToolWindow();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateRunToolWindowForTest() => ActivateRunToolWindow();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateProblemsViewToolWindowForTest() => ActivateProblemsViewToolWindow();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateHierarchyToolWindowForTest() => ActivateHierarchyToolWindow();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ProjectViewOpenForTest => _projectView?.IsOpen == true;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ProjectViewFilterFocusedForTest => _projectView?.FilterFocusedForTest == true;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool StructureTreeVisibleForTest => _tree.View.IsVisible;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool StructureTreeFocusedForTest => _tree.FocusTreeAndReportForTest();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ServicesPanelOpenForTest => _servicesPanel is { IsVisible: true };

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ResultPanelOpenForTest => _resultPanel?.IsVisible == true && !_resultCollapsed;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ProblemsViewOpenForTest => _problemsView is { IsVisible: true };

    // 仅供测试/自检使用：产品代码不得调用。
    internal int ProblemsCountForTest => _problemsView?.CountForTest ?? 0;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool HierarchyWindowOpenForTest => _hierarchyWindow is { IsVisible: true };

    /// <summary>自检：往覆盖层塞一条合成诊断，验证问题列表的汇总与跳转链路。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SeedProblemsDiagnosticForTest()
    {
        _overlay.SetDiagnostics(new[]
        {
            new SqlDiagnostic(0, 6, "probe", "自检合成诊断：对象不存在", null, SqlDiagnosticSeverity.Error),
        });
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ProblemsJumpFirstForTest() => _problemsView?.JumpFirstForTest();

    /// <summary>自检：关闭数据源面板，验证再次激活能重新打开。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void CloseServicesPanelForTest() => _servicesPanel?.Close();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateObjectDetailForTest() => ActivateObjectDetail();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateOutlinePanelForTest() => ActivateOutlinePanel();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateHistoryPanelForTest() => ActivateHistoryPanel();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateAuditPanelForTest() => ActivateAuditPanel();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateBookmarksListForTest() => ActivateBookmarksList();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateFindBarForTest() => ActivateFindBar();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateNavigationHistoryForTest() => ActivateNavigationHistory();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateSwitcherForTest() => ActivateSwitcher();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateSearchPaletteForTest() => ActivateSearchPalette();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ObjectDetailPanelOpenForTest => _showObjectDetail.IsChecked == true;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool OutlinePanelOpenForTest => _showOutline.IsChecked == true;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool HistoryPanelOpenForTest => _showHistory.IsChecked == true;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool AuditPanelOpenForTest => _auditPanel.IsOpen;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool FindBarOpenForTest => _findBar?.IsVisible == true;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool SearchPaletteOpenForTest => _search.IsOpen;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool SwitcherOpenForTest => _switcher.IsOpen;

    /// <summary>自检播种：往对象详情面板填对象身份，不经会话拉取。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SeedObjectDetailForTest(string container, string name, string kind, int columns)
        => _objectPanel.SeedDetailForTest(container, name, kind, columns);

    /// <summary>自检回读：对象详情副标题当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ObjectPanelSubtitleForTest => _objectPanel.SubtitleForTest;

    /// <summary>自检回读：对象详情列页签标题。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ObjectPanelColumnTabForTest => _objectPanel.ColumnTabForTest;

    /// <summary>自检回读：对象详情 DDL“新标签页”按钮文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ObjectPanelNewTabButtonForTest => _objectPanel.NewTabButtonForTest;

    /// <summary>自检播种：往快速文档浮层填对象身份，不经会话拉取。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SeedQuickDocForTest(string container, string name, string kind, string? columnName)
        => _quickDoc.SeedDetailForTest(container, name, kind, columnName);

    /// <summary>自检回读：快速文档副标题当前文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string QuickDocSubtitleForTest => _quickDoc.SubtitleForTest;

    /// <summary>自检回读：快速文档“完整定义”按钮文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string QuickDocDefinitionButtonForTest => _quickDoc.DefinitionButtonForTest;

    /// <summary>自检回读：快速文档“复制限定名”按钮文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string QuickDocCopyQualifiedButtonForTest => _quickDoc.CopyQualifiedButtonForTest;

}
