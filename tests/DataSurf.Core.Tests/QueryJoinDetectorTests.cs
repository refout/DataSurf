using DataSurf.Core.Sql;

namespace DataSurf.Core.Tests;

/// <summary>JOIN 子句词法识别：供「为 JOIN 查询启用编辑」与「提交 JOIN 更改前预览 DML」共用口径。</summary>
public sealed class QueryJoinDetectorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("select * from orders")]
    public void PlainQueryIsNotJoin(string? sql)
    {
        Assert.False(QueryJoinDetector.IsJoinQuery(sql));
    }

    [Theory]
    [InlineData("select * from orders o join customers c on c.id = o.customer_id")]
    [InlineData("SELECT * FROM orders LEFT JOIN customers ON customers.id = orders.customer_id")]
    [InlineData("select a.id, b.name from a inner join b on a.id = b.a_id")]
    public void JoinQueryIsDetectedRegardlessOfCase(string sql)
    {
        Assert.True(QueryJoinDetector.IsJoinQuery(sql));
    }
}
