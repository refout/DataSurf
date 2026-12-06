using DataSurf.Abstractions;
using DataSurf.Core.Sql;
using DataSurf.Desktop.Grid.View;
using DataSurf.Desktop.Grid.Export;
using DataSurf.Desktop.Grid.Actions;
using DataSurf.Desktop.Grid.Columns;
using DataSurf.Desktop.Grid.Filtering;

namespace DataSurf.Ui.Tests;

/// <summary>结果网格第四批：表达式方言解析、CSV 解析、加列 DDL、dump 引用与列跳过策略。</summary>
public class Grid4Tests
{
    [Theory]
    [InlineData("postgres", "NOW()")]
    [InlineData("mysql", "NOW()")]
    [InlineData("sqlserver", "GETDATE()")]
    public void NowExpressionResolvesPerDialect(string provider, string expected)
    {
        Assert.Equal(expected, SqlExpressionCellValue.Now.Resolve(SqlDialects.For(provider)));
    }

    [Fact]
    public void CurrentDateResolvesPerDialect()
    {
        Assert.Equal("CAST(GETDATE() AS DATE)", SqlExpressionCellValue.CurrentDate.Resolve(SqlDialects.For("sqlserver")));
        Assert.Equal("CURRENT_DATE", SqlExpressionCellValue.CurrentDate.Resolve(SqlDialects.For("postgres")));
    }

    [Fact]
    public void CsvParserHandlesQuotesAndEscapedQuote()
    {
        var rows = GridCsvParser.Parse("a,\"x,y\"\n1,\"it\"\"s\"", CsvImportOptions.Default);
        Assert.Equal(2, rows.Count);
        Assert.Equal("x,y", rows[0][1]);
        Assert.Equal("it\"s", rows[1][1]);
    }

    [Fact]
    public void AddColumnDdlQuotesPerDialect()
    {
        var pg = AddColumnDdlBuilder.Build(SqlDialect.Postgres, null, "probe", "note", "varchar(50)", false, string.Empty);
        Assert.Contains("ALTER TABLE \"probe\" ADD COLUMN \"note\" varchar(50);", pg);
        var ms = AddColumnDdlBuilder.Build(SqlDialect.SqlServer, null, "probe", "note", "varchar(50)", false, string.Empty);
        Assert.Contains("[probe] ADD [note]", ms);
    }

    [Fact]
    public void DumpBuildStatementsQuotePerDialect()
    {
        var result = new QueryResult(
            new[]
            {
                new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
                new ColumnInfo("name", "text", true, 1),
            },
            new List<object?[]> { new object?[] { 1L, "O'Brien" } },
            1,
            TimeSpan.Zero,
            null);

        var pg = GridDumpDialog.BuildStatements(result, new[] { 0 }, null, "demo", SqlDialect.Postgres, false, false)[0];
        Assert.Contains("\"demo\"", pg);
        var my = GridDumpDialog.BuildStatements(result, new[] { 0 }, null, "demo", SqlDialect.MySql, false, false)[0];
        Assert.Contains("`demo`", my);
        var ms = GridDumpDialog.BuildStatements(result, new[] { 0 }, null, "demo", SqlDialect.SqlServer, false, false)[0];
        Assert.Contains("[demo]", ms);
    }

    [Fact]
    public void SkipPolicyFlagsIdentityColumns()
    {
        var identity = new ColumnInfo("id", "int", false, 0, IsIdentity: true);
        Assert.True(ResultColumnOptionsWindow.ShouldSkip(identity, true, true));
        var normal = new ColumnInfo("name", "text", true, 1);
        Assert.False(ResultColumnOptionsWindow.ShouldSkip(normal, true, true));
    }
}
