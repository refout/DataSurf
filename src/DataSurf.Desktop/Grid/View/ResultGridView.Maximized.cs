using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

/// <summary>最大化查看器关闭后需要保留的界面状态：滚动偏移与是否曾打开。</summary>
internal static class MaximizedViewState
{
    /// <summary>关闭时正文滚动偏移；重新打开时按它还原。</summary>
    public static double ScrollOffset { get; set; }

    /// <summary>当前是否有打开的最大化查看器。</summary>
    public static bool IsOpen { get; set; }
}

internal sealed partial class ResultGridView
{
    /// <summary>记录视图布局方向：true = 条目面板在底部（横向），false = 在右侧（纵向）。</summary>
    public bool HorizontalLayout { get; private set; }

    /// <summary>是否隐藏已标记删除的行；纯视图开关，不改动数据库。</summary>
    public bool HideDeletedRows { get; private set; }

    /// <summary>最大化查看器布局方向变化；打开的查看器据此重新停靠条目面板。</summary>
    public event Action<bool>? MaximizedLayoutChanged;

    /// <summary>Console.TableResult.EditMaximized.ArrayGrid.ToggleHideDeleted：切换“隐藏已标记删除的行”。</summary>
    public bool ToggleHideDeletedRows()
    {
        HideDeletedRows = !HideDeletedRows;
        StatusRequested?.Invoke(HideDeletedRows ? Ui.T("Grid Hide Deleted Rows") : Ui.T("Grid Show Deleted Rows"));
        return HideDeletedRows;
    }

    /// <summary>Console.TableResult.EditMaximized.MoveToBottom：条目面板定位到底部（横向布局）。</summary>
    public void MoveLayoutBottom()
    {
        HorizontalLayout = true;
        MaximizedLayoutChanged?.Invoke(true);
        StatusRequested?.Invoke(Ui.T("Grid Record Panel At Bottom"));
    }

    /// <summary>Console.TableResult.EditMaximized.MoveToRight：条目面板定位到右侧（纵向布局）。</summary>
    public void MoveLayoutRight()
    {
        HorizontalLayout = false;
        MaximizedLayoutChanged?.Invoke(false);
        StatusRequested?.Invoke(Ui.T("Grid Record Panel At Right"));
    }

    /// <summary>Console.TableResult.EditMaximized.Record.ToggleLayout：纵向/横向布局切换。</summary>
    public bool ToggleRecordLayout()
    {
        HorizontalLayout = !HorizontalLayout;
        MaximizedLayoutChanged?.Invoke(HorizontalLayout);
        StatusRequested?.Invoke(HorizontalLayout ? Ui.T("Grid Record Layout Horizontal") : Ui.T("Grid Record Layout Vertical"));
        return HorizontalLayout;
    }

    /// <summary>自检：回读最大化布局状态。</summary>
    internal string DebugMaximizedState() =>
        "layout=" + (HorizontalLayout ? "bottom" : "right") + " hideDeleted=" + (HideDeletedRows ? 1 : 0) +
        " rows=" + _rows.Count;
}
