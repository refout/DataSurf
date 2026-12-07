using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 内存自检专用的薄钩子：只把既有私有成员 / 既有自检入口暴露给 <see cref="UiMemoryRunner"/>，
/// 不改业务行为；控件显式构造，不走反射装配。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>当前会话（口径同 <see cref="SessionForDebug"/>）。</summary>
    internal IDbSession? UiMemorySession => _session;

    /// <summary>按 schema.table 打开表数据页，等价于左树双击。</summary>
    internal Task<TableDocument?> UiMemoryOpenTableAsync(string schema, string table) =>
        OpenTableDocumentForTestAsync(schema, table);

    /// <summary>当前活动结果网格；没有数据页时为空。</summary>
    internal ResultGridView? UiMemoryCurrentGrid => CurrentGridForTest;

    /// <summary>当前打开的文档页签数量。</summary>
    internal int UiMemoryDocumentCount => _docOrder.Count;

    /// <summary>关闭当前活动页签（自检口径，等价于点页签关闭钮）。</summary>
    internal void UiMemoryCloseActiveDocument()
    {
        var index = _docTabs.SelectedIndex;
        if (index >= 0 && index < _docOrder.Count)
        {
            CloseDocument(index);
        }
    }
}
