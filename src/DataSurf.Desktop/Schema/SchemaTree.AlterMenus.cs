using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema;

/// <summary>
/// B-ALTER / B-COLOR 右键菜单装配：结构变更（注释、约束、外键、主键）与对象标记色。
/// 本分部不改受保护的树文件；合并时在 <c>SchemaTree.Menus.cs</c> 的 <c>BuildObjectMenu</c>
/// 末尾（<c>AddHierarchyMenuItems(menu, reference, session);</c> 之后，当前第 890 行）接一行：
/// <c>AddAlterMenuItems(menu, reference, session);</c>
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>把结构变更与标记色两组菜单项追加到对象菜单。</summary>
    /// <param name="root">对象菜单容器。</param>
    /// <param name="reference">当前选中对象。</param>
    /// <param name="session">当前会话。</param>
    internal void AddAlterMenuItems(ContextMenu root, ObjectRef reference, IDbSession session)
    {
        var alter = new MenuItem { Header = "结构变更", Icon = Icons.View("settings", 14, Palette.Muted) };
        AddAlterAction(alter, "修改注释…", AlterPanelMode.Comment, reference, session);
        AddAlterAction(alter, "添加 CHECK 约束…", AlterPanelMode.AddCheck, reference, session);
        AddAlterAction(alter, "添加唯一约束…", AlterPanelMode.AddUnique, reference, session);
        AddAlterAction(alter, "删除外键…", AlterPanelMode.DropForeignKey, reference, session);
        AddAlterAction(alter, "删除主键…", AlterPanelMode.DropPrimaryKey, reference, session);

        root.Opening += (_, _) =>
        {
            var canEdit = session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);
            foreach (var item in alter.Items.OfType<MenuItem>())
            {
                item.IsEnabled = canEdit;
            }
        };
        root.Items.Add(alter);

        var color = new MenuItem { Header = "标记色", Icon = Icons.View("dot", 14, Palette.Muted) };
        var assign = new MenuItem { Header = "设置颜色…" };
        assign.Click += (_, _) => OpenColorPanel(reference);
        color.Items.Add(assign);

        var settings = TagSettingsBridge.Resolve();
        var propagate = new MenuItem
        {
            Header = "传播到同 schema 子对象",
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = settings.ColorPropagateToSchema,
        };
        propagate.Click += (_, _) =>
        {
            settings.ColorPropagateToSchema = propagate.IsChecked == true;
            settings.Save();
            RepaintColorTags(settings);
        };
        color.Items.Add(propagate);

        var share = new MenuItem
        {
            Header = "跨数据源共享",
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = settings.ColorShareAcrossConnections,
        };
        share.Click += (_, _) =>
        {
            settings.ColorShareAcrossConnections = share.IsChecked == true;
            settings.Save();
        };
        color.Items.Add(share);

        root.Items.Add(color);
    }

    private void AddAlterAction(MenuItem group, string header, AlterPanelMode mode, ObjectRef reference, IDbSession session)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => ObjectAlterationPanel.Show(TopLevelOwner(), session, reference, mode);
        group.Items.Add(item);
    }

    private void OpenColorPanel(ObjectRef reference)
    {
        ObjectColorTagPanel.Show(TopLevelOwner(), reference, TagSettingsBridge.Resolve(), RepaintColorTags);
    }

    private Window? TopLevelOwner() => TopLevel.GetTopLevel(_view) as Window;
}
