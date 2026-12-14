using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结构树三态回归：选中（树有焦点）、选中（焦点在别处）、未选中悬停三态的行底画刷两两可辨，
/// 色值取 <see cref="DataSurf.Desktop.Shell.Chrome.Palette"/> 行态原语（深色口径）。
/// 悬停/失焦不经真实指针注入，由自检钩子直接驱动，与产品链路的事件订阅同一套 <see cref="SchemaTree"/> 行态口径。
/// </summary>
public sealed class TreeRowStatesHeadlessTests
{
    private const double PanelWidth = 300;
    private const double PanelHeight = 400;

    private static SchemaTree NewTree() =>
        new(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });

    private sealed record Arranged(SchemaTree Tree, SchemaNode Row1, SchemaNode Row2, SchemaNode Row3, Window Window);

    private static Arranged Build()
    {
        EnsureTheme();
        var tree = NewTree();
        var row1 = tree.DebugNodeForTest("users");
        var row2 = tree.DebugNodeForTest("orders");
        var row3 = tree.DebugNodeForTest("logs");
        tree.AddRowForTest(row1);
        tree.AddRowForTest(row2);
        tree.AddRowForTest(row3);

        var window = new Window { Content = tree.View };
        window.Show();
        window.Measure(new Size(PanelWidth, PanelHeight));
        window.Arrange(new Rect(0, 0, PanelWidth, PanelHeight));
        Dispatcher.UIThread.RunJobs();
        return new Arranged(tree, row1, row2, row3, window);
    }

    private static string Hex(IBrush? brush) =>
        brush is SolidColorBrush solid
            ? $"#{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}"
            : "none";

    [Fact]
    public async Task FocusedSelected_UsesRowSelectedBrush()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var arranged = Build();
                arranged.Tree.SetSelectedForTest(arranged.Row1);
                arranged.Tree.RowStateSetFocusedForTest(true);
                return Hex(arranged.Tree.RowStateBrushForTest(arranged.Row1));
            },
            CancellationToken.None);

        Assert.Equal("#214283", result);
    }

    [Fact]
    public async Task UnfocusedSelected_UsesRowSelectedUnfocusedBrush()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var arranged = Build();
                arranged.Tree.SetSelectedForTest(arranged.Row1);
                arranged.Tree.RowStateSetFocusedForTest(false);
                return Hex(arranged.Tree.RowStateBrushForTest(arranged.Row1));
            },
            CancellationToken.None);

        Assert.Equal("#26303D", result);
    }

    [Fact]
    public async Task Hover_UsesRowHoverBrush_AndThreeStatesAreDistinct()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var arranged = Build();

                arranged.Tree.SetSelectedForTest(arranged.Row1);
                arranged.Tree.RowStateSetFocusedForTest(true);
                var focused = Hex(arranged.Tree.RowStateBrushForTest(arranged.Row1));

                arranged.Tree.RowStateSetFocusedForTest(false);
                var unfocused = Hex(arranged.Tree.RowStateBrushForTest(arranged.Row1));

                arranged.Tree.SetSelectedForTest(null);
                arranged.Tree.RowStateSetHoverForTest(arranged.Row3);
                var hover = Hex(arranged.Tree.RowStateBrushForTest(arranged.Row3));

                return (focused, unfocused, hover);
            },
            CancellationToken.None);

        Assert.Equal("#214283", result.focused);
        Assert.Equal("#26303D", result.unfocused);
        Assert.Equal("#232528", result.hover);
        Assert.NotEqual(result.focused, result.unfocused);
        Assert.NotEqual(result.focused, result.hover);
        Assert.NotEqual(result.unfocused, result.hover);
    }

    [Fact]
    public async Task SelectionModel_SelectingRow_SetsSelectedItemAndIsSelected()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var arranged = Build();
                arranged.Tree.SetSelectedForTest(arranged.Row1);
                arranged.Tree.RowStateSetFocusedForTest(true);
                return new
                {
                    SelectedItemMatches = ReferenceEquals(arranged.Tree.View.SelectedItem, arranged.Row1),
                    IsSelected = arranged.Tree.IsSelectedForTest(arranged.Row1),
                    Brush = Hex(arranged.Tree.RowStateBrushForTest(arranged.Row1)),
                };
            },
            CancellationToken.None);

        Assert.True(result.SelectedItemMatches, "选中行应回写为 ListBox.SelectedItem");
        Assert.True(result.IsSelected, "选中行 IsSelected 应为 true");
        Assert.Equal("#214283", result.Brush);
    }

    [Fact]
    public async Task SelectedRow_KeepsSelectedBrush_WhenHoveringOtherRow()
    {
        var result = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var arranged = Build();
                arranged.Tree.SetSelectedForTest(arranged.Row1);
                arranged.Tree.RowStateSetFocusedForTest(true);
                arranged.Tree.RowStateSetHoverForTest(arranged.Row3);
                return new
                {
                    Selected = Hex(arranged.Tree.RowStateBrushForTest(arranged.Row1)),
                    Hovered = Hex(arranged.Tree.RowStateBrushForTest(arranged.Row3)),
                };
            },
            CancellationToken.None);

        Assert.Equal("#214283", result.Selected);
        Assert.Equal("#232528", result.Hovered);
        Assert.NotEqual(result.Selected, result.Hovered);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
