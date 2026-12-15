using System.Reflection;
using DataSurf.Abstractions;
using DataSurf.Providers.MySql;
using MySqlConnector;

namespace DataSurf.Providers.MySql.Tests;

/// <summary>
/// MySQL 错误号到 provider 分类的归类口径：命令超时 / 查询超时归 <see cref="ProviderErrorKind.Timeout"/>，
/// 查询被中断归 <see cref="ProviderErrorKind.Cancelled"/>，与 SQL Server 的 -2 / 取消口径对齐。
/// </summary>
public sealed class MapErrorTests
{
    /// <summary>命令超时（CommandTimeoutExpired）与查询超时（QueryTimeout）必须归类为超时。</summary>
    [Theory]
    [InlineData(MySqlErrorCode.CommandTimeoutExpired)]
    [InlineData(MySqlErrorCode.QueryTimeout)]
    public void TimeoutErrorsAreClassifiedAsTimeout(MySqlErrorCode errorCode)
    {
        var error = MySqlSession.MapError(Create(errorCode));

        Assert.Equal(ProviderErrorKind.Timeout, error.Kind);
    }

    /// <summary>查询被 KILL 中断（QueryInterrupted）归类为主动取消。</summary>
    [Fact]
    public void InterruptedQueryIsClassifiedAsCancelled()
    {
        var error = MySqlSession.MapError(Create(MySqlErrorCode.QueryInterrupted));

        Assert.Equal(ProviderErrorKind.Cancelled, error.Kind);
    }

    // MySqlConnector 2.6.2 的 MySqlException 构造器为程序集内部，测试经反射调用。
    private static MySqlException Create(MySqlErrorCode errorCode)
    {
        var ctor = typeof(MySqlException).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null,
            [typeof(MySqlErrorCode), typeof(string)],
            null);
        return (MySqlException)ctor!.Invoke([errorCode, "probe"]);
    }
}
