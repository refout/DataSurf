using DataSurf.Core.Schema.Model;

namespace DataSurf.Core.Tests;

/// <summary>标记色键口径与传播解析：自有标记优先，未标记时按设置继承 schema 色。</summary>
public class ObjectTagKeysTests
{
    [Fact]
    public void OwnTagBeatsSchemaInheritance()
    {
        var tags = new Dictionary<string, string>
        {
            [ObjectTagKeys.ColorSchema("public")] = "#3574F0",
            [ObjectTagKeys.ColorObject("public", "t")] = "#DB5C5C",
        };

        Assert.Equal("#DB5C5C", ObjectTagKeys.ResolveColor(tags, "public", "t", propagateToSchema: true));
    }

    [Fact]
    public void InheritsSchemaColorWhenPropagateEnabled()
    {
        var tags = new Dictionary<string, string> { [ObjectTagKeys.ColorSchema("public")] = "#5FAF5F" };

        Assert.Equal("#5FAF5F", ObjectTagKeys.ResolveColor(tags, "public", "t", propagateToSchema: true));
    }

    [Fact]
    public void NoInheritanceWhenPropagateDisabled()
    {
        var tags = new Dictionary<string, string> { [ObjectTagKeys.ColorSchema("public")] = "#5FAF5F" };

        Assert.Null(ObjectTagKeys.ResolveColor(tags, "public", "t", propagateToSchema: false));
    }

    [Fact]
    public void SchemaKeyIsPrefixed()
    {
        Assert.Equal("@public", ObjectTagKeys.ColorSchema("public"));
    }
}
