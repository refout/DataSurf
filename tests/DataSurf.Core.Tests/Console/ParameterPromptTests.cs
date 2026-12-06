using DataSurf.Sql.Structure;

namespace DataSurf.Core.Tests.Console;

/// <summary>
/// 参数化查询自检：<c>:name</c> 与 <c>@name</c> 两种占位符都要被识别，
/// 显式 NULL 绑成数据库空值，缺参时不执行。
/// </summary>
public sealed class ParameterPromptTests
{
    [Fact]
    public void ScansBothColonAndAtNamedPlaceholders()
    {
        const string sql = "select * from users where id = :id and name = @name";

        var keys = ParameterBinder.Describe(sql);

        Assert.Equal(new[] { "id", "name" }, keys);
    }

    [Fact]
    public void PlanBindsExplicitNullAsDatabaseNull()
    {
        const string sql = "update users set note = :note where id = 1";
        var inputs = new[] { new ParameterInput("note", null, IsNull: true) };

        var plan = ParameterBinder.Plan(sql, "postgres", inputs);

        Assert.Null(plan.Values[0]);
        Assert.Single(plan.Values);
    }

    [Fact]
    public void PlanConvertsNumericLiteralToNumber()
    {
        const string sql = "select * from users where id = :id";
        var inputs = new[] { new ParameterInput("id", "42", IsNull: false) };

        var plan = ParameterBinder.Plan(sql, "postgres", inputs);

        Assert.Equal(42L, plan.Values[0]);
    }

    [Fact]
    public void PlanThrowsWhenParameterMissing()
    {
        const string sql = "select * from users where id = :id and name = :name";

        var act = () => ParameterBinder.Plan(sql, "postgres", Array.Empty<ParameterInput>());

        var exception = Assert.Throws<DataSurf.Abstractions.ProviderException>(act);
        Assert.Contains("缺少参数", exception.Message, StringComparison.Ordinal);
    }
}
