using DataSurf.Desktop.Grid.Export;
using DataSurf.Desktop.Grid.Columns;

namespace DataSurf.Ui.Tests;

/// <summary>结果网格 P2：CSV 转义、克隆列快照、列语言/编码标记存取。</summary>
public sealed class GridP2Tests
{
    private static readonly CsvExportOptions Comma = CsvExportOptions.Default;

    [Fact]
    public void CommaBuilderQuotesCommaDoublesQuoteAndEscapesNewline()
    {
        var rows = new[]
        {
            new[] { "a,b" },
            new[] { "he said \"hi\"" },
            new[] { "line1\r\nline2" },
        };

        var csv = CsvExportOptions.Build(["col"], rows, Comma);

        var expected = "col\r\n\"a,b\"\r\n\"he said \"\"hi\"\"\"\r\n\"line1\r\nline2\"\r\n";
        Assert.Equal(expected, csv);
    }

    [Fact]
    public void SemicolonWithoutHeaderDropsHeaderLine()
    {
        var options = Comma with { Delimiter = ";", IncludeHeader = false };
        var rows = new[] { new[] { "x", "y" } };

        var csv = CsvExportOptions.Build(["a", "b"], rows, options);

        Assert.DoesNotContain("a;b", csv, StringComparison.Ordinal);
        Assert.Equal("x;y\r\n", csv);
    }

    [Fact]
    public void TabDelimiterAndLfLineEndingApply()
    {
        var options = Comma with { Delimiter = "\t", LineEnding = "lf", IncludeHeader = false };
        var rows = new[] { new[] { "a", "b" }, new[] { "c", "d" } };

        var csv = CsvExportOptions.Build(["a", "b"], rows, options);

        Assert.Equal("a\tb\nc\td\n", csv);
    }

    [Fact]
    public void NullTextReplacesNullFields()
    {
        var options = Comma with { NullText = "NULL", IncludeHeader = false };
        var rows = new[] { new[] { null!, "ok" } };

        var csv = CsvExportOptions.Build(["a"], rows, options);

        Assert.Equal("NULL,ok\r\n", csv);
    }

    [Fact]
    public void EmptyQuoteCharKeepsFieldRaw()
    {
        var options = Comma with { QuoteChar = string.Empty, IncludeHeader = false };
        var rows = new[] { new[] { "a,b" } };

        var csv = CsvExportOptions.Build(["a"], rows, options);

        Assert.Equal("a,b\r\n", csv);
    }

    [Fact]
    public void ColumnMarkerSetGetClearLanguageAndEncoding()
    {
        var markers = new ColumnMarkerMap();

        markers.SetLanguage(3, "json");
        markers.SetEncoding(3, "utf-16");

        Assert.Equal("json", markers.GetLanguage(3));
        Assert.Equal("utf-16", markers.GetEncoding(3));

        markers.SetLanguage(3, null);
        markers.SetEncoding(3, string.Empty);

        Assert.Equal(string.Empty, markers.GetLanguage(3));
        Assert.Equal(string.Empty, markers.GetEncoding(3));
    }

    [Fact]
    public void SnapshotCopiesSourceValuesAndAnnotatesSourceName()
    {
        var rows = new object?[][] { ["a", 1], ["b", 2] };

        var clone = CloneColumnModel.Snapshot(0, "name", rows);

        Assert.Equal(0, clone.SourceIndex);
        Assert.Equal("name", clone.SourceName);
        Assert.Equal("name 副本", clone.DisplayName);
        Assert.Equal(["a", "b"], clone.Values);
    }

    [Fact]
    public void SnapshotOutOfRangeColumnYieldsNull()
    {
        var rows = new object?[][] { ["a"], ["b"] };

        var clone = CloneColumnModel.Snapshot(9, "name", rows);

        Assert.Equal([null, null], clone.Values);
    }
}
