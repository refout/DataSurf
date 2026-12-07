using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Connections.Dialog;

internal sealed partial class CustomDriverDialog : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal CustomDriver? SavedDriverForTest { get; private set; }

    /// <summary>自检用构造：不挂保存回调。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal static CustomDriverDialog ForTest(IReadOnlyList<ProviderDescriptor> providers) => new(providers);

    /// <summary>自检钩子：按文本框内容保存驱动到存储。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal CustomDriver? SaveForTest() => SaveDriver();

}
