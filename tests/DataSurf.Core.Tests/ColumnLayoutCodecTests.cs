using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>列布局编码与 ui.json 落盘回读。</summary>
public class ColumnLayoutCodecTests
{
    [Fact]
    public void EmptyLayoutEncodesToEmptyString()
    {
        Assert.Equal(string.Empty, ColumnLayoutCodec.Encode(ColumnLayoutSnapshot.Empty));
        Assert.Equal(ColumnLayoutSnapshot.Empty, ColumnLayoutCodec.Decode(string.Empty));
    }

    [Fact]
    public void RoundTripKeepsHiddenOrderAndFreeze()
    {
        var layout = new ColumnLayoutSnapshot(
            ["secret", "note"],
            ["id", "name", "secret", "note"],
            true);

        var decoded = ColumnLayoutCodec.Decode(ColumnLayoutCodec.Encode(layout));

        Assert.Equal(["secret", "note"], decoded.Hidden);
        Assert.Equal(["id", "name", "secret", "note"], decoded.Order);
        Assert.True(decoded.FreezeFirst);
    }

    [Fact]
    public void ColumnNameWithSeparatorsSurvivesRoundTrip()
    {
        // 标识符允许带空格、引号与分隔符字符，编码不能把名字切错。
        var name = "weird\u001fname|quote\"";
        var layout = new ColumnLayoutSnapshot([name], [name], false);

        var decoded = ColumnLayoutCodec.Decode(ColumnLayoutCodec.Encode(layout));

        Assert.Equal([name], decoded.Hidden);
        Assert.Equal([name], decoded.Order);
    }

    [Fact]
    public void BrokenPayloadFallsBackToEmpty()
    {
        Assert.Equal(ColumnLayoutSnapshot.Empty, ColumnLayoutCodec.Decode("1|a|b"));
    }

    [Fact]
    public void TableLayoutsPersistAcrossReload()
    {
        var folder = Path.Combine(Path.GetTempPath(), "datasurf-layout-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "ui.json");
            var settings = UiSettings.Load(path);
            var layout = new ColumnLayoutSnapshot(["secret"], ["id", "name"], true);
            settings.TableColumnLayouts["local|public.demo_table"] = ColumnLayoutCodec.Encode(layout);
            settings.Save();

            var loaded = UiSettings.Load(path);
            var decoded = ColumnLayoutCodec.Decode(loaded.TableColumnLayouts["local|public.demo_table"]);

            Assert.Equal(["secret"], decoded.Hidden);
            Assert.Equal(["id", "name"], decoded.Order);
            Assert.True(decoded.FreezeFirst);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
