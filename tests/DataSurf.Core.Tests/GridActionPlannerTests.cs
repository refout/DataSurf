using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using Xunit;

namespace DataSurf.Core.Tests;

/// <summary>
/// 结果网格“置 NULL / 置默认值”预览链路依赖的 planner 方言口径：
/// 标识符转义、空 schema 省略、NULL 走参数而不是拼进 SQL。
/// </summary>
public sealed class GridActionPlannerTests
{
    private static ColumnInfo[] UsersColumns() =>
    [
        new("id", "bigint", false, 0, IsPrimaryKey: true, IsIdentity: true),
        new("name", "text", false, 1),
    ];

    [Fact]
    public void NullChangeGoesThroughParameterNotInlineSql()
    {
        var planned = UpdatePlanner.Plan(
            "public",
            "users",
            UsersColumns(),
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("name", null)]);

        Assert.DoesNotContain("NULL", planned.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("update \"public\".\"users\" set \"name\" = @p1 where \"id\" = @p2", planned.Sql);
        Assert.Null(planned.Parameters[0]);
    }

    [Fact]
    public void QuoteEscapesEmbeddedDoubleQuotes()
    {
        Assert.Equal("\"a\"\"b\"", UpdatePlanner.Quote("a\"b"));
    }

    [Fact]
    public void QualifiedOmitsSchemaWhenEmpty()
    {
        Assert.Equal("\"users\"", UpdatePlanner.Qualified(string.Empty, "users"));
        Assert.Equal("\"public\".\"users\"", UpdatePlanner.Qualified("public", "users"));
    }

    [Fact]
    public void MixedDefaultAndNormalChangeMergesSqlWithoutBindingDefault()
    {
        var planned = UpdatePlanner.PlanWithDefaults(
            "public",
            "users",
            UsersColumns(),
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("name", "alice2")],
            ["status"]);

        Assert.Equal(
            "update \"public\".\"users\" set \"name\" = @p1, \"status\" = DEFAULT where \"id\" = @p2",
            planned.Sql);
        Assert.Equal("alice2", planned.Parameters[0]);
        Assert.Equal(1L, planned.Parameters[1]);
        Assert.Equal(2, planned.Parameters.Count);
    }

    [Fact]
    public void DefaultAssignmentUsesQuotedColumnAndStandardKeyword()
    {
        // 与 ShellWindow 预览拼接保持一致：列名走 Quote，DEFAULT 为标准 SQL 关键字，不绑定参数。
        var assignment = UpdatePlanner.Quote("name") + " = DEFAULT";
        Assert.Equal("\"name\" = DEFAULT", assignment);
    }
}
