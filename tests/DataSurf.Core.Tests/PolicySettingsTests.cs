using DataSurf.Core.Settings;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class PolicySettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-policy-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void LockedThemeOverridesSettings()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "policy.json"), "{\"locked\":{\"theme\":\"light\"}}");
        var settings = new UiSettings(Path.Combine(_folder, "ui.json")) { ThemeMode = "dark" };
        var applied = PolicySettings.Load(_folder).Apply(settings);
        Assert.Equal("light", settings.ThemeMode);
        Assert.Contains("主题", applied);
    }

    [Fact]
    public void MissingPolicyLocksNothing()
    {
        Directory.CreateDirectory(_folder);
        var settings = new UiSettings(Path.Combine(_folder, "ui.json")) { ThemeMode = "dark" };
        Assert.Empty(PolicySettings.Load(_folder).Apply(settings));
        Assert.Equal("dark", settings.ThemeMode);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
