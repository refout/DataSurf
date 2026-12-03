using DataSurf.Abstractions;
using DataSurf.Core.Schema;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class SchemaDiffTests
{
    private static ColumnInfo Column(string name, string type, bool nullable = true) =>
        new(name, type, nullable, 1);

    [Fact]
    public void AddColumnProducesAlterTable()
    {
        var statements = SchemaDiff.Build(
            "postgres",
            "public",
            "users",
            new[] { Column("id", "bigint", false) },
            new[] { new ColumnSpec("id", "bigint", false), new ColumnSpec("nick", "text", true) },
            Array.Empty<IndexInfo>(),
            Array.Empty<IndexSpec>());

        Assert.Single(statements);
        Assert.Equal("alter table \"public\".\"users\" add column \"nick\" text", statements[0]);
    }

    [Fact]
    public void DropAndTypeChangeAreOrdered()
    {
        var statements = SchemaDiff.Build(
            "postgres",
            "public",
            "t",
            new[] { Column("a", "int4"), Column("b", "text") },
            new[] { new ColumnSpec("a", "bigint", true), new ColumnSpec("b", "text", true, Drop: true) },
            Array.Empty<IndexInfo>(),
            Array.Empty<IndexSpec>());

        Assert.Equal(2, statements.Count);
        Assert.Contains("alter column \"a\" type bigint", statements[0]);
        Assert.Contains("drop column \"b\"", statements[1]);
    }

    [Fact]
    public void IndexesAreAddedAndDropped()
    {
        var statements = SchemaDiff.Build(
            "postgres",
            "public",
            "t",
            new[] { Column("a", "int4") },
            new[] { new ColumnSpec("a", "int4", true) },
            new[] { new IndexInfo("old_idx", new[] { "a" }, false, false) },
            new[] { new IndexSpec("new_idx", new[] { "a" }, true) });

        Assert.Contains("drop index \"public\".\"old_idx\"", statements);
        Assert.Contains("create unique index \"new_idx\" on \"public\".\"t\" (\"a\")", statements);
    }

    [Fact]
    public void NotNullColumnOnTableWithRowsIsRejected()
    {
        var error = Assert.Throws<ProviderException>(() => SchemaDiff.EnsureAddable(
            new[] { Column("id", "bigint", false) },
            new[] { new ColumnSpec("required", "text", false) },
            hasRows: true));
        Assert.Contains("默认值", error.Message);
    }

    [Fact]
    public void FingerprintChangesWhenColumnTypeChanges()
    {
        var before = SchemaDiff.Fingerprint(new[] { Column("a", "int4") }, Array.Empty<IndexInfo>());
        var after = SchemaDiff.Fingerprint(new[] { Column("a", "int8") }, Array.Empty<IndexInfo>());
        Assert.NotEqual(before, after);
    }
}
