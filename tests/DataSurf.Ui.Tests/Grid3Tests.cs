using DataSurf.Desktop.Grid.Actions;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Tests;

/// <summary>结果网格第三批：链接/本地路径提取、NOW 表达式标记。</summary>
public sealed class Grid3Tests
{
    [Fact]
    public void ExtractUrlStripsTrailingPunctuation()
    {
        var found = GridLinkMatcher.TryExtractUrl("see https://example.com/a?b=1, ok", out var url);

        Assert.True(found);
        Assert.Equal("https://example.com/a?b=1", url);
    }

    [Fact]
    public void ExtractUrlRejectsPlainText()
    {
        Assert.False(GridLinkMatcher.TryExtractUrl("alpha, beta", out _));
    }

    [Fact]
    public void ExtractLocalPathAcceptsExistingFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "ds-grid3-test.txt");
        File.WriteAllText(path, "probe");

        try
        {
            var found = GridLinkMatcher.TryExtractLocalPath('"' + path + '"', out var actual);
            Assert.True(found);
            Assert.Equal(path, actual);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ExtractLocalPathRejectsRelativePath()
    {
        Assert.False(GridLinkMatcher.TryExtractLocalPath("relative/note.txt", out _));
    }

    [Fact]
    public void NowExpressionCarriesRawSqlAndRendersIt()
    {
        Assert.Equal("NOW()", SqlExpressionCellValue.Now.RawSql);
        Assert.Equal("NOW()", SqlExpressionCellValue.Now.ToString());
    }
}
