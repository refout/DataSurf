using System.IO.Compression;
using DataSurf.Abstractions;
using DataSurf.Core.Export;
using DataSurf.Core.Safety;

namespace DataSurf.Core.Tests;

/// <summary>导出格式与危险语句预检。这两块规则简单但容易写错，用具体样例钉住。</summary>
public sealed class ExportAndRiskTests
{
    private static QueryResult Sample() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 1),
            new ColumnInfo("name", "text", true, 2),
            new ColumnInfo("flag", "boolean", true, 3),
        },
        new object?[][]
        {
            new object?[] { 1L, "a,b", true },
            new object?[] { 2L, "say \"hi\"", null },
            new object?[] { 3L, null, false },
        },
        0,
        TimeSpan.FromMilliseconds(1),
        null);

    [Fact]
    public void ExcelWorkbookKeepsCellTypesAndHeader()
    {
        var bytes = ExcelResultWriter.ToBytes(Sample());
        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.NotNull(archive.GetEntry("[Content_Types].xml"));
        Assert.NotNull(archive.GetEntry("xl/workbook.xml"));
        Assert.NotNull(archive.GetEntry("xl/styles.xml"));
        var sheet = archive.GetEntry("xl/worksheets/sheet1.xml");
        Assert.NotNull(sheet);

        using var stream = sheet.Open();
        var document = System.Xml.Linq.XDocument.Load(stream);
        System.Xml.Linq.XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var cells = document.Descendants(ns + "c").ToList();
        Assert.Equal("id", cells[0].Value);
        Assert.Equal("inlineStr", cells[0].Attribute("t")?.Value);

        var idCell = cells.Single(cell => cell.Attribute("r")?.Value == "A2");
        Assert.Equal("1", idCell.Element(ns + "v")?.Value);

        var nameCell = cells.Single(cell => cell.Attribute("r")?.Value == "B2");
        Assert.Equal("a,b", nameCell.Value);

        var flagCell = cells.Single(cell => cell.Attribute("r")?.Value == "C2");
        Assert.Equal("b", flagCell.Attribute("t")?.Value);
        Assert.Equal("1", flagCell.Element(ns + "v")?.Value);
    }

    [Fact]
    public void CsvQuotesCommasQuotesAndNulls()
    {
        var csv = ResultWriter.ToCsv(Sample());
        var lines = csv.TrimEnd().Split('\n').Select(static line => line.TrimEnd('\r')).ToArray();
        Assert.Equal("id,name,flag", lines[0]);
        Assert.Equal("1,\"a,b\",true", lines[1]);
        Assert.Equal("2,\"say \"\"hi\"\"\",NULL", lines[2]);
        Assert.Equal("3,NULL,false", lines[3]);
    }

    [Fact]
    public void CsvDistinguishesNullEmptyStringAndZero()
    {
        var result = new QueryResult(
            new[]
            {
                new ColumnInfo("n", "text", true, 0),
                new ColumnInfo("e", "text", true, 1),
                new ColumnInfo("z", "int", true, 2),
            },
            new[] { new object?[] { null, string.Empty, 0 } },
            1,
            TimeSpan.Zero,
            null);

        var lines = ResultWriter.ToCsv(result).TrimEnd().Split('\n').Select(static line => line.TrimEnd('\r')).ToArray();
        // NULL 落成可识别占位符，空串仍是空字段，0 保留数字 0，三态可区分。
        Assert.Equal("n,e,z", lines[0]);
        Assert.Equal("NULL,,0", lines[1]);
    }

    [Fact]
    public void InsertStatementsAreReplayableLiterals()
    {
        var sql = ResultWriter.ToInsertStatements("public", "t", Sample());
        Assert.Contains("insert into \"public\".\"t\" (\"id\", \"name\", \"flag\") values", sql, StringComparison.Ordinal);
        Assert.Contains("(1, 'a,b', true)", sql, StringComparison.Ordinal);
        Assert.Contains("(2, 'say \"hi\"', null)", sql, StringComparison.Ordinal);
        Assert.Contains("(3, null, false)", sql, StringComparison.Ordinal);
        Assert.EndsWith(");" + Environment.NewLine, sql, StringComparison.Ordinal);
    }

    [Fact]
    public void JsonKeepsTypesAndNulls()
    {
        var json = ResultWriter.ToJson(Sample());
        Assert.Contains("\"name\": \"flag\"", json, StringComparison.Ordinal);
        Assert.Contains("\"type\": \"boolean\"", json, StringComparison.Ordinal);
        Assert.Contains("null", json, StringComparison.Ordinal);
        Assert.Contains("\"affected\": 0", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("select 1", StatementRisk.None)]
    [InlineData("delete from t where id = 1", StatementRisk.Guarded)]
    [InlineData("update t set a = 1 where id = 2", StatementRisk.Guarded)]
    [InlineData("delete from t", StatementRisk.Destructive)]
    [InlineData("update t set a = 1", StatementRisk.Destructive)]
    [InlineData("drop table t", StatementRisk.Destructive)]
    [InlineData("truncate t", StatementRisk.Destructive)]
    [InlineData("-- 注释\ndelete from t", StatementRisk.Destructive)]
    [InlineData("insert into t values (1)", StatementRisk.None)]
    public void ClassifiesStatements(string sql, StatementRisk expected) =>
        Assert.Equal(expected, SqlRisk.Classify(sql).Risk);

    [Fact]
    public async Task ProductionRejectsDangerousStatementWithoutFlag()
    {
        var pipeline = new DataSurf.Core.ExecutionPipeline("production");
        var session = new CapturingSession();
        await Assert.ThrowsAsync<ProviderException>(async () =>
            await pipeline.RunAsync(session, "delete from t", CancellationToken.None));
        Assert.Equal(0, session.Calls);

        var allow = new DataSurf.Core.ExecutionPipeline("production", allowDangerous: true);
        await allow.RunAsync(session, "delete from t", CancellationToken.None);
        Assert.Equal(1, session.Calls);
    }

    [Fact]
    public async Task NonProductionEnvironmentOnlyWarns()
    {
        var pipeline = new DataSurf.Core.ExecutionPipeline("test");
        var session = new CapturingSession();
        await pipeline.RunAsync(session, "delete from t", CancellationToken.None);
        Assert.Equal(1, session.Calls);
    }

    private sealed class CapturingSession : IDbSession
    {
        public int Calls { get; private set; }

        public ProviderDescriptor Descriptor { get; } = new("fake", "fake", Capabilities.Query);

        public bool ReadOnly => false;

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(QueryResult.Empty(TimeSpan.Zero));
        }

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(string container, string objectName, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
