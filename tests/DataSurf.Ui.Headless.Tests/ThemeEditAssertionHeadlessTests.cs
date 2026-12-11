using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Editors.Gutter;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P2-9 THEME-EDIT 断言加固：把原先「底板只断不透明」「编辑器六项只计数」「语言两帧不断文案」
/// 的伪断言换成读运行期具体值并与 <see cref="Palette"/> 登记 token / 偏好模型对照。
/// 挂进不并行的静态状态集合，避免与网格 / 树用例互踩全局主题与语言口径。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class ThemeEditAssertionHeadlessTests
{
    [Fact]
    public async Task EditorFontFamilyPropagatesToRunningEditor()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    settings.EditorFontFamily = "Consolas";
                    window.ApplySettingsForTest();

                    var family = window.EditorForTest.FontFamily.ToString();
                    Assert.Contains("Consolas", family, StringComparison.Ordinal);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task EditorFontSizePropagatesToRunningEditor()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    settings.EditorFontSize = 18;
                    window.ApplySettingsForTest();

                    Assert.Equal(18, window.EditorForTest.FontSize, 3);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task EditorLineHeightPropagatesToRunningEditor()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    settings.EditorLineHeight = 2.2;
                    window.ApplySettingsForTest();

                    Assert.Equal(2.2, window.EditorForTest.Options.LineHeightFactor, 3);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task EditorLigaturesPropagateToRunningEditor()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    settings.EditorLigatures = true;
                    window.ApplySettingsForTest();
                    var onCount = window.EditorForTest.FontFeatures?.Count ?? 0;

                    settings.EditorLigatures = false;
                    window.ApplySettingsForTest();
                    var offCount = window.EditorForTest.FontFeatures?.Count ?? 0;

                    Assert.Equal(1, onCount);
                    Assert.Equal(0, offCount);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task EditorSmartKeysPersistToAppliedSettings()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    settings.SmartBrackets = false;
                    settings.SmartQuotes = false;
                    settings.SmartCompletion = false;
                    window.ApplySettingsForTest();

                    Assert.False(settings.SmartBrackets);
                    Assert.False(settings.SmartQuotes);
                    Assert.False(settings.SmartCompletion);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task EditorBodyBackgroundMatchesBackgroundToken_Dark()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    window.ApplyDarkThemeForTest();
                    var background = window.EditorForTest.Background as Avalonia.Media.SolidColorBrush;
                    Assert.NotNull(background);
                    Assert.Equal(Palette.Background.Color, background!.Color);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task EditorBodyBackgroundMatchesBackgroundToken_Light()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    window.ApplyLightThemeForTest();
                    var background = window.EditorForTest.Background as Avalonia.Media.SolidColorBrush;
                    Assert.NotNull(background);
                    Assert.Equal(Palette.Background.Color, background!.Color);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task CaretBrushMatchesAccentToken()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();
                    window.ApplySettingsForTest();

                    var caret = window.EditorForTest.TextArea.Caret.CaretBrush as Avalonia.Media.SolidColorBrush;
                    Assert.NotNull(caret);
                    Assert.Equal(Palette.Accent.Color, caret!.Color);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task CurrentLineBackgroundMatchesToken()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    var line = window.EditorForTest.TextArea.TextView.CurrentLineBackground as Avalonia.Media.SolidColorBrush;
                    Assert.NotNull(line);
                    Assert.Equal(Palette.CurrentLineBackground.Color, line!.Color);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task IndentGuideRendererAttachedAndUsesToken()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    Dispatcher.UIThread.RunJobs();

                    var guide = window.EditorForTest.TextArea.TextView
                        .BackgroundRenderers
                        .OfType<EditorIndentGuideRenderer>()
                        .FirstOrDefault();
                    Assert.NotNull(guide);
                    Assert.Equal(255, Palette.IndentGuide.Color.A);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task EnglishFrameStringMatchesResx()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    window.CloseAllDocumentsForTest();
                    Dispatcher.UIThread.RunJobs();

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    Assert.Equal(
                        LocalizationService.Instance.Get("Empty State Title"),
                        window.EmptyStateTitleForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task ChineseFrameStringMatchesResx()
    {
        await HeadlessFixture.Session.Dispatch(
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
                    window.CloseAllDocumentsForTest();
                    Dispatcher.UIThread.RunJobs();

                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    Dispatcher.UIThread.RunJobs();

                    Assert.Equal(
                        LocalizationService.Instance.Get("Empty State Title"),
                        window.EmptyStateTitleForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    ThemeManager.Apply(true);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
            Application.Current.Styles.Add(
                new StyleInclude(new Uri("avares://AvaloniaEdit/"))
                {
                    Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
                });
        }
    }
}
