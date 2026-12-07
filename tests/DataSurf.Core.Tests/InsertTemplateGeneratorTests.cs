using DataSurf.Abstractions;
using DataSurf.Core.Schema.Ddl;

namespace DataSurf.Core.Tests;

public sealed class InsertTemplateGeneratorTests
{
    [Fact]
    public void SkipsIdentityAndKeepsColumnOrder()
    {
        var sql = InsertTemplateGenerator.Create(
            "public",
            "orders",
            new[]
            {
                new ColumnInfo("id", "bigint", false, 1, IsIdentity: true),
                new ColumnInfo("amount", "numeric(12,2)", false, 2),
                new ColumnInfo("note", "text", true, 3),
            });

        Assert.Equal(
            "insert into \"public\".\"orders\" (\"amount\", \"note\")\nvalues (0, null);",
            sql);
    }

    [Fact]
    public void ChoosesPlaceholderByType()
    {
        Assert.Equal("false", InsertTemplateGenerator.Placeholder("boolean"));
        Assert.Equal("now()", InsertTemplateGenerator.Placeholder("timestamp with time zone"));
        Assert.Equal("0", InsertTemplateGenerator.Placeholder("integer"));
        Assert.Equal("''", InsertTemplateGenerator.Placeholder("text"));
    }

    [Fact]
    public void RejectsAllIdentityColumns()
    {
        Assert.Throws<ArgumentException>(() => InsertTemplateGenerator.Create(
            "public",
            "t",
            new[] { new ColumnInfo("id", "bigint", false, 1, IsIdentity: true) }));
    }
}
