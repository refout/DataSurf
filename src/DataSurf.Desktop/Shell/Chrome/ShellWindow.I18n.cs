using DataSurf.Core.Localization;
using DataSurf.Desktop.Localization;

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

    /// <summary>语言切换回调：重建主菜单，并刷新已打开的历史/审计/大纲面板；状态栏瞬时消息随下次操作重写。</summary>
    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RebuildMainToolbar();
        RefreshOpenPanelsForLanguage();
    }

    /// <summary>已打开工具窗按新语言重载数据；标题等构造期固化的文案见报告未覆盖清单。</summary>
    private void RefreshOpenPanelsForLanguage()
    {
        _status.Text = Ui.T("Ready");

        if (_historyPanel.IsOpen)
        {
            _historyPanel.Refresh();
        }

        if (_auditPanel.IsOpen)
        {
            _auditPanel.Refresh();
        }

        if (_outline.IsOpen)
        {
            _outline.Update(_editor.Text ?? string.Empty);
        }
    }

    /// <summary>构造完成后订阅语言切换；窗口关闭时退订，避免残留引用。</summary>
    private void SubscribeLanguageChanged()
    {
        LocalizationService.Instance.Changed += OnLanguageChanged;
        Closed += (_, _) => LocalizationService.Instance.Changed -= OnLanguageChanged;
    }
}
