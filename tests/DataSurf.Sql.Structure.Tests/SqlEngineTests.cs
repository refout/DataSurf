namespace DataSurf.Sql.Structure.Tests;

public sealed class SqlBracketsTests
{
    [Fact]
    public void PairsNestedBrackets()
    {
        const string text = "select coalesce(max(id), 0) from t";
        var pairs = SqlBrackets.Scan(text);

        Assert.Equal(2, pairs.Count);
        Assert.All(pairs, p => Assert.True(p.Close > p.Open));
    }

    [Fact]
    public void ReportsUnclosedAndExtra()
    {
        var unclosed = Assert.Single(SqlBrackets.Scan("select (1"));
        Assert.Equal(-1, unclosed.Close);

        var extra = Assert.Single(SqlBrackets.Scan("select 1)"));
        Assert.Equal(-1, extra.Open);
    }

    [Fact]
    public void BracketsInsideStringsAndCommentsAreIgnored()
    {
        var pairs = SqlBrackets.Scan("select '(' -- )\n, 1");
        Assert.Empty(pairs);
    }

    [Fact]
    public void AtFindsPairAroundCaret()
    {
        const string text = "select (1)";
        var pair = SqlBrackets.At(text, 7);

        Assert.NotNull(pair);
        Assert.Equal(7, pair!.Open);
        Assert.Equal(9, pair.Close);
    }
}

public sealed class SqlOutlineTests
{
    [Fact]
    public void DetectsKindsAndRanges()
    {
        const string text = "select 1;\n-- 中间注释\nupdate t set a = 1;";
        var items = SqlOutline.Build(text);

        // 只有注释的片段不算语句
        Assert.Equal(2, items.Count);
        Assert.Equal("SELECT", items[0].Kind);
        Assert.Equal("UPDATE", items[1].Kind);
        Assert.Equal(text.IndexOf("update", StringComparison.Ordinal), items[1].Start);
    }

    [Fact]
    public void PreviewCollapsesWhitespace()
    {
        var items = SqlOutline.Build("select\n   id,\n   name\nfrom users;");

        Assert.Single(items);
        Assert.Equal("select id, name from users", items[0].Preview);
    }

    [Fact]
    public void CteNamesHangUnderWithStatement()
    {
        const string text = "with recent as (select 1), older as (select 2)\nselect * from recent join older on true;";
        var items = SqlOutline.Build(text);

        var item = Assert.Single(items);
        Assert.Equal("WITH", item.Kind);
        Assert.NotNull(item.Ctes);
        Assert.Equal(new[] { "recent", "older" }, item.Ctes!.Select(cte => cte.Name));
        Assert.Equal(text.IndexOf("recent", StringComparison.Ordinal), item.Ctes[0].Start);
    }

    [Fact]
    public void DollarQuotedBodyIsNotSplitIntoStatements()
    {
        const string text = "create function f() returns int as $$\nselect 1;\nselect 2;\n$$ language sql;\nselect 3;";
        var items = SqlOutline.Build(text);

        Assert.Equal(2, items.Count);
        Assert.Equal("CREATE", items[0].Kind);
        Assert.Equal("SELECT", items[1].Kind);
    }
}

public sealed class SqlParametersTests
{
    [Fact]
    public void FindsPositionalParameters()
    {
        var parameters = SqlParameters.Scan("select * from t where a = $1 and b = $2");

        Assert.Equal(2, parameters.Count);
        Assert.All(parameters, p => Assert.Equal(SqlParameterStyle.Positional, p.Style));
        Assert.Equal("$1", parameters[0].Name);
    }

    [Fact]
    public void FindsNamedParameters()
    {
        var parameters = SqlParameters.Scan("select * from t where a = @id and b = :name");

        Assert.Equal(2, parameters.Count);
        Assert.Contains(parameters, p => p.Name == "@id");
        Assert.Contains(parameters, p => p.Name == "name" && p.Style == SqlParameterStyle.Named);
    }

    [Fact]
    public void CastOperatorIsNotAParameter()
    {
        var parameters = SqlParameters.Scan("select id::text from t");

        Assert.Empty(parameters);
    }

    [Fact]
    public void StringLiteralIsNotAParameter()
    {
        var parameters = SqlParameters.Scan("select ':name' as literal");

        Assert.Empty(parameters);
    }
}
