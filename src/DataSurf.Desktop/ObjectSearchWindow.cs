using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>
/// 数据库对象检索：跨容器按名称找表、视图、列、例程，回车跳转到结构树。
/// 入口固定为“搜索”菜单的“对象检索…”，实现体由检索批次填充。
/// </summary>
internal static class ObjectSearchWindow
{
    /// <summary>打开检索窗口；未连接时只提示，不建空窗口。</summary>
    public static Task ShowAsync(Window owner, IDbSession? session)
    {
        if (session is null)
        {
            new InfoWindow("对象检索", "按名称检索数据库对象", "先连接一个数据源，再检索表 / 视图 / 列 / 例程。").Show(owner);
            return Task.CompletedTask;
        }

        new InfoWindow("对象检索", "按名称检索数据库对象", "检索窗口实现中。").Show(owner);
        return Task.CompletedTask;
    }
}
