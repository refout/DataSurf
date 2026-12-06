using DataSurf.Core.Audit;
using DataSurf.Core.Safety;

namespace DataSurf.Core.Tests;

public sealed class AuditTests
{
    [Theory]
    [InlineData("update t set a = 1", true)]
    [InlineData("  DELETE FROM t", true)]
    [InlineData("insert into t values (1)", true)]
    [InlineData("select * from t", false)]
    [InlineData("with x as (select 1) select * from x", false)]
    public void WriteDetection(string sql, bool expected) =>
        Assert.Equal(expected, SqlRisk.IsWrite(sql));

    [Fact]
    public void BeginThenCompleteKeepsOnlyFinalState()
    {
        var folder = TempFolder();
        try
        {
            var store = new AuditStore(folder);
            var pending = store.Begin("write", "pg", "s1", "update t set a = 1", viaAgent: false);
            store.Complete(pending, 3, 12.5, "ok");

            var entries = store.Read();
            var entry = Assert.Single(entries);
            Assert.Equal("ok", entry.Status);
            Assert.Equal(3, entry.Affected);
            Assert.Equal("pg", entry.Connection);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void PendingWithoutResultReadsAsPending()
    {
        var folder = TempFolder();
        try
        {
            var store = new AuditStore(folder);
            store.Begin("write", "pg", "s1", "delete from t", viaAgent: true);

            var entry = Assert.Single(store.Read());
            Assert.Equal("pending", entry.Status);
            Assert.True(entry.ViaAgent);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void CsvEscapesQuotes()
    {
        var entry = new AuditEntry(
            "1",
            DateTimeOffset.UnixEpoch,
            "write",
            "pg",
            "me",
            "s1",
            "update t set a = 'x\"y'",
            1,
            1,
            "ok",
            false,
            null);

        var csv = AuditStore.ToCsv(new[] { entry });
        Assert.Contains("\"update t set a = 'x\"\"y'\"", csv, StringComparison.Ordinal);
    }

    private static string TempFolder() =>
        Path.Combine(Path.GetTempPath(), "datasurf-audit-" + Guid.NewGuid().ToString("N"));
}
