namespace DataSurf.Sql.Structure.Tests;

public sealed class SqlFoldRegionsTests
{
    [Fact]
    public void ParenthesesBlockIsARegion()
    {
        var regions = SqlFoldRegions.Build("select (1 + 2) from t");

        Assert.Contains(regions, static r => r.Kind == "()");
    }

    [Fact]
    public void BeginEndBlockIsARegion()
    {
        var text = "begin\n    raise notice 'x';\nend;";
        var regions = SqlFoldRegions.Build(text);

        Assert.Contains(regions, static r => r.Kind == "begin");
    }

    [Fact]
    public void CaseEndBlockIsARegion()
    {
        var text = "select case when a then 1 else 2 end from t";
        var regions = SqlFoldRegions.Build(text);

        Assert.Contains(regions, static r => r.Kind == "case");
    }

    [Fact]
    public void WithStatementIsARegion()
    {
        var text = "with cte as (select id from users)\nselect * from cte;";
        var regions = SqlFoldRegions.Build(text);

        Assert.Contains(regions, static r => r.Kind == "with");
    }

    [Fact]
    public void EmptyTextHasNoRegions()
    {
        Assert.Empty(SqlFoldRegions.Build(string.Empty));
    }

    [Fact]
    public void RegionsAreOrderedByStart()
    {
        var text = "select (a), (b) from t";
        var regions = SqlFoldRegions.Build(text);

        Assert.Equal(regions.OrderBy(static r => r.Start), regions);
    }
}
