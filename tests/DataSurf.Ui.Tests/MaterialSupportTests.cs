using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 材质回退矩阵：用户选择（system / solid / mica / acrylic）× 平台（Win11 / Win10 / Linux / macOS）
/// × RDP × 高对比度 × 透明效果，断言解析结果与原因码。
/// 原因码：PLATFORM_NOT_WIN11 / RDP_SESSION / HIGH_CONTRAST / TRANSPARENCY_OFF；空串表示未回退。
/// </summary>
public sealed class MaterialSupportTests
{
    private static readonly MaterialSupport.PlatformSnapshot Win11 =
        new(IsWindows: true, IsMac: false, IsLinux: false, WindowsBuild: 26300, IsRdp: false, IsHighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.PlatformSnapshot Win10 =
        new(IsWindows: true, IsMac: false, IsLinux: false, WindowsBuild: 19045, IsRdp: false, IsHighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.PlatformSnapshot Linux =
        new(IsWindows: false, IsMac: false, IsLinux: true, WindowsBuild: 0, IsRdp: false, IsHighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.PlatformSnapshot MacOs =
        new(IsWindows: false, IsMac: true, IsLinux: false, WindowsBuild: 0, IsRdp: false, IsHighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.PlatformSnapshot Win11Rdp =
        Win11 with { IsRdp = true };
    private static readonly MaterialSupport.PlatformSnapshot Win11HighContrast =
        Win11 with { IsHighContrast = true };
    private static readonly MaterialSupport.PlatformSnapshot Win11TransparencyOff =
        Win11 with { TransparencyEnabled = false };

    [Theory]
    [InlineData("system", "mica")]
    [InlineData("mica", "mica")]
    [InlineData("acrylic", "acrylic")]
    [InlineData("solid", "solid")]
    public void ResolvesOnSupportedWindows11(string choice, string expected)
    {
        var (resolved, reason) = MaterialSupport.Resolve(choice, Win11);
        Assert.Equal(expected, resolved);
        Assert.Equal(string.Empty, reason);
    }

    [Theory]
    [InlineData("system")]
    [InlineData("mica")]
    [InlineData("acrylic")]
    public void Windows10FallsBackToPlatformNotWin11(string choice)
    {
        var (material, reason) = MaterialSupport.Resolve(choice, Win10);
        Assert.Equal("solid", material);
        Assert.Equal("PLATFORM_NOT_WIN11", reason);
    }

    [Theory]
    [InlineData("system")]
    [InlineData("mica")]
    [InlineData("acrylic")]
    public void LinuxFallsBackToPlatformNotWin11(string choice)
    {
        var (material, reason) = MaterialSupport.Resolve(choice, Linux);
        Assert.Equal("solid", material);
        Assert.Equal("PLATFORM_NOT_WIN11", reason);
    }

    [Theory]
    [InlineData("system")]
    [InlineData("mica")]
    [InlineData("acrylic")]
    public void MacOsFallsBackToPlatformNotWin11(string choice)
    {
        var (material, reason) = MaterialSupport.Resolve(choice, MacOs);
        Assert.Equal("solid", material);
        Assert.Equal("PLATFORM_NOT_WIN11", reason);
    }

    [Theory]
    [InlineData("system", "RDP_SESSION")]
    [InlineData("mica", "RDP_SESSION")]
    [InlineData("acrylic", "RDP_SESSION")]
    [InlineData("system", "HIGH_CONTRAST")]
    [InlineData("mica", "HIGH_CONTRAST")]
    [InlineData("acrylic", "HIGH_CONTRAST")]
    [InlineData("system", "TRANSPARENCY_OFF")]
    [InlineData("mica", "TRANSPARENCY_OFF")]
    [InlineData("acrylic", "TRANSPARENCY_OFF")]
    public void GuardedSessionFallsBackWithReason(string choice, string reason)
    {
        var snapshot = reason switch
        {
            "RDP_SESSION" => Win11Rdp,
            "HIGH_CONTRAST" => Win11HighContrast,
            _ => Win11TransparencyOff,
        };
        var (material, resolvedReason) = MaterialSupport.Resolve(choice, snapshot);
        Assert.Equal("solid", material);
        Assert.Equal(reason, resolvedReason);
    }

    [Fact]
    public void SolidRequestNeverFallsBackOnAnyPlatform()
    {
        foreach (var snapshot in new[] { Win11, Win10, Linux, MacOs, Win11Rdp, Win11HighContrast, Win11TransparencyOff })
        {
            var (material, reason) = MaterialSupport.Resolve("solid", snapshot);
            Assert.Equal("solid", material);
            Assert.Equal(string.Empty, reason);
        }
    }

    [Fact]
    public void UnknownChoiceNormalizesToSolidWithoutReason()
    {
        var (material, reason) = MaterialSupport.Resolve("neon", Win11);
        Assert.Equal("solid", material);
        Assert.Equal(string.Empty, reason);
    }
}
