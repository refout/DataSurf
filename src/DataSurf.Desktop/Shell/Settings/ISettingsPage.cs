using Avalonia.Controls;

namespace DataSurf.Desktop.Shell.Settings;

/// <summary>
/// 设置页契约：页面自报导航元数据（标题、图标、关键词、说明），内容由 <see cref="BuildContent"/> 构建，
/// 设置行经 <see cref="SettingsPageContext"/> 回写宿主条目表。
/// 已迁移页面实现本接口；尚未迁出的页面仍由窗体旧路径回调构建，后续按同一模式接入。
/// </summary>
internal interface ISettingsPage
{
    /// <summary>页键：与目录节点、草稿恢复分组一一对应。</summary>
    string Key { get; }

    /// <summary>导航标题资源键，渲染时经 <c>Ui.T</c> 取串。</summary>
    string Title { get; }

    /// <summary>导航图标名，走 <c>Icons.View</c>。</summary>
    string Icon { get; }

    /// <summary>页级搜索关键词，供顶部搜索命中判定。</summary>
    string[] Keywords { get; }

    /// <summary>页说明资源键，显示在标题下方。</summary>
    string Description { get; }

    /// <summary>构建页面内容控件；登记行通过 <paramref name="context"/> 回写宿主。</summary>
    Control BuildContent(SettingsPageContext context);
}
