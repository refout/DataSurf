using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Dependency;

internal sealed partial class HierarchyWindow : Window
{
    /// <summary>自检用构造：不挂外壳打开回调，只回读节点与提示文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal static HierarchyWindow ForTest(
        IDbSession session,
        ObjectRef root,
        HierarchyKind kind,
        HierarchyDirection direction) =>
        new(null, session, root, kind, direction);

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<HierarchyNode> UpstreamForTest => _upstream;

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<HierarchyNode> DownstreamForTest => _downstream;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsUnsupportedForTest => _unsupported;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? StatusTextForTest => _status.Text;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool BaseOnThisMethodForTest => _baseToggle.IsChecked == true;

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<DependencyEntry> EntriesForTest => _entries;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetBaseOnThisMethodForTest(bool value) => _baseToggle.IsChecked = value;

    /// <summary>自检用：异步加载一次层次数据。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task LoadForTestAsync(HierarchyDirection direction) => LoadAsync(direction);

}
