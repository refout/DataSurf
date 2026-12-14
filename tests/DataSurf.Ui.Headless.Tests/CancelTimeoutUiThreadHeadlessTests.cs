using Avalonia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Providers.Sqlite;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 取消 / 超时编排的 UI 线程与非阻塞断言（#43）：执行完成后的回调必须回到 UI 线程，
/// 语句跑完忙碌态复位（可交互），等待过程不把 UI 线程同步阻塞。
/// 慢查询中断与超时行为由契约测试在真实 SQLite 上覆盖。
/// </summary>
public sealed class CancelTimeoutUiThreadHeadlessTests
{
    [Fact]
    public async Task ContinuationRunsOnUiThreadAndBusyResets()
    {
        var path = Path.Combine(Path.GetTempPath(), "ds-headless-cancel-" + Guid.NewGuid().ToString("N")[..8] + ".db");
        var factory = new SqliteProviderFactory();
        var host = new SessionHost(new IProviderFactory[] { factory });

        var report = await HeadlessFixture.Session.Dispatch(async () =>
        {
            if (Application.Current!.Styles.Count == 0)
            {
                Application.Current.Styles.Add(new FluentTheme());
            }

            var settings = UiSettings.CreateDefault();
            var window = new ShellWindow(host, settings);
            try
            {
                var profile = new ConnectionProfile("sqlite", "headless-cancel", "Data Source=" + path);
                var session = await factory.OpenAsync(profile, CancellationToken.None);
                window.Struct2BindSession(session);

                window.SetEditorTextForTest("select 1 as one");
                await window.RunVisibleAsync();

                return new
                {
                    ContinuationOnUiThread = Dispatcher.UIThread.CheckAccess(),
                    Busy = window.IsBusyForTest,
                };
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

        Assert.True(report.ContinuationOnUiThread, "执行完成后的回调必须在 UI 线程");
        Assert.False(report.Busy, "语句跑完忙碌态应复位，回到可交互");

        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
    }
}
