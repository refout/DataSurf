using DataSurf.Desktop.Shell;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 材质回退矩阵：Mica 仅 Win11 主窗；Win10 / 非 Windows / RDP / 高对比度 / 系统透明关闭一律回退纯色并带原因码。
/// </summary>
public sealed class MaterialSupportTests
{
    private static readonly MaterialSupport.Caps Win11 = new(IsWindows: true, WindowsBuild: 26300, IsRdp: false, HighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.Caps Win10 = new(IsWindows: true, WindowsBuild: 19045, IsRdp: false, HighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.Caps NonWindows = new(IsWindows: false, WindowsBuild: 0, IsRdp: false, HighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.Caps Rdp = new(IsWindows: true, WindowsBuild: 26300, IsRdp: true, HighContrast: false, TransparencyEnabled: true);
    private static readonly MaterialSupport.Caps HighContrast = new(IsWindows: true, WindowsBuild: 26300, IsRdp: false, HighContrast: true, TransparencyEnabled: true);
    private static readonly MaterialSupport.Caps TransparencyOff = new(IsWindows: true, WindowsBuild: 26300, IsRdp: false, HighContrast: false, TransparencyEnabled: false);

    [Fact]
    public void SolidRequestNeverFallsBack()
    {
        var (material, reason) = MaterialSupport.Resolve("solid", Win11);
        Assert.Equal("solid", material);
        Assert.Equal(string.Empty, reason);
    }

    [Fact]
    public void MicaIsSupportedOnWindows11()
    {
        var (material, reason) = MaterialSupport.Resolve("mica", Win11);
        Assert.Equal("mica", material);
        Assert.Equal(string.Empty, reason);
    }

    [Fact]
    public void MicaFallsBackToSolidOnWindows10()
    {
        var (material, reason) = MaterialSupport.Resolve("mica", Win10);
        Assert.Equal("solid", material);
        Assert.Equal("win10", reason);
    }

    [Fact]
    public void NonWindowsFallsBackToSolid()
    {
        var (material, reason) = MaterialSupport.Resolve("acrylic", NonWindows);
        Assert.Equal("solid", material);
        Assert.Equal("non-windows", reason);
    }

    [Fact]
    public void RdpFallsBackToSolid()
    {
        var (material, reason) = MaterialSupport.Resolve("mica", Rdp);
        Assert.Equal("solid", material);
        Assert.Equal("rdp", reason);
    }

    [Fact]
    public void HighContrastFallsBackToSolid()
    {
        var (material, reason) = MaterialSupport.Resolve("acrylic", HighContrast);
        Assert.Equal("solid", material);
        Assert.Equal("high-contrast", reason);
    }

    [Fact]
    public void TransparencyDisabledFallsBackToSolid()
    {
        var (material, reason) = MaterialSupport.Resolve("mica", TransparencyOff);
        Assert.Equal("solid", material);
        Assert.Equal("transparency-off", reason);
    }
}
