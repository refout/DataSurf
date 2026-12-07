using DataSurf.Core.Settings;
using DataSurf.Core.Schema.Model;

namespace DataSurf.Core.Tests;

/// <summary>配色方案导出 / 导入：跨设置实例还原标记色与规则。</summary>
public sealed class ColorSchemeShareTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-color-share-" + Guid.NewGuid().ToString("N"));

    public ColorSchemeShareTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void ExportThenImportRestoresTagsAndRules()
    {
        var source = UiSettings.Load(Path.Combine(_folder, "source.json"));
        source.ObjectColorTags["public/demo_customer"] = "#3574F0";
        source.ColorPropagateToSchema = true;
        source.ColorShareAcrossConnections = true;
        source.ColorRules.Add(new ColorRule("table", "demo_*", "#5FAF5F"));
        source.ColorRules.Add(new ColorRule("view", "*", "#E8863A"));

        var schemePath = Path.Combine(_folder, "scheme.dscheme");
        ColorSchemeShare.Export(source, schemePath);

        var target = UiSettings.Load(Path.Combine(_folder, "target.json"));
        var ruleCount = ColorSchemeShare.Import(target, schemePath);

        Assert.Equal(2, ruleCount);
        Assert.Equal("#3574F0", target.ObjectColorTags["public/demo_customer"]);
        Assert.True(target.ColorPropagateToSchema);
        Assert.True(target.ColorShareAcrossConnections);
        Assert.Equal(2, target.ColorRules.Count);
        Assert.Equal("demo_*", target.ColorRules[0].Pattern);
        Assert.Equal("#E8863A", target.ColorRules[1].Color);
    }
}
