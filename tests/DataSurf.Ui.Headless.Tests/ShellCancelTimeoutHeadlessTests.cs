using System.Diagnostics;
using Avalonia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// #43 跟进断言：取消链路在 Shell 各执行入口贯通、超时到点后忙碌态复位、回调回读状态落在 UI 线程。
/// 慢查询用可控假会话阻塞在令牌上，不依赖外部数据库；会话层取消中断与超时不挂死
/// 由 <see cref="CancelTimeoutTests"/> 在真实 SQLite 上覆盖。
/// </summary>
public sealed class ShellCancelTimeoutHeadlessTests
{
    [Fact]
    public async Task CancelInterruptsInFlightAndBusyResets()
    {
        var session = new FakeSession { BlockOnToken = true };
        var report = await HeadlessFixture.Session.Dispatch(async () =>
        {
            EnsureTheme();
            var settings = UiSettings.CreateDefault();
            var window = new ShellWindow(new SessionHost(Array.Empty<IProviderFactory>()), settings);
            try
            {
                window.Struct2BindSession(session);
                window.SetEditorTextForTest("select 1 as one");
                var running = window.ExecuteMultilineForTestAsync();

                // 等执行进入忙碌态，再点停止。
                var sw = Stopwatch.StartNew();
                while (!window.IsBusyForTest && sw.ElapsedMilliseconds < 5000)
                {
                    await Task.Delay(10, CancellationToken.None);
                }

                window.UiSmokeCancelExecution();
                // 重复取消不得抛裸异常。
                window.UiSmokeCancelExecution();
                await running;

                return new
                {
                    Cancelled = session.LastToken?.IsCancellationRequested ?? false,
                    Busy = window.IsBusyForTest,
                    Rows = window.GridRowCountForTest,
                    OnUiThread = Dispatcher.UIThread.CheckAccess(),
                };
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

        Assert.True(report.Cancelled, "停止按钮必须取消在飞语句令牌");
        Assert.False(report.Busy, "取消后忙碌态应复位，回到可交互");
        Assert.Equal(0, report.Rows);
        Assert.True(report.OnUiThread, "回调回读状态必须在 UI 线程");
    }

    [Fact]
    public async Task TimeoutDeadlineResetsThenQuickStatementRecovers()
    {
        var session = new FakeSession { BlockOnToken = true };
        var report = await HeadlessFixture.Session.Dispatch(async () =>
        {
            EnsureTheme();
            var settings = UiSettings.CreateDefault();
            settings.CommandTimeoutSeconds = 1;
            var window = new ShellWindow(new SessionHost(Array.Empty<IProviderFactory>()), settings);
            try
            {
                window.Struct2BindSession(session);
                window.SetEditorTextForTest("select 1 as one");
                await window.ExecuteMultilineForTestAsync();
                var busyAfterTimeout = window.IsBusyForTest;

                // 超时复位后再跑一条快语句应恢复正常，网格不卡在半忙状态。
                session.BlockOnToken = false;
                window.SetEditorTextForTest("select 2 as two");
                await window.ExecuteMultilineForTestAsync();
                return new
                {
                    BusyAfterTimeout = busyAfterTimeout,
                    Rows = window.GridRowCountForTest,
                };
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

        Assert.False(report.BusyAfterTimeout, "超时到点后忙碌态必须复位");
        Assert.True(report.Rows >= 1, "恢复后快语句应返回结果");
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    private sealed class FakeSession : IDbSession
    {
        private static readonly QueryResult OneRow = new(
            new[] { new ColumnInfo("one", "INTEGER", false, 0) },
            new[] { new object?[] { 1 } },
            1,
            TimeSpan.Zero,
            null);

        public CancellationToken? LastToken { get; private set; }

        public bool BlockOnToken { get; set; }

        public ProviderDescriptor Descriptor { get; } =
            new("fake", "Fake", Capabilities.Query);

        public bool ReadOnly => false;

        public async Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken)
        {
            LastToken = cancellationToken;
            if (BlockOnToken)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return OneRow;
        }

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
            string container,
            string objectName,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
