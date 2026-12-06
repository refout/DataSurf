using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Grid.Export;

namespace DataSurf.Ui.Tests;

/// <summary>B2：CSV 导出编码落字节、查询条件/排序构造的离线校验。</summary>
public sealed class GridP3Tests
{
    [Fact]
    public void Utf16EncodingWritesLittleEndianBom()
    {
        var encoding = ShellWindow.ResolveCsvEncoding("utf-16");

        Assert.Equal([0xFF, 0xFE], encoding.Preamble.ToArray());
    }

    [Fact]
    public void Utf8BomEncodingWritesUtf8Bom()
    {
        var encoding = ShellWindow.ResolveCsvEncoding("utf-8-bom");

        Assert.Equal([0xEF, 0xBB, 0xBF], encoding.Preamble.ToArray());
    }

    [Fact]
    public void DefaultEncodingIsUtf8WithoutBom()
    {
        var encoding = ShellWindow.ResolveCsvEncoding("utf-8");

        Assert.Empty(encoding.Preamble.ToArray());
    }

    [Fact]
    public void CsvOptionsApplySemicolonAndSingleQuote()
    {
        var options = new CsvExportOptions(";", "'", false, "utf-8", "crlf", "NULL");
        var csv = CsvExportOptions.Build(["a"], new[] { new[] { "x;y", "it's" } }, options);

        Assert.Contains(";", csv, StringComparison.Ordinal);
        Assert.Contains("'", csv, StringComparison.Ordinal);
        Assert.DoesNotContain(",", csv, StringComparison.Ordinal);
    }
}
