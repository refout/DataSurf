namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 工具窗激活动作：把既有侧栏面板与浮层按工具窗口径包成独立入口，
/// 动作本体复用既有面板、编辑器与书签集合，不另造空壳。
/// </summary>
internal sealed partial class ShellWindow
{
    private void ActivateObjectDetail()
    {
        _showObjectDetail.IsChecked = true;
        ToggleObjectPanel();
    }

    private void ActivateOutlinePanel()
    {
        _showOutline.IsChecked = true;
        ToggleOutlinePanel();
    }

    private void ActivateHistoryPanel()
    {
        _showHistory.IsChecked = true;
        ToggleHistoryPanel();
    }

    private void ActivateAuditPanel() => _auditPanel.ShowPanel();

    private void ActivateBookmarksList() => ShowBookmarksListView();

    private void ActivateFindBar() => ShowFind(replace: false);

    private void ActivateNavigationHistory() => ShowNavigationHistory();

    private void ActivateSwitcher() => OpenSwitcher();

    private void ActivateSearchPalette() => OpenSearch();

    internal void ActivateObjectDetailForTest() => ActivateObjectDetail();

    internal void ActivateOutlinePanelForTest() => ActivateOutlinePanel();

    internal void ActivateHistoryPanelForTest() => ActivateHistoryPanel();

    internal void ActivateAuditPanelForTest() => ActivateAuditPanel();

    internal void ActivateBookmarksListForTest() => ActivateBookmarksList();

    internal void ActivateFindBarForTest() => ActivateFindBar();

    internal void ActivateNavigationHistoryForTest() => ActivateNavigationHistory();

    internal void ActivateSwitcherForTest() => ActivateSwitcher();

    internal void ActivateSearchPaletteForTest() => ActivateSearchPalette();

    internal bool ObjectDetailPanelOpenForTest => _showObjectDetail.IsChecked == true;

    internal bool OutlinePanelOpenForTest => _showOutline.IsChecked == true;

    internal bool HistoryPanelOpenForTest => _showHistory.IsChecked == true;

    internal bool AuditPanelOpenForTest => _auditPanel.IsOpen;

    internal bool FindBarOpenForTest => _findBar?.IsVisible == true;

    internal bool SearchPaletteOpenForTest => _search.IsOpen;

    internal bool SwitcherOpenForTest => _switcher.IsOpen;
}
