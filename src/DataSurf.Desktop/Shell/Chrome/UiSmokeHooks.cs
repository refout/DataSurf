using Avalonia.Controls;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Diagnostics;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 自检/冒烟最小驱动钩子：只把既有私有成员暴露给注入的自检入口，不改业务行为；
/// 控件一律显式构造，不走反射装配。截图一律走 <see cref="IUiSnapshotSink"/> 注入点，不在此分部落盘。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>界面偏好模型落盘口径。</summary>
    internal UiSettings UiSmokeSettings => _settings;

    /// <summary>取消正在执行的语句，等价于菜单「停止执行」。</summary>
    internal void UiSmokeCancelExecution() => _execution?.Cancel();

    /// <summary>重新拉一遍结构树，连接与页签不动。</summary>
    internal Task UiSmokeRefreshTreeAsync() => ReloadTreeAsync();

    /// <summary>造一个未保存的数据源对话框，供冒烟填参与测试连接。</summary>
    internal ConnectDialog UiSmokeNewConnectDialog(string provider) => CreateConnectDialogForTest(provider);

    /// <summary>打开设置窗口，供冒烟核对行高/超时/主题持久化。</summary>
    internal Window UiSmokeOpenSettingsWindow() => CreateSettingsForTest();

    /// <summary>自检钩子：打开主端真实的快捷键帮助窗（同菜单「帮助 → 键盘快捷键」）。</summary>
    internal KeymapHelpWindow UiSmoke2OpenShortcutsForTest()
    {
        var settings = SettingsForTest;
        return new KeymapHelpWindow(settings.Keymap, settings.ShortcutOverrides);
    }
}
