using DataSurf.Core.Console;

namespace DataSurf.Core.Tests.Console;

/// <summary>
/// 格式化与词法级重构：关键字大写、缩进可配、去别名、子查询提 CTE、展开星号。
/// 重构只改词法形状，语义不变由真实库行数比对在自检环节复核。
/// </summary>
public sealed class SqlRefactorTests
{
    [Fact]
    public void FormatUppercasesKeywordsAndAppliesConfiguredIndent()
    {
        var formatted = SqlRefactor.Format("select id from users where id=1", new SqlFormatOptions(IndentSpaces: 2));

        var lines = formatted.Split('\n');
        Assert.Equal("SELECT id", lines[0]);
        Assert.Equal("  FROM users", lines[1]);
        Assert.Equal("  WHERE id = 1", lines[2]);
    }

    [Fact]
    public void RemoveAliasDropsBareTableAlias()
    {
        var result = SqlRefactor.RemoveAlias("select * from users u where u.id = 1");

        Assert.DoesNotContain("users u", result.Sql, StringComparison.Ordinal);
        Assert.Contains("FROM users", result.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(result.Notes);
    }

    [Fact]
    public void IntroduceAliasDelegatesToAliasPlanner()
    {
        var result = SqlRefactor.IntroduceAlias("select * from users where id = 1");

        Assert.NotEqual("select * from users where id = 1", result.Sql);
        Assert.NotEmpty(result.Notes);
    }

    [Fact]
    public void LiftSubqueryToCteRewritesFromDerivedTable()
    {
        const string sql = "select * from (select id, name from users) x where x.id > 1";

        var result = SqlRefactor.LiftSubqueryToCte(sql);

        Assert.StartsWith("WITH x AS (", result.Sql, StringComparison.Ordinal);
        Assert.Contains("FROM x", result.Sql, StringComparison.Ordinal);
        Assert.Contains("已提为 CTE", result.Notes[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ExpandStarReplacesStarWithColumnList()
    {
        var result = SqlRefactor.ExpandStar("select * from users", new[] { "id", "name" });

        Assert.Contains("id, name", result.Sql, StringComparison.Ordinal);
        Assert.Contains("FROM users", result.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("*", result.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ExpandStarKeepsStarWhenColumnListMissing()
    {
        var result = SqlRefactor.ExpandStar("select * from users", Array.Empty<string>());

        Assert.Contains("*", result.Sql, StringComparison.Ordinal);
        Assert.Contains("列清单", result.Notes[0], StringComparison.Ordinal);
    }

    [Fact]
    public void LiftSubqueryWithoutDerivedTableKeepsOriginal()
    {
        var result = SqlRefactor.LiftSubqueryToCte("select * from users where id = 1");

        Assert.Equal("select * from users where id = 1", result.Sql);
        Assert.Contains("未在 FROM 后找到", result.Notes[0], StringComparison.Ordinal);
    }
}
