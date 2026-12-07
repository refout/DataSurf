using DataSurf.Core.Schema.Usage;

namespace DataSurf.Core.Tests;

public sealed class SchemaUsageTests
{
    [Fact]
    public void BuildsRegclassWithQuotedIdentifiers()
    {
        var sql = SchemaUsage.FindingsSql("my schema", "a\"b");

        Assert.Contains("to_regclass('\"my schema\".\"a\"\"b\"')", sql, StringComparison.Ordinal);
        Assert.Contains("pg_rewrite", sql, StringComparison.Ordinal);
        Assert.Contains("pg_proc", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatsEmptyAndNonEmpty()
    {
        Assert.Contains("没有", SchemaUsage.Format(Array.Empty<(string, string)>()), StringComparison.Ordinal);

        var text = SchemaUsage.Format(new[] { ("view", "public.v_orders"), ("routine", "public.f_total") });
        Assert.Contains("2 处引用", text, StringComparison.Ordinal);
        Assert.Contains("视图  public.v_orders", text, StringComparison.Ordinal);
        Assert.Contains("函数/过程  public.f_total", text, StringComparison.Ordinal);
    }
}
