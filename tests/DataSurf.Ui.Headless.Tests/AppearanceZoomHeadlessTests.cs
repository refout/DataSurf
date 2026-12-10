using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>外观页 IDE 缩放下拉：四档选项与顺序、选中值回写草稿。
/// 本类构造外壳，外壳构造会改写 ResultGridView/SchemaTree 进程级静态口径，
/// 挂进不并行的静态口径集合（见 <see cref="ShellWindowStaticStateCollection"/>）。</summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class AppearanceZoomHeadlessTests
{
    [Fact]
    public async Task ZoomDropdownListsFourLevelsInOrderAndWritesDraft()
    {
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }

                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    var dialog = window.OpenSettingsWindowForTest();
                    var combo = dialog.IdeZoomFieldForTest;
                    var items = combo!.ItemsSource?
                        .OfType<object>()
                        .Select(item => item?.ToString() ?? string.Empty)
                        .ToArray() ?? Array.Empty<string>();

                    var initialIndex = combo.SelectedIndex;
                    dialog.SetIdeZoomForTest(125);

                    return (Items: items, DraftZoom: dialog.DraftForTest.ZoomPercent, InitialIndex: initialIndex);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Equal(["100%", "125%", "150%", "200%"], snapshot.Items);
        Assert.Equal(0, snapshot.InitialIndex);
        Assert.Equal(125, snapshot.DraftZoom);
    }
}
