using DataSurf.Abstractions;
using DataSurf.Core.Editing;

namespace DataSurf.Core.Tests;

public sealed class UpdatePlannerTests
{
    private static ColumnInfo[] UsersColumns() =>
    [
        new("id", "bigint", false, 0, IsPrimaryKey: true, IsIdentity: true),
        new("name", "text", false, 1),
        new("status", "text", true, 2),
    ];

    [Fact]
    public void BuildsParameterizedUpdateWithPrimaryKey()
    {
        var planned = UpdatePlanner.Plan(
            "public",
            "users",
            UsersColumns(),
            new Dictionary<string, object?> { ["id"] = "1" },
            [new CellChange("name", "alice2"), new CellChange("status", null)]);

        Assert.Equal("update \"public\".\"users\" set \"name\" = @p1, \"status\" = @p2 where \"id\" = @p3", planned.Sql);
        Assert.Equal("alice2", planned.Parameters[0]);
        Assert.Null(planned.Parameters[1]);
        Assert.Equal(1L, planned.Parameters[2]);
    }

    [Fact]
    public void PositionalStyleUsesDollarPlaceholders()
    {
        var planned = UpdatePlanner.Plan(
            "public",
            "users",
            UsersColumns(),
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("name", "bob")],
            SqlParameterStyle.Positional);

        Assert.EndsWith("where \"id\" = $2", planned.Sql, StringComparison.Ordinal);
        Assert.Equal("$1", planned.Sql.Split("set ")[1].Split(' ')[2]);
    }

    [Fact]
    public void CompositeKeyIsFullyUsed()
    {
        ColumnInfo[] columns =
        [
            new("tenant", "text", false, 0, IsPrimaryKey: true),
            new("code", "text", false, 1, IsPrimaryKey: true),
            new("label", "text", true, 2),
        ];

        var planned = UpdatePlanner.Plan(
            "public",
            "items",
            columns,
            new Dictionary<string, object?> { ["tenant"] = "t1", ["code"] = "c1" },
            [new CellChange("label", "hello")]);

        Assert.Contains("where \"tenant\" = @p2 and \"code\" = @p3", planned.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsTableWithoutPrimaryKey()
    {
        ColumnInfo[] columns = [new ColumnInfo("name", "text", true, 0)];
        var error = Assert.Throws<ProviderException>(() => UpdatePlanner.Plan(
            "public",
            "logs",
            columns,
            new Dictionary<string, object?>(),
            [new CellChange("name", "x")]));

        Assert.Contains("没有主键", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsPrimaryKeyChange()
    {
        var error = Assert.Throws<ProviderException>(() => UpdatePlanner.Plan(
            "public",
            "users",
            UsersColumns(),
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("id", 2L)]));

        Assert.Contains("主键列不能就地修改", error.Message, StringComparison.Ordinal);
    }

    /// <summary>行版本列（rowversion/timestamp）属服务器生成列，不能进 UPDATE 的 SET。</summary>
    [Theory]
    [InlineData("rowversion")]
    [InlineData("timestamp")]
    public void RejectsServerManagedColumnFromSet(string typeName)
    {
        ColumnInfo[] columns =
        [
            new("id", "bigint", false, 0, IsPrimaryKey: true, IsIdentity: true),
            new("rv", typeName, false, 1, IsIdentity: true),
            new("note", "text", true, 2),
        ];

        var error = Assert.Throws<ProviderException>(() => UpdatePlanner.Plan(
            "dbo",
            "de_edge_con",
            columns,
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("rv", "0x01")]));

        Assert.Contains("数据库生成列不能就地修改", error.Message, StringComparison.Ordinal);
        Assert.Contains("rv", error.Message, StringComparison.Ordinal);
    }

    /// <summary>目录明确标记的生成/计算列不能进 UPDATE 的 SET，原因文案可读并带列名。</summary>
    [Fact]
    public void RejectsGeneratedColumnFromSet()
    {
        ColumnInfo[] columns =
        [
            new("id", "bigint", false, 0, IsPrimaryKey: true, IsIdentity: true),
            new("total", "numeric", false, 1, IsGenerated: true, GeneratedKind: GeneratedColumnKind.Stored),
            new("note", "text", true, 2),
        ];

        var error = Assert.Throws<ProviderException>(() => UpdatePlanner.Plan(
            "public",
            "orders",
            columns,
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("total", "99")]));

        // 文案走双 resx，断言与当前语言解耦；只校验拒绝原因里带回了列名。
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.Contains("total", error.Message, StringComparison.Ordinal);
    }

    /// <summary>生成状态未知（null）或确定不是生成列（false）不按生成列拦，避免把未知当已知。</summary>
    [Fact]
    public void DoesNotRejectColumnWithUnknownOrNonGeneratedStatus()
    {
        ColumnInfo[] columns =
        [
            new("id", "bigint", false, 0, IsPrimaryKey: true),
            new("unknown", "text", true, 1, IsGenerated: null),
            new("plain", "text", true, 2, IsGenerated: false),
        ];

        var planned = UpdatePlanner.Plan(
            "public",
            "items",
            columns,
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("unknown", "a"), new CellChange("plain", "b")]);

        Assert.Contains("\"unknown\"", planned.Sql, StringComparison.Ordinal);
        Assert.Contains("\"plain\"", planned.Sql, StringComparison.Ordinal);
    }

    /// <summary>编辑策略只在目录明确为生成列时判只读，未知状态不拦。</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public void PolicyFlagsOnlyKnownGenerated(bool? status, bool expectedBlocked)
    {
        var column = new ColumnInfo("x", "int", true, 0, IsGenerated: status);

        Assert.Equal(expectedBlocked, ColumnEditPolicy.IsReadOnlyGenerated(column));
    }

    [Fact]
    public void RejectsMissingKeyValueAndUnknownColumn()
    {
        Assert.Throws<ProviderException>(() => UpdatePlanner.Plan(
            "public",
            "users",
            UsersColumns(),
            new Dictionary<string, object?>(),
            [new CellChange("name", "x")]));

        Assert.Throws<ProviderException>(() => UpdatePlanner.Plan(
            "public",
            "users",
            UsersColumns(),
            new Dictionary<string, object?> { ["id"] = 1L },
            [new CellChange("nope", "x")]));
    }

    [Fact]
    public void CoercionFollowsColumnType()
    {
        var id = new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true);
        var flag = new ColumnInfo("is_active", "boolean", false, 1);
        var guid = new ColumnInfo("uid", "uuid", false, 2);

        Assert.Equal(42L, ValueCoercion.Coerce("42", id));
        Assert.Equal(true, ValueCoercion.Coerce("yes", flag));
        Assert.Equal(Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff"), ValueCoercion.Coerce("6f9619ff-8b86-d011-b42d-00c04fc964ff", guid));
        Assert.Null(ValueCoercion.Coerce("null", id));
        Assert.Equal("2026-12-03 10:00:00+08", ValueCoercion.Coerce("2026-12-03 10:00:00+08", new ColumnInfo("t", "timestamptz", true, 3)));
        Assert.Throws<ProviderException>(() => ValueCoercion.Coerce("maybe", flag));
    }
}
