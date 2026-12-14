using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 数据源对话框交互态与选项页布局的无头回归：勾选联动禁用、图标/行/分段/链接悬停样式、
/// 长标签不被裁切、选项页滚动可抵达初始化脚本编辑区。不依赖截图，直接读控件属性与 Bounds 断言。
/// </summary>
public sealed class ConnectDialogStatesHeadlessTests
{
    private const double DialogWidth = 996;
    private const double DialogHeight = 639;

    private static ConnectDialog CreateDialog()
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
        };
        return new ConnectDialog(providers, "postgres");
    }

    private static void Arrange(ConnectDialog dialog)
    {
        dialog.InvalidateMeasure();
        dialog.InvalidateArrange();
        dialog.Measure(new Size(DialogWidth, DialogHeight));
        dialog.Arrange(new Rect(0, 0, DialogWidth, DialogHeight));
    }

    /// <summary>取按钮模板内的内容呈现器；悬停底色/前景由主题模板刷在 presenter 上。</summary>
    private static ContentPresenter? ContentPresenter(Button button) =>
        button.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault();

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停/按下视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudoClass(Control control, string pseudoClass)
    {
        var property = typeof(StyledElement).GetProperty(
            "PseudoClasses", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var pseudoClasses = property!.GetValue(control);
        var add = typeof(IPseudoClasses).GetMethod("Add")!;
        var remove = typeof(IPseudoClasses).GetMethod("Remove")!;
        remove.Invoke(pseudoClasses, new object[] { pseudoClass });
        add.Invoke(pseudoClasses, new object[] { pseudoClass });
    }

    [Fact]
    public async Task TimeoutBoxes_DisabledUntilChecked()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                var keepAlive = dialog.KeepAliveEnableBox;
                var keepAliveTimeout = dialog.KeepAliveTimeoutField;
                var autoClose = dialog.AutoCloseEnableBox;
                var autoCloseTimeout = dialog.AutoCloseTimeoutField;

                var initialKeepAliveEnabled = keepAliveTimeout.IsEnabled;
                var initialAutoCloseEnabled = autoCloseTimeout.IsEnabled;

                keepAlive.IsChecked = true;
                var keepAliveEnabledAfterCheck = keepAliveTimeout.IsEnabled;
                keepAlive.IsChecked = false;
                var keepAliveEnabledAfterUncheck = keepAliveTimeout.IsEnabled;

                autoClose.IsChecked = true;
                var autoCloseEnabledAfterCheck = autoCloseTimeout.IsEnabled;
                autoClose.IsChecked = false;
                var autoCloseEnabledAfterUncheck = autoCloseTimeout.IsEnabled;

                return new
                {
                    initialKeepAliveEnabled,
                    initialAutoCloseEnabled,
                    keepAliveEnabledAfterCheck,
                    keepAliveEnabledAfterUncheck,
                    autoCloseEnabledAfterCheck,
                    autoCloseEnabledAfterUncheck,
                };
            },
            CancellationToken.None);

        Assert.False(report.initialKeepAliveEnabled, "未勾选保活时超时时长框仍可编辑");
        Assert.False(report.initialAutoCloseEnabled, "未勾选自动断开时超时时长框仍可编辑");
        Assert.True(report.keepAliveEnabledAfterCheck, "勾选保活后时长框未启用");
        Assert.False(report.keepAliveEnabledAfterUncheck, "取消勾选保活后时长框未禁用");
        Assert.True(report.autoCloseEnabledAfterCheck, "勾选自动断开后时长框未启用");
        Assert.False(report.autoCloseEnabledAfterUncheck, "取消勾选自动断开后时长框未禁用");
    }

    [Fact]
    public async Task ToolbarIconButtons_Hover_ApplyRowHoverBackground()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                var buttons = dialog.RailToolButtonsForTest;
                var button = buttons[0];
                var normalBackground = ContentPresenter(button)?.Background;
                ForcePseudoClass(button, ":pointerover");
                var hoverBackground = ContentPresenter(button)?.Background;

                return new { Count = buttons.Count, normalBackground, hoverBackground };
            },
            CancellationToken.None);

        Assert.True(report.Count >= 3, "左栏工具条图标按钮不足");
        Assert.Equal(Brushes.Transparent, report.normalBackground);
        Assert.Equal(Palette.RowHover, report.hoverBackground);
    }

    [Fact]
    public async Task RailEntryButtons_Hover_ApplyRowHoverBackground()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                var entries = dialog.RailEntryButtonsForTest;
                var entry = entries.First();
                ForcePseudoClass(entry, ":pointerover");
                return new { Count = entries.Count, HoverBackground = ContentPresenter(entry)?.Background };
            },
            CancellationToken.None);

        Assert.True(report.Count >= 5, "侧栏图标轨入口按钮不足");
        Assert.Equal(Palette.RowHover, report.HoverBackground);
    }

    [Fact]
    public async Task DraftRow_Hover_ApplyRowHoverBackground_SelectedRowKeepsSelection()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.AddDraftForTest();
                Arrange(dialog);

                var rows = dialog.DraftRowsForTest().Where(row => row.Tag is DataSourceDraft).ToArray();
                var nonSelected = (Border)rows.First(row => !ReferenceEquals(row.Tag, dialog.SelectedDraftForTest));
                ForcePseudoClass(nonSelected, ":pointerover");
                var hoveredMatches = ReferenceEquals(nonSelected.Background, Palette.RowHover);

                var selected = (Border)rows.First(row => ReferenceEquals(row.Tag, dialog.SelectedDraftForTest));
                // 选中行保留本地选中底色，不被悬停浅底覆盖。
                var selectedKeepsSelection = selected.Background is SolidColorBrush selectedBrush
                    && !ReferenceEquals(selectedBrush, Palette.RowHover);

                return new
                {
                    RowCount = rows.Length,
                    hoveredMatches,
                    selectedKeepsSelection,
                };
            },
            CancellationToken.None);

        Assert.True(report.RowCount >= 2, "草稿条目行不足");
        Assert.True(report.hoveredMatches, "未选中行悬停未应用 RowHover 浅底");
        Assert.True(report.selectedKeepsSelection, "选中行底色被悬停浅底覆盖");
    }

    [Fact]
    public async Task SegmentedButton_Hover_ApplyRowHoverBackground()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                var buttons = dialog.SegmentedButtonsForTest;
                var other = buttons[1];
                ForcePseudoClass(other, ":pointerover");
                return new { Count = buttons.Count, HoverBackground = ContentPresenter(other)?.Background };
            },
            CancellationToken.None);

        Assert.True(report.Count >= 2, "分段按钮不足");
        Assert.Equal(Palette.RowHover, report.HoverBackground);
    }

    [Fact]
    public async Task UrlRow_HiddenInDefaultType_VisibleInUrlOnly()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);
                var hidden = dialog.UrlRowVisibleForTest;
                dialog.ShowUrlOnlyForTest();
                Arrange(dialog);
                return new { Hidden = hidden, Shown = dialog.UrlRowVisibleForTest };
            },
            CancellationToken.None);

        Assert.False(report.Hidden);
        Assert.True(report.Shown);
    }

    [Fact]
    public async Task LinkButton_Hover_ChangesForeground_AndUnderlines()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                var links = dialog.LinkButtonsForTest;
                var link = links[0];
                var normalForeground = ContentPresenter(link)?.Foreground;
                var text = link.Content as TextBlock;
                ForcePseudoClass(link, ":pointerover");
                var hoverForeground = ContentPresenter(link)?.Foreground;
                var hoverDecorations = text?.TextDecorations;

                return new
                {
                    Count = links.Count,
                    LinkMinWidth = link.MinWidth,
                    normalForeground,
                    hoverForeground,
                    hoverDecorations,
                };
            },
            CancellationToken.None);

        Assert.True(report.Count >= 1, "链接按钮不足");
        Assert.Equal(0, report.LinkMinWidth, 0.5);
        Assert.Equal(Palette.Accent, report.normalForeground);
        Assert.NotEqual(Palette.Accent, report.hoverForeground);
        Assert.Equal(Palette.TextStrong, report.hoverForeground);
        Assert.Equal(TextDecorations.Underline, report.hoverDecorations);
    }

    [Fact]
    public async Task StartupScriptLabel_NotTruncated_ByLabelColumn()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.ShowPageForTest(1);

                var row = dialog.StartupScriptRowForTest;
                var label = row?.Children
                    .OfType<TextBlock>()
                    .FirstOrDefault(block => Avalonia.Controls.Grid.GetColumn(block) == 0);
                label?.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

                return new
                {
                    HasLabel = label is not null,
                    LabelPreferredWidth = label?.DesiredSize.Width ?? 0,
                    LabelColumnWidth = dialog.StartupScriptLabelColumnWidthForTest,
                };
            },
            CancellationToken.None);

        Assert.True(report.HasLabel, "未找到初始化脚本标签");
        Assert.True(report.LabelPreferredWidth >= 40, $"标签 preferred 宽度被压缩：{report.LabelPreferredWidth:F1}px");
        Assert.True(report.LabelColumnWidth >= report.LabelPreferredWidth,
            $"标签列宽 {report.LabelColumnWidth:F1} 容纳不下标签 preferred 宽度 {report.LabelPreferredWidth:F1}px");
    }

    [Fact]
    public async Task OptionsPage_EditorLivesInScrollableContainer_WithMultilineHeight()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.ShowPageForTest(1);

                var scroll = dialog.OptionsPageForTest as ScrollViewer;
                var editor = dialog.StartupScriptField;
                var content = scroll?.Content as Panel;
                var contentContainsEditor = content?.GetVisualDescendants().Contains(editor) ?? false;

                return new
                {
                    HasScroll = scroll is not null,
                    EditorMinHeight = editor.MinHeight,
                    ContentContainsEditor = contentContainsEditor,
                };
            },
            CancellationToken.None);

        Assert.True(report.HasScroll, "选项页未挂接滚动容器");
        Assert.True(report.ContentContainsEditor, "初始化脚本编辑区不在选项页滚动内容内");
        Assert.True(report.EditorMinHeight >= 60, $"多行编辑区最小高度不足：{report.EditorMinHeight}px");
    }
}
