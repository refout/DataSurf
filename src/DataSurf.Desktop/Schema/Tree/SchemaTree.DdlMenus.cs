using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// DDL 与依赖分组菜单：预览定义、依赖关系、同库对象 DDL 比较；
/// 例程挂重编译，视图挂物化视图刷新。菜单项只做装配，动作本体在 <see cref="SchemaTree.Ddl"/>。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>
    /// 把 DDL 与依赖分组追加到对象右键菜单末尾。
    /// </summary>
    /// <param name="root">对象菜单容器。</param>
    /// <param name="reference">当前选中对象。</param>
    /// <param name="session">当前会话。</param>
    private void AddDdlMenuItems(ContextMenu root, ObjectRef reference, IDbSession session)
    {
        var group = new MenuItem
        {
            Header = "DDL 与依赖",
            Icon = Icons.View("file-text", Tokens.IconSize, Palette.Muted),
        };

        var preview = new MenuItem { Header = "查看 DDL…" };
        preview.Click += async (_, _) => await ShowDdlPreviewAsync(reference, session);
        group.Items.Add(preview);

        var dependencies = new MenuItem { Header = "依赖关系…" };
        dependencies.Click += async (_, _) => await ShowDependenciesAsync(reference, session);
        group.Items.Add(dependencies);

        var compare = new MenuItem { Header = "与另一对象比较 DDL…" };
        compare.Click += async (_, _) => await CompareDdlWithOtherAsync(reference, session);
        group.Items.Add(compare);

        var isRoutine = reference.Kind.Equals("function", StringComparison.OrdinalIgnoreCase)
                        || reference.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
        if (isRoutine)
        {
            var recompile = new MenuItem { Header = "重新编译" };
            recompile.Click += async (_, _) => await RecompileRoutineAsync(reference, session);
            group.Items.Add(recompile);
        }

        var isView = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        if (isView)
        {
            var refresh = new MenuItem { Header = "刷新物化视图" };
            refresh.Click += async (_, _) => await RefreshMatViewAsync(reference, session);
            group.Items.Add(refresh);
        }

        root.Items.Add(group);
    }
}
