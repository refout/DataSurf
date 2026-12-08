using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

/// <summary>
/// 数据库勾选集合与架构模式表达式互转的回归：空表达式=全部勾选，通配段=全部勾选，
/// 子集序列化回逗号分隔列表；默认库标注单独标注。
/// </summary>
public sealed class DatabaseScopeSelectionTests
{
    private static readonly string[] Databases = ["datasurf_cmp", "datasurf_probe", "postgres"];

    [Fact]
    public void NullPattern_ChecksAllDatabases()
    {
        var entries = DatabaseScopeSelection.Build(Databases, "postgres", null);

        Assert.All(entries, static entry => Assert.True(entry.IsChecked));
    }

    [Fact]
    public void WildcardPattern_ChecksAllDatabases()
    {
        var entries = DatabaseScopeSelection.Build(Databases, "postgres", "*:*");

        Assert.All(entries, static entry => Assert.True(entry.IsChecked));
    }

    [Fact]
    public void SubsetPattern_ChecksOnlyListedDatabases()
    {
        var entries = DatabaseScopeSelection.Build(Databases, "postgres", "datasurf_cmp,datasurf_probe");

        Assert.True(entries.Single(entry => entry.Name == "datasurf_cmp").IsChecked);
        Assert.True(entries.Single(entry => entry.Name == "datasurf_probe").IsChecked);
        Assert.False(entries.Single(entry => entry.Name == "postgres").IsChecked);
    }

    [Fact]
    public void DefaultDatabase_IsFlagged()
    {
        var entries = DatabaseScopeSelection.Build(Databases, "postgres", null);

        Assert.True(entries.Single(entry => entry.Name == "postgres").IsDefaultDatabase);
        Assert.DoesNotContain(entries, static entry => entry.Name != "postgres" && entry.IsDefaultDatabase);
    }

    [Fact]
    public void Serialize_AllChecked_ReturnsNull()
    {
        var entries = DatabaseScopeSelection.Build(Databases, "postgres", null);

        Assert.Null(DatabaseScopeSelection.Serialize(entries));
    }

    [Fact]
    public void Serialize_Subset_ReturnsCommaList()
    {
        var baseEntries = DatabaseScopeSelection.Build(Databases, "postgres", null);
        var entries = baseEntries
            .Select(entry => entry with { IsChecked = entry.Name != "postgres" })
            .ToArray();

        var pattern = DatabaseScopeSelection.Serialize(entries);

        Assert.NotNull(pattern);
        Assert.Equal("datasurf_cmp,datasurf_probe", pattern);
    }

    [Fact]
    public void Serialize_NoneChecked_ReturnsNull()
    {
        var entries = DatabaseScopeSelection.Build(Databases, "postgres", null)
            .Select(entry => entry with { IsChecked = false })
            .ToArray();

        Assert.Null(DatabaseScopeSelection.Serialize(entries));
    }
}
