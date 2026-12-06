using DataSurf.Core.Schema;
using DataSurf.Desktop.Workspace;

namespace DataSurf.Ui.Tests;

public sealed class UsageResultModelTests
{
    private static UsageHit Hit(string kind, string schema, string name, int line, string text) =>
        new(kind, schema, name, line, text, Array.Empty<UsageTextSpan>(), string.Empty, string.Empty, "definition");

    [Fact]
    public void GroupsHitsByObjectAndCounts()
    {
        var hits = new[]
        {
            Hit("view", "public", "v_summary", 3, "from demo_customer c"),
            Hit("view", "public", "v_summary", 7, "c.name"),
            Hit("table", "demo", "t1_copy", 2, "references demo_customer"),
        };

        var model = new UsageResultModel(hits);

        Assert.Equal(3, model.TotalCount);
        Assert.Equal(2, model.GroupCount);
    }

    [Fact]
    public void SortByFileReordersGroupsByQualifiedName()
    {
        var hits = new[] { Hit("table", "demo", "t1", 1, "x"), Hit("view", "public", "v_a", 2, "y") };
        var model = new UsageResultModel(hits);

        Assert.Equal("t1", model.Groups[0].Name);

        model.CycleSortMode();

        Assert.Equal("demo.t1", model.Groups[0].QualifiedName);
    }

    [Fact]
    public void ActiveGroupFilterShowsOnlySelectedGroup()
    {
        var hits = new[]
        {
            Hit("view", "public", "v_summary", 3, "from demo_customer"),
            Hit("table", "demo", "t1_copy", 2, "references demo_customer"),
        };
        var model = new UsageResultModel(hits);
        var target = model.Groups.First(group => group.Name == "t1_copy").QualifiedName;

        model.ActivateGroup(target);
        model.SetShowOnlyActiveGroup(true);

        Assert.Equal(1, model.GroupCount);
        Assert.Equal("t1_copy", model.Groups[0].Name);
    }

    [Fact]
    public void ToggleExpandedFlipsGroupState()
    {
        var hits = new[] { Hit("view", "public", "v_summary", 3, "x") };
        var model = new UsageResultModel(hits);
        var group = model.Groups[0];

        Assert.True(group.Expanded);

        model.ToggleExpanded(group.QualifiedName);

        Assert.False(model.Groups[0].Expanded);
    }
}
