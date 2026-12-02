using System.Data.Common;
using DataSurf.Abstractions;

namespace DataSurf.Providers.Sql.Common;

/// <summary>关系型 provider 的创建入口，子类只负责造连接。</summary>
public abstract class RelationalProviderFactory : IProviderFactory
{
    public abstract ProviderDescriptor Descriptor { get; }

    public async Task<IDbSession> OpenAsync(ConnectionProfile profile, CancellationToken cancellationToken)
    {
        var connection = CreateConnection(profile.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch (DbException ex)
        {
            await connection.DisposeAsync();
            throw TranslateOpen(ex);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        return CreateSession(connection, profile.ReadOnly);
    }

    protected abstract DbConnection CreateConnection(string connectionString);

    protected abstract IDbSession CreateSession(DbConnection connection, bool readOnly);

    protected abstract ProviderException TranslateOpen(DbException exception);
}
