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

public sealed class ProviderException : Exception
{
    public ProviderException(ProviderErrorKind kind, string message, Exception? inner = null)
        : base(message, inner) => Kind = kind;

    public ProviderErrorKind Kind { get; }
}
