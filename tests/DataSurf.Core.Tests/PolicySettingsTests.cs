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

    [Fact]
    public void LockedTimeoutsAndLogLevelOverride()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(
            Path.Combine(_folder, "policy.json"),
            "{\"locked\":{\"connectTimeout\":\"30\",\"commandTimeout\":\"60\",\"logLevel\":\"warn\"}}");
        var settings = new UiSettings(Path.Combine(_folder, "ui.json"));
        var applied = PolicySettings.Load(_folder).Apply(settings);

        Assert.Equal(30, settings.ConnectTimeoutSeconds);
        Assert.Equal(60, settings.CommandTimeoutSeconds);
        Assert.Equal("warn", settings.LogLevel);
        Assert.Contains("连接超时", applied);
        Assert.Contains("命令超时", applied);
        Assert.Contains("日志级别", applied);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
