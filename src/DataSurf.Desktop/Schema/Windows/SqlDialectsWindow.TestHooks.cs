using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class SqlDialectsWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static SqlDialectsWindow ForTest(string? currentId) => new(currentId);

    /// <summary>方言档案条数（固定 4）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int DialectCountForTest => Profiles.Count;

    /// <summary>被高亮的当前方言标识；没有连接时为 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? HighlightedIdForTest => _currentId;

    /// <summary>全部档案，自检核对特性口径。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<DialectProfile> ProfilesForTest => Profiles;

}
