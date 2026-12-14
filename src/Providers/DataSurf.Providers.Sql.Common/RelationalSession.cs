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

    /// <summary>显式事务；为 null 表示在自动提交模式。所有执行都走同一个事务对象。</summary>
    private DbTransaction? _transaction;

    /// <summary>
    /// 会话是否已关闭。关闭后排队的操作按取消处理、在飞的操作不再归还信号量，
    /// 避免「连接后立刻断开」时快照任务碰到已释放的门闩把进程带走。
    /// </summary>
    private volatile bool _disposed;

    /// <summary>创建会话，保存底层连接、provider 描述与只读标记。</summary>
    /// <param name="connection">已打开的数据库连接。</param>
    /// <param name="descriptor">本会话所属 provider 的描述。</param>
    /// <param name="readOnly">是否以只读模式建会话。</param>
    protected RelationalSession(DbConnection connection, ProviderDescriptor descriptor, bool readOnly)
    {
        _connection = connection;
        Descriptor = descriptor;
        ReadOnly = readOnly;
    }

    /// <inheritdoc />
    public ProviderDescriptor Descriptor { get; }

    /// <inheritdoc />
    public bool ReadOnly { get; }

    /// <inheritdoc />
    public string? CurrentContainer => _connection.Database;

    /// <summary>命令超时（秒）；null 走驱动默认，0 表示不限时。由工厂从连接配置灌入。</summary>
    protected internal int? CommandTimeoutSeconds { get; set; }

    /// <inheritdoc />
    public bool InTransaction => _transaction is not null;

    /// <summary>单次读取的行数上限，超出即截断并在结果里标注；取值来自界面设置同步的 <see cref="ProviderLimits"/>。</summary>
    protected virtual int MaxRows => ProviderLimits.ResultRowLimit;

    /// <inheritdoc />
    public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken)
    {
        // 服务端已经开了只读，这里先拦一道给出更直接的提示，省掉一次往返
        if (ReadOnly && WriteKeyword(text) is { } keyword)
        {
            throw new ProviderException(ProviderErrorKind.ReadOnlyViolation, "当前会话是只读的，已拒绝 " + keyword + " 语句");
        }

        return GuardAsync(() => ExecuteCoreAsync(text, null, SqlParameterStyle.Named, cancellationToken), cancellationToken);
    }

    private static readonly HashSet<string> WriteKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "insert", "update", "delete", "merge", "create", "alter", "drop", "truncate",
        "grant", "revoke", "comment", "copy", "vacuum", "reindex", "refresh", "call", "do"
    };

    /// <summary>取语句首词做一次粗判；认不出就交给数据库判，不在这里猜。</summary>
    private static string? WriteKeyword(string text)
    {
        var index = 0;
        var span = text.AsSpan();
        while (index < span.Length)
        {
            if (char.IsWhiteSpace(span[index]))
            {
                index++;
                continue;
            }

            if (span[index] == '-' && index + 1 < span.Length && span[index + 1] == '-')
            {
                while (index < span.Length && span[index] != '\n')
                {
                    index++;
                }

                continue;
            }

            if (span[index] == '/' && index + 1 < span.Length && span[index + 1] == '*')
            {
                var close = span[(index + 2)..].IndexOf("*/");
                index = close < 0 ? span.Length : index + 2 + close + 2;
                continue;
            }

            break;
        }

        var start = index;
        while (index < span.Length && char.IsLetter(span[index]))
        {
            index++;
        }

        if (index == start)
        {
            return null;
        }

        var word = span[start..index].ToString();
        return WriteKeywords.Contains(word) ? word.ToUpperInvariant() : null;
    }

    /// <inheritdoc />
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
            command.Transaction = _transaction;
            ApplyTimeout(command);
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

            // 链接令牌：外部取消时除了把令牌交给异步读取，还显式调用命令 Cancel()，
            // 让在飞的语句被真正中断；驱动不支持 Cancel 时静默跳过，不抛到执行路径上。
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var linkedToken = linkedCts.Token;
            using var cancelRegistration = linkedToken.Register(() =>
            {
                try
                {
                    command.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // 命令已关闭，无需再取消
                }
                catch (NotSupportedException)
                {
                    // 该驱动不支持命令级取消，退回令牌取消路径
                }
            });

            await using var reader = await command.ExecuteReaderAsync(linkedToken);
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
            while (await reader.ReadAsync(linkedToken))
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

    /// <inheritdoc />
    public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
        GuardAsync(() => LoadContainersAsync(cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
        GuardAsync(() => LoadObjectsAsync(container, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        GuardAsync(() => LoadColumnsAsync(container, objectName, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        GuardAsync(() => LoadForeignKeysAsync(container, objectName, cancellationToken), cancellationToken);

    /// <summary>外键元数据；默认没有，支持外键的 provider 覆盖。</summary>
    protected virtual Task<IReadOnlyList<ForeignKeyInfo>> LoadForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ForeignKeyInfo>>(Array.Empty<ForeignKeyInfo>());

    /// <inheritdoc />
    public Task<IReadOnlyList<IndexInfo>> GetIndexesAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        GuardAsync(() => LoadIndexesAsync(container, objectName, cancellationToken), cancellationToken);

    /// <summary>索引元数据；默认没有，支持索引的 provider 覆盖。</summary>
    protected virtual Task<IReadOnlyList<IndexInfo>> LoadIndexesAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<IndexInfo>>(Array.Empty<IndexInfo>());

    /// <summary>执行计划的写法，PostgreSQL 是 explain，SQLite 是 explain query plan。</summary>
    protected virtual string ExplainPrefix => "explain";

    /// <inheritdoc />
    public virtual Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken) =>
        ExecuteAsync(ExplainPrefix + " " + text.Trim().TrimEnd(';'), cancellationToken);

    /// <summary>估算计划原文：方言能拼原文就用原文，拼不出退回通用 Explain。</summary>
    public virtual async Task<QueryResult> ExplainPlanRawAsync(string text, CancellationToken cancellationToken)
    {
        var body = text.Trim().TrimEnd(';');
        var raw = SqlDialects.For(Descriptor.Id).ExplainPlanRaw(body);
        return raw is null
            ? await ExplainAsync(text, cancellationToken)
            : await ExecuteAsync(raw, cancellationToken);
    }

    /// <summary>Analyze 计划：方言能拼就真跑语句；拼不出按不支持处理。</summary>
    public virtual async Task<QueryResult> ExplainAnalyzeAsync(string text, CancellationToken cancellationToken)
    {
        var body = text.Trim().TrimEnd(';');
        var analyze = SqlDialects.For(Descriptor.Id).ExplainAnalyze(body);
        if (analyze is null)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "该数据源不提供 Analyze 计划");
        }

        return await ExecuteAsync(analyze, cancellationToken);
    }

    /// <inheritdoc />
    public Task<string?> GetObjectDefinitionAsync(string container, string objectName, CancellationToken cancellationToken) =>
        GuardAsync(() => LoadDefinitionAsync(container, objectName, cancellationToken), cancellationToken);

    /// <summary>取对象定义原文；默认返回 null，能提供定义的 provider 覆盖。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>对象定义文本；不支持时为 null。</returns>
    protected virtual Task<string?> LoadDefinitionAsync(string container, string objectName, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);

    /// <inheritdoc />
    public Task<TableSample?> GetSampleAsync(string container, string objectName, CancellationToken cancellationToken) =>
        GuardAsync(() => LoadSampleAsync(container, objectName, cancellationToken), cancellationToken);

    /// <summary>统计采样；没有统计能力的 provider 保持 null。</summary>
    protected virtual Task<TableSample?> LoadSampleAsync(string container, string objectName, CancellationToken cancellationToken) =>
        Task.FromResult<TableSample?>(null);

    /// <inheritdoc />
    public Task PingAsync(CancellationToken cancellationToken) =>
        GuardAsync(async () =>
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = PingSql;
            ApplyTimeout(command);
            await command.ExecuteScalarAsync(cancellationToken);
            return true;
        }, cancellationToken);

    /// <inheritdoc />
    public Task BeginAsync(CancellationToken cancellationToken) =>
        GuardAsync(async () =>
        {
            if (_transaction is not null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "已经在一个事务里，先提交或回滚");
            }

            _transaction = await _connection.BeginTransactionAsync(cancellationToken);
            return true;
        }, cancellationToken);

    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken) =>
        GuardAsync(async () =>
        {
            if (_transaction is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "当前没有进行中的事务");
            }

            await _transaction.CommitAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
            return true;
        }, cancellationToken);

    /// <inheritdoc />
    public Task RollbackAsync(CancellationToken cancellationToken) =>
        GuardAsync(async () =>
        {
            if (_transaction is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "当前没有进行中的事务");
            }

            await _transaction.RollbackAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
            return true;
        }, cancellationToken);

    /// <summary>关闭会话：回滚并释放未提交事务，释放底层连接；关闭后排队操作按取消处理。</summary>
    public async ValueTask DisposeAsync()
    {
        _disposed = true;

        if (_transaction is not null)
        {
            try
            {
                await _transaction.RollbackAsync();
            }
            catch
            {
                // 关闭阶段回滚失败不阻断回收
            }

            await _transaction.DisposeAsync();
            _transaction = null;
        }

        await _connection.DisposeAsync();

        // 门闩不参与 Dispose：SemaphoreSlim 只要不碰 AvailableWaitHandle 就没有非托管资源，
        // 关掉它反而会让在飞的操作归还计数时抛 ObjectDisposedException。
        GC.SuppressFinalize(this);
    }

    private async Task<T> GuardAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            throw new ProviderException(ProviderErrorKind.Cancelled, "会话已关闭");
        }

        try
        {
            await _gate.WaitAsync(cancellationToken);
        }
        catch (ObjectDisposedException)
        {
            // 排队期间会话被关闭：按取消处理，不让裸异常落到未观察的任务上
            throw new ProviderException(ProviderErrorKind.Cancelled, "会话已关闭");
        }

        try
        {
            return await action();
        }
        catch (DbException ex)
        {
            // 元数据读取和连接中断也走同一条翻译路径，界面才能显示行内原因而不是整个进程退出
            throw Translate(ex);
        }
        catch (ObjectDisposedException)
        {
            // 连接在操作中途被关闭：同样按取消处理
            throw new ProviderException(ProviderErrorKind.Cancelled, "会话已关闭");
        }
        finally
        {
            ReleaseGate();
        }
    }

    /// <summary>归还门闩计数；会话已关闭时直接跳过，重复归还不抛。</summary>
    private void ReleaseGate()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _gate.Release();
        }
        catch (ObjectDisposedException)
        {
            // 与关闭并发时可能撞上，语义上等同于「已归还」
        }
        catch (SemaphoreFullException)
        {
            // 双归还保护：计数已经回到初值，说明另有释放路径，直接放过
        }
    }

    /// <summary>底层数据库连接，供方言子类执行专属元数据查询。</summary>
    protected DbConnection Connection => _connection;

    private void ApplyTimeout(DbCommand command)
    {
        if (CommandTimeoutSeconds is { } timeout and >= 0)
        {
            command.CommandTimeout = timeout;
        }
    }

    /// <summary>探活所用的最简语句，由各方言子类提供。</summary>
    protected abstract string PingSql { get; }

    /// <summary>加载容器（schema、命名空间等）清单，由各方言子类实现。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>容器信息列表。</returns>
    protected abstract Task<IReadOnlyList<ContainerInfo>> LoadContainersAsync(CancellationToken cancellationToken);

    /// <summary>加载指定容器下的对象清单，由各方言子类实现。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>对象信息列表。</returns>
    protected abstract Task<IReadOnlyList<DbObject>> LoadObjectsAsync(string container, CancellationToken cancellationToken);

    /// <summary>加载指定对象的列清单，由各方言子类实现。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>列信息列表。</returns>
    protected abstract Task<IReadOnlyList<ColumnInfo>> LoadColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken);

    /// <summary>把执行阶段的底层异常翻译为面向界面的 provider 异常，由各方言子类实现。</summary>
    /// <param name="exception">驱动抛出的数据库异常。</param>
    /// <returns>归类后的 provider 异常。</returns>
    protected abstract ProviderException Translate(DbException exception);

    /// <summary>按 SQLSTATE 把常见错误归类为认证、权限、语法、约束、取消等类型。</summary>
    /// <param name="sqlState">数据库返回的 SQLSTATE，可能为 null。</param>
    /// <param name="message">原始错误信息。</param>
    /// <returns>归类后的 provider 异常。</returns>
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
