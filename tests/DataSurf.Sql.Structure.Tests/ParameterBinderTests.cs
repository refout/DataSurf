using DataSurf.Abstractions;
using DataSurf.Sql.Structure;

namespace DataSurf.Sql.Structure.Tests;

public sealed class ParameterBinderTests
{
    [Fact]
    public void RewritesNamedAndQuestionMarks()
    {
        var plan = ParameterBinder.Plan(
            "select :name as n, ? as q",
            "postgres",
            new[]
            {
                new ParameterInput("name", "alice", false),
                new ParameterInput("1", "2", false),
            });

        Assert.Equal("select @p1 as n, @p2 as q", plan.Sql);
        Assert.Equal(new object?[] { "alice", 2L }, plan.Values);
        Assert.Equal(SqlParameterStyle.Named, plan.Style);
    }

    [Fact]
    public void RepeatedNameBindsOnce()
    {
        var plan = ParameterBinder.Plan(
            "select :a, :a",
            "postgres",
            new[] { new ParameterInput("a", "x", false) });

        Assert.Equal("select @p1, @p1", plan.Sql);
        Assert.Single(plan.Values);
    }

    [Fact]
    public void MissingParameterBlocksExecution()
    {
        var error = Assert.Throws<ProviderException>(() => ParameterBinder.Plan(
            "select :a, :b",
            "postgres",
            new[] { new ParameterInput("a", "1", false) }));

        Assert.Contains("b", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void QuestionMarkInStringIsNotAParameter()
    {
        Assert.Empty(ParameterBinder.Describe("select '?' as literal, 1"));
        Assert.Empty(ParameterBinder.Plan("select ':a?' as literal", "postgres", Array.Empty<ParameterInput>()).Values);
    }

    [Fact]
    public void NullInputBecomesNull()
    {
        var plan = ParameterBinder.Plan(
            "update t set a = :v",
            "postgres",
            new[] { new ParameterInput("v", "ignored", true) });

        Assert.Null(plan.Values[0]);
    }
}
