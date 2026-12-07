using DataSurf.Desktop.Workspace.ProjectView;

namespace DataSurf.Ui.Tests;

public sealed class ProjectViewModelTests
{
    [Theory]
    [InlineData("demo_customer", "demo")]
    [InlineData("T1_COPY", "*copy")]
    [InlineData("t1_copy", "t1*")]
    [InlineData("orders", "*rd*")]
    public void WildcardMatchHonoursCaseInsensitiveStar(string text, string pattern)
    {
        Assert.True(ProjectViewModel.WildcardMatch(text, pattern));
    }

    [Fact]
    public void WildcardEmptyPatternMatchesEverything()
    {
        Assert.True(ProjectViewModel.WildcardMatch("anything", string.Empty));
        Assert.True(ProjectViewModel.WildcardMatch(string.Empty, "   "));
    }

    [Theory]
    [InlineData("table", "Table")]
    [InlineData("view", "View")]
    [InlineData("function", "Routine")]
    [InlineData("procedure", "Routine")]
    [InlineData("trigger", "Other")]
    public void ClassifyMapsKnownKinds(string rawKind, string expectedName)
    {
        Assert.Equal(expectedName, ProjectViewModel.Classify(rawKind).ToString());
    }

    [Fact]
    public void FilterKeepsParentWhenDescendantMatches()
    {
        var model = new ProjectViewModel();
        var schema = new ProjectNode(ProjectNodeKind.Schema, "demo", "demo");
        schema.Children.Add(new ProjectNode(ProjectNodeKind.Table, "t1", "demo", "t1", "table"));
        schema.Children.Add(new ProjectNode(ProjectNodeKind.Table, "t1_copy", "demo", "t1_copy", "table"));
        model.Roots.Add(schema);

        var hits = model.ApplyFilter("*copy");

        Assert.Equal(1, hits);
        Assert.True(schema.Visible);
        Assert.False(schema.Children[0].Visible);
        Assert.True(schema.Children[1].Visible);
    }

    [Fact]
    public void SortPutsFoldersBeforeObjectsAndOrdersByName()
    {
        var model = new ProjectViewModel();
        var root = new ProjectNode(ProjectNodeKind.Connection, "conn");
        root.Children.Add(new ProjectNode(ProjectNodeKind.Table, "b_table", "demo", "b_table", "table"));
        root.Children.Add(new ProjectNode(ProjectNodeKind.Schema, "a_schema"));
        root.Children.Add(new ProjectNode(ProjectNodeKind.Table, "a_table", "demo", "a_table", "table"));
        model.Roots.Add(root);

        model.SortAll();

        Assert.Equal(ProjectNodeKind.Schema, root.Children[0].Kind);
        Assert.Equal("a_table", root.Children[1].Name);
        Assert.Equal("b_table", root.Children[2].Name);
    }

    [Fact]
    public void FindObjectMatchesContainerAndName()
    {
        var model = new ProjectViewModel();
        var schema = new ProjectNode(ProjectNodeKind.Schema, "demo", "demo");
        schema.Children.Add(new ProjectNode(ProjectNodeKind.Table, "t1", "demo", "t1", "table"));
        model.Roots.Add(schema);

        var found = model.FindObject("demo", "T1");

        Assert.NotNull(found);
        Assert.Equal("t1", found!.ObjectName);
    }
}
