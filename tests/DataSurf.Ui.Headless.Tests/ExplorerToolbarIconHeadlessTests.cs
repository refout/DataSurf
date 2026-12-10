using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using FluentIcons.Avalonia.Fluent;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 资源管理器工具条图标构成回归：数据源属性按钮只用单色 Database 字形，
/// 不叠右下角蓝色设置角标；入口含义由 ToolTip 表达。
/// 本类构造外壳，外壳构造会改写进程级静态口径，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class ExplorerToolbarIconHeadlessTests
{
    [Fact]
    public async Task PropertiesButton_HasSingleDatabaseGlyph_NoCornerBadge()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    var button = window.ExplorerToolbarButtonForTest("数据源属性");
                    if (button is null)
                    {
                        return (Found: false, SingleGlyph: false, CornerChildren: 0);
                    }

                    var content = button.Content;
                    var cornerChildren = content is Panel panel ? panel.Children.Count : 1;
                    return (Found: true, SingleGlyph: content is FluentIcon, CornerChildren: cornerChildren);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(report.Found, "应能按 ToolTip 定位到数据源属性按钮");
        Assert.True(report.SingleGlyph, "按钮内容应为单个单色字形，而不是叠角标的面板");
        Assert.Equal(1, report.CornerChildren);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
