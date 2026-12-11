using DataSurf.Core.Localization;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>i18n 自检专用钩子：以既有偏好与回调构造设置窗，供无人值守截图与核对。</summary>
internal sealed partial class ShellWindow
{

    /// <summary>语言切换回调：重建主菜单，重刷空态文案、查询页签标题与面板标题；已打开面板再重载数据。</summary>
    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RebuildMainToolbar();
        RefreshEmptyStateLanguage();
        RefreshQueryHeadersForLanguage();
        RefreshPanelTitlesLanguage();
        RefreshObjectAndDocumentsLanguage();
        RefreshOpenPanelsForLanguage();
    }

    /// <summary>对象详情、快速文档与已打开表文档按新语言重刷副标题与按钮文案；未打开面板下次露出即新语言。</summary>
    private void RefreshObjectAndDocumentsLanguage()
    {
        _objectPanel.RefreshLanguage();
        _quickDoc.RefreshLanguage();
        foreach (var document in _tableDocs)
        {
            document.RefreshLanguage();
        }
    }

    /// <summary>三工具窗标题无条件重设，未打开的面板下次露出时已是新语言。</summary>
    private void RefreshPanelTitlesLanguage()
    {
        _historyPanel.RefreshLanguage();
        _auditPanel.RefreshLanguage();
        _outline.RefreshLanguage();
    }

    /// <summary>已打开工具窗按新语言重载数据；未打开面板不刷新列表内容。</summary>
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

    /// <summary>切语言后重设空态标题、提示与新建按钮文案。</summary>
    private void RefreshEmptyStateLanguage()
    {
        if (_emptyTitle is not null)
        {
            _emptyTitle.Text = Ui.T("Empty State Title");
        }

        if (_emptyHint is not null)
        {
            _emptyHint.Text = Ui.T("Empty State Hint");
        }

        if (_emptyNew is not null)
        {
            _emptyNew.Content = Ui.T("New Query");
        }
    }

    /// <summary>无文件名的查询页按当前语言重拼前缀与序号；已落盘文件保留原名与页签标签。</summary>
    private void RefreshQueryHeadersForLanguage()
    {
        var queryIndex = 0;
        foreach (var doc in _docOrder)
        {
            if (doc is not QueryDocument query)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(query.FilePath))
            {
                continue;
            }

            queryIndex++;
            query.Title = Ui.T("Query") + " " + queryIndex;
            if (query.HeaderText is { } label)
            {
                label.Text = query.Title;
            }
        }
    }

    /// <summary>构造完成后订阅语言切换；窗口关闭时退订，避免残留引用。</summary>
    private void SubscribeLanguageChanged()
    {
        LocalizationService.Instance.Changed += OnLanguageChanged;
        Closed += (_, _) => LocalizationService.Instance.Changed -= OnLanguageChanged;
    }
}
