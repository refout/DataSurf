using DataSurf.Core.Console;

namespace DataSurf.Core.Tests.Console;

/// <summary>重构预览：前后一致时标记未改动；有改动时切出被删 / 新增行，供预览窗与自检回读。</summary>
public sealed class RefactorPreviewTests
{
    [Fact]
    public void IdenticalResultReportsUnchanged()
    {
        const string sql = "select * from users where id = 1";
        var result = new RefactorResult(sql, new[] { "未在 FROM 后找到可提取的括号子查询" });

        var preview = RefactorPreview.Build(sql, result);

        Assert.False(preview.Changed);
        Assert.Empty(preview.RemovedLines);
        Assert.Empty(preview.AddedLines);
    }

    [Fact]
    public void ChangedResultSplitsRemovedAndAddedLines()
    {
        const string original = "select * from users";
        var result = new RefactorResult("SELECT id, name\nFROM users", new[] { "已展开星号" });

        var preview = RefactorPreview.Build(original, result);

        Assert.True(preview.Changed);
        Assert.Contains("select * from users", string.Join("\n", preview.RemovedLines), StringComparison.Ordinal);
        Assert.Contains("SELECT id, name", string.Join("\n", preview.AddedLines), StringComparison.Ordinal);
        Assert.Equal("已展开星号", preview.Notes[0]);
    }
}
