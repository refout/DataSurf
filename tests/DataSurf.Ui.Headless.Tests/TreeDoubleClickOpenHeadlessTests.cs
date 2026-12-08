using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结构树双击打开回归：双击行内任意位置（文字、图标、行空白）都打开对应表的数据页签；
/// 单击只选中不打开；连接节点双击走连接分支；角色节点双击走角色管理；不可查询对象双击不动作。
/// </summary>
public sealed class TreeDoubleClickOpenHeadlessTests
{
    private sealed class Harness
    {
        public SchemaTree Tree { get; }

        public List<(string Container, string Name)> Opened { get; } = new();

        public bool ConnectCalled { get; private set; }

        public bool RolesCalled { get; private set; }

        public Harness()
        {
            Tree = new SchemaTree(
                report: _ => { },
                openTable: (container, name) => Opened.Add((container, name)),
                openDefinition: _ => Task.CompletedTask,
                generateSelect: _ => { },
                connectSaved: (_, _) =>
                {
                    ConnectCalled = true;
                    return Task.CompletedTask;
                },
                manageRoles: _ =>
                {
                    RolesCalled = true;
                    return Task.CompletedTask;
                });
        }

        public TreeViewItem AddNode(ObjectRef reference)
        {
            var node = Tree.DebugNodeForTest(reference.Name);
            node.Tag = reference;
            Tree.View.Items.Add(node);
            return node;
        }

        public TreeViewItem AddConnectionNode(SavedConnection saved)
        {
            var node = Tree.DebugNodeForTest(saved.Name);
            node.Tag = saved;
            Tree.View.Items.Add(node);
            return node;
        }

        public static TextBlock LabelOf(TreeViewItem node) =>
            (node.Header as Panel)!.Children.OfType<TextBlock>().First();

        public void Arrange()
        {
            var window = new Window { Content = Tree.View };
            window.Show();
            window.Measure(new Size(320, 400));
            window.Arrange(new Rect(0, 0, 320, 400));
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public async Task DoubleTapOnTableLabel_ResolvesRowAndOpensTable()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness();
                var node = harness.AddNode(new ObjectRef("public", "users", "table"));
                harness.Arrange();

                // 事件源落在文字（TextBlock）上：沿可视树回溯必须定位到所在行，再打开数据页签。
                var label = Harness.LabelOf(node);
                var resolved = SchemaTree.FindAncestorItem(label);
                Assert.Same(node, resolved);

                harness.Tree.OpenFromDoubleTap(resolved);
                return harness.Opened.ToArray();
            },
            CancellationToken.None);

        Assert.Single(report);
        Assert.Equal(("public", "users"), report[0]);
    }

    [Fact]
    public async Task SingleTapOnTable_DoesNotOpen()
    {
        var openedCount = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness();
                var node = harness.AddNode(new ObjectRef("public", "users", "table"));
                harness.Arrange();

                // 单击（Tapped）不挂打开动作；派发单点击事件后不应打开数据页签。
                Harness.LabelOf(node).RaiseEvent(new RoutedEventArgs(InputElement.TappedEvent));
                return harness.Opened.Count;
            },
            CancellationToken.None);

        Assert.Equal(0, openedCount);
    }

    [Fact]
    public async Task DoubleTapOnConnection_ConnectsWithoutOpeningTable()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness();
                var saved = new SavedConnection("c1", "演示库", "mysql", "Host=db;Username=root;Password=secret");
                var node = harness.AddConnectionNode(saved);
                harness.Arrange();

                harness.Tree.OpenFromDoubleTap(node);
                return (Connected: harness.ConnectCalled, Opened: harness.Opened.Count);
            },
            CancellationToken.None);

        Assert.True(report.Connected);
        Assert.Equal(0, report.Opened);
    }

    [Fact]
    public async Task DoubleTapOnRole_OpensRolesAndDoesNotOpenTable()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness();
                var node = harness.AddNode(new ObjectRef(string.Empty, "alice", "role"));
                harness.Arrange();

                harness.Tree.OpenFromDoubleTap(node);
                return (Roles: harness.RolesCalled, Opened: harness.Opened.Count);
            },
            CancellationToken.None);

        Assert.True(report.Roles);
        Assert.Equal(0, report.Opened);
    }

    [Fact]
    public async Task DoubleTapOnNonQueryableObject_DoesNothing()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness();
                var node = harness.AddNode(new ObjectRef("public", "seq_id", "sequence"));
                harness.Arrange();

                harness.Tree.OpenFromDoubleTap(node);
                return (Opened: harness.Opened.Count, Roles: harness.RolesCalled);
            },
            CancellationToken.None);

        Assert.Equal(0, report.Opened);
        Assert.False(report.Roles);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
