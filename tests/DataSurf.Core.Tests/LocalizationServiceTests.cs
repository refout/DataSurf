using DataSurf.Core.Localization;
using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>语言归一化、静态字典查询、伪本地化与偏好落盘往返。</summary>
[Collection(Results.GlobalLocalizationStateCollection.Name)]
public sealed class LocalizationServiceTests
{
    [Theory]
    [InlineData("en", Languages.EnUs)]
    [InlineData("en-US", Languages.EnUs)]
    [InlineData("zh", Languages.ZhCn)]
    [InlineData("zh-CN", Languages.ZhCn)]
    [InlineData("qps-ploc", Languages.Pseudo)]
    [InlineData(null, Languages.ZhCn)]
    [InlineData("bogus", Languages.ZhCn)]
    public void NormalizeMapsKnownAliases(string? input, string expected)
    {
        Assert.Equal(expected, Languages.Normalize(input));
    }

    [Fact]
    public void GetReturnsTranslationByLanguage()
    {
        var service = LocalizationService.Instance;
        service.Apply(Languages.ZhCn);
        Assert.Equal("文件", service.Get("File"));

        service.Apply(Languages.EnUs);
        Assert.Equal("File", service.Get("File"));

        service.Apply(Languages.ZhCn);
    }

    [Fact]
    public void GetMissingKeyReturnsKeyItself()
    {
        Assert.Equal("No.Such.Key", LocalizationService.Instance.Get("No.Such.Key"));
    }

    [Fact]
    public void ApplyRaisesChangedOnlyOnActualChange()
    {
        var service = LocalizationService.Instance;
        var calls = 0;
        service.Changed += (_, _) => calls++;

        service.Apply(service.CurrentLanguage);
        Assert.Equal(0, calls);

        service.Apply(Languages.EnUs);
        Assert.Equal(1, calls);

        service.Apply(Languages.ZhCn);
    }

    [Fact]
    public void PseudoLocalizerWrapsAndElongates()
    {
        LocalizationService.Instance.Apply(Languages.Pseudo);
        var result = LocalizationService.Instance.Get("File");
        Assert.StartsWith("[[", result);
        Assert.EndsWith("]]", result);
        Assert.True(result.Length >= Math.Ceiling("File".Length * 1.3));

        LocalizationService.Instance.Apply(Languages.ZhCn);
    }

    [Fact]
    public void SettingsRoundTripPersistsLanguage()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ds-i18n-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "ui.json");

        var settings = UiSettings.Load(path);
        settings.Language = Languages.EnUs;
        settings.Save();

        var reloaded = UiSettings.Load(path);
        Assert.Equal(Languages.EnUs, reloaded.Language);
        Directory.Delete(folder, true);
    }

    [Fact]
    public void SettingsRejectsUnknownLanguageAndFallsBack()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ds-i18n-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "ui.json");
        File.WriteAllText(path, "{\"language\":\"klingon\"}");

        var settings = UiSettings.Load(path);
        Assert.Equal(Languages.ZhCn, settings.Language);
        Directory.Delete(folder, true);
    }
}
