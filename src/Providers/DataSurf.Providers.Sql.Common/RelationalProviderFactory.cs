using System.Data.Common;
using DataSurf.Abstractions;

namespace DataSurf.Providers.Sql.Common;

/// <summary>关系型 provider 的创建入口，子类只负责造连接。</summary>
public abstract class RelationalProviderFactory : IProviderFactory
{
    /// <summary>当前 provider 的描述信息（标识、显示名、支持的特性等）。</summary>
    public abstract ProviderDescriptor Descriptor { get; }

    /// <summary>按连接配置打开连接，按需施加只读约束并创建会话；失败时释放连接并翻译异常。</summary>
    /// <param name="profile">连接配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>已就绪的数据库会话。</returns>
    public async Task<IDbSession> OpenAsync(ConnectionProfile profile, CancellationToken cancellationToken)
    {
        var connection = CreateConnection(profile);
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch (DbException ex)
        {
            await connection.DisposeAsync();
            throw TranslateOpen(ex, profile);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        if (profile.ReadOnly)
        {
            try
            {
                await EnforceReadOnlyAsync(connection, cancellationToken);
            }
            catch (DbException ex)
            {
                await connection.DisposeAsync();
                throw TranslateOpen(ex, profile);
            }
        }

        var session = CreateSession(connection, profile.ReadOnly);
        if (session is RelationalSession relational)
        {
            relational.CommandTimeoutSeconds = profile.CommandTimeoutSeconds;
        }

        return session;
    }

    /// <summary>按连接字符串创建底层数据库连接，由各方言子类实现。</summary>
    /// <param name="connectionString">连接字符串。</param>
    /// <returns>尚未打开的数据库连接。</returns>
    protected abstract DbConnection CreateConnection(string connectionString);

    /// <summary>需要按连接配置调整（例如 TLS）时覆盖这个重载。</summary>
    protected virtual DbConnection CreateConnection(ConnectionProfile profile) =>
        CreateConnection(profile.ConnectionString);

    /// <summary>只读会话的服务端兜底：即使上层漏判，数据库自己也会拒绝写入。</summary>
    protected virtual Task EnforceReadOnlyAsync(DbConnection connection, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <summary>基于已打开的连接创建会话实例，由各方言子类实现。</summary>
    /// <param name="connection">已打开的数据库连接。</param>
    /// <param name="readOnly">是否以只读模式建会话。</param>
    /// <returns>包装该连接的会话。</returns>
    protected abstract IDbSession CreateSession(DbConnection connection, bool readOnly);

    /// <summary>把打开连接阶段的底层异常翻译为面向界面的 provider 异常。</summary>
    /// <param name="exception">驱动抛出的数据库异常。</param>
    /// <returns>归类后的 provider 异常。</returns>
    protected abstract ProviderException TranslateOpen(DbException exception);

    /// <summary>TLS 等随连接配置变化的失败，子类可用 profile 补充更准确的文案。</summary>
    protected virtual ProviderException TranslateOpen(DbException exception, ConnectionProfile profile) =>
        TranslateOpen(exception);
}
