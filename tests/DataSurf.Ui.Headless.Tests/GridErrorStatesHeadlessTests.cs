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
/// P2-6 第三批回归锁：MySQL / SQL Server / SQLite 网格执行错误，驱动原文必须进模型，
/// 失败行走 <see cref="Palette.Error"/> 前景（浅 #C0392B / 深 #DB5C5C）；不允许只断非空。
/// 消息取自 artifacts/error-states 实测帧（messages.txt），断言只在内存模型上回读，不连探针库。
/// </summary>
public sealed class GridErrorStatesHeadlessTests
{
    [Fact]
    public async Task MysqlMissingTable_UsesErrorBrush_KeepsMessage()
    {
        const string message = "Table 'datasurf_probe.p26_no_such_table_xyz' doesn't exist";
        var report = await RunFailureAsync(message);

        Assert.Contains(message, report.Text);
        Assert.True(report.BrushIsError);
        Assert.Equal((byte)192, report.LightError.R);
        Assert.Equal((byte)57, report.LightError.G);
        Assert.Equal((byte)43, report.LightError.B);
        Assert.Equal((byte)219, report.DarkError.R);
        Assert.Equal((byte)92, report.DarkError.G);
        Assert.Equal((byte)92, report.DarkError.B);
    }

    [Fact]
    public async Task MysqlSyntaxError_UsesErrorBrush_KeepsMessage()
    {
        const string message = "You have an error in your SQL syntax; check the manual that corresponds to your MySQL server version for the right syntax to use near '' at line 1";
        var report = await RunFailureAsync(message);

        Assert.Contains("You have an error in your SQL syntax", report.Text);
        Assert.True(report.BrushIsError);
        Assert.Equal((byte)219, report.DarkError.R);
        Assert.Equal((byte)92, report.DarkError.G);
        Assert.Equal((byte)92, report.DarkError.B);
    }

    [Fact]
    public async Task SqlServerInvalidObject_UsesErrorBrush_KeepsMessage()
    {
        const string message = "Invalid object name 'p26_no_such_table_xyz'.";
        var report = await RunFailureAsync(message);

        Assert.Contains(message, report.Text);
        Assert.True(report.BrushIsError);
        Assert.Equal((byte)192, report.LightError.R);
        Assert.Equal((byte)57, report.LightError.G);
        Assert.Equal((byte)43, report.LightError.B);
    }

    [Fact]
    public async Task SqlServerCastFailure_UsesErrorBrush_KeepsMessage()
    {
        const string message = "Conversion failed when converting the varchar value 'abc' to data type int.";
        var report = await RunFailureAsync(message);

        Assert.Contains(message, report.Text);
        Assert.True(report.BrushIsError);
        Assert.Equal((byte)219, report.DarkError.R);
        Assert.Equal((byte)92, report.DarkError.G);
        Assert.Equal((byte)92, report.DarkError.B);
    }

    [Fact]
    public async Task SqliteNoSuchTable_UsesErrorBrush_KeepsMessage()
    {
        const string message = "SQLite Error 1: 'no such table: p26_no_such_table_xyz'.";
        var report = await RunFailureAsync(message);

        Assert.Contains(message, report.Text);
        Assert.True(report.BrushIsError);
        Assert.Equal((byte)192, report.LightError.R);
        Assert.Equal((byte)57, report.LightError.G);
        Assert.Equal((byte)43, report.LightError.B);
        Assert.Equal((byte)219, report.DarkError.R);
        Assert.Equal((byte)92, report.DarkError.G);
        Assert.Equal((byte)92, report.DarkError.B);
    }

    private static async Task<Report> RunFailureAsync(string message)
    {
        return await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    Palette.Apply(false);
                    window.AppendOutputForTest("失败：" + message);
                    Dispatcher.UIThread.RunJobs();
                    var lightBrush = window.LastOutputBrushForTest as SolidColorBrush;
                    var lightError = lightBrush?.Color ?? default;

                    Palette.Apply(true);
                    window.AppendOutputForTest("失败：" + message);
                    Dispatcher.UIThread.RunJobs();
                    var darkBrush = window.LastOutputBrushForTest as SolidColorBrush;
                    var darkError = darkBrush?.Color ?? default;

                    var brushIsError = ReferenceEquals(window.LastOutputBrushForTest, Palette.Error);
                    return new Report(window.LastOutputTextForTest, brushIsError, darkError, lightError);
                }
                finally
                {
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
        }
    }

    private sealed record Report(
        string Text,
        bool BrushIsError,
        Color DarkError,
        Color LightError);
}
