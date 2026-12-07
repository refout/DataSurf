namespace DataSurf.Abstractions;

/// <summary>错误分类。界面与 CLI 靠它给出一致的文案，不各自解析驱动消息。</summary>
public enum ProviderErrorKind
{
    /// <summary>无法归入其它分类的错误，兜底条目。</summary>
    Unknown,

    /// <summary>凭据或证书认证失败。</summary>
    Authentication,

    /// <summary>网络不可达，或连接超时、中途断开。</summary>
    Unreachable,

    /// <summary>账号权限不足，拒绝访问对象或操作。</summary>
    Permission,

    /// <summary>语句执行或等待超出时限。</summary>
    Timeout,

    /// <summary>SQL 语法错误，或对象不存在类编译错误。</summary>
    Syntax,

    /// <summary>唯一、外键、非空等约束冲突。</summary>
    Constraint,

    /// <summary>向只读连接执行了写入操作。</summary>
    ReadOnlyViolation,

    /// <summary>语句被主动取消。</summary>
    Cancelled
}

/// <summary>provider 统一抛出的异常；分类位供界面与 CLI 给出一致文案。</summary>
public sealed class ProviderException : Exception
{
    /// <summary>按错误分类与文案构造异常。</summary>
    /// <param name="kind">错误分类。</param>
    /// <param name="message">面向调用方的错误说明。</param>
    /// <param name="inner">原始异常，可选。</param>
    public ProviderException(ProviderErrorKind kind, string message, Exception? inner = null)
        : base(message, inner) => Kind = kind;

    /// <summary>错误分类。</summary>
    public ProviderErrorKind Kind { get; }
}
