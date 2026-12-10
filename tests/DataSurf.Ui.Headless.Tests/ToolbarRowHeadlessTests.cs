using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Schema.Editor.Table;
using DataSurf.Desktop.Shell.Chrome;
using FluentIcons.Avalonia.Fluent;
using IoPath = System.IO.Path;
using System.Text.Json;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 编辑器上方工具条无头回归：整行固定 32px 高，数据源胶囊/事务键 24px 上下各 4px，
/// 左侧图标墨迹中心线与胶囊中心线对齐。测量结果写入 artifacts/toolbar-32/measure.json，
/// 供离屏示意绘制与 parity 取证使用。
/// 本类构造外壳，外壳构造会改写进程级静态口径，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class ToolbarRowHeadlessTests
{
    private const double RowHeight = 32;
    private const double ControlHeight = 24;
    private const double Tolerance = 0.5;

    [Fact]
    public async Task EditorToolbarRow_Is32AndContentCentered()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () => BuildShellMeasure(),
            CancellationToken.None);

        Assert.NotNull(report.Bar);
        Assert.Equal(RowHeight, report.BarHeight, Tolerance);
        Assert.Equal(ControlHeight, report.ChipHeight, Tolerance);

        // 上下留白差 ≤1px；胶囊与图标中心线差 ≤1px。
        Assert.True(Math.Abs(report.MarginTop - report.MarginBottom) <= 1,
            $"上下留白不对称：上 {report.MarginTop:F1}px、下 {report.MarginBottom:F1}px。");
        Assert.True(Math.Abs(report.ChipCenterY - report.IconCenterY) <= 1,
            $"胶囊与图标中心线偏差 {Math.Abs(report.ChipCenterY - report.IconCenterY):F1}px，超过 1px。");
    }

    [Fact]
    public async Task TableToolbarRow_Is32AndIconCentered()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () => BuildTableMeasure(),
            CancellationToken.None);

        Assert.NotNull(report.Row);
        Assert.Equal(RowHeight, report.RowHeight, Tolerance);
        Assert.True(Math.Abs(report.RowCenterY - report.IconCenterY) <= 1,
            $"表工具条图标中心线偏差 {Math.Abs(report.RowCenterY - report.IconCenterY):F1}px，超过 1px。");
    }

    /// <summary>把无头布局量到的工具条几何写入 artifacts/toolbar-32/measure.json，供离屏示意与 parity 取证。</summary>
    [Fact]
    public async Task WriteToolbarMeasure_ToArtifacts()
    {
        var shell = await HeadlessFixture.Session.Dispatch(() => BuildShellMeasure(), CancellationToken.None);
        var table = await HeadlessFixture.Session.Dispatch(() => BuildTableMeasure(), CancellationToken.None);

        var root = FindRepoRoot();
        var dir = IoPath.Combine(root, "artifacts", "toolbar-32");
        Directory.CreateDirectory(dir);

        var payload = new
        {
            shell = new
            {
                tabStripBottom = shell.TabStripBottom,
                barTop = shell.BarTop,
                barBottom = shell.BarBottom,
                barHeight = shell.BarHeight,
                chipTop = shell.ChipTop,
                chipBottom = shell.ChipBottom,
                chipHeight = shell.ChipHeight,
                iconCenterY = shell.IconCenterY,
                chipCenterY = shell.ChipCenterY,
                marginTop = shell.MarginTop,
                marginBottom = shell.MarginBottom,
                marginDiff = shell.MarginDiff,
                centerDiff = shell.CenterDiff,
                left = shell.LeftBox,
                right = shell.RightBox,
                leftChildren = shell.LeftChildren,
                rightChildren = shell.RightChildren,
            },
            table = new
            {
                rowHeight = table.RowHeight,
                rowCenterY = table.RowCenterY,
                iconCenterY = table.IconCenterY,
            },
            note = "headless 内建绘制模式不暴露可捕获帧；本文件几何由无头布局 Bounds 实测，示意图由 PIL 按本文件几何绘制，非真实像素栅格化。",
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(IoPath.Combine(dir, "measure.json"), json);
    }

    private static ShellMeasure BuildShellMeasure()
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

            var bar = window.EditorToolbarBarForTest;
            var chip = window.DatabaseChipForTest;
            var run = window.RunButtonForTest;
            var tabs = window.DocumentTabsForTest;
            if (bar is null || chip is null || run is null || tabs is null)
            {
                return ShellMeasure.Unavailable();
            }

            var barPos = bar.TranslatePoint(new Point(0, 0), window) ?? default;
            var chipPos = chip.TranslatePoint(new Point(0, 0), window) ?? default;
            var icon = run.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
            var iconCenter = ResolveIconCenter(icon, run, window);
            var tabsPos = tabs.TranslatePoint(new Point(0, 0), window) ?? default;

            var barTop = barPos.Y;
            var barBottom = barTop + bar.Bounds.Height;
            var chipTop = chipPos.Y;
            var chipBottom = chipTop + chip.Bounds.Height;
            var marginTop = chipTop - barTop;
            var marginBottom = barBottom - chipBottom;

            return new ShellMeasure(
                TabStripBottom: tabsPos.Y + tabs.Bounds.Height,
                BarTop: barTop,
                BarBottom: barBottom,
                BarHeight: bar.Bounds.Height,
                ChipTop: chipTop,
                ChipBottom: chipBottom,
                ChipHeight: chip.Bounds.Height,
                IconCenterY: iconCenter.Y,
                ChipCenterY: (chipTop + chipBottom) / 2,
                MarginTop: marginTop,
                MarginBottom: marginBottom,
                MarginDiff: Math.Abs(marginTop - marginBottom),
                CenterDiff: Math.Abs(((chipTop + chipBottom) / 2) - iconCenter.Y),
                LeftBox: Box(window.EditorToolbarLeftForTest, window),
                RightBox: Box(window.EditorToolbarRightForTest, window),
                LeftChildren: ChildBoxes(window.EditorToolbarLeftForTest, window),
                RightChildren: ChildBoxes(window.EditorToolbarRightForTest, window),
                Available: true,
                Bar: bar,
                Chip: chip,
                Run: run);
        }
        finally
        {
            window.Close();
        }
    }

    private static TableMeasure BuildTableMeasure()
    {
        EnsureTheme();
        var session = new ProbeSession();
        var document = new TableDocument(session, "public", "users", 500, null);
        try
        {
            var window = new Window { Content = document };
            window.Show();
            window.Measure(new Size(1200, 800));
            window.Arrange(new Rect(0, 0, 1200, 800));
            Dispatcher.UIThread.RunJobs();

            var row = document.ToolbarRowForTest;
            if (row is null)
            {
                return TableMeasure.Unavailable();
            }

            var refresh = document.RefreshButtonForTest;
            var icon = refresh.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
            var rowPos = row.TranslatePoint(new Point(0, 0), window) ?? default;
            var iconCenter = ResolveIconCenter(icon, refresh, window);

            return new TableMeasure(
                RowHeight: row.Bounds.Height,
                RowCenterY: rowPos.Y + row.Bounds.Height / 2,
                IconCenterY: iconCenter.Y,
                Available: true,
                Row: row);
        }
        finally
        {
            session.DisposeAsync();
        }
    }

    private static Rect? Box(Control? control, Visual to)
    {
        if (control is null)
        {
            return null;
        }

        var topLeft = control.TranslatePoint(new Point(0, 0), to) ?? default;
        return new Rect(topLeft.X, topLeft.Y, control.Bounds.Width, control.Bounds.Height);
    }

    private static IReadOnlyList<ChildBox> ChildBoxes(StackPanel? group, Visual to)
    {
        if (group is null)
        {
            return Array.Empty<ChildBox>();
        }

        var groupTopLeft = group.TranslatePoint(new Point(0, 0), to) ?? default;
        var children = new List<ChildBox>();
        var index = 0;
        foreach (var child in group.Children)
        {
            if (child is not Control control)
            {
                continue;
            }

            var topLeft = control.TranslatePoint(new Point(0, 0), to) ?? default;
            var hasText = control.GetVisualDescendants().OfType<TextBlock>().Any();
            children.Add(new ChildBox(
                Index: index++,
                Kind: hasText ? "text" : "icon",
                X: topLeft.X - groupTopLeft.X,
                Y: topLeft.Y - groupTopLeft.Y,
                Width: control.Bounds.Width,
                Height: control.Bounds.Height));
        }

        return children;
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    private static Point ResolveIconCenter(FluentIcon? icon, Button fallback, Visual to)
    {
        if (icon is null)
        {
            var topLeft = fallback.TranslatePoint(new Point(0, 0), to) ?? default;
            return new Point(topLeft.X + fallback.Bounds.Width / 2, topLeft.Y + fallback.Bounds.Height / 2);
        }

        var iconTopLeft = icon.TranslatePoint(new Point(0, 0), to) ?? default;
        return new Point(iconTopLeft.X + icon.Bounds.Width / 2, iconTopLeft.Y + icon.Bounds.Height / 2);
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

    private sealed class ProbeSession : IDbSession
    {
        public ProviderDescriptor Descriptor { get; } = new("postgres", "PostgreSQL", Capabilities.SchemaBrowse);

        public bool ReadOnly => false;

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(QueryResult.Empty(TimeSpan.Zero));

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
            string container,
            string objectName,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed record ChildBox(int Index, string Kind, double X, double Y, double Width, double Height);

    private sealed record ShellMeasure(
        double TabStripBottom,
        double BarTop,
        double BarBottom,
        double BarHeight,
        double ChipTop,
        double ChipBottom,
        double ChipHeight,
        double IconCenterY,
        double ChipCenterY,
        double MarginTop,
        double MarginBottom,
        double MarginDiff,
        double CenterDiff,
        Rect? LeftBox,
        Rect? RightBox,
        IReadOnlyList<ChildBox> LeftChildren,
        IReadOnlyList<ChildBox> RightChildren,
        bool Available,
        DockPanel? Bar,
        Button? Chip,
        Button? Run)
    {
        public static ShellMeasure Unavailable() => new(
            double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN,
            double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN,
            double.NaN, null, null, Array.Empty<ChildBox>(), Array.Empty<ChildBox>(), false, null, null, null);
    }

    private sealed record TableMeasure(
        double RowHeight,
        double RowCenterY,
        double IconCenterY,
        bool Available,
        DockPanel? Row)
    {
        public static TableMeasure Unavailable() => new(double.NaN, double.NaN, double.NaN, false, null);
    }
}
