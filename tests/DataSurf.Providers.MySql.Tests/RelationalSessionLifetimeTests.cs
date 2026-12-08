using System.Data.Common;
using DataSurf.Abstractions;
using DataSurf.Providers.Sql.Common;
using MySqlConnector;

namespace DataSurf.Providers.MySql.Tests;

/// <summary>
/// 会话生命周期：连接后立刻断开时，还在飞的元数据读取不得因为门闩归还而抛
/// <see cref="ObjectDisposedException"/>；关闭后的读取按取消上报，不是裸异常。
/// </summary>
public sealed class RelationalSessionLifetimeTests
{
    /// <summary>读取已经进入临界区、尚未完成时关闭会话，任务仍应正常收尾。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task InFlightMetadataReadSurvivesSessionDispose()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var payload = new TaskCompletionSource<IReadOnlyList<ContainerInfo>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new GatedSession(payload.Task, entered);

        var reading = session.GetContainersAsync(CancellationToken.None);
        await entered.Task;

        await session.DisposeAsync();

        payload.SetResult(Array.Empty<ContainerInfo>());

        var containers = await reading;
        Assert.Empty(containers);
    }

    /// <summary>关闭之后再发起读取，应当得到取消分类的 provider 异常。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task ReadAfterDisposeIsReportedAsCancelled()
    {
        var session = new GatedSession(
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>()),
            entered: null);

        await session.DisposeAsync();

        var error = await Assert.ThrowsAsync<ProviderException>(() => session.GetContainersAsync(CancellationToken.None));
        Assert.Equal(ProviderErrorKind.Cancelled, error.Kind);
    }

    /// <summary>用一次可控的容器读取占住门闩，其余元数据通路保持空实现。</summary>
    private sealed class GatedSession : RelationalSession
    {
        private readonly Task<IReadOnlyList<ContainerInfo>> _containers;
        private readonly TaskCompletionSource? _entered;

        public GatedSession(Task<IReadOnlyList<ContainerInfo>> containers, TaskCompletionSource? entered)
            : base(new MySqlConnection("Server=127.0.0.1;Port=1;User ID=none;Password=none"), TestDescriptor, readOnly: false)
        {
            _containers = containers;
            _entered = entered;
        }

        private static ProviderDescriptor TestDescriptor => new("test", "Test", Capabilities.Metadata);

        protected override string PingSql => "select 1";

        protected override Task<IReadOnlyList<ContainerInfo>> LoadContainersAsync(CancellationToken cancellationToken)
        {
            _entered?.TrySetResult();
            return _containers;
        }

        protected override Task<IReadOnlyList<DbObject>> LoadObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        protected override Task<IReadOnlyList<ColumnInfo>> LoadColumnsAsync(string container, string objectName, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        protected override ProviderException Translate(DbException exception) =>
            new(ProviderErrorKind.Unknown, exception.Message);
    }
}
