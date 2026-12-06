namespace DataSurf.Core.Tests;

/// <summary>内省级别归一：Auto 落完整级别，Inherited 跟随数据源级默认，文本解析回退。</summary>
public sealed class IntrospectionLevelTests
{
    [Theory]
    [InlineData(IntrospectionLevel.Level1, IntrospectionLevel.Level1)]
    [InlineData(IntrospectionLevel.Level2, IntrospectionLevel.Level2)]
    [InlineData(IntrospectionLevel.Level3, IntrospectionLevel.Level3)]
    public void ConcreteLevelResolvesAsIs(IntrospectionLevel level, IntrospectionLevel expected)
    {
        Assert.Equal(expected, SchemaSnapshot.Resolve(level));
    }

    [Fact]
    public void AutoResolvesToLevel3()
    {
        Assert.Equal(IntrospectionLevel.Level3, SchemaSnapshot.Resolve(IntrospectionLevel.Auto));
    }

    [Fact]
    public void InheritedFollowsDataSourceDefault()
    {
        Assert.Equal(IntrospectionLevel.Level1, SchemaSnapshot.Resolve(IntrospectionLevel.Inherited, IntrospectionLevel.Level1));
        Assert.Equal(IntrospectionLevel.Level3, SchemaSnapshot.Resolve(IntrospectionLevel.Inherited, IntrospectionLevel.Level3));
        Assert.Equal(IntrospectionLevel.Level2, SchemaSnapshot.Resolve(IntrospectionLevel.Inherited));
    }

    [Theory]
    [InlineData("Level1", IntrospectionLevel.Level1)]
    [InlineData("level3", IntrospectionLevel.Level3)]
    [InlineData("bogus", IntrospectionLevel.Level2)]
    public void ParseLevelFallsBackForUnknown(string value, IntrospectionLevel expected)
    {
        Assert.Equal(expected, SchemaSnapshot.ParseLevel(value, IntrospectionLevel.Level2));
    }
}
