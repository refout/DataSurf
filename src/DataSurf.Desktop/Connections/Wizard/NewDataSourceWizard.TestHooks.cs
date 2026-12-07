using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Wizard;

internal sealed partial class NewDataSourceWizard : Window
{
    /// <summary>自检用构造：不挂保存回调，只回读驱动列表与选中项。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal static NewDataSourceWizard ForTest(IReadOnlyList<ProviderDescriptor> providers, IReadOnlyList<string> existingNames) =>
        new(providers, existingNames, null);

    // 仅供测试/自检使用：产品代码不得调用。
    internal ProviderDescriptor? SelectedForTest => _selected;

    // 仅供测试/自检使用：产品代码不得调用。
    internal SavedConnection? SavedForTest => _saved;

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<ProviderDescriptor> ProvidersForTest => NewDataSourceWizardModel.OrderProviders(_providers);

    /// <summary>自检用：按 id 选中一个驱动。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool SelectForTest(string providerId)
    {
        foreach (var provider in ProvidersForTest)
        {
            if (provider.Id.Equals(providerId, StringComparison.OrdinalIgnoreCase))
            {
                _selected = provider;
                _picker.SelectedItem = provider;
                return true;
            }
        }

        return false;
    }

}
