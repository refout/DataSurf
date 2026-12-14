using Avalonia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 拍平行模型与旧嵌套树的等价性回归：展开集合、选中态、Reveal 定位三条语义在新模型 + 虚拟化列表上保持一致。
/// 不依赖真实数据库，模型节点直接挂在树上，只校验可见集合顺序、选中回读与 Reveal 命中选择。
/// </summary>
public sealed class TreeModelEquivalenceHeadlessTests
{
    private static SchemaTree NewTree() =>
        new(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });

    private static void Attach(SchemaNode child, SchemaNode parent)
    {
        child.Parent = parent;
        parent.Children.Add(child);
    }

    [Fact]
    public async Task ExpandedVisibleSet_MatchesModelDfsOrder()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var tree = NewTree();
                var root = tree.DebugNodeForTest("main");
                var schema = tree.DebugNodeForTest("public");
                schema.SchemaRef = new SchemaRef("public");
                var group = tree.DebugNodeForTest("tables");
                group.GroupRef = new SchemaGroupRef("public", "table");
                var obj = tree.DebugNodeForTest("users");
                obj.ObjectRef = new ObjectRef("public", "users", "table");
                Attach(schema, root);
                Attach(group, schema);
                Attach(obj, group);
                tree.AddRowForTest(root);

                // 默认折叠态：只有根行可见。
                var collapsed = tree.VisibleRowsForTest().Select(static n => n.Label).ToArray();

                tree.SetExpanded(true);
                Dispatcher.UIThread.RunJobs();
                var expanded = tree.VisibleRowsForTest().Select(static n => n.Label).ToArray();
                return (collapsed, expanded);
            },
            CancellationToken.None);

        Assert.Equal(["main"], result.collapsed);
        Assert.Equal(["main", "public", "tables", "users"], result.expanded);
    }

    [Fact]
    public async Task Selection_RoundTripsSelectedModelNode()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var tree = NewTree();
                var root = tree.DebugNodeForTest("main");
                var obj = tree.DebugNodeForTest("users");
                obj.ObjectRef = new ObjectRef("public", "users", "table");
                Attach(obj, root);
                tree.AddRowForTest(root);
                tree.SetExpanded(true);
                Dispatcher.UIThread.RunJobs();

                tree.SetSelectedForTest(obj);
                return ReferenceEquals(obj, tree.SelectedNodeForTest);
            },
            CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public async Task Reveal_FindsPath_AndSelectsTarget()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            async () =>
            {
                EnsureTheme();
                var tree = NewTree();
                var root = tree.DebugNodeForTest("main");
                var schema = tree.DebugNodeForTest("public");
                schema.SchemaRef = new SchemaRef("public");
                var group = tree.DebugNodeForTest("tables");
                group.GroupRef = new SchemaGroupRef("public", "table");
                var obj = tree.DebugNodeForTest("users");
                obj.ObjectRef = new ObjectRef("public", "users", "table");
                Attach(schema, root);
                Attach(group, schema);
                Attach(obj, group);
                tree.AddRowForTest(root);
                root.IsExpanded = true;
                tree.SetExpanded(true);
                Dispatcher.UIThread.RunJobs();

                var found = await tree.RevealAsync("public", "users");
                Dispatcher.UIThread.RunJobs();
                return (found, ReferenceEquals(obj, tree.SelectedNodeForTest));
            },
            CancellationToken.None);

        Assert.True(result.found);
        Assert.True(result.Item2);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
