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
















}
