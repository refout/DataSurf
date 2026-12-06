namespace DataSurf.Abstractions;

/// <summary>错误分类。界面与 CLI 靠它给出一致的文案，不各自解析驱动消息。</summary>
public enum ProviderErrorKind
{
    Unknown,
    Authentication,
    Unreachable,
    Permission,
    Timeout,
    Syntax,
    Constraint,
    ReadOnlyViolation,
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
