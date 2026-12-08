using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;

internal sealed partial class ConnectDialog : Window
{
    /// <summary>自检用：切到指定分类页。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowPageForTest(int index) => _nav.Select(Math.Clamp(index, 0, _pages.Length - 1));

    /// <summary>自检用：跑一次测试连接，回传结果供日志断言，并把结果刷到结果区。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<TestConnectionResult> RunTestConnectionForTestAsync()
    {
        var result = await TestConnectionAsync();
        RenderTestResult(result);
        return result;
    }

    /// <summary>自检用：把探针连接信息填进服务器组字段。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void PrefillProbeForTest(string host, string port, string database, string user, string password)
    {
        _host.Text = host;
        _port.Text = port;
        _database.Text = database;
        _user.Text = user;
        _password.Text = password;
    }

    /// <summary>自检用：给探针草稿一个不与本机已保存连接重名的名字。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void RenameForTest(string name) => _name.Text = name;

    /// <summary>自检用：分页数量。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int PageCountForTest => _pages.Length;

    /// <summary>自检用：取指定分页宿主。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ScrollViewer PageHostForTest(int index) => _pages[Math.Clamp(index, 0, _pages.Length - 1)];

    /// <summary>自检用：General 底部驱动只读行文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? DriverRowTextForTest => _driverRow.Text;

    /// <summary>自检用：按当前草稿构造连接配置（不校验落盘）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ConnectionProfile? ProfileForTest() => BuildProfile();

    /// <summary>自检用：Advanced 属性表当前键值。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyDictionary<string, string> PropertiesForTest() => ReadProperties();

    /// <summary>自检用：往属性表加一行。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void AddPropertyRowForTest(string key, string value) => AddPropertyRow(key, value);

    /// <summary>自检用：读取 VM options 文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? VmOptionsForTest => _vmOptions.Text;

    /// <summary>自检用：按 id 选 provider。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectProviderForTest(string providerId)
    {
        for (var i = 0; i < _providers.Count; i++)
        {
            if (_providers[i].Id.Equals(providerId, StringComparison.OrdinalIgnoreCase))
            {
                _providerBox.SelectedIndex = i;
                return;
            }
        }
    }

    /// <summary>自检用：收起 SSH/TLS/代理分组，避免测试连接被隧道校验拦截。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void CollapseTransportForTest()
    {
        _useTunnel.IsChecked = false;
        _useTls.IsChecked = false;
        _useProxy.IsChecked = false;
    }

    /// <summary>自检用：常规分页宿主（布局对齐断言读 Bounds 用）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ScrollViewer GeneralPageForTest => _pages[0];

    /// <summary>自检用：左栏草稿列表的直接子项（分组标题与条目行）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Control> DraftRowsForTest() => _draftListHost.Children.ToArray();

}
