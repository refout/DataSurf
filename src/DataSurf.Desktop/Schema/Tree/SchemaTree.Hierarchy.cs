using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 层次视图菜单装配与开窗：调用层次与类型层次（子类型/父类型）复用同一棵依赖树，
/// 方向决定默认展开哪一组；动作本体在 <see cref="HierarchyWindow"/>。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>把层次视图分组追加到对象右键菜单末尾。</summary>
    private void AddHierarchyMenuItems(ContextMenu root, ObjectRef reference, IDbSession session)
    {
        var group = new MenuItem
        {
            Header = "层次视图",
            Icon = DataSurf.Desktop.Shell.Chrome.Icons.View("link", 14, Palette.Muted),
        };

        var call = new MenuItem { Header = "调用层次…" };
        call.Click += async (_, _) =>
            await ShowHierarchyAsync(reference, session, HierarchyKind.Call, HierarchyDirection.Both);
        group.Items.Add(call);

        if (SchemaRoutineDependencies.IsRoutineKind(reference.Kind))
        {
            var method = new MenuItem { Header = "方法层次…" };
            method.Click += async (_, _) =>
                await ShowHierarchyAsync(reference, session, HierarchyKind.Call, HierarchyDirection.Both);
            group.Items.Add(method);

            var baseOnThis = new MenuItem { Header = "基于此方法（仅调用方）…" };
            baseOnThis.Click += async (_, _) =>
                await ShowHierarchyAsync(reference, session, HierarchyKind.Call, HierarchyDirection.Upstream);
            group.Items.Add(baseOnThis);
        }

        var subtypes = new MenuItem { Header = "子类型（谁依赖我）…" };
        subtypes.Click += async (_, _) =>
            await ShowHierarchyAsync(reference, session, HierarchyKind.Type, HierarchyDirection.Upstream);
        group.Items.Add(subtypes);

        var supertypes = new MenuItem { Header = "父类型（我依赖谁）…" };
        supertypes.Click += async (_, _) =>
            await ShowHierarchyAsync(reference, session, HierarchyKind.Type, HierarchyDirection.Downstream);
        group.Items.Add(supertypes);

        root.Items.Add(group);
    }

    /// <summary>打开层次视图窗口；目录不支持的方言由窗口如实提示。</summary>
    internal Task ShowHierarchyAsync(
        ObjectRef reference,
        IDbSession session,
        HierarchyKind kind,
        HierarchyDirection direction)
    {
        if (TopLevel.GetTopLevel(_view) is not Window owner)
        {
            _report("没有可挂载的窗口");
            return Task.CompletedTask;
        }

        var window = new HierarchyWindow(_openTable, session, reference, kind, direction);
        window.Show(owner);
        return Task.CompletedTask;
    }
}
