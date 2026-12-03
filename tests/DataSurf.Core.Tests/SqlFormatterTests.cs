using DataSurf.Core;
using Xunit;

namespace DataSurf.Core.Tests;

/// <summary>
/// 排版器只保证两件事：关键字定型、子句断行；字符串和引号标识符里的字符一个都不许变。
/// </summary>
public sealed class SqlFormatterTests
{
    [Fact]
    public void FormatsSingleLineSelectIntoClauses()
    {
        var formatted = SqlFormatter.Format("select id,name from users where id=1");

        Assert.Equal("SELECT id, name\nFROM users\nWHERE id = 1", formatted);
    }

    [Fact]
    public void KeepsStringLiteralsByteForByte()
    {
        const string sql = "select * from users where name = 'a  b  c' and note = 'SeLeCt  x'";
        var formatted = SqlFormatter.Format(sql);

        Assert.Contains("'a  b  c'", formatted, StringComparison.Ordinal);
        Assert.Contains("'SeLeCt  x'", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void KeepsQuotedIdentifiersAsIs()
    {
        var formatted = SqlFormatter.Format("select \"select\" from t");

        Assert.Contains("\"select\"", formatted, StringComparison.Ordinal);
        Assert.StartsWith("SELECT", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void SplitsStatementsOnSemicolon()
    {
        var formatted = SqlFormatter.Format("select 1;select 2;");

        var lines = formatted.Split('\n');
        Assert.Equal("SELECT 1;", lines[0]);
        Assert.Equal("SELECT 2;", lines[1]);
    }

    [Fact]
    public void LeavesCommentsIntact()
    {
        var formatted = SqlFormatter.Format("select 1 -- 这 是 注释\nfrom t");

        Assert.Contains("-- 这 是 注释", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyInputIsReturnedAsIs()
    {
        Assert.Equal("   ", SqlFormatter.Format("   "));
    }
}
