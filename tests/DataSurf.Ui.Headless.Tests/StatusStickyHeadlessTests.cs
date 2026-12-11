using Avalonia;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P2-6 R1/R2 回归锁：失败状态粘住，不被异步就绪/刷新提示覆盖；成功执行可解除；
/// 输出日志失败行走 <see cref="Palette.Error"/> 前景，成功行保持原色。
/// </summary>
public sealed class StatusStickyHeadlessTests
{
    [Fact]
    public async Task FailureStatus_SetsErrorAndSticky()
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
                    const string failure = "失败：relation \"p26_no_such_table_xyz\" does not exist";
                    window.SetStatusErrorForTest(failure);
                    Dispatcher.UIThread.RunJobs();

                    return new Report(
                        window.StatusTextForTest,
                        window.StatusIsErrorForTest,
                        window.StatusErrorStickyForTest,
                        false,
                        default,
                        default);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Equal("失败：relation \"p26_no_such_table_xyz\" does not exist", report.StatusText);
        Assert.True(report.IsError);
        Assert.True(report.IsSticky);
    }

    [Fact]
    public async Task ReadyEvent_AfterFailure_DoesNotOverwriteStickyError()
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
                    const string failure = "失败：invalid input syntax for type integer: \"abc\"";
                    window.SetStatusErrorForTest(failure);

                    // 模拟失败后紧接一次异步就绪/刷新提示（会话载入完成、元数据快照落格等）。
                    window.SetStatusReadyForTest("已连接 · 打字即检查，输入字母或点号自动补全");
                    Dispatcher.UIThread.RunJobs();

                    return new Report(
                        window.StatusTextForTest,
                        window.StatusIsErrorForTest,
                        window.StatusErrorStickyForTest,
                        false,
                        default,
                        default);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Equal("失败：invalid input syntax for type integer: \"abc\"", report.StatusText);
        Assert.True(report.IsError);
        Assert.True(report.IsSticky);
    }

    [Fact]
    public async Task SuccessfulExecution_ClearsStickyError()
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
                    window.SetStatusErrorForTest("失败：relation \"p26_no_such_table_xyz\" does not exist");

                    // 下一次主动执行成功：粘滞解除，状态回到成功/就绪文本。
                    window.SetStatusSuccessForTest("执行完成 · 12.3 ms");
                    Dispatcher.UIThread.RunJobs();

                    return new Report(
                        window.StatusTextForTest,
                        window.StatusIsErrorForTest,
                        window.StatusErrorStickyForTest,
                        false,
                        default,
                        default);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Equal("执行完成 · 12.3 ms", report.StatusText);
        Assert.False(report.IsError);
        Assert.False(report.IsSticky);
    }

    [Fact]
    public async Task FailureRow_UsesErrorBrush_KeepsOriginalMessage()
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
                    window.AppendOutputForTest("失败：invalid input syntax for type integer: \"abc\"");
                    Dispatcher.UIThread.RunJobs();

                    var brush = window.LastOutputBrushForTest as SolidColorBrush;
                    var darkError = brush?.Color ?? default;
                    var usesError = ReferenceEquals(window.LastOutputBrushForTest, Palette.Error);

                    // 切浅色主题，失败行仍应跟随 Error 前景（浅 #C0392B）。
                    Palette.Apply(false);
                    window.AppendOutputForTest("失败：invalid input syntax for type integer: \"abc\"");
                    Dispatcher.UIThread.RunJobs();
                    var lightBrush = window.LastOutputBrushForTest as SolidColorBrush;
                    var lightError = lightBrush?.Color ?? default;
                    Palette.Apply(true);

                    return new Report(
                        window.LastOutputTextForTest,
                        false,
                        false,
                        usesError,
                        darkError,
                        lightError);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Contains("invalid input syntax for type integer: \"abc\"", report.StatusText);
        Assert.True(report.LastBrushIsError);

        // 深色变体：Error 前景实测 #DB5C5C = (219, 92, 92)。
        Assert.Equal((byte)219, report.DarkError.R);
        Assert.Equal((byte)92, report.DarkError.G);
        Assert.Equal((byte)92, report.DarkError.B);

        // 浅色变体：Error 前景实测 #C0392B = (192, 57, 43)。
        Assert.Equal((byte)192, report.LightError.R);
        Assert.Equal((byte)57, report.LightError.G);
        Assert.Equal((byte)43, report.LightError.B);
    }

    [Fact]
    public async Task SuccessRow_KeepsMutedBrush()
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
                    window.AppendOutputForTest("执行完成 · 12.3 ms");
                    Dispatcher.UIThread.RunJobs();

                    var usesError = ReferenceEquals(window.LastOutputBrushForTest, Palette.Error);
                    return new Report(
                        window.LastOutputTextForTest,
                        false,
                        false,
                        usesError,
                        default,
                        default);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Contains("执行完成 · 12.3 ms", report.StatusText);
        Assert.False(report.LastBrushIsError);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    private sealed record Report(
        string StatusText,
        bool IsError,
        bool IsSticky,
        bool LastBrushIsError,
        Color DarkError,
        Color LightError);
}
