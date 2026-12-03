using System.Data.Common;
using System.Diagnostics;
using DataSurf.Abstractions;

namespace DataSurf.Providers.Sql.Common;

/// <summary>
/// 关系型 provider 的公共骨架：执行、取结构、探活、关闭。
/// 各库只需提供连接、四段元数据查询与异常翻译，流程不重复实现。
/// </summary>
public abstract class RelationalSession : IDbSession
{
    private readonly DbConnection _connection;

    /// <summary>
    /// 一条连接同时只允许一个操作在飞。DbConnection 不支持并发命令，
    /// 结构树懒加载与用户执行很容易撞在一起（实测 Npgsql 抛 OperationInProgress）。
    /// </summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    protected RelationalSession(DbConnection connection, ProviderDescriptor descriptor, bool readOnly)
    {
        _connection = connection;
        Descriptor = descriptor;
        ReadOnly = readOnly;
    }

    public ProviderDescriptor Descriptor { get; }

    public bool ReadOnly { get; }

    /// <summary>单次读取的行数上限，超出即截断并在结果里标注。</summary>
    protected virtual int MaxRows => 20_000;

    public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
        GuardAsync(() => ExecuteCoreAsync(text, null, SqlParameterStyle.Named, cancellationToken), cancellationToken);

    public Task<QueryResult> ExecuteWithParametersAsync(
        string text,
        IReadOnlyList<object?> parameters,
        SqlParameterStyle style,
        CancellationToken cancellationToken)
    {
        if (ReadOnly)
        {
            throw new ProviderException(ProviderErrorKind.ReadOnlyViolation, "当前会话是只读的，已拒绝写操作");
        }

        return GuardAsync(() => ExecuteCoreAsync(text, parameters, style, cancellationToken), cancellationToken);
    }

    private async Task<QueryResult> ExecuteCoreAsync(
        string text,
        IReadOnlyList<object?>? parameters,
        SqlParameterStyle style,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return QueryResult.Empty(TimeSpan.Zero, "空语句");
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = text;
            if (parameters is { Count: > 0 })
            {
                for (var i = 0; i < parameters.Count; i++)
                {
                    var parameter = command.CreateParameter();
                    parameter.ParameterName = style == SqlParameterStyle.Named ? "p" + (i + 1) : (i + 1).ToString();
                    parameter.Value = parameters[i] ?? DBNull.Value;
                    command.Parameters.Add(parameter);
                }
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            stopwatch.Stop();

            if (reader.FieldCount == 0)
            {
                return QueryResult.Affected(
                    Math.Max(reader.RecordsAffected, 0),
                    stopwatch.Elapsed,
                    reader.RecordsAffected < 0 ? "执行完成" : null);
            }

            var columns = new ColumnInfo[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
            {
                columns[i] = new ColumnInfo(
                    reader.GetName(i),
                    reader.GetDataTypeName(i),
                    true,
                    i);
            }

            var rows = new List<object?[]>();
            var truncated = false;
            while (await reader.ReadAsync(cancellationToken))
            {
                if (rows.Count >= MaxRows)
                {
                    truncated = true;
                    break;
                }

                var values = new object?[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    values[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }

                rows.Add(values);
            }

            return new QueryResult(columns, rows, rows.Count, stopwatch.Elapsed, null, truncated);
        }
        catch (DbException ex)
        {
            stopwatch.Stop();
            throw Translate(ex);
        }
        catch (OperationCanceledException)
        {
            throw new ProviderException(ProviderErrorKind.Cancelled, "执行已取消");
        }
    }

    public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
        GuardAsync(() => LoadContainersAsync(cancellationToken), cancellationToken);

    public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
        GuardAsync(() => LoadObjectsAsync(container, cancellationToken), cancellationToken);

    public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        GuardAsync(() => LoadColumnsAsync(container, objectName, cancellationToken), cancellationToken);

    public Task PingAsync(CancellationToken cancellationToken) =>
        GuardAsync(async () =>
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = PingSql;
            await command.ExecuteScalarAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        _gate.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<T> GuardAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            _gate.Release();
        }
    }

    protected DbConnection Connection => _connection;

    protected abstract string PingSql { get; }

    protected abstract Task<IReadOnlyList<ContainerInfo>> LoadContainersAsync(CancellationToken cancellationToken);

    protected abstract Task<IReadOnlyList<DbObject>> LoadObjectsAsync(string container, CancellationToken cancellationToken);

    protected abstract Task<IReadOnlyList<ColumnInfo>> LoadColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken);

    protected abstract ProviderException Translate(DbException exception);

    protected static ProviderException TranslateBySqlState(string? sqlState, string message) => sqlState switch
    {
        "28P01" or "28000" => new ProviderException(ProviderErrorKind.Authentication, message),
        "42501" => new ProviderException(ProviderErrorKind.Permission, message),
        "42601" or "42P01" or "42703" => new ProviderException(ProviderErrorKind.Syntax, message),
        "23505" or "23503" or "23502" => new ProviderException(ProviderErrorKind.Constraint, message),
        "57014" => new ProviderException(ProviderErrorKind.Cancelled, message),
        _ => new ProviderException(ProviderErrorKind.Unknown, message)
    };
}
