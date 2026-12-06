using Avalonia.Input;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>
    /// 页签关闭时显式解绑网格事件（编辑结束/行装载/菜单弹出/路由手势/行态与选中），
    /// 清空本地行集合与结果引用；避免事件闭包把已关闭的页签挂在 DataGrid 上。
    /// </summary>
    internal void Release()
    {
        _grid.CellEditEnding -= OnCellEditEnding;
        _grid.LoadingRow -= OnLoadingRow;
        if (_grid.ContextMenu is { } contextMenu)
        {
            contextMenu.Opened -= OnP3MenuOpened;
        }
        _grid.RemoveHandler(InputElement.DoubleTappedEvent, OnGridDoubleTapped);
        _grid.RemoveHandler(InputElement.PointerPressedEvent, OnGridPointerPressed);
        _grid.RemoveHandler(InputElement.KeyDownEvent, OnGridKeyDown);
        ReleaseRowState();
        _rows.Clear();
        _result = null;
    }
}
