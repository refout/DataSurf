using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// UI 冒烟专用的薄钩子：只把既有私有成员/既有自检入口暴露给 <see cref="UiSmokeRunner"/>，
/// 不改业务行为；控件一律显式构造，不走反射装配。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>当前会话（自检只读口径同 <see cref="SessionForDebug"/>）。</summary>
    internal IDbSession? UiSmokeSession => _session;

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

    /// <summary>自检钩子：打开快捷键帮助窗（InfoWindow 口径同菜单「帮助 → 快捷键…」）。</summary>
    internal InfoWindow UiSmoke2OpenShortcutsForTest() => new(
        "Shortcuts",
        "DataSurf Keymap",
        "F5 / Ctrl+Enter    执行光标处语句\n" +
        "Ctrl+Shift+Enter  执行整个脚本\n" +
        "Ctrl+Alt+L        格式化 SQL\n" +
        "Ctrl+D            复制选中或当前行\n" +
        "Ctrl+/            切换行注释");
}
