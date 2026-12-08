using DataSurf.Core.Values;

namespace DataSurf.Core.Tests;

public sealed class ValueRulesTests
{
    [Theory]
    [InlineData("boolean", ValueShape.Boolean)]
    [InlineData("integer", ValueShape.Integer)]
    [InlineData("character varying(100)", ValueShape.Text)]
    [InlineData("timestamp with time zone", ValueShape.TimestampWithZone)]
    [InlineData("date", ValueShape.Date)]
    [InlineData("jsonb", ValueShape.Json)]
    [InlineData("bytea", ValueShape.Binary)]
    [InlineData("timetz", ValueShape.TimeWithZone)]
    [InlineData("time with time zone", ValueShape.TimeWithZone)]
    [InlineData("time", ValueShape.Timestamp)]
    public void ClassifyFollowsTypeName(string typeName, ValueShape expected) =>
        Assert.Equal(expected, ValueRules.Classify(typeName));

    [Fact]
    public void NullIsAlwaysAccepted()
    {
        Assert.Null(ValueRules.Validate("integer", "NULL"));
        Assert.Null(ValueRules.Validate("boolean", "null"));
    }

    [Fact]
    public void BadBooleanGivesExample()
    {
        var problem = ValueRules.Validate("boolean", "yes");
        Assert.NotNull(problem);
        Assert.Contains("true / false", problem);
    }

    [Fact]
    public void BadDateGivesExample()
    {
        var problem = ValueRules.Validate("date", "2026-13-40");
        Assert.NotNull(problem);
        Assert.Contains("yyyy-MM-dd", problem);
    }

    [Fact]
    public void UnknownTypeAcceptsAnyText()
    {
        Assert.Equal(ValueShape.Unknown, ValueRules.Classify("weird_type"));
        Assert.Null(ValueRules.Validate("weird_type", "随便写"));
    }

    [Fact]
    public void BinarySaysReplaceWholeValue()
    {
        var problem = ValueRules.Validate("bytea", "0x0f");
        Assert.NotNull(problem);
        Assert.Contains("整体替换", problem);
    }

    [Fact]
    public void TimeWithZoneRejectsInlineText()
    {
        Assert.Null(ValueRules.Validate("timetz", "NULL"));

        var problem = ValueRules.Validate("timetz", "09:30:00+08:00");

        Assert.NotNull(problem);
    }
}
