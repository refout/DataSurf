using System.Data.Common;
using DataSurf.Abstractions;

namespace DataSurf.Providers.Sql.Common;

/// <summary>关系型 provider 的创建入口，子类只负责造连接。</summary>
public abstract class RelationalProviderFactory : IProviderFactory
{
    public abstract ProviderDescriptor Descriptor { get; }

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

    protected abstract DbConnection CreateConnection(string connectionString);

    /// <summary>需要按连接配置调整（例如 TLS）时覆盖这个重载。</summary>
    protected virtual DbConnection CreateConnection(ConnectionProfile profile) =>
        CreateConnection(profile.ConnectionString);

    /// <summary>只读会话的服务端兜底：即使上层漏判，数据库自己也会拒绝写入。</summary>
    protected virtual Task EnforceReadOnlyAsync(DbConnection connection, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    protected abstract IDbSession CreateSession(DbConnection connection, bool readOnly);

    protected abstract ProviderException TranslateOpen(DbException exception);

    /// <summary>TLS 等随连接配置变化的失败，子类可用 profile 补充更准确的文案。</summary>
    protected virtual ProviderException TranslateOpen(DbException exception, ConnectionProfile profile) =>
        TranslateOpen(exception);
}
