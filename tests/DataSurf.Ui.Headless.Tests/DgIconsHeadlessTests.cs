using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Core;
using DataSurf.Desktop.Schema.Windows;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// DataGrip 原生图标重绘件的无头回归：五个图标都要落在 16×16 方框里、图层数对得上原始 SVG
/// （级别条 1 层、预览 3 层、绿三角 1 层、作用域 2 层），内省级别面板每一行都得真的带上图标。
/// </summary>
public sealed class DgIconsHeadlessTests
{
    [Fact]
    public async Task LevelGlyphs_Are16x16_AndCarryShapeLayers()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var levels = new[]
                {
                    IntrospectionLevel.Auto,
                    IntrospectionLevel.Level1,
                    IntrospectionLevel.Level2,
                    IntrospectionLevel.Level3,
                    IntrospectionLevel.Inherited,
                };

                var sizes = new List<(double Width, double Height)>();
                var layers = new List<int>();
                foreach (var level in levels)
                {
                    var icon = DgIcons.Level(level);
                    var window = Host(icon);
                    window.Measure(new Size(200, 200));
                    window.Arrange(new Rect(0, 0, 200, 200));
                    Dispatcher.UIThread.RunJobs();
                    sizes.Add((icon.Bounds.Width, icon.Bounds.Height));
                    layers.Add(((Canvas)icon).Children.Count);
                    window.Close();
                }

                return new { Sizes = sizes, Layers = layers };
            },
            CancellationToken.None);

        Assert.All(report.Sizes, size =>
        {
            Assert.Equal(16, size.Width);
            Assert.Equal(16, size.Height);
        });

        // 自动档是「外框 + 三个点」，1/2 级是「外框（+下半段）」，3 级是「整块」，继承档按 2 级压淡。
        Assert.Equal(new[] { 4, 1, 2, 1, 2 }, report.Layers);
    }

    [Fact]
    public async Task Preview_Dump_Scope_Swatch_HaveExpectedLayerCounts()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                return new
                {
                    Preview = ((Canvas)DgIcons.PreviewChanges()).Children.Count,
                    Dump = ((Canvas)DgIcons.DumpDialog()).Children.Count,
                    Import = ((Canvas)DgIcons.ScopeSwitch(toExport: false)).Children.Count,
                    Export = ((Canvas)DgIcons.ScopeSwitch(toExport: true)).Children.Count,
                    Swatch = SwatchFill(),
                };
            },
            CancellationToken.None);

        Assert.Equal(3, report.Preview);
        Assert.Equal(1, report.Dump);
        Assert.Equal(2, report.Import);
        Assert.Equal(2, report.Export);
        Assert.Equal(Color.Parse("#DB5C5C"), report.Swatch);
    }

    [Fact]
    public async Task IntrospectionPanel_RowsShowLevelIcons()
    {
        var canvases = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var panel = IntrospectionLevelPanel.ShowFor(null, IntrospectionLevel.Level2);
                panel.Measure(new Size(420, 420));
                panel.Arrange(new Rect(0, 0, 420, 420));
                Dispatcher.UIThread.RunJobs();
                var found = panel.GetVisualDescendants().OfType<Canvas>().Count();
                panel.Close();
                return found;
            },
            CancellationToken.None);

        Assert.Equal(5, canvases);
    }

    private static Color SwatchFill()
    {
        var icon = DgIcons.ColorSwatch(Color.Parse("#DB5C5C"));
        var rect = ((Canvas)icon).Children.OfType<Rectangle>().Single();
        return ((SolidColorBrush)rect.Fill!).Color;
    }

    private static Window Host(Control content) => new()
    {
        Width = 200,
        Height = 200,
        Content = content,
    };

    private static void EnsureTheme()
    {
        if (Application.Current is null)
        {
            return;
        }

        if (Application.Current.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
