using Avalonia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 数据源入口不再要求先连接：临时连接无对应已保存数据源时，
/// 打开另存对话框并按当前参数预填，不产生错误状态。
/// 本类构造外壳，外壳构造会改写进程级静态口径，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class DatasourceEntryNoConnectHeadlessTests
{
    [Fact]
    public async Task EditEntry_TempConnectionWithoutSavedMatch_OpensSaveAsDialog_NoError()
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
                    var temp = new ConnectionProfile(
                        "postgres",
                        "临时连接",
                        "Host=10.0.0.8;Port=5432;Database=orders");
                    window.SetCurrentContextForTest(temp, "noconnect-save-as-7f3a");
                    ConnectionProfile? received = null;
                    window.SaveAsDataSourceOpenerForTest = profile =>
                    {
                        received = profile;
                        return Task.CompletedTask;
                    };

                    window.EditCurrentConnectionForTestAsync().GetAwaiter().GetResult();
                    Dispatcher.UIThread.RunJobs();

                    return new Report(
                        window.OpenedEntryDialogsForTest.ToArray(),
                        received?.ConnectionString,
                        window.StatusIsErrorForTest);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Contains("SaveAsDataSource", report.Opened);
        Assert.Equal("Host=10.0.0.8;Port=5432;Database=orders", report.ReceivedConnectionString);
        Assert.False(report.Error);
    }

    [Fact]
    public async Task SchemasEntry_TempConnectionWithoutSavedMatch_OpensSaveAsDialog_NoError()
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
                    var temp = new ConnectionProfile(
                        "postgres",
                        "临时连接",
                        "Host=10.0.0.9;Port=5433;Database=inventory");
                    window.SetCurrentContextForTest(temp, "noconnect-save-as-9c2d");
                    ConnectionProfile? received = null;
                    window.SaveAsDataSourceOpenerForTest = profile =>
                    {
                        received = profile;
                        return Task.CompletedTask;
                    };

                    window.ChooseCurrentSchemasForTestAsync().GetAwaiter().GetResult();
                    Dispatcher.UIThread.RunJobs();

                    return new Report(
                        window.OpenedEntryDialogsForTest.ToArray(),
                        received?.ConnectionString,
                        window.StatusIsErrorForTest);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Contains("SaveAsDataSource", report.Opened);
        Assert.Equal("Host=10.0.0.9;Port=5433;Database=inventory", report.ReceivedConnectionString);
        Assert.False(report.Error);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    private sealed record Report(string[] Opened, string? ReceivedConnectionString, bool Error);
}
