using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 常规页标签同行对齐、左栏列表行模板的无头回归：不依赖截图，直接读控件 Bounds 断言
/// 标签与控件同一行、控件左缘对齐、列表行高/铺满/字号/缩进。
/// </summary>
public sealed class ConnectDialogLayoutHeadlessTests
{
    private static ConnectDialog CreateDialog()
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
        };
        return new ConnectDialog(providers, "postgres");
    }

    private static IEnumerable<Control> WalkControls(Control root)
    {
        yield return root;
        var children = root switch
        {
            Panel panel => panel.Children.OfType<Control>(),
            ContentControl content => content.Content is Control c ? new[] { c } : Array.Empty<Control>(),
            Decorator decorator => decorator.Child is Control c ? new[] { c } : Array.Empty<Control>(),
            _ => Array.Empty<Control>(),
        };
        foreach (var child in children)
        {
            foreach (var descendant in WalkControls(child))
            {
                yield return descendant;
            }
        }
    }

    private sealed record LabeledField(string Label, TextBlock LabelBlock, Control Field);

    private static IReadOnlyList<LabeledField> CollectLabeledFields(Control page)
    {
        var result = new List<LabeledField>();
        foreach (var grid in WalkControls(page).OfType<Avalonia.Controls.Grid>())
        {
            var label = grid.Children
                .OfType<TextBlock>()
                .FirstOrDefault(child => Avalonia.Controls.Grid.GetColumn(child) == 0);
            var field = grid.Children
                .OfType<Control>()
                .FirstOrDefault(child => child is not TextBlock && Avalonia.Controls.Grid.GetColumn(child) == 1);
            if (label is not null && field is not null)
            {
                result.Add(new LabeledField(label.Text ?? string.Empty, label, field));
            }
        }

        return result;
    }

    [Fact]
    public async Task GeneralPage_LabelsSitInline_AndFieldsAlignToSameLeftEdge()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));

                var fields = CollectLabeledFields(dialog.GeneralPageForTest)
                    .Where(field => field.Field.Bounds.Width > 0)
                    .ToArray();

                var centerMismatch = fields
                    .Select(field => Math.Abs(field.LabelBlock.Bounds.Center.Y - field.Field.Bounds.Center.Y))
                    .Max();
                var labelOverField = fields
                    .Any(field => field.LabelBlock.Bounds.Right > field.Field.Bounds.Left + 1);
                var leftEdges = fields.Select(field => field.Field.Bounds.Left).ToArray();
                var leftSpread = leftEdges.Max() - leftEdges.Min();

                return new { Count = fields.Length, centerMismatch, labelOverField, leftSpread };
            },
            CancellationToken.None);

        Assert.True(report.Count >= 6, $"常规页同行字段不足：{report.Count}");
        Assert.True(report.centerMismatch <= 3, $"标签与控件 Y 中点错位 {report.centerMismatch:F1}px");
        Assert.False(report.labelOverField, "标签右缘越过控件左缘");
        Assert.True(report.leftSpread <= 2, $"控件左缘未对齐，离散 {report.leftSpread:F1}px");
    }

    [Fact]
    public async Task DraftRows_AreSingleLine_FullBleed_WithConsistentHeightAndFont()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));

                var rows = dialog.DraftRowsForTest()
                    .Where(row => row.Tag is DataSourceDraft)
                    .ToArray();

                var contentPanels = rows
                    .Select(row => WalkControls(row).OfType<DockPanel>()
                        .FirstOrDefault(p => p.LastChildFill))
                    .ToArray();
                var nameBlocks = rows
                    .Select(row => WalkControls(row).OfType<TextBlock>().FirstOrDefault())
                    .ToArray();

                return new
                {
                    RowCount = rows.Length,
                    MinHeight = rows.Select(row => row.Bounds.Height).DefaultIfEmpty(0).Min(),
                    LeftEdges = rows.Select(row => row.Bounds.X).ToArray(),
                    Alignments = rows.Select(row => row.HorizontalAlignment).ToArray(),
                    HasContentPanel = contentPanels.Select(p => p is not null).ToArray(),
                    Names = nameBlocks.Select(block => block?.Text ?? string.Empty).ToArray(),
                    FontSizes = nameBlocks.Select(block => block?.FontSize ?? 0).ToArray(),
                    ListPanelWidth = ConnectDialogParity.ListPanelWidth,
                    RailWidth = ConnectDialogParity.RailWidth,
                    LeftPaneWidth = ConnectDialogParity.LeftPaneWidth,
                };
            },
            CancellationToken.None);

        Assert.True(report.RowCount >= 1);
        Assert.True(report.MinHeight >= 24, $"行高不足：{report.MinHeight:F1}px");
        Assert.All(report.LeftEdges, x => Assert.Equal(0, x, 0.5));
        Assert.All(report.Alignments, a => Assert.Equal(HorizontalAlignment.Stretch, a));
        Assert.All(report.HasContentPanel, singleLine => Assert.True(singleLine));
        Assert.All(report.Names, name => Assert.False(string.IsNullOrWhiteSpace(name), "列表条目名称为空，空名应回退驱动名"));
        Assert.All(report.FontSizes, size => Assert.Equal(13, size));
        Assert.Equal(248, report.ListPanelWidth);
        Assert.Equal(45, report.RailWidth);
        Assert.Equal(293, report.LeftPaneWidth);
    }

    [Fact]
    public async Task ObjectFilter_ShowsEmptyPlaceholder_NotNull()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                return new { Placeholder = dialog.ObjectFilterFieldForTest.PlaceholderText };
            },
            CancellationToken.None);

        Assert.Equal("[]", report.Placeholder);
    }

    [Fact]
    public async Task OptionsPage_HasConnectionAndIntrospectionControls()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));

                var page = dialog.PageHostForTest(1);
                var combos = WalkControls(page).OfType<ComboBox>().Count();
                var checks = WalkControls(page).OfType<CheckBox>().Count();

                return new { combos, checks, startup = dialog.StartupScriptField != null };
            },
            CancellationToken.None);

        Assert.True(report.combos >= 7, $"选项页下拉不足：{report.combos}");
        Assert.True(report.checks >= 5, $"选项页勾选框不足：{report.checks}");
        Assert.True(report.startup);
    }

    [Fact]
    public async Task SelectedTabPill_ForegroundAndIconContrast_AreCompliant()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));

                var nav = dialog.NavForTest;
                nav.Select(0);
                var button = nav.ButtonsForTest[0];
                var bg = BrushColor(button.Background);
                var fg = BrushColor(button.Foreground);
                var iconFg = BrushColor(nav.IconForTest(0).Foreground);

                return new
                {
                    FgContrast = Contrast(bg, fg),
                    IconContrast = Contrast(bg, iconFg),
                };
            },
            CancellationToken.None);

        Assert.True(report.FgContrast >= 4.5, $"选中页签文字对比度 {report.FgContrast:F2} 不足 4.5:1");
        Assert.True(report.IconContrast >= 4.5, $"选中页签图标对比度 {report.IconContrast:F2} 不足 4.5:1");
    }

    [Fact]
    public async Task LabelColumn_MinWidth88_Gap15_AndFieldNotCovered()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));

                var fields = CollectLabeledFields(dialog.GeneralPageForTest)
                    .Where(field => field.Field.Bounds.Width > 0)
                    .ToArray();

                var minWidths = fields.Select(field => field.LabelBlock.MinWidth).ToArray();
                var gaps = fields.Select(field => field.Field.Bounds.Left - field.LabelBlock.Bounds.Right).ToArray();
                var overlaps = fields.Any(field => field.LabelBlock.Bounds.Right > field.Field.Bounds.Left + 1);
                return new { Count = fields.Length, minWidths, gaps, overlaps };
            },
            CancellationToken.None);

        Assert.True(report.Count >= 6, $"常规页同行字段不足：{report.Count}");
        Assert.All(report.minWidths, width => Assert.Equal(88, width, 0.5));
        Assert.All(report.gaps, gap => Assert.True(gap >= 14.5, $"标签与字段间距 {gap:F1}px 不足 15px"));
        Assert.False(report.overlaps, "标签右缘越过字段左缘，字段覆盖标签");
    }

    [Fact]
    public async Task Footer_HasSingleSeparator_LinkAbove_ButtonBarHeight28()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));

                var footer = dialog.FooterBorderForTest;
                var topBorders = WalkControls(footer).OfType<Border>()
                    .Where(border => border.BorderThickness.Top > 0)
                    .Count();

                var link = WalkControls(dialog).OfType<Button>()
                    .FirstOrDefault(button =>
                        button.Classes.Contains("dlg-link") &&
                        ButtonText(button) == "测试连接");

                var buttonHeights = dialog.FooterButtonsForTest
                    .Select(button => button.Bounds.Height)
                    .ToArray();

                // 详情三行不得内联展开：版本/当前用户/可写只能进弹窗。
                var inlineDetail = WalkControls(dialog.TestPanelForTest).OfType<TextBlock>()
                    .Select(block => block.Text)
                    .Where(text => text is "版本" or "当前用户" or "可写")
                    .ToArray();

                return new { topBorders, HasLink = link is not null, buttonHeights, inlineDetail };
            },
            CancellationToken.None);

        Assert.Equal(1, report.topBorders);
        Assert.True(report.HasLink, "未找到“测试连接”链接按钮");
        Assert.All(report.buttonHeights, height => Assert.Equal(28, height, 0.5));
        Assert.Empty(report.inlineDetail);
    }

    [Fact]
    public async Task GeneralPage_HasUrlExpandButton()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.Measure(new Size(996, 639));
                dialog.Arrange(new Rect(0, 0, 996, 639));
                return new { Button = dialog.UrlExpandButtonForTest != null };
            },
            CancellationToken.None);

        Assert.True(report.Button);
    }

    private static string? ButtonText(Button button) =>
        (button.Content as TextBlock)?.Text;

    private static Color BrushColor(IBrush? brush) =>
        brush is SolidColorBrush solid ? solid.Color : default;

    private static double RelativeLuminance(Color color)
    {
        static double Channel(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        var r = Channel(color.R / 255.0);
        var g = Channel(color.G / 255.0);
        var b = Channel(color.B / 255.0);
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    private static double Contrast(Color a, Color b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }
}
