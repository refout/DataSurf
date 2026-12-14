using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Connections.Dialog;
using DataSurf.Desktop.Connections.Wizard;
using DataSurf.Desktop.Shell.Chrome;
using IoPath = System.IO.Path;
using System.Text.Json;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P2-1 §5 实测像素表 DataSurf 侧无头回读：真实构造弹窗 / 向导，Measure/Arrange 后读
/// Bounds / FontSize / MinWidth 等真实几何，把 §5 表里可在无头读到的项锁成断言。
/// 几何来自无头会话真实布局后的 Bounds，不只读控件声明值；DG 侧实测不在本套件采集
/// （本机无 DataGrip 桌面与输入注入通道）。
/// </summary>
public sealed class ParityMeasureHeadlessTests
{
    private const double Tolerance = 0.5;

    private static ConnectDialog CreateDialog()
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
        };
        return new ConnectDialog(providers, "postgres");
    }

    [Fact]
    public async Task PagerButtons_RealLayout_HeightIsThirtyTwo()
    {
        var heights = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                Dispatcher.UIThread.RunJobs();
                return dialog.NavForTest.ButtonsForTest.Select(button => button.Bounds.Height).ToArray();
            },
            CancellationToken.None);

        Assert.All(heights, height => Assert.Equal(32, height, Tolerance));
    }

    [Fact]
    public async Task PagerIcons_RealLayout_Are16By16()
    {
        var icons = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                Dispatcher.UIThread.RunJobs();
                var nav = dialog.NavForTest;
                return Enumerable.Range(0, nav.ButtonsForTest.Count)
                    .Select(i => nav.IconForTest(i))
                    .Select(icon => new { icon.Bounds.Width, icon.Bounds.Height })
                    .ToArray();
            },
            CancellationToken.None);

        Assert.All(icons, icon =>
        {
            Assert.Equal(16, icon.Width, Tolerance);
            Assert.Equal(16, icon.Height, Tolerance);
        });
    }

    [Fact]
    public async Task PagerIconToLabel_RealLayout_GapIsEight()
    {
        var gaps = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                Dispatcher.UIThread.RunJobs();
                var nav = dialog.NavForTest;
                return Enumerable.Range(0, nav.ButtonsForTest.Count)
                    .Select(i => nav.LabelForTest(i).Bounds.Left - nav.IconForTest(i).Bounds.Right)
                    .ToArray();
            },
            CancellationToken.None);

        Assert.All(gaps, gap => Assert.Equal(8, gap, Tolerance));
    }

    [Fact]
    public async Task PagerLabel_FontSizeIsTwelve()
    {
        var sizes = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                Dispatcher.UIThread.RunJobs();
                var nav = dialog.NavForTest;
                return Enumerable.Range(0, nav.ButtonsForTest.Count)
                    .Select(i => nav.LabelForTest(i).FontSize)
                    .ToArray();
            },
            CancellationToken.None);

        Assert.All(sizes, size => Assert.Equal(12, size, Tolerance));
    }

    [Fact]
    public async Task RailToolButtons_RealLayout_HeightIsTwentyEight()
    {
        var heights = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                Dispatcher.UIThread.RunJobs();
                return dialog.RailToolButtonsForTest.Select(button => button.Bounds.Height).ToArray();
            },
            CancellationToken.None);

        Assert.True(heights.Length >= 3);
        Assert.All(heights, height => Assert.Equal(28, height, Tolerance));
    }

    [Fact]
    public async Task RailToolButtons_RealLayout_GapIsFour()
    {
        var gaps = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                Dispatcher.UIThread.RunJobs();
                var buttons = dialog.RailToolButtonsForTest.OrderBy(button => button.Bounds.Left).ToArray();
                return buttons
                    .Zip(buttons.Skip(1), (left, right) => right.Bounds.Left - left.Bounds.Right)
                    .ToArray();
            },
            CancellationToken.None);

        Assert.True(gaps.Length >= 2);
        Assert.All(gaps, gap => Assert.Equal(4, gap, Tolerance));
    }

    [Fact]
    public async Task DraftRowBrandIcon_RealLayout_Are16By16()
    {
        var icons = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                Dispatcher.UIThread.RunJobs();
                var rows = dialog.DraftRowsForTest().Where(row => row.Tag is DataSourceDraft).ToArray();
                return rows
                    .Select(row => row.GetVisualDescendants().OfType<ShapePath>().FirstOrDefault())
                    .Select(icon => icon is null ? null : new { icon.Bounds.Width, icon.Bounds.Height })
                    .ToArray();
            },
            CancellationToken.None);

        Assert.True(icons.Length >= 1);
        Assert.All(icons, icon =>
        {
            Assert.NotNull(icon);
            Assert.Equal(16, icon!.Width, Tolerance);
            Assert.Equal(16, icon.Height, Tolerance);
        });
    }

    [Fact]
    public async Task WizardBrandIcon_RealLayout_Is16By16()
    {
        var icons = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                };
                var wizard = NewDataSourceWizard.ForTest(providers, Array.Empty<string>());
                wizard.Show();
                wizard.Measure(new Size(640, 520));
                wizard.Arrange(new Rect(0, 0, 640, 520));
                Dispatcher.UIThread.RunJobs();
                return wizard.GetVisualDescendants().OfType<ShapePath>()
                    .Select(icon => new { icon.Bounds.Width, icon.Bounds.Height })
                    .ToArray();
            },
            CancellationToken.None);

        Assert.True(icons.Length >= 1);
        Assert.All(icons, icon =>
        {
            Assert.Equal(16, icon.Width, Tolerance);
            Assert.Equal(16, icon.Height, Tolerance);
        });
    }

    [Fact]
    public async Task WizardFooterButtons_MinWidths_AreEightyEightAndNinetySix()
    {
        var buttons = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                };
                var wizard = NewDataSourceWizard.ForTest(providers, Array.Empty<string>());
                wizard.Show();
                wizard.Measure(new Size(640, 520));
                wizard.Arrange(new Rect(0, 0, 640, 520));
                Dispatcher.UIThread.RunJobs();
                return wizard.GetVisualDescendants().OfType<Button>()
                    .Select(button => new { button.Content, button.MinWidth })
                    .ToArray();
            },
            CancellationToken.None);

        var cancel = buttons.First(button => button.Content as string == "取消");
        var continueButton = buttons.First(button => button.Content as string == "继续");
        Assert.Equal(88, cancel.MinWidth, Tolerance);
        Assert.Equal(96, continueButton.MinWidth, Tolerance);
    }

    [Fact]
    public async Task ShellChrome_Measure_RealLayout()
    {
        var measure = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.Show();
                    window.Measure(new Size(1200, 800));
                    window.Arrange(new Rect(0, 0, 1200, 800));
                    Dispatcher.UIThread.RunJobs();

                    var mainBar = window.MainToolbarBorderForTest;
                    var statusBar = window.StatusBarBorderForTest;
                    var statusText = window.StatusTextBlockForTest;
                    var tabs = window.DocumentTabsForTest;
                    return new ShellChromeMeasure(
                        MainBarHeight: mainBar?.Bounds.Height,
                        MainBarWidth: mainBar?.Bounds.Width,
                        StatusBarHeight: statusBar?.Bounds.Height,
                        StatusTextFontSize: statusText?.FontSize,
                        TabStripHeight: tabs?.Bounds.Height,
                        TabStripWidth: tabs?.Bounds.Width);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.NotNull(measure.MainBarHeight);
        Assert.NotNull(measure.StatusBarHeight);
        Assert.NotNull(measure.StatusTextFontSize);
        Assert.NotNull(measure.TabStripHeight);

        // 主工具条 Border = 内条 34 + 1px 底边；实测总高 35。
        Assert.Equal(35, measure.MainBarHeight!.Value, Tolerance);
        Assert.Equal(25, measure.StatusBarHeight!.Value, Tolerance);
        Assert.Equal(12, measure.StatusTextFontSize!.Value, Tolerance);
        // 文档页签条：条目声明 MinHeight 28，加 1px 底边后实测 29。
        Assert.Equal(29, measure.TabStripHeight!.Value, Tolerance);

        var dir = IoPath.Combine(FindRepoRoot(), "artifacts", "ui-parity-measure");
        Directory.CreateDirectory(dir);
        File.WriteAllText(
            IoPath.Combine(dir, "shell-chrome-measure.json"),
            JsonSerializer.Serialize(measure, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(IoPath.Combine(dir.FullName, "src")) &&
                Directory.Exists(IoPath.Combine(dir.FullName, "tests")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("未找到仓库根目录（需同时包含 src/ 与 tests/）。");
    }

    private sealed record ShellChromeMeasure(
        double? MainBarHeight,
        double? MainBarWidth,
        double? StatusBarHeight,
        double? StatusTextFontSize,
        double? TabStripHeight,
        double? TabStripWidth);
}
