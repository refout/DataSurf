using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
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
}
