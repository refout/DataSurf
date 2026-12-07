using DataSurf.Core.Localization;

namespace DataSurf.Desktop.Shell.Chrome;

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

    /// <summary>语言切换回调：重建工具条主菜单与按钮提示，立即跟随新语言。</summary>
    private void OnLanguageChanged(object? sender, EventArgs e) => RebuildMainToolbar();

    /// <summary>构造完成后订阅语言切换；窗口关闭时退订，避免残留引用。</summary>
    private void SubscribeLanguageChanged()
    {
        LocalizationService.Instance.Changed += OnLanguageChanged;
        Closed += (_, _) => LocalizationService.Instance.Changed -= OnLanguageChanged;
    }
}
