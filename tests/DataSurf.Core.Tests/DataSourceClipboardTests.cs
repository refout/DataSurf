using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public class DataSourceClipboardTests
{
    [Fact]
    public void Cut_TakeOnceClearsClipboard()
    {
        var item = new SavedConnection("c1", "剪切库", "postgres", "Host=localhost;Database=cut");
        DataSourceClipboard.Cut(item);

        Assert.True(DataSourceClipboard.HasItem);
        Assert.True(DataSourceClipboard.IsCut);
        Assert.Same(item, DataSourceClipboard.Take());
        Assert.False(DataSourceClipboard.HasItem);
        Assert.Null(DataSourceClipboard.Take());
    }

    [Fact]
    public void Copy_CanPasteRepeatedly()
    {
        var item = new SavedConnection("c1", "复制库", "mysql", "Server=localhost;Database=copy");
        DataSourceClipboard.Copy(item);

        Assert.False(DataSourceClipboard.IsCut);
        Assert.Same(item, DataSourceClipboard.Take());
        Assert.Same(item, DataSourceClipboard.Take());
        DataSourceClipboard.Clear();
        Assert.Null(DataSourceClipboard.Take());
    }
}
