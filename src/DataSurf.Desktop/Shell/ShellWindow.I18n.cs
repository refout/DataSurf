namespace DataSurf.Desktop.Shell;

/// <summary>i18n 自检专用钩子：以既有偏好与回调构造设置窗，供无人值守截图与核对。</summary>
internal sealed partial class ShellWindow
{
    /// <summary>自检用：构造设置窗但不走模态阻塞，便于截图后关闭。</summary>
    internal SettingsWindow OpenSettingsWindowForTest() =>
        new SettingsWindow(
            _settings,
            ApplySettings,
            SavedConnections(),
            saved => _ = EditConnectionAsync(saved),
            () => _ = ShowNewDataSourceWizardAsync());
}
