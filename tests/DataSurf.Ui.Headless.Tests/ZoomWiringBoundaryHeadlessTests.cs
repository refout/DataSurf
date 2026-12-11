using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Connections.Dialog;
using DataSurf.Desktop.Grid.View;
using DataSurf.Desktop.Schema.Tree;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 缩放作用域边界回归：ZoomPercent 只重排网格与结构树（数据区）；外壳与对话框字号固定，
/// 不挂 IDE 缩放槽。本批锁定「外壳固定 + 数据区按系数换算 + 切回 100% 复位」三条既有口径，
/// 防止后续误把缩放接到外壳控件。
/// </summary>
public sealed class ZoomWiringBoundaryHeadlessTests
{
    private static readonly ProviderDescriptor[] Providers =
    [
        new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
    ];

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    private static QueryResult SampleResult() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
        },
        new List<object?[]> { new object?[] { 1L, "x" } },
        1,
        TimeSpan.Zero,
        null);

    private static ResultGridView HostGridInWindow(Window window)
    {
        EnsureTheme();
        var grid = new ResultGridView();
        window.Content = grid;
        window.Show();
        window.Measure(new Size(800, 400));
        window.Arrange(new Rect(0, 0, 800, 400));
        Dispatcher.UIThread.RunJobs();
        grid.SetResult(SampleResult());
        return grid;
    }

    private static TreeSnapshot CaptureTree(SchemaTree tree)
    {
        var node = tree.DebugNodeForTest("users");
        var label = node.Header is Panel header
            ? header.Children.OfType<TextBlock>().FirstOrDefault()
            : null;
        return new TreeSnapshot(node.MinHeight, label?.FontSize ?? 0);
    }

    private static SchemaTree NewTree() =>
        new(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });

    private sealed record TreeSnapshot(double RowHeight, double LabelFontSize);

    private sealed record ShellSnapshot(
        double DialogCheckbox,
        double SettingsTitle,
        double SettingsDescription,
        double SettingsNavSearch);

    /// <summary>外壳（设置窗 + 连接弹窗）字号在 100% 与 150% 缩放槽下相等，且等于既有固定常量。</summary>
    [Fact]
    public async Task ShellControlsKeepFixedFontSizeAcrossZoom()
    {
        var session = HeadlessFixture.Session;
        var snapshot = await session.Dispatch(
            () =>
            {
                EnsureTheme();
                var folder = Path.Combine(Path.GetTempPath(), "ds-zoom-boundary-" + Guid.NewGuid().ToString("N")[..8]);
                var path = Path.Combine(folder, "ui.json");

                ResultGridView.ZoomPercent = 100;
                SchemaTree.ZoomPercent = 100;
                var dialog100 = new ConnectDialog(Providers, "postgres");
                dialog100.Show();
                dialog100.Measure(new Size(996, 639));
                dialog100.Arrange(new Rect(0, 0, 996, 639));

                var settings100 = UiSettings.Load(path);
                var settingsWindow100 = new SettingsWindow(settings100, () => { });
                settingsWindow100.Show();

                var shell100 = new ShellSnapshot(
                    dialog100.ReadOnlyCheckboxFontSizeForTest,
                    settingsWindow100.PageTitleFontSizeForTest,
                    settingsWindow100.PageDescriptionFontSizeForTest,
                    settingsWindow100.NavSearchFontSizeForTest);

                ResultGridView.ZoomPercent = 150;
                SchemaTree.ZoomPercent = 150;
                var dialog150 = new ConnectDialog(Providers, "postgres");
                dialog150.Show();
                dialog150.Measure(new Size(996, 639));
                dialog150.Arrange(new Rect(0, 0, 996, 639));

                var settings150 = UiSettings.Load(path);
                var settingsWindow150 = new SettingsWindow(settings150, () => { });
                settingsWindow150.Show();

                var shell150 = new ShellSnapshot(
                    dialog150.ReadOnlyCheckboxFontSizeForTest,
                    settingsWindow150.PageTitleFontSizeForTest,
                    settingsWindow150.PageDescriptionFontSizeForTest,
                    settingsWindow150.NavSearchFontSizeForTest);

                dialog100.Close();
                dialog150.Close();
                settingsWindow100.Close();
                settingsWindow150.Close();
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }

                return (Shell100: shell100, Shell150: shell150);
            },
            CancellationToken.None);

        // 外壳固定常量：只读连接复选框 12、页面标题 18、描述 12、导航搜索 12；两档必须相等。
        Assert.Equal(12.0, snapshot.Shell100.DialogCheckbox, 6);
        Assert.Equal(18.0, snapshot.Shell100.SettingsTitle, 6);
        Assert.Equal(12.0, snapshot.Shell100.SettingsDescription, 6);
        Assert.Equal(12.0, snapshot.Shell100.SettingsNavSearch, 6);
        Assert.Equal(snapshot.Shell100.DialogCheckbox, snapshot.Shell150.DialogCheckbox, 6);
        Assert.Equal(snapshot.Shell100.SettingsTitle, snapshot.Shell150.SettingsTitle, 6);
        Assert.Equal(snapshot.Shell100.SettingsDescription, snapshot.Shell150.SettingsDescription, 6);
        Assert.Equal(snapshot.Shell100.SettingsNavSearch, snapshot.Shell150.SettingsNavSearch, 6);
    }

    /// <summary>网格数据行高按系数换算：100%=28.0、125%=35.0 DIP。</summary>
    [Theory]
    [InlineData(100, 28.0)]
    [InlineData(125, 35.0)]
    public async Task GridRowHeightScalesByFactor(int percent, double rowHeight)
    {
        var session = HeadlessFixture.Session;
        var snapshot = await session.Dispatch(
            () =>
            {
                ResultGridView.ZoomPercent = percent;
                var window = new Window();
                var grid = HostGridInWindow(window);
                return grid.ParityRowHeightForTest;
            },
            CancellationToken.None);

        Assert.Equal(rowHeight, snapshot, 6);
    }

    /// <summary>结构树节点行高按系数换算：100%=24.0、125%=30.0 DIP。</summary>
    [Theory]
    [InlineData(100, 24.0)]
    [InlineData(125, 30.0)]
    public async Task TreeRowHeightScalesByFactor(int percent, double rowHeight)
    {
        var session = HeadlessFixture.Session;
        var snapshot = await session.Dispatch(
            () =>
            {
                SchemaTree.ZoomPercent = percent;
                return CaptureTree(NewTree());
            },
            CancellationToken.None);

        Assert.Equal(rowHeight, snapshot.RowHeight, 6);
    }

    /// <summary>缩放切回 100% 后，网格与树行高回到 100% 基线，不残留高档系数。</summary>
    [Fact]
    public async Task ZoomResetTo100RestoresBaseline()
    {
        var session = HeadlessFixture.Session;
        var snapshot = await session.Dispatch(
            () =>
            {
                ResultGridView.ZoomPercent = 100;
                var grid100 = HostGridInWindow(new Window());
                var grid100Row = grid100.ParityRowHeightForTest;

                ResultGridView.ZoomPercent = 125;
                var grid125 = HostGridInWindow(new Window());
                var grid125Row = grid125.ParityRowHeightForTest;

                ResultGridView.ZoomPercent = 100;
                var gridBack = HostGridInWindow(new Window());
                var gridBackRow = gridBack.ParityRowHeightForTest;

                SchemaTree.ZoomPercent = 100;
                var tree100 = CaptureTree(NewTree());
                SchemaTree.ZoomPercent = 125;
                var tree125 = CaptureTree(NewTree());
                SchemaTree.ZoomPercent = 100;
                var treeBack = CaptureTree(NewTree());

                return (
                    Grid100: grid100Row,
                    Grid125: grid125Row,
                    GridBack: gridBackRow,
                    Tree100: tree100.RowHeight,
                    Tree125: tree125.RowHeight,
                    TreeBack: treeBack.RowHeight);
            },
            CancellationToken.None);

        Assert.Equal(28.0, snapshot.Grid100, 6);
        Assert.Equal(35.0, snapshot.Grid125, 6);
        Assert.Equal(28.0, snapshot.GridBack, 6);
        Assert.Equal(24.0, snapshot.Tree100, 6);
        Assert.Equal(30.0, snapshot.Tree125, 6);
        Assert.Equal(24.0, snapshot.TreeBack, 6);
    }
}
