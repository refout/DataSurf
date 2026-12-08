using Avalonia.Input;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings.Models;

namespace DataSurf.Ui.Tests;

/// <summary>IDE 缩放键位判定与目录登记：三档和弦命中、Ctrl+Alt+= 不绑定。</summary>
public sealed class IdeZoomBindingTests
{
    private const KeyModifiers AltShift = KeyModifiers.Alt | KeyModifiers.Shift;

    [Fact]
    public void IncreaseBindsAltShiftPlus()
    {
        Assert.Equal(IdeZoomAction.Increase, IdeZoomBinding.Match(Key.OemPlus, AltShift));
    }

    [Fact]
    public void DecreaseBindsAltShiftMinus()
    {
        Assert.Equal(IdeZoomAction.Decrease, IdeZoomBinding.Match(Key.OemMinus, AltShift));
    }

    [Fact]
    public void ResetBindsAltShiftZero()
    {
        Assert.Equal(IdeZoomAction.Reset, IdeZoomBinding.Match(Key.D0, AltShift));
    }

    [Fact]
    public void CtrlAltPlusIsNotBound()
    {
        // 实拍证明 Ctrl+Alt+= 在网格编辑器焦点下无效，目录与判定都不得绑定。
        Assert.Null(IdeZoomBinding.Match(Key.OemPlus, KeyModifiers.Control | KeyModifiers.Alt));
        Assert.Null(IdeZoomBinding.Match(Key.OemPlus, KeyModifiers.Control | AltShift));
    }

    [Fact]
    public void CatalogRegistersThreeIdeZoomActionsWithAltShiftChords()
    {
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        Assert.Equal("Alt+Shift+=", KeymapCatalog.Resolve("default", "view.zoom.in", overrides));
        Assert.Equal("Alt+Shift+-", KeymapCatalog.Resolve("default", "view.zoom.out", overrides));
        Assert.Equal("Alt+Shift+0", KeymapCatalog.Resolve("default", "view.zoom.reset", overrides));

        var registered = KeymapCatalog.Actions
            .Where(static a => a.Id.StartsWith("view.zoom.", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(3, registered.Length);
        Assert.All(registered, static a => Assert.Equal("Keymap Group General", a.Group));
    }
}
