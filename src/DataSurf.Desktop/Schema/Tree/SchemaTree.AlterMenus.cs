using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// B-ALTER / B-COLOR 右键菜单装配：结构变更（注释、约束、外键、主键）与对象标记色。
/// 菜单项由 <c>SchemaTree.Menus.cs</c> 的 <c>BuildObjectMenu</c> 末尾接入。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>把结构变更与标记色两组菜单项追加到对象菜单。</summary>
    /// <param name="root">对象菜单容器。</param>
    /// <param name="reference">当前选中对象。</param>
    /// <param name="session">当前会话。</param>
    internal void AddAlterMenuItems(ContextMenu root, ObjectRef reference, IDbSession session)
    {
        var alter = new MenuItem { Header = "结构变更", Icon = Icons.View("settings", Tokens.IconSize, Palette.Muted) };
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

        var settings = TagSettingsBridge.Resolve();
        var tagged = settings.ObjectColorTags.TryGetValue(ObjectTagKeys.ColorObject(reference.Container, reference.Name), out var taggedHex);
        var color = new MenuItem
        {
            Header = "标记色",
            Icon = DgIcons.ColorSwatch(tagged && Color.TryParse(taggedHex, out var swatch) ? swatch : Palette.Border.Color),
        };
        var assign = new MenuItem { Header = "设置颜色…" };
        assign.Click += (_, _) => OpenColorPanel(reference);
        color.Items.Add(assign);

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

        var rules = new MenuItem { Header = "配色规则…" };
        rules.Click += (_, _) => OpenColorRuleSettings();
        color.Items.Add(rules);

        var exportScheme = new MenuItem { Header = "导出配色方案…" };
        exportScheme.Click += async (_, _) => await ExportColorSchemeAsync();
        color.Items.Add(exportScheme);

        var importScheme = new MenuItem { Header = "导入配色方案…" };
        importScheme.Click += async (_, _) => await ImportColorSchemeAsync();
        color.Items.Add(importScheme);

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

    private void OpenColorRuleSettings() =>
        ColorRuleSettingsPanel.Show(TopLevelOwner(), TagSettingsBridge.Resolve(), RepaintColorTags);

    /// <summary>自检用：把当前配色方案写到指定文件。</summary>
    internal void ExportColorSchemeToFile(string path) =>
        ColorSchemeShare.Export(TagSettingsBridge.Resolve(), path);

    /// <summary>自检用：从文件导入配色方案并重绘树；返回导入规则条数。</summary>
    internal int ImportColorSchemeFromFile(string path)
    {
        var settings = TagSettingsBridge.Resolve();
        var count = ColorSchemeShare.Import(settings, path);
        RepaintColorTags(settings);
        return count;
    }

    private async Task ExportColorSchemeAsync()
    {
        var owner = TopLevelOwner();
        if (owner is null)
        {
            return;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出配色方案",
            SuggestedFileName = "datasurf-colors.dscheme",
            DefaultExtension = "dscheme",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("DataSurf 配色方案") { Patterns = new[] { "*.dscheme", "*.json" } },
            },
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }

        ExportColorSchemeToFile(path);
    }

    private async Task ImportColorSchemeAsync()
    {
        var owner = TopLevelOwner();
        if (owner is null)
        {
            return;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "导入配色方案",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("DataSurf 配色方案") { Patterns = new[] { "*.dscheme", "*.json" } },
            },
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path)
        {
            return;
        }

        ImportColorSchemeFromFile(path);
    }

    private Window? TopLevelOwner() => TopLevel.GetTopLevel(_view) as Window;
}
